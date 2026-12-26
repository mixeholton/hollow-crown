using System;
using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Cuthbert's cask: what he is spared of a blow at once runs in here and drips out over some seconds
    /// (<see cref="Combat.CaskSystem"/>), unless he staves it in first. No rule for everyone else. Hashed.
    /// </summary>
    public sealed class CaskState
    {
        /// <summary>One drip every half second.</summary>
        public const long DripTicks = SimInfo.TicksPerSecond / 2;

        /// <summary>The share that runs in (0: no cask) and how long it takes to run out again.</summary>
        public float Share { get; internal set; }
        public long LastsTicks { get; internal set; }
        /// <summary>The share while the bung is out (<see cref="Abilities.BrimEffect"/>), and until when.</summary>
        public float WideShare { get; private set; }
        public long WideUntil { get; private set; }

        /// <summary>Health still to be lost.</summary>
        public float Pool { get; private set; }
        public float PerDrip { get; private set; }
        public long NextAt { get; private set; }
        /// <summary>Who hurt him last: the drips are that one's doing.</summary>
        public UnitId By { get; private set; }
        /// <summary>And with what, for telling him: not hashed.</summary>
        public Combat.DamageType Type { get; private set; }
        public string Ability { get; private set; } = "";

        /// <summary>What of a blow of this strength runs into the cask.</summary>
        internal float Take(float blow, UnitId by, long tick, Combat.DamageType type = default, string ability = "")
        {
            float share = blow * (tick < WideUntil ? Math.Max(Share, WideShare) : Share);
            if (Pool <= 0f) NextAt = tick + DripTicks;
            Pool += share;
            PerDrip = Pool * DripTicks / LastsTicks;
            (By, Type, Ability) = (by, type, ability);
            return share;
        }

        /// <summary>The next drip, if one is due; 0 if not.</summary>
        internal float Drip(long tick)
        {
            if (Pool <= 0f || tick < NextAt) return 0f;
            NextAt = tick + DripTicks;
            float drip = Math.Min(Pool, PerDrip);
            Pool = Pool - drip < 0.01f ? 0f : Pool - drip;
            return drip;
        }

        internal void OpenWide(float share, long until) => (WideShare, WideUntil) = (share, until);

        /// <summary>All that is in it, and it is empty.</summary>
        internal float Empty()
        {
            float all = Pool;
            Pool = PerDrip = 0f;
            NextAt = 0;
            By = UnitId.None;
            return all;
        }

        internal void Drain()
        {
            Empty();
            OpenWide(0f, 0);
        }

        internal void Clear()
        {
            Share = 0f;
            LastsTicks = 0;
            Drain();
        }
    }
}
