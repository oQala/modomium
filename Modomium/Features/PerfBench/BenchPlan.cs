using System.Collections.Generic;

namespace Modomium.Features.PerfBench
{
    /// <summary>
    /// Durations of a bench run (in frames, for a duration independent of the frame rate) and block order of the
    /// category phase: reference, then for each category <see cref="Cycles"/> times (cut, reference); each cut is thus
    /// framed by two references, which cancels drift (time of day, weather, loading). Pure logic, tested.
    /// </summary>
    internal static class BenchPlan
    {
        /// <summary>Delay between closing the console and the start (s).</summary>
        public const float CountdownSeconds = 3f;
        /// <summary>Frames let through after installing the probes and taking the census (hitch) before any measurement.</summary>
        public const int WarmupFrames = 90;
        /// <summary>Main thread split.</summary>
        public const int SplitFrames = 600;
        /// <summary>Settling at the start of each block (after a cut or its removal).</summary>
        public const int SettleFrames = 20;
        /// <summary>Frames measured per block of the category phase.</summary>
        public const int BlockFrames = 90;
        public const int Cycles = 2;
        /// <summary>A block redone (focus lost, console open) more times than this stops the bench.</summary>
        public const int MaxRetries = 5;
        /// <summary>Script phase: settling, references before and after, timed measurement.</summary>
        public const int ScriptSettleFrames = 60;
        public const int ScriptRefFrames = 300;
        public const int ScriptFrames = 600;
        /// <summary>Methods patched or unpatched per frame (spreads Harmony's hitch).</summary>
        public const int PatchesPerFrame = 25;

        /// <summary>Category of a block, or <see cref="Reference"/>.</summary>
        public const int Reference = -1;

        public static List<int> CategoryBlocks(int categories, int cycles = Cycles)
        {
            var blocks = new List<int> { Reference };
            for (int c = 0; c < categories; c++)
                for (int i = 0; i < cycles; i++)
                {
                    blocks.Add(c);
                    blocks.Add(Reference);
                }
            return blocks;
        }

        /// <summary>Frames of a complete run, script patching excluded (announced duration estimate).</summary>
        public static int TotalFrames(int categories)
            => WarmupFrames + SplitFrames + CategoryBlocks(categories).Count * (SettleFrames + BlockFrames)
               + 3 * ScriptSettleFrames + 2 * ScriptRefFrames + ScriptFrames;
    }
}
