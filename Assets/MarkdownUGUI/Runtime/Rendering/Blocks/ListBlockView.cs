using System.Collections.Generic;
using System.Globalization;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MarkdownUGUI.Rendering
{
    public sealed class ListBlockView : MarkdownBlockView
    {
        private sealed class Row
        {
            public ListItemBlock Item;
            public RectTransform Root;
            public TextMeshProUGUI Marker;
            public RectTransform ContentRoot;
            public BlockViewCollection Content;
            public RectTransform CheckRoot;
            public Image BoxOuter;
            public Image BoxInner;
            public Image Stroke1;
            public Image Stroke2;
        }

        private readonly List<Row> _rows = new List<Row>();

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            RebuildRows(context);
        }

        private void RebuildRows(MarkdownRenderContext context)
        {
            DestroyRows();
            var list = (ListBlock)Node;
            if (list == null)
            {
                return;
            }
            for (var i = 0; i < list.Items.Count; i++)
            {
                var item = list.Items[i];
                var row = new Row { Item = item };
                row.Root = MarkdownUi.CreateRect("ListItem", transform);
                row.Marker = MarkdownUi.CreateText("Marker", row.Root);
                row.ContentRoot = MarkdownUi.CreateRect("Content", row.Root);
                row.Content = new BlockViewCollection(row.ContentRoot, 0f);

                var boxSize = context.Theme.List.taskBoxSize;
                row.CheckRoot = MarkdownUi.CreateRect("Checkbox", row.Root);
                row.BoxOuter = MarkdownUi.CreateImage("BoxOuter", row.CheckRoot, Context.Theme.List.taskBoxBorderColor);
                row.BoxInner = MarkdownUi.CreateImage("BoxInner", row.CheckRoot, Context.Theme.List.taskBoxBackgroundColor);
                row.Stroke1 = MarkdownUi.CreateImage("Stroke1", row.CheckRoot, Context.Theme.List.taskCheckColor);
                row.Stroke2 = MarkdownUi.CreateImage("Stroke2", row.CheckRoot, Context.Theme.List.taskCheckColor);
                row.Stroke1.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                row.Stroke2.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                row.Stroke1.rectTransform.anchorMin = row.Stroke1.rectTransform.anchorMax = new Vector2(0f, 1f);
                row.Stroke2.rectTransform.anchorMin = row.Stroke2.rectTransform.anchorMax = new Vector2(0f, 1f);
                var showBox = item.IsTask;
                row.CheckRoot.gameObject.SetActive(showBox);
                row.Stroke1.gameObject.SetActive(showBox && item.IsChecked);
                row.Stroke2.gameObject.SetActive(showBox && item.IsChecked);
                _rows.Add(row);
            }
        }

        private void ApplyThemeToRows(MarkdownRenderContext context)
        {
            if (_rows.Count == 0)
            {
                return;
            }
            var theme = context.Theme;
            var listTheme = theme.List;
            var list = (ListBlock)Node;
            for (var i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                var marker = row.Marker;
                marker.font = MarkdownUi.ResolveFont(theme.Text.font, context.Logger);
                marker.spriteAsset = MarkdownUi.ResolveSpriteAsset(theme.Text.spriteAsset);
                marker.fontSize = theme.Text.fontSize * Mathf.Max(0.1f, listTheme.markerFontSizeScale);
                marker.color = listTheme.markerColor;
                marker.fontStyle = FontStyles.Normal;
                marker.alignment = TextAlignmentOptions.TopLeft;
                marker.lineSpacing = theme.Text.lineSpacing;
                marker.enableWordWrapping = false;
                marker.richText = false;
                marker.text = GetMarkerText(list, i, row.Item, listTheme);
                marker.raycastTarget = false;

                if (row.Item.IsTask)
                {
                    row.BoxOuter.color = listTheme.taskBoxBorderColor;
                    row.BoxInner.color = listTheme.taskBoxBackgroundColor;
                    row.Stroke1.color = listTheme.taskCheckColor;
                    row.Stroke2.color = listTheme.taskCheckColor;
                }
            }
        }

        private static string GetMarkerText(ListBlock list, int index, ListItemBlock item, MarkdownListTheme theme)
        {
            if (item.IsTask)
            {
                return string.Empty;
            }
            if (list.IsOrdered)
            {
                var number = (list.Start <= 0 ? 1 : list.Start) + index;
                var format = string.IsNullOrEmpty(theme.orderedFormat) ? "{0}." : theme.orderedFormat;
                return string.Format(CultureInfo.InvariantCulture, format, number);
            }
            var symbols = theme.bulletSymbols;
            if (symbols == null || symbols.Length == 0)
            {
                return "\u2022";
            }
            return symbols[Mathf.Abs(index + 1) % symbols.Length == 0 ? 0 : 0] ?? "\u2022";
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            var list = Node as ListBlock;
            if (list == null || _rows.Count == 0)
            {
                return 0f;
            }
            var theme = context.Theme;
            var listTheme = theme.List;
            ApplyThemeToRows(context);

            var contentX = Mathf.Max(4f, listTheme.indentPerLevel);
            var contentWidth = Mathf.Max(0f, width - contentX);
            var y = listTheme.marginTop;
            for (var i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                row.Root.anchorMin = new Vector2(0f, 1f);
                row.Root.anchorMax = new Vector2(0f, 1f);
                row.Root.pivot = new Vector2(0f, 1f);

                var markerHeight = 0f;
                if (!row.Item.IsTask && !string.IsNullOrEmpty(row.Marker.text))
                {
                    var size = row.Marker.GetPreferredValues(row.Marker.text, contentX, 0f);
                    markerHeight = float.IsNaN(size.y) || size.y < 0f ? 0f : size.y;
                }

                if (row.Item.IsTask)
                {
                    var boxSize = listTheme.taskBoxSize;
                    var topOffset = Mathf.Max(0f, (theme.Text.fontSize - boxSize) * 0.5f);
                    MarkdownUi.PlaceTopLeft(row.CheckRoot, 0f, 0f, contentX, boxSize);
                    MarkdownUi.PlaceTopLeft(row.BoxOuter.rectTransform, 0f, topOffset, boxSize, boxSize);
                    var border = Mathf.Max(0f, listTheme.taskBoxBorderWidth);
                    MarkdownUi.PlaceTopLeft(row.BoxInner.rectTransform, border, border,
                        Mathf.Max(0f, boxSize - border * 2f), Mathf.Max(0f, boxSize - border * 2f));
                    var centerX = boxSize * 0.5f;
                    var centerY = topOffset + boxSize * 0.5f;
                    var checkWidth = Mathf.Max(1f, listTheme.taskCheckWidth);
                    PlaceStroke(row.Stroke1, centerX - boxSize * 0.18f, centerY + boxSize * 0.06f, boxSize * 0.30f, checkWidth, -45f);
                    PlaceStroke(row.Stroke2, centerX + boxSize * 0.12f, centerY - boxSize * 0.04f, boxSize * 0.50f, checkWidth, 45f);
                }

                MarkdownUi.PlaceTopLeft(row.Marker.rectTransform, 0f, 0f, contentX, markerHeight);
                var contentHeight = row.Content.Apply(row.Item.Children, contentWidth, context, false);
                if (contentHeight < 0f)
                {
                    contentHeight = 0f;
                }
                MarkdownUi.PlaceTopLeft(row.ContentRoot, contentX, 0f, contentWidth, contentHeight);
                var rowHeight = Mathf.Max(contentHeight, markerHeight);
                if (row.Item.IsTask)
                {
                    rowHeight = Mathf.Max(rowHeight, listTheme.taskBoxSize);
                }
                MarkdownUi.PlaceTopLeft(row.Root, 0f, y, width, rowHeight);
                y += rowHeight;
                if (i < _rows.Count - 1)
                {
                    y += listTheme.itemSpacing;
                }
            }
            return y + listTheme.marginBottom;
        }

        private static void PlaceStroke(Image stroke, float localCenterX, float localCenterY, float length, float thickness, float angle)
        {
            var rect = stroke.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(Mathf.Max(1f, length), Mathf.Max(1f, thickness));
            rect.anchoredPosition = new Vector2(localCenterX, -localCenterY);
            rect.localRotation = Quaternion.Euler(0f, 0f, angle);
        }

        protected override void OnThemeChanged()
        {
            if (Node == null || Context == null)
            {
                return;
            }
            RebuildRows(Context);
            RequestRelayout();
        }

        protected override void OnRecycled()
        {
            DestroyRows();
        }

        private void DestroyRows()
        {
            for (var i = 0; i < _rows.Count; i++)
            {
                var row = _rows[i];
                if (row.Content != null)
                {
                    row.Content.Clear(Context);
                }
                if (row.Root != null)
                {
                    row.Root.SetParent(null, false);
                    if (Application.isPlaying)
                    {
                        Object.Destroy(row.Root.gameObject);
                    }
                    else
                    {
                        Object.DestroyImmediate(row.Root.gameObject);
                    }
                }
            }
            _rows.Clear();
        }
    }
}
