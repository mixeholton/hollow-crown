using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// When a bot plants its ballista (Rook) and when it packs it up: planted it reaches twice as far and strikes harder, but
    /// stands where it stands, and packing takes longer than an enemy needs for the last few metres. So it plants for a
    /// Claimant or a structure in the long reach while no enemy is near, and stays for as long as there is something to
    /// shoot at (docs/BLUEPRINT.md §6.1).
    /// </summary>
    public static class BotStance
    {
        /// <summary>Nobody may be nearer than this for it to plant; and nearer than the second it packs up.</summary>
        public const float Room = 6f, TooNear = 3.5f;
        /// <summary>The share of its health it wants to plant, and to stay planted.</summary>
        public const float HaleEnough = 0.5f, TooHurt = 0.35f;
        /// <summary>It plants for what is so far inside its reach and stays for what is so far out of it: a step is soon taken back.</summary>
        private const float Inside = 1f;
        /// <summary>From there it casts at nobody nearer the end of its reach than this: its bolt would throw them out of it.</summary>
        private const float Thrown = 2f;
        /// <summary>No archer's own reach is less; what is left without the stance's is more than this only when planted.</summary>
        private const float OwnReach = 3f;

        /// <summary>True if it has seen to its stance, and the bot does nothing else this time.</summary>
        public static bool Hold(BotContext context, bool mayCast, int lead, out bool cast)
        {
            cast = false;
            BotSelf me = context.Me;
            int slot = Slot(me, out DeployEffect? stance);
            if (slot < 0 || me.Casting) return false;
            float more = stance!.Range.At(me.Abilities[slot].Rank);
            bool planted = me.Reach - more >= OwnReach;
            float health = BotSkills.HealthShare(me);
            if (!planted)
            {
                if (!me.CanCast || !me.Abilities[slot].IsReady(context.Tick) || health < HaleEnough || me.Order.Type == OrderType.Claim || me.Order.Type == OrderType.Recall) return false;
                if (Prey(context, me, me.Reach + more - Inside, worthPlanting: true) < 0 || AnyWithin(context, me, Room)) return false;
                Toggle(context, me, slot);
                return true;
            }
            int prey = health < TooHurt || AnyWithin(context, me, TooNear) ? -1 : Prey(context, me, me.Reach + Inside, worthPlanting: false);
            if (prey >= 0)
            {
                bool within = Vec2.Distance(me.Position, context.Perception[prey].Position) <= me.Reach - Thrown;
                cast = BotSkills.Engage(context, me, context.Perception[prey], mayCast && within, lead);
            }
            else if (me.CanCast && me.Abilities[slot].IsReady(context.Tick)) Toggle(context, me, slot);
            return true;
        }

        private static void Toggle(BotContext context, BotSelf me, int slot) => context.Commands.Enqueue(Command.Cast(me.Id, slot, me.Position, me.Id));

        private static bool AnyWithin(BotContext context, BotSelf me, float range) => BotSkills.NearestEnemyClaimant(context.Perception, me.Team, me.Position, range) >= 0;

        private static int Slot(BotSelf me, out DeployEffect? stance)
        {
            stance = null;
            for (int slot = 0; slot <= AbilitySlots.Ultimate; slot++)
            {
                AbilityDefinition? def = me.Abilities[slot].Definition;
                if (def == null || !me.Abilities[slot].IsLearned) continue;
                for (int i = 0; i < def.Effects.Count; i++)
                {
                    stance = def.Effects[i] as DeployEffect;
                    if (stance != null) return slot;
                }
            }
            return -1;
        }

        /// <summary>What it shoots at within so many metres: the Claimant most hurt, else a structure, else the nearest thing; −1 for none.</summary>
        private static int Prey(BotContext context, BotSelf me, float reach, bool worthPlanting)
        {
            TeamPerception seen = context.Perception;
            if (BotSkills.Covered(seen, me.Team, me.Position)) return -1; // a Bulwark's shots are no place to stand still in
            int best = -1;
            float worth = 0f;
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting u = seen[i];
                if (!BotSkills.IsFoe(u, me.Team) || u.Role == UnitRole.Device) continue;
                float distance = Vec2.Distance(me.Position, u.Position) - u.Radius;
                if (distance > reach || (worthPlanting && u.Role == UnitRole.Expendable)) continue;
                float w = u.Role == UnitRole.Claimant ? 4f - BotSkills.HealthShare(u) : (u.Role == UnitRole.Structure ? 2f : 1f) - distance / (2f * reach);
                if (w <= worth) continue;
                worth = w;
                best = i;
            }
            return best;
        }
    }
}
