using Modomium.Features.CraftFromChests;

namespace Modomium.Features.QuickStash
{
    /// <summary>What to do with a waiting stash on this frame.</summary>
    internal enum StashStep
    {
        Wait,
        Store,
        /// <summary>This chest will not do any more: look for another one.</summary>
        Leave,
        GiveUp,
    }

    /// <summary>Message at the end of a wait, by increasing priority: only one is shown when several end together.</summary>
    internal enum StashMessage
    {
        None,
        Cancelled,
        Full,
        NotResponding,
        InUse,
    }

    /// <summary>Decisions about a waiting stash. Pure logic (tested in Modomium.Tests).</summary>
    internal static class StashRules
    {
        /// <summary>From the click, whatever the chests tried meanwhile.</summary>
        public const float MaxWait = 15f;

        /// <summary>
        /// Only a usable chest is written to, ours or not (outside our active area, two owners are possible). Ours now, an
        /// earlier refusal no longer matters. Silence is not a refusal: the wait goes on until <see cref="MaxWait"/>.
        /// </summary>
        public static StashStep Next(bool ours, ChestUse use, bool refused, float waited)
        {
            if (use != ChestUse.Usable) return StashStep.Leave;
            if (ours) return StashStep.Store;
            if (refused) return StashStep.Leave;
            return waited >= MaxWait ? StashStep.GiveUp : StashStep.Wait;
        }

        /// <summary>Message if no other chest takes over from one that was left.</summary>
        public static StashMessage WhenLeft(ChestUse use, bool refused) =>
            use == ChestUse.InUse || (use == ChestUse.Usable && refused) ? StashMessage.InUse : StashMessage.Cancelled;

        /// <summary>Why a chest was left, in the log and the audit.</summary>
        public static string Reason(ChestUse use) => use switch
        {
            ChestUse.Usable => "refused",
            ChestUse.Gone => "gone",
            ChestUse.OutOfRange => "out-of-range",
            ChestUse.OutOfArea => "out-of-area",
            ChestUse.NoAccess => "no-access",
            ChestUse.InUse => "in-use",
            ChestUse.Manual => "manual",
            _ => "not-usable",
        };

        public static StashMessage Max(StashMessage a, StashMessage b) => a > b ? a : b;
    }

    /// <summary>
    /// The waiting stack as last seen, to notice that the player did something with it. A stack that grows is fine; our own
    /// partial stashes are told through <see cref="Stored"/>. Pure logic (tested in Modomium.Tests).
    /// </summary>
    internal sealed class StackWatch
    {
        private int m_stack;
        private bool m_worn;

        /// <param name="worn">Equipped or about to be: such an item is unequipped when stored, as ever.</param>
        public StackWatch(int stack, bool worn)
        {
            m_stack = stack;
            m_worn = worn;
        }

        /// <summary>What the player did since the last look (word for the log), null if nothing.</summary>
        public string Touched(int stack, bool worn, bool inHand)
        {
            if (inHand) return "taken-in-hand";
            if (stack < m_stack) return "partly-used";
            if (worn && !m_worn) return "equipped";
            m_stack = stack;
            m_worn = worn;
            return null;
        }

        public void Stored(int stackLeft) => m_stack = stackLeft;
    }
}
