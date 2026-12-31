using System;
using TMPro;
using UnityEngine;

namespace MarkdownUGUI.Theme
{
    [Serializable]
    public class MarkdownCodeBlockTheme : MarkdownElementTheme
    {
        public Color backgroundColor = MarkdownPalette.CodeBackground;
        public Color borderColor = MarkdownPalette.Border;
        public float borderWidth = 1f;
        public float paddingLeft = 12f;
        public float paddingRight = 12f;
        public float paddingTop = 10f;
        public float paddingBottom = 10f;
        public float marginTop = 8f;
        public float marginBottom = 8f;

        public bool showHeader = true;
        public float headerHeight = 28f;
        public Color headerBackgroundColor = MarkdownPalette.CodeHeader;
        public Color headerTextColor = MarkdownPalette.MutedText;
        public float headerFontSize = 12f;
        public float headerPaddingLeft = 10f;
        public float headerPaddingRight = 8f;

        public bool showCopyButton = true;
        public string copyButtonText = "Copy";
        public string copiedButtonText = "Copied";
        public float copyButtonWidth = 56f;
        public float copyButtonHeight = 20f;
        public Color copyButtonColor = MarkdownPalette.Panel;
        public Color copyButtonTextColor = MarkdownPalette.Text;
        public float copyButtonFontSize = 11f;
        public float copiedFeedbackSeconds = 1.2f;

        public TMP_FontAsset codeFont;
        public float codeFontSize = 14f;
        public Color codeTextColor = MarkdownPalette.CodeText;
        public float codeLineSpacing = 6f;
        public bool wordWrap = true;

        public override void ResetToDefaults()
        {
            backgroundColor = MarkdownPalette.CodeBackground;
            borderColor = MarkdownPalette.Border;
            borderWidth = 1f;
            paddingLeft = 12f;
            paddingRight = 12f;
            paddingTop = 10f;
            paddingBottom = 10f;
            marginTop = 8f;
            marginBottom = 8f;
            showHeader = true;
            headerHeight = 28f;
            headerBackgroundColor = MarkdownPalette.CodeHeader;
            headerTextColor = MarkdownPalette.MutedText;
            headerFontSize = 12f;
            headerPaddingLeft = 10f;
            headerPaddingRight = 8f;
            showCopyButton = true;
            copyButtonText = "Copy";
            copiedButtonText = "Copied";
            copyButtonWidth = 56f;
            copyButtonHeight = 20f;
            copyButtonColor = MarkdownPalette.Panel;
            copyButtonTextColor = MarkdownPalette.Text;
            copyButtonFontSize = 11f;
            copiedFeedbackSeconds = 1.2f;
            codeFont = null;
            codeFontSize = 14f;
            codeTextColor = MarkdownPalette.CodeText;
            codeLineSpacing = 6f;
            wordWrap = true;
        }
    }

    [Serializable]
    public class MarkdownImageTheme : MarkdownElementTheme
    {
        /// <summary>0 means container width.</summary>
        public float maxWidth = 0f;
        /// <summary>0 means unlimited.</summary>
        public float maxHeight = 0f;
        public ImageAlignment alignment = ImageAlignment.Left;
        public Color placeholderBackgroundColor = MarkdownPalette.Placeholder;
        public Color placeholderTextColor = MarkdownPalette.MutedText;
        public float placeholderFontSize = 13f;
        public string loadingText = "Loading image...";
        public string errorText = "[Image unavailable: {0}]";
        /// <summary>Appended to the failure message when the failed placeholder can be clicked to retry.</summary>
        public string retryHint = " (click to retry)";
        public float defaultAspectRatio = 16f / 9f;
        public float marginTop = 6f;
        public float marginBottom = 6f;
        public bool showCaption;
        public Color captionColor = MarkdownPalette.MutedText;
        public float captionFontSize = 12f;

        /// <summary>
        /// How images embedded in inline content (paragraphs, headings and table cells) are laid out.
        /// Smart (default) uses inline flow when the image is inside continuous text, and fills available space
        /// for standalone image lines and table cells. NewLine always breaks to a new line; InPlace always flows
        /// at the original inline position.
        /// </summary>
        public InlineImageLayoutMode inlineLayout = InlineImageLayoutMode.Smart;

        /// <summary>
        /// Maximum width for inline images (0 means follow <see cref="maxWidth"/> and the available width).
        /// Bounds the image area for both NewLine and InPlace layouts.
        /// </summary>
        public float inlineMaxWidth = 0f;

        /// <summary>
        /// Vertical placement of items inside an InPlace inline line (Top, Center or Bottom relative to the line height).
        /// </summary>
        public InlineImageVerticalAlignment inlineVerticalAlignment = InlineImageVerticalAlignment.Top;

        public override void ResetToDefaults()
        {
            maxWidth = 0f;
            maxHeight = 0f;
            alignment = ImageAlignment.Left;
            placeholderBackgroundColor = MarkdownPalette.Placeholder;
            placeholderTextColor = MarkdownPalette.MutedText;
            placeholderFontSize = 13f;
            loadingText = "Loading image...";
            errorText = "[Image unavailable: {0}]";
            retryHint = " (click to retry)";
            defaultAspectRatio = 16f / 9f;
            marginTop = 6f;
            marginBottom = 6f;
            showCaption = false;
            captionColor = MarkdownPalette.MutedText;
            captionFontSize = 12f;
            inlineLayout = InlineImageLayoutMode.Smart;
            inlineMaxWidth = 0f;
            inlineVerticalAlignment = InlineImageVerticalAlignment.Top;
        }
    }

    public enum InlineImageVerticalAlignment
    {
        /// <summary>Align items to the top of the inline line (default).</summary>
        Top = 0,
        /// <summary>Center items vertically within the inline line.</summary>
        Center = 1,
        /// <summary>Align items to the bottom of the inline line.</summary>
        Bottom = 2,
    }

    public enum InlineImageLayoutMode
    {
        /// <summary>
        /// Smart adaptive layout (default): images inside continuous text use inline flow at their original
        /// position; standalone image lines and table cells use the available width to fill the space.
        /// </summary>
        Smart = 0,
        /// <summary>Break the line when an image is encountered and render the image on its own row.</summary>
        NewLine = 1,
        /// <summary>Render the image at its original position, flowing with adjacent text and wrapping as needed.</summary>
        InPlace = 2,
    }

    public enum ImageAlignment
    {
        Left = 0,
        Center = 1,
        Right = 2,
    }
}
