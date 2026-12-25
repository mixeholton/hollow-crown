using HollowCrown.Sim.Abilities;

namespace HollowCrown.Sim.Units
{
    /// <summary>A candle Mabel has lit for this unit (<see cref="TaperEffect"/>): it mends a little more the longer it burns, until it is blown out. Hashed.</summary>
    public sealed class TaperState
    {
        public const long EveryTicks = SimInfo.TicksPerSecond / 2;

        /// <summary>Null: none burns.</summary>
        public TaperEffect? Effect { get; private set; }
        public UnitId Chandler { get; private set; }
        /// <summary>What the first half second mends, reckoned when it was lit.</summary>
        public float Amount { get; private set; }
        public long LitAt { get; private set; }
        public long Until { get; private set; }
        /// <summary>How often it has mended.</summary>
        public int Burnt { get; private set; }

        public bool IsLit => Effect != null;
        public long NextAt => LitAt + (Burnt + 1) * EveryTicks;

        internal void Light(TaperEffect effect, UnitId chandler, float amount, long tick, long until) =>
            (Effect, Chandler, Amount, LitAt, Until, Burnt) = (effect, chandler, amount, tick, until, 0);

        /// <summary>What it mends this time.</summary>
        internal float Burn() => Amount * (1f + Effect!.Grow * Burnt++);

        internal void Clear()
        {
            Effect = null;
            Chandler = UnitId.None;
            Amount = 0f;
            LitAt = Until = 0;
            Burnt = 0;
        }
    }
}
