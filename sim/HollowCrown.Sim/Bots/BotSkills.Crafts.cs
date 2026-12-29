using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>What a bot must know of one Claimant's craft or another's to use it with any sense.</summary>
    public static partial class BotSkills
    {
        /// <summary>From here on what most of Hedda's pelts do is of use.</summary>
        private const float PeltReach = 3f;

        /// <summary>Isolde draws her threads tight only while there are some: soon after she tied them, as her own cooldown tells.</summary>
        private static bool HasTied(BotSelf me, AbilityDefinition def, long tick)
        {
            if (def.Effects.Count == 0 || !(def.Effects[0] is TightenEffect)) return true;
            for (int slot = 0; slot < AbilitySlots.Count; slot++)
            {
                BotAbility a = me.Abilities[slot];
                if (!a.IsLearned) continue;
                for (int i = 0; i < a.Definition!.Effects.Count; i++)
                    if (a.Definition.Effects[i] is TieEffect && a.ReadyAtTick - tick >= SimInfo.SecondsToTicks(a.Definition.Cooldown.At(a.Rank) * MostHaste - DrawWithin)) return true;
            }
            return false;
        }

        /// <summary>Seconds after which a bot trusts no thread to hold, and the least a cooldown is likely to be cut down to.</summary>
        private const float DrawWithin = 4f, MostHaste = 0.7f;

        /// <summary>From nearer than this to the enemy Wilmot need not go down to come up; and a grave no nearer to it than this is no use.</summary>
        private const float UpFrom = 3.5f, UpWithin = 3f;

        /// <summary>Wilmot goes down only to come up beside the one he is after: with a grave of his side's there.</summary>
        private static bool ComesUp(BotContext context, BotSelf me, AbilityDefinition def, int rank, in Sighting target)
        {
            if (def.Effects.Count == 0 || !(def.Effects[0] is RiseEffect rise)) return true;
            if (Vec2.Distance(me.Position, target.Position) < UpFrom) return false;
            for (int i = 0; i < context.Perception.Count; i++)
            {
                Sighting u = context.Perception[i];
                if (u.Team == me.Team && u.Summon == SummonKind.Grave && Vec2.Distance(u.Position, target.Position) <= UpWithin
                    && Vec2.Distance(u.Position, me.Position) <= rise.Range.At(rank)) return true;
            }
            return false;
        }

        /// <summary>
        /// Kesh climbs into a Levy only to burst out of it over the one he is after: the Levy in his reach nearest to that one,
        /// so near that the burst takes it in; −1 for none.
        /// </summary>
        private static int LevyBeside(TeamPerception seen, BotSelf me, AbilityDefinition def, in Sighting target)
        {
            if (def.Effects.Count == 0 || !(def.Effects[0] is HideInLevyEffect hide)) return -1;
            int best = -1;
            float least = BurstReach(hide.OnBurst);
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting u = seen[i];
                if (u.Team != me.Team || u.Brain != BrainKind.Levy || Vec2.Distance(u.Position, me.Position) > def.Targeting.Range) continue;
                float off = Vec2.Distance(u.Position, target.Position);
                if (off > least) continue;
                least = off;
                best = i;
            }
            return best;
        }

        private static float BurstReach(IEffect[] effects)
        {
            float reach = 0f;
            for (int i = 0; i < effects.Length; i++) if (effects[i] is DamageEffect e) reach = Math.Max(reach, e.Area.Radius);
            return reach;
        }

        /// <summary>Lightning between rods is let loose only when it would meet the target; true of whatever is not lightning.</summary>
        private static bool OnTheLine(BotContext context, BotSelf me, AbilityDefinition def, int rank, in Sighting target)
        {
            if (def.Effects.Count == 0 || !(def.Effects[0] is ArcEffect arc)) return true;
            Span<Vec2> ends = stackalloc Vec2[ArcEffect.MostEnds];
            int count = 1;
            ends[0] = me.Position;
            for (int i = 0; i < context.Perception.Count && count < ends.Length; i++)
            {
                Sighting u = context.Perception[i];
                if (arc.Between == ArcEnds.Bodies ? u.Id != me.Id && me.Is(u.Id) : u.Team == me.Team && u.Summon == SummonKind.Rod) ends[count++] = u.Position;
            }
            return arc.Crosses(ends.Slice(0, count), rank, target.Position, target.Radius);
        }

        /// <summary>One who is out of reach is struck through Griselda's doll of them, if that is not.</summary>
        private static Vec2 AtItsDoll(BotContext context, BotSelf me, AbilityDefinition def, in Sighting target, Vec2 aim)
        {
            if (!Makes(me, SummonKind.Doll)) return aim;
            for (int i = 0; i < context.Perception.Count; i++)
            {
                Sighting u = context.Perception[i];
                if (u.Summon == SummonKind.Doll && u.Team == target.Team && Vec2.Distance(u.Position, me.Position) <= def.Targeting.Range) return u.Position;
            }
            return aim;
        }

        private static bool Makes(BotSelf me, SummonKind kind)
        {
            for (int slot = 0; slot < AbilitySlots.Count; slot++)
            {
                AbilityDefinition? def = me.Abilities[slot].Definition;
                for (int i = 0; def != null && i < def.Effects.Count; i++) if (def.Effects[i] is SummonEffect s && s.Kind == kind) return true;
            }
            return false;
        }

        /// <summary>A curtain hides nobody behind the enemy: it is hung halfway.</summary>
        private static bool IsCurtain(AbilityDefinition def) => def.Effects.Count > 0 && def.Effects[0] is RaiseWallEffect { Cloth: true };

        /// <summary>Less of its health than this in the cask is not worth staving it in for.</summary>
        private const float WorthTheCask = 0.05f;

        /// <summary>Less of the most he may be owed than this is left to grow.</summary>
        private const float WorthCalling = 0.5f;

        /// <summary>A dish that is ready again sooner than this is not worth lighting the whole stove for.</summary>
        private const float WorthTheStove = 1.5f;

        /// <summary>
        /// Cuthbert's cask must have something in it, Cecily's organ a whole chord, Ambrose's ledger a debt worth calling in,
        /// and Ursel must have cooked half of what she can.
        /// </summary>
        private static bool IsRipe(BotSelf me, AbilityDefinition def, long tick)
        {
            for (int i = 0; i < def.Effects.Count; i++)
                if (def.Effects[i] is BroachEffect) return me.Cask >= WorthTheCask * me.MaxHealth;
                else if (def.Effects[i] is ChordEffect) return me.Notes == Units.ChordState.Room;
                else if (def.Effects[i] is CollectEffect) return me.LentOut >= WorthCalling;
                else if (def.Effects[i] is RefreshEffect) return HasCooked(me, tick);
                else if (def.Effects[i] is ChangeEndsEffect) return WantsOut(me, tick);
            return true;
        }

        /// <summary>With less of its health than this, and struck just now, a bot changes ends.</summary>
        private const float WorthChanging = 0.6f;

        private static bool WantsOut(BotSelf me, long tick) =>
            HealthShare(me) < WorthChanging && WasStruck(me, tick);

        private static bool WasStruck(BotSelf me, long tick) => me.LastAttackedAtTick > 0 && tick - me.LastAttackedAtTick <= SimInfo.TicksPerSecond;

        /// <summary>
        /// With less of her health than this, and struck just now, Sidony is somebody else, if the likeness is no more than so much
        /// worse off than she: whoever is after her goes on after what he took for her.
        /// </summary>
        private const float TradesBelow = 0.75f, WorseByAtMost = 0.1f;

        private static bool IsTrade(AbilityDefinition def) => def.Effects.Count > 0 && def.Effects[0] is TradeEffect;

        /// <summary>Whoever strikes at Sidony, in a fight or as she runs, has a likeness before him when she has had enough. True if she did.</summary>
        public static bool TryTrade(BotContext context, BotSelf me)
        {
            if (!me.HasLikeness || me.Casting || HealthShare(me) >= TradesBelow || !WasStruck(me, context.Tick) || me.LikenessShare < HealthShare(me) - WorseByAtMost) return false;
            for (int slot = 0; slot < AbilitySlots.Count; slot++)
            {
                if (!me.IsAble(slot, context.Tick) || !IsTrade(me.Abilities[slot].Definition!)) continue;
                context.Commands.Enqueue(Command.Cast(me.Id, slot, me.LikenessAt, UnitId.None));
                return true;
            }
            return false;
        }

        private static bool HasCooked(BotSelf me, long tick)
        {
            int known = 0, cooling = 0;
            for (int slot = 0; slot < AbilitySlots.Count; slot++)
            {
                if (slot == AbilitySlots.Ultimate || !AbilitySlots.IsOwn(slot) || !me.Abilities[slot].IsLearned) continue;
                known++;
                if (me.Abilities[slot].ReadyAtTick - tick > SimInfo.SecondsToTicks(WorthTheStove)) cooling++;
            }
            return cooling > 0 && 2 * cooling >= known;
        }

        /// <summary>One with more of its health than this needs no candle.</summary>
        private const float Whole = 0.95f;

        private static bool Mends(AbilityDefinition def)
        {
            for (int i = 0; i < def.Effects.Count; i++) if (def.Effects[i] is TaperEffect) return true;
            return false;
        }

        /// <summary>The allied Claimant within reach with the least of its health, if one is hurt, or −1.</summary>
        private static int NeediestAlly(TeamPerception seen, BotSelf me, float range)
        {
            int best = -1;
            float least = Whole;
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting u = seen[i];
                if (me.Is(u.Id) || u.IsLikeness || u.Team != me.Team || u.Role != UnitRole.Claimant || Vec2.DistanceSquared(me.Position, u.Position) > range * range) continue;
                if (HealthShare(u) >= least) continue;
                least = HealthShare(u);
                best = i;
            }
            return best;
        }

        /// <summary>A friend nearer than this to Pell is company; an enemy nearer than this to whoever he would stand in for is too many.</summary>
        private const float Company = 6f, Crowd = 4f;

        /// <summary>Pell changes places only to bring somebody among his friends, and not to land among theirs; true of whatever changes nobody.</summary>
        private static bool MayChange(BotContext context, BotSelf me, AbilityDefinition def, in Sighting target)
        {
            if (!Changes(def)) return true;
            if (target.Role != UnitRole.Claimant || NearestAlliedClaimant(context.Perception, me, Company) < 0) return false;
            for (int i = 0; i < context.Perception.Count; i++)
            {
                Sighting u = context.Perception[i];
                if (u.Id != target.Id && u.Role == UnitRole.Claimant && IsFoe(u, me.Team) && Vec2.Distance(u.Position, target.Position) < Crowd) return false;
            }
            return true;
        }

        /// <summary>
        /// Pell's box opens a second after he has laid it, where he stood: laid while his trick is ready for
        /// <paramref name="target"/>, it opens under whoever has come to stand there in his stead.
        /// </summary>
        private static bool Baits(BotContext context, BotSelf me, int box, in Sighting target)
        {
            if (!OpensLater(me.Abilities[box])) return false;
            for (int slot = 0; slot < AbilitySlots.Ultimate; slot++)
            {
                AbilityDefinition? trick = me.Abilities[slot].Definition;
                if (trick == null || !Changes(trick) || !HasBoth(me, box, slot, context.Tick)) continue;
                return Vec2.Distance(me.Position, target.Position) <= trick.Targeting.Range && MayChange(context, me, trick, target);
            }
            return false;
        }

        /// <summary>Whether he can lay a box first: then the trick waits for it.</summary>
        private static bool HasBait(BotSelf me, int trick, long tick)
        {
            if (!Changes(me.Abilities[trick].Definition!)) return false;
            for (int slot = 0; slot < AbilitySlots.Ultimate; slot++)
                if (OpensLater(me.Abilities[slot]) && HasBoth(me, slot, trick, tick)) return true;
            return false;
        }

        private static bool HasBoth(BotSelf me, int box, int trick, long tick)
        {
            BotAbility a = me.Abilities[box], b = me.Abilities[trick];
            return me.IsAble(box, tick) && me.IsAble(trick, tick) && me.Resource >= a.Definition!.Cost.At(a.Rank) + b.Definition!.Cost.At(b.Rank);
        }

        /// <summary>Whether it lies under its caster and does nothing for a while: time enough to be gone.</summary>
        private static bool OpensLater(in BotAbility ability)
        {
            if (!ability.IsLearned) return false;
            for (int i = 0; i < ability.Definition!.Effects.Count; i++)
                if (ability.Definition.Effects[i] is SpawnAreaEffect { UnderCaster: true } area && area.Delay.At(ability.Rank) > 0.5f) return true;
            return false;
        }

        private static bool Changes(AbilityDefinition def)
        {
            for (int i = 0; i < def.Effects.Count; i++)
                if (def.Effects[i] is SpawnProjectileEffect p)
                    for (int h = 0; h < p.OnHit.Length; h++) if (p.OnHit[h] is SwapEffect) return true;
            return false;
        }
    }
}
