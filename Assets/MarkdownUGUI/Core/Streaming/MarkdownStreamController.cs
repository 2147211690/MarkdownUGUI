using System;
using System.Text;
using MarkdownUGUI.Core.Pacing;

namespace MarkdownUGUI.Core.Streaming
{
    public struct StreamTickResult
    {
        public int AppendedChars;
        public bool IsStreaming;
        public bool IsCompleted;
    }

    /// <summary>
    /// Main-thread streaming facade: coalesces pushed text, drives the pacer and feeds the background document.
    /// Push/Complete are thread-safe; Tick/Flush/Reset belong on the main thread.
    /// </summary>
    public sealed class MarkdownStreamController
    {
        private const int IngressShrinkThreshold = 64 * 1024;
        private const int IngressShrinkTarget = 4096;

        private readonly MarkdownStreamOptions _options;
        private readonly MarkdownStreamDocument _document;
        private readonly object _ingressLock = new object();
        private readonly StringBuilder _ingress = new StringBuilder();
        private StreamPacer _pacer;
        private bool _completeQueued;
        private bool _completeRequested;
        private bool _documentCompleted;
        private TimeSpan _lastNow;

        public MarkdownStreamController(MarkdownStreamOptions options = null)
        {
            _options = options ?? new MarkdownStreamOptions();
            _document = new MarkdownStreamDocument(_options.ParserOptions, _options.HealOptions);
            if (_options.Smooth)
            {
                _pacer = new StreamPacer(_options.PacingOptions);
            }
        }

        public MarkdownStreamDocument Document => _document;

        public StreamPacer Pacer => _pacer;

        public MarkdownStreamOptions Options => _options;

        public bool IsStreaming => !_documentCompleted;

        public bool IsCompleted => _documentCompleted;

        /// <summary>Thread-safe text push; text arriving after Complete() is ignored.</summary>
        public void Push(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            lock (_ingressLock)
            {
                if (_completeQueued)
                {
                    return;
                }
                _ingress.Append(text);
            }
        }

        /// <summary>Thread-safe completion request.</summary>
        public void Complete()
        {
            lock (_ingressLock)
            {
                _completeQueued = true;
            }
        }

        /// <summary>Replace the controller with a complete static markdown document (no pacing; parsed on the worker).</summary>
        public void LoadStatic(string markdown)
        {
            lock (_ingressLock)
            {
                _ingress.Clear();
                _completeQueued = true;
            }
            _completeRequested = true;
            _documentCompleted = true;
            if (_options.Smooth)
            {
                _pacer = new StreamPacer(_options.PacingOptions);
            }
            _document.Load(markdown);
        }

        public void Reset(string initialText = null)
        {
            lock (_ingressLock)
            {
                _ingress.Clear();
                if (_ingress.Capacity > IngressShrinkThreshold)
                {
                    _ingress.Capacity = IngressShrinkTarget;
                }
                _completeQueued = false;
            }
            _completeRequested = false;
            _documentCompleted = false;
            if (_options.Smooth)
            {
                _pacer = new StreamPacer(_options.PacingOptions);
            }
            _document.Reset(initialText);
        }

        public StreamTickResult Tick(TimeSpan now)
        {
            _lastNow = now;

            string ingress = null;
            var completeNow = false;
            lock (_ingressLock)
            {
                if (_ingress.Length > 0)
                {
                    ingress = _ingress.ToString();
                    _ingress.Clear();
                    if (_ingress.Capacity > IngressShrinkThreshold)
                    {
                        _ingress.Capacity = IngressShrinkTarget;
                    }
                }
                if (_completeQueued && !_completeRequested)
                {
                    _completeRequested = true;
                    completeNow = true;
                }
            }

            var appended = 0;
            if (_options.Smooth)
            {
                if (ingress != null)
                {
                    _pacer.Push(ingress, now);
                }
                var revealed = _pacer.Tick(now);
                if (revealed.Length > 0)
                {
                    _document.Append(revealed);
                    appended += revealed.Length;
                }
                if (completeNow)
                {
                    _pacer.Finish(now);
                }
                if (_completeRequested && !_documentCompleted && _pacer.IsDrained)
                {
                    _document.Complete();
                    _documentCompleted = true;
                }
            }
            else
            {
                if (ingress != null)
                {
                    _document.Append(ingress);
                    appended += ingress.Length;
                }
                if (_completeRequested && !_documentCompleted)
                {
                    _document.Complete();
                    _documentCompleted = true;
                }
            }

            return new StreamTickResult
            {
                AppendedChars = appended,
                IsStreaming = !_documentCompleted,
                IsCompleted = _documentCompleted,
            };
        }

        /// <summary>Immediately reveal all pending text (without waiting for pacing).</summary>
        public void Flush()
        {
            var now = _lastNow;
            string ingress = null;
            lock (_ingressLock)
            {
                if (_ingress.Length > 0)
                {
                    ingress = _ingress.ToString();
                    _ingress.Clear();
                }
            }

            if (_options.Smooth)
            {
                if (ingress != null)
                {
                    _pacer.Push(ingress, now);
                }
                var pending = _pacer.Flush(now);
                if (pending.Length > 0)
                {
                    _document.Append(pending);
                }
            }
            else if (ingress != null)
            {
                _document.Append(ingress);
            }
        }
    }
}
