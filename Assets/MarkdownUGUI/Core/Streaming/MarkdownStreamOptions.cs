using MarkdownUGUI.Core.Healing;
using MarkdownUGUI.Core.Parsing;
using MarkdownUGUI.Core.Pacing;

namespace MarkdownUGUI.Core.Streaming
{
    public sealed class MarkdownStreamOptions
    {
        public MarkdownParserOptions ParserOptions { get; set; } = MarkdownParserOptions.CreateDefault();
        public StreamHealOptions HealOptions { get; set; } = new StreamHealOptions();
        public StreamPacerOptions PacingOptions { get; set; } = new StreamPacerOptions();
        public bool Smooth { get; set; } = true;

        public MarkdownStreamOptions Clone()
        {
            return new MarkdownStreamOptions
            {
                ParserOptions = ParserOptions != null ? ParserOptions.Clone() : MarkdownParserOptions.CreateDefault(),
                HealOptions = HealOptions != null ? HealOptions.Clone() : new StreamHealOptions(),
                PacingOptions = PacingOptions != null ? PacingOptions.Clone() : new StreamPacerOptions(),
                Smooth = Smooth,
            };
        }
    }
}
