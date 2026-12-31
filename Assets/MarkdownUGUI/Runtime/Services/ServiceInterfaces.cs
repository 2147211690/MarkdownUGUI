using System.Threading;
using System.Threading.Tasks;
using MarkdownUGUI.Rendering;
using TMPro;
using UnityEngine;

namespace MarkdownUGUI.Services
{
    /// <summary>Asynchronous loader used by image blocks and custom async elements.</summary>
    public interface IMarkdownAssetLoader
    {
        Task<Sprite> LoadSpriteAsync(string url, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Optional loader capability: clear a cached failed request so a manual retry can start a fresh load.
    /// Implement on custom loaders that cache failed tasks.
    /// </summary>
    public interface IMarkdownAssetRetryController
    {
        /// <summary>Remove a failed/canceled cached request for url. Return true when an entry was removed.</summary>
        bool ClearFailed(string url);
    }

    /// <summary>Handles a clicked markdown link.</summary>
    public interface IMarkdownLinkHandler
    {
        void Handle(MarkdownLinkTarget target, MarkdownRenderContext context);
    }

    public interface IMarkdownClipboard
    {
        void SetText(string text);
        string GetText();
    }

    /// <summary>Optional syntax highlighter. Return TMP rich text or null to fall back to plain code.</summary>
    public interface IMarkdownSyntaxHighlighter
    {
        string Highlight(string code, string language, MarkdownRenderContext context);
    }

    public interface IMarkdownTextMeasurer
    {
        Vector2 Measure(string richText, float maxWidth, TMP_FontAsset font, float fontSize, FontStyles fontStyle, float lineSpacing, bool wrap);
    }

    public interface IMarkdownLogger
    {
        void LogWarning(string message);
        void LogError(string message);
    }

    public sealed class DefaultMarkdownLinkHandler : IMarkdownLinkHandler
    {
        public void Handle(MarkdownLinkTarget target, MarkdownRenderContext context)
        {
            if (target == null || string.IsNullOrEmpty(target.Url))
            {
                return;
            }
            var url = target.Url;
            if (url.StartsWith("http://", System.StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("https://", System.StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("mailto:", System.StringComparison.OrdinalIgnoreCase))
            {
                Application.OpenURL(url);
            }
        }
    }

    public sealed class DefaultMarkdownClipboard : IMarkdownClipboard
    {
        public void SetText(string text)
        {
            GUIUtility.systemCopyBuffer = text ?? string.Empty;
        }

        public string GetText()
        {
            return GUIUtility.systemCopyBuffer;
        }
    }

    public sealed class DefaultMarkdownLogger : IMarkdownLogger
    {
        public void LogWarning(string message)
        {
            Debug.LogWarning("[MarkdownUGUI] " + message);
        }

        public void LogError(string message)
        {
            Debug.LogError("[MarkdownUGUI] " + message);
        }
    }

    /// <summary>Measures rich text using a hidden scratch TMP_Text owned by the view.</summary>
    public sealed class DefaultMarkdownTextMeasurer : IMarkdownTextMeasurer
    {
        private readonly TextMeshProUGUI _text;

        public DefaultMarkdownTextMeasurer(Transform parent)
        {
            var go = new GameObject("~MarkdownTextMeasurer", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            _text = go.AddComponent<TextMeshProUGUI>();
            _text.spriteAsset = MarkdownUGUI.Theme.MarkdownDefaultAssets.DefaultSpriteAsset;
            _text.raycastTarget = false;
            _text.richText = true;
            _text.enableWordWrapping = true;
            _text.overflowMode = TextOverflowModes.Overflow;
            _text.alignment = TextAlignmentOptions.TopLeft;
            _text.text = string.Empty;
        }

        public Vector2 Measure(string richText, float maxWidth, TMP_FontAsset font, float fontSize, FontStyles fontStyle, float lineSpacing, bool wrap)
        {
            _text.font = font != null ? font : MarkdownUi.ResolveFont(null, null);
            _text.fontSize = fontSize;
            _text.fontStyle = fontStyle;
            _text.lineSpacing = lineSpacing;
            _text.enableWordWrapping = wrap;
            _text.richText = true;
            var width = maxWidth > 0f ? maxWidth : 100000f;
            return _text.GetPreferredValues(richText ?? string.Empty, width, 0f);
        }
    }
}
