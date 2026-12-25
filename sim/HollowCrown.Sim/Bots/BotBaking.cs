using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>Where a bot sets down one of Beatrice's loaves: under the friend who needs it most, for bots look for none.</summary>
    public static class BotBaking
    {
        /// <summary>With more health than this nobody is given one.</summary>
        public const float Hungry = 0.85f;

        public static bool IsLoaf(AbilityDefinition def) => def.Effects.Count > 0 && def.Effects[0] is SummonEffect { Kind: SummonKind.Loaf };

        /// <summary>Where to: the friend in reach with the least health for its size, itself among them. False if none is hurt enough.</summary>
        public static bool TryFind(BotContext context, BotSelf me, AbilityDefinition def, out Vec2 at)
        {
            at = me.Position;
            float least = BotSkills.HealthShare(me);
            for (int i = 0; i < context.Perception.Count; i++)
            {
                Sighting u = context.Perception[i];
                if (u.Id == me.Id || u.Team != me.Team || u.Role != UnitRole.Claimant || BotSkills.HealthShare(u) >= least) continue;
                if (Vec2.Distance(u.Position, me.Position) > def.Targeting.Range) continue;
                least = BotSkills.HealthShare(u);
                at = u.Position;
            }
            return least < Hungry;
        }
    }
}
