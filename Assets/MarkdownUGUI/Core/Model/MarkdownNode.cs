using System;
using System.Collections.Generic;

namespace MarkdownUGUI.Core.Model
{
    /// <summary>Half-open source range (Start is inclusive, End is exclusive). Line/Column are zero-based.</summary>
    public readonly struct SourceSpan : IEquatable<SourceSpan>
    {
        public static readonly SourceSpan Empty = new SourceSpan(-1, 0, 0, 0);

        public int Start { get; }
        public int Length { get; }
        public int Line { get; }
        public int Column { get; }

        public int End => Start < 0 ? 0 : Start + Length;
        public bool IsValid => Start >= 0 && Length >= 0;

        public SourceSpan(int start, int length, int line = 0, int column = 0)
        {
            Start = start;
            Length = length < 0 ? 0 : length;
            Line = line;
            Column = column;
        }

        public string Slice(string source)
        {
            if (string.IsNullOrEmpty(source) || Start < 0 || Start >= source.Length)
            {
                return string.Empty;
            }

            var length = Math.Min(Length, source.Length - Start);
            return length <= 0 ? string.Empty : source.Substring(Start, length);
        }

        public bool Equals(SourceSpan other)
        {
            return Start == other.Start && Length == other.Length && Line == other.Line && Column == other.Column;
        }

        public override bool Equals(object obj) => obj is SourceSpan other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                var hash = Start;
                hash = (hash * 397) ^ Length;
                hash = (hash * 397) ^ Line;
                hash = (hash * 397) ^ Column;
                return hash;
            }
        }

        public override string ToString() => Start < 0 ? "empty" : Start + "+" + Length;
    }

    public abstract class MarkdownNode
    {
        protected MarkdownNode(SourceSpan span, string elementKey)
        {
            Span = span;
            ElementKey = elementKey ?? string.Empty;
        }

        public SourceSpan Span { get; internal set; }

        /// <summary>Stable identity among siblings: source start offset plus tie-breaking ordinal.</summary>
        public long StableKey { get; internal set; }

        public int Fingerprint { get; internal set; }

        public string ElementKey { get; internal set; }
    }

    public abstract class MarkdownBlock : MarkdownNode
    {
        protected MarkdownBlock(SourceSpan span, string elementKey) : base(span, elementKey)
        {
        }
    }

    public abstract class MarkdownInline : MarkdownNode
    {
        protected MarkdownInline(SourceSpan span, string elementKey) : base(span, elementKey)
        {
        }
    }

    public sealed class ParagraphBlock : MarkdownBlock
    {
        public ParagraphBlock(SourceSpan span, MarkdownInline[] inlines)
            : base(span, "paragraph")
        {
            Inlines = inlines ?? Array.Empty<MarkdownInline>();
        }

        public IReadOnlyList<MarkdownInline> Inlines { get; }
    }

    public sealed class HeadingBlock : MarkdownBlock
    {
        public HeadingBlock(SourceSpan span, int level, MarkdownInline[] inlines)
            : base(span, "heading")
        {
            Level = level;
            Inlines = inlines ?? Array.Empty<MarkdownInline>();
        }

        public int Level { get; }
        public IReadOnlyList<MarkdownInline> Inlines { get; }
    }

    public sealed class QuoteBlock : MarkdownBlock
    {
        public QuoteBlock(SourceSpan span, MarkdownBlock[] children)
            : base(span, "quote")
        {
            Children = children ?? Array.Empty<MarkdownBlock>();
        }

        public IReadOnlyList<MarkdownBlock> Children { get; }
    }

    public sealed class ListBlock : MarkdownBlock
    {
        public ListBlock(SourceSpan span, bool isOrdered, int start, bool isTight, ListItemBlock[] items)
            : base(span, "list")
        {
            IsOrdered = isOrdered;
            Start = start;
            IsTight = isTight;
            Items = items ?? Array.Empty<ListItemBlock>();
        }

        public bool IsOrdered { get; }
        public int Start { get; }
        public bool IsTight { get; }
        public IReadOnlyList<ListItemBlock> Items { get; }
    }

    public sealed class ListItemBlock : MarkdownBlock
    {
        public ListItemBlock(SourceSpan span, MarkdownBlock[] children, bool isTask, bool isChecked)
            : base(span, "list-item")
        {
            Children = children ?? Array.Empty<MarkdownBlock>();
            IsTask = isTask;
            IsChecked = isChecked;
        }

        public IReadOnlyList<MarkdownBlock> Children { get; }
        public bool IsTask { get; }
        public bool IsChecked { get; }
    }

    public sealed class CodeBlock : MarkdownBlock
    {
        public CodeBlock(SourceSpan span, string language, string info, string code, bool isFenced, bool isOpen)
            : base(span, "code")
        {
            Language = language ?? string.Empty;
            Info = info ?? string.Empty;
            Code = code ?? string.Empty;
            IsFenced = isFenced;
            IsOpen = isOpen;
        }

        public string Language { get; }
        public string Info { get; }
        public string Code { get; }
        public bool IsFenced { get; }
        /// <summary>True while the closing fence has not been received yet.</summary>
        public bool IsOpen { get; }
    }

    public enum TableAlignment
    {
        None = 0,
        Left = 1,
        Center = 2,
        Right = 3,
    }

    public sealed class TableColumn
    {
        public TableColumn(TableAlignment alignment)
        {
            Alignment = alignment;
        }

        public TableAlignment Alignment { get; }
    }

    public sealed class TableCell
    {
        public TableCell(SourceSpan span, MarkdownInline[] inlines, int columnIndex, int columnSpan, int rowSpan)
        {
            Span = span;
            Inlines = inlines ?? Array.Empty<MarkdownInline>();
            ColumnIndex = columnIndex;
            ColumnSpan = columnSpan <= 0 ? 1 : columnSpan;
            RowSpan = rowSpan <= 0 ? 1 : rowSpan;
        }

        public SourceSpan Span { get; }
        public IReadOnlyList<MarkdownInline> Inlines { get; }
        public int ColumnIndex { get; }
        public int ColumnSpan { get; }
        public int RowSpan { get; }
    }

    public sealed class TableRow
    {
        public TableRow(SourceSpan span, bool isHeader, TableCell[] cells)
        {
            Span = span;
            IsHeader = isHeader;
            Cells = cells ?? Array.Empty<TableCell>();
        }

        public SourceSpan Span { get; }
        public bool IsHeader { get; }
        public IReadOnlyList<TableCell> Cells { get; }
    }

    public sealed class TableBlock : MarkdownBlock
    {
        public TableBlock(SourceSpan span, TableColumn[] columns, TableRow[] rows)
            : base(span, "table")
        {
            Columns = columns ?? Array.Empty<TableColumn>();
            Rows = rows ?? Array.Empty<TableRow>();
        }

        public IReadOnlyList<TableColumn> Columns { get; }
        public IReadOnlyList<TableRow> Rows { get; }
        public int ColumnCount => Columns.Count;
        public int RowCount => Rows.Count;
    }

    public sealed class ThematicBreakBlock : MarkdownBlock
    {
        public ThematicBreakBlock(SourceSpan span) : base(span, "thematic-break")
        {
        }
    }

    public sealed class HtmlBlock : MarkdownBlock
    {
        public HtmlBlock(SourceSpan span, string rawHtml) : base(span, "html-block")
        {
            RawHtml = rawHtml ?? string.Empty;
        }

        public string RawHtml { get; }
    }

    /// <summary>A paragraph containing only an image is promoted to this block so it can load asynchronously.</summary>
    public sealed class ImageBlock : MarkdownBlock
    {
        public ImageBlock(SourceSpan span, string url, string alt, string title)
            : base(span, "image")
        {
            Url = url ?? string.Empty;
            Alt = alt ?? string.Empty;
            Title = title ?? string.Empty;
        }

        public string Url { get; }
        public string Alt { get; }
        public string Title { get; }
    }

    /// <summary>
    /// A paragraph containing only images on their own lines (for example three consecutive
    /// <c>![alt](url)</c> lines). Each image renders as a standalone asynchronous ImageBlock stacked vertically.
    /// </summary>
    public sealed class ImageGroupBlock : MarkdownBlock
    {
        public ImageGroupBlock(SourceSpan span, ImageBlock[] images)
            : base(span, "image-group")
        {
            Images = images ?? Array.Empty<ImageBlock>();
        }

        public IReadOnlyList<ImageBlock> Images { get; }
    }

    public sealed class MathBlock : MarkdownBlock
    {
        public MathBlock(SourceSpan span, string content, bool isOpen) : base(span, "math-block")
        {
            Content = content ?? string.Empty;
            IsOpen = isOpen;
        }

        public string Content { get; }
        public bool IsOpen { get; }
    }

    /// <summary>Escape hatch for custom Markdig extensions and unrecognised blocks.</summary>
    public sealed class CustomBlock : MarkdownBlock
    {
        public CustomBlock(SourceSpan span, string customKind, string rawSource, MarkdownBlock[] children, object payload)
            : base(span, "custom:" + (customKind ?? "unknown"))
        {
            CustomKind = customKind ?? "unknown";
            RawSource = rawSource ?? string.Empty;
            Children = children ?? Array.Empty<MarkdownBlock>();
            Payload = payload;
        }

        public string CustomKind { get; }
        public string RawSource { get; }
        public IReadOnlyList<MarkdownBlock> Children { get; }
        public object Payload { get; }
    }

    public enum EmphasisKind
    {
        Italic = 1,
        Bold = 2,
        Strikethrough = 4,
    }

    public sealed class TextInline : MarkdownInline
    {
        public TextInline(SourceSpan span, string text) : base(span, "text")
        {
            Text = text ?? string.Empty;
        }

        public string Text { get; }
    }

    public sealed class EmphasisInline : MarkdownInline
    {
        public EmphasisInline(SourceSpan span, EmphasisKind kind, MarkdownInline[] children)
            : base(span, "emphasis")
        {
            Kind = kind;
            Children = children ?? Array.Empty<MarkdownInline>();
        }

        public EmphasisKind Kind { get; }
        public IReadOnlyList<MarkdownInline> Children { get; }
    }

    public sealed class CodeInline : MarkdownInline
    {
        public CodeInline(SourceSpan span, string code) : base(span, "code-inline")
        {
            Code = code ?? string.Empty;
        }

        public string Code { get; }
    }

    public sealed class LinkInline : MarkdownInline
    {
        public LinkInline(SourceSpan span, string url, string title, bool isImage, bool isAutoLink, MarkdownInline[] children)
            : base(span, "link")
        {
            Url = url ?? string.Empty;
            Title = title ?? string.Empty;
            IsImage = isImage;
            IsAutoLink = isAutoLink;
            Children = children ?? Array.Empty<MarkdownInline>();
        }

        public string Url { get; }
        public string Title { get; }
        public bool IsImage { get; }
        public bool IsAutoLink { get; }
        public IReadOnlyList<MarkdownInline> Children { get; }
    }

    public sealed class LineBreakInline : MarkdownInline
    {
        public LineBreakInline(SourceSpan span, bool isHard) : base(span, "line-break")
        {
            IsHard = isHard;
        }

        public bool IsHard { get; }
    }

    public sealed class HtmlInline : MarkdownInline
    {
        public HtmlInline(SourceSpan span, string tag) : base(span, "html-inline")
        {
            Tag = tag ?? string.Empty;
        }

        public string Tag { get; }
    }

    public sealed class TaskCheckboxInline : MarkdownInline
    {
        public TaskCheckboxInline(SourceSpan span, bool isChecked) : base(span, "task-checkbox")
        {
            IsChecked = isChecked;
        }

        public bool IsChecked { get; }
    }

    public sealed class MathInline : MarkdownInline
    {
        public MathInline(SourceSpan span, string content) : base(span, "math-inline")
        {
            Content = content ?? string.Empty;
        }

        public string Content { get; }
    }

    public sealed class CustomInline : MarkdownInline
    {
        public CustomInline(SourceSpan span, string customKind, string rawSource) : base(span, "custom-inline:" + (customKind ?? "unknown"))
        {
            CustomKind = customKind ?? "unknown";
            RawSource = rawSource ?? string.Empty;
        }

        public string CustomKind { get; }
        public string RawSource { get; }
    }

    /// <summary>FNV-1a based hashing used for node fingerprints.</summary>
    public struct FingerprintBuilder
    {
        private uint _hash;
        private bool _started;

        public void Add(int value)
        {
            EnsureStarted();
            unchecked
            {
                _hash ^= (byte)(value & 0xFF);
                _hash *= 16777619u;
                _hash ^= (byte)((value >> 8) & 0xFF);
                _hash *= 16777619u;
                _hash ^= (byte)((value >> 16) & 0xFF);
                _hash *= 16777619u;
                _hash ^= (byte)((value >> 24) & 0xFF);
                _hash *= 16777619u;
            }
        }

        public void Add(long value)
        {
            Add((int)(value & 0xFFFFFFFF));
            Add((int)((value >> 32) & 0xFFFFFFFF));
        }

        public void Add(bool value) => Add(value ? 1 : 0);

        public void Add(string value)
        {
            if (value == null)
            {
                Add(-1);
                return;
            }

            Add(value.Length);
            unchecked
            {
                for (var i = 0; i < value.Length; i++)
                {
                    _hash ^= (byte)(value[i] & 0xFF);
                    _hash *= 16777619u;
                    _hash ^= (byte)((value[i] >> 8) & 0xFF);
                    _hash *= 16777619u;
                }
            }
        }

        public int Finish() => (int)_hash;

        private void EnsureStarted()
        {
            if (!_started)
            {
                _hash = 2166136261u;
                _started = true;
            }
        }
    }
}
