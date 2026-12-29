using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Terrain;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M7: where a cast lands, from its beginning in the sim to the warning and the burst on the ground (docs/BLUEPRINT.md §8).</summary>
public class CastSceneTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    private static readonly EffectLooks Looks = new EffectLooks(Content, Wire);
    private static readonly byte[] Buffer = new byte[64 * 1024];
    private static readonly Lane Road = new Lane("road", new[] { new Vec2(5, 10), new Vec2(55, 10) });

    /// <summary>One Claimant in the middle of the map with every ability at rank 1, a mate, a Levy of its own and two enemies.</summary>
    private sealed class Rig
    {
        public static readonly Vec2 Home = new Vec2(110f, 64f);
        public readonly World World = new World(64, seed: 3);
        public readonly Match Match;
        public readonly Unit Me, Mate, Levy, Foe, Far;
        public readonly SnapshotHistory Mine = new SnapshotHistory(), Theirs = new SnapshotHistory();
        public readonly UnitScene Units = new UnitScene(new UnitLooks(Content, Wire));
        public readonly CastScene Casts = new CastScene(Looks);
        public readonly MarksScene Marks = new MarksScene();
        public readonly SnapshotInterpolator Now = new SnapshotInterpolator();

        public Rig(string claimant, bool fog = false)
        {
            if (fog) World.Vision = VisionGrid.Build(Content.Map);
            Match = new Match(World, new ISimSystem[]
            {
                new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new ProjectileSystem(), new AreaSystem(),
                new HideSystem(), new OathSystem(), new VowSystem(), new TerrainSystem(), new DeathSystem(), new VisionSystem(),
            });
            Me = Spawn(claimant, TeamId.Team1, Home);
            Mate = Spawn(claimant == "claimant.wren" ? "claimant.vesper" : "claimant.wren", TeamId.Team1, Home + new Vec2(0f, 2f));
            Levy = World.Units.Spawn(TeamId.Team1, Home + new Vec2(-2f, 0f), 0.4f);
            Levy.Archetype = "levy.footman";
            Levy.Stats.SetBase(StatId.MaxHealth, 400);
            Levy.RestoreFullHealth();
            Levy.Brain.AssignLevy(Road, TeamId.Team1);
            Foe = Spawn("claimant.grael", TeamId.Team2, Home + new Vec2(1.6f, 0f));
            Far = Spawn("claimant.brakka", TeamId.Team2, Home + new Vec2(4f, 0f));
            Tick(6);
        }

        private Unit Spawn(string id, TeamId team, Vec2 at)
        {
            Unit u = ClaimantSetup.Spawn(World, Content.Claimants.Get(id), team, at);
            for (int slot = 0; slot < 4; slot++) u.Abilities.Learn(slot);
            u.Stats.SetBase(StatId.MaxResource, 5000);
            u.Stats.SetBase(StatId.AbilityHaste, 1e6f);
            u.RestoreFullResource();
            return u;
        }

        public void Tick(int ticks = 1)
        {
            for (int i = 0; i < ticks; i++)
            {
                Match.Step();
                Mine.Capture(World, TeamId.Team1, Wire);
                Theirs.Capture(World, TeamId.Team2, Wire);
            }
        }

        public Snapshot Newest(bool mine = true) => (mine ? Mine : Theirs).TryGet((uint)World.Tick, out Snapshot s) ? s : throw new InvalidOperationException();

        public void Cast(int slot, Unit? at = null, Vec2? ground = null, Unit? by = null) =>
            World.Commands.Enqueue(Command.Cast((by ?? Me).Id, slot, ground ?? at?.Position ?? Me.Position, at?.Id ?? default));

        public void Draw(double at, bool mine = true)
        {
            Assert.That(Now.Update(mine ? Mine : Theirs, (uint)World.Tick, at), Is.True);
            Units.Update(Now);
            Casts.Update(Now, Units, Newest(mine));
            Marks.Update(Newest(mine), at);
        }
    }

    // ---------------------------------------------------------------- lightning

    private static (float From, float To, float Strike)[] Lines(ArcScene arcs) =>
        Enumerable.Range(0, arcs.Count).Select(i => arcs[i]).Select(a => (a.From.X - Rig.Home.X, a.To.X - Rig.Home.X, a.Strike)).ToArray();

    private static void Rod(Rig r, float east, Unit? by = null)
    {
        foreach (IEffect effect in Content.Abilities.Get("emeric.rod").Effects) effect.Apply(new EffectContext(r.World, by ?? r.Me, 1, Rig.Home + new Vec2(east, 0f), null));
    }

    [Test]
    public void The_lines_lightning_can_run_along_are_drawn_for_both_sides_and_light_up_as_it_does()
    {
        var r = new Rig("claimant.emeric");
        var arcs = new ArcScene(Content, Wire);
        r.Draw(r.World.Tick);
        arcs.Update(r.Units, r.Casts, r.Marks);
        Assert.That(arcs.Count, Is.Zero, "no rod, no line");
        Assert.That(() => arcs[0], Throws.TypeOf<ArgumentOutOfRangeException>());
        Rod(r, 3f);
        Rod(r, 9f);
        r.Tick(3);
        foreach (bool mine in new[] { true, false })
        {
            r.Draw(r.World.Tick, mine);
            arcs.Update(r.Units, r.Casts, r.Marks);
            Assert.That(Lines(arcs), Is.EqualTo(new[] { (0f, 3f, 0f), (3f, 9f, 0f) }).Within(0.05f), "nine metres are too far for the third");
            Assert.That((arcs[0].Team, arcs[0].Width), Is.EqualTo((TeamId.Team1, 1.8f)));
        }
        float health = r.Foe.Health;
        r.Cast(1);
        while (r.Foe.Health == health) r.Tick();
        float struckAt = r.World.Tick;
        r.Tick(12);
        r.Draw(struckAt - 2, mine: false);
        arcs.Update(r.Units, r.Casts, r.Marks);
        Assert.That(Lines(arcs).Select(l => l.Strike), Is.All.Zero, "still winding up");
        r.Draw(struckAt + 6, mine: false);
        arcs.Update(r.Units, r.Casts, r.Marks);
        Assert.That(Lines(arcs).Select(l => l.Strike), Is.All.EqualTo(0.5f).Within(0.1f));
    }

    [Test]
    public void The_dead_hold_no_line_and_the_other_side_s_rods_are_no_end_of_his()
    {
        var r = new Rig("claimant.emeric");
        var arcs = new ArcScene(Content, Wire);
        Rod(r, 3f);
        Rod(r, 5f, by: r.Foe);
        r.Tick(3);
        r.Draw(r.World.Tick);
        arcs.Update(r.Units, r.Casts, r.Marks);
        Assert.That(Lines(arcs), Is.EqualTo(new[] { (0f, 3f, 0f) }).Within(0.05f));
        foreach (IEffect effect in Content.Abilities.Get("emeric.thunderhead").Effects.OfType<global::HollowCrown.Sim.Summons.SummonEffect>()) effect.Apply(new EffectContext(r.World, r.Foe, 1, Rig.Home + new Vec2(8f, 0f), null));
        float health = r.Foe.Health;
        r.Cast(1);
        while (r.Foe.Health == health) r.Tick();
        float struckAt = r.World.Tick;
        r.Tick(12);
        r.Draw(struckAt + 6);
        arcs.Update(r.Units, r.Casts, r.Marks);
        SceneArc[] all = Enumerable.Range(0, arcs.Count).Select(i => arcs[i]).ToArray();
        Assert.That((all.Count(a => a.Team == TeamId.Team1), all.Count(a => a.Team == TeamId.Team2)), Is.EqualTo((1, 3)));
        Assert.That(all.All(a => a.Strike > 0f == (a.Team == TeamId.Team1)), Is.True, "his lightning lights up his lines, not theirs");
        r.World.Combat.Deal(null, r.Me, DamageType.True, 1e6f);
        r.Tick(3);
        r.Draw(r.World.Tick);
        arcs.Update(r.Units, r.Casts, r.Marks);
        Assert.That(Enumerable.Range(0, arcs.Count).Count(i => arcs[i].Team == TeamId.Team1), Is.Zero);
    }

    [Test]
    public void A_thread_is_drawn_once_between_the_two_it_ties_and_strikes_nobody()
    {
        var r = new Rig("claimant.isolde");
        var arcs = new ArcScene(Content, Wire);
        foreach (IEffect effect in Content.Abilities.Get("isolde.thread").Effects) effect.Apply(new EffectContext(r.World, r.Me, 1, r.Foe.Position, r.Foe));
        r.Tick(3);
        foreach (bool mine in new[] { true, false })
        {
            r.Draw(r.World.Tick, mine);
            arcs.Update(r.Units, r.Casts, r.Marks);
            Assert.That(Lines(arcs).Select(l => (Math.Min(l.From, l.To), Math.Max(l.From, l.To), l.Strike)), Is.EqualTo(new[] { (1.6f, 4f, 0f) }).Within(0.05f));
            Assert.That((arcs[0].Team, arcs[0].Width, arcs[0].IsThread), Is.EqualTo((TeamId.Team2, ArcScene.ThreadWidth, true)));
        }
        r.World.Combat.Deal(null, r.Far, DamageType.True, 1e6f);
        r.Tick(3);
        r.Draw(r.World.Tick);
        arcs.Update(r.Units, r.Casts, r.Marks);
        Assert.That(arcs.Count, Is.Zero);
    }

    /// <summary>Godwin's chain and the thread between a doll and the one it is made after are drawn like Isolde's.</summary>
    [TestCase("claimant.godwin", "godwin.shackle")]
    [TestCase("claimant.griselda", "griselda.likeness")]
    public void So_is_a_chain_and_a_doll_s_thread(string who, string ability)
    {
        var r = new Rig(who);
        var arcs = new ArcScene(Content, Wire);
        foreach (IEffect effect in Content.Abilities.Get(ability).Effects) effect.Apply(new EffectContext(r.World, r.Me, 1, r.Foe.Position, r.Foe));
        r.Tick(3);
        r.Draw(r.World.Tick, false);
        arcs.Update(r.Units, r.Casts, r.Marks);
        Assert.That((arcs.Count, arcs[0].IsThread, arcs[0].Strike), Is.EqualTo((1, true, 0f)));
    }

    [Test]
    public void The_loom_s_ring_has_a_thread_for_each_side_of_it()
    {
        var r = new Rig("claimant.isolde");
        var arcs = new ArcScene(Content, Wire);
        Unit third = ClaimantSetup.Spawn(r.World, Content.Claimants.Get("claimant.wat"), TeamId.Team2, Rig.Home + new Vec2(3f, 2f));
        third.RestoreFullHealth();
        r.Tick(3);
        var tie = (TieEffect)((SpawnAreaEffect)Content.Abilities.Get("isolde.the_loom").Effects[0]).OnPulse[1];
        tie.Apply(new EffectContext(r.World, r.Me, 1, Rig.Home + new Vec2(3f, 0f), null));
        r.Tick(3);
        r.Draw(r.World.Tick);
        arcs.Update(r.Units, r.Casts, r.Marks);
        Assert.That((arcs.Count, Enumerable.Range(0, 3).All(i => arcs[i].IsThread)), Is.EqualTo((3, true)));
    }

    // ---------------------------------------------------------------- every one

    private static IEnumerable<ClaimantDefinition> Everybody() => Enumerable.Range(0, Content.Claimants.Count).Select(i => Content.Claimants[i]);
    private static IEnumerable<string> Every() => Everybody().SelectMany(c => c.Abilities.Concat(c.Pairs).Select(a => a.Id));

    /// <summary>
    /// Whatever is cast, both sides are shown it landing, in its own colour, where it lands and as wide as it hits.
    /// </summary>
    [TestCaseSource(nameof(Every))]
    public void Every_ability_there_is_is_seen_to_go_off(string ability)
    {
        ClaimantDefinition who = Everybody().Single(c => c.Abilities.Concat(c.Pairs).Any(x => x.Id == ability));
        int slot = Enumerable.Range(0, who.KitCount).First(k => who.Kit(k).Id == ability);
        AbilityDefinition a = who.Kit(slot);
        if (slot >= who.Abilities.Length) slot += AbilitySlots.FirstPair - who.Abilities.Length;
        var rig = new Rig(who.Id);
        Unit caster = rig.Me.BodyAt(a.Body)!;
        if (a.Body > 0) caster.Position = Rig.Home + new Vec2(0f, 1.2f); // set down in the middle of the map without it
        Vec2 home = caster.Position;
        if (ability == "wilmot.up_again") foreach (IEffect dig in Content.Abilities.Get("wilmot.dig").Effects) dig.Apply(new EffectContext(rig.World, rig.Me, 1, Rig.Home + new Vec2(3f, 1f), null));
        if (a.Need is TradeEffect) foreach (IEffect paint in Content.Abilities.Get("sidony.self_portrait").Effects) paint.Apply(new EffectContext(rig.World, rig.Me, 1, Rig.Home, null));
        if (a.Need is TradeEffect) home = caster.Position;
        if (a.Targeting.Type == TargetingType.Unit)
            rig.Cast(slot, ability == "kesh.turncloak" ? rig.Levy : a.Targeting.Filter == TargetFilter.Ally || a.Targeting.Filter == TargetFilter.Companion ? rig.Mate : rig.Foe);
        else rig.Cast(slot, ground: Rig.Home + new Vec2(3f, 1f));
        rig.Tick();
        long began = rig.World.Tick, windup = SimInfo.SecondsToTicks(a.CastTime);
        rig.Tick((int)windup + 4);
        foreach (bool mine in new[] { true, false })
        {
            Snapshot s = rig.Newest(mine);
            if (a.Secret && !mine)
            {
                Assert.That(s.CastCount, Is.Zero, "nobody else hears of it");
                continue;
            }
            CastView v = Enumerable.Range(0, s.CastCount).Select(i => s.Cast(i)).Single();
            Assert.That((v.Tick, v.Windup, v.Team, Wire.Ability(v.Ability), v.Rank, v.Source), Is.EqualTo(((uint)began, (int)windup, TeamId.Team1, ability, 1, caster.Id)));
            Assert.That(Vec2.Distance(v.At, a.Targeting.Type switch
            {
                TargetingType.Point => Rig.Home + new Vec2(3f, 1f),
                TargetingType.Unit => ability == "kesh.turncloak" ? rig.Levy.Position : a.Targeting.Filter == TargetFilter.Ally || a.Targeting.Filter == TargetFilter.Companion ? rig.Mate.Position : Rig.Home + new Vec2(1.6f, 0f),
                _ => home,
            }), Is.LessThan(0.02f), "told where it lands");
            rig.Draw(began + windup + 1.5, mine);
            Assert.That(rig.Casts.Count, Is.EqualTo(1));
            SceneCast c = rig.Casts[0];
            Assert.That((Looks[c.Ability].Ability, c.Team, c.Rank, c.Windup), Is.EqualTo((ability, TeamId.Team1, 1, 1f)));
            Assert.That(c.Age, Is.EqualTo(0.05f).Within(0.001f));
            Assert.That(Looks[c.Ability].Colour, Is.Not.EqualTo(EffectLooks.NoColour), "a colour somebody chose");

            AimPicture aimed = AimPicture.At(a, 1, home, 0.5f, Rig.Home + new Vec2(3f, 1f));
            bool circle = aimed.Radius > 0f && a.Targeting.Type != TargetingType.Unit;
            Assert.That(c.OnBody, Is.EqualTo(!circle));
            Assert.That(c.Radius, circle ? Is.EqualTo(aimed.Radius) : Is.InRange(0.3f, 1f), "as wide as the aim said it would be");
            Vec2 there = a.Targeting.Type switch
            {
                TargetingType.Point when ability != "wilmot.up_again" => Rig.Home + new Vec2(3f, 1f),
                TargetingType.Unit => rig.Units[rig.Units.Find(v.Target)].Position,
                _ => circle ? home : rig.Units[rig.Units.Find(caster.Id)].Position,
            };
            Assert.That(Vec2.Distance(c.Centre, there), Is.LessThan(0.02f));
        }
    }

    [Test]
    public void Each_Claimant_has_four_of_its_own_and_who_makes_more_of_two_keys_seven() =>
        Assert.That(Every().Distinct().Count(), Is.EqualTo(4 * Content.Claimants.Count + 3 * Everybody().Count(c => c.HasPairs)));

    // ---------------------------------------------------------------- the warning

    [Test]
    public void An_edict_warns_whoever_stands_there_before_it_falls()
    {
        var rig = new Rig("claimant.quill");
        Vec2 at = rig.Far.Position;
        rig.Cast(3, ground: at);
        rig.Tick();
        uint began = (uint)rig.World.Tick;
        rig.Draw(began, mine: false);
        Assert.That((rig.Casts.Count, rig.Casts[0].Windup, rig.Casts[0].Radius, rig.Casts[0].OnBody), Is.EqualTo((1, 0f, 3.5f, false)));
        rig.Tick(30);
        rig.Draw(began - 0.5, mine: false);
        Assert.That(rig.Casts.Count, Is.Zero, "not before it begins at the moment drawn");
        rig.Draw(began + 4.5, mine: false);
        Assert.That(rig.Casts[0].Windup, Is.EqualTo(0.25f).Within(0.001f));
        Assert.That(rig.Casts[0].Age, Is.EqualTo(-0.45f).Within(0.001f));
        Assert.That(Vec2.Distance(rig.Casts[0].Centre, at), Is.LessThan(0.01f));
        rig.Draw(began + 18, mine: false);
        Assert.That((rig.Casts[0].Windup, rig.Casts[0].Age), Is.EqualTo((1f, 0f)));
        Assert.That(rig.Newest().Tick, Is.EqualTo(began + 30));
        rig.Draw(began + 29.9, mine: false);
        Assert.That(rig.Casts.Count, Is.EqualTo(1));
        rig.Tick(4);
        rig.Draw(began + 30.1, mine: false);
        Assert.That(rig.Casts.Count, Is.Zero, $"{CastScene.BurstSeconds} s");
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = rig.Casts[0]; });
        rig.Casts.Update(new SnapshotInterpolator(), rig.Units, null);
        Assert.Throws<ArgumentNullException>(() => rig.Casts.Update(null!, rig.Units, null));
        Assert.Throws<ArgumentNullException>(() => rig.Casts.Update(rig.Now, null!, null));
        Assert.Throws<ArgumentNullException>(() => new CastScene(null!));
    }

    /// <summary>Hob turns his wheel on the way: the warning goes with him, and what was struck stays where it was.</summary>
    [Test]
    public void A_circle_round_one_who_walks_goes_with_him_until_it_falls()
    {
        var rig = new Rig("claimant.hob");
        rig.World.Commands.Enqueue(Command.Move(rig.Me.Id, Rig.Home + new Vec2(-1f, -8f)));
        rig.Tick(3);
        rig.Cast(2);
        rig.Tick();
        uint began = (uint)rig.World.Tick;
        Vec2 from = rig.Me.Position;
        rig.Tick(5);
        rig.Draw(began + 5, mine: false);
        SceneCast c = rig.Casts[0];
        Assert.That((c.OnBody, c.Age < 0f), Is.EqualTo((false, true)));
        Assert.That(Vec2.Distance(c.Centre, rig.Me.Position), Is.LessThan(0.02f));
        Assert.That(Vec2.Distance(c.Centre, from), Is.GreaterThan(0.2f));
        while (rig.Me.Casting.IsActive) rig.Tick();
        Vec2 fell = rig.World.Casts[rig.World.Casts.Count - 1].At;
        rig.Tick(6);
        rig.Draw(rig.World.Tick, mine: false);
        Assert.That(rig.Casts[0].Age, Is.GreaterThan(0f));
        Assert.That(Vec2.Distance(rig.Casts[0].Centre, fell), Is.LessThan(0.02f));
        Assert.That(Vec2.Distance(rig.Me.Position, fell), Is.GreaterThan(0.4f));
    }

    /// <summary>The snapshots after a burst tell of it for longer than it is drawn, even with the moment drawn a third of a second behind.</summary>
    [Test]
    public void A_burst_is_told_as_long_as_it_is_drawn() =>
        Assert.That(Snapshot.CastTicks * SimInfo.SecondsPerTick - CastScene.BurstSeconds, Is.GreaterThan(0.25));

    [Test]
    public void An_execution_follows_its_victim_and_one_called_off_is_gone()
    {
        var rig = new Rig("claimant.mordaunt");
        rig.Cast(3, rig.Foe);
        rig.Tick(3);
        rig.Foe.Position += new Vec2(0.5f, 0.5f);
        rig.Tick();
        rig.Draw(rig.World.Tick);
        Assert.That(rig.Casts.Count, Is.EqualTo(1));
        Assert.That(Vec2.Distance(rig.Casts[0].Centre, rig.Foe.Position), Is.LessThan(0.01f));
        Assert.That((rig.Casts[0].Radius, rig.Casts[0].Age), Is.EqualTo((rig.Foe.Radius, -9f / 30f)).Using<(float, float)>((x, y) => Math.Abs(x.Item1 - y.Item1) + Math.Abs(x.Item2 - y.Item2) < 0.001f ? 0 : 1));

        rig.Me.ApplyStatus(StatusKind.Stun, rig.World.NewModifierSource(), rig.Foe.Id, rig.World.Tick, 10);
        rig.Tick();
        rig.Draw(rig.World.Tick);
        Assert.That((rig.Casts.Count, rig.Newest().CastCount, rig.Newest(false).CastCount), Is.EqualTo((0, 0, 0)));
        for (int i = 0; i < 20; i++)
        {
            rig.Tick();
            Assert.That(rig.Newest().CastCount, Is.Zero, "nor as if it had gone off");
        }

        rig.Cast(3, rig.Foe);
        rig.Tick(5);
        rig.Foe.Position += new Vec2(0.4f, 0f);
        rig.Tick(8);
        CastView v = rig.Newest().Cast(0);
        Assert.That(v.Tick + v.Windup, Is.EqualTo(rig.Newest().Tick), "the tick it falls");
        Assert.That(Vec2.Distance(v.At, rig.Foe.Position), Is.LessThan(0.01f), "where the victim stands then");
    }

    [Test]
    public void One_called_off_does_not_come_back_with_the_next_nor_one_casters_with_anothers()
    {
        var rig = new Rig("claimant.quill");
        rig.Cast(3, ground: rig.Far.Position);
        rig.Tick(15);
        rig.World.Commands.Enqueue(Command.Stop(rig.Me.Id));
        rig.Tick();
        Assert.That(rig.Newest().CastCount, Is.Zero);
        rig.Cast(3, ground: rig.Foe.Position);
        rig.Tick();
        uint again = (uint)rig.World.Tick;
        for (int i = 0; i < 17; i++)
        {
            Assert.That((rig.Newest().CastCount, rig.Newest().Cast(0).Tick), Is.EqualTo((1, again)));
            rig.Tick();
        }
        rig.Tick(40);

        // Brakka's collapse goes off while Quill still writes; then Quill is stopped.
        rig.Cast(3, ground: rig.Far.Position);
        rig.Cast(3, ground: rig.Foe.Position, by: rig.Far);
        rig.Tick(5);
        Assert.That(rig.Newest().CastCount, Is.EqualTo(2));
        rig.Tick(7);
        rig.World.Commands.Enqueue(Command.Stop(rig.Me.Id));
        rig.Tick();
        Assert.That((rig.Newest().CastCount, rig.Newest().Cast(0).Team), Is.EqualTo((1, TeamId.Team2)));
    }

    [Test]
    public void The_dead_cast_nothing()
    {
        var rig = new Rig("claimant.quill");
        rig.Cast(3, ground: rig.Far.Position);
        rig.Tick(3);
        Assert.That(rig.Newest().CastCount, Is.EqualTo(1));
        rig.World.Combat.Deal(rig.Foe, rig.Me, DamageType.True, 1e6f);
        for (int i = 0; i < 25; i++)
        {
            rig.Tick();
            Assert.That(rig.Newest().CastCount + rig.Newest(false).CastCount, Is.Zero);
        }
    }

    // ---------------------------------------------------------------- who is told

    /// <summary>From the dark: the ground one sees and one's own people, but not what else goes on there.</summary>
    [Test]
    public void Through_fog_only_what_lands_in_sight_or_on_ones_own_is_told()
    {
        var rig = new Rig("claimant.quill", fog: true);
        foreach (Unit u in rig.World.Units) u.SightRange = 4f;
        rig.Far.Position = Rig.Home + new Vec2(9f, 0f); // sees the ground there, not Quill
        rig.Foe.Position = Rig.Home + new Vec2(60f, 0f);
        rig.Tick(6);
        Assert.That((rig.World.CanSee(TeamId.Team2, rig.Me), rig.World.CanSee(TeamId.Team1, rig.Far)), Is.EqualTo((false, false)));
        rig.Cast(3, ground: Rig.Home + new Vec2(8f, 0f));
        rig.Tick();
        Snapshot theirs = rig.Newest(false);
        Assert.That((theirs.CastCount, theirs.Cast(0).Source, theirs.Cast(0).At), Is.EqualTo((1, UnitId.None, Quantize.Point(Rig.Home + new Vec2(8f, 0f)))), "the edict, not who writes it");
        rig.Draw(rig.World.Tick, mine: false);
        Assert.That((rig.Casts.Count, rig.Casts[0].Radius), Is.EqualTo((1, 3.5f)));
        rig.Tick(60);

        rig.Cast(3, ground: Rig.Home + new Vec2(0f, 7f)); // in the dark
        rig.Tick();
        Assert.That((rig.Newest().CastCount, rig.Newest(false).CastCount), Is.EqualTo((1, 0)));
        rig.Tick(60);
        rig.Cast(2, ground: Rig.Home + new Vec2(8f, 0f)); // in a direction: it is seen at the caster, who is not
        rig.Tick();
        Assert.That((rig.Newest().CastCount, rig.Newest(false).CastCount), Is.EqualTo((1, 0)));
        rig.Tick(60);

        // Wren's rebuke from the dark on one of theirs, and her blessing on a mate.
        rig.Mate.Position = Rig.Home + new Vec2(4.6f, 0f);
        rig.Mate.SightRange = 6f;
        rig.Tick(6);
        Assert.That((rig.World.CanSee(TeamId.Team2, rig.Mate), rig.World.CanSee(TeamId.Team1, rig.Far)), Is.EqualTo((false, true)));
        rig.Cast(0, rig.Far, by: rig.Mate);
        rig.Tick();
        theirs = rig.Newest(false);
        Assert.That((theirs.CastCount, theirs.Cast(0).Source, theirs.Cast(0).Target), Is.EqualTo((1, UnitId.None, rig.Far.Id)));
        rig.Tick(60);
        rig.Cast(2, rig.Me, by: rig.Mate);
        rig.Tick();
        Assert.That((rig.Newest().CastCount, rig.Newest(false).CastCount), Is.EqualTo((1, 0)));
        rig.Far.SightRange = 5f;
        rig.Tick(6);
        Assert.That((rig.World.CanSee(TeamId.Team2, rig.Mate), rig.World.CanSee(TeamId.Team2, rig.Me)), Is.EqualTo((true, false)));
        Assert.That(rig.Newest(false).CastCount, Is.Zero, "she is seen, but not whom she blesses");
        rig.Far.SightRange = 20f;
        rig.Tick(6);
        Assert.That(rig.World.CanSee(TeamId.Team2, rig.Mate) && rig.World.CanSee(TeamId.Team2, rig.Me), Is.True);
        Assert.That(rig.Newest(false).CastCount, Is.EqualTo(1), "both in sight");
    }

    [Test]
    public void Kesh_in_a_Levy_is_not_given_away()
    {
        var rig = new Rig("claimant.kesh", fog: true);
        rig.Tick(6);
        Assert.That(rig.World.CanSee(TeamId.Team2, rig.Me), Is.True);
        rig.Cast(2, rig.Levy);
        rig.Tick();
        Assert.That((rig.Me.Hidden.IsActive, rig.Newest().CastCount), Is.EqualTo((true, 1)));
        for (int i = 0; i < 25; i++)
        {
            Assert.That(rig.Newest(false).CastCount, Is.Zero);
            rig.Tick();
        }
    }

    // ---------------------------------------------------------------- the wire

    private static int Bytes(Action<BitWriter> write)
    {
        var w = new BitWriter(Buffer);
        write(w);
        Assert.That(w.Overflowed, Is.False);
        return w.ByteCount;
    }

    /// <summary>Three minutes of a 5v5: every snapshot whole and as a change from one up to 30 ticks back arrives as it was.</summary>
    [Test]
    public void In_a_real_match_casts_arrive_whole_and_as_changes()
    {
        var live = new LiveMatch(4);
        live.To(11 * 1800);
        var random = new Random(9);
        var kept = new List<Snapshot>();
        int told = 0, most = 0, winding = 0, unseen = 0;
        for (int t = 0; t < 3 * 1800; t++)
        {
            live.Step();
            if (random.Next(3) > 0) continue;
            var s = new Snapshot();
            s.Capture(live.World, TeamId.Team1, Wire);
            var back = new Snapshot();
            int bytes = Bytes(w => s.Write(w));
            Assert.That(back.TryRead(new BitReader(Buffer, bytes), Wire) && back.ContentEquals(s), Is.True, $"tick {s.Tick} in full");
            if (kept.Count > 0)
            {
                Snapshot baseline = kept[Math.Max(0, kept.Count - 1 - random.Next(10))];
                bytes = Bytes(w => s.WriteDelta(w, baseline));
                Assert.That(back.TryReadDelta(new BitReader(Buffer, bytes), baseline, Wire) && back.ContentEquals(s), Is.True, $"tick {s.Tick} from {baseline.Tick}");
            }
            for (int i = 0; i < s.CastCount; i++)
            {
                told++;
                if (s.Cast(i).Tick + s.Cast(i).Windup > s.Tick) winding++;
                if (s.Cast(i).Source.IsNone) unseen++;
            }
            most = Math.Max(most, s.CastCount);
            kept.Add(s);
        }
        TestContext.Progress.WriteLine($"CASTS told {told} times, {most} at once, {winding} winding up, {unseen} by someone unseen");
        Assert.That(told, Is.GreaterThan(500));
        Assert.That(winding, Is.GreaterThan(0));
    }

    [Test]
    public void One_told_already_is_not_sent_again_and_one_called_off_is_taken_back()
    {
        var rig = new Rig("claimant.quill");
        Snapshot Seen() { var s = new Snapshot(); s.Capture(rig.World, TeamId.Team1, Wire); return s; }
        Snapshot q0 = Seen();
        rig.Tick();
        Snapshot q1 = Seen();
        int nothing = Bytes(w => q1.WriteDelta(w, q0));
        rig.Cast(3, ground: rig.Far.Position);
        rig.Tick(2);
        Snapshot a = Seen();
        rig.Tick();
        Snapshot b = Seen();
        Assert.That((a.CastCount, b.CastCount), Is.EqualTo((1, 1)));
        Assert.That(Bytes(w => b.WriteDelta(w, a)), Is.EqualTo(nothing));
        rig.World.Commands.Enqueue(Command.Stop(rig.Me.Id));
        rig.Tick();
        Snapshot c = Seen();
        Assert.That(c.CastCount, Is.Zero);
        int bytes = Bytes(w => c.WriteDelta(w, b));
        var back = new Snapshot();
        Assert.That(back.TryReadDelta(new BitReader(Buffer, bytes), b, Wire) && back.ContentEquals(c), Is.True);
        Assert.That(b.ContentEquals(c), Is.False);
    }

    [Test]
    public void Every_part_of_a_cast_counts_when_two_views_are_compared()
    {
        // Read from forged messages alike but for one thing.
        Snapshot One(uint age = 3, uint windup = 10, int team = 1, uint ability = 5, int rank = 1, bool source = false, bool target = false, float x = 10f)
        {
            var s = new Snapshot();
            Assert.That(Forge(s, 100, w => Cast(w, age, windup, team, ability, rank, source, target, x)), Is.True);
            return s;
        }
        Snapshot was = One();
        Assert.That(was.ContentEquals(One()), Is.True);
        foreach (Snapshot other in new[] { One(age: 4), One(windup: 11), One(team: 2), One(ability: 6), One(rank: 2), One(source: true), One(target: true), One(x: 10.01f) })
            Assert.That(was.ContentEquals(other), Is.False);
    }

    [Test]
    public void Forged_casts_are_refused()
    {
        bool One(uint tick, uint age, uint windup, uint ability = 5) => Forge(new Snapshot(), tick, w => Cast(w, age, windup, ability: ability));
        Assert.That(One(100, 0, 0), Is.True);
        Assert.That(One(100, Snapshot.CastTicks + 9, 10), Is.True);
        Assert.That(One(100, Snapshot.CastTicks + 10, 10), Is.False, "long over");
        Assert.That(One(5, 5, 0), Is.True);
        Assert.That(One(5, 6, 0), Is.False, "before the match");
        Assert.That(One(100, 3, Snapshot.MaxActWindup), Is.True);
        Assert.That(One(100, 3, Snapshot.MaxActWindup + 1), Is.False, "a wind-up longer than any");
        Assert.That(One(100, 3, 0, 0), Is.False, "an attack is no cast");
        Assert.That(One(100, 3, 0, (uint)Wire.AbilityCount - 1), Is.True);
        Assert.That(One(100, 3, 0, (uint)Wire.AbilityCount), Is.False, "an ability we do not have");
        Assert.That(Forge(new Snapshot(), 100, w => Cast(w, 4, 0), w => Cast(w, 4, 0), w => Cast(w, 2, 0)), Is.True);
        Assert.That(Forge(new Snapshot(), 100, w => Cast(w, 4, 0), w => Cast(w, 5, 0)), Is.False, "out of order");
        Assert.That(Forge(new Snapshot(), 100, Enumerable.Repeat<Action<BitWriter>>(w => Cast(w, 4, 0), Snapshot.MaxCasts).ToArray()), Is.True);
        Assert.That(Forge(new Snapshot(), 100, Enumerable.Repeat<Action<BitWriter>>(w => Cast(w, 4, 0), Snapshot.MaxCasts + 1).ToArray()), Is.False, "more than there can be");

        var rig = new Rig("claimant.quill");
        rig.Cast(3, ground: rig.Far.Position);
        rig.Tick();
        var s = new Snapshot();
        s.Capture(rig.World, TeamId.Team1, Wire);
        Assert.That(s.CastCount, Is.EqualTo(1));
        Assert.That(Forge(s, 100, w => Cast(w, 99, 0)), Is.False);
        Assert.That(s.CastCount, Is.Zero, "a refused message leaves nothing of the one before it");
    }

    private static void Cast(BitWriter w, uint age, uint windup, int team = 1, uint ability = 5, int rank = 1, bool source = false, bool target = false, float x = 10f)
    {
        w.WriteVarBits(age, 4);
        w.WriteVarBits(windup, 4);
        w.WriteRanged(team, 0, 2);
        w.WriteVarUInt(ability);
        w.WriteRanged(rank, 0, Snapshot.MaxAbilityRank);
        foreach (bool someone in new[] { source, target })
        {
            w.WriteBool(someone);
            if (!someone) continue;
            w.WriteRanged(1, 0, Snapshot.MaxUnits - 1);
            w.WriteVarUInt(1);
        }
        foreach (float c in new[] { x, 10f }) w.WriteQuantized(c, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
    }

    private static bool Forge(Snapshot into, uint tick, params Action<BitWriter>[] casts)
    {
        var w = new BitWriter(Buffer);
        w.WriteBits((uint)MessageType.Snapshot, 8);
        w.WriteVarUInt(tick);
        w.WriteBits(0, 16);
        w.WriteRanged(1, 1, 2);
        w.WriteRanged(0, 0, 3);
        w.WriteRanged(0, 0, 2);
        w.WriteBool(true);
        w.WriteBool(false);
        SnapshotNewsTests.WriteNoNews(w);
        w.WriteRanged(0, 0, Snapshot.MaxLanterns);
        w.WriteRanged(0, 0, Snapshot.MaxWalls);
        w.WriteVarBits(0, 4); // no marks
        w.WriteVarBits(0, 4); // no strikes
        w.WriteVarBits((uint)casts.Length, 4);
        foreach (Action<BitWriter> cast in casts) cast(w);
        w.WriteRanged(0, 0, Snapshot.MaxUnits);
        w.WriteRanged(0, 0, Snapshot.MaxProjectiles);
        w.WriteRanged(0, 0, Snapshot.MaxAreas);
        w.WriteRanged(0, 0, Snapshot.MaxClaimants);
        return into.TryRead(new BitReader(Buffer, w.ByteCount), Wire);
    }

    // ---------------------------------------------------------------- the log

    [Test]
    public void The_log_never_grows_and_nothing_allocates()
    {
        var rig = new Rig("claimant.quill");
        rig.Me.Stats.SetBase(StatId.AbilityHaste, 1e6f);
        rig.Me.Stats.SetBase(StatId.MaxResource, 1e6f);
        rig.Me.RestoreFullResource();
        long first = 0;
        for (int i = 0; i < CastLog.Capacity + 10; i++)
        {
            rig.Cast(0, ground: Rig.Home + new Vec2(2f, 0f));
            rig.Tick();
            if (i == 10) first = rig.World.Tick;
        }
        CastLog log = rig.World.Casts;
        Assert.That((log.Count, log[0].BeganAtTick, log[log.Count - 1].BeganAtTick), Is.EqualTo((CastLog.Capacity, first, rig.World.Tick)));
        Assert.That(Enumerable.Range(0, log.Count).All(i => log[i].WentOff), Is.True);
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = log[log.Count]; });

        Snapshot newest = rig.Newest();
        Assert.That(newest.CastCount, Is.EqualTo(Snapshot.CastTicks), "one a tick");
        var s = new Snapshot();
        var w = new BitWriter(Buffer);
        rig.Draw(rig.World.Tick - 3);
        void Once()
        {
            s.Capture(rig.World, TeamId.Team1, Wire);
            w.Reset();
            s.Write(w);
            rig.Casts.Update(rig.Now, rig.Units, newest);
        }
        for (int i = 0; i < 30; i++) Once();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 30; i++) Once();
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        Assert.That(rig.Casts.Count, Is.GreaterThan(5));
    }

    [Test]
    public void More_than_fit_are_the_latest()
    {
        var rig = new Rig("claimant.quill");
        for (int i = 0; i < 40; i++)
        {
            Unit u = ClaimantSetup.Spawn(rig.World, Content.Claimants.Get("claimant.quill"), TeamId.Team1, Rig.Home + new Vec2(i * 0.5f - 10f, 5f));
            u.Abilities.Learn(0);
            u.Abilities.Learn(1);
            u.Stats.SetBase(StatId.MaxResource, 5000);
            u.RestoreFullResource();
        }
        foreach (int slot in new[] { 0, 1 })
        {
            foreach (Unit u in rig.World.Units)
                if (u.Archetype == "claimant.quill" && u != rig.Me) rig.Cast(slot, ground: u.Position + new Vec2(1f, 0f), by: u);
            rig.Tick();
        }
        Snapshot s = rig.Newest();
        Assert.That(s.CastCount, Is.EqualTo(Snapshot.MaxCasts));
        Assert.That((s.Cast(0).Tick, s.Cast(s.CastCount - 1).Tick), Is.EqualTo((s.Tick - 1, s.Tick)));
        Assert.That(Enumerable.Range(0, s.CastCount).Count(i => s.Cast(i).Tick == s.Tick), Is.EqualTo(40), "all of the last tick's");
    }
}
