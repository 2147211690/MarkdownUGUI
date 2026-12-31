using MarkdownUGUI.Core.Healing;
using NUnit.Framework;

namespace MarkdownUGUI.Tests.Core
{
    public class TailHealerTests
    {
        private static string Heal(string text, StreamHealOptions options = null)
        {
            return new StreamTailHealer(options).Complete(text);
        }

        private static void AssertHeals(string input, string expected, StreamHealOptions options = null)
        {
            var healer = new StreamTailHealer(options);
            var once = healer.Complete(input);
            Assert.AreEqual(expected, once);
            Assert.AreEqual(expected, healer.Complete(once), "Healing must be idempotent");
        }

        [Test]
        public void ClosesIncompleteEmphasis()
        {
            AssertHeals("**bold", "**bold**");
            AssertHeals("*italic", "*italic*");
            AssertHeals("__bold", "__bold__");
            AssertHeals("_italic", "_italic_");
            AssertHeals("***both", "***both***");
            AssertHeals("~~strike", "~~strike~~");
        }

        [Test]
        public void DoesNotTouchCompletedEmphasisOrEscapedMarkers()
        {
            AssertHeals("**bold** text", "**bold** text");
            AssertHeals("\\*literal", "\\*literal");
            AssertHeals("2 * 3 = 6", "2 * 3 = 6");
        }

        [Test]
        public void ClosesNestedEmphasisInReverseOrder()
        {
            AssertHeals("**bold *inner", "**bold *inner***");
        }

        [Test]
        public void CompletesPartialClosingRun()
        {
            AssertHeals("**bold*", "**bold**");
        }

        [Test]
        public void ClosesIncompleteInlineCode()
        {
            AssertHeals("`code", "`code`");
            AssertHeals("use ``a`b", "use ``a`b``");
            AssertHeals("`code` done", "`code` done");
        }

        [Test]
        public void CompletesIncompleteLinksAndImages()
        {
            AssertHeals("[text](http://example.com", "[text](" + StreamTailHealer.IncompleteLinkUrl + ")");
            AssertHeals("[text](http://ex", "[text](" + StreamTailHealer.IncompleteLinkUrl + ")");
            AssertHeals("![alt](http://ex", "![alt](" + StreamTailHealer.IncompleteImageUrl + ")");
            AssertHeals("see [text", "see [text](" + StreamTailHealer.IncompleteLinkUrl + ")");
            AssertHeals("see ![alt", "see ![alt](" + StreamTailHealer.IncompleteImageUrl + ")");
            AssertHeals("[done](http://example.com)", "[done](http://example.com)");
        }

        [Test]
        public void LinkModeTextOnlyDropsLinkSyntax()
        {
            var options = new StreamHealOptions { LinkMode = LinkMode.TextOnly };
            AssertHeals("see [text](http://ex", "see text", options);
            AssertHeals("see [text", "see text", options);
        }

        [Test]
        public void RemovesIncompleteHtmlTag()
        {
            AssertHeals("hello <div class=\"", "hello");
            AssertHeals("hello <custom", "hello");
            AssertHeals("a < b", "a < b");
            AssertHeals("<b>ok</b>", "<b>ok</b>");
        }

        [Test]
        public void SkipsHealingInsideOpenCodeFence()
        {
            var input = "```csharp\nvar x = **not bold";
            AssertHeals(input, input);
            var closed = "```csharp\nvar x = **still code\n```\n**bold";
            AssertHeals(closed, closed + "**");
        }

        [Test]
        public void StripsSingleTrailingSpaceButKeepsHardBreak()
        {
            AssertHeals("hello ", "hello");
            AssertHeals("hello  ", "hello  ");
        }

        [Test]
        public void OptionsDisableIndividualHandlers()
        {
            var options = new StreamHealOptions { Bold = false, Italic = false, BoldItalic = false };
            AssertHeals("**bold", "**bold", options);
            var noCode = new StreamHealOptions { InlineCode = false };
            AssertHeals("`code", "`code", noCode);
        }

        [Test]
        public void CustomHandlersRespectPriority()
        {
            var options = new StreamHealOptions();
            options.CustomHandlers.Add(new StreamHealHandler("a", s => s + "A", 2));
            options.CustomHandlers.Add(new StreamHealHandler("b", s => s + "B", 1));
            Assert.AreEqual("xBA", new StreamTailHealer(options).Complete("x"));
        }

        [Test]
        public void HealsBlockMath()
        {
            AssertHeals("$$\nx = 1", "$$\nx = 1$$");
            AssertHeals("$$\nx = 1\n$$", "$$\nx = 1\n$$");
        }

        [Test]
        public void InlineMathIsOptIn()
        {
            AssertHeals("$a+b", "$a+b");
            var options = new StreamHealOptions { InlineMath = true };
            AssertHeals("$a+b", "$a+b$", options);
        }
    }
}
