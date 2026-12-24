using System;
using System.Collections.Generic;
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
    /// What every bot can do, whatever decides when: read the perception, cast, shop, learn and find its lane.
    /// Each reads only the <see cref="BotContext"/>, never the world.
    /// </summary>
    public static class BotSkills
    {
        public static float HealthShare(BotSelf me) => me.Health / me.MaxHealth;

        public static float HealthShare(in Sighting u) => u.MaxHealth > 0f ? u.Health / u.MaxHealth : 0f;

        /// <summary>True for an enemy (not a neutral monster) the team can see and hurt.</summary>
        public static bool IsFoe(in Sighting u, TeamId me) =>
            u.Visible && u.Team != me && u.Team != TeamId.Neutral && !u.IsInvulnerable;

        /// <summary>
        /// True if fighting at <paramref name="at"/> means being shot by an enemy Bulwark: one reaches there, and no
        /// Levy is there to tank it or the fight <paramref name="drawsFire"/> (hurting a Claimant does, Levies or not).
        /// </summary>
        public static bool Covered(TeamPerception seen, TeamId team, Vec2 at, bool drawsFire = false)
        {
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting tower = seen[i];
                if (tower.Brain != BrainKind.Bulwark || tower.Team == team) continue;
                float reach = tower.AttackRange + tower.Radius + 1f;
                if (Vec2.DistanceSquared(tower.Position, at) > reach * reach) continue;
                if (drawsFire || !AlliedLevyNear(seen, team, tower.Position, reach)) return true;
            }
            return false;
        }

        public static bool AlliedLevyNear(TeamPerception seen, TeamId team, Vec2 at, float range)
        {
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting u = seen[i];
                if (u.Team == team && u.Brain == BrainKind.Levy && Vec2.DistanceSquared(u.Position, at) <= range * range) return true;
            }
            return false;
        }

        /// <summary>The nearest visible enemy Claimant within <paramref name="range"/> of <paramref name="at"/>, or −1.</summary>
        public static int NearestEnemyClaimant(TeamPerception seen, TeamId team, Vec2 at, float range)
        {
            int best = -1;
            float bestDistance = range * range;
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting u = seen[i];
                if (!IsFoe(u, team) || u.Role != UnitRole.Claimant) continue;
                float d = Vec2.DistanceSquared(at, u.Position);
                if (d <= bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }

        public static int NearestAlliedClaimant(TeamPerception seen, BotSelf me, float range)
        {
            int best = -1;
            float bestDistance = range * range;
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting u = seen[i];
                if (u.Id == me.Id || u.Team != me.Team || u.Role != UnitRole.Claimant) continue;
                float d = Vec2.DistanceSquared(me.Position, u.Position);
                if (d <= bestDistance)
                {
                    bestDistance = d;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>
        /// Casts the first ready, affordable ability that can reach a sensible target. True if it did. Abilities
        /// that plant a stance (Rook's ballista) are left alone: judging when to plant needs more than this.
        /// </summary>
        /// <param name="lead">Aims where a walking target will be, seen so many ticks late; at where it was seen if negative.</param>
        public static bool TryCast(BotContext context, BotSelf me, in Sighting target, int lead = -1)
        {
            long tick = context.Tick;
            if (me.Casting || !me.CanCast) return false;
            float distance = Vec2.Distance(me.Position, target.Position);
            CommandQueue commands = context.Commands;
            for (int slot = 0; slot <= AbilitySlots.Ultimate; slot++)
            {
                BotAbility ability = me.Abilities[slot];
                AbilityDefinition? def = ability.Definition;
                if (def == null || !ability.IsLearned || !ability.IsReady(tick) || me.Resource < def.Cost.At(ability.Rank)) continue;
                if (IsStance(def)) continue;

                switch (def.Targeting.Type)
                {
                    case TargetingType.Self:
                        if (distance > SelfReach(def, ability.Rank)) continue;
                        commands.Enqueue(Command.Cast(me.Id, slot, me.Position, me.Id));
                        return true;
                    case TargetingType.Unit:
                        if (def.Targeting.Filter == TargetFilter.Ally)
                        {
                            int friend = NearestAlliedClaimant(context.Perception, me, def.Targeting.Range);
                            if (friend < 0) continue;
                            Sighting f = context.Perception[friend];
                            commands.Enqueue(Command.Cast(me.Id, slot, f.Position, f.Id));
                            return true;
                        }
                        if (distance > def.Targeting.Range + 1f) continue;
                        commands.Enqueue(Command.Cast(me.Id, slot, target.Position, target.Id));
                        return true;
                    default: // Point and Direction: at the target
                        Vec2 aim = lead < 0 ? target.Position : Ahead(me.Position, in target, def, ability.Rank, lead);
                        if (Vec2.Distance(me.Position, aim) > def.Targeting.Range + 1f) continue;
                        commands.Enqueue(Command.Cast(me.Id, slot, aim, UnitId.None));
                        return true;
                }
            }
            return false;
        }

        /// <summary>Farther ahead than this is no aim but a guess.</summary>
        public const float MostLead = 4f;

        /// <summary>
        /// Where a target that walks on as it was seen will be when the ability gets there: after what the bot sees late,
        /// the wind-up, and the flight or the delay on the ground.
        /// </summary>
        public static Vec2 Ahead(Vec2 from, in Sighting target, AbilityDefinition def, int rank, int late)
        {
            float seconds = def.CastTime, speed = 0f;
            for (int i = 0; i < def.Effects.Count; i++)
                if (def.Effects[i] is SpawnProjectileEffect p) speed = p.Speed.At(rank);
                else if (def.Effects[i] is SpawnAreaEffect a) seconds += a.Delay.At(rank);
            float ticks = late + seconds * SimInfo.TicksPerSecond;
            if (speed > 0f) ticks += Vec2.Distance(from, target.Position + target.Moved * ticks) / speed * SimInfo.TicksPerSecond;
            Vec2 lead = target.Moved * ticks;
            return target.Position + (lead.Length > MostLead ? lead.Normalized * MostLead : lead);
        }

        /// <summary>How near an enemy must be for what a bot casts on itself: a fight has begun.</summary>
        private const float FightRange = 6f;

        /// <summary>
        /// The same for one ability: where it strikes around the caster, no further than it reaches. Bots cast Solar Wind
        /// (3 m) and the like at 6 m, on nobody, and the Claimants who have them lost for it (playtest i).
        /// </summary>
        public static float SelfReach(AbilityDefinition def, int rank)
        {
            float reach = 0f;
            for (int i = 0; i < def.Effects.Count; i++)
                reach = Math.Max(reach, def.Effects[i] switch
                {
                    DamageEffect e when e.Affects != Affects.Allies && e.Area.Shape == AreaShape.Circle => e.Area.Radius,
                    SpawnAreaEffect e when e.Affects != Affects.Allies => e.Radius.At(rank),
                    _ => 0f,
                });
            return reach > 0f ? Math.Min(FightRange, reach) : FightRange;
        }

        /// <summary>
        /// Casts at <paramref name="target"/> if it may and can, else attacks it (leaving a cast in progress alone).
        /// True if it cast.
        /// </summary>
        public static bool Engage(BotContext context, BotSelf me, in Sighting target, bool mayCast = true, int lead = -1)
        {
            if (mayCast && target.Role != UnitRole.Device && TryCast(context, me, target, lead)) return true;
            if (me.Casting || me.Order.Type == OrderType.Cast) return false; // let the cast finish
            if (me.Order.Type != OrderType.Attack || me.Order.Target != target.Id)
                context.Commands.Enqueue(Command.Attack(me.Id, target.Id));
            return false;
        }

        /// <summary>Moves to <paramref name="point"/> unless already there or already on the way.</summary>
        public static void MoveTo(CommandQueue commands, BotSelf me, Vec2 point)
        {
            if (Vec2.DistanceSquared(me.Position, point) > 4f &&
                (me.Order.Type != OrderType.Move || Vec2.DistanceSquared(me.Order.Point, point) > 4f))
                commands.Enqueue(Command.Move(me.Id, point));
        }

        /// <summary>
        /// What a passage must save, in metres as the crow flies, to be worth the wait at its door: less, and the walk round the
        /// walls from its exit eats it up (the middle of the King's Road is no nearer).
        /// </summary>
        private const float WorthADoor = 35f;

        /// <summary>The same for a long way, through a passage of its team's where that is shorter.</summary>
        public static void Travel(BotContext context, Vec2 point)
        {
            BotSelf me = context.Me;
            Vec2 goal = point;
            float shortest = Vec2.Distance(me.Position, point) - WorthADoor;
            for (int i = 0; i < context.News.Passages.Count; i++)
            {
                Passage p = context.News.Passages[i];
                float through = Vec2.Distance(me.Position, p.Door) + Vec2.Distance(p.Exit, point);
                if (p.Team != me.Team || through >= shortest || !context.News.IsOpen(p)) continue;
                shortest = through;
                goal = p.Door;
            }
            MoveTo(context.Commands, me, goal);
        }

        private static bool IsStance(AbilityDefinition def)
        {
            for (int i = 0; i < def.Effects.Count; i++)
                if (def.Effects[i] is DeployEffect) return true;
            return false;
        }

        /// <summary>One point a call: the ultimate when allowed, otherwise the lowest-ranked basic ability that may rise.</summary>
        public static void SpendSkillPoint(CommandQueue commands, BotSelf me)
        {
            if (me.SkillPoints <= 0) return;
            int level = me.Level;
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
                    BotAbility a = me.Abilities[slot];
                    if (a.Definition == null || a.Rank >= Progression.MaxRankAt(slot, level) || a.Rank >= a.Definition.MaxRank) continue;
                    if (pick < 0 || a.Rank < me.Abilities[pick].Rank) pick = slot;
                }
            }
            if (pick >= 0) commands.Enqueue(Command.LevelUp(me.Id, pick));
        }
    }

    /// <summary>Where a bot belongs: its lane, its fountain and the way to the enemy Throne.</summary>
    public sealed class LaneSeat
    {
        public Lane Lane { get; }
        /// <summary>The Claimant's role (a jungler clears its camps between fights, if its profile jungles).</summary>
        public Claimants.ClaimantRole Role { get; }
        public Vec2 Fountain { get; }
        public float FountainRadius { get; }
        public Vec2 EnemyThrone { get; }
        /// <summary>The Claimant it plays, and who says what to buy for it (<see cref="BotShopping"/>); null: it buys nothing.</summary>
        public string Claimant { get; }
        public BuildAdvisor? Advisor { get; }
        /// <summary>Where it sets a candle or a trap down as it comes by: the middle of every bush.</summary>
        public IReadOnlyList<Vec2> Hideouts { get; }
        private readonly bool _reverse;

        public LaneSeat(TeamId team, Lane lane, TeamSpawn fountain, Vec2 enemyThrone, Claimants.ClaimantRole role = Claimants.ClaimantRole.Mid,
            string claimant = "", BuildAdvisor? advisor = null, IReadOnlyList<Vec2>? hideouts = null)
        {
            Hideouts = hideouts ?? Array.Empty<Vec2>();
            Claimant = claimant;
            Advisor = advisor;
            Lane = lane;
            Role = role;
            _reverse = team == TeamId.Team2;
            Fountain = fountain.Position;
            FountainRadius = fountain.Radius;
            EnemyThrone = enemyThrone;
        }

        public bool AtFountain(BotSelf me) => Vec2.DistanceSquared(me.Position, Fountain) <= FountainRadius * FountainRadius;

        /// <summary>
        /// Just behind the allied Levy of its lane that is nearest the enemy Throne; with no Levy out, the lane's
        /// second waypoint from home (by the outer Bulwark).
        /// </summary>
        public Vec2 Rally(TeamPerception seen, BotSelf me) => Rally(seen, me, Lane);

        /// <summary>The same for any <paramref name="lane"/>: just behind its allied Levy nearest the enemy Throne.</summary>
        public Vec2 Rally(TeamPerception seen, BotSelf me, Lane lane)
        {
            int front = -1;
            float frontDistance = float.MaxValue;
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting u = seen[i];
                if (u.Team != me.Team || u.Brain != BrainKind.Levy || u.Lane != lane) continue;
                float d = Vec2.DistanceSquared(u.Position, EnemyThrone);
                if (d < frontDistance)
                {
                    frontDistance = d;
                    front = i;
                }
            }
            if (front < 0) return LanePoint(lane, 1);
            Vec2 at = seen[front].Position;
            Vec2 back = Fountain - at;
            return back.LengthSquared > 0f ? at + back.Normalized * 2f : at;
        }

        public Vec2 LanePoint(int index) => LanePoint(Lane, index);

        /// <summary>Waypoint <paramref name="index"/> of <paramref name="lane"/>, counted from its own base.</summary>
        public Vec2 LanePoint(Lane lane, int index)
        {
            Vec2[] points = lane.Waypoints;
            if (index >= points.Length) index = points.Length - 1;
            return _reverse ? points[points.Length - 1 - index] : points[index];
        }
    }
}
