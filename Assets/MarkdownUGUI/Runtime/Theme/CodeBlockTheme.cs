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
        public float defaultAspectRatio = 16f / 9f;
        public float marginTop = 6f;
        public float marginBottom = 6f;
        public bool showCaption;
        public Color captionColor = MarkdownPalette.MutedText;
        public float captionFontSize = 12f;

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
            defaultAspectRatio = 16f / 9f;
            marginTop = 6f;
            marginBottom = 6f;
            showCaption = false;
            captionColor = MarkdownPalette.MutedText;
            captionFontSize = 12f;
        }
    }

    public enum ImageAlignment
    {
        Left = 0,
        Center = 1,
        Right = 2,
    }
}
