using System;
using System.Collections.Generic;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Core.Parsing;
using MarkdownUGUI.Theme;
using TMPro;
using UnityEngine;

namespace MarkdownUGUI.Rendering
{
    /// <summary>One inline flow item: either a run of inline Markdown or a standalone image extracted from the inline stream.</summary>
    public sealed class InlineFlowSegment
    {
        private InlineFlowSegment()
        {
        }

        public bool IsImage { get; private set; }
        public MarkdownInline[] Inlines { get; private set; }
        public LinkInline Image { get; private set; }
        public string ImageUrl => Image != null ? Image.Url ?? string.Empty : string.Empty;
        public string ImageTitle => Image != null ? Image.Title ?? string.Empty : string.Empty;
        public string ImageAlt { get; private set; }

        /// <summary>Rendered TMP rich text for text segments (filled by Prepare).</summary>
        public string RichText { get; internal set; }
        public Dictionary<string, MarkdownLinkTarget> Links { get; internal set; }
        public int ContentHash { get; internal set; }
        public bool HasVisibleText { get; internal set; }

        internal static InlineFlowSegment CreateText(MarkdownInline[] inlines)
        {
            return new InlineFlowSegment
            {
                IsImage = false,
                Inlines = inlines ?? Array.Empty<MarkdownInline>(),
                Image = null,
                ImageAlt = string.Empty,
            };
        }

        internal static InlineFlowSegment CreateImage(LinkInline image)
        {
            return new InlineFlowSegment
            {
                IsImage = true,
                Inlines = Array.Empty<MarkdownInline>(),
                Image = image,
                ImageAlt = image != null ? MarkdownParseContext.FlattenPlainText(image.Children) : string.Empty,
            };
        }
    }

    /// <summary>
    /// Splits an inline list into text runs and images. Images nested inside emphasis or ordinary links are
    /// lifted out while the surrounding wrapper is preserved around the adjacent text runs.
    /// </summary>
    public static class InlineFlowSegmenter
    {
        public static List<InlineFlowSegment> Split(IReadOnlyList<MarkdownInline> inlines)
        {
            var result = new List<InlineFlowSegment>();
            if (inlines == null || inlines.Count == 0)
            {
                return result;
            }
            var pending = new List<MarkdownInline>();
            ProcessList(inlines, pending, result);
            Flush(pending, result);
            return result;
        }

        /// <summary>Render text segments once and compute stable content hashes for row reuse.</summary>
        public static void Prepare(IReadOnlyList<InlineFlowSegment> segments, MarkdownRenderContext context, MarkdownBlock owningBlock)
        {
            if (segments == null)
            {
                return;
            }
            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                if (segment == null)
                {
                    continue;
                }
                if (segment.IsImage)
                {
                    segment.RichText = string.Empty;
                    segment.Links = null;
                    segment.HasVisibleText = false;
                    segment.ContentHash = ComputeImageHash(segment);
                }
                else
                {
                    segment.RichText = MarkdownInlinePipeline.Render(segment.Inlines, context, owningBlock, out var links) ?? string.Empty;
                    segment.Links = links;
                    segment.HasVisibleText = !string.IsNullOrWhiteSpace(MarkdownParseContext.FlattenPlainText(segment.Inlines));
                    segment.ContentHash = ComputeTextHash(segment.RichText, links);
                }
            }
        }

        public static bool ContainsImage(IReadOnlyList<MarkdownInline> inlines)
        {
            if (inlines == null)
            {
                return false;
            }
            for (var i = 0; i < inlines.Count; i++)
            {
                var inline = inlines[i];
                if (inline is LinkInline link)
                {
                    if (link.IsImage)
                    {
                        return true;
                    }
                    if (ContainsImage(link.Children))
                    {
                        return true;
                    }
                }
                else if (inline is EmphasisInline emphasis && ContainsImage(emphasis.Children))
                {
                    return true;
                }
            }
            return false;
        }

        private static void ProcessList(IReadOnlyList<MarkdownInline> inlines, List<MarkdownInline> pending, List<InlineFlowSegment> result)
        {
            for (var i = 0; i < inlines.Count; i++)
            {
                var inline = inlines[i];
                if (inline == null)
                {
                    continue;
                }
                if (inline is LinkInline link && link.IsImage)
                {
                    Flush(pending, result);
                    result.Add(InlineFlowSegment.CreateImage(link));
                    continue;
                }
                if (inline is EmphasisInline emphasis)
                {
                    if (!ContainsImage(emphasis.Children))
                    {
                        pending.Add(emphasis);
                    }
                    else
                    {
                        ProcessWrappedChildren(
                            emphasis.Children,
                            pending,
                            result,
                            children => new EmphasisInline(emphasis.Span, emphasis.Kind, children));
                    }
                    continue;
                }
                if (inline is LinkInline outerLink)
                {
                    if (!ContainsImage(outerLink.Children))
                    {
                        pending.Add(outerLink);
                    }
                    else
                    {
                        ProcessWrappedChildren(
                            outerLink.Children,
                            pending,
                            result,
                            children => new LinkInline(outerLink.Span, outerLink.Url, outerLink.Title, false, outerLink.IsAutoLink, children));
                    }
                    continue;
                }
                pending.Add(inline);
            }
        }

        private static void ProcessWrappedChildren(
            IReadOnlyList<MarkdownInline> children,
            List<MarkdownInline> pending,
            List<InlineFlowSegment> result,
            Func<MarkdownInline[], MarkdownInline> wrap)
        {
            var inner = Split(children);
            for (var i = 0; i < inner.Count; i++)
            {
                var segment = inner[i];
                if (segment.IsImage)
                {
                    Flush(pending, result);
                    result.Add(segment);
                }
                else if (segment.Inlines.Length > 0)
                {
                    pending.Add(wrap(segment.Inlines));
                }
            }
        }

        private static void Flush(List<MarkdownInline> pending, List<InlineFlowSegment> result)
        {
            if (pending.Count == 0)
            {
                return;
            }
            result.Add(InlineFlowSegment.CreateText(pending.ToArray()));
            pending.Clear();
        }

        private static int ComputeImageHash(InlineFlowSegment segment)
        {
            var hash = new FingerprintBuilder();
            hash.Add(2);
            hash.Add(segment.ImageUrl);
            hash.Add(segment.ImageAlt);
            hash.Add(segment.ImageTitle);
            return hash.Finish();
        }

        private static int ComputeTextHash(string richText, Dictionary<string, MarkdownLinkTarget> links)
        {
            var hash = new FingerprintBuilder();
            hash.Add(1);
            hash.Add(richText);
            if (links == null || links.Count == 0)
            {
                hash.Add(0);
                return hash.Finish();
            }
            var keys = new List<string>(links.Keys);
            keys.Sort(StringComparer.Ordinal);
            hash.Add(keys.Count);
            for (var i = 0; i < keys.Count; i++)
            {
                var key = keys[i];
                var target = links[key];
                hash.Add(key);
                hash.Add(target != null ? target.Url : string.Empty);
                hash.Add(target != null ? target.Title : string.Empty);
                hash.Add(target != null && target.IsImage);
                hash.Add(target != null && target.IsAutoLink);
            }
            return hash.Finish();
        }
    }

    /// <summary>Resolved text and image presentation settings for one inline flow.</summary>
    public sealed class MarkdownInlineFlowStyle
    {
        public TMP_FontAsset font;
        public TMP_SpriteAsset spriteAsset;
        public float fontSize = 16f;
        public Color color = MarkdownPalette.Text;
        public FontStyles fontStyle = FontStyles.Normal;
        public TextAlignmentOptions alignment = TextAlignmentOptions.TopLeft;
        public float lineSpacing = 8f;
        public float paragraphSpacing;
        public float characterSpacing;
        public float wordSpacing;
        public bool wrap = true;

        public float imageMarginTop = 6f;
        public float imageMarginBottom = 6f;
        public bool imageShowCaption;
        public InlineImageLayoutMode imageLayout = InlineImageLayoutMode.Smart;
        public float inlineImageMaxWidth;
        public InlineImageVerticalAlignment inlineImageVerticalAlignment = InlineImageVerticalAlignment.Top;
        public bool smartFillAvailableSpace;

        public static MarkdownInlineFlowStyle FromTextTheme(
            MarkdownRenderContext context,
            MarkdownTextTheme baseTheme,
            Color? colorOverride = null,
            float? fontSizeOverride = null,
            FontStyles? fontStyleOverride = null,
            TextAlignmentOptions? alignmentOverride = null,
            float? lineSpacingOverride = null)
        {
            var text = baseTheme ?? context.Theme.Text;
            var image = context.Theme.Image;
            return new MarkdownInlineFlowStyle
            {
                font = MarkdownUi.ResolveFont(text.font, context.Logger),
                spriteAsset = MarkdownUi.ResolveSpriteAsset(text.spriteAsset),
                fontSize = fontSizeOverride ?? text.fontSize,
                color = colorOverride ?? text.color,
                fontStyle = fontStyleOverride ?? text.fontStyle,
                alignment = alignmentOverride ?? text.alignment,
                lineSpacing = lineSpacingOverride ?? text.lineSpacing,
                paragraphSpacing = text.paragraphSpacing,
                characterSpacing = text.characterSpacing,
                wordSpacing = text.wordSpacing,
                wrap = text.enableWordWrapping,
                imageMarginTop = image.marginTop,
                imageMarginBottom = image.marginBottom,
                imageShowCaption = image.showCaption,
                imageLayout = image.inlineLayout,
                inlineImageMaxWidth = image.inlineMaxWidth,
                inlineImageVerticalAlignment = image.inlineVerticalAlignment,
            };
        }

        public static MarkdownInlineFlowStyle ForTableCell(MarkdownRenderContext context, bool isHeader, TableAlignment columnAlignment)
        {
            var table = context.Theme.Table;
            float fontSize;
            FontStyles fontStyle;
            Color color;
            HorizontalAlignmentOptions horizontal;
            VerticalAlignmentOptions vertical;
            float lineSpacing;
            if (isHeader)
            {
                var header = table.header;
                fontSize = header.fontSize;
                fontStyle = header.fontStyle;
                color = header.textColor;
                horizontal = header.horizontalAlignment;
                vertical = header.verticalAlignment;
                lineSpacing = header.lineSpacing;
            }
            else
            {
                var body = table.body;
                fontSize = body.fontSize;
                fontStyle = body.fontStyle;
                color = body.textColor;
                horizontal = body.horizontalAlignment;
                vertical = body.verticalAlignment;
                lineSpacing = body.lineSpacing;
            }
            var alignment = TableRendering.ResolveAlignment(horizontal, vertical, columnAlignment, table.respectMarkdownAlignment);
            var style = FromTextTheme(
                context,
                context.Theme.Text,
                colorOverride: color,
                fontSizeOverride: fontSize,
                fontStyleOverride: fontStyle,
                alignmentOverride: alignment,
                lineSpacingOverride: lineSpacing);
            var image = table.image;
            style.imageMarginTop = image != null ? image.marginTop : 0f;
            style.imageMarginBottom = image != null ? image.marginBottom : 0f;
            style.imageShowCaption = false;
            style.smartFillAvailableSpace = true;
            return style;
        }

        public void CopyImageSettingsFrom(MarkdownInlineFlowStyle other)
        {
            if (other == null)
            {
                return;
            }
            imageMarginTop = other.imageMarginTop;
            imageMarginBottom = other.imageMarginBottom;
            imageShowCaption = other.imageShowCaption;
            imageLayout = other.imageLayout;
            inlineImageMaxWidth = other.inlineImageMaxWidth;
            inlineImageVerticalAlignment = other.inlineImageVerticalAlignment;
            smartFillAvailableSpace = other.smartFillAvailableSpace;
        }

        public int ComputeSignature()
        {
            var hash = new FingerprintBuilder();
            hash.Add(font != null ? font.GetInstanceID() : 0);
            hash.Add(spriteAsset != null ? spriteAsset.GetInstanceID() : 0);
            AddFloat(ref hash, fontSize);
            AddColor(ref hash, color);
            hash.Add((int)fontStyle);
            hash.Add((int)alignment);
            AddFloat(ref hash, lineSpacing);
            AddFloat(ref hash, paragraphSpacing);
            AddFloat(ref hash, characterSpacing);
            AddFloat(ref hash, wordSpacing);
            hash.Add(wrap);
            AddFloat(ref hash, imageMarginTop);
            AddFloat(ref hash, imageMarginBottom);
            hash.Add(imageShowCaption);
            hash.Add((int)imageLayout);
            AddFloat(ref hash, inlineImageMaxWidth);
            hash.Add((int)inlineImageVerticalAlignment);
            hash.Add(smartFillAvailableSpace);
            return hash.Finish();
        }

        private static void AddFloat(ref FingerprintBuilder hash, float value)
        {
            hash.Add(BitConverter.ToInt32(BitConverter.GetBytes(value), 0));
        }

        private static void AddColor(ref FingerprintBuilder hash, Color color)
        {
            AddFloat(ref hash, color.r);
            AddFloat(ref hash, color.g);
            AddFloat(ref hash, color.b);
            AddFloat(ref hash, color.a);
        }
    }

    public struct InlineFlowPlacement
    {
        public int SegmentIndex;
        public bool IsImage;
        public float X;
        public float Y;
        public float Width;
        public float Height;
    }

    public struct InlineFlowLayoutDecision
    {
        public InlineImageLayoutMode Mode;
        /// <summary>True when Smart layout picked full-space filling (standalone image lines / table cells).</summary>
        public bool FillImages;
    }

    /// <summary>Shared layout calculation for inline flows (used by views and by table row-height estimation).</summary>
    public static class InlineFlowLayoutEngine
    {
        public static float MeasureHeight(
            IReadOnlyList<InlineFlowSegment> segments,
            float availableWidth,
            MarkdownRenderContext context,
            MarkdownInlineFlowStyle style)
        {
            return Layout(segments, availableWidth, context, style, null);
        }

        public static float Layout(
            IReadOnlyList<InlineFlowSegment> segments,
            float availableWidth,
            MarkdownRenderContext context,
            MarkdownInlineFlowStyle style,
            List<InlineFlowPlacement> placements)
        {
            if (placements != null)
            {
                placements.Clear();
            }
            if (segments == null || segments.Count == 0 || style == null)
            {
                return 0f;
            }
            var width = Mathf.Max(1f, availableWidth);
            var decision = ResolveDecision(segments, style);
            return decision.Mode == InlineImageLayoutMode.InPlace
                ? LayoutInPlace(segments, width, context, style, placements, decision.FillImages)
                : LayoutNewLine(segments, width, context, style, placements, decision.FillImages);
        }

        /// <summary>Resolve per-content layout for Smart mode (and pass through explicit NewLine/InPlace).</summary>
        public static InlineFlowLayoutDecision ResolveDecision(
            IReadOnlyList<InlineFlowSegment> segments,
            MarkdownInlineFlowStyle style)
        {
            var mode = style != null ? style.imageLayout : InlineImageLayoutMode.Smart;
            if (mode == InlineImageLayoutMode.NewLine)
            {
                return new InlineFlowLayoutDecision { Mode = InlineImageLayoutMode.NewLine, FillImages = false };
            }
            if (mode == InlineImageLayoutMode.InPlace)
            {
                return new InlineFlowLayoutDecision { Mode = InlineImageLayoutMode.InPlace, FillImages = false };
            }
            // Smart: table cells always fill available width; paragraphs/headings fill only when there is no
            // continuous visible text around the images (standalone image line / consecutive image lines).
            if (style != null && style.smartFillAvailableSpace)
            {
                return new InlineFlowLayoutDecision { Mode = InlineImageLayoutMode.NewLine, FillImages = true };
            }
            var hasVisibleText = false;
            if (segments != null)
            {
                for (var i = 0; i < segments.Count; i++)
                {
                    var segment = segments[i];
                    if (segment != null && !segment.IsImage && segment.HasVisibleText)
                    {
                        hasVisibleText = true;
                        break;
                    }
                }
            }
            return hasVisibleText
                ? new InlineFlowLayoutDecision { Mode = InlineImageLayoutMode.InPlace, FillImages = false }
                : new InlineFlowLayoutDecision { Mode = InlineImageLayoutMode.NewLine, FillImages = true };
        }

        private static float LayoutNewLine(
            IReadOnlyList<InlineFlowSegment> segments,
            float width,
            MarkdownRenderContext context,
            MarkdownInlineFlowStyle style,
            List<InlineFlowPlacement> placements,
            bool fillImages)
        {
            var y = 0f;
            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                if (!segment.IsImage && !segment.HasVisibleText)
                {
                    AddPlacement(placements, i, false, 0f, y, 0f, 0f);
                    continue;
                }
                float height;
                if (segment.IsImage)
                {
                    var inlineMaxWidth = fillImages ? 0f : style.inlineImageMaxWidth;
                    var available = MarkdownImageMetrics.ResolveAvailableWidth(context, width, inlineMaxWidth);
                    height = MarkdownImageMetrics.Measure(
                        context,
                        segment.ImageUrl,
                        segment.ImageAlt,
                        segment.ImageTitle,
                        available,
                        style.imageMarginTop,
                        style.imageMarginBottom,
                        style.imageShowCaption).TotalHeight;
                }
                else
                {
                    height = MeasureTextHeight(segment.RichText, width, context, style);
                }
                AddPlacement(placements, i, segment.IsImage, 0f, y, width, height);
                y += height;
            }
            return y;
        }

        private static float LayoutInPlace(
            IReadOnlyList<InlineFlowSegment> segments,
            float width,
            MarkdownRenderContext context,
            MarkdownInlineFlowStyle style,
            List<InlineFlowPlacement> placements,
            bool fillImages)
        {
            var x = 0f;
            var y = 0f;
            var lineHeight = 0f;
            var lineStart = placements != null ? placements.Count : 0;

            for (var i = 0; i < segments.Count; i++)
            {
                var segment = segments[i];
                if (segment.IsImage)
                {
                    var inlineMaxWidth = fillImages ? 0f : style.inlineImageMaxWidth;
                    var slotWidth = MarkdownImageMetrics.ResolveAvailableWidth(context, width, inlineMaxWidth);
                    if (slotWidth <= 0f)
                    {
                        slotWidth = width;
                    }
                    var item = MarkdownImageMetrics.Measure(
                        context,
                        segment.ImageUrl,
                        segment.ImageAlt,
                        segment.ImageTitle,
                        slotWidth,
                        style.imageMarginTop,
                        style.imageMarginBottom,
                        style.imageShowCaption);
                    if (x > 0.01f && x + slotWidth > width + 0.5f)
                    {
                        CompleteLine(placements, lineStart, lineHeight, style.inlineImageVerticalAlignment);
                        y += lineHeight;
                        x = 0f;
                        lineHeight = 0f;
                        lineStart = placements != null ? placements.Count : 0;
                    }
                    AddPlacement(placements, i, true, x, y, slotWidth, item.TotalHeight);
                    x += slotWidth;
                    lineHeight = Mathf.Max(lineHeight, item.TotalHeight);
                    continue;
                }

                if (!segment.HasVisibleText)
                {
                    AddPlacement(placements, i, false, x, y, 0f, 0f);
                    continue;
                }
                var richText = segment.RichText ?? string.Empty;
                if (richText.Length == 0)
                {
                    AddPlacement(placements, i, false, x, y, 0f, 0f);
                    continue;
                }
                var natural = MeasureText(richText, 0f, context, style, false);
                var naturalWidth = float.IsNaN(natural.x) || natural.x < 0f ? 0f : natural.x;
                if (naturalWidth <= width + 0.5f)
                {
                    var blockWidth = Mathf.Min(width, Mathf.Max(1f, naturalWidth + 0.5f));
                    if (x > 0.01f && x + blockWidth > width + 0.5f)
                    {
                        CompleteLine(placements, lineStart, lineHeight, style.inlineImageVerticalAlignment);
                        y += lineHeight;
                        x = 0f;
                        lineHeight = 0f;
                        lineStart = placements != null ? placements.Count : 0;
                    }
                    var wrapped = MeasureText(richText, blockWidth, context, style, style.wrap);
                    var height = float.IsNaN(wrapped.y) || wrapped.y < 0f ? 0f : wrapped.y;
                    AddPlacement(placements, i, false, x, y, blockWidth, height);
                    x += blockWidth;
                    lineHeight = Mathf.Max(lineHeight, height);
                }
                else
                {
                    if (x > 0.01f)
                    {
                        CompleteLine(placements, lineStart, lineHeight, style.inlineImageVerticalAlignment);
                        y += lineHeight;
                        x = 0f;
                        lineHeight = 0f;
                        lineStart = placements != null ? placements.Count : 0;
                    }
                    var wrapped = MeasureText(richText, width, context, style, style.wrap);
                    var height = float.IsNaN(wrapped.y) || wrapped.y < 0f ? 0f : wrapped.y;
                    AddPlacement(placements, i, false, 0f, y, width, height);
                    x = width;
                    lineHeight = Mathf.Max(lineHeight, height);
                }
            }
            CompleteLine(placements, lineStart, lineHeight, style.inlineImageVerticalAlignment);
            return y + lineHeight;
        }

        private static void CompleteLine(
            List<InlineFlowPlacement> placements,
            int lineStart,
            float lineHeight,
            InlineImageVerticalAlignment alignment)
        {
            if (placements == null || alignment == InlineImageVerticalAlignment.Top || lineHeight <= 0f)
            {
                return;
            }
            for (var i = lineStart; i < placements.Count; i++)
            {
                var placement = placements[i];
                if (placement.Height >= lineHeight - 0.01f)
                {
                    continue;
                }
                var offset = alignment == InlineImageVerticalAlignment.Center
                    ? (lineHeight - placement.Height) * 0.5f
                    : lineHeight - placement.Height;
                placement.Y += offset;
                placements[i] = placement;
            }
        }

        private static float MeasureTextHeight(string richText, float width, MarkdownRenderContext context, MarkdownInlineFlowStyle style)
        {
            if (string.IsNullOrEmpty(richText))
            {
                return 0f;
            }
            var measured = MeasureText(richText, width, context, style, style.wrap);
            return float.IsNaN(measured.y) || measured.y < 0f ? 0f : measured.y;
        }

        private static Vector2 MeasureText(string richText, float width, MarkdownRenderContext context, MarkdownInlineFlowStyle style, bool wrap)
        {
            return context.TextMeasurer.Measure(
                richText ?? string.Empty,
                width,
                style.font,
                style.fontSize,
                style.fontStyle,
                style.lineSpacing,
                wrap);
        }

        private static void AddPlacement(
            List<InlineFlowPlacement> placements,
            int segmentIndex,
            bool isImage,
            float x,
            float y,
            float width,
            float height)
        {
            if (placements == null)
            {
                return;
            }
            placements.Add(new InlineFlowPlacement
            {
                SegmentIndex = segmentIndex,
                IsImage = isImage,
                X = x,
                Y = y,
                Width = Mathf.Max(0f, width),
                Height = Mathf.Max(0f, height),
            });
        }
    }

    /// <summary>
    /// Renders an inline stream as a vertically laid out flow of text rows and asynchronous image rows.
    /// Used by paragraphs/headings and table cells.
    /// </summary>
    public sealed class MarkdownInlineFlow
    {
        private sealed class Row
        {
            public bool IsImage;
            public InlineFlowSegment Segment;
            public int ContentHash = int.MinValue;
            public int StyleSignature = int.MinValue;
            public TextMeshProUGUI Text;
            public MarkdownLinkClickHandler LinkHandler;
            public MarkdownImageView ImageView;
            public float ImageMaxWidth;
        }

        private readonly RectTransform _root;
        private readonly List<Row> _rows = new List<Row>();
        private readonly List<InlineFlowPlacement> _placements = new List<InlineFlowPlacement>();
        private IReadOnlyList<InlineFlowSegment> _segments = Array.Empty<InlineFlowSegment>();
        private MarkdownInlineFlowStyle _style;
        private int _styleSignature = int.MinValue;
        private MarkdownRenderContext _context;

        public RectTransform Root => _root;
        public int RowCount => _rows.Count;

        public MarkdownInlineFlow(RectTransform parent, string name = "InlineFlow")
        {
            _root = MarkdownUi.CreateRect(name ?? "InlineFlow", parent);
        }

        public void SetContent(
            IReadOnlyList<InlineFlowSegment> segments,
            MarkdownRenderContext context,
            MarkdownInlineFlowStyle style)
        {
            if (context == null)
            {
                return;
            }
            _context = context;
            _segments = segments ?? Array.Empty<InlineFlowSegment>();
            _style = style ?? MarkdownInlineFlowStyle.FromTextTheme(context, context.Theme.Text);
            var nextStyleSignature = _style.ComputeSignature();
            var styleChanged = nextStyleSignature != _styleSignature;
            _styleSignature = nextStyleSignature;
            var decision = InlineFlowLayoutEngine.ResolveDecision(_segments, _style);
            var effectiveImageMaxWidth = decision.FillImages ? 0f : _style.inlineImageMaxWidth;

            while (_rows.Count > _segments.Count)
            {
                var last = _rows.Count - 1;
                DisposeRow(_rows[last]);
                _rows.RemoveAt(last);
            }

            for (var i = 0; i < _segments.Count; i++)
            {
                var segment = _segments[i];
                if (i >= _rows.Count)
                {
                    _rows.Add(CreateRow(segment.IsImage));
                }
                var row = _rows[i];
                if (row.IsImage != segment.IsImage)
                {
                    DisposeRow(row);
                    row = CreateRow(segment.IsImage);
                    _rows[i] = row;
                }

                if (segment.IsImage)
                {
                    if (row.ContentHash != segment.ContentHash || row.ImageView == null)
                    {
                        BindImageRow(row, segment, context, effectiveImageMaxWidth);
                        row.ContentHash = segment.ContentHash;
                        row.StyleSignature = _styleSignature;
                        row.ImageMaxWidth = effectiveImageMaxWidth;
                    }
                    else if (styleChanged || row.StyleSignature != _styleSignature
                        || !Mathf.Approximately(row.ImageMaxWidth, effectiveImageMaxWidth))
                    {
                        ConfigureImageRow(row.ImageView, _style, effectiveImageMaxWidth);
                        row.StyleSignature = _styleSignature;
                        row.ImageMaxWidth = effectiveImageMaxWidth;
                    }
                    row.Segment = segment;
                }
                else
                {
                    if (row.ContentHash != segment.ContentHash)
                    {
                        ApplyTextContent(row, segment, context);
                        row.ContentHash = segment.ContentHash;
                    }
                    if (styleChanged || row.StyleSignature != _styleSignature)
                    {
                        ApplyTextStyle(row.Text, _style, context);
                        row.StyleSignature = _styleSignature;
                    }
                    row.Segment = segment;
                }
            }
        }

        public float Measure(float width, MarkdownRenderContext context)
        {
            if (context == null || _style == null || _segments.Count == 0)
            {
                return 0f;
            }
            var safeWidth = Mathf.Max(1f, width);
            var height = InlineFlowLayoutEngine.Layout(_segments, safeWidth, context, _style, _placements);
            for (var i = 0; i < _rows.Count && i < _placements.Count; i++)
            {
                var row = _rows[i];
                var placement = _placements[i];
                if (row.IsImage)
                {
                    var view = row.ImageView;
                    if (view == null)
                    {
                        continue;
                    }
                    if (!view.gameObject.activeSelf)
                    {
                        view.gameObject.SetActive(true);
                    }
                    view.Measure(placement.Width, context);
                    MarkdownUi.PlaceTopLeft(view.Rect, placement.X, placement.Y, placement.Width, placement.Height);
                }
                else
                {
                    var text = row.Text;
                    if (text == null)
                    {
                        continue;
                    }
                    var show = placement.Width > 0.01f && placement.Height > 0.01f;
                    if (text.gameObject.activeSelf != show)
                    {
                        text.gameObject.SetActive(show);
                    }
                    if (show)
                    {
                        MarkdownUi.PlaceTopLeft(text.rectTransform, placement.X, placement.Y, placement.Width, placement.Height);
                    }
                }
            }
            return height;
        }

        public void Clear()
        {
            for (var i = 0; i < _rows.Count; i++)
            {
                DisposeRow(_rows[i]);
            }
            _rows.Clear();
            _placements.Clear();
            _segments = Array.Empty<InlineFlowSegment>();
            _style = null;
            _styleSignature = int.MinValue;
        }

        private Row CreateRow(bool isImage)
        {
            var row = new Row { IsImage = isImage };
            if (isImage)
            {
                var rect = MarkdownUi.CreateRect("InlineImage", _root);
                row.ImageView = rect.gameObject.AddComponent<MarkdownImageView>();
            }
            else
            {
                row.Text = MarkdownUi.CreateText("InlineText", _root);
                row.LinkHandler = row.Text.gameObject.AddComponent<MarkdownLinkClickHandler>();
            }
            return row;
        }

        private void BindImageRow(Row row, InlineFlowSegment segment, MarkdownRenderContext context, float imageMaxWidthOverride)
        {
            var imageView = row.ImageView;
            if (imageView == null)
            {
                return;
            }
            ConfigureImageRow(imageView, _style, imageMaxWidthOverride);
            imageView.Bind(segment.ImageUrl, segment.ImageAlt, segment.ImageTitle, context);
        }

        private static void ConfigureImageRow(MarkdownImageView imageView, MarkdownInlineFlowStyle style, float imageMaxWidthOverride)
        {
            if (imageView == null || style == null)
            {
                return;
            }
            imageView.ConfigurePresentation(
                style.imageMarginTop,
                style.imageMarginBottom,
                imageMaxWidthOverride,
                style.imageShowCaption);
        }

        private static void ApplyTextContent(Row row, InlineFlowSegment segment, MarkdownRenderContext context)
        {
            var text = row.Text;
            if (text == null)
            {
                return;
            }
            text.text = segment.RichText ?? string.Empty;
            var links = segment.Links;
            var hasLinks = links != null && links.Count > 0;
            text.raycastTarget = hasLinks;
            if (row.LinkHandler != null)
            {
                if (hasLinks)
                {
                    row.LinkHandler.Configure(text, context, links);
                }
                else
                {
                    row.LinkHandler.Clear();
                }
            }
        }

        private static void ApplyTextStyle(TextMeshProUGUI text, MarkdownInlineFlowStyle style, MarkdownRenderContext context)
        {
            if (text == null || style == null)
            {
                return;
            }
            text.font = style.font != null ? style.font : MarkdownUi.ResolveFont(null, context != null ? context.Logger : null);
            text.spriteAsset = MarkdownUi.ResolveSpriteAsset(style.spriteAsset);
            text.fontSize = style.fontSize;
            text.color = style.color;
            text.fontStyle = style.fontStyle;
            text.alignment = style.alignment;
            text.lineSpacing = style.lineSpacing;
            text.paragraphSpacing = style.paragraphSpacing;
            text.characterSpacing = style.characterSpacing;
            text.wordSpacing = style.wordSpacing;
            text.enableWordWrapping = style.wrap;
            text.richText = true;
            text.overflowMode = TextOverflowModes.Overflow;
            text.enableAutoSizing = false;
            text.margin = Vector4.zero;
        }

        private void DisposeRow(Row row)
        {
            if (row == null)
            {
                return;
            }
            if (row.ImageView != null)
            {
                row.ImageView.Recycle();
                DestroyObject(row.ImageView.gameObject);
                row.ImageView = null;
            }
            if (row.Text != null)
            {
                if (row.LinkHandler != null)
                {
                    row.LinkHandler.Clear();
                    row.LinkHandler = null;
                }
                DestroyObject(row.Text.gameObject);
                row.Text = null;
            }
            row.Segment = null;
        }

        private static void DestroyObject(GameObject go)
        {
            if (go == null)
            {
                return;
            }
            if (Application.isPlaying)
            {
                UnityEngine.Object.Destroy(go);
            }
            else
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
