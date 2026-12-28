using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Summons
{
    /// <summary>
    /// Wilmot's graves (<see cref="Burial"/>). He digs one where someone has just died near him; and the first enemy Claimant to
    /// set foot in one that has been open for <see cref="OpenTicks"/> falls in, and it is filled.
    /// </summary>
    public sealed class GraveSystem : ISimSystem
    {
        /// <summary>From this far, in metres, a foot is in the grave.</summary>
        public const float Edge = 0.6f;
        public const long OpenTicks = SimInfo.TicksPerSecond * 3 / 4;

        private List<Unit>? _near;

        public SimPhase Phase => SimPhase.Economy;
        public string Name => "graves";

        public void Tick(World world)
        {
            if (_near == null) _near = new List<Unit>(world.Units.Capacity);
            foreach (Unit unit in world.Units)
            {
                if (unit.IsDead) continue;
                if (unit.Burial.Rule != null) Bury(world, unit, unit.Burial.Rule);
                else if (unit.Summon.Kind == SummonKind.Grave && world.Tick >= unit.Summon.SinceTick + OpenTicks) Catch(world, unit);
            }
        }

        private static void Bury(World world, Unit digger, Burial rule)
        {
            if (world.Tick < digger.Burial.NextAt) return;
            Unit? dead = null;
            foreach (Unit unit in world.Units)
            {
                if (!unit.IsDead || unit.DeathProcessed || unit.IsOther || (unit.Role != UnitRole.Claimant && unit.Role != UnitRole.Expendable) || unit.Summon.IsActive) continue;
                if (Vec2.Distance(unit.Position, digger.Position) > rule.Within) continue;
                if (dead == null || (unit.Role == UnitRole.Claimant && dead.Role != UnitRole.Claimant)) dead = unit;
            }
            if (dead == null) return;
            digger.Burial.NextAt = world.Tick + rule.EveryTicks;
            Do(world, digger, rule.Dig, dead.Position, null);
        }

        private void Catch(World world, Unit grave)
        {
            if (!world.Units.TryGet(grave.Summon.Owner, out Unit? digger) || digger.Burial.Rule == null) return;
            world.Spatial.QueryCircle(grave.Position, Edge, _near!);
            Unit? caught = null;
            for (int i = 0; i < _near!.Count; i++)
            {
                Unit unit = _near[i];
                if (unit.Role != UnitRole.Claimant || !EffectTargets.Matches(grave.Team, unit, Affects.Enemies) || Vec2.Distance(unit.Position, grave.Position) > Edge) continue;
                caught = unit;
                break;
            }
            if (caught == null) return;
            Vec2 at = grave.Position;
            world.Units.Despawn(grave.Id); // safe: the enumerator only reads slot flags
            Do(world, digger, digger.Burial.Rule.Fall, at, caught);
        }

        private static void Do(World world, Unit digger, AbilityDefinition what, Vec2 at, Unit? target)
        {
            var ctx = new EffectContext(world, digger, BlowRota.RankAt(what, digger.Stats.Level), at, target);
            for (int i = 0; i < what.Effects.Count; i++) what.Effects[i].Apply(ctx);
        }
    }
}
