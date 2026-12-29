using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>An ability wind-up in progress. While it runs the unit stands still and does not auto-attack.</summary>
    public sealed class CastState
    {
        public bool IsActive { get; private set; }
        public int Slot { get; private set; }
        public Vec2 Point { get; private set; }
        public UnitId Target { get; private set; }

        /// <summary>Ticks until the effects happen.</summary>
        public long TicksLeft { get; internal set; }

        internal void Start(int slot, Vec2 point, UnitId target, long ticks)
        {
            IsActive = true;
            Slot = slot;
            Point = point;
            Target = target;
            TicksLeft = ticks;
        }

        internal void Follow(UnitId target) => Target = target;

        internal void Clear()
        {
            IsActive = false;
            Slot = 0;
            Point = Vec2.Zero;
            Target = UnitId.None;
            TicksLeft = 0;
        }
    }
}
