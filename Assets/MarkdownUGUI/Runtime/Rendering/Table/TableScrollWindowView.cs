using System.Collections.Generic;
using System.Globalization;
using MarkdownUGUI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MarkdownUGUI.Rendering
{
    /// <summary>
    /// Bounded scroll viewport used by large tables. The table stays in the document flow; rows are virtualized,
    /// the header can stick to the top, and both scrollbars are themed.
    /// </summary>
    public sealed class TableScrollWindowView
    {
        private sealed class RowSlot
        {
            public RectTransform Root;
            public Image Background;
            public TextMeshProUGUI[] Cells;
            public MarkdownInlineFlow[] CellFlows;
            public Image Separator;
        }

        private readonly RectTransform _root;
        private Image _background;
        private Image _borderTop;
        private Image _borderBottom;
        private Image _borderLeft;
        private Image _borderRight;
        private TextMeshProUGUI _sizeLabel;

        private RectTransform _outerScrollRoot;
        private ScrollRect _outerScroll;
        private RectTransform _outerViewport;
        private RectTransform _hContent;
        private RectTransform _headerRoot;
        private RectTransform _bodyScrollRoot;
        private ScrollRect _bodyScroll;
        private RectTransform _bodyViewport;
        private Image _bodyHit;
        private RectTransform _bodyContent;
        private Scrollbar _vScrollbar;
        private Scrollbar _hScrollbar;
        private MarkdownScrollWheelForwarder _headerWheel;
        private MarkdownScrollWheelForwarder _rootWheel;
        private MarkdownScrollWheelForwarder _bodyWheel;

        private readonly List<Image> _headerBackgrounds = new List<Image>();
        private readonly List<TextMeshProUGUI> _headerTexts = new List<TextMeshProUGUI>();
        private readonly List<MarkdownInlineFlow> _headerFlows = new List<MarkdownInlineFlow>();
        private readonly List<Image> _headerLines = new List<Image>();
        private readonly List<Image> _bodyVerticalLines = new List<Image>();
        private readonly List<RowSlot> _rowSlots = new List<RowSlot>();
        private int _headerBgCursor;
        private int _headerTextCursor;
        private int _headerFlowCursor;
        private int _headerLineCursor;
        private int _bodyLineCursor;

        private TableLayoutData _layout;
        private MarkdownRenderContext _context;
        private bool _skeletonBuilt;
        private bool _hasLayout;
        private bool _sticky;
        private int _bodyStartRow;
        private float _bodyStartY;
        private float _tableWidth;
        private float _windowWidth;
        private float _windowHeight;
        private float _bodyViewportHeight;
        private float _bodyContentHeight;

        public RectTransform Root => _root;
        public float WindowHeight => _windowHeight;
        public bool IsStickyHeader => _sticky;
        public bool HorizontalOverflow { get; private set; }
        public bool VerticalOverflow { get; private set; }
        public ScrollRect BodyScroll => _bodyScroll;
        public bool VerticalScrollbarReserved { get; private set; }
        public RectTransform HeaderRoot => _headerRoot;
        public RectTransform BodyContentRoot => _bodyContent;
        public TableLayoutData Layout => _layout;

        public int ActiveRowSlotCount
        {
            get
            {
                var count = 0;
                for (var i = 0; i < _rowSlots.Count; i++)
                {
                    if (_rowSlots[i] != null && _rowSlots[i].Root != null && _rowSlots[i].Root.gameObject.activeSelf)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public void SetBodyScrollNormalized(float value)
        {
            if (_bodyScroll != null)
            {
                _bodyScroll.verticalNormalizedPosition = Mathf.Clamp01(value);
                UpdateVisibleRows();
            }
        }

        public void SetHorizontalScrollNormalized(float value)
        {
            if (_outerScroll != null)
            {
                _outerScroll.horizontalNormalizedPosition = Mathf.Clamp01(value);
            }
        }

        public TableScrollWindowView(RectTransform parent)
        {
            _root = MarkdownUi.CreateRect("TableScrollWindow", parent);
            _root.anchorMin = new Vector2(0f, 1f);
            _root.anchorMax = new Vector2(0f, 1f);
            _root.pivot = new Vector2(0f, 1f);
            _root.gameObject.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            if (_root != null && _root.gameObject.activeSelf != visible)
            {
                _root.gameObject.SetActive(visible);
            }
            if (!visible)
            {
                ClearFlows();
            }
        }

        private void ClearFlows()
        {
            for (var i = 0; i < _headerFlows.Count; i++)
            {
                var flow = _headerFlows[i];
                if (flow != null && flow.RowCount > 0)
                {
                    flow.Clear();
                }
            }
            for (var i = 0; i < _rowSlots.Count; i++)
            {
                var flows = _rowSlots[i].CellFlows;
                if (flows == null)
                {
                    continue;
                }
                for (var k = 0; k < flows.Length; k++)
                {
                    if (flows[k] != null && flows[k].RowCount > 0)
                    {
                        flows[k].Clear();
                    }
                }
            }
        }

        /// <summary>Reset scroll memory so the next layout starts at the top-left of the table.</summary>
        public void ResetScroll()
        {
            _hasLayout = false;
        }

        private void EnsureSkeleton()
        {
            if (_skeletonBuilt)
            {
                return;
            }
            _skeletonBuilt = true;

            _background = MarkdownUi.CreateImage("WindowBackground", _root, Color.white);
            _background.raycastTarget = true;
            _borderTop = MarkdownUi.CreateImage("BorderTop", _root, Color.gray);
            _borderBottom = MarkdownUi.CreateImage("BorderBottom", _root, Color.gray);
            _borderLeft = MarkdownUi.CreateImage("BorderLeft", _root, Color.gray);
            _borderRight = MarkdownUi.CreateImage("BorderRight", _root, Color.gray);
            _sizeLabel = MarkdownUi.CreateText("SizeLabel", _root);
            _sizeLabel.raycastTarget = false;

            _outerScrollRoot = MarkdownUi.CreateRect("HorizontalScroll", _root);
            _outerViewport = MarkdownUi.CreateRect("HorizontalViewport", _outerScrollRoot);
            MarkdownUi.Stretch(_outerViewport);
            _outerViewport.gameObject.AddComponent<RectMask2D>();
            _hContent = MarkdownUi.CreateRect("HorizontalContent", _outerViewport);
            _headerRoot = MarkdownUi.CreateRect("Header", _hContent);
            _bodyScrollRoot = MarkdownUi.CreateRect("BodyScroll", _hContent);
            _bodyViewport = MarkdownUi.CreateRect("BodyViewport", _bodyScrollRoot);
            MarkdownUi.Stretch(_bodyViewport);
            _bodyViewport.gameObject.AddComponent<RectMask2D>();
            _bodyHit = MarkdownUi.CreateImage("HitArea", _bodyViewport, new Color(0f, 0f, 0f, 0f));
            MarkdownUi.Stretch(_bodyHit.rectTransform);
            _bodyHit.raycastTarget = true;
            _bodyContent = MarkdownUi.CreateRect("BodyContent", _bodyViewport);

            _outerScroll = _outerScrollRoot.gameObject.AddComponent<ScrollRect>();
            _outerScroll.viewport = _outerViewport;
            _outerScroll.content = _hContent;
            _outerScroll.horizontal = true;
            _outerScroll.vertical = false;
            _outerScroll.movementType = ScrollRect.MovementType.Clamped;
            _outerScroll.inertia = false;
            _outerScroll.scrollSensitivity = 20f;

            _bodyScroll = _bodyScrollRoot.gameObject.AddComponent<ScrollRect>();
            _bodyScroll.viewport = _bodyViewport;
            _bodyScroll.content = _bodyContent;
            _bodyScroll.horizontal = false;
            _bodyScroll.vertical = true;
            _bodyScroll.movementType = ScrollRect.MovementType.Clamped;
            _bodyScroll.inertia = true;
            _bodyScroll.scrollSensitivity = 20f;

            _vScrollbar = CreateScrollbar(_root, true, "VerticalScrollbar");
            _hScrollbar = CreateScrollbar(_root, false, "HorizontalScrollbar");
            _bodyScroll.verticalScrollbar = _vScrollbar;
            _outerScroll.horizontalScrollbar = _hScrollbar;

            _headerWheel = _headerRoot.gameObject.AddComponent<MarkdownScrollWheelForwarder>();
            _headerWheel.target = _bodyScroll;
            _rootWheel = _root.gameObject.AddComponent<MarkdownScrollWheelForwarder>();
            _rootWheel.target = _bodyScroll;
            _bodyWheel = _bodyHit.gameObject.AddComponent<MarkdownScrollWheelForwarder>();
            _bodyWheel.target = _bodyScroll;

            _bodyScroll.onValueChanged.AddListener(OnBodyScrollChanged);
        }

        private static Scrollbar CreateScrollbar(RectTransform parent, bool vertical, string name)
        {
            var rect = MarkdownUi.CreateRect(name, parent);
            var track = rect.gameObject.AddComponent<Image>();
            track.color = new Color(0.9f, 0.9f, 0.9f, 1f);
            track.raycastTarget = true;

            var sliding = MarkdownUi.CreateRect("SlidingArea", rect);
            MarkdownUi.Stretch(sliding);
            var handleRect = MarkdownUi.CreateRect("Handle", sliding);
            handleRect.anchorMin = Vector2.zero;
            handleRect.anchorMax = Vector2.one;
            handleRect.offsetMin = Vector2.zero;
            handleRect.offsetMax = Vector2.zero;
            var handle = handleRect.gameObject.AddComponent<Image>();
            handle.color = new Color(0.7f, 0.7f, 0.7f, 1f);
            handle.raycastTarget = true;

            var scrollbar = rect.gameObject.AddComponent<Scrollbar>();
            scrollbar.handleRect = handleRect;
            scrollbar.targetGraphic = handle;
            scrollbar.direction = vertical ? Scrollbar.Direction.BottomToTop : Scrollbar.Direction.LeftToRight;
            scrollbar.transition = Selectable.Transition.None;
            scrollbar.size = 1f;
            scrollbar.value = 0f;
            return scrollbar;
        }

        private void OnBodyScrollChanged(Vector2 _)
        {
            UpdateVisibleRows();
        }

        public float Measure(TableLayoutData layout, float windowWidth, MarkdownRenderContext context, bool reserveVerticalScrollbar)
        {
            EnsureSkeleton();
            _layout = layout;
            _context = context;
            _windowWidth = Mathf.Max(1f, windowWidth);

            var sw = context.Theme.Table.scrollWindow;
            var tableTheme = context.Theme.Table;
            var padding = Mathf.Max(0f, sw.padding);
            var vTheme = sw.verticalScrollbar;
            var hTheme = sw.horizontalScrollbar;
            var vSize = Mathf.Max(0f, vTheme.size);
            var vSpacing = Mathf.Max(0f, vTheme.spacing);
            var vReserve = reserveVerticalScrollbar && vSize > 0f ? vSize + vSpacing : 0f;
            VerticalScrollbarReserved = reserveVerticalScrollbar && vSize > 0f;
            var contentW = Mathf.Max(1f, _windowWidth - padding * 2f);
            var outerW = Mathf.Max(1f, contentW - vReserve);
            _sticky = sw.stickyHeader;
            _bodyStartRow = _sticky ? layout.HeaderRowCount : 0;
            _bodyStartY = _bodyStartRow > 0 && _bodyStartRow < layout.RowY.Length ? layout.RowY[_bodyStartRow] : 0f;
            var headerH = _sticky ? layout.HeaderHeight : 0f;
            var bodyTotalHeight = Mathf.Max(0f, layout.TableHeight - _bodyStartY);
            _tableWidth = Mathf.Max(1f, layout.TableWidth);
            var hOverflow = _tableWidth > outerW + 0.5f;
            var hSize = hOverflow && hTheme.size > 0f ? Mathf.Max(0f, hTheme.size) : 0f;
            var hSpacing = hSize > 0f ? Mathf.Max(0f, hTheme.spacing) : 0f;
            var hReserve = hSize > 0f ? hSize + hSpacing : 0f;
            var labelH = sw.showSizeLabel ? Mathf.Max(0f, sw.sizeLabelHeight) : 0f;
            var maxHeight = Mathf.Max(1f, sw.maxHeight);
            var availableBody = Mathf.Max(1f, maxHeight - padding * 2f - headerH - hReserve - labelH);
            var bodyViewportH = Mathf.Min(bodyTotalHeight, availableBody);
            if (bodyViewportH <= 0.01f && bodyTotalHeight > 0f)
            {
                bodyViewportH = Mathf.Min(bodyTotalHeight, 1f);
            }
            _bodyViewportHeight = bodyViewportH;
            _bodyContentHeight = bodyTotalHeight;
            _windowHeight = padding * 2f + headerH + bodyViewportH + hReserve + labelH;
            HorizontalOverflow = hOverflow;
            VerticalOverflow = bodyTotalHeight > bodyViewportH + 0.5f;
            // A window that only scrolls horizontally must not swallow vertical wheel input.
            if (_bodyScroll != null)
            {
                _bodyScroll.enabled = VerticalOverflow;
            }

            var previousV = _bodyScroll != null && _hasLayout ? _bodyScroll.verticalNormalizedPosition : 1f;
            var previousH = _outerScroll != null && _hasLayout ? _outerScroll.horizontalNormalizedPosition : 0f;

            // Window chrome.
            MarkdownUi.PlaceTopLeft(_background.rectTransform, 0f, 0f, _windowWidth, _windowHeight);
            _background.color = sw.backgroundColor;
            var borderW = Mathf.Max(0f, sw.borderWidth);
            var showBorder = borderW > 0f && sw.borderColor.a > 0.001f;
            _borderTop.gameObject.SetActive(showBorder);
            _borderBottom.gameObject.SetActive(showBorder);
            _borderLeft.gameObject.SetActive(showBorder);
            _borderRight.gameObject.SetActive(showBorder);
            if (showBorder)
            {
                var borderColor = sw.borderColor;
                _borderTop.color = borderColor;
                _borderBottom.color = borderColor;
                _borderLeft.color = borderColor;
                _borderRight.color = borderColor;
                MarkdownUi.PlaceTopLeft(_borderTop.rectTransform, 0f, 0f, _windowWidth, borderW);
                MarkdownUi.PlaceTopLeft(_borderBottom.rectTransform, 0f, _windowHeight - borderW, _windowWidth, borderW);
                MarkdownUi.PlaceTopLeft(_borderLeft.rectTransform, 0f, 0f, borderW, _windowHeight);
                MarkdownUi.PlaceTopLeft(_borderRight.rectTransform, _windowWidth - borderW, 0f, borderW, _windowHeight);
            }

            // Outer horizontal scroll area (header + body move horizontally together).
            var outerHeight = headerH + bodyViewportH;
            MarkdownUi.PlaceTopLeft(_outerScrollRoot, padding, padding, outerW, outerHeight);
            MarkdownUi.PlaceTopLeft(_hContent, 0f, 0f, _tableWidth, outerHeight);
            MarkdownUi.PlaceTopLeft(_headerRoot, 0f, 0f, _tableWidth, headerH);
            MarkdownUi.PlaceTopLeft(_bodyScrollRoot, 0f, headerH, _tableWidth, bodyViewportH);
            MarkdownUi.PlaceTopLeft(_bodyContent, 0f, 0f, _tableWidth, Mathf.Max(0f, bodyTotalHeight));

            // Scrollbars.
            var vBarActive = reserveVerticalScrollbar && (bodyTotalHeight > bodyViewportH + 0.5f || !vTheme.autoHide);
            var hBarActive = hOverflow || !hTheme.autoHide;
            _outerScroll.horizontalScrollbarVisibility = hTheme.autoHide ? ScrollRect.ScrollbarVisibility.AutoHide : ScrollRect.ScrollbarVisibility.Permanent;
            if (vSize > 0f && reserveVerticalScrollbar)
            {
                _bodyScroll.verticalScrollbar = _vScrollbar;
                _bodyScroll.verticalScrollbarVisibility = vTheme.autoHide ? ScrollRect.ScrollbarVisibility.AutoHide : ScrollRect.ScrollbarVisibility.Permanent;
                MarkdownUi.PlaceTopLeft(_vScrollbar.GetComponent<RectTransform>(), padding + outerW + vSpacing, padding + headerH, vSize, bodyViewportH);
                _vScrollbar.GetComponent<Image>().color = vTheme.trackColor;
                ((Image)_vScrollbar.targetGraphic).color = vTheme.handleColor;
                _vScrollbar.gameObject.SetActive(vBarActive);
            }
            else
            {
                _bodyScroll.verticalScrollbar = null;
                _vScrollbar.gameObject.SetActive(false);
            }
            if (hTheme.size > 0f)
            {
                _outerScroll.horizontalScrollbar = _hScrollbar;
                MarkdownUi.PlaceTopLeft(_hScrollbar.GetComponent<RectTransform>(), padding, padding + outerHeight + hSpacing, outerW, Mathf.Max(0f, hTheme.size));
                _hScrollbar.GetComponent<Image>().color = hTheme.trackColor;
                ((Image)_hScrollbar.targetGraphic).color = hTheme.handleColor;
                _hScrollbar.gameObject.SetActive(hBarActive);
            }
            else
            {
                _outerScroll.horizontalScrollbar = null;
                _hScrollbar.gameObject.SetActive(false);
            }

            // Optional size label.
            if (sw.showSizeLabel && labelH > 0f)
            {
                _sizeLabel.gameObject.SetActive(true);
                var style = new MarkdownTextTheme
                {
                    font = context.Theme.Text.font,
                    fontSize = sw.sizeLabelFontSize,
                    color = sw.sizeLabelColor,
                    fontStyle = FontStyles.Normal,
                    alignment = TextAlignmentOptions.MidlineLeft,
                    lineSpacing = 0f,
                    paragraphSpacing = 0f,
                    characterSpacing = 0f,
                    wordSpacing = 0f,
                    enableWordWrapping = false,
                    richText = true,
                };
                MarkdownUi.ApplyTextTheme(_sizeLabel, style, context.Logger);
                string formatted;
                try
                {
                    formatted = string.Format(CultureInfo.InvariantCulture, sw.sizeLabelFormat ?? "{0} x {1}", layout.RowCount, layout.ColumnCount);
                }
                catch (System.FormatException)
                {
                    formatted = layout.RowCount + " x " + layout.ColumnCount;
                }
                _sizeLabel.text = MarkdownUi.Noparse(formatted);
                MarkdownUi.PlaceTopLeft(_sizeLabel.rectTransform, padding, padding + outerHeight + hReserve, contentW, labelH);
            }
            else
            {
                _sizeLabel.gameObject.SetActive(false);
            }

            var documentScroll = context.View != null ? context.View.GetComponentInParent<ScrollRect>() : null;
            _headerWheel.enabled = sw.wheelScrollEnabled;
            _rootWheel.enabled = sw.wheelScrollEnabled;
            _bodyWheel.enabled = sw.wheelScrollEnabled;
            _headerWheel.fallback = documentScroll;
            _rootWheel.fallback = documentScroll;
            _bodyWheel.fallback = documentScroll;
            BuildHeader(layout, context, headerH, tableTheme);
            BuildBodyVerticalLines(layout, context, bodyTotalHeight);
            RestoreScrollPositions(previousV, previousH);
            _hasLayout = true;
            UpdateVisibleRows();

            // Borders are created before the scroll hierarchy; bring them to the front so opaque row/header
            // backgrounds never cover the outer frame (especially the left/right edges).
            if (showBorder)
            {
                _borderTop.rectTransform.SetAsLastSibling();
                _borderBottom.rectTransform.SetAsLastSibling();
                _borderLeft.rectTransform.SetAsLastSibling();
                _borderRight.rectTransform.SetAsLastSibling();
            }

            _root.gameObject.SetActive(true);
            return _windowHeight;
        }

        private void RestoreScrollPositions(float previousV, float previousH)
        {
            if (_bodyScroll == null || _outerScroll == null)
            {
                return;
            }
            if (_bodyContentHeight > _bodyViewportHeight + 0.5f)
            {
                _bodyScroll.verticalNormalizedPosition = Mathf.Clamp01(previousV);
            }
            else
            {
                _bodyScroll.verticalNormalizedPosition = 1f;
            }
            if (_tableWidth > _outerScrollRoot.rect.width + 0.5f)
            {
                _outerScroll.horizontalNormalizedPosition = Mathf.Clamp01(previousH);
            }
            else
            {
                _outerScroll.horizontalNormalizedPosition = 0f;
            }
        }

        private void BuildHeader(TableLayoutData layout, MarkdownRenderContext context, float headerH, MarkdownTableTheme tableTheme)
        {
            _headerBgCursor = 0;
            _headerTextCursor = 0;
            _headerFlowCursor = 0;
            _headerLineCursor = 0;

            if (headerH <= 0.01f || layout.HeaderRowCount == 0)
            {
                HideUnused(_headerBackgrounds, _headerBgCursor);
                HideUnused(_headerTexts, _headerTextCursor);
                HideUnusedFlows(_headerFlows, _headerFlowCursor);
                HideUnused(_headerLines, _headerLineCursor);
                _headerRoot.gameObject.SetActive(false);
                return;
            }
            _headerRoot.gameObject.SetActive(true);

            var headerTheme = tableTheme.header;
            var borderColor = tableTheme.borderColor;
            for (var r = 0; r < layout.HeaderRowCount; r++)
            {
                var rowHeight = layout.RowHeights[r];
                var rowY = layout.RowY[r];
                var bg = NextHeaderBackground();
                bg.raycastTarget = true;
                bg.color = headerTheme.backgroundColor;
                MarkdownUi.PlaceTopLeft(bg.rectTransform, 0f, rowY, _tableWidth, rowHeight);

                var cells = layout.Rows[r];
                for (var c = 0; c < cells.Length; c++)
                {
                    var cell = cells[c];
                    if (cell.Column < 0 || cell.Column >= layout.ColumnCount)
                    {
                        continue;
                    }
                    var span = Mathf.Max(1, Mathf.Min(cell.ColumnSpan, layout.ColumnCount - cell.Column));
                    var width = 0f;
                    for (var k = 0; k < span; k++)
                    {
                        width += layout.ColumnWidths[cell.Column + k];
                    }
                    var hpad = headerTheme.horizontalPadding;
                    var vpad = headerTheme.verticalPadding;
                    if (ShouldUseFlowCell(cell, tableTheme))
                    {
                        var flow = NextHeaderFlow();
                        var flowStyle = MarkdownInlineFlowStyle.ForTableCell(context, true, layout.Alignments[cell.Column]);
                        flow.SetContent(cell.Segments, context, flowStyle);
                        var innerWidth = Mathf.Max(0f, width - hpad * 2f);
                        var innerHeight = Mathf.Max(0f, rowHeight - vpad * 2f);
                        flow.Measure(innerWidth, context);
                        MarkdownUi.PlaceTopLeft(flow.Root,
                            layout.ColumnX[cell.Column] + hpad,
                            rowY + vpad,
                            innerWidth,
                            innerHeight);
                        flow.Root.SetAsLastSibling();
                        continue;
                    }
                    var text = NextHeaderText();
                    TableRendering.ApplyCellStyle(text, true, layout.Alignments[cell.Column], context);
                    TableRendering.ApplyCellContent(text, cell, context);
                    MarkdownUi.PlaceTopLeft(text.rectTransform,
                        layout.ColumnX[cell.Column] + hpad,
                        rowY + vpad,
                        Mathf.Max(0f, width - hpad * 2f),
                        Mathf.Max(0f, rowHeight - vpad * 2f));
                }
            }

            var dividerW = Mathf.Max(0f, tableTheme.columnDividerWidth);
            if (dividerW > 0f && borderColor.a > 0.001f)
            {
                for (var c = 1; c < layout.ColumnCount; c++)
                {
                    var line = NextHeaderLine();
                    line.color = borderColor;
                    MarkdownUi.PlaceTopLeft(line.rectTransform, layout.ColumnX[c] - dividerW * 0.5f, 0f, dividerW, headerH);
                }
            }
            if (tableTheme.scrollWindow.stickyHeaderDivider)
            {
                var rowDividerW = Mathf.Max(0f, tableTheme.rowDividerWidth);
                if (rowDividerW > 0f && borderColor.a > 0.001f)
                {
                    var line = NextHeaderLine();
                    line.color = borderColor;
                    MarkdownUi.PlaceTopLeft(line.rectTransform, 0f, headerH - rowDividerW, _tableWidth, rowDividerW);
                }
            }

            HideUnused(_headerBackgrounds, _headerBgCursor);
            HideUnused(_headerTexts, _headerTextCursor);
            HideUnusedFlows(_headerFlows, _headerFlowCursor);
            HideUnused(_headerLines, _headerLineCursor);
        }

        private void BuildBodyVerticalLines(TableLayoutData layout, MarkdownRenderContext context, float bodyHeight)
        {
            _bodyLineCursor = 0;
            var tableTheme = context.Theme.Table;
            var dividerW = Mathf.Max(0f, tableTheme.columnDividerWidth);
            var borderColor = tableTheme.borderColor;
            if (dividerW > 0f && borderColor.a > 0.001f && bodyHeight > 0.01f)
            {
                for (var c = 1; c < layout.ColumnCount; c++)
                {
                    var line = NextBodyLine();
                    line.color = borderColor;
                    MarkdownUi.PlaceTopLeft(line.rectTransform, layout.ColumnX[c] - dividerW * 0.5f, 0f, dividerW, bodyHeight);
                }
            }
            for (var i = _bodyLineCursor; i < _bodyVerticalLines.Count; i++)
            {
                if (_bodyVerticalLines[i] != null)
                {
                    _bodyVerticalLines[i].gameObject.SetActive(false);
                }
            }
        }

        private Image NextHeaderBackground()
        {
            Image image;
            if (_headerBgCursor < _headerBackgrounds.Count)
            {
                image = _headerBackgrounds[_headerBgCursor];
            }
            else
            {
                image = MarkdownUi.CreateImage("HeaderRow", _headerRoot, Color.gray);
                _headerBackgrounds.Add(image);
            }
            _headerBgCursor++;
            image.gameObject.SetActive(true);
            image.rectTransform.SetAsLastSibling();
            return image;
        }

        private TextMeshProUGUI NextHeaderText()
        {
            TextMeshProUGUI text;
            if (_headerTextCursor < _headerTexts.Count)
            {
                text = _headerTexts[_headerTextCursor];
            }
            else
            {
                text = MarkdownUi.CreateText("HeaderCell", _headerRoot);
                _headerTexts.Add(text);
            }
            _headerTextCursor++;
            text.gameObject.SetActive(true);
            text.rectTransform.SetAsLastSibling();
            return text;
        }

        private MarkdownInlineFlow NextHeaderFlow()
        {
            MarkdownInlineFlow flow;
            if (_headerFlowCursor < _headerFlows.Count)
            {
                flow = _headerFlows[_headerFlowCursor];
            }
            else
            {
                flow = new MarkdownInlineFlow(_headerRoot, "HeaderCellFlow");
                _headerFlows.Add(flow);
            }
            _headerFlowCursor++;
            flow.Root.gameObject.SetActive(true);
            return flow;
        }

        private static bool ShouldUseFlowCell(TableCellData cell, MarkdownTableTheme theme)
        {
            return cell != null && cell.HasImages && cell.Segments != null && cell.Segments.Count > 0
                && theme != null && theme.image != null && theme.image.enabled;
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

        private Image NextHeaderLine()
        {
            Image image;
            if (_headerLineCursor < _headerLines.Count)
            {
                image = _headerLines[_headerLineCursor];
            }
            else
            {
                image = MarkdownUi.CreateImage("HeaderLine", _headerRoot, Color.gray);
                _headerLines.Add(image);
            }
            _headerLineCursor++;
            image.gameObject.SetActive(true);
            image.rectTransform.SetAsLastSibling();
            return image;
        }

        private Image NextBodyLine()
        {
            Image image;
            if (_bodyLineCursor < _bodyVerticalLines.Count)
            {
                image = _bodyVerticalLines[_bodyLineCursor];
            }
            else
            {
                image = MarkdownUi.CreateImage("BodyColumnLine", _bodyContent, Color.gray);
                _bodyVerticalLines.Add(image);
            }
            _bodyLineCursor++;
            image.gameObject.SetActive(true);
            image.rectTransform.SetAsLastSibling();
            return image;
        }

        private static void HideUnused<T>(List<T> list, int from) where T : Component
        {
            for (var i = from; i < list.Count; i++)
            {
                if (list[i] != null && list[i].gameObject.activeSelf)
                {
                    list[i].gameObject.SetActive(false);
                }
            }
        }

        private float RowOffset(int rowIndex)
        {
            return _layout.RowY[rowIndex] - _bodyStartY;
        }

        private void UpdateVisibleRows()
        {
            if (_layout == null || _context == null || _bodyContent == null)
            {
                return;
            }
            var totalRows = _layout.RowCount;
            var bodyCount = totalRows - _bodyStartRow;
            if (bodyCount <= 0 || _bodyViewportHeight <= 0f && _bodyContentHeight <= 0f)
            {
                for (var i = 0; i < _rowSlots.Count; i++)
                {
                    _rowSlots[i].Root.gameObject.SetActive(false);
                }
                return;
            }

            var scrollable = Mathf.Max(0f, _bodyContentHeight - _bodyViewportHeight);
            var verticalNorm = Mathf.Clamp01(_bodyScroll.verticalNormalizedPosition);
            var offset = scrollable > 0.01f ? (1f - verticalNorm) * scrollable : 0f;
            var windowTop = offset;
            var windowBottom = offset + _bodyViewportHeight;

            var firstVisible = -1;
            var lastVisible = -1;
            for (var r = _bodyStartRow; r < totalRows; r++)
            {
                var top = RowOffset(r);
                var bottom = top + _layout.RowHeights[r];
                if (bottom > windowTop && top < windowBottom)
                {
                    if (firstVisible < 0)
                    {
                        firstVisible = r;
                    }
                    lastVisible = r;
                }
            }
            if (firstVisible < 0)
            {
                for (var i = 0; i < _rowSlots.Count; i++)
                {
                    _rowSlots[i].Root.gameObject.SetActive(false);
                }
                return;
            }

            var sw = _context.Theme.Table.scrollWindow;
            var buffer = sw.virtualizationEnabled ? Mathf.Max(0, sw.virtualizationBufferRows) : 0;
            var first = Mathf.Max(_bodyStartRow, firstVisible - buffer);
            var last = Mathf.Min(totalRows - 1, lastVisible + buffer);
            if (!sw.virtualizationEnabled)
            {
                first = _bodyStartRow;
                last = totalRows - 1;
            }

            var slotIndex = 0;
            for (var r = first; r <= last; r++)
            {
                var slot = GetRowSlot(slotIndex);
                FillRowSlot(slot, r);
                slotIndex++;
            }
            for (var i = slotIndex; i < _rowSlots.Count; i++)
            {
                if (_rowSlots[i].Root.gameObject.activeSelf)
                {
                    _rowSlots[i].Root.gameObject.SetActive(false);
                }
            }
            for (var i = 0; i < _bodyLineCursor; i++)
            {
                if (_bodyVerticalLines[i] != null)
                {
                    _bodyVerticalLines[i].rectTransform.SetAsLastSibling();
                }
            }
        }

        private RowSlot GetRowSlot(int index)
        {
            while (_rowSlots.Count <= index)
            {
                var slot = new RowSlot();
                slot.Root = MarkdownUi.CreateRect("Row", _bodyContent);
                slot.Background = MarkdownUi.CreateImage("RowBackground", slot.Root, Color.gray);
                slot.Separator = MarkdownUi.CreateImage("RowSeparator", slot.Root, Color.gray);
                slot.Cells = new TextMeshProUGUI[0];
                _rowSlots.Add(slot);
            }
            return _rowSlots[index];
        }

        private void EnsureSlotCells(RowSlot slot, int count)
        {
            if (slot.Cells != null && slot.Cells.Length >= count)
            {
                return;
            }
            var old = slot.Cells;
            var oldFlows = slot.CellFlows;
            slot.Cells = new TextMeshProUGUI[count];
            slot.CellFlows = new MarkdownInlineFlow[count];
            if (old != null)
            {
                for (var i = 0; i < old.Length; i++)
                {
                    slot.Cells[i] = old[i];
                }
            }
            if (oldFlows != null)
            {
                for (var i = 0; i < oldFlows.Length; i++)
                {
                    slot.CellFlows[i] = oldFlows[i];
                }
            }
            var start = old != null ? old.Length : 0;
            for (var i = start; i < count; i++)
            {
                slot.Cells[i] = MarkdownUi.CreateText("Cell", slot.Root);
            }
        }

        private static MarkdownInlineFlow GetSlotCellFlow(RowSlot slot, int index)
        {
            if (slot.CellFlows == null || index >= slot.CellFlows.Length)
            {
                return null;
            }
            var flow = slot.CellFlows[index];
            if (flow == null)
            {
                flow = new MarkdownInlineFlow(slot.Root, "CellFlow");
                slot.CellFlows[index] = flow;
            }
            flow.Root.gameObject.SetActive(true);
            return flow;
        }

        private static void HideSlotCellFlow(RowSlot slot, int index)
        {
            if (slot.CellFlows == null || index >= slot.CellFlows.Length)
            {
                return;
            }
            var flow = slot.CellFlows[index];
            if (flow == null)
            {
                return;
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

        private void FillRowSlot(RowSlot slot, int rowIndex)
        {
            var layout = _layout;
            var context = _context;
            var tableTheme = context.Theme.Table;
            var rowHeight = layout.RowHeights[rowIndex];
            var rowY = RowOffset(rowIndex);
            var isHeader = rowIndex < layout.HeaderRowCount;
            slot.Root.gameObject.SetActive(true);
            MarkdownUi.PlaceTopLeft(slot.Root, 0f, rowY, _tableWidth, rowHeight);

            var bodyRowOrdinal = Mathf.Max(0, rowIndex - layout.HeaderRowCount);
            slot.Background.color = TableRendering.ResolveRowBackground(isHeader, bodyRowOrdinal, context);
            MarkdownUi.PlaceTopLeft(slot.Background.rectTransform, 0f, 0f, _tableWidth, rowHeight);

            var cells = layout.Rows[rowIndex];
            EnsureSlotCells(slot, cells.Length);
            for (var i = 0; i < slot.Cells.Length; i++)
            {
                var text = slot.Cells[i];
                if (i >= cells.Length)
                {
                    if (text.gameObject.activeSelf)
                    {
                        text.gameObject.SetActive(false);
                    }
                    HideSlotCellFlow(slot, i);
                    continue;
                }
                var cell = cells[i];
                if (cell.Column < 0 || cell.Column >= layout.ColumnCount)
                {
                    text.gameObject.SetActive(false);
                    HideSlotCellFlow(slot, i);
                    continue;
                }
                var span = Mathf.Max(1, Mathf.Min(cell.ColumnSpan, layout.ColumnCount - cell.Column));
                var width = 0f;
                for (var k = 0; k < span; k++)
                {
                    width += layout.ColumnWidths[cell.Column + k];
                }
                var hpad = TableRendering.ResolveCellHorizontalPadding(isHeader, context);
                var vpad = TableRendering.ResolveCellVerticalPadding(isHeader, context);
                if (ShouldUseFlowCell(cell, tableTheme))
                {
                    if (text.gameObject.activeSelf)
                    {
                        text.gameObject.SetActive(false);
                    }
                    var flow = GetSlotCellFlow(slot, i);
                    if (flow != null)
                    {
                        var flowStyle = MarkdownInlineFlowStyle.ForTableCell(context, isHeader, layout.Alignments[cell.Column]);
                        flow.SetContent(cell.Segments, context, flowStyle);
                        var innerWidth = Mathf.Max(0f, width - hpad * 2f);
                        var innerHeight = Mathf.Max(0f, rowHeight - vpad * 2f);
                        flow.Measure(innerWidth, context);
                        MarkdownUi.PlaceTopLeft(flow.Root,
                            layout.ColumnX[cell.Column] + hpad,
                            vpad,
                            innerWidth,
                            innerHeight);
                        flow.Root.SetAsLastSibling();
                    }
                    continue;
                }
                HideSlotCellFlow(slot, i);
                text.gameObject.SetActive(true);
                TableRendering.ApplyCellStyle(text, isHeader, layout.Alignments[cell.Column], context);
                TableRendering.ApplyCellContent(text, cell, context);
                MarkdownUi.PlaceTopLeft(text.rectTransform,
                    layout.ColumnX[cell.Column] + hpad,
                    vpad,
                    Mathf.Max(0f, width - hpad * 2f),
                    Mathf.Max(0f, rowHeight - vpad * 2f));
            }

            var rowDividerW = Mathf.Max(0f, tableTheme.rowDividerWidth);
            var showSeparator = rowDividerW > 0f && tableTheme.borderColor.a > 0.001f && rowIndex < layout.RowCount - 1;
            slot.Separator.gameObject.SetActive(showSeparator);
            if (showSeparator)
            {
                slot.Separator.color = tableTheme.borderColor;
                MarkdownUi.PlaceTopLeft(slot.Separator.rectTransform, 0f, rowHeight - rowDividerW, _tableWidth, rowDividerW);
                slot.Separator.rectTransform.SetAsLastSibling();
            }
        }
    }
}
