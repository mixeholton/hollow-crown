using System;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Bots.Utility;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Vision;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Bots;

/// <summary>
/// The utility AI of docs/BLUEPRINT.md §6.1: response curves, considerations multiplied with Dave Mark's
/// compensation, the highest score wins, and a commitment bonus keeps a bot from dithering between near-equal actions.
/// </summary>
public class UtilityTests
{
    // ---------------- Curves ----------------

    [Test]
    public void A_linear_curve_maps_the_input_straight_through_and_an_inverse_one_flips_it()
    {
        Assert.That(ResponseCurve.Linear().Evaluate(0.3f), Is.EqualTo(0.3f).Within(1e-6f));
        Assert.That(ResponseCurve.Inverse.Evaluate(0.3f), Is.EqualTo(0.7f).Within(1e-6f));
        Assert.That(ResponseCurve.Linear(0.5f, 0.25f).Evaluate(1f), Is.EqualTo(0.75f).Within(1e-6f));
    }

    [Test]
    public void A_power_curve_bends_it()
    {
        Assert.That(ResponseCurve.Power(2f).Evaluate(0.5f), Is.EqualTo(0.25f).Within(1e-6f));
        Assert.That(ResponseCurve.Power(0.5f).Evaluate(0.25f), Is.EqualTo(0.5f).Within(1e-6f));
    }

    [Test]
    public void A_logistic_curve_is_a_half_at_its_midpoint_and_steep_either_side()
    {
        ResponseCurve rising = ResponseCurve.Logistic(steepness: 20f, midpoint: 0.3f);
        Assert.That(rising.Evaluate(0.3f), Is.EqualTo(0.5f).Within(1e-5f));
        Assert.That(rising.Evaluate(0.1f), Is.LessThan(0.02f));
        Assert.That(rising.Evaluate(0.5f), Is.GreaterThan(0.98f));
        ResponseCurve falling = ResponseCurve.Logistic(steepness: -20f, midpoint: 0.3f);
        Assert.That(falling.Evaluate(0.1f), Is.GreaterThan(0.98f));
        Assert.That(falling.Evaluate(0.5f), Is.LessThan(0.02f));
    }

    [Test]
    public void Inputs_are_clamped_to_zero_one_and_so_are_outputs_and_nonsense_scores_nothing()
    {
        Assert.That(ResponseCurve.Linear().Evaluate(-3f), Is.EqualTo(0f));
        Assert.That(ResponseCurve.Linear().Evaluate(7f), Is.EqualTo(1f));
        Assert.That(ResponseCurve.Linear(0.5f).Evaluate(2f), Is.EqualTo(0.5f), "the input is clamped before the curve");
        Assert.That(ResponseCurve.Linear(3f).Evaluate(0.9f), Is.EqualTo(1f), "output above one is clamped");
        Assert.That(ResponseCurve.Linear(1f, -0.5f).Evaluate(0.2f), Is.EqualTo(0f), "output below zero is clamped");
        Assert.That(ResponseCurve.Linear().Evaluate(float.NaN), Is.EqualTo(0f));
        Assert.That(ResponseCurve.Inverse.Evaluate(float.NaN), Is.EqualTo(0f), "an unknown input is no reason to act");
        Assert.That(ResponseCurve.Inverse.Evaluate(-2f), Is.EqualTo(1f));
        var odd = new ResponseCurve(CurveShape.Polynomial, 1f, 0.5f, 0f, 0.5f); // a fractional power of a negative number
        Assert.That(odd.Evaluate(0.2f), Is.EqualTo(0f));
        Assert.That(ResponseCurve.Logistic(1e6f, 0.5f).Evaluate(0f), Is.EqualTo(0f), "no overflow to NaN");
    }

    // ---------------- Actions and the reasoner ----------------

    private sealed class Knob
    {
        public float Value;
        public Knob(float value) { Value = value; }
    }

    private static Consideration Fixed(string name, Knob knob) =>
        new Consideration(name, (c, t) => knob.Value, ResponseCurve.Linear());

    /// <summary>An action that records how often it ran, scored by its considerations alone.</summary>
    private sealed class Plain : UtilityAction
    {
        public int Runs;
        public int LastTarget = int.MinValue;
        public Plain(string name, float weight, params Consideration[] considerations) : base(name, weight, considerations) { }
        public override void Execute(BotContext context, int target) { Runs++; LastTarget = target; }
    }

    /// <summary>Scored once per enemy in sight: the target's own health share, so the healthiest wins.</summary>
    private sealed class Pick : UtilityAction
    {
        public int LastTarget = -1;
        public Pick(params Consideration[] considerations) : base("pick", 1f, considerations) { }
        public override bool IsTargeted => true;
        public override bool IsCandidate(BotContext context, int index) =>
            context.Perception[index].Team != context.Me.Team && context.Perception[index].Visible;
        public override void Execute(BotContext context, int target) => LastTarget = target;
    }

    private static Consideration TargetHealth() => new Consideration("their health",
        (c, t) => c.Perception[t].Health / c.Perception[t].MaxHealth, ResponseCurve.Linear());

    /// <summary>A world with one Team 1 Claimant that sees around it, and a driver whose bot runs <paramref name="think"/>.</summary>
    private sealed class Rig
    {
        public readonly World World = new World(64, seed: 1) { Vision = VisionGrid.Build(MapLoader.Load(VisionTests.Small)) };
        public readonly Match Match;
        public readonly Unit Me;
        private readonly BotDriver _driver;
        private readonly Probe _probe;

        public Rig()
        {
            Match = new Match(World, new ISimSystem[] { new VisionSystem() });
            Me = Add(TeamId.Team1, new Vec2(5, 10), sight: 10f);
            _probe = new Probe(Me.Id);
            _driver = new BotDriver(World, new IBot[] { _probe });
        }

        public Unit Add(TeamId team, Vec2 at, float sight = 0f, float health = 500f)
        {
            Unit u = World.Units.Spawn(team, at, 0.4f);
            u.Role = UnitRole.Claimant;
            u.SightRange = sight;
            u.Stats.SetBase(StatId.MaxHealth, 500);
            u.RestoreFullHealth();
            if (health < 500f) World.Combat.Deal(null, u, DamageType.True, 500f - health);
            return u;
        }

        /// <summary>Lets vision catch up, then runs <paramref name="think"/> once with the bot's context.</summary>
        public void Think(Action<BotContext> think)
        {
            for (int i = 0; i < 3; i++) Match.Step();
            _probe.Run = think;
            _driver.Think();
        }
    }

    private sealed class Probe : IBot
    {
        public Action<BotContext>? Run;
        public UnitId Unit { get; }
        public int ReactionTicks => 0;
        public Probe(UnitId unit) { Unit = unit; }
        public void Think(BotContext context) => Run?.Invoke(context);
    }

    [Test]
    public void An_actions_score_is_the_product_of_its_considerations_times_its_weight()
    {
        var rig = new Rig();
        var a = new Plain("a", 0.5f, Fixed("x", new Knob(0.8f)));
        var none = new Plain("none", 1f, Fixed("x", new Knob(0f)), Fixed("y", new Knob(1f)));
        float score = 0f, vetoed = 1f;
        rig.Think(c => { score = a.Score(c, -1); vetoed = none.Score(c, -1); });
        Assert.That(score, Is.EqualTo(0.4f).Within(1e-6f), "one consideration: no compensation");
        Assert.That(vetoed, Is.EqualTo(0f), "any zero vetoes the action");
    }

    [Test]
    public void Compensation_keeps_an_action_with_many_good_considerations_from_losing_to_one_with_a_single_fair_one()
    {
        var rig = new Rig();
        var two = new Plain("two", 1f, Fixed("x", new Knob(0.5f)), Fixed("y", new Knob(0.5f)));
        var many = new Plain("many", 1f, Fixed("a", new Knob(0.9f)), Fixed("b", new Knob(0.9f)), Fixed("c", new Knob(0.9f)), Fixed("d", new Knob(0.9f)));
        float twoScore = 0f, manyScore = 0f;
        rig.Think(c => { twoScore = two.Score(c, -1); manyScore = many.Score(c, -1); });
        // Dave Mark: each score s becomes s + (1 − s)·(1 − 1/n)·s before the product.
        Assert.That(twoScore, Is.EqualTo(0.625f * 0.625f).Within(1e-6f));
        Assert.That(manyScore, Is.EqualTo(MathF.Pow(0.9f + 0.1f * 0.75f * 0.9f, 4)).Within(1e-5f));
        Assert.That(manyScore, Is.GreaterThan(0.7f), "four considerations at 0.9 beat one at 0.7; the raw product (0.656) would not");
    }

    [Test]
    public void The_reasoner_runs_the_highest_scoring_action_and_nothing_when_all_score_zero()
    {
        var rig = new Rig();
        var low = new Knob(0.3f);
        var high = new Knob(0.6f);
        var a = new Plain("a", 1f, Fixed("x", low));
        var b = new Plain("b", 1f, Fixed("x", high));
        var reasoner = new UtilityReasoner(0.25f, a, b);
        Decision d = default;
        rig.Think(c => d = reasoner.Think(c));
        Assert.That(d.Action, Is.SameAs(b));
        Assert.That(d.Score, Is.EqualTo(0.6f).Within(1e-6f));
        Assert.That((a.Runs, b.Runs), Is.EqualTo((0, 1)));
        Assert.That(b.LastTarget, Is.EqualTo(-1), "an untargeted action runs with no target");

        low.Value = 0f;
        high.Value = 0f;
        rig.Think(c => d = reasoner.Think(c));
        Assert.That(d.Action, Is.Null, "nothing worth doing");
        Assert.That(reasoner.Current, Is.Null);
        Assert.That(b.Runs, Is.EqualTo(1));
    }

    [Test]
    public void Equal_scores_go_to_the_first_action_listed()
    {
        var rig = new Rig();
        var first = new Plain("first", 1f, Fixed("x", new Knob(0.5f)));
        var second = new Plain("second", 1f, Fixed("x", new Knob(0.5f)));
        var reasoner = new UtilityReasoner(0f, first, second);
        Decision d = default;
        rig.Think(c => d = reasoner.Think(c));
        Assert.That(d.Action, Is.SameAs(first));
    }

    [Test]
    public void Without_a_commitment_bonus_a_bot_dithers_between_near_equal_actions_and_with_one_it_holds()
    {
        int Switches(float bonus)
        {
            var rig = new Rig();
            var x = new Knob(0f);
            var y = new Knob(0f);
            var a = new Plain("a", 1f, Fixed("x", x));
            var b = new Plain("b", 1f, Fixed("y", y));
            var reasoner = new UtilityReasoner(bonus, a, b);
            UtilityAction? last = null;
            int switches = 0;
            for (int i = 0; i < 20; i++)
            {
                bool even = i % 2 == 0;
                x.Value = even ? 0.55f : 0.45f; // a little noise in the inputs, as in a real fight
                y.Value = even ? 0.45f : 0.55f;
                Decision d = default;
                rig.Think(c => d = reasoner.Think(c));
                if (last != null && d.Action != last) switches++;
                last = d.Action;
            }
            return switches;
        }

        Assert.That(Switches(0f), Is.EqualTo(19), "no bonus: flips on every think");
        Assert.That(Switches(0.25f), Is.EqualTo(0), "a 25% bonus outweighs the noise");
    }

    [Test]
    public void The_bonus_only_delays_a_switch_a_clearly_better_action_still_wins()
    {
        var rig = new Rig();
        var x = new Knob(0.5f);
        var y = new Knob(0.3f);
        var a = new Plain("a", 1f, Fixed("x", x));
        var b = new Plain("b", 1f, Fixed("y", y));
        var reasoner = new UtilityReasoner(0.25f, a, b);
        Decision d = default;
        rig.Think(c => d = reasoner.Think(c));
        Assert.That(d.Action, Is.SameAs(a));

        y.Value = 0.6f; // under 0.5 × 1.25
        rig.Think(c => d = reasoner.Think(c));
        Assert.That(d.Action, Is.SameAs(a), "held: 0.6 < 0.625");
        Assert.That(d.Score, Is.EqualTo(0.625f).Within(1e-6f), "the decision reports the score with the bonus");

        y.Value = 0.7f;
        rig.Think(c => d = reasoner.Think(c));
        Assert.That(d.Action, Is.SameAs(b), "0.7 beats 0.625");
        Assert.That(reasoner.Current, Is.SameAs(b));
    }

    [Test]
    public void A_targeted_action_is_scored_once_per_candidate_and_runs_on_the_best()
    {
        var rig = new Rig();
        rig.Add(TeamId.Team2, new Vec2(8, 10), health: 200f);
        Unit healthy = rig.Add(TeamId.Team2, new Vec2(9, 10), health: 400f);
        rig.Add(TeamId.Team2, new Vec2(40, 10), health: 500f); // in the fog: not a candidate
        rig.Add(TeamId.Team1, new Vec2(6, 10), health: 500f); // a friend: not a candidate
        var pick = new Pick(TargetHealth());
        var reasoner = new UtilityReasoner(0.25f, pick);
        Decision d = default;
        rig.Think(c => d = reasoner.Think(c));
        Assert.That(d.Action, Is.SameAs(pick));
        Assert.That(d.TargetId, Is.EqualTo(healthy.Id));
        Assert.That(d.Score, Is.EqualTo(0.8f).Within(1e-6f));
        Assert.That(reasoner.CurrentTarget, Is.EqualTo(healthy.Id));
    }

    [Test]
    public void A_targeted_action_with_no_candidate_scores_nothing()
    {
        var rig = new Rig();
        var pick = new Pick(TargetHealth());
        var idle = new Plain("idle", 1f, Fixed("x", new Knob(0.1f)));
        var reasoner = new UtilityReasoner(0.25f, pick, idle);
        Decision d = default;
        rig.Think(c => d = reasoner.Think(c));
        Assert.That(d.Action, Is.SameAs(idle));
        Assert.That(pick.LastTarget, Is.EqualTo(-1));
    }

    [Test]
    public void The_bonus_belongs_to_the_action_and_its_target_switching_target_must_earn_it()
    {
        var rig = new Rig();
        Unit first = rig.Add(TeamId.Team2, new Vec2(8, 10), health: 400f);
        Unit second = rig.Add(TeamId.Team2, new Vec2(9, 10), health: 300f);
        var pick = new Pick(TargetHealth());
        var reasoner = new UtilityReasoner(0.25f, pick);
        Decision d = default;
        rig.Think(c => d = reasoner.Think(c));
        Assert.That(d.TargetId, Is.EqualTo(first.Id));

        rig.World.Combat.Deal(null, first, DamageType.True, 120f); // 280: second (300) is better, but not by 25%
        rig.Think(c => d = reasoner.Think(c));
        Assert.That(d.TargetId, Is.EqualTo(first.Id), "held: 300 < 280 × 1.25");

        rig.World.Combat.Deal(null, first, DamageType.True, 100f); // 180: 300 > 225
        rig.Think(c => d = reasoner.Think(c));
        Assert.That(d.TargetId, Is.EqualTo(second.Id), "switched once the new target is clearly better");
    }

    [Test]
    public void Thinking_allocates_nothing()
    {
        var rig = new Rig();
        rig.Add(TeamId.Team2, new Vec2(8, 10), health: 200f);
        rig.Add(TeamId.Team2, new Vec2(9, 10), health: 400f);
        var knob = new Knob(0.3f);
        var reasoner = new UtilityReasoner(0.25f, new Pick(TargetHealth()), new Plain("p", 1f, Fixed("x", knob), Fixed("y", knob)));
        long allocated = -1;
        Action<BotContext> think = c =>
        {
            reasoner.Think(c); // warm
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++) reasoner.Think(c);
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        };
        rig.Think(think);
        Assert.That(allocated, Is.EqualTo(0));
    }

    [Test]
    public void A_reasoner_needs_at_least_one_action_and_a_sane_bonus()
    {
        Assert.Throws<ArgumentException>(() => new UtilityReasoner(0.25f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new UtilityReasoner(-0.1f, new Plain("a", 1f)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Plain("a", -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => new Plain("a", float.NaN));
    }
}
