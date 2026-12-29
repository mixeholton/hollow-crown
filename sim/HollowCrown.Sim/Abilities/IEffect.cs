using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Abilities
{
    /// <summary>
    /// One building block of an ability (Damage, Heal, Dash, …). Effects are immutable data loaded from JSON and
    /// shared by every unit that has the ability, so they must keep no per-cast state.
    /// </summary>
    public interface IEffect
    {
        void Apply(in EffectContext context);
    }

    /// <summary>An effect that lands on an <see cref="Abilities.Area"/>, or on the aimed unit without one.</summary>
    public interface IAreaEffect : IEffect
    {
        Area Area { get; }
    }

    /// <summary>An effect that can take its caster somewhere on its own feet: not while it is rooted (<see cref="Unit.CanMove"/>).</summary>
    public interface IFootEffect : IEffect
    {
        bool MovesCaster { get; }
    }

    /// <summary>An effect that comes to nothing unless something is there for it: a cast without that costs nothing.</summary>
    public interface INeedEffect : IEffect
    {
        bool IsMet(in EffectContext context);
    }

    /// <summary>Everything an effect needs to know about one cast.</summary>
    public readonly struct EffectContext
    {
        public readonly World World;
        public readonly Unit Caster;
        /// <summary>Ability rank, from 1.</summary>
        public readonly int Rank;
        /// <summary>Aimed point (Point and Direction targeting) or the caster's position.</summary>
        public readonly Vec2 Point;
        /// <summary>Aimed unit for Unit targeting; otherwise null.</summary>
        public readonly Unit? Target;

        /// <summary>It comes with an attack that landed, not with an ability cast.</summary>
        public readonly bool IsBlow;

        /// <summary>Where it comes from: the caster, or whoever says it after them (<see cref="EchoSystem"/>), and how strong it is then.</summary>
        public readonly Unit From;
        public readonly float Strength;

        public EffectContext(World world, Unit caster, int rank, Vec2 point, Unit? target, bool isBlow = false, Unit? from = null, float strength = 1f)
        {
            From = from ?? caster;
            Strength = strength;
            IsBlow = isBlow;
            World = world;
            Caster = caster;
            Rank = rank;
            Point = point;
            Target = target;
        }
    }
}
