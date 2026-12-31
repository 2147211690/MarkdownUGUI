using MarkdownUGUI.Core.Model;
using UnityEngine;

namespace MarkdownUGUI.Rendering
{
    public static class DefaultRenderers
    {
        public static void Register(MarkdownRendererRegistry registry)
        {
            DefaultInlineRenderers.Register(registry);

            registry.Register<ParagraphBlock>(new TypedBlockRenderer<ParagraphBlock, ParagraphBlockView>("block:paragraph"));
            registry.Register<HeadingBlock>(new TypedBlockRenderer<HeadingBlock, HeadingBlockView>("block:heading"));
            registry.Register<QuoteBlock>(new TypedBlockRenderer<QuoteBlock, QuoteBlockView>("block:quote"));
            registry.Register<ListBlock>(new TypedBlockRenderer<ListBlock, ListBlockView>("block:list"));
            registry.Register<CodeBlock>(new TypedBlockRenderer<CodeBlock, CodeBlockView>("block:code"));
            registry.Register<TableBlock>(new TypedBlockRenderer<TableBlock, MarkdownTableView>("block:table"));
            registry.Register<ImageBlock>(new TypedBlockRenderer<ImageBlock, ImageBlockView>("block:image"));
            registry.Register<ImageGroupBlock>(new TypedBlockRenderer<ImageGroupBlock, ImageGroupBlockView>("block:image-group"));
            registry.Register<ThematicBreakBlock>(new TypedBlockRenderer<ThematicBreakBlock, RuleBlockView>("block:rule"));
            registry.Register<HtmlBlock>(new TypedBlockRenderer<HtmlBlock, HtmlBlockView>("block:html"));
            registry.Register<MathBlock>(new TypedBlockRenderer<MathBlock, MathBlockView>("block:math"));

            registry.SetFallbackBlock("block:fallback", (block, context, parent) => CreateView<FallbackBlockView>(parent));
        }

        internal static TView CreateView<TView>(RectTransform parent) where TView : MarkdownBlockView
        {
            var rect = MarkdownUi.CreateRect(typeof(TView).Name, parent);
            return rect.gameObject.AddComponent<TView>();
        }

        private sealed class TypedBlockRenderer<TBlock, TView> : IMarkdownBlockRenderer<TBlock>
            where TBlock : MarkdownBlock
            where TView : MarkdownBlockView
        {
            public TypedBlockRenderer(string id)
            {
                Id = id;
            }

            public string Id { get; }

            public MarkdownBlockView CreateView(TBlock block, MarkdownRenderContext context, RectTransform parent)
            {
                return CreateView<TView>(parent);
            }
        }
    }
}
