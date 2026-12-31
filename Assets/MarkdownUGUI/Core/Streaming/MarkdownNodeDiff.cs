using System.Collections.Generic;
using MarkdownUGUI.Core.Model;

namespace MarkdownUGUI.Core.Streaming
{
    public enum DiffKind
    {
        Insert = 0,
        Update = 1,
        Remove = 2,
    }

    /// <summary>
    /// One diff operation. Index is the position in the list as it is being transformed:
    /// applying the operations in order to the old list yields the new list.
    /// </summary>
    public struct DiffOp
    {
        public DiffOp(DiffKind kind, int index, MarkdownBlock block)
        {
            Kind = kind;
            Index = index;
            Block = block;
        }

        public DiffKind Kind { get; }
        public int Index { get; }
        public MarkdownBlock Block { get; }
    }

    public static class MarkdownNodeDiff
    {
        /// <summary>Compute block-level operations from previous to next, aligned by StableKey.</summary>
        public static List<DiffOp> Compute(IReadOnlyList<MarkdownBlock> previous, IReadOnlyList<MarkdownBlock> next)
        {
            previous = previous ?? System.Array.Empty<MarkdownBlock>();
            next = next ?? System.Array.Empty<MarkdownBlock>();

            var ops = new List<DiffOp>(System.Math.Abs(previous.Count - next.Count) + 4);
            int i = 0, j = 0, k = 0;

            while (i < previous.Count && j < next.Count)
            {
                var oldBlock = previous[i];
                var newBlock = next[j];
                var oldKey = oldBlock != null ? oldBlock.StableKey : long.MinValue;
                var newKey = newBlock != null ? newBlock.StableKey : long.MinValue;

                if (oldKey == newKey)
                {
                    if (NeedsUpdate(oldBlock, newBlock))
                    {
                        ops.Add(new DiffOp(DiffKind.Update, k, newBlock));
                    }
                    i++;
                    j++;
                    k++;
                }
                else if (oldKey < newKey)
                {
                    ops.Add(new DiffOp(DiffKind.Remove, k, null));
                    i++;
                }
                else
                {
                    ops.Add(new DiffOp(DiffKind.Insert, k, newBlock));
                    j++;
                    k++;
                }
            }

            while (i < previous.Count)
            {
                ops.Add(new DiffOp(DiffKind.Remove, k, null));
                i++;
            }

            while (j < next.Count)
            {
                ops.Add(new DiffOp(DiffKind.Insert, k, next[j]));
                j++;
                k++;
            }

            return ops;
        }

        private static bool NeedsUpdate(MarkdownBlock oldBlock, MarkdownBlock newBlock)
        {
            if (ReferenceEquals(oldBlock, newBlock))
            {
                return false;
            }
            if (oldBlock == null || newBlock == null)
            {
                return true;
            }
            return oldBlock.GetType() != newBlock.GetType()
                || oldBlock.Fingerprint != newBlock.Fingerprint
                || !oldBlock.Span.Equals(newBlock.Span);
        }
    }
}
