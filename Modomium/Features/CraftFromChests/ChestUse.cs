namespace Modomium.Features.CraftFromChests
{
    /// <summary>Whether the mod may use a chest, or the first reason why not (<see cref="ChestSearch"/>).</summary>
    internal enum ChestUse
    {
        Usable,
        /// <summary>Destroyed or unloaded.</summary>
        Gone,
        OutOfRange,
        /// <summary>Never usable: treasure chest of the world, Obliterator, etc.</summary>
        Excluded,
        NoOwner,
        OutOfArea,
        NoAccess,
        /// <summary>Open at another player's, or cart being pulled.</summary>
        InUse,
        Manual,
    }
}
