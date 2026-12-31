using System;
using System.Collections.Generic;
using Markdig;
using Markdig.Syntax;
using MarkdownUGUI.Core.Model;

namespace MarkdownUGUI.Core.Parsing
{
    /// <summary>
    /// Markdig based parser. One instance belongs to one background worker and is not thread-safe.
    /// </summary>
    public sealed class MarkdigMarkdownParser : IMarkdownParser
    {
        private readonly MarkdownParserOptions _options;
        private readonly MarkdownPipeline _pipeline;
        private readonly bool _allowPrefixMappingReuse;

        public MarkdigMarkdownParser(MarkdownParserOptions options = null)
        {
            _options = options ?? MarkdownParserOptions.CreateDefault();
            _pipeline = _options.CreatePipelineBuilder().Build();
            // Custom pipelines/mappers may introduce forward references or cross-block semantics; only enable
            // prefix mapping reuse for the built-in extension set (where later text cannot change earlier blocks,
            // except link reference definitions which are checked per parse below).
            _allowPrefixMappingReuse = _options.ConfigurePipeline == null
                && _options.BlockMappers.Count == 0
                && _options.InlineMappers.Count == 0;
        }

        public MarkdownParserOptions Options => _options;

        public MarkdownDocumentSnapshot Parse(
            string source,
            string originalSource,
            long version,
            bool isComplete,
            MarkdownDocumentSnapshot previous = null)
        {
            source = source ?? string.Empty;
            originalSource = originalSource ?? string.Empty;

            var document = Markdown.Parse(source, _pipeline);
            var context = new MarkdownParseContext(this, _options, source);

            // Collect top-level blocks (link reference definition groups are not rendered).
            var sourceBlocks = new List<Block>();
            var hasDefinitions = false;
            foreach (var child in document)
            {
                if (child is LinkReferenceDefinitionGroup || child is LinkReferenceDefinition)
                {
                    hasDefinitions = true;
                    continue;
                }
                sourceBlocks.Add(child);
            }

            // Frozen prefix: reuse previous top-level block objects (and skip mapping their children) while the
            // Markdig block span is unchanged. Disabled when reference definitions exist because later definitions
            // can change how earlier reference links are resolved.
            var canReusePrefix = _allowPrefixMappingReuse && previous != null && !hasDefinitions;
            var mappedBlocks = new List<MarkdownBlock>(sourceBlocks.Count);
            var ordinals = new Dictionary<int, int>();
            var previousIndex = 0;
            for (var i = 0; i < sourceBlocks.Count; i++)
            {
                var child = sourceBlocks[i];
                if (canReusePrefix && previousIndex < previous.Blocks.Count)
                {
                    var oldBlock = previous.Blocks[previousIndex];
                    var span = context.ToSourceSpan(child);
                    if (oldBlock != null && oldBlock.Span.Equals(span) && IsSealedForPrefixReuse(child))
                    {
                        mappedBlocks.Add(oldBlock);
                        previousIndex++;
                        continue;
                    }
                    canReusePrefix = false;
                }
                var mapped = context.MapBlock(child, ordinals);
                if (mapped != null)
                {
                    mappedBlocks.Add(mapped);
                }
                previousIndex++;
            }

            var blocks = mappedBlocks.ToArray();

            var frozen = 0;
            if (previous != null && previous.Blocks.Count > 0)
            {
                var limit = Math.Min(previous.Blocks.Count, blocks.Length);
                for (var i = 0; i < limit; i++)
                {
                    var oldBlock = previous.Blocks[i];
                    var newBlock = blocks[i];
                    if (ReferenceEquals(oldBlock, newBlock))
                    {
                        frozen++;
                        continue;
                    }
                    if (!CanReuse(oldBlock, newBlock))
                    {
                        break;
                    }
                    blocks[i] = oldBlock;
                    frozen++;
                }
            }

            var snapshot = new MarkdownDocumentSnapshot(
                version,
                isComplete,
                source,
                originalSource,
                blocks,
                frozen);
            if (frozen > 0)
            {
                snapshot.frozenCountOwner = previous;
            }
            return snapshot;
        }

        /// <summary>
        /// Markdig reports the Span of an unclosed fenced code/math block as just the opening fence, even while
        /// content lines keep arriving. Such blocks must never be treated as an unchanged prefix.
        /// </summary>
        private static bool IsSealedForPrefixReuse(Block block)
        {
            var fenced = block as FencedCodeBlock;
            if (fenced != null && fenced.ClosingFencedCharCount == 0)
            {
                return false;
            }
            return true;
        }

        private static bool CanReuse(MarkdownBlock oldBlock, MarkdownBlock newBlock)
        {
            return oldBlock != null
                && newBlock != null
                && oldBlock.GetType() == newBlock.GetType()
                && oldBlock.StableKey == newBlock.StableKey
                && oldBlock.Fingerprint == newBlock.Fingerprint
                && oldBlock.Span.Equals(newBlock.Span);
        }
    }
}
