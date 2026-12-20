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
        public const float CommitmentBonus = 0.25f;

        private readonly LaneSeat _seat;
        private readonly int _phase;
        private readonly UtilityReasoner _reasoner;

        public UnitId Unit { get; }
        public UtilityReasoner Reasoner => _reasoner;

        public UtilityBot(Unit me, LaneSeat seat, int phase)
        {
            Unit = me.Id;
            _seat = seat;
            _phase = phase % ThinkEveryTicks;
            _reasoner = new UtilityReasoner(CommitmentBonus,
                new Heal(seat), new Retreat(seat), new Fight(), new Hold(seat));
        }

        public void Think(BotContext context)
        {
            if (context.Tick % ThinkEveryTicks != _phase) return;
            Unit me = context.Me;
            BotSkills.SpendSkillPoint(context.Commands, me);
            BotSkills.Shop(context.Shop, context.Commands, me);
            if (me.IsDead)
            {
                _reasoner.Reset();
                return;
            }
            // Channelling a recall: leave it alone unless an enemy Claimant is close enough to break it anyway.
            if (me.Order.Type == OrderType.Recall &&
                BotSkills.NearestEnemyClaimant(context.Perception, me.Team, me.Position, AggroRange) < 0) return;
            _reasoner.Think(context);
        }

        // ---------------- Inputs ----------------

        private static float MyHealth(BotContext c, int target) => BotSkills.HealthShare(c.Me);

        /// <summary>
        /// The share of the visible Claimant health within <see cref="SkirmishRadius"/> of the target that is on
        /// the bot's side (itself included): 0.5 is an even fight, 0.25 is one against three of the same health.
        /// </summary>
        private static float Odds(BotContext c, int target)
        {
            TeamPerception seen = c.Perception;
            Vec2 at = seen[target].Position;
            float ours = c.Me.Health, theirs = 0f;
            for (int i = 0; i < seen.Count; i++)
            {
                Sighting u = seen[i];
                if (u.Role != UnitRole.Claimant || !u.Visible || u.Id == c.Me.Id) continue;
                if (Vec2.DistanceSquared(u.Position, at) > SkirmishRadius * SkirmishRadius) continue;
                if (u.Team == c.Me.Team) ours += u.Health;
                else if (u.Team != TeamId.Neutral) theirs += u.Health;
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

        /// <summary>Goes home when low: recalls, or walks if an enemy Claimant is close enough to break the channel.</summary>
        private sealed class Retreat : UtilityAction
        {
            private readonly LaneSeat _seat;

            public Retreat(LaneSeat seat) : base("retreat", 1f,
                new Consideration("away from home", (c, t) => seat.AtFountain(c.Me) ? 0f : 1f, ResponseCurve.Linear()),
                new Consideration("my health", MyHealth, ResponseCurve.Logistic(-15f, 0.3f)))
            {
                _seat = seat;
            }

            public override void Execute(BotContext context, int target)
            {
                Unit me = context.Me;
                if (BotSkills.NearestEnemyClaimant(context.Perception, me.Team, me.Position, AggroRange) >= 0)
                    BotSkills.MoveTo(context.Commands, me, _seat.Fountain);
                else context.Commands.Enqueue(Command.Recall(me.Id));
            }
        }

        /// <summary>
        /// Fights one enemy in sight: scored per target by distance, kind (Claimants over Levies over structures),
        /// how wounded it is, the odds around it and the bot's own health. Never what an enemy Bulwark covers with no
        /// allied Levy to take the shots.
        /// </summary>
        private sealed class Fight : UtilityAction
        {
            public Fight() : base("fight", 1f,
                new Consideration("near", (c, t) => Vec2.Distance(c.Me.Position, c.Perception[t].Position) / AggroRange, ResponseCurve.Linear(-0.6f, 1f)),
                new Consideration("kind", (c, t) => Kind(c.Perception[t]), ResponseCurve.Linear()),
                new Consideration("their health", (c, t) => BotSkills.HealthShare(c.Perception[t]), ResponseCurve.Linear(-0.5f, 1f)),
                new Consideration("odds", Odds, ResponseCurve.Logistic(14f, 0.4f)),
                new Consideration("my health", MyHealth, ResponseCurve.Logistic(12f, 0.25f)))
            {
            }

            private static float Kind(in Sighting u) =>
                u.Role == UnitRole.Claimant ? 1f : u.Role == UnitRole.Expendable ? 0.45f : 0.35f;

            public override bool IsTargeted => true;

            public override bool IsCandidate(BotContext context, int index)
            {
                Sighting u = context.Perception[index];
                if (!BotSkills.IsFoe(u, context.Me.Team)) return false;
                float reach = AggroRange + u.Radius;
                if (Vec2.DistanceSquared(context.Me.Position, u.Position) > reach * reach) return false;
                return !BotSkills.Covered(context.Perception, context.Me.Team, u.Position);
            }

            public override void Execute(BotContext context, int target) =>
                BotSkills.Engage(context, context.Me, context.Perception[target]);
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
