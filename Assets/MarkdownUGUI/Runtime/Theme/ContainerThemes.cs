using System;
using TMPro;
using UnityEngine;

namespace MarkdownUGUI.Theme
{
    [Serializable]
    public class MarkdownQuoteTheme : MarkdownElementTheme
    {
        public Color barColor = MarkdownPalette.Accent;
        public float barWidth = 3f;
        public Color backgroundColor = MarkdownPalette.QuoteBackground;
        public float paddingLeft = 12f;
        public float paddingRight = 8f;
        public float paddingTop = 6f;
        public float paddingBottom = 6f;
        public float marginLeft = 0f;
        public float marginTop = 8f;
        public float marginBottom = 8f;
        public float innerSpacing = 8f;

        public override void ResetToDefaults()
        {
            barColor = MarkdownPalette.Accent;
            barWidth = 3f;
            backgroundColor = MarkdownPalette.QuoteBackground;
            paddingLeft = 12f;
            paddingRight = 8f;
            paddingTop = 6f;
            paddingBottom = 6f;
            marginLeft = 0f;
            marginTop = 8f;
            marginBottom = 8f;
            innerSpacing = 8f;
        }
    }

    [Serializable]
    public class MarkdownListTheme : MarkdownElementTheme
    {
        public float indentPerLevel = 22f;
        public float markerWidth = 24f;
        public string[] bulletSymbols = { "\u2022", "\u25E6", "\u25AA" };
        public string orderedFormat = "{0}.";
        public Color markerColor = MarkdownPalette.MutedText;
        public float markerFontSizeScale = 0.95f;
        public float itemSpacing = 4f;
        public float marginTop = 6f;
        public float marginBottom = 6f;

        // Task checkbox (drawn procedurally, independent of font glyph coverage).
        public float taskBoxSize = 16f;
        public Color taskBoxBackgroundColor = MarkdownPalette.Panel;
        public Color taskBoxBorderColor = MarkdownPalette.MutedText;
        public float taskBoxBorderWidth = 1.5f;
        public Color taskCheckColor = MarkdownPalette.Text;
        public float taskCheckWidth = 2f;

        public override void ResetToDefaults()
        {
            indentPerLevel = 22f;
            markerWidth = 24f;
            bulletSymbols = new[] { "\u2022", "\u25E6", "\u25AA" };
            orderedFormat = "{0}.";
            markerColor = MarkdownPalette.MutedText;
            markerFontSizeScale = 0.95f;
            itemSpacing = 4f;
            marginTop = 6f;
            marginBottom = 6f;
            taskBoxSize = 16f;
            taskBoxBackgroundColor = MarkdownPalette.Panel;
            taskBoxBorderColor = MarkdownPalette.MutedText;
            taskBoxBorderWidth = 1.5f;
            taskCheckColor = MarkdownPalette.Text;
            taskCheckWidth = 2f;
        }
    }

    [Serializable]
    public class MarkdownRuleTheme : MarkdownElementTheme
    {
        public Color color = MarkdownPalette.Rule;
        public float thickness = 1f;
        public float marginTop = 12f;
        public float marginBottom = 12f;

        public override void ResetToDefaults()
        {
            color = MarkdownPalette.Rule;
            thickness = 1f;
            marginTop = 12f;
            marginBottom = 12f;
        }
    }

    [Serializable]
    public class MarkdownHtmlTheme : MarkdownElementTheme
    {
        public Color color = MarkdownPalette.MutedText;
        public float fontSize = 14f;
        public TMP_FontAsset font;
        public float lineSpacing = 6f;

        public override void ResetToDefaults()
        {
            color = MarkdownPalette.MutedText;
            fontSize = 14f;
            font = null;
            lineSpacing = 6f;
        }
    }

    [Serializable]
    public class MarkdownStreamingTheme : MarkdownElementTheme
    {
        public bool showCaret = true;
        public Color caretColor = MarkdownPalette.Accent;
        public float caretWidth = 2f;
        public float caretHeight = 18f;
        public float caretBlinkInterval = 0.53f;
        public float blockFadeDuration = 0.15f;
        public bool followTailByDefault = true;

        public override void ResetToDefaults()
        {
            showCaret = true;
            caretColor = MarkdownPalette.Accent;
            caretWidth = 2f;
            caretHeight = 18f;
            caretBlinkInterval = 0.53f;
            blockFadeDuration = 0.15f;
            followTailByDefault = true;
        }
    }
}
