using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>Whom Tibb has delivered to last: a blow on anybody else brings his basic abilities nearer. Hashed.</summary>
    public sealed class RoundState
    {
        /// <summary>After this long without a blow there is nobody he has just been to.</summary>
        public const long ForgetsTicks = SimInfo.TicksPerSecond * 4;

        /// <summary>His passive: so many ticks sooner. 0 for the others.</summary>
        public long Sooner { get; internal set; }
        public UnitId Last { get; private set; }
        public long ForgottenAt { get; private set; }
        /// <summary>First tick on which one he has just been to counts as such again.</summary>
        public long ExpressUntil { get; internal set; }

        /// <summary>He has struck this one; whether that was a delivery.</summary>
        internal bool Visit(UnitId who, long tick)
        {
            bool delivered = tick < ExpressUntil || who != Last || tick >= ForgottenAt;
            (Last, ForgottenAt) = (who, tick + ForgetsTicks);
            return delivered;
        }

        /// <summary>On death.</summary>
        internal void Rest() => (Last, ForgottenAt, ExpressUntil) = (UnitId.None, 0, 0);

        internal void Clear()
        {
            Sooner = 0;
            Rest();
        }
    }
}
