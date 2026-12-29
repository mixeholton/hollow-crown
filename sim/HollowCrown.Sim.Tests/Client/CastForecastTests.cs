using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>What the client expects a cast to do to its own walk, and how the prediction acts on it.</summary>
public class CastForecastTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private World _world = null!;
    private Match _match = null!;
    private Unit _me = null!;
    private WireContent _wire = null!;
    private CastForecast _forecast = null!;

    private void Seat(string pick, bool learn = true)
    {
        MatchConfig config = MatchConfig.Standard(1, 4);
        config.Team1 = new[] { pick };
        MatchSession s = MatchFactory.Create(Content, config);
        _world = s.World;
        _match = s.Match;
        _me = s.Team1[0];
        EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(6));
        if (learn) for (int slot = 0; slot < 4; slot++) _me.Abilities.Learn(slot);
        _me.RestoreFullResource();
        _wire = new WireContent(Content);
        _forecast = new CastForecast(Content, _wire);
        See();
    }

    private void See()
    {
        var snapshot = new Snapshot();
        snapshot.Capture(_world, TeamId.Team1, _wire);
        _forecast.OnSnapshot(snapshot, _me.Id);
    }

    private int Stands(int slot, float away = 1f, long inTicks = 1) =>
        _forecast.StandTicks(Command.Cast(_me.Id, slot, _me.Position + new Vec2(0f, away)), _world.Tick + inTicks, _me.Position);

    [Test]
    public void An_instant_cast_in_range_costs_no_step_a_wind_up_its_length_and_one_out_of_range_is_not_known()
    {
        Seat("claimant.quill");
        Assert.That(Stands(0), Is.Zero);
        Assert.That(Stands(3), Is.EqualTo(18), "0.6 s");
        Assert.That(Stands(0, away: 7.99f), Is.Zero);
        Assert.That(Stands(0, away: 8.01f), Is.EqualTo(CastForecast.Unknown), "it walks there");
        Assert.That(Stands(2, away: 30f), Is.Zero, "a direction is never out of range");
        Assert.That(Stands(-1), Is.Zero);
        Assert.That(Stands(99), Is.Zero);
    }

    [Test]
    public void Through_the_wind_up_of_a_basic_ability_it_walks_on_through_a_great_one_s_not()
    {
        Seat("claimant.rafe");
        Assert.That(Stands(0), Is.EqualTo(6));
        bool Walks(int slot) => _forecast.WalksOn(Command.Cast(_me.Id, slot, _me.Position));
        Assert.That((Walks(0), Walks(3), Walks(-1), Walks(99)), Is.EqualTo((true, false, false, false)));
    }

    [Test]
    public void What_another_body_casts_costs_the_first_no_step()
    {
        Seat("claimant.odo");
        Assert.That((Stands(3), Stands(1), Stands(1, away: 30f)), Is.EqualTo((15, 0, 0)), "the tree is his to fell, the wedge is Fen's to throw");
    }

    [Test]
    public void A_target_is_in_range_from_its_edge_and_a_dash_or_a_hiding_place_is_not_known()
    {
        Seat("claimant.kesh");
        Assert.That(Stands(0, away: 2.3f), Is.Zero);
        Assert.That(Stands(0, away: 2.4f), Is.EqualTo(CastForecast.Unknown));
        Assert.That(Stands(1), Is.EqualTo(CastForecast.Unknown));
        Assert.That(Stands(2), Is.EqualTo(CastForecast.Unknown));
        Assert.That(Stands(3), Is.EqualTo(6), "0.2 s");
    }

    [Test]
    public void Rooted_nobody_waits_for_a_dash()
    {
        Seat("claimant.kesh");
        _me.ApplyStatus(StatusKind.Root, default, UnitId.None, _world.Tick, 60);
        See();
        Assert.That((Stands(1), Stands(3)), Is.EqualTo((0, 6)));
    }

    [Test]
    public void A_cast_that_cannot_go_off_changes_nothing()
    {
        Seat("claimant.quill", learn: false);
        Assert.That(Stands(3), Is.Zero, "not learned");

        Seat("claimant.quill");
        _world.Commands.Enqueue(Command.Cast(_me.Id, 0, _me.Position));
        _match.Step();
        See();
        int left = (int)(_me.Abilities[0].ReadyAtTick - _world.Tick);
        Assert.That(left, Is.GreaterThan(100));
        Assert.That(Stands(0, away: 9f, inTicks: left - 6), Is.Zero, "too early to wait for");
        Assert.That(Stands(0, away: 9f, inTicks: left - 5), Is.EqualTo(CastForecast.Unknown), "it waits five ticks, and then walks there");

        Seat("claimant.quill");
        _me.Stats.SetBase(StatId.MaxResource, 90f);
        _me.RestoreFullResource();
        See();
        Assert.That(Stands(3), Is.Zero, "it costs 100");

        Seat("claimant.wilmot");
        Assert.That(Stands(2), Is.Zero, "no grave to come up out of: it walks on");
        foreach (IEffect dig in Content.Abilities.Get("wilmot.dig").Effects) dig.Apply(new EffectContext(_world, _me, 1, _me.Position + new Vec2(3f, 0f), null));
        See();
        Assert.That(Stands(2), Is.EqualTo(9), "0.3 s");

        foreach (StatusKind kind in new[] { StatusKind.Stun, StatusKind.Silence, StatusKind.KnockUp })
        {
            Seat("claimant.quill");
            _me.ApplyStatus(kind, _world.NewModifierSource(), UnitId.None, _world.Tick, 30);
            See();
            Assert.That(Stands(3), Is.Zero, kind.ToString());
        }

        Seat("claimant.quill");
        _me.Displacement.Start(DisplacementKind.Knockback, new Vec2(1, 0), 10f, 3f);
        See();
        Assert.That(Stands(3), Is.Zero, "knocked back");
    }

    [Test]
    public void Before_a_snapshot_shows_the_Claimant_nothing_is_expected()
    {
        Seat("claimant.quill");
        var fresh = new CastForecast(Content, _wire);
        var snapshot = new Snapshot();
        snapshot.Capture(_world, TeamId.Team1, _wire);
        fresh.OnSnapshot(snapshot, new UnitId(999, 1));
        Assert.That(fresh.StandTicks(Command.Cast(_me.Id, 3, _me.Position), 1, _me.Position), Is.Zero);
    }

    // ---------------------------------------------------------------- the prediction

    private static readonly UnitId Me = new UnitId(3, 1);
    private static readonly Vec2 Start = new Vec2(4f, 55f);
    private static readonly Command Cast = Command.Cast(Me, 3, Start);

    private static Command WalkTo(float y) => Command.Move(Me, new Vec2(4f, y));

    /// <summary>At rest at tick 100, a tenth of a metre a tick; or walking up.</summary>
    private static MovePredictor Predictor(OrderType order = OrderType.None, bool casting = false)
    {
        var predictor = new MovePredictor(new ClientNavigation(Content).Grid);
        predictor.Reconcile(100, 0, Start, new Vec2(0f, 1f), Private(order), dead: false, casting);
        return predictor;
    }

    private static ClaimantPrivate Private(OrderType order) =>
        new ClaimantPrivate { Order = order, OrderPoint = new Vec2(4f, 60f), MoveSpeedMm = 3_000, CanMove = true };

    private static float Up(MovePredictor predictor, long tick)
    {
        predictor.Predict(tick);
        return predictor.Position.Y - Start.Y;
    }

    [Test]
    public void A_cast_it_walks_on_through_is_not_even_recorded()
    {
        MovePredictor predictor = Predictor(OrderType.Move);
        Assert.That(predictor.Issue(1, 101, Cast, castStands: 0), Is.False);
        Assert.That(predictor.PendingCount, Is.Zero);
        Assert.That(Up(predictor, 110), Is.EqualTo(1f).Within(1e-3f));
        predictor.Issue(1, 101, Cast);
        Assert.That(Up(predictor, 110), Is.Zero, "held, for one not known");
        Assert.That(predictor.Predicting, Is.False);
    }

    [Test]
    public void It_stands_for_a_wind_up_and_then_walks_on()
    {
        MovePredictor predictor = Predictor(OrderType.Move);
        predictor.Issue(1, 103, Cast, castStands: 6);
        Assert.That(Up(predictor, 102), Is.EqualTo(0.2f).Within(1e-3f));
        Assert.That(Up(predictor, 108), Is.EqualTo(0.2f).Within(1e-3f));
        Assert.That(predictor.Predicting, Is.True, "standing is a prediction too");
        Assert.That(Up(predictor, 109), Is.EqualTo(0.3f).Within(1e-3f), "off on the tick it goes off");
        Assert.That(Up(predictor, 112), Is.EqualTo(0.6f).Within(1e-3f));
    }

    [Test]
    public void It_goes_on_slowly_through_a_wind_up_it_may_walk_through()
    {
        MovePredictor predictor = Predictor(OrderType.Move);
        predictor.Issue(1, 103, Cast, castStands: 5, walksOn: true);
        Assert.That(Up(predictor, 107), Is.EqualTo(0.2f + 5 * 0.06f).Within(1e-3f));
        Assert.That(predictor.Facing, Is.EqualTo(new Vec2(0f, 1f)));
        Assert.That(Up(predictor, 109), Is.EqualTo(0.7f).Within(1e-3f));
        predictor.Issue(2, 105, WalkTo(50f));
        Assert.That(Up(predictor, 107), Is.EqualTo(0.2f + 2 * 0.06f - 3 * 0.06f).Within(1e-3f), "a click turns it at once");
        Assert.That(predictor.Facing, Is.EqualTo(new Vec2(0f, 1f)), "but not its eyes");
        Assert.That(predictor.Predicting, Is.True);

        // The server has it so far; what it stands for is remembered, and that it walks.
        predictor.Reconcile(105, 2, Start, new Vec2(1f, 0f), Private(OrderType.Cast), dead: false, casting: true);
        Assert.That(Up(predictor, 107), Is.EqualTo(-2 * 0.06f).Within(1e-3f));
        Assert.That(Up(predictor, 108), Is.EqualTo(-2 * 0.06f - 0.1f).Within(1e-3f));
        predictor.Reconcile(109, 2, Start, new Vec2(1f, 0f), Private(OrderType.None), dead: false, casting: false);
        predictor.Issue(3, 110, WalkTo(55.1f));
        predictor.Issue(4, 110, Cast, castStands: 6, walksOn: true);
        Assert.That(Up(predictor, 120), Is.EqualTo(0.1f).Within(1e-3f), "it stops where it was going");
    }

    [Test]
    public void Whom_it_chases_through_a_wind_up_is_the_server_s_to_say()
    {
        MovePredictor predictor = Predictor(OrderType.Attack);
        predictor.Issue(1, 101, Cast, castStands: 6, walksOn: true);
        Assert.That(Up(predictor, 103), Is.Zero);
        Assert.That(predictor.Predicting, Is.False);
        predictor = Predictor(OrderType.Attack);
        predictor.Issue(1, 101, Cast, castStands: 6);
        predictor.Predict(103);
        Assert.That(predictor.Predicting, Is.True, "it stands");
    }

    [TestCase(OrderType.None)]
    [TestCase(OrderType.Recall)]
    [TestCase(OrderType.Claim)]
    public void What_was_no_walk_is_not_taken_up_after_the_wind_up(OrderType before)
    {
        MovePredictor predictor = Predictor(before);
        predictor.Issue(1, 103, Cast, castStands: 6);
        Assert.That(Up(predictor, 120), Is.Zero);
        Assert.That(predictor.Predicting, Is.True);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void A_click_during_a_wind_up_waits_for_its_end(bool sameFrame)
    {
        MovePredictor predictor = Predictor();
        predictor.Issue(1, 101, Cast, castStands: 6);
        predictor.Issue(sameFrame ? (ushort)1 : (ushort)2, sameFrame ? 101 : 103, WalkTo(50f));
        Assert.That(Up(predictor, 106), Is.Zero);
        Assert.That(Up(predictor, 109), Is.EqualTo(-0.3f).Within(1e-3f));
    }

    [Test]
    public void A_walk_given_in_the_frame_of_a_cast_is_taken_up_after_it()
    {
        MovePredictor predictor = Predictor();
        predictor.Issue(1, 101, WalkTo(50f));
        predictor.Issue(1, 101, Cast, castStands: 6);
        predictor.Issue(1, 101, Cast, castStands: 6);
        Assert.That(predictor.PendingCount, Is.EqualTo(1));
        Assert.That(Up(predictor, 106), Is.Zero);
        Assert.That(Up(predictor, 109), Is.EqualTo(-0.3f).Within(1e-3f));
    }

    [Test]
    public void Nothing_of_a_frame_is_left_in_the_next_match()
    {
        MovePredictor predictor = Predictor();
        predictor.Issue(1, 101, Cast, castStands: 6);
        predictor.Issue(1, 101, WalkTo(50f));
        predictor.Reset();
        predictor.Reconcile(10, 0, Start, new Vec2(0f, 1f), Private(OrderType.Move), dead: false);
        predictor.Issue(1, 11, Cast, castStands: 6);
        Assert.That(Up(predictor, 19), Is.EqualTo(0.3f).Within(1e-3f), "the walk it was on, not the old frame's");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void Stop_ends_a_wind_up_and_leaves_nothing_waiting(bool sameFrame)
    {
        MovePredictor predictor = Predictor(OrderType.Move);
        predictor.Issue(1, 101, Cast, castStands: 6);
        predictor.Issue(sameFrame ? (ushort)1 : (ushort)2, sameFrame ? 101 : 103, Command.Stop(Me));
        Assert.That(Up(predictor, 115), Is.Zero);
        predictor.Issue(3, 105, WalkTo(60f));
        Assert.That(Up(predictor, 106), Is.EqualTo(0.2f).Within(1e-3f), "the wind-up is over");
    }

    [Test]
    public void A_second_cast_during_a_wind_up_keeps_the_walk_that_waits_unless_it_brings_its_own()
    {
        MovePredictor predictor = Predictor();
        predictor.Issue(1, 101, Cast, castStands: 6);
        predictor.Issue(2, 102, WalkTo(60f));
        predictor.Issue(3, 103, Cast, castStands: 6);
        Assert.That(Up(predictor, 109), Is.EqualTo(0.3f).Within(1e-3f));
        predictor.Issue(4, 104, Cast, castStands: 6);
        predictor.Issue(4, 104, WalkTo(50f));
        Assert.That(Up(predictor, 109), Is.EqualTo(-0.3f).Within(1e-3f));
    }

    [Test]
    public void A_wind_up_the_server_has_begun_is_stood_out_and_what_waits_is_kept()
    {
        MovePredictor predictor = Predictor(OrderType.Move);
        predictor.Issue(1, 101, Cast, castStands: 6);
        predictor.Issue(2, 102, WalkTo(50f));
        predictor.Reconcile(103, 2, Start, new Vec2(0f, 1f), Private(OrderType.Cast), dead: false, casting: true);
        Assert.That(predictor.PendingCount, Is.Zero, "both frames have arrived");
        Assert.That(Up(predictor, 106), Is.Zero);
        Assert.That(Up(predictor, 109), Is.EqualTo(-0.3f).Within(1e-3f));

        // It lasts longer than expected: it stands until the next tick, each time a snapshot says so.
        predictor.Reconcile(108, 2, Start, new Vec2(0f, 1f), Private(OrderType.Cast), dead: false, casting: true);
        Assert.That(Up(predictor, 109), Is.EqualTo(-0.1f).Within(1e-3f));
        // It is over, and the server's order counts.
        predictor.Reconcile(109, 2, Start, new Vec2(0f, 1f), Private(OrderType.Move), dead: false, casting: false);
        Assert.That(Up(predictor, 111), Is.EqualTo(0.2f).Within(1e-3f));
        // The next wind-up has nothing of the last.
        predictor.Reconcile(112, 2, Start, new Vec2(0f, 1f), Private(OrderType.Cast), dead: false, casting: true);
        Assert.That(Up(predictor, 160), Is.Zero);
    }

    [Test]
    public void A_wind_up_no_frame_told_of_is_held_until_a_snapshot_ends_it()
    {
        MovePredictor predictor = Predictor(OrderType.Cast, casting: true);
        Assert.That(Up(predictor, 140), Is.Zero);
        Assert.That(predictor.Predicting, Is.False);
        predictor.Issue(1, 101, WalkTo(60f));
        Assert.That(Up(predictor, 140), Is.Zero);
        predictor.Reconcile(110, 1, Start, new Vec2(0f, 1f), Private(OrderType.Move), dead: false);
        Assert.That(Up(predictor, 113), Is.EqualTo(0.3f).Within(1e-3f));
    }
}
