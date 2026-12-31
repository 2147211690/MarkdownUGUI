using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using MarkdownUGUI.Core.Healing;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Core.Parsing;

namespace MarkdownUGUI.Core.Streaming
{
    /// <summary>
    /// Thread-safe streaming markdown source with a single background parse worker.
    /// Appends arriving while a parse is running only mark the worker dirty; intermediate versions are skipped.
    /// </summary>
    public sealed class MarkdownStreamDocument
    {
        private enum WorkerState : byte
        {
            Idle = 0,
            Running = 1,
            RunningDirty = 2,
        }

        private const int SourceShrinkThreshold = 64 * 1024;
        private const int SourceShrinkTarget = 4096;

        private readonly object _sourceLock = new object();
        private readonly StringBuilder _source = new StringBuilder();
        private long _version;
        private int _sourceGeneration;
        private bool _completeRequested;

        private readonly object _gate = new object();
        private WorkerState _workerState;
        private TaskCompletionSource<bool> _idle;

        // Worker-thread-only state.
        private readonly IMarkdownParser _parser;
        private readonly StreamTailHealer _healer;
        private int _composerGeneration;
        private long _processedVersion = -1;
        private bool _finished;
        private MarkdownDocumentSnapshot _previousSnapshot;

        private MarkdownDocumentSnapshot _latest = MarkdownDocumentSnapshot.Empty;

        public MarkdownStreamDocument(
            MarkdownParserOptions parserOptions = null,
            StreamHealOptions healOptions = null,
            IMarkdownParser customParser = null,
            Action<Exception> onError = null)
        {
            _parser = customParser ?? new MarkdigMarkdownParser(parserOptions);
            _healer = new StreamTailHealer(healOptions);
            OnError = onError;
        }

        /// <summary>Receives parse exceptions; the previous snapshot is kept.</summary>
        public Action<Exception> OnError { get; set; }

        /// <summary>Latest snapshot. Safe to read from any thread.</summary>
        public MarkdownDocumentSnapshot Latest => Volatile.Read(ref _latest);

        /// <summary>Invoked on the worker thread when a new snapshot is ready. Handlers must be fast and thread-safe.</summary>
        public event Action<MarkdownDocumentSnapshot> SnapshotReady;

        public bool IsComplete
        {
            get
            {
                lock (_sourceLock)
                {
                    return _completeRequested;
                }
            }
        }

        /// <summary>Latest submitted source version. Monotonic across resets.</summary>
        public long Version
        {
            get
            {
                lock (_sourceLock)
                {
                    return _version;
                }
            }
        }

        public int Length
        {
            get
            {
                lock (_sourceLock)
                {
                    return _source.Length;
                }
            }
        }

        public void Append(string text)
        {
            Append(text.AsSpan());
        }

        public void Append(ReadOnlySpan<char> text)
        {
            if (text.IsEmpty)
            {
                return;
            }
            lock (_sourceLock)
            {
                if (_completeRequested)
                {
                    throw new InvalidOperationException("The document has been completed; call Reset() before appending.");
                }
                _source.Append(text);
                _version++;
            }
            Schedule();
        }

        public void Complete()
        {
            lock (_sourceLock)
            {
                if (_completeRequested)
                {
                    return;
                }
                _completeRequested = true;
                _version++;
            }
            Schedule();
        }

        /// <summary>Clear the document and optionally start with new text.</summary>
        public void Reset(string text = null)
        {
            lock (_sourceLock)
            {
                ReplaceSourceLocked(text);
                _completeRequested = false;
                _sourceGeneration++;
                _version++;
            }
            Schedule();
        }

        public void Clear() => Reset(null);

        /// <summary>Replace the document with complete text in one lock acquisition.</summary>
        public void Load(string markdown)
        {
            lock (_sourceLock)
            {
                ReplaceSourceLocked(markdown);
                _completeRequested = true;
                _sourceGeneration++;
                _version++;
            }
            Schedule();
        }

        /// <summary>Parse complete text synchronously on the calling thread. Requires no pending work.</summary>
        public void LoadNow(string markdown)
        {
            lock (_gate)
            {
                if (_workerState != WorkerState.Idle)
                {
                    throw new InvalidOperationException("LoadNow requires a document with no pending work.");
                }
                _workerState = WorkerState.Running;
            }
            try
            {
                lock (_sourceLock)
                {
                    ReplaceSourceLocked(markdown);
                    _completeRequested = true;
                    _sourceGeneration++;
                    _version++;
                }
                var snapshot = Process();
                if (snapshot != null)
                {
                    Volatile.Write(ref _latest, snapshot);
                    RaiseSnapshotReady(snapshot);
                }
            }
            finally
            {
                if (TakeWork())
                {
                    QueueWorker();
                }
            }
        }

        public string GetText(int start, int length)
        {
            lock (_sourceLock)
            {
                start = Math.Max(0, Math.Min(start, _source.Length));
                length = Math.Max(0, Math.Min(length, _source.Length - start));
                return length == 0 ? string.Empty : _source.ToString(start, length);
            }
        }

        public Task WhenIdle()
        {
            lock (_gate)
            {
                if (_workerState == WorkerState.Idle)
                {
                    return Task.CompletedTask;
                }
                if (_idle == null)
                {
                    _idle = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                }
                return _idle.Task;
            }
        }

        private void ReplaceSourceLocked(string text)
        {
            _source.Clear();
            var nextLength = text != null ? text.Length : 0;
            if (_source.Capacity > SourceShrinkThreshold && nextLength <= _source.Capacity / 4)
            {
                _source.Capacity = Math.Max(SourceShrinkTarget, nextLength);
            }
            if (nextLength > 0)
            {
                _source.Append(text);
            }
        }

        private void Schedule()
        {
            lock (_gate)
            {
                if (_workerState != WorkerState.Idle)
                {
                    _workerState = WorkerState.RunningDirty;
                    return;
                }
                _workerState = WorkerState.RunningDirty;
            }
            QueueWorker();
        }

        private void QueueWorker()
        {
            Task.Run(new Action(Run));
        }

        private void Run()
        {
            while (TakeWork())
            {
                MarkdownDocumentSnapshot snapshot = null;
                try
                {
                    snapshot = Process();
                }
                catch (Exception ex)
                {
                    ReportError(ex);
                    snapshot = null;
                }
                if (snapshot != null)
                {
                    Volatile.Write(ref _latest, snapshot);
                    RaiseSnapshotReady(snapshot);
                }
            }
        }

        private bool TakeWork()
        {
            TaskCompletionSource<bool> idle = null;
            lock (_gate)
            {
                if (_workerState == WorkerState.RunningDirty)
                {
                    _workerState = WorkerState.Running;
                    return true;
                }
                _workerState = WorkerState.Idle;
                idle = _idle;
                _idle = null;
            }
            idle?.TrySetResult(true);
            return false;
        }

        private MarkdownDocumentSnapshot Process()
        {
            string text;
            long version;
            bool complete;

            lock (_sourceLock)
            {
                if (_sourceGeneration != _composerGeneration)
                {
                    _composerGeneration = _sourceGeneration;
                    _processedVersion = -1;
                    _finished = false;
                    _previousSnapshot = null;
                }
                version = _version;
                if (version == _processedVersion || _finished)
                {
                    return null;
                }
                complete = _completeRequested;
                text = _source.Length > 0 ? _source.ToString() : string.Empty;
                _processedVersion = version;
                if (complete)
                {
                    _finished = true;
                }
            }

            var parseSource = complete ? text : _healer.Complete(text);
            var snapshot = _parser.Parse(parseSource, text, version, complete, _previousSnapshot);
            _previousSnapshot = snapshot;
            return snapshot;
        }

        private void RaiseSnapshotReady(MarkdownDocumentSnapshot snapshot)
        {
            var handler = SnapshotReady;
            if (handler == null)
            {
                return;
            }
            try
            {
                handler(snapshot);
            }
            catch (Exception ex)
            {
                // A faulty UI handler must not break the parse worker.
                ReportError(ex);
            }
        }

        private void ReportError(Exception ex)
        {
            var onError = OnError;
            if (onError != null)
            {
                try
                {
                    onError(ex);
                    return;
                }
                catch
                {
                    // swallow
                }
            }
            System.Diagnostics.Debug.WriteLine("MarkdownUGUI parse error: " + ex);
        }
    }
}
