using HollowCrown.Sim.Abilities;

namespace HollowCrown.Sim.Units
{
    /// <summary>Fitch's passive: so many shots, then he loads; the last of them bursts. Shared, immutable content.</summary>
    public sealed class Loading
    {
        public readonly int Shots;
        /// <summary>How long loading takes, and after how long without a shot he fills up what is missing.</summary>
        public readonly long Ticks, IdleTicks;
        /// <summary>What the last shot does besides, round whom it hits.</summary>
        public readonly AbilityDefinition Last;

        public Loading(int shots, long ticks, long idleTicks, AbilityDefinition last) => (Shots, Ticks, IdleTicks, Last) = (shots, ticks, idleTicks, last);
    }

    /// <summary>What Fitch has in his tubes yet (<see cref="Abilities.LoadSystem"/>). Hashed.</summary>
    public sealed class LoadState
    {
        /// <summary>Null for everyone but Fitch.</summary>
        public Loading? Rule { get; private set; }
        public int Left { get; private set; }
        /// <summary>The tick on which he has loaded; 0 while he is not at it.</summary>
        public long LoadedAt { get; private set; }
        public long LastShotAt { get; private set; }
        /// <summary>Before this tick he need not load and every shot is a last one (<see cref="FireworksEffect"/>).</summary>
        public long FreeUntil { get; internal set; }
        /// <summary>How long that was from the start. Only told, so not hashed.</summary>
        public long FreeLasts { get; internal set; }

        /// <summary>He cannot shoot while he loads.</summary>
        public bool IsLoading(long tick) => tick < LoadedAt;

        internal void Carry(Loading? rule)
        {
            Rule = rule;
            Refill();
        }

        /// <summary>One goes off. True if it is one that bursts.</summary>
        internal bool Shoot(long tick)
        {
            if (Rule == null) return false;
            LastShotAt = tick;
            if (tick < FreeUntil) return true;
            Left--;
            if (Left > 0) return false;
            LoadedAt = tick + Rule.Ticks;
            return true;
        }

        internal void Step(long tick)
        {
            if (Rule == null) return;
            if (LoadedAt > 0)
            {
                if (tick >= LoadedAt) Refill();
            }
            else if (Left < Rule.Shots && tick - LastShotAt >= Rule.IdleTicks) LoadedAt = tick + Rule.Ticks;
        }

        internal void Refill() => (Left, LoadedAt) = (Rule?.Shots ?? 0, 0);

        /// <summary>On death.</summary>
        internal void Rest()
        {
            Refill();
            (LastShotAt, FreeUntil) = (0, 0);
        }

        internal void Clear()
        {
            Rule = null;
            Rest();
        }
    }
}
