using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MarkdownUGUI.Core.Model;
using UnityEngine;

namespace MarkdownUGUI.Rendering
{
    /// <summary>Base class for every block view. Built by a renderer, bound to a node, measured and laid out by BlockViewCollection.</summary>
    public abstract class MarkdownBlockView : MonoBehaviour
    {
        private RectTransform _rect;
        private CancellationTokenSource _asyncCts;
        private int _bindVersion;

        // Layout cache: completed blocks keep their measured height and RectTransform values, so streaming
        // updates only re-measure/re-position the active tail instead of every block in the document.
        private bool _measureDirty = true;
        private float _measuredWidth = float.NaN;
        private float _measuredHeight;

        internal float LayoutX;
        internal float LayoutY;
        internal float LayoutWidth;
        internal float LayoutHeight;
        internal bool HasLayoutRect;

        public MarkdownBlock Node { get; private set; }
        public int Fingerprint { get; private set; }
        public bool IsStreamingTail { get; private set; }
        public string RendererId { get; internal set; } = string.Empty;
        internal string PoolKey { get; set; } = string.Empty;
        public MarkdownRenderContext Context { get; private set; }

        /// <summary>Cached height from the last Measure call (valid until the view is invalidated or width changes).</summary>
        public float CachedHeight => _measuredHeight;

        /// <summary>Diagnostics: how many times this view was actually measured.</summary>
        public int MeasureCount { get; internal set; }

        /// <summary>Diagnostics: how many times this view's RectTransform was written during layout.</summary>
        public int LayoutWriteCount { get; internal set; }

        public RectTransform Rect
        {
            get
            {
                if (_rect == null)
                {
                    _rect = transform as RectTransform;
                    if (_rect == null)
                    {
                        _rect = gameObject.AddComponent<RectTransform>();
                    }
                }
                return _rect;
            }
        }

        protected virtual void Awake()
        {
            _rect = transform as RectTransform;
        }

        /// <summary>Whether this view instance can be rebound to the new block (same renderer id is checked by collection).</summary>
        public virtual bool CanReuseFor(MarkdownBlock block)
        {
            return Node != null && block != null && Node.GetType() == block.GetType();
        }

        public void Bind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            if (node == null)
            {
                throw new ArgumentNullException("node");
            }
            CancelAsync();
            Node = node;
            Fingerprint = node.Fingerprint;
            Context = context;
            IsStreamingTail = isStreamingTail;
            _bindVersion++;
            _measureDirty = true;
            _measuredWidth = float.NaN;
            _measuredHeight = 0f;
            HasLayoutRect = false;
            _asyncCts = new CancellationTokenSource();
            OnBind(node, context, isStreamingTail);
            OnActivateAsync(_asyncCts.Token);
        }

        internal bool NeedsMeasure(float width)
        {
            return _measureDirty || float.IsNaN(_measuredWidth) || !Mathf.Approximately(_measuredWidth, width);
        }

        internal void CommitMeasure(float width, float height)
        {
            _measuredWidth = width;
            _measuredHeight = height;
            _measureDirty = false;
        }

        internal void InvalidateMeasure()
        {
            _measureDirty = true;
            _measuredWidth = float.NaN;
        }

        internal void SetStreamingTail(bool value)
        {
            if (IsStreamingTail == value)
            {
                return;
            }
            IsStreamingTail = value;
            OnStreamingTailChanged(value);
        }

        internal void Recycle()
        {
            CancelAsync();
            try
            {
                OnRecycled();
            }
            catch (Exception ex)
            {
                if (Context != null && Context.Logger != null)
                {
                    Context.Logger.LogError("OnRecycled failed: " + ex);
                }
            }
            Node = null;
            Context = null;
            IsStreamingTail = false;
            _measureDirty = true;
            _measuredWidth = float.NaN;
            _measuredHeight = 0f;
            HasLayoutRect = false;
            gameObject.SetActive(false);
        }

        internal void ApplyTheme(MarkdownRenderContext context)
        {
            if (context != null)
            {
                Context = context;
            }
            OnThemeChanged();
            InvalidateMeasure();
        }

        protected void CancelAsync()
        {
            var cts = _asyncCts;
            _asyncCts = null;
            if (cts != null)
            {
                try
                {
                    cts.Cancel();
                }
                catch
                {
                    // ignore
                }
                cts.Dispose();
            }
            _bindVersion++;
        }

        /// <summary>Measure and lay out child objects; return total height including margins.</summary>
        public abstract float Measure(float width, MarkdownRenderContext context);

        protected virtual void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
        }

        protected virtual void OnActivateAsync(CancellationToken cancellationToken)
        {
        }

        protected virtual void OnThemeChanged()
        {
        }

        protected virtual void OnRecycled()
        {
        }

        protected virtual void OnStreamingTailChanged(bool isTail)
        {
        }

        /// <summary>
        /// Run an async load and apply the result on the main thread. Results are dropped when the view is rebound,
        /// recycled or destroyed before completion.
        /// </summary>
        protected void RunAsync<T>(Func<CancellationToken, Task<T>> load, Action<T> apply, Action<Exception> onError = null)
        {
            var context = Context;
            var cts = _asyncCts;
            if (context == null || cts == null || load == null || apply == null)
            {
                return;
            }
            var token = cts.Token;
            var version = _bindVersion;
            Task<T> task;
            try
            {
                task = load(token);
            }
            catch (Exception ex)
            {
                ReportAsyncError(context, onError, ex);
                return;
            }
            if (task == null)
            {
                return;
            }
            task.ContinueWith(t =>
            {
                var view = context.View;
                if (view == null || token.IsCancellationRequested)
                {
                    return;
                }
                view.EnqueueMainThread(() =>
                {
                    if (this == null || token.IsCancellationRequested || version != _bindVersion)
                    {
                        return;
                    }
                    if (t.IsCanceled)
                    {
                        return;
                    }
                    if (t.IsFaulted)
                    {
                        ReportAsyncError(context, onError, t.Exception != null ? t.Exception.GetBaseException() : new Exception("Async load faulted"));
                        return;
                    }
                    try
                    {
                        apply(t.Result);
                    }
                    catch (Exception ex)
                    {
                        ReportAsyncError(context, null, ex);
                    }
                });
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        private static void ReportAsyncError(MarkdownRenderContext context, Action<Exception> onError, Exception ex)
        {
            if (onError != null)
            {
                try
                {
                    onError(ex);
                    return;
                }
                catch
                {
                    // ignore and fall through to logger
                }
            }
            if (context != null && context.Logger != null)
            {
                context.Logger.LogError("Async element failed: " + ex);
            }
        }

        protected void RequestRelayout()
        {
            MarkMeasureDirtyUpward();
            var context = Context;
            if (context != null && context.View != null)
            {
                context.View.RequestRelayout();
            }
        }

        private void MarkMeasureDirtyUpward()
        {
            var view = this;
            while (view != null)
            {
                view.InvalidateMeasure();
                var parent = view.transform.parent;
                view = parent != null ? parent.GetComponentInParent<MarkdownBlockView>() : null;
            }
        }

        protected virtual void OnDestroy()
        {
            CancelAsync();
        }
    }

    public sealed class MarkdownBlockViewPool
    {
        private readonly Dictionary<string, Stack<MarkdownBlockView>> _pools = new Dictionary<string, Stack<MarkdownBlockView>>();
        private readonly int _maxPerKey;

        public MarkdownBlockViewPool(int maxPerKey = 16)
        {
            _maxPerKey = Math.Max(1, maxPerKey);
        }

        public int Count
        {
            get
            {
                var count = 0;
                foreach (var pair in _pools)
                {
                    count += pair.Value.Count;
                }
                return count;
            }
        }

        public MarkdownBlockView Rent(string key, RectTransform parent)
        {
            if (string.IsNullOrEmpty(key) || !_pools.TryGetValue(key, out var stack))
            {
                return null;
            }
            while (stack.Count > 0)
            {
                var view = stack.Pop();
                if (view == null)
                {
                    continue;
                }
                view.Rect.SetParent(parent, false);
                view.gameObject.SetActive(true);
                return view;
            }
            return null;
        }

        public void Return(MarkdownBlockView view)
        {
            if (view == null)
            {
                return;
            }
            var key = view.PoolKey;
            view.Recycle();
            if (string.IsNullOrEmpty(key))
            {
                DestroyObject(view);
                return;
            }
            if (!_pools.TryGetValue(key, out var stack))
            {
                stack = new Stack<MarkdownBlockView>();
                _pools[key] = stack;
            }
            if (stack.Count >= _maxPerKey)
            {
                DestroyObject(view);
                return;
            }
            view.transform.SetParent(null, false);
            stack.Push(view);
        }

        public void DestroyAll()
        {
            foreach (var pair in _pools)
            {
                while (pair.Value.Count > 0)
                {
                    DestroyObject(pair.Value.Pop());
                }
            }
            _pools.Clear();
        }

        private static void DestroyObject(MarkdownBlockView view)
        {
            if (view == null)
            {
                return;
            }
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(view.gameObject);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(view.gameObject);
            }
        }
    }
}
