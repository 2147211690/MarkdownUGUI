using System;
using UnityEngine;

namespace MarkdownUGUI.Theme
{
    [Serializable]
    public class MarkdownDocumentTheme : MarkdownElementTheme
    {
        public float paddingLeft = 16f;
        public float paddingRight = 16f;
        public float paddingTop = 16f;
        public float paddingBottom = 16f;
        /// <summary>0 means no maximum width.</summary>
        public float maxWidth = 0f;
        public Color backgroundColor = MarkdownPalette.Transparent;

        public override void ResetToDefaults()
        {
            paddingLeft = 16f;
            paddingRight = 16f;
            paddingTop = 16f;
            paddingBottom = 16f;
            maxWidth = 0f;
            backgroundColor = MarkdownPalette.Transparent;
        }
    }

    [Serializable]
    public class MarkdownSpacingTheme : MarkdownElementTheme
    {
        public float paragraphSpacing = 8f;
        public float blockSpacing = 0f;
        public float listItemSpacing = 4f;
        public float quoteInnerSpacing = 8f;

        public override void ResetToDefaults()
        {
            paragraphSpacing = 8f;
            blockSpacing = 0f;
            listItemSpacing = 4f;
            quoteInnerSpacing = 8f;
        }
    }
}
