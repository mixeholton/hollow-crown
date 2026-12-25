using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>Projectiles and ground areas in snapshots (docs/BLUEPRINT.md §3).</summary>
public class ShotsAndAreasTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);
    /// <summary>Any real ability id, for shots and areas made by hand.</summary>
    private static string SomeAbility => Wire.Ability(1);

    /// <summary>A Medium 5v5 stepped past 10:00 to a tick with a skillshot and an area in play.</summary>
    private static MatchSession _match = null!;

    [OneTimeSetUp]
    public void PlayToABusyTick()
    {
        var live = new LiveMatch(4);
        var session = live.Session;
        live.To(10 * 1800);
        World world = session.World;
        for (int i = 0; i < 5 * 1800 && !(HasLine(world) && world.Areas.Count > 0); i++)
            live.To(world.Tick + 1);
        Assert.That(HasLine(world) && world.Areas.Count > 0, Is.True, "a skillshot and an area at once between 10:00 and 15:00");
        _match = session;
    }

    private static bool HasLine(World world)
    {
        foreach (Projectile p in world.Projectiles)
            if (p.Kind == ProjectileKind.Line) return true;
        return false;
    }

    private static List<Projectile> Shots(World world)
    {
        var all = new List<Projectile>();
        foreach (Projectile p in world.Projectiles) all.Add(p);
        return all;
    }

    private static List<GroundArea> Areas(World world)
    {
        var all = new List<GroundArea>();
        foreach (GroundArea a in world.Areas) all.Add(a);
        return all;
    }

    // ---------------- What made it ----------------

    private static IEnumerable<(string Ability, IEffect Effect)> SpawnEffects()
    {
        foreach (string id in Content.Abilities.Ids)
            foreach (IEffect e in Content.Abilities.Get(id).Effects)
                if (e is SpawnProjectileEffect || e is SpawnAreaEffect || e is GlyphEffect) yield return (id, e);
    }

    [Test]
    public void Every_effect_that_launches_or_places_something_knows_its_ability()
    {
        var found = SpawnEffects().ToList();
        Assert.That(found, Has.Count.GreaterThanOrEqualTo(10), "the content has a dozen or so");
        foreach (var (ability, effect) in found)
        {
            string got = effect switch
            {
                SpawnProjectileEffect p => p.Ability,
                SpawnAreaEffect a => a.Ability,
                GlyphEffect g => g.Ability,
                _ => "",
            };
            Assert.That(got, Is.EqualTo(ability), effect.GetType().Name);
        }
    }

    [TestCase("vesper.umbral_lance.effects[0]", "vesper.umbral_lance")]
    [TestCase("quill.glyph.effects[2].onHit[0]", "quill.glyph")]
    [TestCase("regalia.thing", "")]
    [TestCase(".effects[0]", "")]
    public void The_owning_ability_is_read_from_the_content_path(string path, string ability) =>
        Assert.That(EffectOwner.AbilityOf(path), Is.EqualTo(ability));

    [Test]
    public void Shots_and_areas_in_a_match_carry_their_ability_and_auto_attacks_none()
    {
        World world = _match.World;
        foreach (Projectile p in Shots(world))
        {
            if (p.Kind == ProjectileKind.Homing) Assert.That(p.Ability, Is.Empty, "auto-attacks come from no ability");
            else Assert.That(Content.Abilities.TryGet(p.Ability, out _), Is.True, $"line shot from '{p.Ability}'");
        }
        foreach (GroundArea a in Areas(world))
            Assert.That(Content.Abilities.TryGet(a.Ability, out _), Is.True, $"area from '{a.Ability}'");
    }

    [Test]
    public void A_pool_slot_keeps_its_number_and_forgets_its_ability()
    {
        var world = new World(8, seed: 1, projectileCapacity: 4, areaCapacity: 4);
        Unit caster = world.Units.Spawn(TeamId.Team1, Vec2.Zero, 0.5f);
        Assert.That(world.Projectiles.SpawnLine(caster, new Vec2(1, 0), 10, 5, 1, 1, Affects.Enemies, 1, Array.Empty<IEffect>(), SomeAbility), Is.True);
        Projectile shot = Shots(world).Single();
        Assert.That(shot.Ability, Is.EqualTo(SomeAbility));
        world.Projectiles.SpawnHoming(caster, caster, 10, DamageType.Physical, 1);
        Assert.That(Shots(world).Select(p => p.Slot), Is.EqualTo(new[] { 0, 1 }));
        Assert.That(Shots(world).Single(p => p.Kind == ProjectileKind.Homing).Ability, Is.Empty);

        Assert.That(world.Areas.Spawn(caster, Vec2.Zero, 2, Affects.Enemies, 1, 0, 0, 1, 2, Array.Empty<IEffect>(), ability: SomeAbility), Is.True);
        GroundArea area = Areas(world).Single();
        Assert.That((area.Slot, area.Ability), Is.EqualTo((0, SomeAbility)));
        var match = new Match(world, new ISimSystem[] { new AreaSystem() });
        for (int i = 0; i < 4; i++) match.Step();
        Assert.That(area.IsAlive, Is.False, "two ticks long");
        Assert.That(area.Ability, Is.Empty);
    }

    // ---------------- What a team is shown ----------------

    [TestCase(TeamId.Team1)]
    [TestCase(TeamId.Team2)]
    public void A_team_is_shown_its_own_shots_and_areas_and_others_only_where_it_sees(TeamId team)
    {
        World world = _match.World;
        var s = new Snapshot();
        s.Capture(world, team, Wire);
        var shots = Shots(world);
        var sentShots = Enumerable.Range(0, s.ProjectileCount).Select(i => s.Projectile(i).Slot).ToHashSet();
        foreach (Projectile p in shots)
            Assert.That(sentShots.Contains(p.Slot), Is.EqualTo(p.Team == team || world.Vision!.Sees(team, p.Position)), $"shot {p.Slot}");
        var sentAreas = Enumerable.Range(0, s.AreaCount).Select(i => s.Area(i).Slot).ToHashSet();
        foreach (GroundArea a in Areas(world))
            Assert.That(sentAreas.Contains(a.Slot), Is.EqualTo(a.Team == team || world.Vision!.Sees(team, a.Center)), $"area {a.Slot}");
    }

    [TestCase(TeamId.Team1)]
    [TestCase(TeamId.Team2)]
    public void Each_shot_and_area_matches_the_world(TeamId team)
    {
        World world = _match.World;
        var s = new Snapshot();
        s.Capture(world, team, Wire);
        Dictionary<int, Projectile> shots = Shots(world).ToDictionary(p => p.Slot);
        for (int i = 0; i < s.ProjectileCount; i++)
        {
            ProjectileView v = s.Projectile(i);
            Projectile p = shots[v.Slot];
            Assert.That((v.Kind, v.Team, Wire.Ability(v.Ability), v.Rank), Is.EqualTo((p.Kind, p.Team, p.Ability, p.Rank)));
            Assert.That(Vec2.Distance(v.Position, p.Position), Is.LessThanOrEqualTo(0.0071f));
            Assert.That(v.Source, Is.EqualTo(Shown(world, team, p.Source)));
            Assert.That(v.Heading, Is.EqualTo(p.Kind == ProjectileKind.Line ? Quantize.ToAngle(p.Direction) : 0));
            Assert.That(v.Target, Is.EqualTo(p.Kind == ProjectileKind.Homing ? Shown(world, team, p.Target) : UnitId.None));
        }
        Dictionary<int, GroundArea> areas = Areas(world).ToDictionary(a => a.Slot);
        for (int i = 0; i < s.AreaCount; i++)
        {
            AreaView v = s.Area(i);
            GroundArea a = areas[v.Slot];
            Assert.That((v.Team, Wire.Ability(v.Ability), v.Rank), Is.EqualTo((a.Team, a.Ability, a.Rank)));
            Assert.That(Vec2.Distance(v.Center, a.Center), Is.LessThanOrEqualTo(0.0071f));
            Assert.That(v.RadiusCm, Is.EqualTo((int)Math.Ceiling(a.Radius * 100)));
            Assert.That(v.TicksLeft, Is.EqualTo(a.EndTick - world.Tick));
            Assert.That(v.Source, Is.EqualTo(Shown(world, team, a.Source)));
        }
        Assert.That(s.ProjectileCount + s.AreaCount, Is.GreaterThan(0));
    }

    private static UnitId Shown(World world, TeamId team, UnitId id) =>
        world.Units.TryGet(id, out Unit? u) && world.CanSee(team, u) ? id : UnitId.None;

    [TestCase(TeamId.Team1)]
    [TestCase(TeamId.Team2)]
    public void Shots_and_areas_round_trip(TeamId team)
    {
        var s = new Snapshot();
        s.Capture(_match.World, team, Wire);
        var buffer = new byte[64 * 1024];
        var writer = new BitWriter(buffer);
        Assert.That(s.Write(writer), Is.True);
        var back = new Snapshot();
        Assert.That(back.TryRead(new BitReader(buffer, writer.ByteCount), Wire), Is.True);
        Assert.That(back.ProjectileCount, Is.EqualTo(s.ProjectileCount));
        for (int i = 0; i < s.ProjectileCount; i++) Assert.That(back.Projectile(i), Is.EqualTo(s.Projectile(i)));
        Assert.That(back.AreaCount, Is.EqualTo(s.AreaCount));
        for (int i = 0; i < s.AreaCount; i++) Assert.That(back.Area(i), Is.EqualTo(s.Area(i)));

        Assert.That(back.ProjectileCount + back.AreaCount, Is.GreaterThan(0));
        Assert.That(back.TryRead(new BitReader(buffer, writer.ByteCount - 1), Wire), Is.False);
        Assert.That((back.ProjectileCount, back.AreaCount), Is.EqualTo((0, 0)), "a refused snapshot keeps no shots or areas");
    }

    // ---------------- Out of the fog ----------------

    /// <summary>A Team 1 caster in the fog, a Team 2 watcher 20 m away with 10 m of sight, open ground between.</summary>
    private sealed class FogWorld
    {
        public readonly World World;
        public readonly Match Match;
        public readonly Unit Caster, Watcher;

        public FogWorld()
        {
            MapDefinition map = Content.Map;
            World = new World(16, seed: 5) { Navigation = NavGrid.Build(map), Vision = VisionGrid.Build(map) };
            Match = new Match(World, new ISimSystem[] { new ProjectileSystem(), new VisionSystem() });
            Vec2 start = OpenRow(map);
            Caster = Body(TeamId.Team1, start);
            Watcher = Body(TeamId.Team2, start + new Vec2(20, 0));
            Match.Step();
            Assert.That(World.CanSee(TeamId.Team2, Caster), Is.False, "the caster starts in fog");
        }

        /// <summary>A point with 22 m of open, brush-free ground to its east.</summary>
        private Vec2 OpenRow(MapDefinition map)
        {
            for (float y = 10; y < map.Height - 10; y += 1)
                for (float x = 10; x < map.Width - 32; x += 1)
                {
                    var from = new Vec2(x, y);
                    bool clear = World.Navigation!.HasLineOfSight(from, from + new Vec2(22, 0));
                    for (float d = 0; clear && d <= 22; d += 0.5f) clear = World.Vision!.BrushAt(from + new Vec2(d, 0)) < 0;
                    if (clear) return from;
                }
            throw new InvalidOperationException("no open row on the map");
        }

        private Unit Body(TeamId team, Vec2 at)
        {
            Unit u = World.Units.Spawn(team, at, 0.5f);
            u.Role = UnitRole.Claimant;
            u.Stats.SetBase(StatId.MaxHealth, 1000);
            u.RestoreFullHealth();
            u.SightRange = 10f;
            return u;
        }
    }

    [Test]
    public void A_shot_out_of_the_fog_is_shown_without_naming_its_caster()
    {
        var f = new FogWorld();
        Assert.That(f.World.Projectiles.SpawnLine(f.Caster, new Vec2(1, 0), 15, 30, 0.5f, 1, Affects.Enemies, 2,
            Array.Empty<IEffect>(), SomeAbility), Is.True);
        var s = new Snapshot();
        s.Capture(f.World, TeamId.Team2, Wire);
        Assert.That(s.ProjectileCount, Is.Zero, "still in the fog next to its caster");

        Projectile shot = Shots(f.World).Single();
        while (shot.IsAlive && shot.Position.X < f.Watcher.Position.X - 6) f.Match.Step();
        Assert.That(shot.IsAlive, Is.True);
        s.Capture(f.World, TeamId.Team2, Wire);
        Assert.That(s.ProjectileCount, Is.EqualTo(1), "now in the watcher's sight");
        ProjectileView v = s.Projectile(0);
        Assert.That(v.Source.IsNone, Is.True, "the caster is still unseen");
        Assert.That(Wire.Ability(v.Ability), Is.EqualTo(SomeAbility), "what it is, though, shows");
        Assert.That(v.Rank, Is.EqualTo(2));

        s.Capture(f.World, TeamId.Team1, Wire);
        Assert.That(s.Projectile(0).Source, Is.EqualTo(f.Caster.Id), "the caster's own team knows who fired");
    }

    [Test]
    public void A_homing_shot_in_sight_does_not_name_a_target_in_the_fog()
    {
        var f = new FogWorld();
        Unit prey = f.World.Units.Spawn(TeamId.Neutral, f.Watcher.Position + new Vec2(12, 0), 0.5f); // past the watcher's 10 m
        prey.Stats.SetBase(StatId.MaxHealth, 1000);
        prey.RestoreFullHealth();
        f.Match.Step();
        Assert.That(f.World.CanSee(TeamId.Team2, prey), Is.False);
        Assert.That(f.World.Projectiles.SpawnHoming(f.Caster, prey, 15, DamageType.Physical, 1), Is.True);
        Projectile shot = Shots(f.World).Single();
        while (shot.IsAlive && shot.Position.X < f.Watcher.Position.X - 3) f.Match.Step();
        var s = new Snapshot();
        s.Capture(f.World, TeamId.Team2, Wire);
        Assert.That(s.ProjectileCount, Is.EqualTo(1), "the shot is in sight");
        Assert.That(s.Projectile(0).Kind, Is.EqualTo(ProjectileKind.Homing));
        Assert.That(s.Projectile(0).Target.IsNone, Is.True, "its target is not");
        Assert.That(s.Projectile(0).Heading, Is.Zero);
    }

    [Test]
    public void An_area_is_shown_where_its_centre_is_seen_without_naming_an_unseen_caster()
    {
        var f = new FogWorld();
        f.World.Areas.Spawn(f.Caster, f.Caster.Position, 2, Affects.Enemies, 1, f.World.Tick, 0, 15, 300, Array.Empty<IEffect>(), ability: SomeAbility);
        f.World.Areas.Spawn(f.Caster, f.Watcher.Position + new Vec2(-3, 0), 2.345f, Affects.Enemies, 3, f.World.Tick, 0, 15, 300, Array.Empty<IEffect>(), ability: SomeAbility);
        var s = new Snapshot();
        s.Capture(f.World, TeamId.Team2, Wire);
        Assert.That(s.AreaCount, Is.EqualTo(1), "the one by the caster is in the fog");
        AreaView v = s.Area(0);
        Assert.That(v.Source.IsNone, Is.True);
        Assert.That(v.RadiusCm, Is.EqualTo(235), "rounded up to the centimetre");
        Assert.That(v.TicksLeft, Is.EqualTo(300));
        Assert.That(v.Rank, Is.EqualTo(3));

        s.Capture(f.World, TeamId.Team1, Wire);
        Assert.That(s.AreaCount, Is.EqualTo(2));
        Assert.That(s.Area(0).Source, Is.EqualTo(f.Caster.Id));
    }

    // ---------------- Bad input ----------------

    [Test]
    public void Shots_or_areas_out_of_slot_order_or_from_unknown_abilities_are_refused()
    {
        Assert.That(Forged(slots: new[] { 3, 5 }, ability: 1), Is.True, "the forger writes valid shots");
        Assert.That(Forged(slots: new[] { 5, 3 }, ability: 1), Is.False, "out of order");
        Assert.That(Forged(slots: new[] { 3, 3 }, ability: 1), Is.False, "the same slot twice");
        Assert.That(Forged(slots: new[] { 3 }, ability: Wire.AbilityCount), Is.False, "an ability we do not have");
        Assert.That(Forged(slots: new[] { 3, 5 }, ability: 1, areas: true), Is.True);
        Assert.That(Forged(slots: new[] { 5, 3 }, ability: 1, areas: true), Is.False);
        Assert.That(Forged(slots: new[] { 3 }, ability: Wire.AbilityCount, areas: true), Is.False);
    }

    /// <summary>An empty Team 1 snapshot with forged shots (or areas) in the given slots.</summary>
    private static bool Forged(int[] slots, int ability, bool areas = false, bool homing = false, Snapshot? into = null)
    {
        var buffer = new byte[256];
        var w = new BitWriter(buffer);
        w.WriteBits((uint)MessageType.Snapshot, 8);
        w.WriteVarUInt(100);
        w.WriteBits(0, 16); // input acknowledgement
        w.WriteRanged(1, 1, 2);
        w.WriteRanged(0, 0, 3);
        w.WriteRanged(0, 0, 2); // crown absent
        w.WriteBool(true);
        w.WriteBool(false);
        SnapshotNewsTests.WriteNoNews(w);
        w.WriteRanged(0, 0, Snapshot.MaxLanterns);
        w.WriteRanged(0, 0, Snapshot.MaxWalls);
        w.WriteVarBits(0, 4); // no marks
        w.WriteVarBits(0, 4); // no strikes
        w.WriteVarBits(0, 4); // no casts
        w.WriteRanged(0, 0, Snapshot.MaxUnits);
        if (areas) w.WriteRanged(0, 0, Snapshot.MaxProjectiles);
        w.WriteRanged(slots.Length, 0, areas ? Snapshot.MaxAreas : Snapshot.MaxProjectiles);
        foreach (int slot in slots)
        {
            w.WriteRanged(slot, 0, (areas ? Snapshot.MaxAreas : Snapshot.MaxProjectiles) - 1);
            if (!areas) w.WriteRanged(homing ? 0 : 1, 0, 1); // line unless homing
            w.WriteRanged(1, 0, 2);
            w.WriteVarUInt((uint)ability);
            w.WriteRanged(1, 0, Snapshot.MaxAbilityRank);
            w.WriteBool(false);
            w.WriteQuantized(10, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
            w.WriteQuantized(10, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
            if (areas)
            {
                w.WriteVarUInt(200);
                w.WriteVarUInt(30);
                w.WriteBool(true);
            }
            else if (homing) w.WriteBool(false); // no target shown
            else w.WriteBits(7, Quantize.AngleBits);
        }
        if (!areas) w.WriteRanged(0, 0, Snapshot.MaxAreas);
        w.WriteRanged(0, 0, Snapshot.MaxClaimants);
        return (into ?? new Snapshot()).TryRead(new BitReader(buffer, w.ByteCount), Wire);
    }

    [Test]
    public void A_reused_snapshot_keeps_nothing_of_the_last_shot_in_a_slot()
    {
        var s = new Snapshot();
        Assert.That(Forged(new[] { 3 }, 1, into: s), Is.True);
        Assert.That(s.Projectile(0).Heading, Is.EqualTo(7));
        Assert.That(Forged(new[] { 3 }, 1, homing: true, into: s), Is.True);
        Assert.That(s.Projectile(0).Kind, Is.EqualTo(ProjectileKind.Homing));
        Assert.That(s.Projectile(0).Heading, Is.Zero, "the line shot's heading is gone");
        Assert.That(s.Projectile(0).Target.IsNone, Is.True);
    }

    [Test]
    public void Capturing_shots_and_areas_allocates_nothing()
    {
        var s = new Snapshot();
        var writer = new BitWriter(new byte[64 * 1024]);
        s.Capture(_match.World, TeamId.Team1, Wire);
        long least = long.MaxValue; // the runtime itself takes some once, at any round (RaisedWallTests): not in all three
        for (int window = 0; window < 3; window++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 100; i++)
            {
                s.Capture(_match.World, TeamId.Team2, Wire);
                writer.Reset();
                s.Write(writer);
            }
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.That(least, Is.Zero);
    }
}
