namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// A cast a player asked for that cannot start yet: the ability is a moment from ready, a stun is about to end,
    /// another cast is winding up. It waits a little and goes off as soon as it can, so a key pressed slightly early is
    /// not lost (docs/BLUEPRINT.md §5, input buffering); meanwhile the unit goes on with its order. The latest one
    /// counts. Taken up by <see cref="Abilities.CastingSystem"/>.
    /// </summary>
    public readonly struct HeldCast
    {
        /// <summary>How long a cast waits (167 ms), counted from the end of a wind-up if one is running.</summary>
        public const int WaitTicks = 5;

        public readonly UnitOrder Order;
        /// <summary>The last tick it may be taken up on.</summary>
        public readonly long UntilTick;
        /// <summary>Another order came after it: it goes off only if the unit need not walk for it.</summary>
        public readonly bool IsOvertaken;

        public HeldCast(UnitOrder order, long untilTick, bool isOvertaken = false)
        {
            Order = order;
            UntilTick = untilTick;
            IsOvertaken = isOvertaken;
        }

        public bool IsActive => Order.Type == OrderType.Cast;
        public HeldCast Overtaken() => new HeldCast(Order, UntilTick, true);
        public HeldCast WaitingUntil(long tick) => new HeldCast(Order, tick, IsOvertaken);
    }
}
