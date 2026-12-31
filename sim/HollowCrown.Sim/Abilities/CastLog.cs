using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>One cast, from the tick it began.</summary>
    public struct LoggedCast
    {
        public long BeganAtTick;
        /// <summary>Ticks from there until it goes off; 0 for one that does at once.</summary>
        public int WindupTicks;
        public AbilityDefinition Ability;
        public int Rank;
        public TeamId Team;
        public UnitId Caster, Target;
        /// <summary>What the caster's enemies, and what the target's, knew them by then (<see cref="Unit.Guise"/>).</summary>
        public UnitId CasterGuise, TargetGuise;
        /// <summary>
        /// Where it lands: the ground aimed at, or the target's place; the caster's own for one cast on itself or in a
        /// direction, or for one that takes it away from there. As it went off, once it has.
        /// </summary>
        public Vec2 At;
        public bool WentOff;
        /// <summary>Its caster has begun another since: if it had not gone off by then, it never will.</summary>
        public bool Dropped;
    }

    /// <summary>
    /// The latest casts, oldest first, for showing players what is about to land where, and what just did
    /// (docs/BLUEPRINT.md §8, telegraphs). One called off stays in the list, never gone off. Nothing in the match reads
    /// it, so it is not part of the state hash. When full the oldest goes.
    /// </summary>
    public sealed class CastLog
    {
        /// <summary>Ten Claimants, every ability of each, and again.</summary>
        public const int Capacity = 128;

        private readonly LoggedCast[] _casts = new LoggedCast[Capacity];
        private int _first;

        public int Count { get; private set; }

        /// <summary>The cast at <paramref name="index"/>, 0 the oldest kept.</summary>
        public ref readonly LoggedCast this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _casts[(_first + index) % Capacity];
            }
        }

        internal void Begin(Unit caster, AbilityDefinition ability, int rank, Vec2 point, Unit? target, long tick, long windup)
        {
            int last = LastOf(caster.Id);
            if (last >= 0) _casts[last].Dropped = true;
            if (Count == Capacity) _first = (_first + 1) % Capacity;
            else Count++;
            _casts[(_first + Count - 1) % Capacity] = new LoggedCast
            {
                BeganAtTick = tick, WindupTicks = (int)Math.Min(int.MaxValue, Math.Max(0, windup)), Ability = ability, Rank = rank,
                Team = caster.Team, Caster = caster.Id, Target = target?.Id ?? UnitId.None,
                CasterGuise = caster.Guise, TargetGuise = target?.Guise ?? UnitId.None, At = Place(caster, ability, point),
            };
        }

        /// <summary>The last cast of <paramref name="caster"/> goes off.</summary>
        internal void GoOff(Unit caster, AbilityDefinition ability, Vec2 point)
        {
            int last = LastOf(caster.Id);
            if (last < 0) return;
            _casts[last].At = Place(caster, ability, point);
            _casts[last].WentOff = true;
        }

        /// <summary>Where a unit's latest cast is in the array, or −1.</summary>
        private int LastOf(UnitId caster)
        {
            for (int i = Count - 1; i >= 0; i--)
            {
                int at = (_first + i) % Capacity;
                if (_casts[at].Caster == caster) return at;
            }
            return -1;
        }

        private static Vec2 Place(Unit caster, AbilityDefinition ability, Vec2 point) =>
            ability.Targeting.Type == TargetingType.Direction || ability.IsJourney ? caster.Position : point; // one on itself is aimed there
    }
}
