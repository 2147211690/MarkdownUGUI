using System;
using UnityEngine;

namespace MarkdownUGUI.Theme
{
    /// <summary>Base class for every serializable element theme component.</summary>
    [Serializable]
    public abstract class MarkdownElementTheme
    {
        public virtual void ResetToDefaults()
        {
        }
    }

    /// <summary>Default colors for the built-in light theme.</summary>
    public static class MarkdownPalette
    {
        public static readonly Color Text = new Color32(0x1F, 0x23, 0x28, 0xFF);
        public static readonly Color MutedText = new Color32(0x6E, 0x77, 0x81, 0xFF);
        public static readonly Color Accent = new Color32(0x09, 0x69, 0xDA, 0xFF);
        public static readonly Color Border = new Color32(0xD0, 0xD7, 0xDE, 0xFF);
        public static readonly Color Panel = new Color32(0xFF, 0xFF, 0xFF, 0xFF);
        public static readonly Color PanelAlt = new Color32(0xF6, 0xF8, 0xFA, 0xFF);
        public static readonly Color CodeBackground = new Color32(0xF6, 0xF8, 0xFA, 0xFF);
        public static readonly Color CodeHeader = new Color32(0xEA, 0xEE, 0xF2, 0xFF);
        public static readonly Color CodeText = new Color32(0x24, 0x29, 0x2F, 0xFF);
        public static readonly Color InlineCodeBackground = new Color32(0xEA, 0xEE, 0xF2, 0xFF);
        public static readonly Color QuoteBackground = new Color32(0xF6, 0xF8, 0xFA, 0xFF);
        public static readonly Color TableHeader = new Color32(0xF6, 0xF8, 0xFA, 0xFF);
        public static readonly Color TableAltRow = new Color32(0xFA, 0xFB, 0xFC, 0xFF);
        public static readonly Color Rule = new Color32(0xD0, 0xD7, 0xDE, 0xFF);
        public static readonly Color Placeholder = new Color32(0xF0, 0xF2, 0xF4, 0xFF);
        public static readonly Color Success = new Color32(0x1A, 0x7F, 0x37, 0xFF);
        public static readonly Color Transparent = new Color(0f, 0f, 0f, 0f);
    }
}
