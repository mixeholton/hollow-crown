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
        /// <summary>Point a place out to the team (<see cref="PingKind"/>).</summary>
        Ping,
        /// <summary>Walk to the Hollow Crown and channel to take it.</summary>
        Claim,
        /// <summary>Put a spell in one of the two slots for them, at the shop.</summary>
        Choose,
        /// <summary>Take a role, at the shop.</summary>
        Serve,
        /// <summary>In a practice match only: a <see cref="Setup.PracticeAsk"/>.</summary>
        Practise,
        /// <summary>Undo the last of what was bought and sold in this visit to the shop.</summary>
        Undo,
        /// <summary>The last there is; all from <see cref="Move"/> to here travel and are recorded.</summary>
        Last = Undo,
    }
}
