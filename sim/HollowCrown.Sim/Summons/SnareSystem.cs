using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Summons
{
    /// <summary>Nell's snares (<see cref="Snaring"/>): once one is set, the first enemy Claimant or beast to tread in it is caught, and it is gone.</summary>
    public sealed class SnareSystem : ISimSystem
    {
        /// <summary>From this far, in metres, a foot is in it.</summary>
        public const float Edge = 0.75f;
        /// <summary>So long it takes to set.</summary>
        public const long SetTicks = SimInfo.TicksPerSecond * 3 / 5;
        /// <summary>Further than this from their Claimants the enemy does not see one.</summary>
        public const float HiddenBeyond = 3f;

        private List<Unit>? _near;

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "snares";

        public void Tick(World world)
        {
            if (_near == null) _near = new List<Unit>(world.Units.Capacity);
            foreach (Unit snare in world.Units)
            {
                if (snare.Summon.Kind != SummonKind.Snare || snare.IsDead || world.Tick < snare.Summon.SinceTick + SetTicks) continue;
                Unit? caught = Caught(world, snare);
                if (caught == null) continue;
                Vec2 at = snare.Position;
                world.Units.TryGet(snare.Summon.Owner, out Unit? poacher);
                world.Units.Despawn(snare.Id); // safe: the enumerator only reads slot flags
                if (poacher?.Snares == null) continue;
                AbilityDefinition what = poacher.Snares.Caught;
                var ctx = new EffectContext(world, poacher, BlowRota.RankAt(what, poacher.Stats.Level), at, caught);
                for (int i = 0; i < what.Effects.Count; i++) what.Effects[i].Apply(ctx);
            }
        }

        private Unit? Caught(World world, Unit snare)
        {
            world.Spatial.QueryCircle(snare.Position, Edge, _near!);
            for (int i = 0; i < _near!.Count; i++)
            {
                Unit unit = _near[i];
                if ((unit.Role == UnitRole.Claimant || unit.Brain.Kind == BrainKind.Monster) && EffectTargets.Matches(snare.Team, unit, Affects.Enemies)
                    && Vec2.Distance(unit.Position, snare.Position) <= Edge) return unit;
            }
            return null;
        }
    }
}
