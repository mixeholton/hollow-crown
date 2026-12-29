using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// What every bot can do, whatever decides when: read the perception, cast, shop, learn and find its lane.
    /// Each reads only the <see cref="BotContext"/>, never the world.
    /// </summary>
    public static partial class BotSkills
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
                if (me.Is(u.Id) || u.IsLikeness || u.Team != me.Team || u.Role != UnitRole.Claimant) continue;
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
        /// that plant a stance (Rook's ballista) are left alone: <see cref="BotStance"/> judges when to plant.
        /// </summary>
        /// <param name="lead">Aims where a walking target will be, seen so many ticks late; at where it was seen if negative.</param>
        public static bool TryCast(BotContext context, BotSelf me, in Sighting target, int lead = -1)
        {
            long tick = context.Tick;
            if (me.Casting || !me.CanCast) return false;
            CommandQueue commands = context.Commands;
            for (int slot = 0; slot < AbilitySlots.Count; slot++)
            {
                if (!AbilitySlots.IsOwn(slot)) continue;
                BotAbility ability = me.Abilities[slot];
                AbilityDefinition? def = ability.Definition;
                if (def == null || !me.IsAble(slot, tick)) continue;
                if (def.CostsHealth && me.Health - def.Cost.At(ability.Rank) < BloodKept * me.MaxHealth) continue;
                if (IsStance(def) || IsTrade(def) || !IsRipe(me, def, tick) || !SuitsTheTide(me, def, target) || !IsTimely(context, me, slot, def, target, lead) || !me.HasHands(def.Body)) continue;
                Vec2 from = me.PlaceOf(def.Body);
                float distance = Vec2.Distance(from, target.Position);

                switch (def.Targeting.Type)
                {
                    case TargetingType.Self:
                        if ((Nearer(me, distance, target) > SelfReach(def, ability.Rank) && !Baits(context, me, slot, target)) || !OnTheLine(context, me, def, ability.Rank, target) || !HasTied(me, def, tick)) continue;
                        commands.Enqueue(Command.Cast(me.Id, slot, me.Position, me.Id));
                        return true;
                    case TargetingType.Unit:
                        if (def.Targeting.Filter == TargetFilter.OwnLevy)
                        {
                            int host = LevyBeside(context.Perception, me, def, target);
                            if (host < 0) continue;
                            commands.Enqueue(Command.Cast(me.Id, slot, context.Perception[host].Position, context.Perception[host].Id));
                            return true;
                        }
                        if (def.Targeting.Filter == TargetFilter.Ally || def.Targeting.Filter == TargetFilter.Companion)
                        {
                            int friend = TakesOn(def) ? BurdenedAlly(context.Perception, me, def.Targeting.Range) : Mends(def) ? NeediestAlly(context.Perception, me, def.Targeting.Range) : NearestAlliedClaimant(context.Perception, me, def.Targeting.Range);
                            if (friend < 0) continue;
                            Sighting f = context.Perception[friend];
                            commands.Enqueue(Command.Cast(me.Id, slot, f.Position, f.Id));
                            return true;
                        }
                        if (distance > def.Targeting.Range + 1f) continue;
                        commands.Enqueue(Command.Cast(me.Id, slot, target.Position, target.Id));
                        return true;
                    default: // Point and Direction: at the target
                        Vec2 aim = lead < 0 ? target.Position : Ahead(from, in target, def, ability.Rank, lead);
                        if (!ComesUp(context, me, def, ability.Rank, target) || !MayChange(context, me, def, target) || HasBait(me, slot, tick)) continue;
                        if (BotBaking.IsLoaf(def) && !BotBaking.TryFind(context, me, def, out aim)) continue;
                        if (!HasFare(context, me, def, ability.Rank, target, ref aim)) continue;
                        if (Vec2.Distance(from, aim) > def.Targeting.Range) aim = AtItsDoll(context, me, def, target, aim);
                        if (IsCurtain(def)) aim = me.Position + (aim - me.Position) * 0.5f;
                        if (Vec2.Distance(from, aim) > def.Targeting.Range + 1f) continue;
                        commands.Enqueue(Command.Cast(me.Id, slot, aim, UnitId.None));
                        return true;
                }
            }
            return false;
        }

        /// <summary>A bot pays for nothing with the last of its health: so much of it stays.</summary>
        public const float BloodKept = 0.35f;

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
                else if (def.Effects[i] is SummonEffect { Kind: SummonKind.Snare }) seconds += (float)SnareSystem.SetTicks / SimInfo.TicksPerSecond;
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
                    ShatterEffect e => e.Area.Radius,
                    BroachEffect e => e.Area.Radius,
                    CollectEffect e => e.Area.Radius,
                    ChainEffect { Area: { Shape: AreaShape.Circle } } e => e.Area.Radius,
                    DonEffect _ => PeltReach,
                    TakePostEffect _ => PeltReach, // the watch is for those who are at him
                    LikenessEffect _ => FightRange,
                    QuenchEffect e => Around(e.On),
                    EachBodyEffect e => Around(e.Do),
                    SpawnAreaEffect e when e.Affects != Affects.Allies => e.Radius.At(rank),
                    ArcEffect { Between: ArcEnds.Bodies } e => e.Reach.At(rank), // where exactly the line itself will say
                    _ => 0f,
                });
            return reach > 0f ? Math.Min(Lines(def) ? reach : FightRange, reach) : FightRange;
        }

        private static bool Lines(AbilityDefinition def) => def.Effects.Count > 0 && def.Effects[0] is ArcEffect { Between: ArcEnds.Bodies };

        private static float Around(IEffect[] effects)
        {
            float reach = 0f;
            for (int i = 0; i < effects.Length; i++)
                if (effects[i] is DamageEffect { Area: { Shape: AreaShape.Circle } } e) reach = Math.Max(reach, e.Area.Radius);
                else if (effects[i] is SpawnAreaEffect a) reach = Math.Max(reach, a.Radius.Min);
            return reach;
        }

        /// <summary>
        /// Casts at <paramref name="target"/> if it may and can, else attacks it (leaving a cast in progress alone).
        /// True if it cast.
        /// </summary>
        public static bool Engage(BotContext context, BotSelf me, in Sighting target, bool mayCast = true, int lead = -1)
        {
            if (mayCast && target.Role != UnitRole.Device && TryCast(context, me, target, lead)) return true;
            if (me.Casting || me.Order.Type == OrderType.Cast) return false; // let the cast finish
            Sighting next = NextDoor(context, me, target);
            if (me.Order.Type != OrderType.Attack || me.Order.Target != next.Id)
                context.Commands.Enqueue(Command.Attack(me.Id, next.Id));
            BotBodies.Surround(context, me, in next);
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
}
