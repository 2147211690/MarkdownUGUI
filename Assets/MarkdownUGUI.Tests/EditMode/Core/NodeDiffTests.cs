using System.Collections.Generic;
using MarkdownUGUI.Core.Model;
using MarkdownUGUI.Core.Streaming;
using NUnit.Framework;

namespace MarkdownUGUI.Tests.Core
{
    public class NodeDiffTests
    {
        private static MarkdownBlock Block(long key, int fingerprint, string text = "x")
        {
            var node = new ParagraphBlock(new SourceSpan((int)key, text.Length), new MarkdownInline[]
            {
                new TextInline(new SourceSpan((int)key, text.Length), text),
            });
            node.StableKey = key;
            node.Fingerprint = fingerprint;
            return node;
        }

        private static List<MarkdownBlock> Apply(IReadOnlyList<MarkdownBlock> oldList, IReadOnlyList<DiffOp> ops)
        {
            var list = new List<MarkdownBlock>(oldList);
            foreach (var op in ops)
            {
                switch (op.Kind)
                {
                    case DiffKind.Insert:
                        list.Insert(op.Index, op.Block);
                        break;
                    case DiffKind.Update:
                        list[op.Index] = op.Block;
                        break;
                    case DiffKind.Remove:
                        list.RemoveAt(op.Index);
                        break;
                }
            }
            return list;
        }

        [Test]
        public void EqualListsProduceNoOperations()
        {
            var a = new[] { Block(0, 1), Block(10, 2) };
            var ops = MarkdownNodeDiff.Compute(a, a);
            Assert.AreEqual(0, ops.Count);
        }

        [Test]
        public void AppendsOnlyTailInserts()
        {
            var previous = new[] { Block(0, 1), Block(10, 2) };
            var next = new[] { previous[0], previous[1], Block(20, 3) };
            var ops = MarkdownNodeDiff.Compute(previous, next);
            Assert.AreEqual(1, ops.Count);
            Assert.AreEqual(DiffKind.Insert, ops[0].Kind);
            Assert.AreEqual(2, ops[0].Index);
            Assert.AreSame(next[2], ops[0].Block);
        }

        [Test]
        public void DetectsUpdateAtSameKeyWhenFingerprintChanges()
        {
            var oldBlock = Block(0, 1, "abc");
            var newBlock = Block(0, 2, "abcd");
            var ops = MarkdownNodeDiff.Compute(new[] { oldBlock }, new[] { newBlock });
            Assert.AreEqual(1, ops.Count);
            Assert.AreEqual(DiffKind.Update, ops[0].Kind);
            Assert.AreEqual(0, ops[0].Index);
            Assert.AreSame(newBlock, ops[0].Block);
        }

        [Test]
        public void HandlesMiddleReplaceWithSequentialIndices()
        {
            var a = Block(0, 1);
            var b = Block(10, 2);
            var c = Block(20, 3);
            var e = Block(30, 4);
            var prev = new[] { a, b, c };
            var next = new[] { a, e };
            var ops = MarkdownNodeDiff.Compute(prev, next);
            var result = Apply(prev, ops);
            Assert.AreEqual(2, result.Count);
            Assert.AreSame(a, result[0]);
            Assert.AreSame(e, result[1]);
            Assert.IsTrue(ops.Exists(o => o.Kind == DiffKind.Remove && o.Index == 1));
            Assert.IsTrue(ops.Exists(o => o.Kind == DiffKind.Insert && o.Index == 1));
        }

        [Test]
        public void HandlesRemovalOfHeadAndTail()
        {
            var a = Block(0, 1);
            var b = Block(10, 2);
            var c = Block(20, 3);
            var ops = MarkdownNodeDiff.Compute(new[] { a, b, c }, new[] { b });
            var result = Apply(new[] { a, b, c }, ops);
            Assert.AreEqual(1, result.Count);
            Assert.AreSame(b, result[0]);
        }

        [Test]
        public void HandlesBlockTypeReplacementAtSameKey()
        {
            var oldBlock = Block(0, 1);
            var newBlock = new HeadingBlock(new SourceSpan(0, 3), 1, new MarkdownInline[] { new TextInline(new SourceSpan(0, 3), "abc") });
            newBlock.StableKey = 0;
            newBlock.Fingerprint = 1; // same fingerprint on purpose; type differs
            var ops = MarkdownNodeDiff.Compute(new[] { oldBlock }, new[] { newBlock });
            Assert.AreEqual(1, ops.Count);
            Assert.AreEqual(DiffKind.Update, ops[0].Kind);
            Assert.AreSame(newBlock, ops[0].Block);
        }

        [Test]
        public void ApplyingOperationsAlwaysMatchesNext()
        {
            var shared = Block(0, 1);
            var prev = new[] { shared, Block(10, 2), Block(20, 3) };
            var next = new[] { shared, Block(5, 9), Block(20, 4), Block(30, 5) };
            var ops = MarkdownNodeDiff.Compute(prev, next);
            var result = Apply(prev, ops);
            Assert.AreEqual(next.Length, result.Count);
            for (var i = 0; i < next.Length; i++)
            {
                Assert.AreSame(next[i], result[i], "index " + i + " of " + result.Count);
            }
        }
    }
}
