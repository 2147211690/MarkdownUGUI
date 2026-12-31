using System.Globalization;
using System.Text;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Core.Parsing;
using MarkdownUGUI.Theme;
using TMPro;
using UnityEngine;

namespace MarkdownUGUI.Rendering
{
    public static class DefaultInlineRenderers
    {
        public static void Register(MarkdownRendererRegistry registry)
        {
            registry.SetFallbackInline("inline:fallback", RenderFallback);
            registry.RegisterInline(new TextInlineRenderer());
            registry.RegisterInline(new EmphasisInlineRenderer());
            registry.RegisterInline(new CodeInlineRenderer());
            registry.RegisterInline(new LinkInlineRenderer());
            registry.RegisterInline(new LineBreakInlineRenderer());
            registry.RegisterInline(new HtmlInlineRenderer());
            registry.RegisterInline(new MathInlineRenderer());
            registry.RegisterInline(new TaskCheckboxInlineRenderer());
            registry.RegisterInline(new CustomInlineRenderer());
        }

        private static void RenderFallback(MarkdownInline inline, MarkdownInlineRenderContext context)
        {
            if (inline is CustomInline custom)
            {
                context.Append(MarkdownUi.ColorTag(context.Theme.Inline.htmlInlineColor));
                context.AppendLiteral(custom.RawSource);
                context.Append("</color>");
            }
            else
            {
                context.AppendLiteral(inline != null ? inline.ElementKey : string.Empty);
            }
        }

        private sealed class TextInlineRenderer : IMarkdownInlineRenderer<TextInline>
        {
            public string Id => "inline:text";

            public void Render(TextInline inline, MarkdownInlineRenderContext context)
            {
                context.AppendLiteral(inline.Text);
            }
        }

        private sealed class EmphasisInlineRenderer : IMarkdownInlineRenderer<EmphasisInline>
        {
            public string Id => "inline:emphasis";

            public void Render(EmphasisInline inline, MarkdownInlineRenderContext context)
            {
                var theme = context.Theme.Inline;
                var builder = context.Builder;
                var closers = new StringBuilder(32);
                var kind = inline.Kind;

                if ((kind & EmphasisKind.Bold) != 0)
                {
                    closers.Insert(0, MarkdownTextTag.OpenTags(builder, theme.strongFontStyle, theme.strongColor));
                }
                if ((kind & EmphasisKind.Italic) != 0)
                {
                    closers.Insert(0, MarkdownTextTag.OpenTags(builder, theme.emphasisFontStyle, theme.emphasisColor));
                }
                if ((kind & EmphasisKind.Strikethrough) != 0)
                {
                    closers.Insert(0, MarkdownTextTag.OpenTags(builder, theme.strikethroughFontStyle, theme.strikethroughColor));
                }

                context.RenderChildren(inline.Children);
                builder.Append(closers);
            }
        }

        private sealed class CodeInlineRenderer : IMarkdownInlineRenderer<CodeInline>
        {
            public string Id => "inline:code";

            public void Render(CodeInline inline, MarkdownInlineRenderContext context)
            {
                var theme = context.Theme.Inline;
                var builder = context.Builder;
                var useMark = theme.useMarkForInlineCode && theme.inlineCodeBackgroundColor.a > 0.001f;
                if (useMark)
                {
                    builder.Append(MarkdownUi.MarkTag(theme.inlineCodeBackgroundColor));
                }
                builder.Append(MarkdownUi.ColorTag(theme.inlineCodeColor));
                var scale = Mathf.RoundToInt(theme.inlineCodeFontScale * 100f);
                var useSize = scale > 0 && scale != 100;
                if (useSize)
                {
                    builder.Append("<size=").Append(scale.ToString(CultureInfo.InvariantCulture)).Append("%>");
                }
                context.AppendLiteral(inline.Code);
                if (useSize)
                {
                    builder.Append("</size>");
                }
                builder.Append("</color>");
                if (useMark)
                {
                    builder.Append("</mark>");
                }
            }
        }

        private sealed class LinkInlineRenderer : IMarkdownInlineRenderer<LinkInline>
        {
            public string Id => "inline:link";

            public void Render(LinkInline inline, MarkdownInlineRenderContext context)
            {
                var theme = context.Theme.Inline;
                var builder = context.Builder;
                var clickable = theme.linksClickable && !string.IsNullOrEmpty(inline.Url);
                string linkId = null;
                if (clickable)
                {
                    linkId = context.RegisterLink(inline);
                    builder.Append("<link=\"").Append(linkId).Append("\">");
                }
                var closers = MarkdownTextTag.OpenTags(builder, theme.linkFontStyle, theme.linkColor);
                if (inline.IsImage)
                {
                    var alt = MarkdownParseContext.FlattenPlainText(inline.Children);
                    if (string.IsNullOrEmpty(alt))
                    {
                        alt = "image";
                    }
                    context.AppendLiteral("[image: " + alt + "]");
                }
                else if (inline.Children.Count > 0)
                {
                    context.RenderChildren(inline.Children);
                }
                else if (!string.IsNullOrEmpty(inline.Url))
                {
                    context.AppendLiteral(inline.Url);
                }
                builder.Append(closers);
                if (clickable)
                {
                    builder.Append("</link>");
                }
            }
        }

        private sealed class LineBreakInlineRenderer : IMarkdownInlineRenderer<LineBreakInline>
        {
            public string Id => "inline:linebreak";

            public void Render(LineBreakInline inline, MarkdownInlineRenderContext context)
            {
                context.Append(inline.IsHard ? "\n" : " ");
            }
        }

        private sealed class HtmlInlineRenderer : IMarkdownInlineRenderer<HtmlInline>
        {
            public string Id => "inline:html";

            public void Render(HtmlInline inline, MarkdownInlineRenderContext context)
            {
                context.Append(MarkdownUi.ColorTag(context.Theme.Inline.htmlInlineColor));
                context.AppendLiteral(inline.Tag);
                context.Append("</color>");
            }
        }

        private sealed class MathInlineRenderer : IMarkdownInlineRenderer<MathInline>
        {
            public string Id => "inline:math";

            public void Render(MathInline inline, MarkdownInlineRenderContext context)
            {
                context.Append(MarkdownUi.ColorTag(context.Theme.Inline.mathInlineColor));
                context.AppendLiteral("$" + inline.Content + "$");
                context.Append("</color>");
            }
        }

        private sealed class TaskCheckboxInlineRenderer : IMarkdownInlineRenderer<TaskCheckboxInline>
        {
            public string Id => "inline:task-checkbox";

            public void Render(TaskCheckboxInline inline, MarkdownInlineRenderContext context)
            {
                context.AppendLiteral(inline.IsChecked ? "[x] " : "[ ] ");
            }
        }

        private sealed class CustomInlineRenderer : IMarkdownInlineRenderer<CustomInline>
        {
            public string Id => "inline:custom";

            public void Render(CustomInline inline, MarkdownInlineRenderContext context)
            {
                context.Append(MarkdownUi.ColorTag(context.Theme.Inline.htmlInlineColor));
                context.AppendLiteral(inline.RawSource);
                context.Append("</color>");
            }
        }
    }
}
