using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Summons
{
    /// <summary>
    /// <c>{ "type": "Summon", "summons": "Rat", "count": 2, "most": 6, "seconds": 6, "health": 90, "damage": 12,
    /// "scaling": { … } }</c>. Rats come out around the caster and run at the target. <c>{ "type": "Summon", "summons":
    /// "Glass", "seconds": 12, "health": 3 }</c>: it stands at the aimed point until struck so many times. Over
    /// <c>most</c> of the kind, the caster's oldest go.
    /// </summary>
    public sealed class SummonEffect : IEffect
    {
        /// <summary>How far from the middle they stand: a sackful does not come out on one spot.</summary>
        private const float Ring = 0.7f;
        private const float RatSpeed = 5f, RatAttackSpeed = 1.25f;
        private const int RatBounty = 6;

        /// <summary>The ability it is written in.</summary>
        public string Ability { get; private set; } = "";
        public SummonKind Kind { get; private set; }
        public RankedValue Count { get; private set; }
        public int Most { get; private set; }
        /// <summary>Metres from the middle, when they are more than one.</summary>
        public float Across { get; private set; }
        public RankedValue Seconds { get; private set; }
        public RankedValue Health { get; private set; }
        /// <summary>How far it sees for its side; 0: it is blind.</summary>
        public float Sight { get; private set; }
        public RankedValue Damage { get; private set; }
        public Scaling Scaling { get; private set; } = Scaling.None;

        /// <summary>For a doll: the share of what strikes it that its original feels, and how far, in metres, that reaches.</summary>
        public RankedValue Felt { get; private set; }
        public float Snap { get; private set; }

        /// <summary>A doll is set down so far from whoever made it, toward the one it is made after.</summary>
        public const float AtHand = 1.5f;

        public void Apply(in EffectContext ctx)
        {
            World world = ctx.World;
            int count = (int)Count.At(ctx.Rank);
            RemoveOldest(world, ctx.Caster, count);
            if ((Kind == SummonKind.Hawk || Kind == SummonKind.Doll) && (ctx.Target == null || ctx.Target.Role == UnitRole.Structure || !EffectTargets.Matches(ctx.Caster.Team, ctx.Target, Affects.Enemies))) return; // it sits on somebody
            Vec2 middle = Kind == SummonKind.Doll ? ctx.Caster.Position + (ctx.Target!.Position - ctx.Caster.Position).Normalized * AtHand : SummonKinds.Stands(Kind) ? ctx.Point : Kind == SummonKind.Hawk ? ctx.Target!.Position + SummonSystem.Perch : ctx.Caster.Position;
            for (int i = 0; i < count && world.Units.Count < world.Units.Capacity; i++)
            {
                double turn = 2.0 * Math.PI * i / count;
                Vec2 at = count == 1 ? middle : middle + new Vec2(Across * (float)Math.Cos(turn), Across * (float)Math.Sin(turn));
                Bring(ctx, at);
            }
        }

        private void Bring(in EffectContext ctx, Vec2 at)
        {
            Unit owner = ctx.Caster;
            Unit unit = ctx.World.Units.Spawn(Kind == SummonKind.Doll ? ctx.Target!.Team : owner.Team, at, SummonKinds.Radius(Kind));
            unit.Archetype = SummonKinds.Id(Kind);
            unit.Facing = owner.Facing;
            unit.Stats.SetBase(StatId.MaxHealth, Health.At(ctx.Rank));
            unit.Summon = new SummonState
            {
                Kind = Kind,
                Ability = Ability,
                Owner = owner.Id,
                SinceTick = ctx.World.Tick,
                EndTick = ctx.World.Tick + SimInfo.SecondsToTicks(Seconds.At(ctx.Rank)),
                Quarry = ctx.Target != null && ctx.Target.Team != owner.Team ? ctx.Target.Id : UnitId.None,
            };
            if (Kind == SummonKind.Doll)
                unit.Thread.Tie(ctx.Target!, owner.Id, Felt.At(ctx.Rank), Snap, unit.Summon.EndTick, unit.Summon.EndTick - ctx.World.Tick);
            if (SummonKinds.IsDevice(Kind)) unit.Role = UnitRole.Device; // struck so many times, and in nobody's way
            else
            {
                unit.Stats.SetBase(StatId.AttackDamage, Damage.At(ctx.Rank) + Scaling.From(owner.Stats));
                unit.Stats.SetBase(StatId.AttackSpeed, RatAttackSpeed);
                unit.Stats.SetBase(StatId.AttackRange, SummonKinds.AttackRange(Kind));
                unit.Stats.SetBase(StatId.MoveSpeed, RatSpeed);
                unit.GoldBounty = RatBounty;
            }
            unit.SightRange = Sight;
            if (Kind == SummonKind.Magpie) owner.Echo.Send(unit.Id, unit.Summon.EndTick);
            unit.RestoreFullHealth();
        }

        /// <summary>With <paramref name="more"/> to come, those that came first go until there is room under the most.</summary>
        private void RemoveOldest(World world, Unit owner, int more)
        {
            while (true)
            {
                Unit? oldest = null;
                int standing = 0;
                foreach (Unit unit in world.Units)
                {
                    if (unit.Summon.Kind != Kind || unit.Summon.Owner != owner.Id || unit.IsDead) continue;
                    standing++;
                    if (oldest == null || unit.TeamSerial < oldest.TeamSerial) oldest = unit;
                }
                if (oldest == null || standing + more <= Most) return;
                world.Units.Despawn(oldest.Id);
            }
        }

        public static SummonEffect Read(ObjectReader r)
        {
            var effect = new SummonEffect
            {
                Ability = EffectOwner.AbilityOf(r.Path),
                Kind = r.RequireEnum<SummonKind>("summons"),
                Count = r.OptionalRanked("count", 1f),
                Most = r.OptionalInt("most", 1),
                Across = r.OptionalFloat("ring", Ring),
                Seconds = r.RequireRanked("seconds"),
                Health = r.RequireRanked("health"),
                Sight = r.OptionalFloat("sight", 0f),
            };
            if (effect.Kind == SummonKind.Rat)
            {
                effect.Damage = r.RequireRanked("damage");
                effect.Scaling = Scaling.Read(r);
                if (effect.Damage.Min <= 0f) r.Error("damage must be positive");
            }
            else if (effect.Kind == SummonKind.Doll)
            {
                effect.Felt = r.RequireRanked("felt");
                effect.Snap = r.RequireFloat("snap");
                if (effect.Felt.Min <= 0f || effect.Felt.Max > 1f || !(effect.Snap > AtHand)) r.Error("felt must be above 0 and at most 1 and snap more than the doll is set down from its maker");
            }
            else if (effect.Kind == SummonKind.None) r.Error("summons must be Rat, Glass, Rod, Grave, Hawk, Loaf, Doll, Snare or Magpie");
            if (effect.Seconds.Min <= 0f || effect.Health.Min <= 0f) r.Error("seconds and health must be positive");
            if (effect.Count.Min < 1f || effect.Count.Max > effect.Most) r.Error("count must be from 1 to most");
            return effect;
        }
    }
}
