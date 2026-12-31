using System.Collections.Generic;
using System.Text;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Theme;

namespace MarkdownUGUI.Rendering
{
    public sealed class MarkdownLinkTarget
    {
        public string Id { get; internal set; }
        public string Url { get; internal set; }
        public string Title { get; internal set; }
        public bool IsImage { get; internal set; }
        public bool IsAutoLink { get; internal set; }
    }

    /// <summary>Per-text rich-text rendering state (builder, link map, theme).</summary>
    public sealed class MarkdownInlineRenderContext
    {
        private readonly StringBuilder _builder = new StringBuilder(128);
        private readonly Dictionary<string, MarkdownLinkTarget> _links = new Dictionary<string, MarkdownLinkTarget>();
        private int _nextLinkId;

        public MarkdownInlineRenderContext(MarkdownRenderContext context, MarkdownBlock owningBlock)
        {
            Context = context;
            OwningBlock = owningBlock;
        }

        public MarkdownRenderContext Context { get; }
        public MarkdownBlock OwningBlock { get; }
        public MarkdownTheme Theme => Context.Theme;
        public StringBuilder Builder => _builder;
        public IReadOnlyDictionary<string, MarkdownLinkTarget> Links => _links;

        public void Append(string value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                _builder.Append(value);
            }
        }

        public void AppendLiteral(string text)
        {
            if (!string.IsNullOrEmpty(text))
            {
                _builder.Append(MarkdownUi.Noparse(text));
            }
        }

        public void RenderChildren(IReadOnlyList<MarkdownInline> children)
        {
            if (children == null)
            {
                return;
            }
            for (var i = 0; i < children.Count; i++)
            {
                RenderInline(children[i]);
            }
        }

        public void RenderInline(MarkdownInline inline)
        {
            if (inline == null)
            {
                return;
            }
            Context.Registry.RenderInline(inline, this);
        }

        public string RegisterLink(LinkInline link)
        {
            var id = "ml" + (_nextLinkId++).ToString();
            _links[id] = new MarkdownLinkTarget
            {
                Id = id,
                Url = link != null ? link.Url : string.Empty,
                Title = link != null ? link.Title : string.Empty,
                IsImage = link != null && link.IsImage,
                IsAutoLink = link != null && link.IsAutoLink,
            };
            return id;
        }

        public string GetResult()
        {
            return _builder.ToString();
        }

        public Dictionary<string, MarkdownLinkTarget> TakeLinks()
        {
            return _links.Count > 0 ? new Dictionary<string, MarkdownLinkTarget>(_links) : null;
        }
    }

    public static class MarkdownInlinePipeline
    {
        public static string Render(
            IReadOnlyList<MarkdownInline> inlines,
            MarkdownRenderContext context,
            MarkdownBlock owningBlock,
            out Dictionary<string, MarkdownLinkTarget> links)
        {
            var inlineContext = new MarkdownInlineRenderContext(context, owningBlock);
            inlineContext.RenderChildren(inlines);
            links = inlineContext.TakeLinks();
            return inlineContext.GetResult();
        }
    }

    public static class MarkdownTextTag
    {
        /// <summary>Emit opening rich-text tags and return the matching closing tags.</summary>
        public static string OpenTags(StringBuilder builder, TMPro.FontStyles fontStyle, UnityEngine.Color color)
        {
            builder.Append(MarkdownUi.ColorTag(color));
            var closers = new StringBuilder(32);
            if ((fontStyle & TMPro.FontStyles.Bold) != 0)
            {
                builder.Append("<b>");
            }
            if ((fontStyle & TMPro.FontStyles.Italic) != 0)
            {
                builder.Append("<i>");
            }
            if ((fontStyle & TMPro.FontStyles.Underline) != 0)
            {
                builder.Append("<u>");
            }
            if ((fontStyle & TMPro.FontStyles.Strikethrough) != 0)
            {
                builder.Append("<s>");
            }
            // Close in reverse order.
            if ((fontStyle & TMPro.FontStyles.Strikethrough) != 0)
            {
                closers.Append("</s>");
            }
            if ((fontStyle & TMPro.FontStyles.Underline) != 0)
            {
                closers.Append("</u>");
            }
            if ((fontStyle & TMPro.FontStyles.Italic) != 0)
            {
                closers.Append("</i>");
            }
            if ((fontStyle & TMPro.FontStyles.Bold) != 0)
            {
                closers.Append("</b>");
            }
            closers.Append("</color>");
            return closers.ToString();
        }
    }
}
