using System;
using System.Globalization;
using System.Threading;
using MarkdownUGUI.Core.Model;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MarkdownUGUI.Rendering
{
    public sealed class ImageBlockView : MarkdownBlockView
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

        private void EnsureComponents()
        {
            if (_image != null)
            {
                return;
            }
            _placeholderBackground = MarkdownUi.CreateImage("Placeholder", transform, Color.gray);
            _placeholderText = MarkdownUi.CreateText("PlaceholderText", transform);
            _image = MarkdownUi.CreateImage("Image", transform, Color.white);
            _image.preserveAspect = false;
            _captionText = MarkdownUi.CreateText("Caption", transform);
            _captionText.gameObject.SetActive(false);
        }

        private void ApplyThemeToContent(MarkdownRenderContext context)
        {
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
            if (_image == null)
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
                    var block = Node as ImageBlock;
                    var detail = !string.IsNullOrEmpty(_error) ? _error
                        : (block != null && !string.IsNullOrEmpty(block.Url) ? block.Url : "missing url");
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
                    _placeholderText.text = message;
                }
                else
                {
                    _placeholderText.text = theme.loadingText ?? string.Empty;
                }
            }

            var captionBlock = Node as ImageBlock;
            var showCaption = theme.showCaption && captionBlock != null
                && (!string.IsNullOrEmpty(captionBlock.Title) || !string.IsNullOrEmpty(captionBlock.Alt));
            _captionText.gameObject.SetActive(showCaption);
            if (showCaption)
            {
                _captionText.text = MarkdownUi.Noparse(!string.IsNullOrEmpty(captionBlock.Title) ? captionBlock.Title : captionBlock.Alt);
            }
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            EnsureComponents();
            _sprite = null;
            _error = null;
            var imageBlock = node as ImageBlock;
            _state = imageBlock == null || string.IsNullOrEmpty(imageBlock.Url) ? LoadState.Failed : LoadState.Loading;
            ApplyThemeToContent(context);
        }

        protected override void OnActivateAsync(CancellationToken cancellationToken)
        {
            if (_state != LoadState.Loading || Context == null || !(Node is ImageBlock block))
            {
                return;
            }
            var loader = Context.Assets;
            if (loader == null)
            {
                _state = LoadState.Failed;
                _error = "no asset loader";
                UpdateContentState(Context);
                RequestRelayout();
                return;
            }
            var url = block.Url;
            RunAsync(
                token => loader.LoadSpriteAsync(url, token),
                sprite =>
                {
                    if (sprite == null)
                    {
                        _state = LoadState.Failed;
                        _error = "empty sprite";
                    }
                    else
                    {
                        _sprite = sprite;
                        _state = LoadState.Loaded;
                    }
                    UpdateContentState(Context);
                    RequestRelayout();
                },
                ex =>
                {
                    _state = LoadState.Failed;
                    _error = ex != null ? ex.Message : "load failed";
                    UpdateContentState(Context);
                    RequestRelayout();
                });
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            EnsureComponents();
            var theme = context.Theme.Image;
            var available = Mathf.Max(0f, width);
            if (theme.maxWidth > 0f)
            {
                available = Mathf.Min(available, theme.maxWidth);
            }

            var loaded = _state == LoadState.Loaded && _sprite != null;
            float itemWidth;
            float itemHeight;
            if (loaded)
            {
                var sw = _sprite.rect.width > 0f ? _sprite.rect.width : 1f;
                var sh = _sprite.rect.height > 0f ? _sprite.rect.height : 1f;
                itemWidth = available;
                itemHeight = itemWidth * (sh / sw);
                if (theme.maxHeight > 0f && itemHeight > theme.maxHeight)
                {
                    itemHeight = theme.maxHeight;
                    itemWidth = itemHeight * (sw / sh);
                }
            }
            else
            {
                var aspect = theme.defaultAspectRatio > 0.01f ? theme.defaultAspectRatio : 16f / 9f;
                itemWidth = available;
                itemHeight = itemWidth / aspect;
                if (theme.maxHeight > 0f)
                {
                    itemHeight = Mathf.Min(itemHeight, theme.maxHeight);
                }
                itemHeight = Mathf.Max(itemHeight, 44f);
                if (itemHeight > 44f && itemHeight < 47f)
                {
                    itemHeight = 44f;
                }
            }

            var x = 0f;
            if (theme.alignment == MarkdownUGUI.Theme.ImageAlignment.Center)
            {
                x = (width - itemWidth) * 0.5f;
            }
            else if (theme.alignment == MarkdownUGUI.Theme.ImageAlignment.Right)
            {
                x = width - itemWidth;
            }

            var y = theme.marginTop;
            if (loaded)
            {
                MarkdownUi.PlaceTopLeft(_image.rectTransform, x, y, itemWidth, itemHeight);
            }
            else
            {
                MarkdownUi.PlaceTopLeft(_placeholderBackground.rectTransform, x, y, itemWidth, itemHeight);
                MarkdownUi.PlaceTopLeft(_placeholderText.rectTransform, x + 8f, y + 8f, Mathf.Max(0f, itemWidth - 16f), Mathf.Max(0f, itemHeight - 16f));
            }
            y += itemHeight;

            if (_captionText.gameObject.activeSelf)
            {
                var captionHeight = MarkdownUi.MeasurePreferredHeight(_captionText, _captionText.text, Mathf.Max(1f, width));
                if (float.IsNaN(captionHeight) || captionHeight < 0f)
                {
                    captionHeight = 0f;
                }
                MarkdownUi.PlaceTopLeft(_captionText.rectTransform, x, y + 4f, itemWidth, captionHeight);
                y += 4f + captionHeight;
            }

            return y + theme.marginBottom;
        }

        protected override void OnThemeChanged()
        {
            if (Node == null || Context == null)
            {
                return;
            }
            ApplyThemeToContent(Context);
            RequestRelayout();
        }

        protected override void OnRecycled()
        {
            _sprite = null;
            _error = null;
            if (_image != null)
            {
                _image.sprite = null;
                _image.enabled = false;
            }
        }
    }
}
