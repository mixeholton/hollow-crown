using System;
using System.Linq;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M7: missiles in the air and circles on the ground, drawn where the server has them.</summary>
public class FieldSceneTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);

    /// <summary>An archer, somebody to shoot at, and a client's snapshots of it.</summary>
    private sealed class Rig
    {
        public readonly World World;
        public readonly Match Match;
        public readonly Unit Archer, Target;
        public readonly SnapshotHistory History = new SnapshotHistory();
        public readonly UnitScene Units = new UnitScene(new UnitLooks(Content, Wire));
        public readonly FieldScene Field = new FieldScene(new EffectLooks(Content, Wire));
        private readonly SnapshotInterpolator _now = new SnapshotInterpolator(), _drawn = new SnapshotInterpolator();

        public Rig(int missiles = 64)
        {
            World = new World(16, seed: 1, projectileCapacity: missiles);
            Match = new Match(World, new ISimSystem[] { new ProjectileSystem(), new AreaSystem() });
            Archer = Spawn(TeamId.Team1, new Vec2(10, 10));
            Target = Spawn(TeamId.Team2, new Vec2(16, 10));
            Tick();
        }

        public Unit Spawn(TeamId team, Vec2 at)
        {
            Unit u = World.Units.Spawn(team, at, 0.5f);
            u.Stats.SetBase(StatId.MaxHealth, 1000);
            u.RestoreFullHealth();
            return u;
        }

        public void Tick(bool heard = true)
        {
            Match.Step();
            if (heard) History.Capture(World, TeamId.Team1, Wire);
        }

        /// <summary>The frame at <paramref name="at"/>, its units drawn where they are at <paramref name="unitsAt"/>.</summary>
        public void Draw(double at, double? unitsAt = null)
        {
            uint latest = (uint)World.Tick;
            Assert.That(_now.Update(History, latest, at), Is.True);
            Assert.That(_drawn.Update(History, latest, unitsAt ?? at), Is.True);
            Units.Update(_drawn);
            Field.Update(_now, Units, History.TryGet(latest, out Snapshot newest) ? newest : null);
        }

        public void Bolt(Vec2 way, int rank = 1) => Assert.That(World.Projectiles.SpawnLine(Archer, way, 24, 9, 0.7f, 1, Affects.Enemies, rank,
            Array.Empty<IEffect>(), "vesper.wick_bolt"), Is.True);
        public void Arrow(Unit from, Unit at, float speed = 14) => Assert.That(World.Projectiles.SpawnHoming(from, at, speed, DamageType.Physical, 1), Is.True);
    }

    private static void Near(Vec2 actual, Vec2 expected, float within = 0.02f, string? because = null) =>
        Assert.That(Vec2.Distance(actual, expected), Is.LessThan(within), $"{because} {actual}, not {expected}");

    // ---------------------------------------------------------------- a real match

    /// <summary>
    /// Two minutes of a 5v5, one snapshot in ten lost: at two moments between every two snapshots every missile the team is
    /// shown is on the line between its two places, and one that has ended flies its last tick on; none is taken for
    /// another.
    /// </summary>
    [Test]
    public void In_a_real_match_every_missile_flies_from_place_to_place_and_ends_in_its_target()
    {
        var live = new LiveMatch(4);
        live.To(4 * 1800);
        World world = live.World;
        var history = new SnapshotHistory();
        var now = new SnapshotInterpolator();
        var units = new UnitScene(new UnitLooks(Content, Wire));
        var field = new FieldScene(new EffectLooks(Content, Wire));
        var births = new int[Snapshot.MaxProjectiles];
        int born = 0;
        var truth = new Dictionary<uint, Dictionary<int, int>>(); // by tick, by slot: which missile
        var random = new Random(3);
        uint before = 0;
        int flew = 0, landed = 0, lines = 0, areas = 0, held = 0;
        for (int t = 0; t < 2 * 1800; t++)
        {
            live.Step();
            uint tick = (uint)world.Tick;
            var alive = new Dictionary<int, int>();
            foreach (Projectile p in world.Projectiles)
            {
                // The pool hands its slots out in turn, so none goes to another missile within a tick.
                if (t == 0 || !truth[tick - 1].ContainsKey(p.Slot)) births[p.Slot] = ++born;
                alive[p.Slot] = births[p.Slot];
            }
            truth[tick] = alive;
            if (before != 0 && random.Next(10) == 0) continue;
            history.Capture(world, TeamId.Team1, Wire);
            if (before == 0)
            {
                before = tick;
                continue;
            }
            history.TryGet(before, out Snapshot from);
            history.TryGet(tick, out Snapshot to);
            uint gap = tick - before;
            foreach (float alpha in new[] { 0.4f, 0.999f })
            {
                Assert.That(now.Update(history, tick, before + alpha * gap), Is.True);
                units.Update(now);
                field.Update(now, units, null);
                Assert.That((field.ShotCount, field.AreaCount), Is.EqualTo((from.ProjectileCount, from.AreaCount + from.LanternCount)));
                for (int i = 0; i < from.ProjectileCount; i++)
                {
                    ProjectileView a = from.Projectile(i);
                    SceneShot s = field.Shot(i);
                    Assert.That((s.Kind, s.Team, s.Look.Ability), Is.EqualTo((a.Kind, a.Team, a.Ability == 0 ? "" : Wire.Ability(a.Ability))));
                    Assert.That(s.Way.Length, Is.EqualTo(1f).Within(1e-3f).Or.Zero);
                    if (a.Kind == ProjectileKind.Line) lines++;
                    int j = 0;
                    while (j < to.ProjectileCount && to.Projectile(j).Slot != a.Slot) j++;
                    bool there = j < to.ProjectileCount;
                    if (there && truth[before][a.Slot] == truth[tick][a.Slot])
                    {
                        Vec2 moved = to.Projectile(j).Position - a.Position;
                        Near(s.Position, a.Position + moved * alpha, 0.01f, $"tick {before}, slot {a.Slot}");
                        if (moved.Length > 0.1f) Near(s.Way, moved.Normalized, 0.03f, "it looks where it goes, its target seen or not");
                        flew++;
                        continue;
                    }
                    Assert.That(Vec2.Distance(s.Position, a.Position), Is.LessThan(1.55f), "a tick of flight at most");
                    if (a.Kind != ProjectileKind.Homing || a.Target.IsNone || gap != 1 || alpha < 0.9f) continue;
                    int k = units.Find(a.Target);
                    if (k < 0) continue;
                    float off = Vec2.Distance(s.Position, units[k].Position) - units[k].Radius;
                    if (off < 0.05f) landed++;
                    else held++; // its target died of something else first
                }
            }
            areas += from.AreaCount;
            before = tick;
        }
        TestContext.Progress.WriteLine($"FIELD {born} missiles; {flew} in flight, {landed} landed, {held} held, {lines} line shots, {areas} areas");
        Assert.That(flew, Is.GreaterThan(5000));
        Assert.That(landed, Is.GreaterThan(300));
        Assert.That(held, Is.LessThan(landed / 10));
        Assert.That(born, Is.GreaterThan(1000));
        Assert.That(lines, Is.GreaterThan(50));
        Assert.That(areas, Is.GreaterThan(50));
    }

    // ---------------------------------------------------------------- one missile

    [Test]
    public void A_bolt_flies_its_way_as_wide_as_it_hits_and_on_for_its_last_tick()
    {
        var rig = new Rig();
        rig.Target.Position = new Vec2(10, 14);
        var way = new Vec2(0.6f, 0.8f);
        rig.Bolt(way);
        for (int t = 0; t < 4; t++) rig.Tick();
        double tick = rig.World.Tick;
        rig.Draw(tick - 0.5);
        SceneShot s = rig.Field.Shot(0);
        Assert.That((rig.Field.ShotCount, s.Kind, s.Team, s.Look.Ability, s.Look.Colour), Is.EqualTo((1, ProjectileKind.Line, TeamId.Team1, "vesper.wick_bolt", 0xFFA63D)));
        Assert.That(s.Radius, Is.EqualTo(0.35f).Within(1e-5f));
        Near(s.Way, way, 0.02f); // one of 256 ways
        Near(s.Position, rig.Archer.Position + way * (24f / 30 * 2.5f), 0.03f);

        // 9 m at 0.8 a tick: gone on its 12th, 8.8 m from the bow on the snapshot before.
        while (rig.World.Projectiles.Count > 0) rig.Tick();
        tick = rig.World.Tick;
        rig.Draw(tick - 1);
        Vec2 last = rig.Field.Shot(0).Position;
        rig.Draw(tick - 0.25);
        Near(rig.Field.Shot(0).Position, last + way * (24f / 30 * 0.75f), 0.03f);
        rig.Draw(tick);
        Assert.That(rig.Field.ShotCount, Is.Zero);
    }

    [Test]
    public void An_arrow_ends_at_the_edge_of_its_target_and_knows_its_way_from_the_first()
    {
        var rig = new Rig();
        rig.Arrow(rig.Archer, rig.Target);
        rig.Tick();
        rig.Draw(rig.World.Tick);
        Assert.That(rig.Field.Shot(0).Look.Colour, Is.EqualTo(EffectLooks.AttackColour));
        Assert.That(rig.Field.Shot(0).Radius, Is.EqualTo(FieldScene.MissileRadius));
        Near(rig.Field.Shot(0).Way, new Vec2(1, 0), 0.01f, "before it has moved");
        while (rig.World.Projectiles.Count > 0) rig.Tick();
        double hit = rig.World.Tick;
        float edge = rig.Target.Position.X - 0.5f;
        rig.Draw(hit - 1);
        float before = rig.Field.Shot(0).Position.X;
        Assert.That(edge - before, Is.InRange(0.02f, 14f / 30), "not there yet");
        rig.Draw(hit - 0.5);
        Assert.That(rig.Field.Shot(0).Position.X, Is.EqualTo((before + edge) / 2).Within(0.02f));
        rig.Draw(hit - 0.001);
        Near(rig.Field.Shot(0).Position, new Vec2(edge, 10));
    }

    /// <summary>The one place it is drawn elsewhere than the server has it: at somebody drawn ahead of the snapshots.</summary>
    [Test]
    public void An_arrow_makes_for_where_its_target_is_drawn_over_the_last_metres()
    {
        var rig = new Rig();
        rig.Target.Position = new Vec2(20, 10);
        rig.Arrow(rig.Archer, rig.Target);
        while (rig.World.Projectiles.Count > 0 || rig.World.Tick < 3)
        {
            rig.Target.Position += new Vec2(0f, 0.11f); // walking across at 3.3 m/s
            rig.Tick();
        }
        double hit = rig.World.Tick;
        for (int t = 0; t < 4; t++)
        {
            rig.Target.Position += new Vec2(0f, 0.11f);
            rig.Tick();
        }
        float last = 0f;
        for (double at = 3; at < hit - 0.01; at += 0.25)
        {
            rig.Draw(at);
            Vec2 told = rig.Field.Shot(0).Position, target = rig.Units[1].Position;
            rig.Draw(at, at + 4);
            Vec2 drawn = rig.Field.Shot(0).Position;
            Assert.That(rig.Units[1].Position.Y - target.Y, Is.EqualTo(0.44f).Within(0.03f), "drawn 4 ticks ahead");
            float far = Vec2.Distance(told, target) - 0.5f, bent = drawn.Y - told.Y;
            Assert.That(drawn.X, Is.EqualTo(told.X).Within(0.01f));
            if (far >= FieldScene.BendMetres) Assert.That(bent, Is.EqualTo(0f).Within(1e-4f), "as the server has it, from afar");
            else Assert.That(bent, Is.EqualTo(0.44f * (1 - far / FieldScene.BendMetres)).Within(0.03f));
            Assert.That(bent, Is.GreaterThanOrEqualTo(last - 0.03f));
            last = bent;
        }
        Assert.That(last, Is.GreaterThan(0.38f), "and lands on it");
    }

    [Test]
    public void A_missile_with_no_newer_snapshot_stands_where_it_was_last_seen()
    {
        var rig = new Rig();
        rig.Bolt(new Vec2(1, 0));
        for (int t = 0; t < 3; t++) rig.Tick();
        rig.Draw(rig.World.Tick);
        Vec2 at = rig.Field.Shot(0).Position;
        rig.Draw(rig.World.Tick + 5);
        Assert.That(rig.Field.Shot(0).Position, Is.EqualTo(at));
    }

    /// <summary>One bolt runs out as another leaves the bow and gets its slot: the first does not fly back to the bow.</summary>
    [TestCase(true)]
    [TestCase(false)]
    public void A_slot_taken_over_is_another_missile(bool bolt)
    {
        var rig = new Rig(missiles: 1);
        if (bolt) rig.Bolt(new Vec2(1, 0));
        else rig.Arrow(rig.Archer, rig.Target);
        while (rig.World.Projectiles.Count > 0) rig.Tick(heard: rig.World.Tick < 6);
        if (bolt) rig.Bolt(new Vec2(1, 0));
        else rig.Arrow(rig.Archer, rig.Spawn(TeamId.Team2, new Vec2(13, 10)));
        rig.Tick();
        Assert.That(rig.History.TryGet((uint)rig.World.Tick, out Snapshot to) && to.ProjectileCount == 1 && to.Projectile(0).Slot == 0, Is.True, "in the same slot");
        rig.Draw(6);
        Vec2 at = rig.Field.Shot(0).Position;
        rig.Draw(6 + 0.9 * (rig.World.Tick - 6));
        Assert.That(rig.Field.ShotCount, Is.EqualTo(1));
        Assert.That(rig.Field.Shot(0).Position.X, Is.GreaterThanOrEqualTo(at.X));
    }

    /// <summary>Taken over further on the same way, it is told by how far a bolt can have come.</summary>
    [Test]
    public void A_bolt_does_not_leap_to_another_ahead_of_it()
    {
        var rig = new Rig(missiles: 1);
        rig.Bolt(new Vec2(1, 0));
        while (rig.World.Projectiles.Count > 0) rig.Tick(heard: rig.World.Tick < 6);
        rig.Archer.Position = new Vec2(40, 10);
        rig.Bolt(new Vec2(1, 0));
        rig.Tick();
        rig.Draw(6);
        Vec2 at = rig.Field.Shot(0).Position;
        rig.Draw(rig.World.Tick - 0.01);
        Near(rig.Field.Shot(0).Position, at + new Vec2(0.8f, 0f), 0.03f);
    }

    /// <summary>Over snapshots lost it is not slowed down: its last tick takes a tick.</summary>
    [Test]
    public void A_missile_that_ends_in_a_gap_flies_on_at_its_own_speed()
    {
        var rig = new Rig();
        rig.Bolt(new Vec2(1, 0));
        rig.Target.Position = new Vec2(10, 30);
        const int last = 12; // its snapshot is the last with the bolt in it, which runs out on the next tick
        while (rig.World.Tick < last) rig.Tick();
        Assert.That(rig.World.Projectiles.Count, Is.EqualTo(1));
        for (int t = 0; t < 3; t++) rig.Tick(heard: false);
        Assert.That(rig.World.Projectiles.Count, Is.Zero);
        rig.Tick();
        rig.Draw(last);
        Vec2 at = rig.Field.Shot(0).Position;
        rig.Draw(last + 0.5);
        Near(rig.Field.Shot(0).Position, at + new Vec2(0.4f, 0f), 0.03f);
        rig.Draw(last + 3);
        Near(rig.Field.Shot(0).Position, at + new Vec2(0.8f, 0f), 0.03f);
    }

    [Test]
    public void A_structures_missile_is_larger()
    {
        var live = new LiveMatch(4);
        var history = new SnapshotHistory();
        var now = new SnapshotInterpolator();
        var units = new UnitScene(new UnitLooks(Content, Wire));
        var field = new FieldScene(new EffectLooks(Content, Wire));
        int large = 0, small = 0;
        live.To(2 * 1800);
        for (int t = 0; t < 5 * 1800 && (large <= 20 || small <= 20); t++)
        {
            live.Step();
            Snapshot s = history.Capture(live.World, TeamId.Team1, Wire);
            now.Update(history, s.Tick, s.Tick);
            units.Update(now);
            field.Update(now, units, null);
            for (int i = 0; i < s.ProjectileCount; i++)
            {
                if (s.Projectile(i).Kind != ProjectileKind.Homing || s.Projectile(i).Source.IsNone) continue;
                bool structure = live.World.Units.TryGet(s.Projectile(i).Source, out Unit? u) && u.Role == UnitRole.Structure;
                Assert.That(field.Shot(i).Radius, Is.EqualTo(structure ? FieldScene.StructureMissileRadius : FieldScene.MissileRadius));
                if (structure) large++;
                else small++;
            }
        }
        Assert.That((large > 20, small > 20), Is.EqualTo((true, true)));
    }

    // ---------------------------------------------------------------- on the ground

    private static void Place(Rig rig, string ability, int rank = 1)
    {
        foreach (IEffect effect in Content.Abilities.Get(ability).Effects)
            effect.Apply(new EffectContext(rig.World, rig.Archer, rank, new Vec2(14, 12), rig.Archer));
    }

    [Test]
    public void An_area_lies_as_large_and_as_long_as_the_sim_has_it()
    {
        var rig = new Rig();
        Place(rig, "vesper.snuff");
        Assert.That(rig.World.Areas.Count, Is.EqualTo(1));
        double placed = rig.World.Tick;
        for (int t = 0; t < 10; t++) rig.Tick();
        rig.Draw(placed + 5.5);
        SceneArea a = rig.Field.Area(0);
        Assert.That((rig.Field.AreaCount, a.Team, a.Look.Ability, a.Look.Helps, a.IsLantern, a.Ripe), Is.EqualTo((1, TeamId.Team1, "vesper.snuff", false, false, 1f)));
        Near(a.Centre, new Vec2(14, 12), 0.01f);
        Assert.That(a.Radius, Is.EqualTo(3.5f).Within(0.011f));
        Assert.That(a.Left, Is.EqualTo(4 - 5.5f / 30).Within(1e-3f), "at the moment drawn, not the snapshot's");
        while (rig.World.Areas.Count > 0) rig.Tick();
        Assert.That(rig.World.Tick, Is.EqualTo(placed + 120));
        rig.Draw(rig.World.Tick - 0.01);
        Assert.That(rig.Field.Area(0).Left, Is.EqualTo(0f).Within(1e-3f));
        rig.Draw(rig.World.Tick);
        Assert.That(rig.Field.AreaCount, Is.Zero);
    }

    [TestCase("sorrel.seed", 2f, true)]
    [TestCase("sorrel.bramble", 0.75f, false)]
    public void What_ripens_first_shows_how_far_it_is(string ability, float delay, bool helps)
    {
        var rig = new Rig();
        Place(rig, ability);
        double placed = rig.World.Tick;
        for (int t = 0; t < (int)(delay * 30) + 2; t++) rig.Tick();
        foreach (float part in new[] { 0.1f, 0.5f, 0.9f })
        {
            rig.Draw(placed + part * delay * 30);
            Assert.That(rig.Field.Area(0).Ripe, Is.EqualTo(part).Within(0.03f));
            Assert.That(rig.Field.Area(0).Look.Helps, Is.EqualTo(helps));
        }
        rig.Draw(placed + delay * 30 + 1);
        Assert.That(rig.Field.Area(0).Ripe, Is.EqualTo(1f));
    }

    [Test]
    public void The_teams_own_lanterns_are_circles_too()
    {
        var rig = new Rig();
        Place(rig, "vesper.lantern");
        Place(rig, "rook.caltrops");
        rig.Tick();
        rig.Draw(rig.World.Tick);
        Assert.That(rig.Field.AreaCount, Is.EqualTo(2));
        SceneArea caltrops = rig.Field.Area(0), lantern = rig.Field.Area(1);
        Assert.That((caltrops.IsLantern, lantern.IsLantern), Is.EqualTo((false, true)));
        Assert.That((lantern.Team, lantern.Look.Ability, lantern.Radius, lantern.Ripe), Is.EqualTo((TeamId.Team1, "vesper.lantern", 7f, 1f)));
        Near(lantern.Centre, new Vec2(14, 12), 0.01f);
    }

    [Test]
    public void A_marked_hour_is_a_circle_that_fills_where_it_throws_back_to()
    {
        var rig = new Rig();
        foreach (IEffect effect in Content.Abilities.Get("lambert.mark_the_hour").Effects) effect.Apply(new EffectContext(rig.World, rig.Archer, 1, rig.Target.Position, rig.Target));
        Vec2 marked = rig.Target.Position;
        double placed = rig.World.Tick;
        rig.Target.Position = marked + new Vec2(0f, 1.5f);
        for (int t = 0; t < 31; t++) rig.Tick();
        rig.Draw(placed + 30);
        SceneArea a = rig.Field.Area(0);
        Assert.That((rig.Field.AreaCount, a.Team, a.Look.Ability, a.Radius, a.IsLantern, a.IsDark), Is.EqualTo((1, TeamId.Team1, "lambert.mark_the_hour", FieldScene.HourRadius, false, false)), "his clock, on whomever");
        Near(a.Centre, marked, 0.01f);
        Assert.That((a.Ripe, a.Left), Is.EqualTo((0.4f, 1.5f)).Within(1e-3f));

        rig = new Rig();
        foreach (IEffect effect in Content.Abilities.Get("ysolt.foretell").Effects) effect.Apply(new EffectContext(rig.World, rig.Archer, 1, rig.Target.Position, rig.Target));
        rig.Tick();
        rig.Draw(rig.World.Tick);
        Assert.That(rig.Field.AreaCount, Is.Zero, "no other mark is a circle");
    }

    [Test]
    public void Darkness_is_darkness_and_a_curtain_a_curtain()
    {
        var rig = new Rig();
        Place(rig, "rook.caltrops");
        Place(rig, "corvin.soot");
        Place(rig, "vesper.lantern");
        Place(rig, "edith.curtain");
        rig.Tick();
        rig.Draw(rig.World.Tick);
        Assert.That(Enumerable.Range(0, rig.Field.AreaCount).Select(i => rig.Field.Area(i).IsDark), Is.EqualTo(new[] { false, true, false }));
        Assert.That((rig.Field.WallCount, rig.Field.Wall(0).Cloth), Is.EqualTo((1, true)));
    }

    [Test]
    public void A_wall_knows_how_long_it_has_been_seen_and_how_long_it_still_stands()
    {
        var rig = new Rig();
        Assert.That(rig.World.Terrain.Raise(null, new Vec2(20, 10), new Vec2(1, 0), 5, 1, rig.World.Tick + 61, TeamId.Team1), Is.True);
        rig.Tick();
        rig.Draw(rig.World.Tick - 2.0);
        Assert.That(rig.Field.Wall(0).Age, Is.Zero, "it stands from the first frame on");
        Assert.That(rig.Field.Wall(0).Left, Is.EqualTo(2f).Within(1e-4f));
        rig.Draw(rig.World.Tick - 1.5);
        Assert.That(rig.Field.Wall(0).Age, Is.EqualTo(0.5f / 30f).Within(1e-4f), "between two snapshots too");
        for (int t = 0; t < 10; t++) rig.Tick();
        Assert.That(rig.World.Terrain.Raise(null, new Vec2(20, 10), new Vec2(1, 0), 5, 1, rig.World.Tick + 61, TeamId.Team2), Is.True, "in the same place");
        Assert.That(rig.World.Terrain.Raise(null, new Vec2(20, 12), new Vec2(1, 0), 5, 1, rig.World.Tick + 50, TeamId.Team2), Is.True, "gone at the same time");
        rig.Tick();
        rig.Draw(rig.World.Tick - 2.0);
        Assert.That(new[] { rig.Field.Wall(0).Age, rig.Field.Wall(1).Age, rig.Field.Wall(2).Age }, Is.EqualTo(new[] { 11 / 30f, 0f, 0f }).Within(1e-4f), "each its own");
        rig.Draw(rig.World.Tick - 1.0);
        Assert.That(new[] { rig.Field.Wall(0).Age, rig.Field.Wall(1).Age, rig.Field.Wall(2).Age }, Is.EqualTo(new[] { 12 / 30f, 1 / 30f, 1 / 30f }).Within(1e-4f));
        rig.Draw(rig.World.Tick - 9.0); // a film, turned back
        Assert.That(rig.Field.Wall(1).Age, Is.Zero);
        rig.Draw(rig.World.Tick - 6.0);
        Assert.That(rig.Field.Wall(1).Age, Is.EqualTo(0.1f).Within(1e-4f), "and it rises again");
    }

    // ---------------------------------------------------------------- looks

    /// <summary>Each has a colour somebody chose, and none that could be taken for a side: blue and red are the teams'.</summary>
    [Test]
    public void Every_ability_has_its_casters_colour_and_none_is_a_teams()
    {
        var looks = new EffectLooks(Content, Wire);
        Assert.That(looks.Count, Is.EqualTo(Wire.AbilityCount));
        int launched = 0, laid = 0;
        for (int i = 1; i < looks.Count; i++)
        {
            EffectLook look = looks[i];
            Assert.That(look.Ability, Is.EqualTo(Wire.Ability(i)));
            foreach (IEffect e in Content.Abilities.Get(look.Ability).Effects)
            {
                if (e is SpawnProjectileEffect p)
                {
                    launched++;
                    for (int rank = 1; rank <= Math.Max(1, p.Width.Length); rank++) Assert.That(look.WidthAt(rank), Is.EqualTo(p.Width.At(rank)));
                    Assert.That((look.WidthAt(0), look.SpeedAt(1)), Is.EqualTo((p.Width.At(1), p.Speed.At(1))));
                }
                if (e is SpawnAreaEffect || e is GlyphEffect || e is RevealEffect)
                    laid++;
            }
            Assert.That(look.Colour, Is.Not.EqualTo(EffectLooks.NoColour), $"no colour for {look.Ability}");
            float r = (look.Colour >> 16 & 255) / 255f, g = (look.Colour >> 8 & 255) / 255f, b = (look.Colour & 255) / 255f;
            float most = Math.Max(r, Math.Max(g, b)), least = Math.Min(r, Math.Min(g, b)), strong = most - least;
            Assert.That(b - Math.Max(r, g) > 0.25f && r < 0.6f && g > r || r - Math.Max(g, b) > 0.35f && strong > 0.45f, Is.False, $"{look.Ability} looks like a team");
        }
        Assert.That((launched, laid), Is.EqualTo((30, 36)));
        Assert.That(Enumerable.Range(0, looks.Count).Where(i => looks[i].IsFurrow).Select(i => looks[i].Ability), Is.EquivalentTo(new[] { "dunstan.furrow", "dunstan.put_to_the_plough", "dunstan.break_the_field" }));
        Assert.That(looks[0].Colour, Is.EqualTo(EffectLooks.AttackColour));
        Assert.That(looks[9999], Is.SameAs(looks[0]));
    }

    [Test]
    public void Drawing_allocates_nothing_and_asks_for_what_it_needs()
    {
        var rig = new Rig();
        rig.Bolt(new Vec2(1, 0));
        rig.Arrow(rig.Archer, rig.Target);
        Place(rig, "vesper.snuff");
        for (int t = 0; t < 4; t++) rig.Tick();
        double at = rig.World.Tick - 0.5;
        var now = new SnapshotInterpolator();
        now.Update(rig.History, (uint)rig.World.Tick, at);
        rig.Units.Update(now);
        for (int i = 0; i < 100; i++) rig.Field.Update(now, rig.Units, null);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100; i++) rig.Field.Update(now, rig.Units, null);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
        Assert.That((rig.Field.ShotCount, rig.Field.AreaCount), Is.EqualTo((2, 1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Field.Shot(2));
        Assert.Throws<ArgumentOutOfRangeException>(() => rig.Field.Area(1));
        rig.Field.Update(new SnapshotInterpolator(), rig.Units, null);
        Assert.That((rig.Field.ShotCount, rig.Field.AreaCount), Is.EqualTo((0, 0)), "nothing before the first snapshot");
        Assert.Throws<ArgumentNullException>(() => _ = new FieldScene(null!));
        Assert.Throws<ArgumentNullException>(() => _ = new EffectLooks(Content, null!));
        Assert.Throws<ArgumentNullException>(() => rig.Field.Update(null!, rig.Units, null));
        Assert.Throws<ArgumentNullException>(() => rig.Field.Update(now, null!, null));
    }
}
