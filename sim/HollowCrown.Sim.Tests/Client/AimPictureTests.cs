using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>
/// What an aim shows (M7) is what the cast does: every aimed ability of the ten Claimants is cast in the sim, and what
/// it touches compared with the picture.
/// </summary>
public class AimPictureTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly Vec2 Here = new Vec2(30, 30);
    private const float Body = 0.5f;

    private static IEnumerable<(string Claimant, int Slot, AbilityDefinition Ability)> Aimed(TargetingType? type = null) =>
        from c in Enumerable.Range(0, Content.Claimants.Count).Select(i => Content.Claimants[i])
        from k in Enumerable.Range(0, c.KitCount)
        let a = c.Kit(k)
        let slot = k < c.Abilities.Length ? k : AbilitySlots.FirstPair + k - c.Abilities.Length
        where a != null && a.Targeting.Type != TargetingType.Self && (type == null || a.Targeting.Type == type)
        select (c.Id, slot, a);

    private static IEnumerable<TestCaseData> OnTheGround() =>
        Aimed().Where(a => a.Ability.Targeting.Type != TargetingType.Unit)
            .SelectMany(a => new[] { 1, a.Ability.MaxRank }.Select(rank => new TestCaseData(a.Claimant, a.Slot, rank).SetArgDisplayNames(a.Ability.Id, rank.ToString())));

    private static (World World, Match Match, Unit Caster) Field(string claimant, int slot, int rank)
    {
        var world = new World(16, seed: 5);
        var match = new Match(world, new ISimSystem[] { new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new ProjectileSystem(), new AreaSystem() });
        Unit caster = ClaimantSetup.Spawn(world, Content.Claimants.Get(claimant), TeamId.Team1, Here);
        for (int i = 0; i < rank; i++) 
            foreach (int part in AbilitySlots.IsPair(slot) ? new[] { AbilitySlots.PartsOf(slot).Item1, AbilitySlots.PartsOf(slot).Item2 } : new[] { slot }) Assert.That(caster.Abilities.Learn(part), Is.True);
        caster.Stats.SetBase(StatId.MaxResource, 1000);
        caster.AddResource(1000);
        return (world, match, caster);
    }

    /// <summary>How far a place is outside what is drawn: 0 inside.</summary>
    private static float Outside(in AimPicture p, Vec2 at)
    {
        float best = float.MaxValue;
        if (p.Radius > 0f) best = Math.Max(0f, Vec2.Distance(p.Centre, at) - p.Radius);
        if (p.BarWidth <= 0f) return best;
        Vec2 along = p.BarTo - p.BarFrom;
        float length = along.Length;
        along *= 1f / length;
        Vec2 offset = at - p.BarFrom;
        float x = offset.X * along.X + offset.Y * along.Y, y = Math.Abs(offset.X * along.Y - offset.Y * along.X);
        float past = Math.Max(0f, Math.Max(-x, x - length));
        float bar = p.BarRound
            ? Math.Max(0f, MathF.Sqrt(past * past + y * y) - p.BarWidth / 2)
            : MathF.Sqrt(past * past + MathF.Pow(Math.Max(0f, y - p.BarWidth / 2), 2));
        return Math.Min(best, bar);
    }

    /// <summary>Five arrows part as they fly: drawn as wide as they are at the end, so nobody outside is hit.</summary>
    [Test]
    public void A_fan_is_drawn_as_wide_as_it_ends()
    {
        AimPicture p = AimPicture.At(Content.Claimants.Get("claimant.piers").Abilities[0], 1, Here, 0.35f, Here + new Vec2(3, 0));
        Assert.That((p.BarFrom, p.BarTo, p.BarRound), Is.EqualTo((Here, Here + new Vec2(8, 0), true)));
        Assert.That(p.BarWidth, Is.EqualTo(0.5f + 4 * 0.2f * 8f).Within(1e-4f));
    }

    /// <summary>
    /// A body stands somewhere, the ability is cast, and the body feels it exactly when some of it is inside the picture:
    /// 150 places for each ability at its first and last rank, most of them near the edge.
    /// </summary>
    [TestCaseSource(nameof(OnTheGround))]
    public void What_is_drawn_is_what_is_hit(string claimant, int slot, int rank)
    {
        AbilityDefinition ability = AbilitySlots.IsPair(slot) ? Content.Claimants.Get(claimant).Pairs[slot - AbilitySlots.FirstPair] : Content.Claimants.Get(claimant).Abilities[slot];
        bool touches = ability.Effects.Any(e => e is IAreaEffect { Area: { Shape: AreaShape.Circle } } || e is SpawnAreaEffect { UnderCaster: false } || e is GlyphEffect || e is SpawnProjectileEffect { Count: 1 });
        if (!touches) Assert.Pass("a wall, a dash or a light: see the other tests");
        bool heals = ability.Effects.Any(e => e is SpawnAreaEffect a && a.Affects == Affects.Allies);
        var rng = new Pcg32(17, 3);
        int hit = 0, missed = 0, close = 0;
        for (int n = 0; n < 150; n++)
        {
            Vec2 aim = Here + new Vec2(rng.NextFloat() * 2 - 1, rng.NextFloat() * 2 - 1).Normalized * (1.5f + rng.NextFloat() * (ability.Targeting.Range - 1.6f));
            AimPicture p = AimPicture.At(ability, rank, Here, 0.35f, aim);
            Assert.That(p.State, Is.EqualTo(AimState.Ready));
            if (!p.BarRound) p.BarWidth = 0f; // a wall hurts nobody by itself
            Vec2 place = default;
            float outside = 0f;
            for (int tries = 0; tries < 500; tries++)
            {
                Vec2 round = p.Radius > 0f ? p.Centre : p.BarFrom + (p.BarTo - p.BarFrom) * rng.NextFloat();
                float size = Math.Max(p.Radius, p.BarWidth) + 2f;
                place = round + new Vec2(rng.NextFloat() * 2 - 1, rng.NextFloat() * 2 - 1) * size;
                outside = Outside(p, place) - Body;
                if (Math.Abs(outside) > 0.02f && Math.Abs(outside) < 0.5f) break; // not on the line itself
            }
            if (Math.Abs(outside) <= 0.02f) continue;
            if (Math.Abs(outside) < 0.1f) close++;

            var (world, match, caster) = Field(claimant, slot, rank);
            Unit body = world.Units.Spawn(heals ? TeamId.Team1 : TeamId.Team2, place, Body);
            body.Stats.SetBase(StatId.MaxHealth, 5000);
            body.RestoreFullHealth();
            world.Combat.Deal(null, body, DamageType.True, 2000);
            float before = body.Health;
            world.Commands.Enqueue(Command.Cast(caster.Id, slot, aim));
            bool felt = false;
            for (int t = 0; t < 100 && !felt; t++)
            {
                match.Step();
                felt = body.Health != before || body.Statuses.Has(StatusKind.Slow, world.Tick) || body.Statuses.Has(StatusKind.StatModifier, world.Tick);
            }
            Assert.That(felt, Is.EqualTo(outside < 0f), $"aimed at {aim}, a body at {place}, {outside:F3} m outside the picture");
            if (felt) hit++;
            else missed++;
        }
        Assert.That(hit, Is.GreaterThan(20));
        Assert.That(missed, Is.GreaterThan(20));
        Assert.That(close, Is.GreaterThan(5));
    }

    /// <summary>The wall stands on the bar: its corners are the bar's.</summary>
    /// <summary>The boat is as wide as the ferryman; what it strikes with everybody aboard is wider, and that counts.</summary>
    [TestCase(1, 1f)]
    [TestCase(3, 3f)]
    public void Barnabys_crossing_is_as_wide_as_what_it_strikes(int slot, float width)
    {
        AimPicture p = AimPicture.At(Content.Claimants.Get("claimant.barnaby").Abilities[slot], 1, Here, 0.5f, Here + new Vec2(4, 0));
        Assert.That(p.BarWidth, Is.EqualTo(width).Within(1e-4f));
    }

    [TestCase("claimant.brakka", 2, 1)]
    [TestCase("claimant.brakka", 2, 5)]
    [TestCase("claimant.brakka", 3, 3)]
    public void A_wall_stands_where_it_is_drawn(string claimant, int slot, int rank)
    {
        Vec2 aim = Here + new Vec2(3, 4);
        var (world, match, caster) = Field(claimant, slot, rank);
        AimPicture p = AimPicture.At(caster.Abilities[slot].Definition!, rank, Here, 0.35f, aim);
        world.Commands.Enqueue(Command.Cast(caster.Id, slot, aim));
        for (int t = 0; t < 30 && world.Terrain.Count == 0; t++) match.Step();
        Assert.That(world.Terrain.Count, Is.EqualTo(1));
        Assert.That(p.BarRound, Is.False);
        Vec2 along = p.BarTo - p.BarFrom, side = new Vec2(-along.Y, along.X).Normalized * (p.BarWidth / 2);
        foreach (Vec2 corner in new[] { p.BarFrom + side, p.BarFrom - side, p.BarTo + side, p.BarTo - side })
            Assert.That(Enumerable.Range(0, 4).Min(i => Vec2.Distance(world.Terrain.Corner(0, i), corner)), Is.LessThan(0.001f), corner.ToString());
    }

    /// <summary>A dash ends where the bar does: short of its length for a near aim, unless it always goes all the way; and from the edge of its reach when aimed past it.</summary>
    [TestCase("claimant.kesh", 1, 2f, AimState.Ready)]
    [TestCase("claimant.kesh", 1, 9f, AimState.Ready)]
    [TestCase("claimant.rook", 2, 2f, AimState.Ready)]
    [TestCase("claimant.rook", 2, 4.9f, AimState.Ready)]
    [TestCase("claimant.rook", 2, 8f, AimState.TooFar)]
    public void A_dash_ends_where_it_is_drawn(string claimant, int slot, float distance, AimState state)
    {
        Vec2 aim = Here + new Vec2(0.6f, -0.8f) * distance;
        var (world, match, caster) = Field(claimant, slot, 1);
        AimPicture p = AimPicture.At(caster.Abilities[slot].Definition!, 1, Here, caster.Radius, aim);
        Assert.That((p.State, p.BarRound, p.BarWidth), Is.EqualTo((state, true, caster.Radius * 2)));
        world.Commands.Enqueue(Command.Cast(caster.Id, slot, aim));
        for (int t = 0; t < 90; t++) match.Step();
        Assert.That(Vec2.Distance(caster.Position, p.BarTo), Is.LessThan(0.2f), $"{caster.Position} and {p.BarTo}"); // walking up, it stops within a step of its reach
        if (state == AimState.Ready) Assert.That(Vec2.Distance(caster.Position, p.BarTo), Is.LessThan(0.01f));
    }

    [Test]
    public void A_lantern_is_as_wide_as_its_light()
    {
        AbilityDefinition lantern = Content.Claimants.Get("claimant.vesper").Abilities[1];
        AimPicture p = AimPicture.At(lantern, 1, Here, 0.35f, Here + new Vec2(5, 0));
        Assert.That((p.Radius, p.Reach, p.Centre), Is.EqualTo((7f, 8f, Here + new Vec2(5, 0))));
    }

    /// <summary>An effect added later without a picture is found here.</summary>
    [Test]
    public void Every_ability_aimed_at_the_ground_shows_something()
    {
        foreach (var (_, _, ability) in Aimed().Where(a => a.Ability.Targeting.Type != TargetingType.Unit))
        {
            AimPicture p = AimPicture.At(ability, 0, Here, 0.35f, Here + new Vec2(2, 1));
            Assert.That(p.Radius > 0f || p.BarWidth > 0f, Is.EqualTo(ability.Id != "wilmot.up_again" && ability.Id != "sidony.the_other_one"), ability.Id + ": of his graves, or her likenesses, the nearest, wherever that is");
            Assert.That(p.Reach > 0f, Is.EqualTo(ability.Targeting.Type == TargetingType.Point), ability.Id);
            Assert.That(p.From, Is.EqualTo(Here));
        }
    }

    /// <summary>Too far is what the server walks for, to the tolerance it has.</summary>
    [Test]
    public void The_edge_of_the_reach_is_the_server_s()
    {
        AbilityDefinition fire = Content.Claimants.Get("claimant.quill").Abilities[0]; // 8 m
        AimState At(float far) => AimPicture.At(fire, 1, Vec2.Zero, 0.35f, new Vec2(far, 0)).State;
        Assert.That((At(7.99f), At(8f), At(8.00005f), At(8.01f)), Is.EqualTo((AimState.Ready, AimState.Ready, AimState.Ready, AimState.TooFar)));
        AimState On(float far) => AimPicture.On(2f, Vec2.Zero, new Vec2(far, 0), 0.5f).State;
        Assert.That((On(2.4f), On(2.5f), On(2.51f)), Is.EqualTo((AimState.Ready, AimState.Ready, AimState.TooFar)));
        Assert.That(On(2.50005f), Is.EqualTo(AimState.Ready), "the server's tolerance");
        Assert.That(AimPicture.On(2f, Vec2.Zero, new Vec2(1, 0), 0f).State, Is.EqualTo(AimState.NoTarget));
    }

    [Test]
    public void An_aim_on_one_s_own_feet_has_no_way_to_go()
    {
        AimPicture p = AimPicture.At(Content.Claimants.Get("claimant.vesper").Abilities[0], 1, Here, 0.35f, Here);
        Assert.That((p.State, p.BarWidth, p.Radius), Is.EqualTo((AimState.Ready, 0f, 0f)));
    }

    /// <summary>Shapes no ability has yet: a line straight from the caster, and two circles of which the wider counts.</summary>
    [Test]
    public void Lines_and_the_widest_of_two_circles_are_drawn_too()
    {
        string library = """
            { "schema": 1, "abilities": [
              { "id": "test.sweep", "targeting": { "type": "Direction", "range": 6 }, "cooldown": 5, "effects": [
                { "type": "Damage", "damageType": "Magic", "amount": 10, "area": { "shape": "Line", "length": 6, "width": 2 } } ] },
              { "id": "test.rings", "targeting": { "type": "Point", "range": 6 }, "cooldown": 5, "effects": [
                { "type": "Damage", "damageType": "Magic", "amount": 10, "area": { "shape": "Circle", "radius": 3 } },
                { "type": "ApplyStatus", "status": "KnockUp", "duration": 1, "area": { "shape": "Circle", "radius": 1.5 } } ] } ] }
            """;
        var effects = new EffectRegistry();
        StandardEffects.Register(effects);
        AbilityLibrary abilities = AbilityLibrary.Load(library, effects);
        AimPicture p = AimPicture.At(abilities.Get("test.sweep"), 1, Here, 0.35f, Here + new Vec2(0, 2));
        Assert.That((p.BarFrom, p.BarTo, p.BarWidth, p.BarRound, p.Radius), Is.EqualTo((Here, Here + new Vec2(0, 6), 2f, false, 0f)));
        Assert.That(AimPicture.At(abilities.Get("test.rings"), 1, Here, 0.35f, Here + new Vec2(0, 2)).Radius, Is.EqualTo(3f));
    }

    // ---------------- through the controls ----------------

    private sealed class Seat
    {
        public readonly MatchSession Session;
        public readonly WireContent Wire = new WireContent(Content);
        public readonly UnitScene Scene;
        public readonly OwnHud Hud;
        public readonly PlayerControls Controls;
        public readonly Unit Me, Foe;

        public Seat(string claimant)
        {
            Session = MatchFactory.Create(Content, new MatchConfig { Seed = 1, Team1 = new[] { claimant }, Team2 = new[] { "claimant.mordaunt" } });
            (Me, Foe) = (Session.Team1[0], Session.Team2[0]);
            Foe.Position = Me.Position + new Vec2(4, 0);
            Me.Abilities.Learn(0);
            Scene = new UnitScene(new UnitLooks(Content, Wire));
            Hud = new OwnHud(Content, Wire);
            Controls = new PlayerControls(new ClaimantKits(Content, Wire), Me.Id, TeamId.Team1);
            Look();
        }

        public void Look()
        {
            Session.Match.Step();
            var snapshot = new Snapshot();
            snapshot.Capture(Session.World, TeamId.Team1, Wire);
            Hud.Update(snapshot, Me.Id);
            var history = new SnapshotHistory();
            history.Capture(Session.World, TeamId.Team1, Wire);
            var interpolator = new SnapshotInterpolator();
            interpolator.Update(history, (uint)Session.World.Tick, Session.World.Tick);
            Scene.Update(interpolator);
        }

        public AimPicture Aim(Vec2 ground, bool onGround = true)
        {
            Controls.Frame(Scene, onGround, ground);
            return Controls.Aim(Scene, Hud, onGround, ground);
        }
    }

    [Test]
    public void The_picture_comes_with_the_key_and_goes_with_the_cast()
    {
        var seat = new Seat("claimant.vesper");
        Vec2 me = seat.Me.Position, there = me + new Vec2(3, 4);
        Assert.That(seat.Aim(there).State, Is.EqualTo(AimState.None), "nothing aimed");
        seat.Controls.AbilityDown(0, false);
        AimPicture p = seat.Aim(there);
        Assert.That((p.State, p.BarFrom, p.BarWidth), Is.EqualTo((AimState.Ready, me, 0.7f)));
        Assert.That(Vec2.Distance(p.BarTo, me + new Vec2(5.4f, 7.2f)), Is.LessThan(0.001f));
        Assert.That(seat.Aim(there, onGround: false).State, Is.EqualTo(AimState.None), "the pointer is off the map");
        Assert.That(seat.Aim(new Vec2(float.NaN, 0)).State, Is.EqualTo(AimState.None));

        seat.Aim(there);
        seat.Controls.AbilityDown(1, false);
        Assert.That(seat.Aim(there).State, Is.EqualTo(AimState.NotNow), "the lantern is not learned yet");
        Assert.That(seat.Aim(there).Radius, Is.EqualTo(7f), "shown all the same");

        seat.Controls.AbilityDown(0, false);
        seat.Aim(there);
        seat.Controls.Primary();
        Assert.That(seat.Aim(there).State, Is.EqualTo(AimState.None), "cast");
    }

    [Test]
    public void It_is_grey_while_it_cools_and_gone_for_the_fallen()
    {
        var seat = new Seat("claimant.vesper");
        Vec2 there = seat.Me.Position + new Vec2(3, 4);
        seat.Session.World.Commands.Enqueue(Command.Cast(seat.Me.Id, 0, there));
        seat.Look();
        seat.Aim(there);
        seat.Controls.AbilityDown(0, false);
        Assert.That(seat.Aim(there).State, Is.EqualTo(AimState.NotNow));
        seat.Session.World.Combat.Deal(null, seat.Me, DamageType.True, 100000);
        seat.Look();
        Assert.That(seat.Me.IsDead, Is.True);
        Assert.That(seat.Aim(there).State, Is.EqualTo(AimState.None));
    }

    [Test]
    public void A_unit_to_cast_on_is_ringed_only_if_it_fits()
    {
        var seat = new Seat("claimant.wren"); // rebuke: an enemy within 5 m; vow: an ally within 7
        Vec2 me = seat.Me.Position, foe = seat.Foe.Position;
        seat.Aim(foe);
        seat.Controls.AbilityDown(0, false);
        AimPicture p = seat.Aim(foe + new Vec2(0.1f, 0));
        Assert.That((p.State, p.Centre, p.Radius, p.Reach, p.From), Is.EqualTo((AimState.Ready, foe, seat.Foe.Radius, 5f, me)));
        p = seat.Aim(me + new Vec2(0, 3));
        Assert.That((p.State, p.Radius, p.Reach), Is.EqualTo((AimState.NoTarget, 0f, 5f)));
        Assert.That(seat.Aim(me).State, Is.EqualTo(AimState.NoTarget), "not on oneself");
        seat.Foe.Position = me + new Vec2(8, 0);
        seat.Look();
        Assert.That(seat.Aim(seat.Foe.Position).State, Is.EqualTo(AimState.TooFar));

        seat.Me.Abilities.Learn(1);
        seat.Controls.AbilityDown(1, false);
        Assert.That(seat.Aim(seat.Foe.Position).Radius, Is.EqualTo(0f), "a vow is not for an enemy");
    }

    [Test]
    public void A_wall_grows_with_its_rank_and_none_is_drawn_for_a_claimant_not_in_the_scene()
    {
        var seat = new Seat("claimant.brakka");
        for (int i = 0; i < 3; i++) seat.Me.Abilities.Learn(2);
        seat.Look();
        Vec2 there = seat.Me.Position + new Vec2(3, 4);
        seat.Aim(there);
        seat.Controls.AbilityDown(2, false);
        AimPicture p = seat.Aim(there);
        Assert.That(Vec2.Distance(p.BarFrom, p.BarTo), Is.EqualTo(6f).Within(0.001f), "rank 3");
        var empty = new UnitScene(new UnitLooks(Content, seat.Wire));
        Assert.That(seat.Controls.Aim(empty, seat.Hud, true, there).State, Is.EqualTo(AimState.None));
    }

    [Test]
    public void An_attack_move_shows_where_it_would_go()
    {
        var seat = new Seat("claimant.vesper");
        Vec2 there = seat.Me.Position + new Vec2(30, 4);
        seat.Aim(there);
        seat.Controls.AttackMoveKey();
        AimPicture p = seat.Aim(there);
        Assert.That((p.State, p.Centre, p.Radius, p.Reach, p.BarWidth), Is.EqualTo((AimState.Ready, there, PlayerControls.AttackMoveSpot, 0f, 0f)));
        seat.Controls.Cancel();
        Assert.That(seat.Aim(there).State, Is.EqualTo(AimState.None));
    }

    [Test]
    public void Drawing_an_aim_allocates_nothing()
    {
        var seat = new Seat("claimant.brakka");
        Vec2 there = seat.Me.Position + new Vec2(3, 4);
        for (int slot = 0; slot < 4; slot++)
        {
            seat.Aim(there);
            seat.Controls.AbilityDown(slot, false);
            if (seat.Controls.Aiming < 0) continue;
            seat.Controls.Aim(seat.Scene, seat.Hud, true, there);
            long least = long.MaxValue;
            for (int round = 0; round < 3; round++)
            {
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 100; i++) seat.Controls.Aim(seat.Scene, seat.Hud, true, there);
                least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
            }
            Assert.That(least, Is.Zero, $"slot {slot}");
        }
    }
}
