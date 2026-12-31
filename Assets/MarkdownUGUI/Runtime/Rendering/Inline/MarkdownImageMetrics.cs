using System.Collections.Generic;
using MarkdownUGUI.Theme;
using TMPro;
using UnityEngine;

namespace MarkdownUGUI.Rendering
{
    /// <summary>Computed size of an image element at a given available width.</summary>
    public struct MarkdownImageLayout
    {
        public float AvailableWidth;
        public float ItemWidth;
        public float ItemHeight;
        public float CaptionHeight;
        public float MarginTop;
        public float MarginBottom;
        public float TotalHeight;
    }

    /// <summary>
    /// Shared image measurement and loaded-sprite aspect cache. Used by MarkdownImageView, inline image layout
    /// and table row-height estimation so all three stay consistent (and update together after async load).
    /// </summary>
    public static class MarkdownImageMetrics
    {
        // url -> aspect ratio (width / height) of the last loaded sprite.
        private static readonly Dictionary<string, float> Aspects = new Dictionary<string, float>();

        public static void RecordSprite(string url, Sprite sprite)
        {
            if (string.IsNullOrEmpty(url) || sprite == null)
            {
                return;
            }
            var rect = sprite.rect;
            if (rect.width <= 0f || rect.height <= 0f)
            {
                return;
            }
            Aspects[url] = rect.width / rect.height;
        }

        public static void ClearCache()
        {
            Aspects.Clear();
        }

        public static bool TryGetAspect(string url, out float aspect)
        {
            aspect = 0f;
            return !string.IsNullOrEmpty(url) && Aspects.TryGetValue(url, out aspect) && aspect > 0.0001f;
        }

        /// <summary>Apply maxWidth, inlineMaxWidth and available width constraints.</summary>
        public static float ResolveAvailableWidth(MarkdownRenderContext context, float width, float inlineMaxWidth)
        {
            var available = Mathf.Max(0f, width);
            var theme = context.Theme.Image;
            if (theme.maxWidth > 0f)
            {
                available = Mathf.Min(available, theme.maxWidth);
            }
            if (inlineMaxWidth > 0f)
            {
                available = Mathf.Min(available, inlineMaxWidth);
            }
            return available;
        }

        public static MarkdownImageLayout Measure(
            MarkdownRenderContext context,
            string url,
            string alt,
            string title,
            float availableWidth,
            float marginTop,
            float marginBottom,
            bool showCaption)
        {
            var theme = context.Theme.Image;
            var available = Mathf.Max(0f, availableWidth);
            float itemWidth;
            float itemHeight;
            if (TryGetAspect(url, out var aspect))
            {
                itemWidth = available;
                itemHeight = itemWidth / aspect;
                if (theme.maxHeight > 0f && itemHeight > theme.maxHeight)
                {
                    itemHeight = theme.maxHeight;
                    itemWidth = itemHeight * aspect;
                }
            }
            else
            {
                var defaultAspect = theme.defaultAspectRatio > 0.01f ? theme.defaultAspectRatio : 16f / 9f;
                itemWidth = available;
                itemHeight = itemWidth / defaultAspect;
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

            var captionText = showCaption
                ? (!string.IsNullOrEmpty(title) ? title : alt)
                : null;
            var captionHeight = 0f;
            if (!string.IsNullOrEmpty(captionText))
            {
                var captionSize = context.TextMeasurer.Measure(
                    MarkdownUi.Noparse(captionText),
                    Mathf.Max(1f, itemWidth),
                    MarkdownUi.ResolveFont(context.Theme.Text.font, context.Logger),
                    theme.captionFontSize,
                    FontStyles.Normal,
                    4f,
                    true);
                captionHeight = float.IsNaN(captionSize.y) || captionSize.y < 0f ? 0f : captionSize.y;
            }

            var content = marginTop + itemHeight + marginBottom;
            if (!string.IsNullOrEmpty(captionText))
            {
                content += 4f + captionHeight;
            }

            return new MarkdownImageLayout
            {
                AvailableWidth = available,
                ItemWidth = itemWidth,
                ItemHeight = itemHeight,
                CaptionHeight = captionHeight,
                MarginTop = marginTop,
                MarginBottom = marginBottom,
                TotalHeight = content,
            };
        }
    }
}
