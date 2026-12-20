using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// Something that plays one Claimant by enqueuing commands, exactly as a player does. Called before each tick.
    /// </summary>
    public interface IBot
    {
        UnitId Unit { get; }
        void Think(World world);
    }

    /// <summary>
    /// The simplest bot that plays a whole match (docs/BLUEPRINT.md §6): it holds a lane, fights what it can see,
    /// casts whatever is ready, shops, and goes home to heal. No objectives, no teamwork, no memory. It exists so a
    /// full match can be played headless to a winner; the utility-AI bots of M4 replace it.
    /// Thinks five times a second, staggered so a team's bots do not all think on the same tick.
    /// </summary>
    public sealed class DummyBot : IBot
    {
        public const int ThinkEveryTicks = 6;
        /// <summary>How far it looks for a fight.</summary>
        public const float AggroRange = 8f;
        /// <summary>Health share below which it goes home.</summary>
        public const float RetreatBelow = 0.3f;
        /// <summary>Health share it waits for in the fountain.</summary>
        public const float HealedAt = 0.95f;

        private readonly Lane _lane;
        private readonly bool _reverse;
        private readonly Vec2 _fountain;
        private readonly float _fountainRadius;
        private readonly Vec2 _enemyThrone;
        private readonly int _phase;

        public UnitId Unit { get; }

        public DummyBot(Unit me, Lane lane, TeamSpawn fountain, Vec2 enemyThrone, int phase)
        {
            Unit = me.Id;
            _lane = lane;
            _reverse = me.Team == TeamId.Team2;
            _fountain = fountain.Position;
            _fountainRadius = fountain.Radius;
            _enemyThrone = enemyThrone;
            _phase = phase % ThinkEveryTicks;
        }

        public void Think(World world)
        {
            if (world.Tick % ThinkEveryTicks != _phase) return;
            if (!world.Units.TryGet(Unit, out Unit? me)) return;

            SpendSkillPoint(world, me);
            Shop(world, me);
            if (me.IsDead) return;

            float health = me.Health / me.Stats.Get(StatId.MaxHealth);
            bool home = Vec2.DistanceSquared(me.Position, _fountain) <= _fountainRadius * _fountainRadius;
            if (home && health < HealedAt)
            {
                if (me.Order.Type != OrderType.None) world.Commands.Enqueue(Command.Stop(me.Id));
                return;
            }
            if (me.Order.Type == OrderType.Recall) return; // channelling: any new order would break it
            Unit? target = ChooseTarget(world, me);
            if (health < RetreatBelow)
            {
                if (target == null || target.Role != UnitRole.Claimant) world.Commands.Enqueue(Command.Recall(me.Id));
                else world.Commands.Enqueue(Command.Move(me.Id, _fountain));
                return;
            }

            if (target != null)
            {
                if (TryCast(world, me, target)) return;
                if (me.Casting.IsActive || me.Order.Type == OrderType.Cast) return; // let the cast finish
                if (me.Order.Type != OrderType.Attack || me.Order.Target != target.Id)
                    world.Commands.Enqueue(Command.Attack(me.Id, target.Id));
                return;
            }

            Vec2 rally = Rally(world, me);
            if (Vec2.DistanceSquared(me.Position, rally) > 4f &&
                (me.Order.Type != OrderType.Move || Vec2.DistanceSquared(me.Order.Point, rally) > 4f))
                world.Commands.Enqueue(Command.Move(me.Id, rally));
        }

        // ---------------- Choosing a fight ----------------

        /// <summary>
        /// The best enemy in sight within <see cref="AggroRange"/>: Claimants first, then Levies, then structures,
        /// nearest first; never neutral monsters, and never anything an enemy Bulwark covers unless an allied Levy
        /// stands in that Bulwark's range to take its shots.
        /// </summary>
        private static Unit? ChooseTarget(World world, Unit me)
        {
            Unit? best = null;
            float bestScore = float.MaxValue;
            foreach (Unit u in world.Units)
            {
                if (u.Team == me.Team || u.Team == TeamId.Neutral || u.IsDead || u.IsInvulnerable || u.Hidden.IsActive) continue;
                float distance = Vec2.Distance(me.Position, u.Position);
                if (distance > AggroRange + u.Radius || !world.CanSee(me.Team, u)) continue;
                if (Covered(world, me, u)) continue;
                float score = distance + (u.Role == UnitRole.Claimant ? 0f : u.Role == UnitRole.Expendable ? 100f : 200f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = u;
                }
            }
            return best;
        }

        /// <summary>True if attacking <paramref name="target"/> means standing under an enemy Bulwark with no Levy to tank it.</summary>
        private static bool Covered(World world, Unit me, Unit target)
        {
            foreach (Unit tower in world.Units)
            {
                if (tower.Brain.Kind != BrainKind.Bulwark || tower.Team == me.Team || tower.IsDead) continue;
                float reach = tower.Stats.Get(StatId.AttackRange) + tower.Radius + 1f;
                if (Vec2.DistanceSquared(tower.Position, target.Position) > reach * reach) continue;
                if (!AlliedLevyNear(world, me.Team, tower.Position, reach)) return true;
            }
            return false;
        }

        private static bool AlliedLevyNear(World world, TeamId team, Vec2 at, float range)
        {
            foreach (Unit u in world.Units)
                if (u.Team == team && u.Brain.Kind == BrainKind.Levy && !u.IsDead && Vec2.DistanceSquared(u.Position, at) <= range * range)
                    return true;
            return false;
        }

        /// <summary>Casts the first ready, affordable ability that can reach a sensible target. True if it did.</summary>
        private static bool TryCast(World world, Unit me, Unit target)
        {
            if (me.Casting.IsActive || !me.CanCast(world.Tick)) return false;
            float distance = Vec2.Distance(me.Position, target.Position);
            for (int slot = 0; slot <= AbilitySlots.Ultimate; slot++)
            {
                AbilitySlot ability = me.Abilities[slot];
                AbilityDefinition? def = ability.Definition;
                if (def == null || !ability.IsLearned || !ability.IsReady(world.Tick) || me.Resource < def.Cost.At(ability.Rank)) continue;
                if (IsStance(def)) continue; // a dummy cannot judge when to plant a ballista

                switch (def.Targeting.Type)
                {
                    case TargetingType.Self:
                        if (distance > 6f) continue;
                        world.Commands.Enqueue(Command.Cast(me.Id, slot, me.Position, me.Id));
                        return true;
                    case TargetingType.Unit:
                        if (def.Targeting.Filter == TargetFilter.Ally)
                        {
                            Unit? friend = NearestAlliedClaimant(world, me, def.Targeting.Range);
                            if (friend == null) continue;
                            world.Commands.Enqueue(Command.Cast(me.Id, slot, friend.Position, friend.Id));
                            return true;
                        }
                        if (distance > def.Targeting.Range + 1f) continue;
                        world.Commands.Enqueue(Command.Cast(me.Id, slot, target.Position, target.Id));
                        return true;
                    default: // Point and Direction: at the target
                        if (distance > def.Targeting.Range + 1f) continue;
                        world.Commands.Enqueue(Command.Cast(me.Id, slot, target.Position, UnitId.None));
                        return true;
                }
            }
            return false;
        }

        private static bool IsStance(AbilityDefinition def)
        {
            for (int i = 0; i < def.Effects.Count; i++)
                if (def.Effects[i] is DeployEffect) return true;
            return false;
        }

        private static Unit? NearestAlliedClaimant(World world, Unit me, float range)
        {
            Unit? best = null;
            float bestDistance = range * range;
            foreach (Unit u in world.Units)
            {
                if (u == me || u.Team != me.Team || u.Role != UnitRole.Claimant || u.IsDead) continue;
                float d = Vec2.DistanceSquared(me.Position, u.Position);
                if (d <= bestDistance)
                {
                    bestDistance = d;
                    best = u;
                }
            }
            return best;
        }

        // ---------------- Holding the lane ----------------

        /// <summary>
        /// Just behind the allied Levy of its lane that is nearest the enemy Throne; with no Levy out, the lane's
        /// second waypoint from home (by the outer Bulwark).
        /// </summary>
        private Vec2 Rally(World world, Unit me)
        {
            Unit? front = null;
            float frontDistance = float.MaxValue;
            foreach (Unit u in world.Units)
            {
                if (u.Team != me.Team || u.Brain.Kind != BrainKind.Levy || u.IsDead || u.Brain.Lane != _lane) continue;
                float d = Vec2.DistanceSquared(u.Position, _enemyThrone);
                if (d < frontDistance)
                {
                    frontDistance = d;
                    front = u;
                }
            }
            if (front == null) return LanePoint(1);
            Vec2 back = _fountain - front.Position;
            return back.LengthSquared > 0f ? front.Position + back.Normalized * 2f : front.Position;
        }

        private Vec2 LanePoint(int index)
        {
            Vec2[] points = _lane.Waypoints;
            if (index >= points.Length) index = points.Length - 1;
            return _reverse ? points[points.Length - 1 - index] : points[index];
        }

        // ---------------- Growing ----------------

        /// <summary>One point a think: the ultimate when allowed, otherwise the lowest-ranked basic ability that may rise.</summary>
        private static void SpendSkillPoint(World world, Unit me)
        {
            if (me.SkillPoints <= 0) return;
            int level = me.Stats.Level;
            int pick = -1;
            if (me.Abilities[AbilitySlots.Ultimate].Definition != null &&
                me.Abilities[AbilitySlots.Ultimate].Rank < Progression.MaxRankAt(AbilitySlots.Ultimate, level))
            {
                pick = AbilitySlots.Ultimate;
            }
            else
            {
                for (int slot = 0; slot < AbilitySlots.Ultimate; slot++)
                {
                    AbilitySlot a = me.Abilities[slot];
                    if (a.Definition == null || a.Rank >= Progression.MaxRankAt(slot, level) || a.Rank >= a.Definition.MaxRank) continue;
                    if (pick < 0 || a.Rank < me.Abilities[pick].Rank) pick = slot;
                }
            }
            if (pick >= 0) world.Commands.Enqueue(Command.LevelUp(me.Id, pick));
        }

        /// <summary>When at the shop (or dead), buys the dearest regalia it can afford and has room for.</summary>
        private static void Shop(World world, Unit me)
        {
            Shop? shop = world.Shop;
            if (shop == null || !shop.CanShop(me)) return;
            bool freeSlot = false;
            for (int s = 0; s < Inventory.Slots; s++) if (me.Regalia[s] == null) freeSlot = true;

            RegaliaCatalogue catalogue = shop.Catalogue;
            int best = -1;
            int bestCost = 0;
            for (int i = 0; i < catalogue.Count; i++)
            {
                RegaliaDefinition r = catalogue[i];
                int price = Items.Shop.PriceFor(me, r, out int usedSlots);
                if (price > me.Gold || (!freeSlot && usedSlots == 0) || r.Cost <= bestCost) continue;
                best = i;
                bestCost = r.Cost;
            }
            if (best >= 0) world.Commands.Enqueue(Command.Buy(me.Id, best));
        }
    }
}
