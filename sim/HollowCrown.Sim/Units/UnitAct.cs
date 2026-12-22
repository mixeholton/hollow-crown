using System;

namespace HollowCrown.Sim.Units
{
    public enum UnitActKind : byte
    {
        None,
        Attack,
        Cast,
    }

    /// <summary>
    /// The last thing a unit was seen to do: the attack or the cast it began, when, and when its blow falls. Kept
    /// after the blow for what follows it, dropped if it is called off before. Only for clients to know what to show:
    /// no rule reads it, so it is not hashed.
    /// </summary>
    public readonly struct UnitAct
    {
        public readonly UnitActKind Kind;
        /// <summary>The ability slot of a cast; 0 for an attack.</summary>
        public readonly int Slot;
        public readonly long BeganAtTick;
        /// <summary>Ticks from its beginning to its blow (a melee hit, a shot leaving, an ability going off); 0 when at once.</summary>
        public readonly int WindupTicks;

        private UnitAct(UnitActKind kind, int slot, long beganAtTick, long windupTicks)
        {
            Kind = kind;
            Slot = slot;
            BeganAtTick = beganAtTick;
            WindupTicks = (int)Math.Min(int.MaxValue, Math.Max(0, windupTicks));
        }

        internal static UnitAct Attack(long tick, long windupTicks) => new UnitAct(UnitActKind.Attack, 0, tick, windupTicks);

        internal static UnitAct Cast(int slot, long tick, long windupTicks) => new UnitAct(UnitActKind.Cast, slot, tick, windupTicks);
    }
}
