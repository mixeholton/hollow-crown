using System;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Jungle
{
    /// <summary>
    /// What one team has of the great monsters, as everybody is told it (docs/BLUEPRINT.md §13): the bots, the other team
    /// and the screen. Filled from <see cref="Boons"/> on the server and from the wire on a client.
    /// </summary>
    public sealed class BoonNews
    {
        private readonly int[] _hounds = new int[Boons.MostKinds];
        private readonly long[] _until = new long[Boons.MostKinds];

        /// <summary>How many Hounds of this kind follow the team; an elder counts for more than one.</summary>
        public int Hounds(int kind) => _hounds[kind];

        /// <summary>How many of every kind follow it.</summary>
        public int AllHounds { get; private set; }

        /// <summary>How many Gaolers it has felled.</summary>
        public int Gaolers { get; private set; }

        /// <summary>The last tick of what this kind of Gaoler gave; 0 without.</summary>
        public long Until(int kind) => _until[kind];

        /// <summary>The last tick of the longest of them; 0 without any.</summary>
        public long UntilLast
        {
            get
            {
                long last = 0;
                for (int k = 0; k < _until.Length; k++) last = Math.Max(last, _until[k]);
                return last;
            }
        }

        public void SetGaolers(int gaolers) => Gaolers = gaolers;

        public void Set(int kind, int hounds, long until)
        {
            AllHounds += hounds - _hounds[kind];
            _hounds[kind] = hounds;
            _until[kind] = until;
        }

        public void Read(Boons? boons, TeamId team)
        {
            Gaolers = boons?.Gaolers(team) ?? 0;
            for (int k = 0; k < _until.Length; k++) Set(k, boons?.Hounds(team, k) ?? 0, boons?.Until(team, k) ?? 0);
        }

        public void CopyFrom(BoonNews other)
        {
            Gaolers = other.Gaolers;
            for (int k = 0; k < _until.Length; k++) Set(k, other._hounds[k], other._until[k]);
        }

        public bool ContentEquals(BoonNews other)
        {
            if (Gaolers != other.Gaolers) return false;
            for (int k = 0; k < _until.Length; k++)
                if (_hounds[k] != other._hounds[k] || _until[k] != other._until[k]) return false;
            return true;
        }
    }
}
