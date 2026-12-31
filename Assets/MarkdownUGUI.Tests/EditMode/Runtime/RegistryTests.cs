using Markdig;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Core.Parsing;
using MarkdownUGUI.Rendering;
using NUnit.Framework;
using UnityEngine;

namespace MarkdownUGUI.Tests.Runtime
{
    public class RegistryTests
    {
        private sealed class DummyParagraphRenderer : IMarkdownBlockRenderer<ParagraphBlock>
        {
            public string Id => "dummy:paragraph";
            public MarkdownBlockView CreateView(ParagraphBlock block, MarkdownRenderContext context, RectTransform parent) { return null; }
        }

        private static MarkdownDocumentSnapshot Parse(string markdown)
        {
            var parser = new MarkdigMarkdownParser();
            return parser.Parse(markdown, markdown, 1, true);
        }

        [Test]
        public void DefaultRegistryResolvesBuiltInRenderers()
        {
            var registry = MarkdownRendererRegistry.CreateDefault();
            var snapshot = Parse("# Heading\n\nParagraph\n\n```js\nvar a = 1;\n```\n\n| A | B |\n|---|---|\n| 1 | 2 |");
            Assert.AreEqual("block:heading", registry.GetRendererId(snapshot.Blocks[0]));
            Assert.AreEqual("block:paragraph", registry.GetRendererId(snapshot.Blocks[1]));
            Assert.AreEqual("block:code", registry.GetRendererId(snapshot.Blocks[2]));
            Assert.AreEqual("block:table", registry.GetRendererId(snapshot.Blocks[3]));
        }

        [Test]
        public void ReplaceOverridesTypeRenderer()
        {
            var registry = MarkdownRendererRegistry.CreateDefault();
            var paragraph = Parse("Paragraph").Blocks[0];
            Assert.AreEqual("block:paragraph", registry.GetRendererId(paragraph));
            registry.Replace<ParagraphBlock>(new DummyParagraphRenderer());
            Assert.AreEqual("dummy:paragraph", registry.GetRendererId(paragraph));
        }

        [Test]
        public void KeyedRegistrationOverridesByElementKey()
        {
            var registry = MarkdownRendererRegistry.CreateDefault();
            var paragraph = Parse("Paragraph").Blocks[0];
            registry.RegisterKeyed<ParagraphBlock>("paragraph", new DummyParagraphRenderer());
            Assert.AreEqual("dummy:paragraph", registry.GetRendererId(paragraph));
            registry.UnregisterKeyed("paragraph");
            Assert.AreEqual("block:paragraph", registry.GetRendererId(paragraph));
        }

        [Test]
        public void FenceRendererOverridesClosedCodeOnlyUnlessWhileStreaming()
        {
            var registry = MarkdownRendererRegistry.CreateDefault();
            var closed = (CodeBlock)Parse("```js\nx\n```").Blocks[0];
            var open = (CodeBlock)Parse("```js\nx").Blocks[0];
            Assert.IsTrue(closed.IsOpen == false);
            Assert.IsTrue(open.IsOpen);

            registry.RegisterFence("js", "fence:js", (code, context, parent) => null, false);
            Assert.AreEqual("fence:js", registry.GetRendererId(closed));
            Assert.AreEqual("block:code", registry.GetRendererId(open));

            registry.RegisterFence("js", "fence:js-stream", (code, context, parent) => null, true);
            Assert.AreEqual("fence:js-stream", registry.GetRendererId(closed));
            Assert.AreEqual("fence:js-stream", registry.GetRendererId(open));
        }

        [Test]
        public void UnknownKeyedCustomBlockUsesRegisteredKey()
        {
            var registry = MarkdownRendererRegistry.CreateDefault();
            MarkdownParserOptions options = new MarkdownParserOptions();
            options.ConfigurePipeline = pipeline => pipeline.UseCustomContainers();
            var parser = new MarkdigMarkdownParser(options);
            var snapshot = parser.Parse(":::note\nHello\n:::", ":::note\nHello\n:::", 1, true);
            Assert.AreEqual(1, snapshot.Blocks.Count);
            var custom = snapshot.Blocks[0] as CustomBlock;
            Assert.IsNotNull(custom);
            Assert.AreEqual("custom:note", custom.ElementKey);
            Assert.AreEqual("block:fallback", registry.GetRendererId(custom));

            registry.RegisterKeyed("custom:note", "custom:callout", (block, context, parent) => null);
            Assert.AreEqual("custom:callout", registry.GetRendererId(custom));
        }
    }
}
