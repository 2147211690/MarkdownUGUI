using System;
using System.Collections.Generic;

namespace MarkdownUGUI.Core.Model
{
    /// <summary>Immutable document snapshot produced on the background parse worker.</summary>
    public sealed class MarkdownDocumentSnapshot
    {
        public static readonly MarkdownDocumentSnapshot Empty = new MarkdownDocumentSnapshot(
            0, true, string.Empty, string.Empty, Array.Empty<MarkdownBlock>(), 0);

        public MarkdownDocumentSnapshot(
            long version,
            bool isComplete,
            string source,
            string originalSource,
            IReadOnlyList<MarkdownBlock> blocks,
            int frozenCount)
        {
            Version = version;
            IsComplete = isComplete;
            Source = source ?? string.Empty;
            OriginalSource = originalSource ?? string.Empty;
            Blocks = blocks ?? Array.Empty<MarkdownBlock>();
            FrozenCount = frozenCount;
        }

        /// <summary>The source version this snapshot was parsed from.</summary>
        public long Version { get; }

        /// <summary>True when the stream finished; tail healing is not applied to a complete document.</summary>
        public bool IsComplete { get; }

        /// <summary>Text actually parsed (tail-healed while streaming).</summary>
        public string Source { get; }

        /// <summary>Original text submitted by the caller.</summary>
        public string OriginalSource { get; }

        public IReadOnlyList<MarkdownBlock> Blocks { get; }

        /// <summary>Number of leading blocks shared by reference with the previous snapshot.</summary>
        public int FrozenCount { get; }

        public bool SharesFrozenWith(MarkdownDocumentSnapshot other)
        {
            return other != null && frozenCountOwner == other;
        }

        // Set by the parser when this snapshot reused a prefix from a previous snapshot.
        internal MarkdownDocumentSnapshot frozenCountOwner;
    }
}
