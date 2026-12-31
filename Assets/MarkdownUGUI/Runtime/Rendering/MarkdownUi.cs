using MarkdownUGUI.Services;
using MarkdownUGUI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MarkdownUGUI.Rendering
{
    public static class MarkdownUi
    {
        private static TMP_FontAsset _fallbackFont;

        public static TMP_SpriteAsset ResolveSpriteAsset(TMP_SpriteAsset preferred)
        {
            if (preferred != null)
            {
                return preferred;
            }
            return MarkdownDefaultAssets.DefaultSpriteAsset;
        }

        public static TMP_FontAsset ResolveFont(TMP_FontAsset preferred, IMarkdownLogger logger)
        {
            if (preferred != null)
            {
                return preferred;
            }
            var settingsFont = TMP_Settings.defaultFontAsset;
            if (settingsFont != null)
            {
                return settingsFont;
            }
            if (_fallbackFont == null)
            {
                var builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (builtin == null)
                {
                    builtin = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                if (builtin != null)
                {
                    _fallbackFont = TMP_FontAsset.CreateFontAsset(builtin);
                }
                if (_fallbackFont == null && logger != null)
                {
                    logger.LogWarning("No TMP font available. Import TMP Essential Resources or assign a font in MarkdownTheme.Text.font.");
                }
            }
            return _fallbackFont;
        }

        public static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.localScale = Vector3.one;
            rect.localRotation = Quaternion.identity;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        public static RectTransform CreateRect(string name, Transform parent, float x, float y, float width, float height)
        {
            var rect = CreateRect(name, parent);
            PlaceTopLeft(rect, x, y, width, height);
            return rect;
        }

        /// <summary>Position a rect using top-left coordinates (x to the right, y downwards).</summary>
        public static void PlaceTopLeft(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(Mathf.Max(0f, width), Mathf.Max(0f, height));
        }

        public static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        public static Image CreateImage(string name, Transform parent, Color color)
        {
            var rect = CreateRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            image.type = Image.Type.Simple;
            return image;
        }

        public static TextMeshProUGUI CreateText(string name, Transform parent)
        {
            var rect = CreateRect(name, parent);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.raycastTarget = false;
            text.richText = true;
            text.alignment = TextAlignmentOptions.TopLeft;
            text.overflowMode = TextOverflowModes.Overflow;
            text.extraPadding = false;
            text.margin = Vector4.zero;
            return text;
        }

        public static void ApplyTextTheme(
            TextMeshProUGUI text,
            MarkdownTextTheme style,
            IMarkdownLogger logger,
            Color? colorOverride = null,
            float? fontSizeOverride = null,
            FontStyles? fontStyleOverride = null,
            TextAlignmentOptions? alignmentOverride = null,
            float? lineSpacingOverride = null,
            bool? wrapOverride = null)
        {
            text.font = ResolveFont(style.font, logger);
            text.spriteAsset = ResolveSpriteAsset(style.spriteAsset);
            text.fontSize = fontSizeOverride ?? style.fontSize;
            text.color = colorOverride ?? style.color;
            text.fontStyle = fontStyleOverride ?? style.fontStyle;
            text.alignment = alignmentOverride ?? style.alignment;
            text.lineSpacing = lineSpacingOverride ?? style.lineSpacing;
            text.paragraphSpacing = style.paragraphSpacing;
            text.characterSpacing = style.characterSpacing;
            text.wordSpacing = style.wordSpacing;
            text.enableWordWrapping = wrapOverride ?? style.enableWordWrapping;
            text.richText = true;
            text.overflowMode = TextOverflowModes.Overflow;
            text.enableAutoSizing = false;
            text.margin = Vector4.zero;
        }

        public static float MeasurePreferredHeight(TMP_Text text, string content, float width)
        {
            var size = text.GetPreferredValues(content ?? string.Empty, width > 0f ? width : 100000f, 0f);
            return size.y;
        }

        public static string ColorTag(Color color)
        {
            return "<color=#" + ColorUtility.ToHtmlStringRGBA(color) + ">";
        }

        public static string MarkTag(Color color)
        {
            return "<mark=#" + ColorUtility.ToHtmlStringRGBA(color) + ">";
        }

        public static string Noparse(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            // Avoid closing the noparse region if the literal text contains the closing tag.
            return "<noparse>" + text.Replace("</noparse>", "</noparse><noparse>") + "</noparse>";
        }
    }
}
