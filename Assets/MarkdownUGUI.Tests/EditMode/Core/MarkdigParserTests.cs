using System.Linq;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Core.Parsing;
using NUnit.Framework;

namespace MarkdownUGUI.Tests.Core
{
    public class MarkdigParserTests
    {
        private static MarkdownDocumentSnapshot Parse(string markdown, bool complete = true)
        {
            var parser = new MarkdigMarkdownParser();
            return parser.Parse(markdown, markdown, 1, complete);
        }

        [Test]
        public void ParsesHeadingsParagraphsAndEmphasis()
        {
            var snapshot = Parse("# Title\n\nHello **bold** *italic* ~~strike~~ `code` [link](http://example.com \"t\")");
            Assert.AreEqual(2, snapshot.Blocks.Count);

            var heading = snapshot.Blocks[0] as HeadingBlock;
            Assert.IsNotNull(heading);
            Assert.AreEqual(1, heading.Level);
            Assert.AreEqual("Title", MarkdownParseContext.FlattenPlainText(heading.Inlines));

            var paragraph = snapshot.Blocks[1] as ParagraphBlock;
            Assert.IsNotNull(paragraph);
            Assert.IsTrue(paragraph.Inlines.Any(i => i is EmphasisInline e && e.Kind == EmphasisKind.Bold));
            Assert.IsTrue(paragraph.Inlines.Any(i => i is EmphasisInline e && e.Kind == EmphasisKind.Italic));
            Assert.IsTrue(paragraph.Inlines.Any(i => i is EmphasisInline e && e.Kind == EmphasisKind.Strikethrough));
            Assert.IsTrue(paragraph.Inlines.Any(i => i is CodeInline c && c.Code == "code"));
            var link = paragraph.Inlines.OfType<LinkInline>().Single();
            Assert.AreEqual("http://example.com", link.Url);
            Assert.AreEqual("t", link.Title);
            Assert.AreEqual("link", MarkdownParseContext.FlattenPlainText(link.Children));
        }

        [Test]
        public void ParsesFencedCodeBlockAndDetectsOpenFence()
        {
            var closed = Parse("```csharp\nvar x = 1;\nvar y = 2;\n```");
            var code = closed.Blocks[0] as CodeBlock;
            Assert.IsNotNull(code);
            Assert.AreEqual("csharp", code.Language);
            Assert.AreEqual("var x = 1;\nvar y = 2;", code.Code);
            Assert.IsTrue(code.IsFenced);
            Assert.IsFalse(code.IsOpen);

            var open = Parse("```csharp\nvar x = 1;", complete: false);
            var openCode = open.Blocks[0] as CodeBlock;
            Assert.IsNotNull(openCode);
            Assert.AreEqual("csharp", openCode.Language);
            Assert.IsTrue(openCode.IsOpen);
        }

        [Test]
        public void ParsesListsNestedAndTaskItems()
        {
            var snapshot = Parse("- [x] done\n- plain\n  1. nested\n\n1. one\n2. two");
            Assert.AreEqual(2, snapshot.Blocks.Count);

            var unordered = snapshot.Blocks[0] as ListBlock;
            Assert.IsNotNull(unordered);
            Assert.IsFalse(unordered.IsOrdered);
            Assert.AreEqual(2, unordered.Items.Count);
            Assert.IsTrue(unordered.Items[0].IsTask);
            Assert.IsTrue(unordered.Items[0].IsChecked);
            Assert.AreEqual("done", MarkdownParseContext.FlattenPlainText(((ParagraphBlock)unordered.Items[0].Children[0]).Inlines));
            Assert.IsTrue(unordered.Items[1].Children.Any(b => b is ListBlock nested && nested.IsOrdered && nested.Start == 1));

            var ordered = snapshot.Blocks[1] as ListBlock;
            Assert.IsNotNull(ordered);
            Assert.IsTrue(ordered.IsOrdered);
            Assert.AreEqual(1, ordered.Start);
            Assert.AreEqual(2, ordered.Items.Count);
        }

        [Test]
        public void ParsesQuoteAndThematicBreak()
        {
            var snapshot = Parse("> quoted **text**\n\n---");
            Assert.AreEqual(2, snapshot.Blocks.Count);
            var quote = snapshot.Blocks[0] as QuoteBlock;
            Assert.IsNotNull(quote);
            Assert.AreEqual(1, quote.Children.Count);
            Assert.IsTrue(quote.Children[0] is ParagraphBlock);
            Assert.IsTrue(snapshot.Blocks[1] is ThematicBreakBlock);
        }

        [Test]
        public void ParsesTableWithAlignmentAndRichCells()
        {
            var snapshot = Parse("| A | B | C |\n|:---|:---:|---:|\n| 1 | **2** | `3` |\n| 4 | 5 | 6 |");
            Assert.AreEqual(1, snapshot.Blocks.Count);
            var table = snapshot.Blocks[0] as TableBlock;
            Assert.IsNotNull(table);
            Assert.AreEqual(3, table.ColumnCount);
            Assert.AreEqual(TableAlignment.Left, table.Columns[0].Alignment);
            Assert.AreEqual(TableAlignment.Center, table.Columns[1].Alignment);
            Assert.AreEqual(TableAlignment.Right, table.Columns[2].Alignment);
            Assert.AreEqual(3, table.RowCount);
            Assert.IsTrue(table.Rows[0].IsHeader);
            Assert.IsFalse(table.Rows[1].IsHeader);
            Assert.AreEqual("A", MarkdownParseContext.FlattenPlainText(table.Rows[0].Cells[0].Inlines));
            Assert.AreEqual("2", MarkdownParseContext.FlattenPlainText(table.Rows[1].Cells[1].Inlines));
            Assert.IsTrue(table.Rows[1].Cells[1].Inlines.Any(i => i is EmphasisInline e && e.Kind == EmphasisKind.Bold));
            Assert.IsTrue(table.Rows[1].Cells[2].Inlines.Any(i => i is CodeInline c && c.Code == "3"));
        }

        [Test]
        public void PromotesStandaloneImageToImageBlockAndKeepsInlineImageInParagraph()
        {
            var standalone = Parse("![alt text](http://example.com/a.png \"title\")");
            Assert.AreEqual(1, standalone.Blocks.Count);
            var image = standalone.Blocks[0] as ImageBlock;
            Assert.IsNotNull(image);
            Assert.AreEqual("http://example.com/a.png", image.Url);
            Assert.AreEqual("alt text", image.Alt);
            Assert.AreEqual("title", image.Title);

            var inline = Parse("before ![alt](http://example.com/a.png) after");
            Assert.IsTrue(inline.Blocks[0] is ParagraphBlock);
            var paragraph = (ParagraphBlock)inline.Blocks[0];
            Assert.IsTrue(paragraph.Inlines.OfType<LinkInline>().Any(l => l.IsImage));
        }

        [Test]
        public void GroupsConsecutiveImageLinesIntoImageGroup()
        {
            var text = "![one](http://example.com/1)\n![two](http://example.com/2)\n![three](http://example.com/3)";
            var snapshot = Parse(text);
            Assert.AreEqual(1, snapshot.Blocks.Count);
            var group = snapshot.Blocks[0] as ImageGroupBlock;
            Assert.IsNotNull(group);
            Assert.AreEqual(3, group.Images.Count);
            Assert.AreEqual("one", group.Images[0].Alt);
            Assert.AreEqual("http://example.com/1", group.Images[0].Url);
            Assert.AreEqual("two", group.Images[1].Alt);
            Assert.AreEqual("three", group.Images[2].Alt);
            Assert.AreNotEqual(group.Images[0].StableKey, group.Images[1].StableKey);
            Assert.AreNotEqual(group.Images[1].StableKey, group.Images[2].StableKey);
            Assert.AreNotEqual(0, group.Fingerprint);
        }

        [Test]
        public void ParsesHtmlAndUnknownCustomBlocksSafely()
        {
            var snapshot = Parse("<div>raw</div>\n\nNext paragraph");
            Assert.AreEqual(2, snapshot.Blocks.Count);
            Assert.IsTrue(snapshot.Blocks[0] is HtmlBlock);
            Assert.IsTrue(snapshot.Blocks[1] is ParagraphBlock);
        }

        [Test]
        public void ParsesMathBlockAndMathInline()
        {
            var snapshot = Parse("$$\nx=1\n$$\n\nInline $a+b$ math");
            var math = snapshot.Blocks[0] as MathBlock;
            Assert.IsNotNull(math);
            Assert.AreEqual("x=1", math.Content);
            var paragraph = snapshot.Blocks[1] as ParagraphBlock;
            Assert.IsNotNull(paragraph);
            var inlineMath = paragraph.Inlines.OfType<MathInline>().Single();
            Assert.AreEqual("a+b", inlineMath.Content);
        }

        [Test]
        public void StableKeysAndFingerprintsChangeWhenContentChanges()
        {
            var first = Parse("Hello");
            var second = Parse("Hello world");
            Assert.AreEqual(1, first.Blocks.Count);
            Assert.AreEqual(1, second.Blocks.Count);
            Assert.AreEqual(first.Blocks[0].StableKey, second.Blocks[0].StableKey);
            Assert.AreNotEqual(first.Blocks[0].Fingerprint, second.Blocks[0].Fingerprint);
        }

        [Test]
        public void ReusesComplexPrefixBlocksAndSkipsMapping()
        {
            var parser = new MarkdigMarkdownParser();
            var text1 = "# Title\n\n| A | B |\n|---|---|\n| 1 | 2 |\n\n```csharp\nvar x = 1;\n```\n\nTail";
            var first = parser.Parse(text1, text1, 1, false);
            Assert.AreEqual(4, first.Blocks.Count);
            var text2 = text1 + " changed";
            var second = parser.Parse(text2, text2, 2, false, first);
            Assert.AreEqual(3, second.FrozenCount);
            Assert.AreSame(first.Blocks[0], second.Blocks[0]);
            Assert.AreSame(first.Blocks[1], second.Blocks[1]);
            Assert.AreSame(first.Blocks[2], second.Blocks[2]);
            Assert.AreNotSame(first.Blocks[3], second.Blocks[3]);
        }

        [Test]
        public void UnclosedFencedCodeBlockIsNeverFrozenByPrefixReuse()
        {
            var parser = new MarkdigMarkdownParser();
            var text1 = "Before\n\n```csharp\nvar a";
            var first = parser.Parse(text1, text1, 1, false);
            var text2 = text1 + " = 1;";
            var second = parser.Parse(text2, text2, 2, false, first);

            Assert.AreSame(first.Blocks[0], second.Blocks[0], "leading paragraph may be reused");
            Assert.AreNotSame(first.Blocks[1], second.Blocks[1], "open code block must be remapped");
            var code = (CodeBlock)second.Blocks[1];
            Assert.IsTrue(code.IsOpen);
            Assert.AreEqual("var a = 1;", code.Code);

            var text3 = text2 + "\n```";
            var third = parser.Parse(text3, text3, 3, false, second);
            Assert.AreNotSame(second.Blocks[1], third.Blocks[1]);
            var closed = (CodeBlock)third.Blocks[1];
            Assert.IsFalse(closed.IsOpen);
            Assert.AreEqual("var a = 1;", closed.Code);
        }

        [Test]
        public void ReferenceDefinitionsDoNotLeakStalePrefix()
        {
            var parser = new MarkdigMarkdownParser();
            var text1 = "[foo]\n\nSecond paragraph";
            var first = parser.Parse(text1, text1, 1, false);
            var firstParagraph = (ParagraphBlock)first.Blocks[0];
            Assert.IsFalse(firstParagraph.Inlines.Any(i => i is LinkInline));

            var text2 = text1 + "\n\n[foo]: https://example.com";
            var second = parser.Parse(text2, text2, 2, false, first);
            var paragraph = (ParagraphBlock)second.Blocks[0];
            Assert.IsFalse(ReferenceEquals(first.Blocks[0], second.Blocks[0]));
            Assert.IsTrue(paragraph.Inlines.Any(i => i is LinkInline l && l.Url == "https://example.com"));
        }

        [Test]
        public void ReusesFrozenPrefixFromPreviousSnapshot()
        {
            var parser = new MarkdigMarkdownParser();
            var first = parser.Parse("# A\n\nOne", "# A\n\nOne", 1, false);
            var second = parser.Parse("# A\n\nOne\n\nTwo", "# A\n\nOne\n\nTwo", 2, false, first);
            Assert.AreEqual(2, second.FrozenCount);
            Assert.AreSame(first.Blocks[0], second.Blocks[0]);
            Assert.AreSame(first.Blocks[1], second.Blocks[1]);
            Assert.AreEqual(3, second.Blocks.Count);
            Assert.IsTrue(second.SharesFrozenWith(first));
        }
    }
}
