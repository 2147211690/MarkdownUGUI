using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Core.Parsing;
using MarkdownUGUI.Core.Streaming;
using NUnit.Framework;

namespace MarkdownUGUI.Tests.Core
{
    public class StreamDocumentTests
    {
        private static void WaitForIdle(MarkdownStreamDocument document)
        {
            var task = document.WhenIdle();
            Assert.IsTrue(task.Wait(5000), "Worker did not become idle");
        }

        [Test]
        public void StreamingSnapshotIsTailHealed()
        {
            var doc = new MarkdownStreamDocument();
            doc.Append("**bold");
            WaitForIdle(doc);

            var snapshot = doc.Latest;
            Assert.AreEqual(doc.Version, snapshot.Version);
            Assert.IsFalse(snapshot.IsComplete);
            Assert.AreEqual("**bold**", snapshot.Source);
            Assert.AreEqual("**bold", snapshot.OriginalSource);
            var paragraph = snapshot.Blocks[0] as ParagraphBlock;
            Assert.IsNotNull(paragraph);
            Assert.IsTrue(paragraph.Inlines[0] is EmphasisInline);
        }

        [Test]
        public void CompleteProducesFinalSnapshotWithoutHealing()
        {
            var doc = new MarkdownStreamDocument();
            doc.Append("**bold");
            WaitForIdle(doc);
            doc.Complete();
            WaitForIdle(doc);

            var snapshot = doc.Latest;
            Assert.IsTrue(snapshot.IsComplete);
            Assert.AreEqual("**bold", snapshot.Source);
            Assert.AreEqual("**bold", snapshot.OriginalSource);
            var paragraph = snapshot.Blocks[0] as ParagraphBlock;
            Assert.IsNotNull(paragraph);
            Assert.IsInstanceOf<TextInline>(paragraph.Inlines[0]);
        }

        [Test]
        public void ManyConcurrentAppendsArePreserved()
        {
            var doc = new MarkdownStreamDocument();
            var expected = new StringBuilder();
            for (var i = 0; i < 100; i++)
            {
                var part = "part" + i + " ";
                expected.Append(part);
                doc.Append(part);
            }
            WaitForIdle(doc);
            Assert.AreEqual(doc.Version, doc.Latest.Version);
            Assert.AreEqual(expected.ToString(), doc.Latest.OriginalSource);
        }

        [Test]
        public void LoadAndResetSemantics()
        {
            var doc = new MarkdownStreamDocument();
            doc.Load("# Title");
            WaitForIdle(doc);
            Assert.IsTrue(doc.Latest.IsComplete);
            Assert.IsTrue(doc.Latest.Blocks[0] is HeadingBlock);

            doc.Reset("next");
            WaitForIdle(doc);
            Assert.IsFalse(doc.Latest.IsComplete);
            Assert.AreEqual("next", doc.Latest.OriginalSource);

            doc.Complete();
            WaitForIdle(doc);
            Assert.Throws<InvalidOperationException>(() => doc.Append("boom"));

            doc.Reset();
            doc.Append("again");
            WaitForIdle(doc);
            Assert.AreEqual("again", doc.Latest.OriginalSource);
        }

        [Test]
        public void LoadNowParsesSynchronously()
        {
            var doc = new MarkdownStreamDocument();
            doc.LoadNow("# Sync");
            Assert.IsTrue(doc.Latest.IsComplete);
            Assert.AreEqual(doc.Version, doc.Latest.Version);
            Assert.IsTrue(doc.Latest.Blocks[0] is HeadingBlock);
        }

        private sealed class ToggleParser : IMarkdownParser
        {
            private readonly MarkdigMarkdownParser _inner = new MarkdigMarkdownParser();
            public bool Throw;
            public int Calls;

            public MarkdownDocumentSnapshot Parse(string source, string originalSource, long version, bool isComplete, MarkdownDocumentSnapshot previous = null)
            {
                Calls++;
                if (Throw)
                {
                    throw new InvalidOperationException("boom");
                }
                return _inner.Parse(source, originalSource, version, isComplete, previous);
            }
        }

        [Test]
        public void ParseFailureKeepsPreviousSnapshotAndReportsError()
        {
            var parser = new ToggleParser();
            var errors = new List<Exception>();
            var doc = new MarkdownStreamDocument(null, null, parser, errors.Add);

            doc.Append("hello");
            WaitForIdle(doc);
            var good = doc.Latest;
            Assert.AreEqual(1, good.Version);

            parser.Throw = true;
            var badVersion = doc.Version + 1;
            doc.Append(" more");
            Assert.Greater(doc.Version, good.Version);
            WaitForIdle(doc);

            Assert.AreSame(good, doc.Latest);
            Assert.AreEqual(1, errors.Count);
            Assert.IsTrue(errors[0] is InvalidOperationException);

            parser.Throw = false;
            doc.Append(" again");
            WaitForIdle(doc);
            Assert.AreEqual(doc.Version, doc.Latest.Version);
            Assert.AreEqual("hello more again", doc.Latest.OriginalSource);
        }

        [Test]
        public void SnapshotReadyEventFires()
        {
            var doc = new MarkdownStreamDocument();
            var count = 0;
            doc.SnapshotReady += _ => Interlocked.Increment(ref count);
            doc.Append("hi");
            WaitForIdle(doc);
            Assert.GreaterOrEqual(count, 1);
            Assert.AreEqual(2, doc.Length);
            Assert.AreEqual("h", doc.GetText(0, 1));
        }
    }
}
