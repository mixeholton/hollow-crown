using HollowCrown.Sim.Combat;

namespace HollowCrown.Sim.Units
{
    /// <summary>How sharp a unit's blade is (<see cref="Edge"/>). Hashed.</summary>
    public sealed class EdgeState
    {
        /// <summary>Rafe's passive; the default for everyone else.</summary>
        public Edge Edge { get; internal set; }
        /// <summary>1 sharp, 0 blunt.</summary>
        public float Share { get; private set; } = 1f;
        public long LastBlowAt { get; private set; }
        /// <summary>Before this tick nothing dulls it.</summary>
        public long HeldUntil { get; private set; }

        /// <summary>What to multiply the attack leaving now by; it dulls the blade.</summary>
        internal float Strike(long tick)
        {
            if (!Edge.IsAny) return 1f;
            float multiplier = 1f + Edge.Bonus * Share;
            if (tick >= HeldUntil) Share = System.Math.Max(0f, Share - 1f / Edge.Blows);
            LastBlowAt = tick;
            return multiplier;
        }

        /// <summary>Ground a little sharper, if it has not struck for long enough.</summary>
        internal void Rest(long tick)
        {
            if (Share < 1f && tick - LastBlowAt >= Edge.AfterTicks) Share = System.Math.Min(1f, Share + 1f / Edge.GrindTicks);
        }

        internal void Grind(float share, long heldUntil)
        {
            Share = System.Math.Min(1f, Share + share);
            if (heldUntil > HeldUntil) HeldUntil = heldUntil;
        }

        internal void Refill()
        {
            Share = 1f;
            LastBlowAt = 0;
            HeldUntil = 0;
        }

        internal void Clear()
        {
            Edge = default;
            Refill();
        }
    }
}
