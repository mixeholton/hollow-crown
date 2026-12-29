using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// Who struck a monster lately, and when: the last <see cref="Capacity"/> of them, so that it can turn on one of the
    /// others when the one it fights walks off. Part of the state hash.
    /// </summary>
    public sealed class RecentAttackers
    {
        /// <summary>A whole team, and a Levy or two that got in between.</summary>
        public const int Capacity = 8;

        private readonly UnitId[] _who = new UnitId[Capacity];
        private readonly long[] _when = new long[Capacity];

        public int Count { get; private set; }

        public UnitId Who(int index) => _who[index];
        public long When(int index) => _when[index];

        internal void Note(UnitId attacker, long tick)
        {
            int at = -1, oldest = 0;
            for (int i = 0; i < Count && at < 0; i++)
            {
                if (_who[i] == attacker) at = i;
                else if (_when[i] < _when[oldest]) oldest = i;
            }
            if (at < 0) at = Count < Capacity ? Count++ : oldest;
            _who[at] = attacker;
            _when[at] = tick;
        }

        internal void Rename(int index, UnitId who) => _who[index] = who;

        internal void Clear() => Count = 0;
    }
}
