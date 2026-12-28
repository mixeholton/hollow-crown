using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// What bots do with the two spells of their choice: they take what is advised for their role, and cast each when its
    /// kind is called for. To get away when nearly fallen (a step, haste, stones), to live through it (a shield, a
    /// heal), to finish or hold a wounded enemy (a brand, a grip, bells), on a monster it kills, and the door back to the
    /// lane once healed at home. The cooldowns are minutes long, so never for less.
    /// </summary>
    public static class BotSpells
    {
        /// <summary>The share of health it flees with, that it saves itself at, and that an enemy is worth a spell from.</summary>
        public const float FleeAt = 0.3f, SaveAt = 0.45f, FinishAt = 0.5f;
        /// <summary>How near an enemy Claimant is a danger; and how far off the lane's front must be to be worth the door: no first walk is, before the Levies march.</summary>
        public const float DangerWithin = 6f, WorthTheDoor = 50f;

        /// <summary>The next choice to make at the shop, as <see cref="Command.Choose"/> carries it; −1 when it has what is advised.</summary>
        public static int ToChoose(SpellCatalogue? spells, LaneSeat seat, BotSelf me)
        {
            for (int p = 0; spells != null && p < SpellCatalogue.Places; p++)
            {
                int advised = spells.Advised(seat.Role, p);
                if (me.Abilities[SpellCatalogue.FirstSlot + p].Definition != spells[advised]) return SpellCatalogue.Code(advised, p);
            }
            return -1;
        }

        /// <returns>True if it has just given the order.</returns>
        public static bool TryUse(BotContext context, LaneSeat seat)
        {
            BotSelf me = context.Me;
            if (me.Casting || !me.CanCast || me.Order.Type == OrderType.Cast) return false;
            int foe = BotSkills.NearestEnemyClaimant(context.Perception, me.Team, me.Position, DangerWithin);
            for (int slot = SpellCatalogue.FirstSlot; slot < SpellCatalogue.FirstSlot + SpellCatalogue.Places; slot++)
            {
                BotAbility spell = me.Abilities[slot];
                if (!spell.IsLearned || !spell.IsReady(context.Tick)) continue;
                if (!IsCalledFor(context, seat, spell, foe, out Vec2 at, out UnitId target)) continue;
                context.Commands.Enqueue(Command.Cast(me.Id, slot, at, target));
                return true;
            }
            return false;
        }

        private static bool IsCalledFor(BotContext context, LaneSeat seat, BotAbility spell, int foe, out Vec2 at, out UnitId target)
        {
            BotSelf me = context.Me;
            AbilityDefinition def = spell.Definition!;
            float health = BotSkills.HealthShare(me);
            bool danger = foe >= 0;
            at = me.Position;
            target = UnitId.None;
            switch (def.Effects[0])
            {
                case StepEffect _:
                    at = me.Position + (seat.Fountain - me.Position).Normalized * def.Targeting.Range;
                    return danger && health < FleeAt;
                case RaiseWallEffect _:
                    if (danger) at = (me.Position + context.Perception[foe].Position) * 0.5f;
                    return danger && health < FleeAt;
                case ModifyStatEffect e:
                    return e.Stat == StatId.MoveSpeed && danger && health < FleeAt;
                case ShieldEffect _:
                case HealEffect _:
                    return danger && health < SaveAt;
                case ApplyStatusEffect e:
                    if (!danger) return false;
                    Sighting them = context.Perception[foe];
                    at = them.Position;
                    if (def.Targeting.Type == TargetingType.Unit) target = them.Id;
                    if (Vec2.Distance(me.Position, at) > def.Targeting.Range + them.Radius) return false;
                    return BotSkills.HealthShare(them) < FinishAt || (e.Status != StatusKind.DamageOverTime && health < FleeAt);
                case DamageEffect e:
                    return Slays(context, def.Targeting.Range, e.Amount.At(spell.Rank), out at, out target);
                case ToBulwarkEffect _:
                    at = seat.Rally(context.Perception, me);
                    return !danger && seat.AtFountain(me) && health > 0.95f && Vec2.Distance(me.Position, at) > WorthTheDoor;
                default:
                    return false;
            }
        }

        /// <summary>The strongest monster in reach that so much damage kills.</summary>
        private static bool Slays(BotContext context, float reach, float damage, out Vec2 at, out UnitId target)
        {
            TeamPerception seen = context.Perception;
            int best = -1;
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting u = seen[i];
                if (!u.Visible || u.Brain != BrainKind.Monster || u.IsInvulnerable || u.Health <= 0f || u.Health > damage) continue;
                float far = reach + u.Radius;
                if (Vec2.DistanceSquared(u.Position, context.Me.Position) <= far * far && (best < 0 || u.MaxHealth > seen[best].MaxHealth)) best = i;
            }
            at = best < 0 ? context.Me.Position : seen[best].Position;
            target = best < 0 ? UnitId.None : seen[best].Id;
            return best >= 0;
        }
    }
}
