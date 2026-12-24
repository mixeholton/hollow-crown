using HollowCrown.Sim.Bots.Utility;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// Puts down a Levy of its own side that one more blow finishes, when an enemy Claimant is near enough to learn from
    /// its death (docs/BLUEPRINT.md §13, denying). An enemy Levy as nearly dead comes first, and a fight with a Claimant;
    /// not in reach of an enemy Bulwark, whose blows that Levy may be taking for it.
    /// </summary>
    internal sealed class DenyAction : UtilityAction
    {
        /// <summary>So little health is one blow's work, whoever strikes it.</summary>
        public const float OneBlow = 0.13f;
        public const float Reach = 6f;

        private readonly BotProfile _profile;

        public DenyAction(BotProfile profile) : base("deny", 0.4f,
            new Consideration("their health", (c, t) => BotSkills.HealthShare(c.Perception[t]) / OneBlow, ResponseCurve.Linear(-0.5f, 1f)),
            new Consideration("my health", (c, _) => BotSkills.HealthShare(c.Me), ResponseCurve.Logistic(12f, profile.RetreatAt - 0.05f)))
        {
            _profile = profile;
        }

        public override bool IsTargeted => true;

        public override bool IsCandidate(BotContext context, int index)
        {
            if (!_profile.Denies) return false;
            Sighting u = context.Perception[index];
            if (u.Team != context.Me.Team || u.Brain != BrainKind.Levy || u.Health <= 0f || BotSkills.HealthShare(u) > OneBlow) return false;
            if (Vec2.DistanceSquared(context.Me.Position, u.Position) > Reach * Reach) return false;
            return BotSkills.NearestEnemyClaimant(context.Perception, u.Team, u.Position, Economy.Progression.ExperienceShareRange) >= 0 &&
                !BotSkills.Covered(context.Perception, u.Team, u.Position, drawsFire: true);
        }

        public override void Execute(BotContext context, int target) =>
            context.Commands.Enqueue(Command.Attack(context.Me.Id, context.Perception[target].Id));
    }
}
