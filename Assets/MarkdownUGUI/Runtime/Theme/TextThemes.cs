using System;
using TMPro;
using UnityEngine;

namespace MarkdownUGUI.Theme
{
    [Serializable]
    public class MarkdownTextTheme : MarkdownElementTheme
    {
        public TMP_FontAsset font;
        /// <summary>Optional TMP sprite asset used for emoji and &lt;sprite&gt; tags (defaults to bundled Twemoji).</summary>
        public TMP_SpriteAsset spriteAsset;
        public float fontSize = 16f;
        public Color color = MarkdownPalette.Text;
        public FontStyles fontStyle = FontStyles.Normal;
        public TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft;
        public float lineSpacing = 8f;
        public float paragraphSpacing = 0f;
        public float characterSpacing = 0f;
        public float wordSpacing = 0f;
        public bool enableWordWrapping = true;
        public bool richText = true;

        public override void ResetToDefaults()
        {
            font = null;
            spriteAsset = MarkdownDefaultAssets.DefaultSpriteAsset;
            fontSize = 16f;
            color = MarkdownPalette.Text;
            fontStyle = FontStyles.Normal;
            alignment = TextAlignmentOptions.TopLeft;
            lineSpacing = 8f;
            paragraphSpacing = 0f;
            characterSpacing = 0f;
            wordSpacing = 0f;
            enableWordWrapping = true;
            richText = true;
        }
    }

    [Serializable]
    public class HeadingLevelStyle
    {
        public float fontSize = 24f;
        public Color color = MarkdownPalette.Text;
        public FontStyles fontStyle = FontStyles.Bold;
        public TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft;
        public float marginTop = 12f;
        public float marginBottom = 6f;
        public float lineSpacing = 8f;

        public void Reset(float size, float top, float bottom)
        {
            fontSize = size;
            color = MarkdownPalette.Text;
            fontStyle = FontStyles.Bold;
            alignment = TextAlignmentOptions.TopLeft;
            marginTop = top;
            marginBottom = bottom;
            lineSpacing = 8f;
        }
    }

    [Serializable]
    public class MarkdownHeadingTheme : MarkdownElementTheme
    {
        public HeadingLevelStyle level1 = new HeadingLevelStyle();
        public HeadingLevelStyle level2 = new HeadingLevelStyle();
        public HeadingLevelStyle level3 = new HeadingLevelStyle();
        public HeadingLevelStyle level4 = new HeadingLevelStyle();
        public HeadingLevelStyle level5 = new HeadingLevelStyle();
        public HeadingLevelStyle level6 = new HeadingLevelStyle();

        public MarkdownHeadingTheme()
        {
            ResetToDefaults();
        }

        public HeadingLevelStyle GetLevelStyle(int level)
        {
            switch (level)
            {
                case 1: return level1;
                case 2: return level2;
                case 3: return level3;
                case 4: return level4;
                case 5: return level5;
                default: return level6;
            }
        }

        public override void ResetToDefaults()
        {
            if (level1 == null) level1 = new HeadingLevelStyle();
            if (level2 == null) level2 = new HeadingLevelStyle();
            if (level3 == null) level3 = new HeadingLevelStyle();
            if (level4 == null) level4 = new HeadingLevelStyle();
            if (level5 == null) level5 = new HeadingLevelStyle();
            if (level6 == null) level6 = new HeadingLevelStyle();
            level1.Reset(30f, 16f, 8f);
            level2.Reset(24f, 14f, 6f);
            level3.Reset(20f, 12f, 6f);
            level4.Reset(18f, 10f, 4f);
            level5.Reset(16f, 8f, 4f);
            level6.Reset(14f, 8f, 4f);
            level5.color = MarkdownPalette.MutedText;
            level6.color = MarkdownPalette.MutedText;
        }
    }

    [Serializable]
    public class MarkdownParagraphTheme : MarkdownElementTheme
    {
        public float spacingAfter = 8f;

        public override void ResetToDefaults()
        {
            spacingAfter = 8f;
        }
    }

    [Serializable]
    public class MarkdownInlineTheme : MarkdownElementTheme
    {
        public Color strongColor = MarkdownPalette.Text;
        public FontStyles strongFontStyle = FontStyles.Bold;
        public Color emphasisColor = MarkdownPalette.Text;
        public FontStyles emphasisFontStyle = FontStyles.Italic;
        public Color strikethroughColor = MarkdownPalette.MutedText;
        public FontStyles strikethroughFontStyle = FontStyles.Strikethrough;

        public Color inlineCodeColor = MarkdownPalette.CodeText;
        public Color inlineCodeBackgroundColor = MarkdownPalette.InlineCodeBackground;
        public float inlineCodeFontScale = 0.92f;
        public bool useMarkForInlineCode = false;

        public Color linkColor = MarkdownPalette.Accent;
        public FontStyles linkFontStyle = FontStyles.Underline;
        public bool linksClickable = true;

        public Color mathInlineColor = MarkdownPalette.Text;
        public Color htmlInlineColor = MarkdownPalette.MutedText;

        public override void ResetToDefaults()
        {
            strongColor = MarkdownPalette.Text;
            strongFontStyle = FontStyles.Bold;
            emphasisColor = MarkdownPalette.Text;
            emphasisFontStyle = FontStyles.Italic;
            strikethroughColor = MarkdownPalette.MutedText;
            strikethroughFontStyle = FontStyles.Strikethrough;
            inlineCodeColor = MarkdownPalette.CodeText;
            inlineCodeBackgroundColor = MarkdownPalette.InlineCodeBackground;
            inlineCodeFontScale = 0.92f;
            useMarkForInlineCode = false;
            linkColor = MarkdownPalette.Accent;
            linkFontStyle = FontStyles.Underline;
            linksClickable = true;
            mathInlineColor = MarkdownPalette.Text;
            htmlInlineColor = MarkdownPalette.MutedText;
        }
    }
}
