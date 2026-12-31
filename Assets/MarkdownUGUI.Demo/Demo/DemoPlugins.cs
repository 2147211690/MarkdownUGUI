using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Markdig;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Plugins;
using MarkdownUGUI.Rendering;
using MarkdownUGUI.Services;
using MarkdownUGUI.Theme;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MarkdownUGUI.Demo
{
    /// <summary>
    /// Demonstrates async element loading: demo:// URLs return a generated sprite after a short delay,
    /// everything else falls back to the default UnityWebRequest loader.
    /// </summary>
    public sealed class DemoDelayedSpriteLoader : IMarkdownAssetLoader
    {
        private readonly UnityWebRequestAssetLoader _fallback = new UnityWebRequestAssetLoader(15f);
        private readonly Dictionary<string, Sprite> _generated = new Dictionary<string, Sprite>();

        public Task<Sprite> LoadSpriteAsync(string url, CancellationToken cancellationToken)
        {
            if (url != null && url.StartsWith("demo://", StringComparison.OrdinalIgnoreCase))
            {
                var sprite = GetOrCreateDemoSprite(url);
                return Task.Run(async () =>
                {
                    await Task.Delay(900, cancellationToken).ConfigureAwait(false);
                    return sprite;
                }, cancellationToken);
            }
            return _fallback.LoadSpriteAsync(url, cancellationToken);
        }

        private Sprite GetOrCreateDemoSprite(string url)
        {
            if (_generated.TryGetValue(url, out var existing) && existing != null)
            {
                return existing;
            }
            const int width = 480;
            const int height = 240;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var u = x / (float)(width - 1);
                    var v = y / (float)(height - 1);
                    var color = Color.Lerp(new Color(0.23f, 0.51f, 0.96f), new Color(0.55f, 0.32f, 0.93f), u);
                    color = Color.Lerp(color, new Color(0.15f, 0.80f, 0.72f), v * 0.45f);
                    texture.SetPixel(x, y, color);
                }
            }
            texture.Apply(false, false);
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = "DemoAsyncImage";
            _generated[url] = sprite;
            return sprite;
        }
    }

    /// <summary>Example custom element theme module (inherits MarkdownElementTheme).</summary>
    [Serializable]
    public sealed class CalloutTheme : MarkdownElementTheme
    {
        public Color accentColor = new Color32(0x09, 0x69, 0xDA, 0xFF);
        public Color backgroundColor = new Color32(0xDD, 0xEE, 0xFF, 0xFF);
        public float barWidth = 4f;
        public float paddingLeft = 12f;
        public float paddingRight = 10f;
        public float paddingTop = 8f;
        public float paddingBottom = 8f;
        public float marginTop = 8f;
        public float marginBottom = 8f;
        public float innerSpacing = 4f;

        public override void ResetToDefaults()
        {
            accentColor = new Color32(0x09, 0x69, 0xDA, 0xFF);
            backgroundColor = new Color32(0xDD, 0xEE, 0xFF, 0xFF);
            barWidth = 4f;
            paddingLeft = 12f;
            paddingRight = 10f;
            paddingTop = 8f;
            paddingBottom = 8f;
            marginTop = 8f;
            marginBottom = 8f;
            innerSpacing = 4f;
        }
    }

    /// <summary>Custom block view rendered into the document for ::: note custom containers.</summary>
    public sealed class CalloutBlockView : MarkdownBlockView
    {
        private Image _background;
        private Image _bar;
        private RectTransform _contentRoot;
        private BlockViewCollection _collection;

        private void EnsureObjects()
        {
            if (_background != null)
            {
                return;
            }
            _background = MarkdownUi.CreateImage("CalloutBackground", transform, Color.gray);
            _bar = MarkdownUi.CreateImage("CalloutBar", transform, Color.gray);
            _contentRoot = MarkdownUi.CreateRect("CalloutContent", transform);
            _collection = new BlockViewCollection(_contentRoot, 0f);
        }

        private CalloutTheme GetTheme(MarkdownRenderContext context)
        {
            return context.Theme.Get<CalloutTheme>();
        }

        private void ApplyThemeToContent(MarkdownRenderContext context)
        {
            var theme = GetTheme(context);
            _background.color = theme.backgroundColor;
            _bar.color = theme.accentColor;
        }

        protected override void OnBind(MarkdownBlock node, MarkdownRenderContext context, bool isStreamingTail)
        {
            EnsureObjects();
            ApplyThemeToContent(context);
        }

        public override float Measure(float width, MarkdownRenderContext context)
        {
            EnsureObjects();
            var theme = GetTheme(context);
            var contentX = theme.barWidth + theme.paddingLeft;
            var contentWidth = Mathf.Max(0f, width - contentX - theme.paddingRight);
            var children = Node is CustomBlock custom ? custom.Children : Array.Empty<MarkdownBlock>();
            var childHeight = _collection.Apply(children, contentWidth, context, false);
            if (childHeight < 0f)
            {
                childHeight = 0f;
            }
            var boxHeight = theme.paddingTop + childHeight + theme.paddingBottom;
            MarkdownUi.PlaceTopLeft(_background.rectTransform, 0f, theme.marginTop, width, boxHeight);
            MarkdownUi.PlaceTopLeft(_bar.rectTransform, 0f, theme.marginTop, theme.barWidth, boxHeight);
            MarkdownUi.PlaceTopLeft(_contentRoot, contentX, theme.marginTop + theme.paddingTop, contentWidth, childHeight);
            return theme.marginTop + boxHeight + theme.marginBottom;
        }

        protected override void OnThemeChanged()
        {
            if (Node == null || Context == null)
            {
                return;
            }
            ApplyThemeToContent(Context);
            if (_collection != null)
            {
                _collection.ApplyTheme(Context);
            }
            RequestRelayout();
        }

        protected override void OnRecycled()
        {
            if (_collection != null)
            {
                _collection.Clear(Context);
            }
        }
    }

    /// <summary>
    /// Example plugin: adds Markdig custom container syntax (::: note ... :::), registers a keyed block renderer
    /// for "custom:note" and a custom theme module. No library code is modified.
    /// </summary>
    public sealed class CalloutPlugin : IMarkdownPlugin
    {
        public string Name => "Callout Sample";

        public void Configure(MarkdownPluginBuilder builder)
        {
            builder.ConfigurePipeline(pipeline => pipeline.UseCustomContainers());
            builder.RegisterKeyedBlock("custom:note", new CalloutRenderer());
            builder.Theme.Set(new CalloutTheme());
        }

        private sealed class CalloutRenderer : IMarkdownBlockRenderer<CustomBlock>
        {
            public string Id => "demo:callout-note";

            public MarkdownBlockView CreateView(CustomBlock block, MarkdownRenderContext context, RectTransform parent)
            {
                var rect = MarkdownUi.CreateRect("CalloutNote", parent);
                return rect.gameObject.AddComponent<CalloutBlockView>();
            }
        }
    }
}
