using System.Linq;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Core.Parsing;
using MarkdownUGUI.Rendering;
using NUnit.Framework;

namespace MarkdownUGUI.Tests.Runtime
{
    public class InlineFlowTests
    {
        private static ParagraphBlock ParseParagraph(string markdown)
        {
            var parser = new MarkdigMarkdownParser();
            var snapshot = parser.Parse(markdown, markdown, 1, true);
            return snapshot.Blocks[0] as ParagraphBlock;
        }

        [Test]
        public void SplitsMixedParagraphIntoTextImageTextSegments()
        {
            var paragraph = ParseParagraph("before **bold** ![one](http://example.com/1.png) after");
            Assert.IsNotNull(paragraph);

            var segments = InlineFlowSegmenter.Split(paragraph.Inlines);
            Assert.AreEqual(3, segments.Count);
            Assert.IsFalse(segments[0].IsImage);
            Assert.IsTrue(segments[1].IsImage);
            Assert.IsFalse(segments[2].IsImage);
            Assert.AreEqual("one", segments[1].ImageAlt);
            Assert.AreEqual("http://example.com/1.png", segments[1].ImageUrl);
        }

        [Test]
        public void SplitsImageNestedInsideEmphasisAndKeepsOuterStyleOnTextSegments()
        {
            var paragraph = ParseParagraph("**a ![img](http://example.com/i) b**");
            Assert.IsNotNull(paragraph);

            var segments = InlineFlowSegmenter.Split(paragraph.Inlines);
            Assert.AreEqual(3, segments.Count);
            Assert.AreEqual("img", segments[1].ImageAlt);
            Assert.IsTrue(segments[0].Inlines[0] is EmphasisInline first && first.Kind == EmphasisKind.Bold);
            Assert.IsTrue(segments[2].Inlines[0] is EmphasisInline last && last.Kind == EmphasisKind.Bold);
        }

        [Test]
        public void SplitsImageInsideLinkAndKeepsTextLinkWrapping()
        {
            var paragraph = ParseParagraph("[before ![pic](http://example.com/p) after](http://example.com/target)");
            Assert.IsNotNull(paragraph);

            var segments = InlineFlowSegmenter.Split(paragraph.Inlines);
            Assert.IsTrue(segments.Any(s => s.IsImage && s.ImageUrl == "http://example.com/p"));
            var textSegments = segments.Where(s => !s.IsImage).ToList();
            Assert.AreEqual(2, textSegments.Count);
            Assert.IsTrue(textSegments.All(s => s.Inlines.All(i => i is LinkInline link && !link.IsImage)));
        }
    }
}
