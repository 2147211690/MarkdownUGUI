using System;
using System.Collections.Generic;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Theme;
using TMPro;
using UnityEngine;

namespace MarkdownUGUI.Rendering
{
    public sealed class TableCellData
    {
        public string RichText;
        public Dictionary<string, MarkdownLinkTarget> Links;
        public int Column;
        public int ColumnSpan;
        public int RowSpan;
        public IReadOnlyList<InlineFlowSegment> Segments;
        public bool HasImages;
    }

    public sealed class TableLayoutData
    {
        public TableBlock Source;
        public int ColumnCount;
        public int RowCount;
        public int HeaderRowCount;
        public int BodyRowCount => RowCount - HeaderRowCount;
        public TableCellData[][] Rows;
        public TableAlignment[] Alignments;
        public float[] ColumnWidths;
        public float[] ColumnX;
        public float[] RowHeights;
        public float[] RowY;
        public float[] BodyRowY;
        public float TableWidth;
        public float TableHeight;
        public float HeaderHeight;
        public float BodyHeight;
        public bool HorizontalOverflow;
    }

    public static class TableLayoutBuilder
    {
        private struct CellStyle
        {
            public float fontSize;
            public FontStyles fontStyle;
            public Color color;
            public HorizontalAlignmentOptions horizontalAlignment;
            public VerticalAlignmentOptions verticalAlignment;
            public float horizontalPadding;
            public float verticalPadding;
            public float lineSpacing;
            public float minHeight;
        }

        private static CellStyle ResolveStyle(bool isHeader, TableHeaderTheme header, TableCellTheme body)
        {
            if (isHeader)
            {
                return new CellStyle
                {
                    fontSize = header.fontSize,
                    fontStyle = header.fontStyle,
                    color = header.textColor,
                    horizontalAlignment = header.horizontalAlignment,
                    verticalAlignment = header.verticalAlignment,
                    horizontalPadding = header.horizontalPadding,
                    verticalPadding = header.verticalPadding,
                    lineSpacing = header.lineSpacing,
                    minHeight = header.minHeight,
                };
            }
            return new CellStyle
            {
                fontSize = body.fontSize,
                fontStyle = body.fontStyle,
                color = body.textColor,
                horizontalAlignment = body.horizontalAlignment,
                verticalAlignment = body.verticalAlignment,
                horizontalPadding = body.horizontalPadding,
                verticalPadding = body.verticalPadding,
                lineSpacing = body.lineSpacing,
                minHeight = 0f,
            };
        }

        public static TableLayoutData Build(TableBlock table, float availableWidth, MarkdownRenderContext context)
        {
            var theme = context.Theme.Table;
            var header = theme.header;
            var body = theme.body;
            var baseStyle = context.Theme.Text;
            var font = MarkdownUi.ResolveFont(baseStyle.font, context.Logger);

            var layout = new TableLayoutData { Source = table };
            var rowCount = table.Rows.Count;
            var columnCount = table.Columns.Count;
            var rows = new TableCellData[rowCount][];

            for (var r = 0; r < rowCount; r++)
            {
                var sourceRow = table.Rows[r];
                var cells = new List<TableCellData>(sourceRow.Cells.Count);
                var fallbackColumn = 0;
                for (var c = 0; c < sourceRow.Cells.Count; c++)
                {
                    var sourceCell = sourceRow.Cells[c];
                    var tableImage = theme.image;
                    var canRenderImages = tableImage != null && tableImage.enabled;
                    List<InlineFlowSegment> segments = null;
                    var hasImages = false;
                    if (canRenderImages)
                    {
                        segments = InlineFlowSegmenter.Split(sourceCell.Inlines);
                        for (var si = 0; si < segments.Count; si++)
                        {
                            if (segments[si].IsImage)
                            {
                                hasImages = true;
                                break;
                            }
                        }
                    }
                    string richText;
                    Dictionary<string, MarkdownLinkTarget> links = null;
                    if (hasImages)
                    {
                        InlineFlowSegmenter.Prepare(segments, context, table);
                        richText = string.Empty;
                    }
                    else
                    {
                        segments = null;
                        richText = MarkdownInlinePipeline.Render(sourceCell.Inlines, context, table, out links);
                    }
                    var column = sourceCell.ColumnIndex >= 0 ? sourceCell.ColumnIndex : fallbackColumn;
                    var span = Math.Max(1, sourceCell.ColumnSpan);
                    fallbackColumn = column + span;
                    if (column + span > columnCount)
                    {
                        columnCount = column + span;
                    }
                    cells.Add(new TableCellData
                    {
                        RichText = richText ?? string.Empty,
                        Links = links,
                        Column = column,
                        ColumnSpan = span,
                        RowSpan = Math.Max(1, sourceCell.RowSpan),
                        Segments = segments,
                        HasImages = hasImages,
                    });
                }
                rows[r] = cells.ToArray();
            }

            if (columnCount <= 0)
            {
                layout.ColumnCount = 0;
                layout.RowCount = rowCount;
                layout.Rows = rows;
                layout.Alignments = Array.Empty<TableAlignment>();
                layout.ColumnWidths = Array.Empty<float>();
                layout.ColumnX = Array.Empty<float>();
                layout.RowHeights = Array.Empty<float>();
                layout.RowY = Array.Empty<float>();
                layout.BodyRowY = Array.Empty<float>();
                return layout;
            }

            var headerRowCount = 0;
            while (headerRowCount < rowCount && table.Rows[headerRowCount].IsHeader)
            {
                headerRowCount++;
            }

            var alignments = new TableAlignment[columnCount];
            for (var c = 0; c < columnCount; c++)
            {
                alignments[c] = c < table.Columns.Count ? table.Columns[c].Alignment : TableAlignment.None;
            }

            // Natural widths per column.
            var natural = new float[columnCount];
            for (var r = 0; r < rowCount; r++)
            {
                var style = ResolveStyle(r < headerRowCount, header, body);
                var cells = rows[r];
                for (var c = 0; c < cells.Length; c++)
                {
                    var cell = cells[c];
                    if (cell.Column < 0 || cell.Column >= columnCount)
                    {
                        continue;
                    }
                    float naturalWidth;
                    if (cell.HasImages)
                    {
                        naturalWidth = 0f;
                        var preferredImageWidth = theme.image != null ? Math.Max(0f, theme.image.preferredWidth) : 0f;
                        for (var si = 0; si < cell.Segments.Count; si++)
                        {
                            var segment = cell.Segments[si];
                            if (segment.IsImage)
                            {
                                naturalWidth = Math.Max(naturalWidth, preferredImageWidth);
                            }
                            else if (!string.IsNullOrEmpty(segment.RichText))
                            {
                                var segmentMeasured = context.TextMeasurer.Measure(segment.RichText, 0f, font, style.fontSize, style.fontStyle, style.lineSpacing, false);
                                var segmentWidth = float.IsNaN(segmentMeasured.x) || segmentMeasured.x < 0f ? 0f : segmentMeasured.x;
                                naturalWidth = Math.Max(naturalWidth, segmentWidth);
                            }
                        }
                    }
                    else
                    {
                        var measured = context.TextMeasurer.Measure(cell.RichText, 0f, font, style.fontSize, style.fontStyle, style.lineSpacing, false);
                        naturalWidth = float.IsNaN(measured.x) || measured.x < 0f ? 0f : measured.x;
                    }
                    var full = naturalWidth + style.horizontalPadding * 2f;
                    var span = Math.Max(1, Math.Min(cell.ColumnSpan, columnCount - cell.Column));
                    var share = full / span;
                    for (var k = 0; k < span; k++)
                    {
                        natural[cell.Column + k] = Math.Max(natural[cell.Column + k], share);
                    }
                }
            }

            var widthResult = TableMeasure.ComputeColumnWidths(
                natural,
                availableWidth,
                theme.widthMode,
                theme.expandToFillWidth,
                theme.minColumnWidth,
                theme.maxColumnWidth);
            var columnWidths = widthResult.ColumnWidths;
            var columnX = new float[columnCount];
            var x = 0f;
            for (var c = 0; c < columnCount; c++)
            {
                columnX[c] = x;
                x += columnWidths[c];
            }

            // Row heights for the computed column widths.
            var rowHeights = new float[rowCount];
            var rowY = new float[rowCount];
            var y = 0f;
            for (var r = 0; r < rowCount; r++)
            {
                var style = ResolveStyle(r < headerRowCount, header, body);
                var cells = rows[r];
                var rowHeight = r < headerRowCount ? Math.Max(0f, header.minHeight) : 0f;
                for (var c = 0; c < cells.Length; c++)
                {
                    var cell = cells[c];
                    if (cell.Column < 0 || cell.Column >= columnCount)
                    {
                        continue;
                    }
                    var span = Math.Max(1, Math.Min(cell.ColumnSpan, columnCount - cell.Column));
                    var width = 0f;
                    for (var k = 0; k < span; k++)
                    {
                        width += columnWidths[cell.Column + k];
                    }
                    var innerWidth = Math.Max(1f, width - style.horizontalPadding * 2f);
                    float textHeight;
                    if (cell.HasImages)
                    {
                        var flowStyle = MarkdownInlineFlowStyle.ForTableCell(context, r < headerRowCount, alignments[cell.Column]);
                        textHeight = InlineFlowLayoutEngine.MeasureHeight(cell.Segments, innerWidth, context, flowStyle);
                        if (float.IsNaN(textHeight) || textHeight < 0f)
                        {
                            textHeight = 0f;
                        }
                    }
                    else
                    {
                        var measured = context.TextMeasurer.Measure(cell.RichText, innerWidth, font, style.fontSize, style.fontStyle, style.lineSpacing, true);
                        textHeight = float.IsNaN(measured.y) || measured.y < 0f ? 0f : measured.y;
                    }
                    var needed = textHeight + style.verticalPadding * 2f;
                    if (needed > rowHeight)
                    {
                        rowHeight = needed;
                    }
                }
                rowY[r] = y;
                rowHeights[r] = rowHeight;
                y += rowHeight;
            }

            var headerHeight = 0f;
            for (var r = 0; r < headerRowCount; r++)
            {
                headerHeight += rowHeights[r];
            }
            var bodyHeight = 0f;
            for (var r = headerRowCount; r < rowCount; r++)
            {
                bodyHeight += rowHeights[r];
            }
            var bodyRowY = new float[Math.Max(0, rowCount - headerRowCount)];
            var by = 0f;
            for (var r = headerRowCount; r < rowCount; r++)
            {
                bodyRowY[r - headerRowCount] = by;
                by += rowHeights[r];
            }

            layout.ColumnCount = columnCount;
            layout.RowCount = rowCount;
            layout.HeaderRowCount = headerRowCount;
            layout.Rows = rows;
            layout.Alignments = alignments;
            layout.ColumnWidths = columnWidths;
            layout.ColumnX = columnX;
            layout.RowHeights = rowHeights;
            layout.RowY = rowY;
            layout.BodyRowY = bodyRowY;
            layout.TableWidth = widthResult.TotalWidth;
            layout.TableHeight = y;
            layout.HeaderHeight = headerHeight;
            layout.BodyHeight = bodyHeight;
            layout.HorizontalOverflow = widthResult.HorizontalOverflow;
            return layout;
        }
    }

    public static class TableRendering
    {
        public static void ApplyCellStyle(TextMeshProUGUI text, bool isHeader, TableAlignment columnAlignment, MarkdownRenderContext context)
        {
            var theme = context.Theme.Table;
            var baseStyle = context.Theme.Text;
            if (isHeader)
            {
                var style = theme.header;
                MarkdownUi.ApplyTextTheme(
                    text,
                    baseStyle,
                    context.Logger,
                    colorOverride: style.textColor,
                    fontSizeOverride: style.fontSize,
                    fontStyleOverride: style.fontStyle,
                    alignmentOverride: ResolveAlignment(style.horizontalAlignment, style.verticalAlignment, columnAlignment, theme.respectMarkdownAlignment),
                    lineSpacingOverride: style.lineSpacing,
                    wrapOverride: true);
            }
            else
            {
                var style = theme.body;
                MarkdownUi.ApplyTextTheme(
                    text,
                    baseStyle,
                    context.Logger,
                    colorOverride: style.textColor,
                    fontSizeOverride: style.fontSize,
                    fontStyleOverride: style.fontStyle,
                    alignmentOverride: ResolveAlignment(style.horizontalAlignment, style.verticalAlignment, columnAlignment, theme.respectMarkdownAlignment),
                    lineSpacingOverride: style.lineSpacing,
                    wrapOverride: true);
            }
        }

        public static TextAlignmentOptions ResolveAlignment(
            HorizontalAlignmentOptions fallbackHorizontal,
            VerticalAlignmentOptions vertical,
            TableAlignment columnAlignment,
            bool respectMarkdownAlignment)
        {
            var horizontal = fallbackHorizontal;
            if (respectMarkdownAlignment)
            {
                switch (columnAlignment)
                {
                    case TableAlignment.Left:
                        horizontal = HorizontalAlignmentOptions.Left;
                        break;
                    case TableAlignment.Center:
                        horizontal = HorizontalAlignmentOptions.Center;
                        break;
                    case TableAlignment.Right:
                        horizontal = HorizontalAlignmentOptions.Right;
                        break;
                }
            }
            return (TextAlignmentOptions)((int)horizontal | (int)vertical);
        }

        public static void ApplyCellContent(TextMeshProUGUI text, TableCellData cell, MarkdownRenderContext context)
        {
            text.text = cell != null ? cell.RichText : string.Empty;
            var handler = text.GetComponent<MarkdownLinkClickHandler>();
            if (cell != null && cell.Links != null && cell.Links.Count > 0)
            {
                if (handler == null)
                {
                    handler = text.gameObject.AddComponent<MarkdownLinkClickHandler>();
                }
                handler.Configure(text, context, cell.Links);
                text.raycastTarget = true;
            }
            else
            {
                if (handler != null)
                {
                    handler.Clear();
                }
                text.raycastTarget = false;
            }
        }

        public static Color ResolveRowBackground(bool isHeader, int bodyRowIndex, MarkdownRenderContext context)
        {
            var theme = context.Theme.Table;
            if (isHeader)
            {
                return theme.header.backgroundColor;
            }
            if (theme.body.useAlternatingRows && (bodyRowIndex & 1) == 1)
            {
                return theme.body.alternateRowBackgroundColor;
            }
            return theme.body.backgroundColor;
        }

        public static float ResolveCellHorizontalPadding(bool isHeader, MarkdownRenderContext context)
        {
            return isHeader ? context.Theme.Table.header.horizontalPadding : context.Theme.Table.body.horizontalPadding;
        }

        public static float ResolveCellVerticalPadding(bool isHeader, MarkdownRenderContext context)
        {
            return isHeader ? context.Theme.Table.header.verticalPadding : context.Theme.Table.body.verticalPadding;
        }
    }
}
