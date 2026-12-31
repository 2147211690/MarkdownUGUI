using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using MarkdownUGUI.Core.Healing;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Core.Pacing;
using MarkdownUGUI.Core.Parsing;
using MarkdownUGUI.Core.Streaming;
using MarkdownUGUI.Plugins;
using MarkdownUGUI.Rendering;
using MarkdownUGUI.Theme;
using UnityEngine;
using UnityEngine.UI;

namespace MarkdownUGUI
{
    internal static class MarkdownTime
    {
        private static readonly Stopwatch Clock = Stopwatch.StartNew();
        public static TimeSpan Now => Clock.Elapsed;
    }

    /// <summary>
    /// UGUI markdown view. Drives the streaming controller, applies immutable snapshots through diffed block views
    /// and lays them out manually. Put it on the content RectTransform of a ScrollRect.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class MarkdownView : MonoBehaviour
    {
        [SerializeField] private MarkdownTheme _theme;
        [SerializeField] private bool _followTail = true;

        private MarkdownStreamController _streamController;
        private MarkdownRenderContext _context;
        private MarkdownRendererRegistry _registry;
        private BlockViewCollection _root;
        private RectTransform _contentRoot;
        private RectTransform _rect;
        private Image _background;
        private Image _caret;
        private ScrollRect _scrollRect;
        private bool _scrollRectCached;

        private bool _initialized;
        private long _appliedVersion = long.MinValue;
        private IReadOnlyList<MarkdownBlock> _appliedBlocks = Array.Empty<MarkdownBlock>();
        private bool _appliedComplete = true;
        private bool _layoutDirty = true;
        private float _lastWidth = -1f;
        private float _contentHeight;
        private bool _streamCompletedRaised;
        private readonly ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();

        public MarkdownTheme Theme
        {
            get
            {
                EnsureInitialized();
                return ResolveTheme();
            }
            set
            {
                EnsureInitialized();
                var next = value != null ? value : MarkdownTheme.Default;
                var current = ResolveTheme();
                if (ReferenceEquals(current, next))
                {
                    return;
                }
                UnsubscribeTheme(current);
                _theme = value;
                SubscribeTheme(next);
                _context.Theme = next;
                ApplyThemeToViews();
            }
        }

        public MarkdownRendererRegistry Renderers
        {
            get
            {
                EnsureInitialized();
                return _registry;
            }
        }

        public MarkdownRenderContext Context
        {
            get
            {
                EnsureInitialized();
                return _context;
            }
        }

        public MarkdownParserOptions ParserOptions { get; private set; } = MarkdownParserOptions.CreateDefault();

        public MarkdownStreamOptions StreamOptions => _streamOptions;
        private MarkdownStreamOptions _streamOptions;

        public bool FollowTail
        {
            get { return _followTail; }
            set { _followTail = value; }
        }

        public float ContentHeight => _contentHeight;

        public bool IsStreaming
        {
            get { return _streamController != null && _streamController.IsStreaming; }
        }

        public IReadOnlyList<MarkdownBlock> AppliedBlocks => _appliedBlocks;

        public IReadOnlyList<MarkdownBlockView> BlockViews
        {
            get
            {
                EnsureInitialized();
                return _root.Views;
            }
        }

        public event Action<MarkdownLinkTarget> LinkClicked;
        public event Action<MarkdownDocumentSnapshot> SnapshotApplied;
        public event Action StreamCompleted;

        private void Awake()
        {
            EnsureInitialized();
        }

        private MarkdownTheme ResolveTheme()
        {
            return _theme != null ? _theme : MarkdownTheme.Default;
        }

        public void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }
            _initialized = true;
            _rect = transform as RectTransform;
            if (_rect == null)
            {
                _rect = gameObject.AddComponent<RectTransform>();
            }
            if (_theme != null)
            {
                _theme.EnsureDefaults();
            }
            var theme = ResolveTheme();
            _registry = MarkdownRendererRegistry.CreateDefault();
            _streamOptions = new MarkdownStreamOptions
            {
                ParserOptions = ParserOptions,
                HealOptions = new StreamHealOptions(),
                PacingOptions = new StreamPacerOptions(),
                Smooth = true,
            };
            _streamController = new MarkdownStreamController(_streamOptions);
            _context = new MarkdownRenderContext(this, theme, _registry);
            SubscribeTheme(theme);
            EnsureVisualChildren(theme);
            _layoutDirty = true;
        }

        private void EnsureVisualChildren(MarkdownTheme theme)
        {
            if (_contentRoot != null)
            {
                return;
            }
            _background = MarkdownUi.CreateImage("Background", transform, theme.DocumentTheme.backgroundColor);
            _background.raycastTarget = false;
            _background.rectTransform.SetAsFirstSibling();

            _contentRoot = MarkdownUi.CreateRect("Content", transform);
            _root = new BlockViewCollection(_contentRoot, 0f);

            _caret = MarkdownUi.CreateImage("Caret", _contentRoot, theme.Streaming.caretColor);
            _caret.raycastTarget = false;
            _caret.gameObject.SetActive(false);
            _caret.rectTransform.SetAsLastSibling();
        }

        private void SubscribeTheme(MarkdownTheme theme)
        {
            if (theme != null)
            {
                theme.EnsureDefaults();
                theme.Changed += OnThemeChangedEvent;
            }
        }

        private void UnsubscribeTheme(MarkdownTheme theme)
        {
            if (theme != null)
            {
                theme.Changed -= OnThemeChangedEvent;
            }
        }

        private void OnThemeChangedEvent()
        {
            ApplyThemeToViews();
        }

        public void ApplyThemeToViews()
        {
            EnsureInitialized();
            var theme = ResolveTheme();
            theme.EnsureDefaults();
            _context.Theme = theme;
            if (_root != null)
            {
                _root.ApplyTheme(_context);
            }
            _layoutDirty = true;
        }

        // ------------------------------------------------------------------ streaming API

        public void Push(string text)
        {
            EnsureInitialized();
            _streamController.Push(text);
            _streamCompletedRaised = false;
        }

        public void Complete()
        {
            EnsureInitialized();
            _streamController.Complete();
        }

        /// <summary>Replace content with a complete markdown document (parsed on the worker, applied when ready).</summary>
        public void SetMarkdown(string markdown)
        {
            EnsureInitialized();
            ClearViews();
            _streamCompletedRaised = false;
            _streamController.LoadStatic(markdown);
        }

        /// <summary>Clear the visible content and reset the streaming controller for a new stream.</summary>
        public void Clear()
        {
            EnsureInitialized();
            ClearViews();
            _streamCompletedRaised = false;
            _streamController.Reset();
            _appliedVersion = Math.Max(_appliedVersion, _streamController.Document.Latest.Version);
        }

        public void Reset()
        {
            Clear();
        }

        /// <summary>Immediately reveal all pending streaming text.</summary>
        public void Flush()
        {
            EnsureInitialized();
            _streamController.Flush();
        }

        public void InstallPlugin(IMarkdownPlugin plugin)
        {
            EnsureInitialized();
            if (plugin == null)
            {
                return;
            }
            var builder = new MarkdownPluginBuilder(this);
            plugin.Configure(builder);
            ApplyThemeToViews();
            RecreateStreamController();
            Rebuild();
        }

        private void RecreateStreamController()
        {
            _streamOptions = new MarkdownStreamOptions
            {
                ParserOptions = ParserOptions,
                HealOptions = _streamOptions != null ? _streamOptions.HealOptions : new StreamHealOptions(),
                PacingOptions = _streamOptions != null ? _streamOptions.PacingOptions : new StreamPacerOptions(),
                Smooth = _streamOptions == null || _streamOptions.Smooth,
            };
            _streamController = new MarkdownStreamController(_streamOptions);
            _appliedVersion = long.MinValue;
            ClearViews();
            _streamCompletedRaised = false;
        }

        /// <summary>Re-render the current snapshot (after changing renderers or theme).</summary>
        public void Rebuild()
        {
            EnsureInitialized();
            ClearViews();
            _appliedVersion = long.MinValue;
            _layoutDirty = true;
        }

        private void ClearViews()
        {
            if (_root != null)
            {
                _root.Clear(_context);
            }
            _appliedBlocks = Array.Empty<MarkdownBlock>();
            _appliedComplete = true;
            _contentHeight = 0f;
            _layoutDirty = true;
            if (_caret != null)
            {
                _caret.gameObject.SetActive(false);
            }
            if (_rect != null)
            {
                _rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 0f);
            }
        }

        // ------------------------------------------------------------------ update loop

        private void Update()
        {
            EnsureInitialized();
            ProcessMainThreadQueue();
            _streamController.Tick(MarkdownTime.Now);

            var latest = _streamController.Document.Latest;
            if (latest != null && latest.Version > _appliedVersion)
            {
                ApplySnapshot(latest);
            }

            var width = GetAvailableWidth();
            if (!Mathf.Approximately(width, _lastWidth))
            {
                _lastWidth = width;
                _layoutDirty = true;
            }
            if (_layoutDirty)
            {
                RebuildLayout(width);
            }
            UpdateCaret();
            if (!_streamCompletedRaised && _streamController.IsCompleted && latest != null && latest.IsComplete
                && latest.Version == _streamController.Document.Version && _appliedVersion == latest.Version)
            {
                _streamCompletedRaised = true;
                RaiseStreamCompleted();
            }
        }

        private void ApplySnapshot(MarkdownDocumentSnapshot snapshot)
        {
            _appliedVersion = snapshot.Version;
            _appliedBlocks = snapshot.Blocks ?? Array.Empty<MarkdownBlock>();
            _appliedComplete = snapshot.IsComplete;
            _layoutDirty = true;
            var handler = SnapshotApplied;
            if (handler != null)
            {
                try
                {
                    handler(snapshot);
                }
                catch (Exception ex)
                {
                    if (_context != null && _context.Logger != null)
                    {
                        _context.Logger.LogError("SnapshotApplied handler failed: " + ex);
                    }
                }
            }
        }

        private void RaiseStreamCompleted()
        {
            var handler = StreamCompleted;
            if (handler != null)
            {
                try
                {
                    handler();
                }
                catch (Exception ex)
                {
                    if (_context != null && _context.Logger != null)
                    {
                        _context.Logger.LogError("StreamCompleted handler failed: " + ex);
                    }
                }
            }
        }

        private float GetAvailableWidth()
        {
            var width = _rect != null ? _rect.rect.width : 0f;
            if (width <= 0.01f && transform.parent is RectTransform parent)
            {
                width = parent.rect.width;
            }
            if (width <= 0.01f)
            {
                width = 800f;
            }
            return width;
        }

        private void RebuildLayout(float width)
        {
            if (_root == null || _context == null)
            {
                return;
            }
            var theme = ResolveTheme();
            var doc = theme.DocumentTheme;
            _root.Spacing = theme.Spacing.blockSpacing;
            var innerAvailable = Mathf.Max(1f, width - doc.paddingLeft - doc.paddingRight);
            var contentWidth = innerAvailable;
            var offsetX = 0f;
            if (doc.maxWidth > 0f && contentWidth > doc.maxWidth)
            {
                contentWidth = doc.maxWidth;
                offsetX = (innerAvailable - contentWidth) * 0.5f;
            }

            var height = _root.Apply(_appliedBlocks, contentWidth, _context, !_appliedComplete);
            if (float.IsNaN(height) || height < 0f)
            {
                height = 0f;
            }
            var totalHeight = doc.paddingTop + height + doc.paddingBottom;
            _contentHeight = totalHeight;

            if (_background != null)
            {
                var hasBackground = doc.backgroundColor.a > 0.001f;
                _background.gameObject.SetActive(hasBackground);
                if (hasBackground)
                {
                    _background.color = doc.backgroundColor;
                    MarkdownUi.PlaceTopLeft(_background.rectTransform, 0f, 0f, width, totalHeight);
                    _background.rectTransform.SetAsFirstSibling();
                }
            }

            MarkdownUi.PlaceTopLeft(_contentRoot, doc.paddingLeft + offsetX, doc.paddingTop, contentWidth, height);
            if (Mathf.Abs(_rect.rect.height - totalHeight) > 0.001f)
            {
                _rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, totalHeight);
            }
            _layoutDirty = false;

            if (_followTail && !_appliedComplete)
            {
                ScrollToBottom();
            }
        }

        private void ScrollToBottom()
        {
            if (!_scrollRectCached)
            {
                _scrollRectCached = true;
                _scrollRect = GetComponentInParent<ScrollRect>();
            }
            if (_scrollRect != null)
            {
                _scrollRect.verticalNormalizedPosition = 0f;
            }
        }

        private void UpdateCaret()
        {
            if (_caret == null || _context == null || ResolveTheme() == null)
            {
                return;
            }
            var theme = ResolveTheme().Streaming;
            var show = theme.showCaret && IsStreaming;
            if (!show)
            {
                if (_caret.gameObject.activeSelf)
                {
                    _caret.gameObject.SetActive(false);
                }
                return;
            }
            if (!_caret.gameObject.activeSelf)
            {
                _caret.gameObject.SetActive(true);
            }
            _caret.color = theme.caretColor;
            var y = _contentRoot != null ? _contentRoot.rect.height : 0f;
            var views = _root.Views;
            if (views.Count > 0)
            {
                var last = views[views.Count - 1];
                if (last != null)
                {
                    var lastRect = last.Rect;
                    y = -lastRect.anchoredPosition.y + lastRect.sizeDelta.y;
                }
            }
            var width = Mathf.Max(1f, theme.caretWidth);
            var height = Mathf.Max(1f, theme.caretHeight);
            MarkdownUi.PlaceTopLeft(_caret.rectTransform, 0f, y, width, height);
            _caret.rectTransform.SetAsLastSibling();
            var interval = Mathf.Max(0.1f, theme.caretBlinkInterval);
            var phase = (float)(MarkdownTime.Now.TotalSeconds % (interval * 2.0));
            _caret.enabled = phase < interval;
        }

        // ------------------------------------------------------------------ main thread queue

        public void EnqueueMainThread(Action action)
        {
            if (action != null)
            {
                _mainThreadQueue.Enqueue(action);
            }
        }

        private void ProcessMainThreadQueue()
        {
            Action action;
            while (_mainThreadQueue.TryDequeue(out action))
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    if (_context != null && _context.Logger != null)
                    {
                        _context.Logger.LogError("Main thread callback failed: " + ex);
                    }
                }
            }
        }

        public void RequestRelayout()
        {
            _layoutDirty = true;
        }

        public void RaiseLinkClicked(MarkdownLinkTarget target)
        {
            var handler = LinkClicked;
            if (handler != null)
            {
                try
                {
                    handler(target);
                }
                catch (Exception ex)
                {
                    if (_context != null && _context.Logger != null)
                    {
                        _context.Logger.LogError("LinkClicked handler failed: " + ex);
                    }
                }
            }
        }

        private void OnRectTransformDimensionsChange()
        {
            if (!_initialized)
            {
                return;
            }
            // Changing this document's own height (from RebuildLayout) must not schedule another layout;
            // only a width change requires re-measuring blocks.
            var width = GetAvailableWidth();
            if (!Mathf.Approximately(width, _lastWidth))
            {
                _layoutDirty = true;
            }
        }

        private void OnDestroy()
        {
            UnsubscribeTheme(ResolveTheme());
            if (_context != null && _context.ViewPool != null)
            {
                _context.ViewPool.DestroyAll();
            }
            while (_mainThreadQueue.TryDequeue(out _))
            {
            }
        }
    }
}
