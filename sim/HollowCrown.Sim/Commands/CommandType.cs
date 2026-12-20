namespace HollowCrown.Sim.Commands
{
    /// <summary>Everything a player (or bot, or replay) can ask a unit to do.</summary>
    public enum CommandType : byte
    {
        None = 0,
        Move,
        Stop,
        // Not handled yet; listed so the protocol and replays are stable from day one.
        AttackMove,
        Attack,
        Cast,
        Buy,
        Sell,
        LevelUp,
        Recall,
        Ping,
        /// <summary>Walk to the Hollow Crown and channel to take it.</summary>
        Claim,
    }
}
