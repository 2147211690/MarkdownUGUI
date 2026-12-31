using System;
using TMPro;
using UnityEngine;

namespace MarkdownUGUI.Theme
{
    public enum TableWidthMode
    {
        /// <summary>Use content widths clamped to min/max, distribute leftover space proportionally.</summary>
        Auto = 0,
        /// <summary>Distribute available width equally between columns.</summary>
        Equal = 1,
    }

    [Serializable]
    public class TableHeaderTheme
    {
        public Color backgroundColor = MarkdownPalette.TableHeader;
        public Color textColor = MarkdownPalette.Text;
        public float fontSize = 15f;
        public FontStyles fontStyle = FontStyles.Bold;
        public HorizontalAlignmentOptions horizontalAlignment = HorizontalAlignmentOptions.Left;
        public VerticalAlignmentOptions verticalAlignment = VerticalAlignmentOptions.Middle;
        public float horizontalPadding = 10f;
        public float verticalPadding = 8f;
        public float lineSpacing = 6f;
        public float minHeight = 0f;
    }

    [Serializable]
    public class TableCellTheme
    {
        public Color backgroundColor = MarkdownPalette.Panel;
        public bool useAlternatingRows = true;
        public Color alternateRowBackgroundColor = MarkdownPalette.TableAltRow;
        public Color textColor = MarkdownPalette.Text;
        public float fontSize = 14f;
        public FontStyles fontStyle = FontStyles.Normal;
        public HorizontalAlignmentOptions horizontalAlignment = HorizontalAlignmentOptions.Left;
        public VerticalAlignmentOptions verticalAlignment = VerticalAlignmentOptions.Middle;
        public float horizontalPadding = 10f;
        public float verticalPadding = 7f;
        public float lineSpacing = 6f;
    }

    [Serializable]
    public class TableScrollbarTheme
    {
        /// <summary>Width for vertical scrollbars, height for horizontal scrollbars.</summary>
        public float size = 10f;
        public Color trackColor = new Color32(0xEE, 0xEE, 0xEE, 0xFF);
        public Color handleColor = new Color32(0xB8, 0xBE, 0xC7, 0xFF);
        public bool autoHide = true;
        public float spacing = 2f;
    }

    /// <summary>Theme for the bounded scroll viewport used by large tables (not a popup).</summary>
    [Serializable]
    public class TableScrollWindowTheme
    {
        /// <summary>
        /// A table uses the scroll window only when it cannot fit inline: its rendered height exceeds
        /// <see cref="maxHeight"/> or its rendered width exceeds the available renderable width.
        /// </summary>
        public bool enabled = true;

        public float maxHeight = 360f;
        /// <summary>0 means never wider than the available width.</summary>
        public float maxWidth = 0f;
        public float marginTop = 8f;
        public float marginBottom = 8f;
        public Color backgroundColor = MarkdownPalette.Panel;
        public Color borderColor = MarkdownPalette.Border;
        public float borderWidth = 1f;
        public float padding = 0f;

        public bool stickyHeader = true;
        public bool stickyHeaderDivider = true;
        public TableScrollbarTheme verticalScrollbar = new TableScrollbarTheme();
        public TableScrollbarTheme horizontalScrollbar = new TableScrollbarTheme
        {
            size = 10f,
            trackColor = new Color32(0xEE, 0xEE, 0xEE, 0xFF),
            handleColor = new Color32(0xB8, 0xBE, 0xC7, 0xFF),
            autoHide = true,
            spacing = 2f,
        };

        public bool virtualizationEnabled = true;
        public int virtualizationBufferRows = 2;
        public bool wheelScrollEnabled = true;

        public bool showSizeLabel = false;
        public string sizeLabelFormat = "{0} rows x {1} cols";
        public Color sizeLabelColor = MarkdownPalette.MutedText;
        public float sizeLabelFontSize = 11f;
        public float sizeLabelHeight = 20f;
    }

    [Serializable]
    public class MarkdownTableImageTheme
    {
        /// <summary>Render images found in table cells asynchronously; when false cells fall back to inline placeholders.</summary>
        public bool enabled = true;

        /// <summary>Preferred image width used as the cell's natural width contribution when sizing columns.</summary>
        public float preferredWidth = 160f;

        public float marginTop = 2f;
        public float marginBottom = 2f;

        public void ResetToDefaults()
        {
            enabled = true;
            preferredWidth = 160f;
            marginTop = 2f;
            marginBottom = 2f;
        }
    }

    [Serializable]
    public class MarkdownTableTheme : MarkdownElementTheme
    {
        public TableHeaderTheme header = new TableHeaderTheme();
        public TableCellTheme body = new TableCellTheme();

        public Color borderColor = MarkdownPalette.Border;
        public float borderWidth = 1f;
        public float columnDividerWidth = 1f;
        public float rowDividerWidth = 1f;
        public float outerPadding = 0f;
        public float marginTop = 8f;
        public float marginBottom = 8f;

        public TableWidthMode widthMode = TableWidthMode.Auto;
        public bool expandToFillWidth = true;
        public float minColumnWidth = 48f;
        public float maxColumnWidth = 360f;
        public bool respectMarkdownAlignment = true;

        public MarkdownTableImageTheme image = new MarkdownTableImageTheme();
        public TableScrollWindowTheme scrollWindow = new TableScrollWindowTheme();

        public override void ResetToDefaults()
        {
            header = new TableHeaderTheme();
            body = new TableCellTheme();
            borderColor = MarkdownPalette.Border;
            borderWidth = 1f;
            columnDividerWidth = 1f;
            rowDividerWidth = 1f;
            outerPadding = 0f;
            marginTop = 8f;
            marginBottom = 8f;
            widthMode = TableWidthMode.Auto;
            expandToFillWidth = true;
            minColumnWidth = 48f;
            maxColumnWidth = 360f;
            respectMarkdownAlignment = true;
            image = new MarkdownTableImageTheme();
            scrollWindow = new TableScrollWindowTheme();
        }
    }
}
