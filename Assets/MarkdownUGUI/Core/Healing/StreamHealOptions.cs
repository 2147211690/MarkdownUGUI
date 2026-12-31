using System;
using System.Collections.Generic;

namespace MarkdownUGUI.Core.Healing
{
    public enum LinkMode
    {
        /// <summary>Complete an unfinished link with a placeholder URL so it stays a link.</summary>
        Protocol = 0,

        /// <summary>Show the link text only and drop the link syntax.</summary>
        TextOnly = 1,
    }

    /// <summary>A custom healing step. Lower priority runs first; built-ins use 0..100.</summary>
    public sealed class StreamHealHandler
    {
        public StreamHealHandler(string name, Func<string, string> handle, int priority = 100)
        {
            Name = name ?? string.Empty;
            Handle = handle ?? (text => text);
            Priority = priority;
        }

        public string Name { get; }
        public Func<string, string> Handle { get; }
        public int Priority { get; }
    }

    public sealed class StreamHealOptions
    {
        public const string IncompleteLinkUrl = "markdownugui:incomplete-link";
        public const string IncompleteImageUrl = "markdownugui:incomplete-image";

        public static StreamHealOptions Default { get; } = new StreamHealOptions();

        public bool Bold { get; set; } = true;
        public bool BoldItalic { get; set; } = true;
        public bool Italic { get; set; } = true;
        public bool Strikethrough { get; set; } = true;
        public bool InlineCode { get; set; } = true;
        public bool Links { get; set; } = true;
        public bool Images { get; set; } = true;
        public bool HtmlTags { get; set; } = true;
        public bool BlockMath { get; set; } = true;
        public bool InlineMath { get; set; }
        public LinkMode LinkMode { get; set; } = LinkMode.Protocol;

        public List<StreamHealHandler> CustomHandlers { get; } = new List<StreamHealHandler>();

        public StreamHealOptions Clone()
        {
            var copy = new StreamHealOptions
            {
                Bold = Bold,
                BoldItalic = BoldItalic,
                Italic = Italic,
                Strikethrough = Strikethrough,
                InlineCode = InlineCode,
                Links = Links,
                Images = Images,
                HtmlTags = HtmlTags,
                BlockMath = BlockMath,
                InlineMath = InlineMath,
                LinkMode = LinkMode,
            };
            copy.CustomHandlers.AddRange(CustomHandlers);
            return copy;
        }

        public StreamTailHealer CreateHealer() => new StreamTailHealer(this);
    }
}
