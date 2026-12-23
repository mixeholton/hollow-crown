namespace HollowCrown.Sim.Units
{
    /// <summary>What part a unit plays. Decides what happens when it dies and, later, its bounty.</summary>
    public enum UnitRole : byte
    {
        /// <summary>Levies, jungle monsters, summons: removed from the match when they die. The default.</summary>
        Expendable,
        /// <summary>A player's character: waits out a respawn timer, then returns at its respawn point.</summary>
        Claimant,
        /// <summary>Bulwarks and Thrones: stay as ruins (M3).</summary>
        Structure,
        /// <summary>A candle or a trap a Claimant has set down: only auto-attacks break it, one blow each; then it is gone.</summary>
        Device,
    }
}
