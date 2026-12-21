namespace HollowCrown.Sim.Commands
{
    /// <summary>Everything a player (or bot, or replay) can ask a unit to do.</summary>
    public enum CommandType : byte
    {
        None = 0,
        Move,
        Stop,
        /// <summary>Walk to a point, fighting what comes into attack range on the way.</summary>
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
