using System;
using Markdig;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Core.Parsing;
using MarkdownUGUI.Core.Streaming;
using MarkdownUGUI.Rendering;
using MarkdownUGUI.Services;
using MarkdownUGUI.Theme;

namespace MarkdownUGUI.Plugins
{
    /// <summary>Bundles parser extensions, renderers, services and theme tweaks behind one Configure call.</summary>
    public interface IMarkdownPlugin
    {
        string Name { get; }
        void Configure(MarkdownPluginBuilder builder);
    }

    public sealed class MarkdownPluginBuilder
    {
        private readonly MarkdownView _view;

        internal MarkdownPluginBuilder(MarkdownView view)
        {
            _view = view;
        }

        public MarkdownRendererRegistry Renderers => _view.Renderers;
        public MarkdownParserOptions ParserOptions => _view.ParserOptions;
        public MarkdownStreamOptions StreamOptions => _view.StreamOptions;
        public MarkdownTheme Theme => _view.Theme;
        public MarkdownRenderContext Context => _view.Context;

        public MarkdownPluginBuilder RegisterBlock<TBlock>(IMarkdownBlockRenderer<TBlock> renderer) where TBlock : MarkdownBlock
        {
            Renderers.Register(renderer);
            return this;
        }

        public MarkdownPluginBuilder ReplaceBlock<TBlock>(IMarkdownBlockRenderer<TBlock> renderer) where TBlock : MarkdownBlock
        {
            Renderers.Replace(renderer);
            return this;
        }

        public MarkdownPluginBuilder RegisterKeyedBlock<TBlock>(string elementKey, IMarkdownBlockRenderer<TBlock> renderer) where TBlock : MarkdownBlock
        {
            Renderers.RegisterKeyed(elementKey, renderer);
            return this;
        }

        public MarkdownPluginBuilder RegisterInline<TInline>(IMarkdownInlineRenderer<TInline> renderer) where TInline : MarkdownInline
        {
            Renderers.RegisterInline(renderer);
            return this;
        }

        public MarkdownPluginBuilder ReplaceInline<TInline>(IMarkdownInlineRenderer<TInline> renderer) where TInline : MarkdownInline
        {
            Renderers.ReplaceInline(renderer);
            return this;
        }

        public MarkdownPluginBuilder RegisterKeyedInline<TInline>(string elementKey, IMarkdownInlineRenderer<TInline> renderer) where TInline : MarkdownInline
        {
            Renderers.RegisterInlineKeyed(elementKey, renderer);
            return this;
        }

        public MarkdownPluginBuilder AddFenceRenderer(string language, IMarkdownBlockRenderer<CodeBlock> renderer, bool whileStreaming = false)
        {
            Renderers.RegisterFence(language, renderer, whileStreaming);
            return this;
        }

        public MarkdownPluginBuilder ConfigurePipeline(Action<MarkdownPipelineBuilder> configure)
        {
            if (configure != null)
            {
                var previous = ParserOptions.ConfigurePipeline;
                ParserOptions.ConfigurePipeline = previous == null
                    ? configure
                    : (Action<MarkdownPipelineBuilder>)Delegate.Combine(previous, configure);
            }
            return this;
        }

        public MarkdownPluginBuilder AddBlockMapper(IMarkdigBlockMapper mapper)
        {
            if (mapper != null)
            {
                ParserOptions.BlockMappers.Add(mapper);
            }
            return this;
        }

        public MarkdownPluginBuilder AddInlineMapper(IMarkdigInlineMapper mapper)
        {
            if (mapper != null)
            {
                ParserOptions.InlineMappers.Add(mapper);
            }
            return this;
        }

        public MarkdownPluginBuilder SetAssetLoader(IMarkdownAssetLoader loader)
        {
            Context.Assets = loader;
            return this;
        }

        public MarkdownPluginBuilder SetLinkHandler(IMarkdownLinkHandler handler)
        {
            Context.Links = handler;
            return this;
        }

        public MarkdownPluginBuilder SetClipboard(IMarkdownClipboard clipboard)
        {
            Context.Clipboard = clipboard;
            return this;
        }

        public MarkdownPluginBuilder SetHighlighter(IMarkdownSyntaxHighlighter highlighter)
        {
            Context.Highlighter = highlighter;
            return this;
        }

        public MarkdownPluginBuilder SetTextMeasurer(IMarkdownTextMeasurer measurer)
        {
            Context.TextMeasurer = measurer;
            return this;
        }

        public MarkdownPluginBuilder SetLogger(IMarkdownLogger logger)
        {
            Context.Logger = logger;
            return this;
        }
    }
}
