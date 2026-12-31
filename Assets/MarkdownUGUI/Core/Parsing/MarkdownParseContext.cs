using System;
using System.Collections.Generic;
using System.Text;
using Markdig;
using Markdig.Extensions.CustomContainers;
using Markdig.Extensions.Mathematics;
using Markdig.Extensions.Tables;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MarkdownUGUI.Core.Model;
using Markdig.Helpers;
using MdHeadingBlock = Markdig.Syntax.HeadingBlock;
using MdParagraphBlock = Markdig.Syntax.ParagraphBlock;
using MdCodeBlock = Markdig.Syntax.CodeBlock;
using MdHtmlBlock = Markdig.Syntax.HtmlBlock;
using MdListBlock = Markdig.Syntax.ListBlock;
using MdListItemBlock = Markdig.Syntax.ListItemBlock;
using MdQuoteBlock = Markdig.Syntax.QuoteBlock;
using MdThematicBreakBlock = Markdig.Syntax.ThematicBreakBlock;
using MdMathBlock = Markdig.Extensions.Mathematics.MathBlock;
using MdTableRow = Markdig.Extensions.Tables.TableRow;
using MdTableCell = Markdig.Extensions.Tables.TableCell;
using MdEmphasisInline = Markdig.Syntax.Inlines.EmphasisInline;
using MdCodeInline = Markdig.Syntax.Inlines.CodeInline;
using MdLineBreakInline = Markdig.Syntax.Inlines.LineBreakInline;
using MdLinkInline = Markdig.Syntax.Inlines.LinkInline;
using MdHtmlInline = Markdig.Syntax.Inlines.HtmlInline;
using MdMathInline = Markdig.Extensions.Mathematics.MathInline;
using SourceSpan = MarkdownUGUI.Core.Model.SourceSpan;
using ParagraphBlock = MarkdownUGUI.Core.Model.ParagraphBlock;
using HeadingBlock = MarkdownUGUI.Core.Model.HeadingBlock;
using QuoteBlock = MarkdownUGUI.Core.Model.QuoteBlock;
using ListBlock = MarkdownUGUI.Core.Model.ListBlock;
using ListItemBlock = MarkdownUGUI.Core.Model.ListItemBlock;
using CodeBlock = MarkdownUGUI.Core.Model.CodeBlock;
using HtmlBlock = MarkdownUGUI.Core.Model.HtmlBlock;
using ThematicBreakBlock = MarkdownUGUI.Core.Model.ThematicBreakBlock;
using TableRow = MarkdownUGUI.Core.Model.TableRow;
using TableCell = MarkdownUGUI.Core.Model.TableCell;
using MathBlock = MarkdownUGUI.Core.Model.MathBlock;
using EmphasisInline = MarkdownUGUI.Core.Model.EmphasisInline;
using CodeInline = MarkdownUGUI.Core.Model.CodeInline;
using LinkInline = MarkdownUGUI.Core.Model.LinkInline;
using LineBreakInline = MarkdownUGUI.Core.Model.LineBreakInline;
using HtmlInline = MarkdownUGUI.Core.Model.HtmlInline;
using MathInline = MarkdownUGUI.Core.Model.MathInline;

namespace MarkdownUGUI.Core.Parsing
{
    /// <summary>State passed to node mappers while one document is being converted from Markdig's AST.</summary>
    public sealed class MarkdownParseContext
    {
        private readonly MarkdigMarkdownParser _parser;

        internal MarkdownParseContext(MarkdigMarkdownParser parser, MarkdownParserOptions options, string source)
        {
            _parser = parser;
            Options = options;
            Source = source ?? string.Empty;
        }

        public MarkdownParserOptions Options { get; }

        public string Source { get; }

        public SourceSpan ToSourceSpan(MarkdownObject node)
        {
            if (node == null)
            {
                return SourceSpan.Empty;
            }

            var span = node.Span;
            if (span.IsEmpty || span.Start < 0 || span.End < span.Start)
            {
                return SourceSpan.Empty;
            }

            var start = Math.Min(span.Start, Source.Length);
            var length = Math.Min(span.End - span.Start + 1, Source.Length - start);
            if (length < 0)
            {
                length = 0;
            }
            return new SourceSpan(start, length, node.Line, node.Column);
        }

        public string GetSourceText(MarkdownObject node)
        {
            return ToSourceSpan(node).Slice(Source);
        }

        public MarkdownBlock[] MapBlocks(ContainerBlock container)
        {
            if (container == null)
            {
                return Array.Empty<MarkdownBlock>();
            }

            var result = new List<MarkdownBlock>();
            var ordinals = new Dictionary<int, int>();
            foreach (var child in container)
            {
                var mapped = MapBlock(child, ordinals);
                if (mapped != null)
                {
                    result.Add(mapped);
                }
            }
            return result.ToArray();
        }

        internal MarkdownBlock MapBlock(Block block, Dictionary<int, int> ordinals)
        {
            if (block == null)
            {
                return null;
            }

            if (block is LinkReferenceDefinitionGroup || block is LinkReferenceDefinition)
            {
                return null;
            }

            MarkdownBlock mapped = null;
            if (Options.BlockMappers != null)
            {
                for (var i = 0; i < Options.BlockMappers.Count; i++)
                {
                    if (Options.BlockMappers[i].TryMap(block, this, out mapped))
                    {
                        break;
                    }
                    mapped = null;
                }
            }

            if (mapped == null)
            {
                mapped = MapBuiltInBlock(block);
            }
            if (mapped == null)
            {
                return null;
            }

            var span = mapped.Span.IsValid ? mapped.Span : ToSourceSpan(block);
            mapped.Span = span;
            var ordinal = 0;
            if (span.Start >= 0)
            {
                ordinals.TryGetValue(span.Start, out ordinal);
                ordinals[span.Start] = ordinal + 1;
            }
            mapped.StableKey = ((long)Math.Max(0, span.Start) << 16) | (uint)(ordinal & 0xFFFF);
            mapped.Fingerprint = ComputeBlockFingerprint(mapped);
            return mapped;
        }

        private MarkdownBlock MapBuiltInBlock(Block block)
        {
            if (block is MdHeadingBlock heading)
            {
                var inlines = heading.Inline != null ? MapInlines(heading.Inline) : Array.Empty<MarkdownInline>();
                return new HeadingBlock(ToSourceSpan(block), heading.Level, inlines);
            }

            if (block is MdParagraphBlock paragraph)
            {
                var inlines = paragraph.Inline != null ? MapInlines(paragraph.Inline) : Array.Empty<MarkdownInline>();
                if (Options.PromoteStandaloneImage && TryPromoteImages(ToSourceSpan(paragraph), inlines, out var imageBlock))
                {
                    return imageBlock;
                }
                return new ParagraphBlock(ToSourceSpan(block), inlines);
            }

            if (block is MdMathBlock math)
            {
                var content = GetCodeBlockContent(math);
                var isOpen = math.OpeningFencedCharCount > 0 && math.ClosingFencedCharCount == 0;
                return new MathBlock(ToSourceSpan(block), content, isOpen);
            }

            if (block is FencedCodeBlock fenced)
            {
                var info = (fenced.Info ?? string.Empty).Trim();
                var language = ExtractFirstToken(info);
                var code = GetCodeBlockContent(fenced);
                var isOpen = fenced.OpeningFencedCharCount > 0 && fenced.ClosingFencedCharCount == 0;
                return new CodeBlock(ToSourceSpan(block), language, info, code, true, isOpen);
            }

            if (block is MdCodeBlock codeBlock)
            {
                var code = GetCodeBlockContent(codeBlock);
                return new CodeBlock(ToSourceSpan(block), string.Empty, string.Empty, code, false, false);
            }

            if (block is MdHtmlBlock html)
            {
                return new HtmlBlock(ToSourceSpan(block), TrimEndNewLines(GetSourceText(html)));
            }

            if (block is MdListBlock list)
            {
                var items = new List<ListItemBlock>();
                foreach (var child in list)
                {
                    if (child is MdListItemBlock item)
                    {
                        items.Add(MapListItem(item));
                    }
                }
                var start = 1;
                if (!string.IsNullOrEmpty(list.OrderedStart))
                {
                    int.TryParse(list.OrderedStart, out start);
                }
                return new ListBlock(ToSourceSpan(block), list.IsOrdered, start, !list.IsLoose, items.ToArray());
            }

            if (block is MdListItemBlock itemBlock)
            {
                return MapListItem(itemBlock);
            }

            if (block is MdQuoteBlock quote)
            {
                return new QuoteBlock(ToSourceSpan(block), MapBlocks(quote));
            }

            if (block is MdThematicBreakBlock)
            {
                return new ThematicBreakBlock(ToSourceSpan(block));
            }

            if (block is Table table)
            {
                return MapTable(table);
            }

            if (block is CustomContainer container)
            {
                var kind = GetSliceText(container.UnescapedInfo).Trim();
                if (string.IsNullOrEmpty(kind))
                {
                    kind = GetSliceText(container.Info).Trim();
                }
                if (string.IsNullOrEmpty(kind))
                {
                    kind = "container";
                }
                var kindSpace = kind.IndexOfAny(new[] { ' ', '	' });
                if (kindSpace > 0)
                {
                    kind = kind.Substring(0, kindSpace);
                }
                var args = GetSliceText(container.UnescapedArguments);
                var raw = GetSourceText(container);
                var children = MapBlocks(container);
                return new CustomBlock(ToSourceSpan(block), kind, raw, children, string.IsNullOrEmpty(args) ? null : args);
            }

            // Unknown block: keep raw source so a fallback renderer can display it.
            return new CustomBlock(ToSourceSpan(block), "unsupported", GetSourceText(block), Array.Empty<MarkdownBlock>(), null);
        }

        private ListItemBlock MapListItem(MdListItemBlock item)
        {
            var children = MapBlocks(item);
            var isTask = false;
            var isChecked = false;
            for (var i = 0; i < children.Length; i++)
            {
                if (children[i] is ParagraphBlock paragraph && TryExtractTask(paragraph, out var checkedState))
                {
                    isTask = true;
                    isChecked = checkedState;
                    children[i] = CreateParagraphWithoutTask(paragraph);
                    break;
                }
            }
            return new ListItemBlock(ToSourceSpan(item), children, isTask, isChecked);
        }

        private static bool TryExtractTask(ParagraphBlock paragraph, out bool isChecked)
        {
            isChecked = false;
            for (var i = 0; i < paragraph.Inlines.Count; i++)
            {
                if (paragraph.Inlines[i] is TaskCheckboxInline checkbox)
                {
                    isChecked = checkbox.IsChecked;
                    return true;
                }
            }
            return false;
        }

        private ParagraphBlock CreateParagraphWithoutTask(ParagraphBlock paragraph)
        {
            var filtered = new List<MarkdownInline>();
            var checkboxSeen = false;
            for (var i = 0; i < paragraph.Inlines.Count; i++)
            {
                var inline = paragraph.Inlines[i];
                if (inline is TaskCheckboxInline)
                {
                    checkboxSeen = true;
                    continue;
                }
                if (checkboxSeen && filtered.Count == 0 && inline is TextInline text && text.Text.Length > 0 && text.Text[0] == ' ')
                {
                    var span = text.Span;
                    var trimmed = new SourceSpan(span.Start + 1, Math.Max(0, span.Length - 1), span.Line, span.Column + 1);
                    inline = new TextInline(trimmed, text.Text.Substring(1));
                    inline.StableKey = text.StableKey;
                    inline.Fingerprint = ComputeInlineFingerprint(inline);
                }
                filtered.Add(inline);
            }
            var result = new ParagraphBlock(paragraph.Span, filtered.ToArray());
            result.StableKey = paragraph.StableKey;
            result.Fingerprint = ComputeBlockFingerprint(result);
            return result;
        }

        private bool TryPromoteImages(SourceSpan paragraphSpan, MarkdownInline[] inlines, out MarkdownBlock promoted)
        {
            promoted = null;
            List<ImageBlock> images = null;
            for (var i = 0; i < inlines.Length; i++)
            {
                var inline = inlines[i];
                if (inline is TextInline text && string.IsNullOrWhiteSpace(text.Text))
                {
                    continue;
                }
                if (inline is LineBreakInline)
                {
                    continue;
                }
                if (inline is LinkInline link && link.IsImage)
                {
                    if (images == null)
                    {
                        images = new List<ImageBlock>(1);
                    }
                    var imageSpan = link.Span.IsValid ? link.Span : paragraphSpan;
                    var child = new ImageBlock(imageSpan, link.Url, FlattenPlainText(link.Children), link.Title);
                    child.StableKey = ((long)Math.Max(0, imageSpan.Start) << 16);
                    child.Fingerprint = ComputeBlockFingerprint(child);
                    images.Add(child);
                    continue;
                }
                // Mixed content (text, links, emphasis, etc.) stays a paragraph; inline images render as placeholders.
                return false;
            }

            if (images == null || images.Count == 0)
            {
                return false;
            }
            if (images.Count == 1)
            {
                promoted = images[0];
                return true;
            }
            promoted = new ImageGroupBlock(paragraphSpan, images.ToArray());
            return true;
        }

        public MarkdownInline[] MapInlines(ContainerInline container)
        {
            if (container == null)
            {
                return Array.Empty<MarkdownInline>();
            }

            var result = new List<MarkdownInline>();
            var inline = container.FirstChild;
            while (inline != null)
            {
                AppendInline(inline, result);
                inline = inline.NextSibling;
            }
            return result.ToArray();
        }

        private void AppendInline(Inline inline, List<MarkdownInline> output)
        {
            if (inline == null)
            {
                return;
            }

            if (Options.InlineMappers != null)
            {
                for (var i = 0; i < Options.InlineMappers.Count; i++)
                {
                    if (Options.InlineMappers[i].TryMap(inline, this, out var mapped))
                    {
                        if (mapped != null)
                        {
                            FinalizeInline(mapped, inline);
                            output.Add(mapped);
                        }
                        return;
                    }
                }
            }

            switch (inline)
            {
                case LiteralInline literal:
                {
                    var text = literal.Content.ToString();
                    if (text.Length > 0)
                    {
                        FinalizeInline(new TextInline(ToSourceSpan(literal), text), literal);
                        output.Add(_lastFinalized);
                    }
                    return;
                }
                case TaskList task:
                    FinalizeInline(new TaskCheckboxInline(ToSourceSpan(task), task.Checked), task);
                    output.Add(_lastFinalized);
                    return;
                case MdEmphasisInline emphasis:
                {
                    var kind = MapEmphasisKind(emphasis);
                    var children = MapInlines(emphasis);
                    FinalizeInline(new EmphasisInline(ToSourceSpan(emphasis), kind, children), emphasis);
                    output.Add(_lastFinalized);
                    return;
                }
                case MdCodeInline code:
                    FinalizeInline(new CodeInline(ToSourceSpan(code), code.Content), code);
                    output.Add(_lastFinalized);
                    return;
                case MdLineBreakInline lineBreak:
                    FinalizeInline(new LineBreakInline(ToSourceSpan(lineBreak), lineBreak.IsHard), lineBreak);
                    output.Add(_lastFinalized);
                    return;
                case MdLinkInline link:
                {
                    var children = link.FirstChild != null ? MapInlines(link) : Array.Empty<MarkdownInline>();
                    if (children.Length == 0 && link.IsAutoLink)
                    {
                        children = new MarkdownInline[]
                        {
                            CreateSimpleText(ToSourceSpan(link), link.Url ?? string.Empty),
                        };
                    }
                    FinalizeInline(new LinkInline(ToSourceSpan(link), link.Url, link.Title, link.IsImage, link.IsAutoLink, children), link);
                    output.Add(_lastFinalized);
                    return;
                }
                case AutolinkInline autolink:
                {
                    var url = autolink.Url ?? string.Empty;
                    var display = url;
                    var target = url;
                    if (autolink.IsEmail && !url.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase))
                    {
                        target = "mailto:" + url;
                    }
                    var children = new MarkdownInline[] { CreateSimpleText(ToSourceSpan(autolink), display) };
                    FinalizeInline(new LinkInline(ToSourceSpan(autolink), target, string.Empty, false, true, children), autolink);
                    output.Add(_lastFinalized);
                    return;
                }
                case MdHtmlInline html:
                    FinalizeInline(new HtmlInline(ToSourceSpan(html), html.Tag), html);
                    output.Add(_lastFinalized);
                    return;
                case HtmlEntityInline entity:
                    FinalizeInline(new TextInline(ToSourceSpan(entity), entity.Transcoded.ToString()), entity);
                    output.Add(_lastFinalized);
                    return;
                case MdMathInline math:
                {
                    var raw = GetSourceText(math);
                    var delimiterCount = Math.Max(1, math.DelimiterCount);
                    var content = raw;
                    if (raw.Length >= delimiterCount * 2)
                    {
                        content = raw.Substring(delimiterCount, raw.Length - delimiterCount * 2);
                    }
                    FinalizeInline(new MathInline(ToSourceSpan(math), content), math);
                    output.Add(_lastFinalized);
                    return;
                }
                case ContainerInline container:
                {
                    var child = container.FirstChild;
                    while (child != null)
                    {
                        AppendInline(child, output);
                        child = child.NextSibling;
                    }
                    return;
                }
                default:
                {
                    var raw = GetSourceText(inline);
                    FinalizeInline(new CustomInline(ToSourceSpan(inline), inline.GetType().Name, raw), inline);
                    output.Add(_lastFinalized);
                    return;
                }
            }
        }

        private MarkdownInline _lastFinalized;

        private void FinalizeInline(MarkdownInline node, Inline source)
        {
            var span = node.Span.IsValid ? node.Span : ToSourceSpan(source);
            node.Span = span;
            node.StableKey = ((long)Math.Max(0, span.Start) << 16);
            node.Fingerprint = ComputeInlineFingerprint(node);
            _lastFinalized = node;
        }

        private MarkdownInline CreateSimpleText(SourceSpan span, string text)
        {
            var node = new TextInline(span, text);
            node.StableKey = ((long)Math.Max(0, span.Start) << 16);
            node.Fingerprint = ComputeInlineFingerprint(node);
            return node;
        }

        private string GetSliceText(StringSlice slice)
        {
            return slice.IsEmpty ? string.Empty : slice.ToString();
        }

        private static string GetSliceText(string text)
        {
            return text ?? string.Empty;
        }

        private string GetCodeBlockContent(MdCodeBlock block)
        {
            var text = block.Lines.ToString();
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            text = text.Replace("\r\n", "\n").Replace('\r', '\n');
            return TrimEndNewLines(text);
        }

        private static string TrimEndNewLines(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }
            var end = text.Length;
            while (end > 0 && (text[end - 1] == '\n' || text[end - 1] == '\r'))
            {
                end--;
            }
            return end == text.Length ? text : text.Substring(0, end);
        }

        private static string ExtractFirstToken(string info)
        {
            if (string.IsNullOrEmpty(info))
            {
                return string.Empty;
            }
            var trimmed = info.TrimStart();
            var index = 0;
            while (index < trimmed.Length && !char.IsWhiteSpace(trimmed[index]))
            {
                index++;
            }
            return trimmed.Substring(0, index);
        }

        private TableBlock MapTable(Table table)
        {
            var columns = new List<TableColumn>();
            if (table.ColumnDefinitions != null)
            {
                for (var i = 0; i < table.ColumnDefinitions.Count; i++)
                {
                    var def = table.ColumnDefinitions[i];
                    columns.Add(new TableColumn(MapAlignment(def != null ? def.Alignment : null)));
                }
            }

            var rows = new List<TableRow>();
            var maxColumnCount = 0;
            foreach (var child in table)
            {
                if (!(child is MdTableRow row))
                {
                    continue;
                }
                var cells = new List<TableCell>();
                var fallbackIndex = 0;
                foreach (var cellChild in row)
                {
                    if (!(cellChild is MdTableCell cell))
                    {
                        continue;
                    }
                    var inlines = new List<MarkdownInline>();
                    foreach (var cellBlock in cell)
                    {
                        if (cellBlock is LeafBlock leaf && leaf.Inline != null)
                        {
                            if (inlines.Count > 0)
                            {
                                inlines.Add(CreateSimpleText(SourceSpan.Empty, " "));
                            }
                            inlines.AddRange(MapInlines(leaf.Inline));
                        }
                    }
                    var columnIndex = cell.ColumnIndex >= 0 ? cell.ColumnIndex : fallbackIndex;
                    fallbackIndex = columnIndex + 1;
                    maxColumnCount = Math.Max(maxColumnCount, columnIndex + Math.Max(1, cell.ColumnSpan));
                    cells.Add(new TableCell(ToSourceSpan(cell), inlines.ToArray(), columnIndex, cell.ColumnSpan, cell.RowSpan));
                }

                rows.Add(new TableRow(ToSourceSpan(row), row.IsHeader, cells.ToArray()));
            }

            // Markdig can report an extra column definition for some pipe tables; trust actual cells.
            if (maxColumnCount > 0)
            {
                if (columns.Count > maxColumnCount)
                {
                    columns.RemoveRange(maxColumnCount, columns.Count - maxColumnCount);
                }
                while (columns.Count < maxColumnCount)
                {
                    columns.Add(new TableColumn(TableAlignment.None));
                }
            }

            return new TableBlock(ToSourceSpan(table), columns.ToArray(), rows.ToArray());
        }

        private static TableAlignment MapAlignment(TableColumnAlign? alignment)
        {
            if (!alignment.HasValue)
            {
                return TableAlignment.None;
            }
            switch (alignment.Value)
            {
                case TableColumnAlign.Left:
                    return TableAlignment.Left;
                case TableColumnAlign.Center:
                    return TableAlignment.Center;
                case TableColumnAlign.Right:
                    return TableAlignment.Right;
                default:
                    return TableAlignment.None;
            }
        }

        private static EmphasisKind MapEmphasisKind(MdEmphasisInline emphasis)
        {
            var count = Math.Max(1, emphasis.DelimiterCount);
            if (emphasis.DelimiterChar == '~' && count >= 2)
            {
                return EmphasisKind.Strikethrough;
            }
            if (count >= 3)
            {
                return EmphasisKind.Bold | EmphasisKind.Italic;
            }
            if (count == 2)
            {
                return EmphasisKind.Bold;
            }
            return EmphasisKind.Italic;
        }

        public static string FlattenPlainText(IReadOnlyList<MarkdownInline> inlines)
        {
            if (inlines == null || inlines.Count == 0)
            {
                return string.Empty;
            }
            var builder = new StringBuilder();
            for (var i = 0; i < inlines.Count; i++)
            {
                AppendPlainText(inlines[i], builder);
            }
            return builder.ToString();
        }

        private static void AppendPlainText(MarkdownInline inline, StringBuilder builder)
        {
            switch (inline)
            {
                case TextInline text:
                    builder.Append(text.Text);
                    break;
                case CodeInline code:
                    builder.Append(code.Code);
                    break;
                case EmphasisInline emphasis:
                    for (var i = 0; i < emphasis.Children.Count; i++)
                    {
                        AppendPlainText(emphasis.Children[i], builder);
                    }
                    break;
                case LinkInline link:
                    for (var i = 0; i < link.Children.Count; i++)
                    {
                        AppendPlainText(link.Children[i], builder);
                    }
                    break;
                case LineBreakInline _:
                    builder.Append(' ');
                    break;
                case HtmlInline html:
                    builder.Append(html.Tag);
                    break;
                case MathInline math:
                    builder.Append(math.Content);
                    break;
                case CustomInline custom:
                    builder.Append(custom.RawSource);
                    break;
                case TaskCheckboxInline checkbox:
                    builder.Append(checkbox.IsChecked ? "[x]" : "[ ]");
                    break;
            }
        }

        private int ComputeBlockFingerprint(MarkdownBlock node)
        {
            var fp = new FingerprintBuilder();
            fp.Add(node.ElementKey);
            fp.Add(node.Span.Start);
            fp.Add(node.Span.Length);
            switch (node)
            {
                case ParagraphBlock paragraph:
                    AddInlineFingerprints(ref fp, paragraph.Inlines);
                    break;
                case HeadingBlock heading:
                    fp.Add(heading.Level);
                    AddInlineFingerprints(ref fp, heading.Inlines);
                    break;
                case QuoteBlock quote:
                    AddBlockFingerprints(ref fp, quote.Children);
                    break;
                case ListBlock list:
                    fp.Add(list.IsOrdered);
                    fp.Add(list.Start);
                    fp.Add(list.IsTight);
                    for (var i = 0; i < list.Items.Count; i++)
                    {
                        fp.Add(list.Items[i].Fingerprint);
                    }
                    break;
                case ListItemBlock item:
                    fp.Add(item.IsTask);
                    fp.Add(item.IsChecked);
                    AddBlockFingerprints(ref fp, item.Children);
                    break;
                case CodeBlock code:
                    fp.Add(code.Language);
                    fp.Add(code.Info);
                    fp.Add(code.Code);
                    fp.Add(code.IsFenced);
                    fp.Add(code.IsOpen);
                    break;
                case TableBlock table:
                    for (var i = 0; i < table.Columns.Count; i++)
                    {
                        fp.Add((int)table.Columns[i].Alignment);
                    }
                    for (var r = 0; r < table.Rows.Count; r++)
                    {
                        var row = table.Rows[r];
                        fp.Add(row.IsHeader);
                        for (var c = 0; c < row.Cells.Count; c++)
                        {
                            var cell = row.Cells[c];
                            fp.Add(cell.ColumnIndex);
                            fp.Add(cell.ColumnSpan);
                            fp.Add(cell.RowSpan);
                            AddInlineFingerprints(ref fp, cell.Inlines);
                        }
                    }
                    break;
                case HtmlBlock html:
                    fp.Add(html.RawHtml);
                    break;
                case ImageBlock image:
                    fp.Add(image.Url);
                    fp.Add(image.Alt);
                    fp.Add(image.Title);
                    break;
                case ImageGroupBlock imageGroup:
                    fp.Add(imageGroup.Images.Count);
                    for (var i = 0; i < imageGroup.Images.Count; i++)
                    {
                        var image = imageGroup.Images[i];
                        fp.Add(image.StableKey);
                        fp.Add(image.Fingerprint);
                    }
                    break;
                case MathBlock math:
                    fp.Add(math.Content);
                    fp.Add(math.IsOpen);
                    break;
                case CustomBlock custom:
                    fp.Add(custom.CustomKind);
                    fp.Add(custom.RawSource);
                    AddBlockFingerprints(ref fp, custom.Children);
                    break;
            }
            return fp.Finish();
        }

        private static void AddBlockFingerprints(ref FingerprintBuilder fp, IReadOnlyList<MarkdownBlock> blocks)
        {
            fp.Add(blocks.Count);
            for (var i = 0; i < blocks.Count; i++)
            {
                fp.Add(blocks[i].Fingerprint);
            }
        }

        private static void AddInlineFingerprints(ref FingerprintBuilder fp, IReadOnlyList<MarkdownInline> inlines)
        {
            fp.Add(inlines.Count);
            for (var i = 0; i < inlines.Count; i++)
            {
                fp.Add(inlines[i].Fingerprint);
            }
        }

        private int ComputeInlineFingerprint(MarkdownInline node)
        {
            var fp = new FingerprintBuilder();
            fp.Add(node.ElementKey);
            fp.Add(node.Span.Start);
            fp.Add(node.Span.Length);
            switch (node)
            {
                case TextInline text:
                    fp.Add(text.Text);
                    break;
                case EmphasisInline emphasis:
                    fp.Add((int)emphasis.Kind);
                    AddInlineFingerprints(ref fp, emphasis.Children);
                    break;
                case CodeInline code:
                    fp.Add(code.Code);
                    break;
                case LinkInline link:
                    fp.Add(link.Url);
                    fp.Add(link.Title);
                    fp.Add(link.IsImage);
                    fp.Add(link.IsAutoLink);
                    AddInlineFingerprints(ref fp, link.Children);
                    break;
                case LineBreakInline lineBreak:
                    fp.Add(lineBreak.IsHard);
                    break;
                case HtmlInline html:
                    fp.Add(html.Tag);
                    break;
                case TaskCheckboxInline checkbox:
                    fp.Add(checkbox.IsChecked);
                    break;
                case MathInline math:
                    fp.Add(math.Content);
                    break;
                case CustomInline custom:
                    fp.Add(custom.CustomKind);
                    fp.Add(custom.RawSource);
                    break;
            }
            return fp.Finish();
        }
    }
}
