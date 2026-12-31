using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using MarkdownUGUI.Services;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MarkdownUGUI.Rendering
{
    /// <summary>
    /// Async image element used inside inline flows (paragraphs, headings and table cells).
    /// Images are inline-level Markdown nodes (LinkInline with IsImage); there is no dedicated image block.
    /// </summary>
    public sealed class MarkdownImageView : MonoBehaviour
    {
        private enum LoadState
        {
            Loading,
            Loaded,
            Failed,
        }

        private Image _image;
        private Image _placeholderBackground;
        private TextMeshProUGUI _placeholderText;
        private TextMeshProUGUI _captionText;
        private Sprite _sprite;
        private LoadState _state = LoadState.Loading;
        private string _error;
        private string _url = string.Empty;
        private string _alt = string.Empty;
        private string _title = string.Empty;
        private MarkdownRenderContext _context;
        private CancellationTokenSource _asyncCts;
        private int _bindVersion;
        private MarkdownClickable _retryClickable;
        private float _lastMeasuredWidth = float.NaN;
        private float _lastMeasuredHeight = float.NaN;

        // Optional overrides used by inline flows / table cells; NaN means follow the image theme.
        private float _marginTopOverride = float.NaN;
        private float _marginBottomOverride = float.NaN;
        private float _maxWidthOverride;
        private bool? _showCaptionOverride;

        public string Url => _url;
        public string Alt => _alt;
        public string Title => _title;
        public RectTransform Rect => (RectTransform)transform;

        internal void ConfigurePresentation(float marginTop, float marginBottom, float maxWidthOverride, bool showCaption)
        {
            _marginTopOverride = marginTop;
            _marginBottomOverride = marginBottom;
            _maxWidthOverride = maxWidthOverride;
            _showCaptionOverride = showCaption;
            if (_context != null && _image != null)
            {
                ApplyThemeToContent(_context);
            }
        }

        internal void ApplyTheme(MarkdownRenderContext context)
        {
            if (context == null)
            {
                return;
            }
            _context = context;
            if (_image != null)
            {
                ApplyThemeToContent(context);
            }
        }

        public void Bind(string url, string alt, string title, MarkdownRenderContext context)
        {
            CancelAsync();
            EnsureComponents();
            _context = context;
            _url = url ?? string.Empty;
            _alt = alt ?? string.Empty;
            _title = title ?? string.Empty;
            _sprite = null;
            _error = null;
            _state = string.IsNullOrEmpty(_url) ? LoadState.Failed : LoadState.Loading;
            _lastMeasuredWidth = float.NaN;
            _lastMeasuredHeight = float.NaN;
            ApplyThemeToContent(context);
            if (_state != LoadState.Loading)
            {
                return;
            }
            _asyncCts = new CancellationTokenSource();
            StartLoad(_asyncCts.Token, ++_bindVersion);
        }

        public void Recycle()
        {
            CancelAsync();
            _sprite = null;
            _error = null;
            _state = LoadState.Loading;
            if (_image != null)
            {
                _image.sprite = null;
                _image.enabled = false;
            }
        }

        private void OnDestroy()
        {
            CancelAsync();
        }

        private void CancelAsync()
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

        private float ResolveMarginTop(MarkdownRenderContext context)
        {
            return float.IsNaN(_marginTopOverride) ? context.Theme.Image.marginTop : _marginTopOverride;
        }

        private float ResolveMarginBottom(MarkdownRenderContext context)
        {
            return float.IsNaN(_marginBottomOverride) ? context.Theme.Image.marginBottom : _marginBottomOverride;
        }

        private bool ResolveShowCaption(MarkdownRenderContext context)
        {
            return _showCaptionOverride ?? context.Theme.Image.showCaption;
        }

        private void EnsureComponents()
        {
            if (_image != null)
            {
                return;
            }
            _placeholderBackground = MarkdownUi.CreateImage("Placeholder", transform, Color.gray);
            _placeholderBackground.raycastTarget = false;
            _retryClickable = _placeholderBackground.gameObject.AddComponent<MarkdownClickable>();
            _retryClickable.OnClick = Retry;
            _placeholderText = MarkdownUi.CreateText("PlaceholderText", transform);
            _image = MarkdownUi.CreateImage("Image", transform, Color.white);
            _image.preserveAspect = false;
            _captionText = MarkdownUi.CreateText("Caption", transform);
            _captionText.gameObject.SetActive(false);
        }

        private void ApplyThemeToContent(MarkdownRenderContext context)
        {
            if (context == null)
            {
                return;
            }
            var theme = context.Theme.Image;
            var baseStyle = context.Theme.Text;
            _placeholderBackground.color = theme.placeholderBackgroundColor;
            MarkdownUi.ApplyTextTheme(
                _placeholderText,
                baseStyle,
                context.Logger,
                colorOverride: theme.placeholderTextColor,
                fontSizeOverride: theme.placeholderFontSize,
                fontStyleOverride: FontStyles.Normal,
                alignmentOverride: TextAlignmentOptions.Center,
                lineSpacingOverride: 4f,
                wrapOverride: true);
            MarkdownUi.ApplyTextTheme(
                _captionText,
                baseStyle,
                context.Logger,
                colorOverride: theme.captionColor,
                fontSizeOverride: theme.captionFontSize,
                fontStyleOverride: FontStyles.Normal,
                alignmentOverride: TextAlignmentOptions.TopLeft,
                lineSpacingOverride: 4f,
                wrapOverride: true);
            UpdateContentState(context);
        }

        private void UpdateContentState(MarkdownRenderContext context)
        {
            if (_image == null || context == null)
            {
                return;
            }
            var theme = context.Theme.Image;
            var loaded = _state == LoadState.Loaded && _sprite != null;
            var showPlaceholder = !loaded;
            _placeholderBackground.gameObject.SetActive(showPlaceholder);
            _placeholderText.gameObject.SetActive(showPlaceholder);
            _image.enabled = loaded;
            _image.sprite = loaded ? _sprite : null;

            if (showPlaceholder)
            {
                if (_state == LoadState.Failed)
                {
                    var detail = !string.IsNullOrEmpty(_error) ? _error
                        : (!string.IsNullOrEmpty(_url) ? _url : "missing url");
                    var format = string.IsNullOrEmpty(theme.errorText) ? "{0}" : theme.errorText;
                    string message;
                    try
                    {
                        message = string.Format(CultureInfo.InvariantCulture, format, detail);
                    }
                    catch (FormatException)
                    {
                        message = format + " " + detail;
                    }
                    if (!string.IsNullOrEmpty(_url) && !string.IsNullOrEmpty(theme.retryHint))
                    {
                        message += theme.retryHint;
                    }
                    _placeholderText.text = message;
                }
                else
                {
                    _placeholderText.text = theme.loadingText ?? string.Empty;
                }
            }
            var canRetry = _state == LoadState.Failed && !string.IsNullOrEmpty(_url);
            _placeholderBackground.raycastTarget = canRetry;
            if (_retryClickable != null)
            {
                _retryClickable.Interactable = canRetry;
            }

            var showCaption = ResolveShowCaption(context)
                && (!string.IsNullOrEmpty(_title) || !string.IsNullOrEmpty(_alt));
            _captionText.gameObject.SetActive(showCaption);
            if (showCaption)
            {
                _captionText.text = MarkdownUi.Noparse(!string.IsNullOrEmpty(_title) ? _title : _alt);
            }
        }

        private void StartLoad(CancellationToken token, int version)
        {
            var context = _context;
            var loader = context != null ? context.Assets : null;
            if (loader == null)
            {
                ApplyFailure("no asset loader");
                return;
            }
            var url = _url;
            Task<Sprite> task;
            try
            {
                task = loader.LoadSpriteAsync(url, token);
            }
            catch (Exception ex)
            {
                ApplyFailure(ex != null ? ex.Message : "load failed");
                return;
            }
            if (task == null)
            {
                ApplyFailure("empty task");
                return;
            }
            if (task.IsCompleted)
            {
                ApplyTaskResult(task, token, version, url);
                return;
            }
            task.ContinueWith(t =>
            {
                var view = context != null ? context.View : null;
                if (view == null || token.IsCancellationRequested)
                {
                    return;
                }
                view.EnqueueMainThread(() => ApplyTaskResult(t, token, version, url));
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        private void ApplyTaskResult(Task<Sprite> task, CancellationToken token, int version, string url)
        {
            if (this == null || token.IsCancellationRequested || version != _bindVersion)
            {
                return;
            }
            if (task.IsCanceled)
            {
                return;
            }
            if (task.IsFaulted)
            {
                var ex = task.Exception != null ? task.Exception.GetBaseException() : null;
                ApplyFailure(ex != null ? ex.Message : "load failed");
                return;
            }
            var sprite = task.Result;
            if (sprite == null)
            {
                ApplyFailure("empty sprite");
                return;
            }
            _sprite = sprite;
            _state = LoadState.Loaded;
            MarkdownImageMetrics.RecordSprite(url, sprite);
            UpdateContentState(_context);
            OnVisualStateChanged();
        }

        /// <summary>Manually retry a failed image load (also wired to clicking the failed placeholder).</summary>
        public void Retry()
        {
            if (_state != LoadState.Failed || _context == null || string.IsNullOrEmpty(_url))
            {
                return;
            }
            var loader = _context.Assets;
            if (loader == null)
            {
                return;
            }
            var retryController = loader as IMarkdownAssetRetryController;
            if (retryController != null)
            {
                retryController.ClearFailed(_url);
            }
            CancelAsync();
            _sprite = null;
            _error = null;
            _state = LoadState.Loading;
            UpdateContentState(_context);
            OnVisualStateChanged();
            _asyncCts = new CancellationTokenSource();
            StartLoad(_asyncCts.Token, ++_bindVersion);
        }

        private void ApplyFailure(string error)
        {
            _state = LoadState.Failed;
            _error = error;
            UpdateContentState(_context);
            OnVisualStateChanged();
        }

        /// <summary>Only invalidate document/table layout when the rendered image dimensions actually changed.</summary>
        private void OnVisualStateChanged()
        {
            if (_context == null || float.IsNaN(_lastMeasuredWidth))
            {
                return;
            }
            var oldHeight = _lastMeasuredHeight;
            Measure(_lastMeasuredWidth, _context);
            if (float.IsNaN(oldHeight) || Mathf.Abs(_lastMeasuredHeight - oldHeight) > 0.5f)
            {
                RequestRelayout();
            }
        }

        private void RequestRelayout()
        {
            var parent = transform.parent;
            var blockView = parent != null ? parent.GetComponentInParent<MarkdownBlockView>() : null;
            while (blockView != null)
            {
                blockView.InvalidateMeasure();
                var nextParent = blockView.transform.parent;
                blockView = nextParent != null ? nextParent.GetComponentInParent<MarkdownBlockView>() : null;
            }
            if (_context != null && _context.View != null)
            {
                _context.View.RequestRelayout();
            }
        }

        public float Measure(float width, MarkdownRenderContext context)
        {
            EnsureComponents();
            if (context == null)
            {
                context = _context;
            }
            if (context == null)
            {
                return 0f;
            }
            var theme = context.Theme.Image;
            var marginTop = ResolveMarginTop(context);
            var marginBottom = ResolveMarginBottom(context);
            var captionText = ResolveShowCaption(context) && (!string.IsNullOrEmpty(_title) || !string.IsNullOrEmpty(_alt))
                ? (!string.IsNullOrEmpty(_title) ? _title : _alt)
                : null;
            var showCaption = !string.IsNullOrEmpty(captionText);
            var available = MarkdownImageMetrics.ResolveAvailableWidth(context, width, _maxWidthOverride);
            var layout = MarkdownImageMetrics.Measure(context, _url, _alt, _title, available, marginTop, marginBottom, showCaption);
            _lastMeasuredWidth = width;
            _lastMeasuredHeight = layout.TotalHeight;
            var loaded = _state == LoadState.Loaded && _sprite != null;

            var x = 0f;
            if (theme.alignment == MarkdownUGUI.Theme.ImageAlignment.Center)
            {
                x = (width - layout.ItemWidth) * 0.5f;
            }
            else if (theme.alignment == MarkdownUGUI.Theme.ImageAlignment.Right)
            {
                x = width - layout.ItemWidth;
            }
            MarkdownUi.PlaceTopLeft(_image.rectTransform, x, marginTop, layout.ItemWidth, layout.ItemHeight);
            MarkdownUi.PlaceTopLeft(_placeholderBackground.rectTransform, x, marginTop, layout.ItemWidth, layout.ItemHeight);
            MarkdownUi.PlaceTopLeft(_placeholderText.rectTransform, x + 8f, marginTop + 8f,
                Mathf.Max(0f, layout.ItemWidth - 16f), Mathf.Max(0f, layout.ItemHeight - 16f));
            if (loaded)
            {
                _image.enabled = true;
            }
            if (_captionText.gameObject.activeSelf)
            {
                MarkdownUi.PlaceTopLeft(_captionText.rectTransform, x, marginTop + layout.ItemHeight + 4f,
                    layout.ItemWidth, layout.CaptionHeight);
            }
            return layout.TotalHeight;
        }
    }
}
