using System;
using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>Ambrose's passive: what he lends with each attack, and on what terms. The default lends nothing.</summary>
    public readonly struct Usury
    {
        /// <summary>The share of an attack's damage that is owed besides.</summary>
        public readonly float Share;
        /// <summary>What is owed grows by this share of itself every second.</summary>
        public readonly float Interest;
        /// <summary>So long after the last loan it is written off.</summary>
        public readonly long LapseTicks;
        /// <summary>Nobody is lent more, at the first level, and for every level after it.</summary>
        public readonly float Most, PerLevel;

        public Usury(float share, float interest, long lapseTicks, float most, float perLevel) =>
            (Share, Interest, LapseTicks, Most, PerLevel) = (share, interest, lapseTicks, most, perLevel);

        public bool IsAny => Share > 0f;

        public float Limit(int level) => Most + PerLevel * (level - 1);
    }

    /// <summary>What this unit owes Ambrose: it grows until he calls it in, it is worked off, or it lapses (<see cref="Combat.DebtSystem"/>). Hashed.</summary>
    public sealed class DebtState
    {
        public const long InterestTicks = SimInfo.TicksPerSecond / 2;

        public UnitId Lender { get; private set; }
        public float Owed { get; private set; }
        public long LapsesAt { get; private set; }
        public long InterestAt { get; private set; }

        public bool IsOwed => Owed > 0f;

        /// <summary>One lender at a time: another begins a new page.</summary>
        internal void Lend(Unit lender, float amount, long tick)
        {
            if (!(amount > 0f) || !lender.Usury.IsAny) return;
            if (Lender != lender.Id) Clear();
            if (!IsOwed) InterestAt = tick + InterestTicks;
            Lender = lender.Id;
            Owed = Math.Min(Owed + amount, lender.Usury.Limit(lender.Stats.Level));
            LapsesAt = tick + lender.Usury.LapseTicks;
        }

        internal void Grow(Unit lender, long tick)
        {
            if (tick < InterestAt) return;
            InterestAt = tick + InterestTicks;
            Owed = Math.Min(Owed * (1f + lender.Usury.Interest * InterestTicks / SimInfo.TicksPerSecond), lender.Usury.Limit(lender.Stats.Level));
        }

        /// <summary>Whoever strikes the lender works off as much as the blow was worth.</summary>
        internal void PayBack(UnitId lender, float amount)
        {
            if (!IsOwed || Lender != lender) return;
            Owed -= amount;
            if (Owed < 0.5f) Clear();
        }

        /// <summary>All of it, and the page is torn out.</summary>
        internal float Settle()
        {
            float all = Owed;
            Clear();
            return all;
        }

        internal void Clear()
        {
            Lender = UnitId.None;
            Owed = 0f;
            LapsesAt = InterestAt = 0;
        }
    }
}
