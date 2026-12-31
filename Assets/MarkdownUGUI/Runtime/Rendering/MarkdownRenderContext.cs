using System;
using MarkdownUGUI.Core.Parsing;
using MarkdownUGUI.Core.Streaming;
using MarkdownUGUI.Services;
using MarkdownUGUI.Theme;

namespace MarkdownUGUI.Rendering
{
    /// <summary>Dependency container passed to renderers and views. All services can be replaced.</summary>
    public sealed class MarkdownRenderContext
    {
        internal MarkdownRenderContext(MarkdownView view, MarkdownTheme theme, MarkdownRendererRegistry registry)
        {
            View = view;
            Theme = theme ?? MarkdownTheme.Default;
            Registry = registry ?? MarkdownRendererRegistry.CreateDefault();
            ViewPool = new MarkdownBlockViewPool();
            Assets = new UnityWebRequestAssetLoader();
            Links = new DefaultMarkdownLinkHandler();
            Clipboard = new DefaultMarkdownClipboard();
            Logger = new DefaultMarkdownLogger();
            TextMeasurer = new DefaultMarkdownTextMeasurer(view.transform);
        }

        public MarkdownView View { get; }
        public MarkdownTheme Theme { get; internal set; }
        public MarkdownRendererRegistry Registry { get; }
        public MarkdownBlockViewPool ViewPool { get; }
        public IMarkdownAssetLoader Assets { get; set; }
        public IMarkdownLinkHandler Links { get; set; }
        public IMarkdownClipboard Clipboard { get; set; }
        public IMarkdownSyntaxHighlighter Highlighter { get; set; }
        public IMarkdownTextMeasurer TextMeasurer { get; set; }
        public IMarkdownLogger Logger { get; set; }
        public MarkdownParserOptions ParserOptions => View != null ? View.ParserOptions : null;
        public MarkdownStreamOptions StreamOptions => View != null ? View.StreamOptions : null;

        public void HandleLink(MarkdownLinkTarget target)
        {
            if (target == null)
            {
                return;
            }
            var handler = Links;
            if (handler != null)
            {
                try
                {
                    handler.Handle(target, this);
                }
                catch (Exception ex)
                {
                    if (Logger != null)
                    {
                        Logger.LogError("Link handler failed: " + ex);
                    }
                }
            }
            if (View != null)
            {
                View.RaiseLinkClicked(target);
            }
        }
    }
}
