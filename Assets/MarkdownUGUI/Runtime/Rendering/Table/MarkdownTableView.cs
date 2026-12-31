using System.Collections.Generic;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MarkdownUGUI.Rendering
{
    /// <summary>
    /// Default table renderer. Small tables render inline; large tables (rows/columns/height/width thresholds)
    /// render inside a bounded scroll window embedded in the document (sticky header, scrollbars, row virtualization).
    /// </summary>
    public sealed class MarkdownTableView : MarkdownBlockView
    {
        private RectTransform _inlineRoot;
        private readonly List<Image> _inlineRowBackgrounds = new List<Image>();
        private readonly List<TextMeshProUGUI> _inlineCells = new List<TextMeshProUGUI>();
        private readonly List<MarkdownInlineFlow> _inlineFlows = new List<MarkdownInlineFlow>();
        private readonly List<Image> _inlineLines = new List<Image>();
        private int _bgCursor;
        private int _cellCursor;
        private int _flowCursor;
        private int _lineCursor;
        private TableScrollWindowView _scrollWindow;
        private TableLayoutData _lastLayout;
        private long _lastTableKey = long.MinValue;

        public bool IsScrollWindowMode { get; private set; }
        public TableLayoutData LastLayout => _lastLayout;
        public TableScrollWindowView ScrollWindow => _scrollWindow;

        private void EnsureInlineRoot()
        {
            if (_inlineRoot == null)
            {
                _inlineRoot = MarkdownUi.CreateRect("InlineTable", transform);
            }
        }

        private void EnsureScrollWindow()
        {
            if (_scrollWindow == null)
            {
                _scrollWindow = new TableScrollWindowView((RectTransform)transform);
            }
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            var key = node != null ? node.StableKey : long.MinValue;
            if (key != _lastTableKey)
            {
                _lastTableKey = key;
                if (_scrollWindow != null)
                {
                    _scrollWindow.ResetScroll();
                }
            }
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            var table = Node as TableBlock;
            if (table == null)
            {
                return 0f;
            }
            var theme = context.Theme.Table;
            var sw = theme.scrollWindow;
            width = Mathf.Max(1f, width);

            // Decide by actual rendered size: height > maxHeight or width > available renderable width.
            // Row/column counts alone do not open a scroll window (it would swallow wheel input needlessly).
            var inlineLayout = TableLayoutBuilder.Build(table, width, context);
            var useWindow = TableMeasure.ShouldUseScrollWindow(inlineLayout.TableHeight, inlineLayout.HorizontalOverflow, sw);
            if (!useWindow)
            {
                IsScrollWindowMode = false;
                _lastLayout = inlineLayout;
                EnsureInlineRoot();
                _inlineRoot.gameObject.SetActive(true);
                _scrollWindow?.SetVisible(false);
                BuildInline(inlineLayout, context, theme);
                return theme.marginTop + inlineLayout.TableHeight + theme.marginBottom;
            }

            IsScrollWindowMode = true;
            EnsureScrollWindow();
            EnsureInlineRoot();
            _inlineRoot.gameObject.SetActive(false);
            _scrollWindow.SetVisible(true);

            var windowWidth = sw.maxWidth > 0f ? Mathf.Min(width, sw.maxWidth) : width;
            var padding = Mathf.Max(0f, sw.padding);
            var vTheme = sw.verticalScrollbar;
            var vSize = vTheme != null ? Mathf.Max(0f, vTheme.size) : 0f;
            var vReserveMax = vSize > 0f ? vSize + Mathf.Max(0f, vTheme.spacing) : 0f;
            var contentWidth = Mathf.Max(1f, windowWidth - padding * 2f);

            TableLayoutData layout;
            var reserveVerticalBar = false;
            if (vReserveMax > 0f && vTheme.autoHide)
            {
                // Try without reserving the scrollbar first: if rows fit vertically the table can use
                // the full window width and no empty scrollbar strip is left on the right.
                var layoutWithoutBar = TableLayoutBuilder.Build(table, contentWidth, context);
                if (!NeedsVerticalScrollbar(layoutWithoutBar, sw, windowWidth, false))
                {
                    layout = layoutWithoutBar;
                }
                else
                {
                    layout = TableLayoutBuilder.Build(table, Mathf.Max(1f, contentWidth - vReserveMax), context);
                    reserveVerticalBar = true;
                }
            }
            else if (vReserveMax > 0f)
            {
                // A permanently visible scrollbar always owns its column.
                layout = TableLayoutBuilder.Build(table, Mathf.Max(1f, contentWidth - vReserveMax), context);
                reserveVerticalBar = true;
            }
            else
            {
                layout = TableLayoutBuilder.Build(table, contentWidth, context);
            }

            _lastLayout = layout;
            var windowHeight = _scrollWindow.Measure(layout, windowWidth, context, reserveVerticalBar);
            MarkdownUi.PlaceTopLeft(_scrollWindow.Root, 0f, theme.marginTop, windowWidth, windowHeight);
            return theme.marginTop + windowHeight + theme.marginBottom;
        }

        private static bool NeedsVerticalScrollbar(TableLayoutData layout, TableScrollWindowTheme sw, float windowWidth, bool reserveVertical)
        {
            var padding = Mathf.Max(0f, sw.padding);
            var vTheme = sw.verticalScrollbar;
            var vSize = vTheme != null ? Mathf.Max(0f, vTheme.size) : 0f;
            var vSpacing = vTheme != null ? Mathf.Max(0f, vTheme.spacing) : 0f;
            var vReserve = reserveVertical && vSize > 0f ? vSize + vSpacing : 0f;
            var contentW = Mathf.Max(1f, windowWidth - padding * 2f);
            var outerW = Mathf.Max(1f, contentW - vReserve);
            var bodyStartRow = sw.stickyHeader ? layout.HeaderRowCount : 0;
            var bodyStartY = bodyStartRow > 0 && bodyStartRow < layout.RowY.Length ? layout.RowY[bodyStartRow] : 0f;
            var headerH = sw.stickyHeader ? layout.HeaderHeight : 0f;
            var bodyTotalHeight = Mathf.Max(0f, layout.TableHeight - bodyStartY);
            var tableWidth = Mathf.Max(1f, layout.TableWidth);
            var hOverflow = tableWidth > outerW + 0.5f;
            var hTheme = sw.horizontalScrollbar;
            var hSize = hOverflow && hTheme != null && hTheme.size > 0f ? Mathf.Max(0f, hTheme.size) : 0f;
            var hSpacing = hSize > 0f && hTheme != null ? Mathf.Max(0f, hTheme.spacing) : 0f;
            var hReserve = hSize > 0f ? hSize + hSpacing : 0f;
            var labelH = sw.showSizeLabel ? Mathf.Max(0f, sw.sizeLabelHeight) : 0f;
            var maxHeight = Mathf.Max(1f, sw.maxHeight);
            var availableBody = Mathf.Max(1f, maxHeight - padding * 2f - headerH - hReserve - labelH);
            var bodyViewportH = Mathf.Min(bodyTotalHeight, availableBody);
            return bodyTotalHeight > bodyViewportH + 0.5f;
        }

        private void BuildInline(TableLayoutData layout, MarkdownRenderContext context, MarkdownTableTheme theme)
        {
            MarkdownUi.PlaceTopLeft(_inlineRoot, 0f, theme.marginTop, Mathf.Max(1f, layout.TableWidth), Mathf.Max(0f, layout.TableHeight));
            _bgCursor = 0;
            _cellCursor = 0;
            _flowCursor = 0;
            _lineCursor = 0;

            if (layout.ColumnCount <= 0 || layout.RowCount <= 0)
            {
                HideUnusedImages(_inlineRowBackgrounds, _bgCursor);
                HideUnusedTexts(_inlineCells, _cellCursor);
                HideUnusedFlows(_inlineFlows, _flowCursor);
                HideUnusedImages(_inlineLines, _lineCursor);
                return;
            }

            for (var r = 0; r < layout.RowCount; r++)
            {
                var rowHeight = layout.RowHeights[r];
                var rowY = layout.RowY[r];
                var isHeader = r < layout.HeaderRowCount;
                var bodyOrdinal = Mathf.Max(0, r - layout.HeaderRowCount);
                var rowColor = TableRendering.ResolveRowBackground(isHeader, bodyOrdinal, context);
                if (rowColor.a > 0.001f)
                {
                    var bg = NextInlineBackground();
                    bg.color = rowColor;
                    MarkdownUi.PlaceTopLeft(bg.rectTransform, 0f, rowY, layout.TableWidth, rowHeight);
                }

                var cells = layout.Rows[r];
                for (var c = 0; c < cells.Length; c++)
                {
                    var cell = cells[c];
                    if (cell.Column < 0 || cell.Column >= layout.ColumnCount)
                    {
                        continue;
                    }
                    var span = Mathf.Max(1, Mathf.Min(cell.ColumnSpan, layout.ColumnCount - cell.Column));
                    var cellWidth = 0f;
                    for (var k = 0; k < span; k++)
                    {
                        cellWidth += layout.ColumnWidths[cell.Column + k];
                    }
                    var hpad = TableRendering.ResolveCellHorizontalPadding(isHeader, context);
                    var vpad = TableRendering.ResolveCellVerticalPadding(isHeader, context);
                    if (ShouldUseFlowCell(cell, theme))
                    {
                        var flow = NextInlineFlow();
                        var flowStyle = MarkdownInlineFlowStyle.ForTableCell(context, isHeader, layout.Alignments[cell.Column]);
                        flow.SetContent(cell.Segments, context, flowStyle);
                        var innerWidth = Mathf.Max(0f, cellWidth - hpad * 2f);
                        var innerHeight = Mathf.Max(0f, rowHeight - vpad * 2f);
                        flow.Measure(innerWidth, context);
                        MarkdownUi.PlaceTopLeft(flow.Root,
                            layout.ColumnX[cell.Column] + hpad,
                            rowY + vpad,
                            innerWidth,
                            innerHeight);
                        continue;
                    }
                    var text = NextInlineCell();
                    TableRendering.ApplyCellStyle(text, isHeader, layout.Alignments[cell.Column], context);
                    TableRendering.ApplyCellContent(text, cell, context);
                    MarkdownUi.PlaceTopLeft(text.rectTransform,
                        layout.ColumnX[cell.Column] + hpad,
                        rowY + vpad,
                        Mathf.Max(0f, cellWidth - hpad * 2f),
                        Mathf.Max(0f, rowHeight - vpad * 2f));
                }
            }

            var borderColor = theme.borderColor;
            if (borderColor.a > 0.001f)
            {
                var rowDivider = Mathf.Max(0f, theme.rowDividerWidth);
                if (rowDivider > 0f)
                {
                    for (var r = 0; r < layout.RowCount; r++)
                    {
                        var line = NextInlineLine();
                        line.color = borderColor;
                        MarkdownUi.PlaceTopLeft(line.rectTransform, 0f, layout.RowY[r] + layout.RowHeights[r] - rowDivider, layout.TableWidth, rowDivider);
                    }
                }
                var colDivider = Mathf.Max(0f, theme.columnDividerWidth);
                if (colDivider > 0f)
                {
                    for (var c = 1; c < layout.ColumnCount; c++)
                    {
                        var line = NextInlineLine();
                        line.color = borderColor;
                        MarkdownUi.PlaceTopLeft(line.rectTransform, layout.ColumnX[c] - colDivider * 0.5f, 0f, colDivider, layout.TableHeight);
                    }
                }
                var borderWidth = Mathf.Max(0f, theme.borderWidth);
                if (borderWidth > 0f)
                {
                    var top = NextInlineLine();
                    top.color = borderColor;
                    MarkdownUi.PlaceTopLeft(top.rectTransform, 0f, 0f, layout.TableWidth, borderWidth);
                    var bottom = NextInlineLine();
                    bottom.color = borderColor;
                    MarkdownUi.PlaceTopLeft(bottom.rectTransform, 0f, Mathf.Max(0f, layout.TableHeight - borderWidth), layout.TableWidth, borderWidth);
                    var left = NextInlineLine();
                    left.color = borderColor;
                    MarkdownUi.PlaceTopLeft(left.rectTransform, 0f, 0f, borderWidth, layout.TableHeight);
                    var right = NextInlineLine();
                    right.color = borderColor;
                    MarkdownUi.PlaceTopLeft(right.rectTransform, Mathf.Max(0f, layout.TableWidth - borderWidth), 0f, borderWidth, layout.TableHeight);
                }
            }

            HideUnusedImages(_inlineRowBackgrounds, _bgCursor);
            HideUnusedTexts(_inlineCells, _cellCursor);
            HideUnusedFlows(_inlineFlows, _flowCursor);
            HideUnusedImages(_inlineLines, _lineCursor);
        }

        private static bool ShouldUseFlowCell(TableCellData cell, MarkdownTableTheme theme)
        {
            return cell != null && cell.HasImages && cell.Segments != null && cell.Segments.Count > 0
                && theme != null && theme.image != null && theme.image.enabled;
        }

        private MarkdownInlineFlow NextInlineFlow()
        {
            MarkdownInlineFlow flow;
            if (_flowCursor < _inlineFlows.Count)
            {
                flow = _inlineFlows[_flowCursor];
            }
            else
            {
                flow = new MarkdownInlineFlow(_inlineRoot, "CellFlow");
                _inlineFlows.Add(flow);
            }
            _flowCursor++;
            flow.Root.gameObject.SetActive(true);
            return flow;
        }

        private Image NextInlineBackground()
        {
            Image image;
            if (_bgCursor < _inlineRowBackgrounds.Count)
            {
                image = _inlineRowBackgrounds[_bgCursor];
            }
            else
            {
                image = MarkdownUi.CreateImage("RowBackground", _inlineRoot, Color.gray);
                _inlineRowBackgrounds.Add(image);
            }
            _bgCursor++;
            image.gameObject.SetActive(true);
            // Row backgrounds must always stay behind every cell text, even when cell objects are recycled from
            // earlier streaming snapshots (otherwise a later-created background can cover an older pooled cell).
            image.rectTransform.SetAsFirstSibling();
            return image;
        }

        private TextMeshProUGUI NextInlineCell()
        {
            TextMeshProUGUI text;
            if (_cellCursor < _inlineCells.Count)
            {
                text = _inlineCells[_cellCursor];
            }
            else
            {
                text = MarkdownUi.CreateText("Cell", _inlineRoot);
                _inlineCells.Add(text);
            }
            _cellCursor++;
            text.gameObject.SetActive(true);
            return text;
        }

        private Image NextInlineLine()
        {
            Image image;
            if (_lineCursor < _inlineLines.Count)
            {
                image = _inlineLines[_lineCursor];
            }
            else
            {
                image = MarkdownUi.CreateImage("TableLine", _inlineRoot, Color.gray);
                _inlineLines.Add(image);
            }
            _lineCursor++;
            image.gameObject.SetActive(true);
            image.rectTransform.SetAsLastSibling();
            return image;
        }

        private static void HideUnusedImages(List<Image> list, int from)
        {
            for (var i = from; i < list.Count; i++)
            {
                if (list[i] != null && list[i].gameObject.activeSelf)
                {
                    list[i].gameObject.SetActive(false);
                }
            }
        }

        private static void HideUnusedTexts(List<TextMeshProUGUI> list, int from)
        {
            for (var i = from; i < list.Count; i++)
            {
                if (list[i] != null && list[i].gameObject.activeSelf)
                {
                    list[i].gameObject.SetActive(false);
                }
            }
        }

        private static void HideUnusedFlows(List<MarkdownInlineFlow> list, int from)
        {
            for (var i = from; i < list.Count; i++)
            {
                var flow = list[i];
                if (flow == null)
                {
                    continue;
                }
                if (flow.RowCount > 0)
                {
                    flow.Clear();
                }
                if (flow.Root.gameObject.activeSelf)
                {
                    flow.Root.gameObject.SetActive(false);
                }
            }
        }

        protected override void OnThemeChanged()
        {
            if (Node == null || Context == null)
            {
                return;
            }
            RequestRelayout();
        }

        protected override void OnRecycled()
        {
            for (var i = 0; i < _inlineFlows.Count; i++)
            {
                var flow = _inlineFlows[i];
                if (flow != null)
                {
                    flow.Clear();
                    flow.Root.gameObject.SetActive(false);
                }
            }
            if (_inlineRoot != null)
            {
                _inlineRoot.gameObject.SetActive(false);
            }
            if (_scrollWindow != null)
            {
                _scrollWindow.SetVisible(false);
            }
            _lastLayout = null;
            _lastTableKey = long.MinValue;
            if (_scrollWindow != null)
            {
                _scrollWindow.ResetScroll();
            }
        }
    }
}
