using HollowCrown.Sim.Combat;

namespace HollowCrown.Sim.Units
{
    /// <summary>Where a unit stands in its <see cref="BlowRota"/>. Hashed.</summary>
    public sealed class BlowState
    {
        /// <summary>Null for a unit whose attacks are only attacks.</summary>
        public BlowRota? Rota { get; internal set; }
        /// <summary>Which blow lands next.</summary>
        public int Next { get; private set; }
        /// <summary>Who was struck last, and when the count on them is forgotten (<see cref="BlowRota.SameTarget"/>).</summary>
        public UnitId Target { get; private set; }
        public long ForgottenAt { get; private set; }
        /// <summary>Before this tick every blow is all of them at once.</summary>
        public long AllUntil { get; internal set; }

        /// <summary>Counts a blow on <paramref name="target"/> and says which of the rota it is.</summary>
        internal int Take(UnitId target, long tick)
        {
            BlowRota rota = Rota!;
            if (rota.SameTarget && (target != Target || tick >= ForgottenAt)) Next = 0;
            int blow = Next;
            Next = (blow + 1) % rota.Blows.Length;
            Target = target;
            ForgottenAt = tick + rota.Ticks;
            return blow;
        }

        /// <summary>The count is lost, the rota kept: on death.</summary>
        internal void Forget()
        {
            Next = 0;
            Target = UnitId.None;
            ForgottenAt = 0;
            AllUntil = 0;
        }

        internal void Clear()
        {
            Rota = null;
            Forget();
        }
    }
}
