using HollowCrown.Sim.Bots.Utility;
using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Bots
{
    /// <summary>What a bot does about the pings of the people it plays with (<see cref="TeamBrain.Hear"/>).</summary>
    public sealed partial class UtilityBot
    {
        /// <summary>
        /// Comes when called (0.55: above every duty of the plan, below a good fight), and does there what it was called for:
        /// strikes an enemy Claimant in sight, or the great monster whose pit it is; else it stands by.
        /// </summary>
        private sealed class Heed : UtilityAction
        {
            /// <summary>How near the place an enemy or a pit counts as what was meant.</summary>
            public const float Meant = 10f;

            private readonly UtilityBot _bot;

            public Heed(UtilityBot bot) : base("come when called", 0.55f,
                new Consideration("called", (c, t) => Has(c, Duty.Heed), ResponseCurve.Linear()))
            {
                _bot = bot;
            }

            public override void Execute(BotContext context, int target)
            {
                Vec2 place = context.Team.CalledTo;
                int foe = BotSkills.NearestEnemyClaimant(context.Perception, context.Me.Team, place, Meant);
                if (foe >= 0 && Vec2.Distance(context.Me.Position, context.Perception[foe].Position) <= Meant &&
                    !BotSkills.Covered(context.Perception, context.Me.Team, context.Perception[foe].Position, drawsFire: true))
                {
                    _bot.Engage(context, foe);
                    return;
                }
                for (int i = 0; i < context.News.PitCount; i++)
                {
                    MonsterPit pit = context.News.Pit(i);
                    if (!pit.Up || Vec2.Distance(pit.Position, place) > Meant) continue;
                    TakeMonster.At(context, pit);
                    return;
                }
                BotSkills.Travel(context, place);
            }
        }

        /// <summary>Leaves a place somebody has just warned of, towards home (0.8: only a fight as good as won is worth staying for).</summary>
        private sealed class KeepAway : UtilityAction
        {
            private readonly LaneSeat _seat;

            public KeepAway(LaneSeat seat) : base("keep away", 0.8f,
                new Consideration("warned", (c, t) => c.Team.IsDangerous(c.Me.Position, c.Tick) ? 1f : 0f, ResponseCurve.Linear()))
            {
                _seat = seat;
            }

            public override void Execute(BotContext context, int target) => BotSkills.MoveTo(context.Commands, context.Me, _seat.Fountain);
        }
    }
}
