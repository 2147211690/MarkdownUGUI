using System;
using System.Collections.Generic;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using MarkdownUGUI.Core.Model;

namespace MarkdownUGUI.Core.Parsing
{
    /// <summary>Maps a custom Markdig block to a MarkdownUGUI block. Return true to take over mapping.</summary>
    public interface IMarkdigBlockMapper
    {
        bool TryMap(Block block, MarkdownParseContext context, out MarkdownBlock result);
    }

    /// <summary>Maps a custom Markdig inline to a MarkdownUGUI inline. Return true to take over mapping.</summary>
    public interface IMarkdigInlineMapper
    {
        bool TryMap(Inline inline, MarkdownParseContext context, out MarkdownInline result);
    }

    /// <summary>Parser configuration. Clone before mutating shared defaults.</summary>
    public sealed class MarkdownParserOptions
    {
        public bool PipeTables { get; set; } = true;
        public bool TaskLists { get; set; } = true;
        public bool EmphasisExtras { get; set; } = true;
        public bool AutoLinks { get; set; } = true;
        public bool Mathematics { get; set; } = true;
        /// <summary>
        /// Promote paragraphs that contain only image(s) to an ImageBlock (one image) or ImageGroupBlock
        /// (multiple images on consecutive lines, e.g. several <c>![alt](url)</c> lines without blank lines).
        /// Paragraphs mixing images with other inline content stay paragraphs.
        /// </summary>
        public bool PromoteStandaloneImage { get; set; } = true;

        /// <summary>Extra pipeline configuration (e.g. UseCustomContainers) applied after built-in switches.</summary>
        public Action<MarkdownPipelineBuilder> ConfigurePipeline { get; set; }

        public List<IMarkdigBlockMapper> BlockMappers { get; } = new List<IMarkdigBlockMapper>();
        public List<IMarkdigInlineMapper> InlineMappers { get; } = new List<IMarkdigInlineMapper>();

        public static MarkdownParserOptions CreateDefault() => new MarkdownParserOptions();

        public MarkdownParserOptions Clone()
        {
            var copy = new MarkdownParserOptions
            {
                PipeTables = PipeTables,
                TaskLists = TaskLists,
                EmphasisExtras = EmphasisExtras,
                AutoLinks = AutoLinks,
                Mathematics = Mathematics,
                PromoteStandaloneImage = PromoteStandaloneImage,
                ConfigurePipeline = ConfigurePipeline,
            };
            copy.BlockMappers.AddRange(BlockMappers);
            copy.InlineMappers.AddRange(InlineMappers);
            return copy;
        }

        public MarkdownPipelineBuilder CreatePipelineBuilder()
        {
            var builder = new MarkdownPipelineBuilder().UsePreciseSourceLocation();
            if (PipeTables)
            {
                builder.UsePipeTables();
            }
            if (TaskLists)
            {
                builder.UseTaskLists();
            }
            if (EmphasisExtras)
            {
                builder.UseEmphasisExtras();
            }
            if (AutoLinks)
            {
                builder.UseAutoLinks();
            }
            if (Mathematics)
            {
                builder.UseMathematics();
            }
            ConfigurePipeline?.Invoke(builder);
            return builder;
        }
    }

    public interface IMarkdownParser
    {
        MarkdownDocumentSnapshot Parse(
            string source,
            string originalSource,
            long version,
            bool isComplete,
            MarkdownDocumentSnapshot previous = null);
    }
}
