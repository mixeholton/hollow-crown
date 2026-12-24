using System;
using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>One Levy or monster that was killed, and which teams saw it go.</summary>
    public struct LoggedFall
    {
        public long Tick;
        public UnitId Id;
        public bool SeenByTeam1, SeenByTeam2;

        public readonly bool SeenBy(TeamId team) => team == TeamId.Team1 ? SeenByTeam1 : team == TeamId.Team2 && SeenByTeam2;
    }

    /// <summary>
    /// The latest Levies and monsters to be killed, oldest first. They leave the match as they die, so without this nobody
    /// could tell one that fell from one that walked into the dark. Nothing in the match reads it, so it is not part of
    /// the state hash. When full the oldest goes.
    /// </summary>
    public sealed class FallenLog
    {
        /// <summary>Every wave on the map at once, and more.</summary>
        public const int Capacity = 128;

        private readonly LoggedFall[] _falls = new LoggedFall[Capacity];
        private int _first;

        public int Count { get; private set; }

        /// <summary>The fall at <paramref name="index"/>, 0 the oldest kept.</summary>
        public ref readonly LoggedFall this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _falls[(_first + index) % Capacity];
            }
        }

        internal void Add(World world, Unit unit)
        {
            if (Count == Capacity) _first = (_first + 1) % Capacity;
            else Count++;
            _falls[(_first + Count - 1) % Capacity] = new LoggedFall
            {
                Tick = world.Tick, Id = unit.Id,
                SeenByTeam1 = world.CanSee(TeamId.Team1, unit), SeenByTeam2 = world.CanSee(TeamId.Team2, unit),
            };
        }
    }
}
