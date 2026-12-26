using System;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    /// <summary>One harm done to a Claimant by somebody who is not of its side.</summary>
    public struct LoggedHurt
    {
        public long Tick;
        public UnitId Target;
        /// <summary>What did it (<see cref="Unit.Archetype"/>); "" when it was gone by the time its shot arrived.</summary>
        public string Source;
        /// <summary>With which ability; "" for an attack.</summary>
        public string Ability;
        public DamageType Type;
        /// <summary>What shields and health lost by it.</summary>
        public float Amount;
        public bool Killed;
    }

    /// <summary>
    /// The latest harm done to Claimants, oldest first, for telling whoever dies what did it (docs/BLUEPRINT.md §8, death
    /// recap). Nothing in the match reads it, so it is not part of the state hash. When full the oldest goes.
    /// </summary>
    public sealed class HurtLog
    {
        /// <summary>Ten Claimants in one fight, each hurt a dozen times a second, for as long as a recap looks back.</summary>
        public const int Capacity = 2048;

        private readonly LoggedHurt[] _hurts = new LoggedHurt[Capacity];
        private int _first;

        public int Count { get; private set; }

        /// <summary>The one at <paramref name="index"/>, 0 the oldest kept.</summary>
        public ref readonly LoggedHurt this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _hurts[(_first + index) % Capacity];
            }
        }

        internal void Add(Unit? source, Unit target, long tick, float amount, DamageType type, string ability, bool killed)
        {
            if (Count == Capacity) _first = (_first + 1) % Capacity;
            else Count++;
            _hurts[(_first + Count - 1) % Capacity] = new LoggedHurt
            {
                Tick = tick, Target = target.Id, Source = source?.Archetype ?? "", Ability = ability, Type = type, Amount = amount, Killed = killed,
            };
        }
    }
}
