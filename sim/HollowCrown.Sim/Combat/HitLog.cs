using System;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    /// <summary>What a Claimant did to one unit in one tick, all its hits together.</summary>
    public struct LoggedHit
    {
        public long Tick;
        public TeamId Team;
        public UnitId Source;
        /// <summary>By the id its own side knew it by then (<see cref="Unit.Guise"/>).</summary>
        public UnitId Target;
        /// <summary>What shields and health lost by it.</summary>
        public float Amount;
        public bool Killed;
        /// <summary>What the kill pays (<see cref="EconomySystem.GoldFor"/>), 0 for none. What a Claimant with a seat pays is the score's to say, and not here.</summary>
        public int Gold;
    }

    /// <summary>
    /// The latest hits by Claimants, oldest first, for telling players that they hit (docs/BLUEPRINT.md §8, hit
    /// feedback). Nothing in the match reads it, so it is not part of the state hash. When full the oldest goes.
    /// Hits on a unit the Claimant's team did not see when it was hit are not kept: they would give it away.
    /// </summary>
    public sealed class HitLog
    {
        /// <summary>Ten Claimants each burning a whole wave, a few times over.</summary>
        public const int Capacity = 256;

        private readonly LoggedHit[] _hits = new LoggedHit[Capacity];
        private int _first;

        public int Count { get; private set; }

        /// <summary>The hit at <paramref name="index"/>, 0 the oldest kept.</summary>
        public ref readonly LoggedHit this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _hits[(_first + index) % Capacity];
            }
        }

        internal void Add(Unit source, Unit target, long tick, float amount, bool killed)
        {
            for (int i = Count - 1; i >= 0; i--)
            {
                ref LoggedHit h = ref _hits[(_first + i) % Capacity];
                if (h.Tick != tick) break;
                if (h.Source != source.Id || h.Target != target.IdFor(source.Team)) continue;
                h.Amount += amount;
                Mark(ref h, source, target, killed);
                return;
            }
            if (Count == Capacity) _first = (_first + 1) % Capacity;
            else Count++;
            ref LoggedHit last = ref _hits[(_first + Count - 1) % Capacity];
            last = new LoggedHit { Tick = tick, Team = source.Team, Source = source.Id, Target = target.IdFor(source.Team), Amount = amount };
            Mark(ref last, source, target, killed);
        }

        private static void Mark(ref LoggedHit h, Unit source, Unit target, bool killed)
        {
            if (!killed) return;
            h.Killed = true;
            h.Gold = EconomySystem.GoldFor(source, target);
        }
    }
}
