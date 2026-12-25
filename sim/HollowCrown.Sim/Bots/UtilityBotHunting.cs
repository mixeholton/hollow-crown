using HollowCrown.Sim.Bots.Utility;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    // What only the hunter does: help a road, and clear camps between fights.
    public sealed partial class UtilityBot
    {
        /// <summary>
        /// The hunter comes out of the camps where a road can use it (docs/BLUEPRINT.md §6.1): to an enemy Claimant in sight
        /// with an ally beside it, no farther than <see cref="ComesFrom"/>, the rather the nearer and the more wounded it is, the
        /// longer its way home and the better the odds with the hunter there. It goes round behind its quarry; once near, the
        /// ordinary fight takes over. Never when the team has other orders for it, and worth little more than a camp it has begun,
        /// which it leaves only for a road near by; and it rests between visits. Measured: worth more, and with no rest, it was a level behind at
        /// eight minutes and won 26 of 64 matches against the same bots keeping to their camps; so it won 32 (Medium).
        /// </summary>
        private sealed class HelpRoad : UtilityAction
        {
            public const float ComesFrom = 60f;
            /// <summary>
            /// So far behind its quarry it goes, on the quarry's way home. Measured: coming straight at it, the hunter and
            /// its ally beat it down to a fifth of its health, and it walked home before them.
            /// </summary>
            public const float Behind = 7f;
            /// <summary>So long it keeps to its camps after a visit.</summary>
            public const long RestTicks = 40 * SimInfo.TicksPerSecond;

            private readonly UtilityBot _bot;
            private readonly LaneSeat _seat;
            private long _restsUntil;

            public HelpRoad(UtilityBot bot, LaneSeat seat, BotProfile profile) : base("help a road", 0.5f,
                new Consideration("the hunter", (c, t) => profile.Helps && c.Me.Calling == Items.Hunting.Role ? 1f : 0f, ResponseCurve.Linear()),
                new Consideration("near", (c, t) => Vec2.Distance(c.Me.Position, c.Perception[t].Position) / ComesFrom, ResponseCurve.Linear(-0.4f, 1f)),
                new Consideration("their health", (c, t) => BotSkills.HealthShare(c.Perception[t]), ResponseCurve.Linear(-0.3f, 1f)),
                new Consideration("its way home", (c, t) => ToItsBulwark(c, c.Perception[t].Position) / ComesFrom, ResponseCurve.Logistic(16f, 0.45f)),
                new Consideration("odds", Odds, ResponseCurve.Logistic(14f, 0.45f)),
                new Consideration("my health", MyHealth, ResponseCurve.Logistic(20f, 0.55f)))
            {
                _bot = bot;
                _seat = seat;
            }

            public override bool IsTargeted => true;

            public override bool IsCandidate(BotContext context, int index)
            {
                BotSelf me = context.Me;
                Sighting u = context.Perception[index];
                if (u.Role != UnitRole.Claimant || !BotSkills.IsFoe(u, me.Team)) return false;
                if (context.Team.DutyOf(me.Id) != Duty.Lane) return false;
                if (_bot._reasoner.Current != this && context.Tick < _restsUntil) return false;
                if (Vec2.DistanceSquared(me.Position, u.Position) > ComesFrom * ComesFrom) return false;
                return AllyBeside(context, u.Position);
            }

            /// <summary>How far the nearest enemy Bulwark that still stands is.</summary>
            private static float ToItsBulwark(BotContext context, Vec2 at)
            {
                TeamPerception seen = context.Perception;
                float nearest = ComesFrom;
                for (int i = 0; i < seen.Count; i++)
                    if (seen[i].Brain == BrainKind.Bulwark && seen[i].Team != context.Me.Team && seen[i].Health > 0f)
                        nearest = System.MathF.Min(nearest, Vec2.Distance(seen[i].Position, at));
                return nearest;
            }

            private static bool AllyBeside(BotContext context, Vec2 at)
            {
                TeamPerception seen = context.Perception;
                for (int i = 0; i < seen.Count; i++)
                    if (seen[i].Team == context.Me.Team && seen[i].Role == UnitRole.Claimant && seen[i].Id != context.Me.Id &&
                        Vec2.DistanceSquared(seen[i].Position, at) <= SkirmishRadius * SkirmishRadius) return true;
                return false;
            }

            public override void Execute(BotContext context, int target)
            {
                _restsUntil = context.Tick + RestTicks;
                Vec2 at = context.Perception[target].Position;
                BotSkills.Travel(context, at + (_seat.EnemyThrone - at).Normalized * Behind);
            }
        }

        /// <summary>
        /// The jungler's job between fights (0.3: above holding the lane, below any fight, the crown or the Gaoler):
        /// walks to the nearest camp up on its own side and kills it, the weakest visible member first. Only with half
        /// its health or more, so it does not start a camp it cannot finish; a camp half done it finishes down to the
        /// retreat share. Its own side only: the enemy's camps it cannot time.
        /// </summary>
        private sealed class ClearCamp : UtilityAction
        {
            /// <summary>How far from a camp's centre a monster counts as part of it.</summary>
            public const float CampRadius = 6f;
            /// <summary>The health share it needs to start a camp.</summary>
            public const float StartAbove = 0.5f;
            private readonly UtilityBot _bot;

            public ClearCamp(UtilityBot bot, LaneSeat seat, BotProfile profile) : base("clear a camp", 0.3f,
                new Consideration("the hunter", (c, t) => profile.Jungles && c.Me.Calling == Items.Hunting.Role ? 1f : 0f, ResponseCurve.Linear()),
                new Consideration("a camp is up", (c, t) => bot.ChooseCamp(c) >= 0 ? 1f : 0f, ResponseCurve.Linear()),
                // Health above the bar, shifted to 0.5 (curves clamp inputs to 0..1): about 1 from 0.08 above it, 0 below.
                new Consideration("health for it", (c, t) => 0.5f + BotSkills.HealthShare(c.Me) - (bot._clearing ? profile.RetreatAt : StartAbove),
                    ResponseCurve.Logistic(40f, 0.52f)))
            {
                _bot = bot;
            }

            public override void Execute(BotContext context, int target)
            {
                int camp = _bot.ChooseCamp(context);
                if (camp < 0) return;
                Vec2 at = context.News.Camp(camp).Position;
                TeamPerception seen = context.Perception;
                int weakest = -1;
                for (int i = 0; i < seen.Count; i++)
                {
                    Sighting u = seen[i];
                    if (!u.Visible || u.Brain != BrainKind.Monster || u.IsInvulnerable || u.Health <= 0f) continue;
                    if (Vec2.DistanceSquared(u.Position, at) > CampRadius * CampRadius) continue;
                    if (weakest < 0 || u.Health < seen[weakest].Health) weakest = i;
                }
                _bot._clearing = weakest >= 0;
                if (weakest >= 0) _bot.Engage(context, weakest);
                else BotSkills.MoveTo(context.Commands, context.Me, at);
            }
        }

        private bool _clearing;
        private int _campChoice = -1;

        /// <summary>The camp it is clearing while it is still up; else the nearest one up on its own side; −1 if none.</summary>
        private int ChooseCamp(BotContext c)
        {
            MatchNews news = c.News;
            if (_campChoice >= 0 && _campChoice < news.CampCount && news.Camp(_campChoice).Up && news.Camp(_campChoice).Side == c.Me.Team)
                return _campChoice;
            _clearing = false;
            _campChoice = -1;
            float best = float.MaxValue;
            for (int i = 0; i < news.CampCount; i++)
            {
                JungleCamp camp = news.Camp(i);
                if (!camp.Up || camp.Side != c.Me.Team) continue;
                float d = Vec2.DistanceSquared(camp.Position, c.Me.Position);
                if (d < best)
                {
                    best = d;
                    _campChoice = i;
                }
            }
            return _campChoice;
        }
    }
}
