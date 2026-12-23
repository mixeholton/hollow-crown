using System;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Bots.Utility;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// The first bot that decides by utility (docs/BLUEPRINT.md §6.1): each think it scores healing, retreating,
    /// fighting each enemy in sight and holding the lane, and does the best, with a commitment bonus so it does not
    /// dither. Shopping and learning are not decisions: it does both whenever it can, as the Dummy does. What the
    /// Dummy decides by fixed rules (Claimants first, nearest first, retreat below 30%) it weighs instead: wounded
    /// targets, the numbers around a fight and its own health all move the score.
    /// </summary>
    public sealed class UtilityBot : IBot
    {
        public const int ThinkEveryTicks = 6;
        /// <summary>How far it looks for a fight.</summary>
        public const float AggroRange = 8f;
        /// <summary>How far around a fight it counts Claimants for the odds.</summary>
        public const float SkirmishRadius = 10f;
        /// <summary>
        /// What a Levy near a fight adds to its side of the odds, in shares of the bot's own full health. Measured
        /// (docs/BLUEPRINT.md §6.1): when only Claimants counted, bots took even fights in the middle of a wave.
        /// </summary>
        public const float LevyWeight = 0.2f;
        public const float CommitmentBonus = 0.25f;
        /// <summary>How recent a hit makes a recall pointless.</summary>
        public const long RecentlyHitTicks = 2 * SimInfo.TicksPerSecond;

        private readonly LaneSeat _seat;
        private readonly int _phase;
        private readonly Items.BuildAdvice _advice = new Items.BuildAdvice();
        private readonly UtilityReasoner _reasoner;
        private readonly int _comboGapTicks;
        private long _lastCastTick = long.MinValue / 2;

        public UnitId Unit { get; }
        public BotProfile Profile { get; }
        public int ReactionTicks => Profile.ReactionTicks;
        public UtilityReasoner Reasoner => _reasoner;

        /// <param name="profile">How well it plays; Medium if none.</param>
        public UtilityBot(Unit me, LaneSeat seat, int phase, BotProfile? profile = null)
        {
            Unit = me.Id;
            _seat = seat;
            _phase = phase % ThinkEveryTicks;
            Profile = profile ?? BotProfile.Medium;
            _comboGapTicks = (int)MathF.Ceiling(Profile.ComboGapSeconds * SimInfo.TicksPerSecond - 1e-3f);
            _reasoner = new UtilityReasoner(CommitmentBonus,
                new Heal(seat), new Retreat(seat, Profile), new Fight(this), new Contest(this), new Claim(Profile), new TakeGaoler(Profile),
                new ClearCamp(this, seat, Profile), new PushTogether(seat, Profile), new Hold(seat));
        }

        public void Think(BotContext context)
        {
            if (context.Tick % ThinkEveryTicks != _phase) return;
            BotSelf me = context.Me;
            BotSkills.SpendSkillPoint(context.Commands, me);
            BotShopping.Shop(context, _seat, _advice);
            if (me.IsDead)
            {
                _reasoner.Reset();
                return;
            }
            // Channelling a recall: leave it alone unless something is about to break it anyway.
            if (me.Order.Type == OrderType.Recall && !UnderThreat(context)) return;
            if (BotDevices.TrySetDown(context, _seat, _reasoner.Current?.Name == "retreat")) return;
            _reasoner.Think(context);
        }

        // ---------------- Inputs ----------------

        private static float MyHealth(BotContext c, int target) => BotSkills.HealthShare(c.Me);

        /// <summary>Fights at <paramref name="target"/>, casting only if the profile's gap since the last cast has passed.</summary>
        private void Engage(BotContext context, int target)
        {
            bool mayCast = context.Tick - _lastCastTick >= _comboGapTicks;
            if (BotSkills.Engage(context, context.Me, context.Perception[target], mayCast)) _lastCastTick = context.Tick;
        }

        /// <summary>
        /// The share of the visible Claimant health within <see cref="SkirmishRadius"/> of the target that is on
        /// the bot's side (itself included): 0.5 is an even fight, 0.25 is one against three of the same health.
        /// Each Levy near enough to the target to join in counts for its side too (<see cref="LevyWeight"/>).
        /// </summary>
        private static float Odds(BotContext c, int target)
        {
            TeamPerception seen = c.Perception;
            Vec2 at = seen[target].Position;
            float ours = c.Me.Health, theirs = 0f;
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting u = seen[i];
                bool levy = u.Brain == BrainKind.Levy;
                if ((u.Role != UnitRole.Claimant && !levy) || !u.Visible || u.Id == c.Me.Id) continue;
                float reach = levy ? LevySystem.AcquireRange : SkirmishRadius;
                if (Vec2.DistanceSquared(u.Position, at) > reach * reach) continue;
                float weight = levy ? LevyWeight * c.Me.MaxHealth : u.Health;
                if (u.Team == c.Me.Team) ours += weight;
                else if (u.Team != TeamId.Neutral) theirs += weight;
            }
            return ours / (ours + theirs);
        }

        // ---------------- Actions ----------------

        /// <summary>Stands in the fountain until nearly whole.</summary>
        private sealed class Heal : UtilityAction
        {
            public Heal(LaneSeat seat) : base("heal", 1f,
                new Consideration("at the fountain", (c, t) => seat.AtFountain(c.Me) ? 1f : 0f, ResponseCurve.Linear()),
                new Consideration("health missing", (c, t) => 1f - BotSkills.HealthShare(c.Me), ResponseCurve.Logistic(80f, 0.04f)))
            {
            }

            public override void Execute(BotContext context, int target)
            {
                if (context.Me.Order.Type != OrderType.None) context.Commands.Enqueue(Command.Stop(context.Me.Id));
            }
        }

        /// <summary>
        /// True if a recall would be broken: an enemy Claimant is close, or something (a monster, a tower) hit it
        /// within the last <see cref="RecentlyHitTicks"/>. Its own Claimant it knows in full, so this is no cheat.
        /// </summary>
        private static bool UnderThreat(BotContext context)
        {
            BotSelf me = context.Me;
            if (me.LastAttackedAtTick > 0 && context.Tick - me.LastAttackedAtTick <= RecentlyHitTicks) return true;
            return BotSkills.NearestEnemyClaimant(context.Perception, me.Team, me.Position, AggroRange) >= 0;
        }

        /// <summary>Goes home when low: recalls, or walks while under threat (anything that would break the channel).</summary>
        private sealed class Retreat : UtilityAction
        {
            private readonly LaneSeat _seat;

            public Retreat(LaneSeat seat, BotProfile profile) : base("retreat", 1f,
                new Consideration("away from home", (c, t) => seat.AtFountain(c.Me) ? 0f : 1f, ResponseCurve.Linear()),
                new Consideration("my health", MyHealth, ResponseCurve.Logistic(-15f, profile.RetreatAt)))
            {
                _seat = seat;
            }

            public override void Execute(BotContext context, int target)
            {
                BotSelf me = context.Me;
                if (UnderThreat(context)) BotSkills.MoveTo(context.Commands, me, _seat.Fountain);
                else context.Commands.Enqueue(Command.Recall(me.Id));
            }
        }

        /// <summary>
        /// Fights one enemy in sight: scored per target by distance, kind (Claimants over Levies over structures),
        /// how wounded it is (as much as the profile's focus says), the odds around it and the bot's own health
        /// (judged against where the profile retreats). Never what an enemy Bulwark covers with no allied Levy to
        /// take the shots, and never a Claimant it covers.
        /// </summary>
        private sealed class Fight : UtilityAction
        {
            private readonly UtilityBot _bot;

            public Fight(UtilityBot bot) : base("fight", 1f,
                new Consideration("near", (c, t) => Vec2.Distance(c.Me.Position, c.Perception[t].Position) / AggroRange, ResponseCurve.Linear(-0.6f, 1f)),
                new Consideration("kind", (c, t) => Kind(c.Perception[t]), ResponseCurve.Linear()),
                new Consideration("their health", (c, t) => BotSkills.HealthShare(c.Perception[t]), ResponseCurve.Linear(-bot.Profile.Focus, 1f)),
                new Consideration("odds", Odds, ResponseCurve.Logistic(14f, 0.4f)),
                new Consideration("my health", MyHealth, ResponseCurve.Logistic(12f, bot.Profile.RetreatAt - 0.05f)))
            {
                _bot = bot;
            }

            private static float Kind(in Sighting u) => u.Role == UnitRole.Device ? 0.3f :
                u.Role == UnitRole.Claimant ? 1f : u.Role == UnitRole.Expendable ? 0.45f : 0.35f;

            public override bool IsTargeted => true;

            public override bool IsCandidate(BotContext context, int index)
            {
                Sighting u = context.Perception[index];
                if (!BotSkills.IsFoe(u, context.Me.Team)) return false;
                float reach = AggroRange + u.Radius;
                if (Vec2.DistanceSquared(context.Me.Position, u.Position) > reach * reach) return false;
                return !BotSkills.Covered(context.Perception, context.Me.Team, u.Position, drawsFire: u.Role == UnitRole.Claimant);
            }

            public override void Execute(BotContext context, int target) => _bot.Engage(context, target);
        }

        /// <summary>1 if the profile takes team duties and the team brain gives this Claimant <paramref name="duty"/> (or, for
        /// <see cref="Duty.Contest"/>, the claim, which is contesting too).</summary>
        private static float Has(BotContext c, BotProfile profile, Duty duty)
        {
            if (!profile.FollowsPlan) return 0f;
            Duty mine = c.Team.DutyOf(c.Me.Id);
            return mine == duty || (duty == Duty.Contest && mine == Duty.Claim) ? 1f : 0f;
        }

        /// <summary>
        /// Goes to the Hollow Crown when the team brain says so, and clears the dais: an enemy Claimant within
        /// <see cref="DaisReach"/> of the crown is attacked whatever its health, since nobody can channel the claim
        /// beside it. Worth more than holding the lane and less than most fights, so it fights what it meets on the way.
        /// (The ordinary fight alone would not do: a focused bot thinks little of an enemy at full health, and two
        /// even teams once stood on the dais together for 40 s.)
        /// </summary>
        private sealed class Contest : UtilityAction
        {
            /// <summary>How near the crown an enemy Claimant must be cleared off (the claim's "room to channel" scale).</summary>
            public const float DaisReach = 8f;

            private readonly UtilityBot _bot;

            public Contest(UtilityBot bot) : base("contest the crown", 0.45f,
                new Consideration("told to", (c, t) => bot.Profile.ContestsCrown ? Has(c, bot.Profile, Duty.Contest) : 0f, ResponseCurve.Linear()))
            {
                _bot = bot;
            }

            public override void Execute(BotContext context, int target)
            {
                int foe = BotSkills.NearestEnemyClaimant(context.Perception, context.Me.Team, context.News.CrownPosition, DaisReach);
                if (foe >= 0) _bot.Engage(context, foe);
                else BotSkills.MoveTo(context.Commands, context.Me, context.News.CrownPosition);
            }
        }

        /// <summary>
        /// Channels on the crown when it is this Claimant's job, it lies on the ground and no enemy Claimant is close
        /// enough to break the channel (any hit does). Healthy enough to live through it, too.
        /// </summary>
        private sealed class Claim : UtilityAction
        {
            public Claim(BotProfile profile) : base("claim the crown", 0.9f,
                new Consideration("told to", (c, t) => profile.ContestsCrown && c.News.CrownStatus == Objectives.CrownStatus.OnGround ? Has(c, profile, Duty.Claim) : 0f, ResponseCurve.Linear()),
                new Consideration("room to channel", ClosestEnemyClaimant, ResponseCurve.Logistic(12f, 0.5f)),
                new Consideration("my health", MyHealth, ResponseCurve.Logistic(12f, 0.3f)))
            {
            }

            /// <summary>How far the nearest enemy Claimant in sight is, over 8 m (1 if none).</summary>
            private static float ClosestEnemyClaimant(BotContext c, int target)
            {
                int nearest = BotSkills.NearestEnemyClaimant(c.Perception, c.Me.Team, c.Me.Position, 8f);
                return nearest < 0 ? 1f : Vec2.Distance(c.Me.Position, c.Perception[nearest].Position) / 8f;
            }

            public override void Execute(BotContext context, int target)
            {
                if (context.Me.Order.Type != OrderType.Claim) context.Commands.Enqueue(Command.Claim(context.Me.Id));
            }
        }

        /// <summary>
        /// Goes to the team's Gaoler pit and fights the Gaoler when the team brain says so (0.5: enemy Claimants it
        /// meets still come first). The Gaoler is a neutral monster, so the ordinary fight never picks it.
        /// </summary>
        private sealed class TakeGaoler : UtilityAction
        {
            public TakeGaoler(BotProfile profile) : base("take the Gaoler", 0.5f,
                new Consideration("told to", (c, t) => profile.TakesGaoler && c.Team.GaolerPit >= 0 ? Has(c, profile, Duty.Gaoler) : 0f, ResponseCurve.Linear()))
            {
            }

            /// <summary>Allied Claimants (itself included) it needs at the pit before it starts on an unhurt Gaoler.</summary>
            public const int StartWith = 3;
            /// <summary>How far from the pit an ally counts as there, and where it waits (monsters wait to be hit).</summary>
            public const float PitRadius = 10f;

            public override void Execute(BotContext context, int target)
            {
                GaolerPit pit = context.News.Pit(context.Team.GaolerPit);
                TeamPerception seen = context.Perception;
                int gaoler = -1;
                for (int i = 0; i < seen.Count; i++)
                    if (!pit.Gaoler.IsNone && seen[i].Id == pit.Gaoler && seen[i].Visible) gaoler = i;
                if (gaoler >= 0)
                {
                    bool started = seen[gaoler].Health < seen[gaoler].MaxHealth;
                    if (started || AlliesAt(context, pit.Position) >= StartWith)
                    {
                        BotSkills.Engage(context, context.Me, seen[gaoler]);
                        return;
                    }
                }
                // Not yet: wait beside the pit, on the near side, for the others.
                Vec2 away = context.Me.Position - pit.Position;
                Vec2 wait = away.LengthSquared > 0f ? pit.Position + away.Normalized * (PitRadius * 0.6f) : pit.Position;
                BotSkills.MoveTo(context.Commands, context.Me, wait);
            }

            private static int AlliesAt(BotContext c, Vec2 at)
            {
                int n = 0;
                for (int i = 0; i < c.Perception.Count; i++)
                {
                    Sighting u = c.Perception[i];
                    if (u.Team == c.Me.Team && u.Role == UnitRole.Claimant && Vec2.DistanceSquared(u.Position, at) <= PitRadius * PitRadius) n++;
                }
                return n;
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
                new Consideration("the jungler", (c, t) => profile.Jungles && seat.Role == Claimants.ClaimantRole.Jungle ? 1f : 0f, ResponseCurve.Linear()),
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

        /// <summary>
        /// After the laning phase, when the team brain says so: stand behind the front Levy of the team's push lane
        /// (0.35: above holding its own lane and clearing camps, below any fight). Every grouping ally goes to the same
        /// spot, so the fights it meets there are fought together.
        /// </summary>
        private sealed class PushTogether : UtilityAction
        {
            private readonly LaneSeat _seat;

            public PushTogether(LaneSeat seat, BotProfile profile) : base("push together", 0.35f,
                new Consideration("told to", (c, t) => c.Team.PushLane < 0 ? 0f : c.Team.Finishing ? c.Team.DutyOf(c.Me.Id) == Duty.Push ? 1f : 0f : profile.Groups ? Has(c, profile, Duty.Push) : 0f, ResponseCurve.Linear()))
            {
                _seat = seat;
            }

            public override void Execute(BotContext context, int target) =>
                BotSkills.MoveTo(context.Commands, context.Me, _seat.Rally(context.Perception, context.Me, context.News.Lane(context.Team.PushLane)));
        }

        /// <summary>The fallback: stand behind the lane's front Levy.</summary>
        private sealed class Hold : UtilityAction
        {
            private readonly LaneSeat _seat;

            public Hold(LaneSeat seat) : base("hold the lane", 0.15f) { _seat = seat; }

            public override void Execute(BotContext context, int target) =>
                BotSkills.MoveTo(context.Commands, context.Me, _seat.Rally(context.Perception, context.Me));
        }
    }
}
