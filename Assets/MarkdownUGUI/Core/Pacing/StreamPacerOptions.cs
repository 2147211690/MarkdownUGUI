using System;

namespace MarkdownUGUI.Core.Pacing
{
    public enum PacingPreset
    {
        /// <summary>Target lag about 40 ms.</summary>
        Responsive = 0,
        /// <summary>Target lag about 120 ms (default).</summary>
        Balanced = 1,
        /// <summary>Target lag about 200 ms.</summary>
        Smooth = 2,
    }

    public enum RevealUnit
    {
        Character = 0,
        Word = 1,
        Phrase = 2,
    }

    public sealed class StreamPacerOptions
    {
        public static StreamPacerOptions Default { get; } = new StreamPacerOptions();

        public PacingPreset Preset { get; set; } = PacingPreset.Balanced;
        public RevealUnit Unit { get; set; } = RevealUnit.Character;

        /// <summary>Longest time any character may wait before it is forced out.</summary>
        public TimeSpan MaxLag { get; set; } = TimeSpan.FromMilliseconds(400);

        /// <summary>Shortest time used to drain the remaining backlog after the stream finishes.</summary>
        public TimeSpan MinDrain { get; set; } = TimeSpan.FromMilliseconds(180);

        /// <summary>Longest time used to drain the remaining backlog after the stream finishes.</summary>
        public TimeSpan MaxDrain { get; set; } = TimeSpan.FromMilliseconds(520);

        /// <summary>Release complete blocks (through the last blank line) immediately while streaming.</summary>
        public bool SkipCompletedBlocks { get; set; }

        /// <summary>If pending text reaches this size, release everything at once.</summary>
        public int BypassThreshold { get; set; } = 4096;

        /// <summary>How many reveal batches are kept for fade-in queries.</summary>
        public int RevealHistory { get; set; } = 256;

        public double TargetLagSeconds
        {
            get
            {
                switch (Preset)
                {
                    case PacingPreset.Responsive:
                        return 0.040;
                    case PacingPreset.Smooth:
                        return 0.200;
                    default:
                        return 0.120;
                }
            }
        }

        public StreamPacerOptions Clone()
        {
            return new StreamPacerOptions
            {
                Preset = Preset,
                Unit = Unit,
                MaxLag = MaxLag,
                MinDrain = MinDrain,
                MaxDrain = MaxDrain,
                SkipCompletedBlocks = SkipCompletedBlocks,
                BypassThreshold = BypassThreshold,
                RevealHistory = RevealHistory,
            };
        }
    }
}
