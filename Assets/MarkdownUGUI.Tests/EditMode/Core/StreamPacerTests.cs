using System;
using System.Text;
using MarkdownUGUI.Core.Pacing;
using NUnit.Framework;

namespace MarkdownUGUI.Tests.Core
{
    public class StreamPacerTests
    {
        private static TimeSpan Ms(double ms) => TimeSpan.FromMilliseconds(ms);

        private static string Drain(StreamPacer pacer, double fromMs, double toMs, double stepMs = 16)
        {
            var builder = new StringBuilder();
            for (var t = fromMs; t <= toMs; t += stepMs)
            {
                builder.Append(pacer.Tick(Ms(t)));
            }
            return builder.ToString();
        }

        [Test]
        public void BurstIsPacedAndEventuallyFullyRevealed()
        {
            var pacer = new StreamPacer();
            var text = new string('a', 100);
            pacer.Push(text, Ms(0));

            var first = pacer.Tick(Ms(16));
            Assert.Greater(first.Length, 0);
            Assert.Less(first.Length, 100);

            var rest = Drain(pacer, 32, 1000);
            Assert.AreEqual(text, first + rest);
            Assert.AreEqual(100, pacer.Revealed);
            Assert.AreEqual(0, pacer.Backlog);
        }

        [Test]
        public void LongGapReleasesEverythingOnNextTick()
        {
            var pacer = new StreamPacer();
            pacer.Push(new string('b', 80), Ms(0));
            var out1 = pacer.Tick(Ms(16));
            var out2 = pacer.Tick(Ms(2000));
            Assert.AreEqual(80, out1.Length + out2.Length);
        }

        [Test]
        public void MaxLagForcesUnpunctuatedPhraseOut()
        {
            var options = new StreamPacerOptions
            {
                Unit = RevealUnit.Phrase,
                MaxLag = TimeSpan.FromMilliseconds(100),
            };
            var pacer = new StreamPacer(options);
            pacer.Push("abcdefghij", Ms(0));

            var before = pacer.Tick(Ms(16));
            Assert.AreEqual(string.Empty, before);
            var released = pacer.Tick(Ms(100));
            Assert.AreEqual("abcdefghij", released);
        }

        [Test]
        public void FinishDrainsWithinMinAndMaxDrain()
        {
            var pacer = new StreamPacer();
            var text = new string('c', 100);
            pacer.Push(text, Ms(0));
            var first = pacer.Tick(Ms(16));
            pacer.Finish(Ms(16));

            var next = pacer.Tick(Ms(32));
            Assert.Greater(next.Length, 0);
            Assert.Less(first.Length + next.Length, 100);

            var rest = Drain(pacer, 48, 16 + 520 + 16);
            Assert.AreEqual(text, first + next + rest);
            Assert.IsTrue(pacer.IsDrained);
        }

        [Test]
        public void PushingAfterFinishThrows()
        {
            var pacer = new StreamPacer();
            pacer.Finish(Ms(0));
            Assert.Throws<InvalidOperationException>(() => pacer.Push("x", Ms(1)));
        }

        [Test]
        public void BypassThresholdRevealsLargeBurstAtOnce()
        {
            var options = new StreamPacerOptions { BypassThreshold = 4096 };
            var pacer = new StreamPacer(options);
            var text = new string('d', 5000);
            pacer.Push(text, Ms(0));
            Assert.AreEqual(text, pacer.Tick(Ms(16)));
        }

        [Test]
        public void FlushRevealsAllPending()
        {
            var pacer = new StreamPacer();
            pacer.Push("hello world", Ms(0));
            var first = pacer.Tick(Ms(16));
            var rest = pacer.Flush(Ms(16));
            Assert.AreEqual("hello world", first + rest);
            Assert.AreEqual(0, pacer.Backlog);
        }

        [Test]
        public void CharacterUnitNeverSplitsSurrogatePairs()
        {
            var pacer = new StreamPacer();
            var text = new string('\uD83D', 10); // placeholder replaced below
            var sb = new StringBuilder();
            for (var i = 0; i < 20; i++)
            {
                sb.Append("\U0001F600");
            }
            text = sb.ToString();
            pacer.Push(text, Ms(0));

            var output = new StringBuilder();
            for (var t = 16; t <= 1000; t += 16)
            {
                var part = pacer.Tick(Ms(t));
                if (part.Length > 0)
                {
                    Assert.IsFalse(char.IsHighSurrogate(part[part.Length - 1]), "chunk ends with lone high surrogate");
                    Assert.IsFalse(char.IsLowSurrogate(part[0]), "chunk starts with lone low surrogate");
                    output.Append(part);
                }
            }
            Assert.AreEqual(text, output.ToString());
        }

        [Test]
        public void WordUnitEndsChunksAtWordBoundaries()
        {
            var options = new StreamPacerOptions { Unit = RevealUnit.Word };
            var pacer = new StreamPacer(options);
            var text = "hello world foo bar";
            pacer.Push(text, Ms(0));
            var output = new StringBuilder();
            for (var t = 16; t <= 2000; t += 16)
            {
                var part = pacer.Tick(Ms(t));
                if (part.Length == 0)
                {
                    continue;
                }
                output.Append(part);
                if (output.Length < text.Length)
                {
                    var last = part[part.Length - 1];
                    Assert.IsTrue(char.IsWhiteSpace(last) || char.IsPunctuation(last),
                        "word chunk ended at '" + last + "' in [" + part + "]");
                }
            }
            Assert.AreEqual(text, output.ToString());
        }

        [Test]
        public void PhraseUnitEndsChunksAtPunctuation()
        {
            var options = new StreamPacerOptions { Unit = RevealUnit.Phrase };
            var pacer = new StreamPacer(options);
            var text = "Hello, world. More text";
            pacer.Push(text, Ms(0));
            var output = new StringBuilder();
            for (var t = 16; t <= 3000; t += 16)
            {
                var part = pacer.Tick(Ms(t));
                if (part.Length == 0)
                {
                    continue;
                }
                output.Append(part);
                if (output.Length < text.Length)
                {
                    var last = part[part.Length - 1];
                    Assert.IsTrue(last == ',' || last == '.' || last == ' ' || char.IsWhiteSpace(last),
                        "phrase chunk ended at '" + last + "' in [" + part + "]");
                }
            }
            Assert.AreEqual(text, output.ToString());
        }

        [Test]
        public void SkipCompletedBlocksReleasesThroughBlankLine()
        {
            var options = new StreamPacerOptions { SkipCompletedBlocks = true };
            var pacer = new StreamPacer(options);
            pacer.Push("para one\n\npara two tail", Ms(0));
            var first = pacer.Tick(Ms(16));
            Assert.IsTrue(first.StartsWith("para one\n\n", StringComparison.Ordinal));
            Assert.Less(first.Length, 23);
        }

        [Test]
        public void RevealHistorySupportsFadingTail()
        {
            var options = new StreamPacerOptions { BypassThreshold = 1 };
            var pacer = new StreamPacer(options);
            pacer.Push("hello", Ms(0));
            Assert.AreEqual("hello", pacer.Tick(Ms(0)));

            var fade = pacer.GetFadingTail(Ms(100), Ms(200));
            Assert.AreEqual(5, fade.Count);
            Assert.AreEqual(0.5, fade.OldestOpacity, 0.0001);
            Assert.AreEqual(0.5, fade.NewestOpacity, 0.0001);

            var done = pacer.GetFadingTail(Ms(300), Ms(200));
            Assert.AreEqual(0, done.Count);
        }
    }
}
