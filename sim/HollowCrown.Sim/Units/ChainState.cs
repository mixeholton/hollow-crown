using System;
using HollowCrown.Sim.Abilities;

namespace HollowCrown.Sim.Units
{
    /// <summary>Godwin's chain on this unit: it gets no further from him than the chain is long (<see cref="ChainSystem"/>). Hashed.</summary>
    public sealed class ChainState
    {
        /// <summary>Who holds the other end; None: it is not chained.</summary>
        public UnitId Keeper { get; private set; }
        /// <summary>Metres from middle to middle: how long it is, and how much further it takes to break it.</summary>
        public float Length { get; private set; }
        public float Slack { get; private set; }
        /// <summary>First tick on which it is gone, and the ticks it was put on for.</summary>
        public long Until { get; private set; }
        public long Lasts { get; private set; }
        /// <summary>From when it may jerk tight, and how often.</summary>
        public long NextAt { get; internal set; }
        public long EveryTicks { get; private set; }
        public int Rank { get; private set; }
        public IEffect[] OnJerk { get; private set; } = Array.Empty<IEffect>();

        public bool IsOn => Keeper != UnitId.None;

        internal void Put(UnitId keeper, float length, float slack, long until, long lasts, long every, int rank, IEffect[] onJerk)
        {
            if (Keeper != keeper) NextAt = 0; // a new keeper's first jerk waits for nothing
            Keeper = keeper;
            Length = length;
            Slack = slack;
            Until = until;
            Lasts = lasts;
            EveryTicks = every;
            Rank = rank;
            OnJerk = onJerk;
        }

        internal void Clear()
        {
            Keeper = UnitId.None;
            Length = Slack = 0f;
            Until = Lasts = NextAt = EveryTicks = 0;
            Rank = 0;
            OnJerk = Array.Empty<IEffect>();
        }
    }
}
