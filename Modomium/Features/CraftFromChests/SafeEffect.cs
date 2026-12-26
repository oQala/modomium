using System;
using Modomium.Features.CraftFromChests.Audit;

namespace Modomium.Features.CraftFromChests
{
    /// <summary>
    /// Runs what only accompanies a transfer (message, sound, flight, broadcast): an exception there is logged and goes no
    /// further. Left to rise, it would interrupt the game's method half-way, which then starts again on the next frame
    /// (<c>DoCrafting</c>: the item would be crafted twice).
    /// </summary>
    internal static class SafeEffect
    {
        public static void Run(string where, Action effect)
        {
            try { effect(); }
            catch (Exception e)
            {
                Plugin.Log.LogError($"CraftFromChests: {where} failed, the transfer itself is unaffected: {e}");
                ChestAudit.Failed(where, e);
            }
        }
    }
}
