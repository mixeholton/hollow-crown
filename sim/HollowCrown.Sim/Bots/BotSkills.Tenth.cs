using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>How the bots play Florian, Fitch, Mags and Capel. What they do with the Duke is <see cref="BotBodies"/>.</summary>
    public static partial class BotSkills
    {
        /// <summary>With more shots than this left Fitch does not fill his tubes.</summary>
        private const int StillLoaded = 1;

        /// <summary>A magpie so near to somebody is where it should be.</summary>
        private const float WellSat = 3f;

        /// <summary>
        /// Florian waits for the beat, if he is one of the bots who take aim; Fitch loads when he is out of rockets; Mags sends her
        /// bird to a Claimant it does not sit beside yet. True of every other ability.
        /// </summary>
        private static bool IsTimely(BotContext context, BotSelf me, int slot, AbilityDefinition def, in Sighting target, int lead)
        {
            if (me.Beat != null && lead >= 0 && slot <= AbilitySlots.Ultimate && !me.HasMusic && !me.Beat.IsOn(context.Tick + 1)) return false;
            for (int i = 0; i < def.Effects.Count; i++)
            {
                if (def.Effects[i] is LoadEffect) return me.Shots <= StillLoaded;
                if (def.Effects[i] is SummonEffect { Kind: SummonKind.Magpie })
                    return target.Role == UnitRole.Claimant && !(me.HasBird && Vec2.Distance(me.BirdAt, target.Position) <= WellSat);
            }
            return true;
        }

        /// <summary>From where what goes round its caster strikes: her bird does it too, so whichever is nearer.</summary>
        private static float Nearer(BotSelf me, float distance, in Sighting target) =>
            me.HasBird ? System.Math.Min(distance, Vec2.Distance(me.BirdAt, target.Position)) : distance;

        /// <summary>With less of its health than this a friend who is not held is worth Capel's shield.</summary>
        private const float WorthAShield = 0.6f;

        private static bool TakesOn(AbilityDefinition def)
        {
            for (int i = 0; i < def.Effects.Count; i++) if (def.Effects[i] is TakeOnEffect) return true;
            return false;
        }

        /// <summary>The nearest friend within reach with something on it that Capel can take, or else one in need; −1 for none.</summary>
        private static int BurdenedAlly(TeamPerception seen, BotSelf me, float range)
        {
            int best = -1;
            float least = range * range;
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting u = seen[i];
                float d = Vec2.DistanceSquared(me.Position, u.Position);
                if (!u.IsBurdened || me.Is(u.Id) || u.IsLikeness || u.Team != me.Team || u.Role != UnitRole.Claimant || d > least) continue;
                (best, least) = (i, d);
            }
            if (best >= 0) return best;
            best = NeediestAlly(seen, me, range);
            return best >= 0 && HealthShare(seen[best]) < WorthAShield ? best : -1;
        }
    }
}
