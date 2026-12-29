using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>Mags's passive: her magpie says everything after her, so much later and so much weaker. The default is none.</summary>
    public readonly struct Echoing
    {
        public readonly long DelayTicks, ScaredTicks;
        public readonly float Share;
        /// <summary>Further than this from her the bird comes back, in metres.</summary>
        public readonly float Leash;

        public Echoing(long delayTicks, float share, float leash, long scaredTicks) => (DelayTicks, Share, Leash, ScaredTicks) = (delayTicks, share, leash, scaredTicks);

        public bool IsAny => DelayTicks > 0;
    }

    /// <summary>What the magpie has yet to say after her (<see cref="EchoSystem"/>): at most one for each key. Hashed.</summary>
    public sealed class EchoState
    {
        public const int Room = AbilitySlots.Ultimate + 1;

        public struct Heard
        {
            /// <summary>0: there is nothing.</summary>
            public long At;
            public AbilityDefinition? Ability;
            public int Rank;
            public Vec2 Point;
        }

        private readonly Heard[] _heard = new Heard[Room];

        public Echoing Rule { get; internal set; }
        /// <summary>The bird that sits somewhere else than on her shoulder, and when it would leave by itself.</summary>
        public UnitId Bird { get; private set; }
        public long BirdUntil { get; private set; }
        /// <summary>Chased off, it says nothing before this tick.</summary>
        public long ScaredUntil { get; internal set; }

        public Heard At(int slot) => _heard[slot];

        internal void Hear(int slot, AbilityDefinition ability, int rank, Vec2 point, long tick)
        {
            if (!Rule.IsAny || slot >= Room) return;
            for (int i = 0; i < ability.Effects.Count; i++) if (ability.Effects[i] is Summons.SummonEffect) return; // it is on its way
            _heard[slot] = new Heard { At = tick + Rule.DelayTicks, Ability = ability, Rank = rank, Point = point };
        }

        internal void Said(int slot) => _heard[slot] = default;

        internal void Send(UnitId bird, long until) => (Bird, BirdUntil, ScaredUntil) = (bird, until, 0);

        internal void Back() => (Bird, BirdUntil) = (UnitId.None, 0);

        /// <summary>On death.</summary>
        internal void Rest()
        {
            for (int i = 0; i < Room; i++) _heard[i] = default;
            ScaredUntil = 0;
        }

        internal void Clear()
        {
            Rule = default;
            Back();
            Rest();
        }
    }
}
