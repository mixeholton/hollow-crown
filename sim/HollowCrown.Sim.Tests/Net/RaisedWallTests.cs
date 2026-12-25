using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Terrain;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Net;

/// <summary>M7: the walls Brakka raises reach the client: who is told, what of, and the ground they shut there.</summary>
public class RaisedWallTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);

    private World _world = null!;
    private Match _match = null!;

    [SetUp]
    public void OnTheMap()
    {
        MapDefinition map = Content.Map;
        _world = new World(16, seed: 5) { Navigation = NavGrid.Build(map), Vision = VisionGrid.Build(map) };
        _match = new Match(_world, new ISimSystem[] { new TerrainSystem(), new VisionSystem() });
        _match.Step();
    }

    private Unit Spawn(TeamId team, Vec2 at, float sight = 10f)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.RestoreFullHealth();
        u.SightRange = sight;
        return u;
    }

    private bool Raise(Vec2 at, Vec2 facing, float length = 7f, int ticks = 120, TeamId team = TeamId.Team1) =>
        _world.Terrain.Raise(_world.Navigation, at, facing, length, 1f, _world.Tick + ticks, team);

    private Snapshot Seen(TeamId team)
    {
        var s = new Snapshot();
        s.Capture(_world, team, Wire);
        return s;
    }

    private static readonly byte[] Buffer = new byte[64 * 1024];

    private static int Bytes(Action<BitWriter> write)
    {
        var w = new BitWriter(Buffer);
        write(w);
        Assert.That(w.Overflowed, Is.False);
        return w.ByteCount;
    }

    // ---------------- What is told ----------------

    [Test]
    public void A_wall_cast_by_Brakka_is_told_as_it_stands()
    {
        Unit brakka = Spawn(TeamId.Team2, new Vec2(106f, 64f));
        foreach (IEffect effect in Content.Abilities.Get("brakka.raise_wall").Effects)
            effect.Apply(new EffectContext(_world, brakka, 3, new Vec2(110f, 67f), brakka));
        Snapshot s = Seen(TeamId.Team2);
        Assert.That(s.WallCount, Is.EqualTo(1));
        WallView v = s.Wall(0);
        Assert.That((v.Team, v.ThicknessCm, v.Until), Is.EqualTo((TeamId.Team2, 100, (uint)_world.Tick + 120)));
        Assert.That(Vec2.Distance(v.From, v.To), Is.EqualTo(6f).Within(0.02f), "rank 3 is 6 m");
        Assert.That(Vec2.Distance((v.From + v.To) * 0.5f, new Vec2(110f, 67f)), Is.LessThan(0.01f));
        Vec2 along = (v.To - v.From).Normalized;
        Assert.That(along.X * 0.8f + along.Y * 0.6f, Is.EqualTo(0f).Within(0.005f), "across the way it was cast");
        Assert.That(s.ProjectileCount + s.AreaCount, Is.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => s.Wall(1));
    }

    [Test]
    public void A_curtain_is_told_as_one_and_darkness_by_its_rim()
    {
        Unit edith = Spawn(TeamId.Team1, new Vec2(110f, 64f), 12f), far = Spawn(TeamId.Team2, new Vec2(117f, 64f), 12f);
        foreach (IEffect effect in Content.Abilities.Get("edith.curtain").Effects) effect.Apply(new EffectContext(_world, edith, 1, new Vec2(110f, 70f), edith));
        foreach (IEffect effect in Content.Abilities.Get("corvin.soot").Effects) effect.Apply(new EffectContext(_world, edith, 1, edith.Position, edith));
        _match.Step();
        _match.Step();
        _match.Step();
        Assert.That(_world.CanSee(TeamId.Team2, edith), Is.False);
        foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
        {
            Snapshot sent = Seen(team), got = new Snapshot();
            var w = new BitWriter(Buffer);
            Assert.That(sent.Write(w), Is.True);
            Assert.That(got.TryRead(new BitReader(Buffer, w.ByteCount), Wire), Is.True);
            Assert.That((got.WallCount, got.Wall(0).Cloth, got.AreaCount, got.Area(0).Dark), Is.EqualTo((1, true, 1, true)), team.ToString());
        }
        far.Position = new Vec2(135f, 64f);
        for (int i = 0; i < 3; i++) _match.Step();
        Assert.That(Seen(TeamId.Team2).AreaCount, Is.Zero, "too far to see even its rim");
    }

    [Test]
    public void It_is_told_until_the_tick_it_falls()
    {
        Raise(new Vec2(110f, 64f), new Vec2(1f, 0f), ticks: 5);
        long until = _world.Tick + 5;
        while (_world.Terrain.Count > 0)
        {
            Assert.That(Seen(TeamId.Team1).Wall(0).Until, Is.EqualTo((uint)until));
            _match.Step();
        }
        Assert.That(_world.Tick, Is.EqualTo(until - 1), "down at the end of its last tick: the next one walks through");
        Assert.That(Seen(TeamId.Team1).WallCount, Is.Zero);

        // In a match without the system that takes it down, it is not told past its time either.
        var bare = new World(16, seed: 5);
        bare.Terrain.Raise(null, new Vec2(110f, 64f), new Vec2(1f, 0f), 7f, 1f, 1, TeamId.Team1);
        new Match(bare, Array.Empty<ISimSystem>()).Step();
        var s = new Snapshot();
        s.Capture(bare, TeamId.Team1, Wire);
        Assert.That((bare.Terrain.Count, s.WallCount), Is.EqualTo((1, 0)));
    }

    [Test]
    public void The_other_side_is_told_only_of_a_wall_it_sees_some_part_of()
    {
        Vec2 at = new Vec2(110f, 64f);
        Unit watcher = Spawn(TeamId.Team2, at + new Vec2(0f, -30f));
        Raise(at, new Vec2(1f, 0f)); // from (110, 60.5) to (110, 67.5)
        for (int i = 0; i < 6; i++) _match.Step();
        Assert.That((Seen(TeamId.Team1).WallCount, Seen(TeamId.Team2).WallCount), Is.EqualTo((1, 0)), "nobody of Team 2 near");

        watcher.Position = at + new Vec2(0f, -13f); // 9.5 m from the near end, 13 m from the middle
        for (int i = 0; i < 6; i++) _match.Step();
        Assert.That((_world.Vision!.Sees(TeamId.Team2, at), _world.Vision.Sees(TeamId.Team2, at + new Vec2(0f, -3.5f)), _world.Vision.Sees(TeamId.Team2, at + new Vec2(0f, -1.75f))), Is.EqualTo((false, true, false)));
        Assert.That(Seen(TeamId.Team2).WallCount, Is.EqualTo(1));
        watcher.Position = at + new Vec2(0f, 13f); // and the other end
        for (int i = 0; i < 6; i++) _match.Step();
        Assert.That(Seen(TeamId.Team2).WallCount, Is.EqualTo(1));
    }

    // ---------------- The message ----------------

    [Test]
    public void Full_and_as_a_change_it_arrives_whole_and_standing_there_costs_nothing()
    {
        Snapshot none = Seen(TeamId.Team1);
        _match.Step();
        Snapshot stillNone = Seen(TeamId.Team1);
        Raise(new Vec2(110f, 64f), new Vec2(0.6f, 0.8f));
        Raise(new Vec2(90f, 64f), new Vec2(0f, 1f));
        _match.Step();
        Snapshot up = Seen(TeamId.Team1);
        Assert.That(up.WallCount, Is.EqualTo(2));
        for (int i = 0; i < 9; i++) _match.Step();
        Snapshot stands = Seen(TeamId.Team1);

        var back = new Snapshot();
        int bytes = Bytes(w => up.Write(w));
        Assert.That(back.TryRead(new BitReader(Buffer, bytes), Wire) && back.ContentEquals(up), Is.True, "in full");

        bytes = Bytes(w => up.WriteDelta(w, none));
        var changed = new Snapshot();
        Assert.That(changed.TryReadDelta(new BitReader(Buffer, bytes), none, Wire) && changed.ContentEquals(up), Is.True, "as a change");
        int quiet = Bytes(w => stillNone.WriteDelta(w, none));
        Assert.That(bytes - quiet, Is.InRange(20, 45), "two walls, once");

        bytes = Bytes(w => stands.WriteDelta(w, changed));
        Assert.That(back.TryReadDelta(new BitReader(Buffer, bytes), changed, Wire) && back.ContentEquals(stands), Is.True, "standing");
        Assert.That(bytes, Is.EqualTo(quiet));
        while (_world.Terrain.Count > 0) _match.Step();
        Snapshot gone = Seen(TeamId.Team1);
        bytes = Bytes(w => gone.WriteDelta(w, stands));
        Assert.That(back.TryReadDelta(new BitReader(Buffer, bytes), stands, Wire) && back.ContentEquals(gone), Is.True, "fallen");
        Assert.That(back.WallCount, Is.Zero);
        Assert.That(up.ContentEquals(stands), Is.False);
    }

    /// <summary>Two snapshots alike but for one thing about a wall are not alike, and the change is told.</summary>
    [TestCase("team")]
    [TestCase("place")]
    [TestCase("length")]
    [TestCase("thickness")]
    [TestCase("until")]
    public void Every_part_of_it_counts(string what)
    {
        Snapshot One(bool other)
        {
            OnTheMap();
            if (other) _match.Step();
            float x = other && what == "place" ? 110.02f : 110f;
            long until = other && what == "until" ? 201 : 200;
            _world.Terrain.Raise(_world.Navigation, new Vec2(x, 64f), new Vec2(1f, 0f), other && what == "length" ? 6.04f : 6f,
                other && what == "thickness" ? 1.02f : 1f, until, other && what == "team" ? TeamId.Neutral : TeamId.Team1);
            Unit eye = Spawn(TeamId.Team1, new Vec2(106f, 64f));
            for (int i = 0; i < 6; i++) _match.Step();
            return Seen(TeamId.Team1);
        }
        Snapshot was = One(false), now = One(true);
        Assert.That((was.WallCount, now.WallCount, now.Tick), Is.EqualTo((1, 1, was.Tick + 1)));
        int bytes = Bytes(w => now.WriteDelta(w, was));
        var back = new Snapshot();
        Assert.That(back.TryReadDelta(new BitReader(Buffer, bytes), was, Wire), Is.True);
        WallView a = back.Wall(0), b = now.Wall(0);
        Assert.That((a.Team, a.From, a.To, a.ThicknessCm, a.Until), Is.EqualTo((b.Team, b.From, b.To, b.ThicknessCm, b.Until)));
        WallView old = was.Wall(0);
        Assert.That((a.Team, a.From, a.To, a.ThicknessCm, a.Until), Is.Not.EqualTo((old.Team, old.From, old.To, old.ThicknessCm, old.Until)));
    }

    [Test]
    public void A_wall_that_is_none_is_refused()
    {
        Vec2 a = new Vec2(10f, 10f), b = new Vec2(10f, 16f);
        Assert.That(Forged(a, b, 100, 30), Is.True, "the forger writes a valid wall");
        Assert.That(Forged(a, a, 100, 30), Is.False, "no length");
        Assert.That(Forged(a, b, 0, 30), Is.False, "no thickness");
        Assert.That(Forged(a, b, uint.MaxValue, 30), Is.False, "too thick for a number");
        Assert.That(Forged(a, b, 100, 0), Is.False, "fallen already");
        Assert.That(Forged(a, b, 100, uint.MaxValue - 100), Is.True, "the last tick there is");
        Assert.That(Forged(a, b, 100, uint.MaxValue - 99), Is.False, "past it");
    }

    private static bool Forged(Vec2 from, Vec2 to, uint thickness, uint left)
    {
        var w = new BitWriter(Buffer);
        w.WriteBits((uint)MessageType.Snapshot, 8);
        w.WriteVarUInt(100);
        w.WriteBits(0, 16);
        w.WriteRanged(1, 1, 2);
        w.WriteRanged(0, 0, 3);
        w.WriteRanged(0, 0, 2);
        w.WriteBool(true);
        w.WriteBool(false);
        SnapshotNewsTests.WriteNoNews(w);
        w.WriteRanged(0, 0, Snapshot.MaxLanterns);
        w.WriteRanged(1, 0, Snapshot.MaxWalls);
        w.WriteRanged(1, 0, 2);
        foreach (float c in new[] { from.X, from.Y, to.X, to.Y })
            w.WriteQuantized(c, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
        w.WriteVarUInt(thickness);
        w.WriteBool(false);
        w.WriteVarUInt(left);
        w.WriteVarBits(0, 4); // no marks
        w.WriteVarBits(0, 4); // no strikes
        w.WriteVarBits(0, 4); // no casts
        w.WriteRanged(0, 0, Snapshot.MaxUnits);
        w.WriteRanged(0, 0, Snapshot.MaxProjectiles);
        w.WriteRanged(0, 0, Snapshot.MaxAreas);
        w.WriteRanged(0, 0, Snapshot.MaxClaimants);
        var s = new Snapshot();
        var walled = new World(16, seed: 5);
        walled.Terrain.Raise(null, from, new Vec2(1f, 0f), 7f, 1f, 50, TeamId.Team1);
        s.Capture(walled, TeamId.Team1, Wire); // a refused message leaves nothing of the one before it
        Assert.That(s.WallCount, Is.EqualTo(1));
        bool read = s.TryRead(new BitReader(Buffer, w.ByteCount), Wire);
        Assert.That(s.WallCount, Is.EqualTo(read ? 1 : 0));
        return read;
    }

    // ---------------- The client's ground ----------------

    /// <summary>Walls every which way: the client shuts the cells the server shuts, but for one now and then whose middle is on the edge to the centimetre.</summary>
    [Test]
    public void The_client_shuts_the_same_ground_and_opens_all_of_it_again()
    {
        var client = new ClientNavigation(Content);
        _world.Navigation = new ClientNavigation(Content).Grid; // with the structures' footprints, which MovePredictorTests holds to the server's
        Assert.That(Differing(client).Differ, Is.Zero, "to begin with");
        var random = new Random(8);
        int differ = 0, shut = 0, walls = 0;
        for (int round = 0; round < 60; round++)
        {
            int open = Differing(client).Open;
            int count = random.Next(1, 4);
            for (int i = 0; i < count; i++)
            {
                double angle = random.NextDouble() * 2 * Math.PI;
                walls += Raise(new Vec2(50f + 60f * (float)random.NextDouble(), 35f + 40f * (float)random.NextDouble()),
                    new Vec2((float)Math.Cos(angle), (float)Math.Sin(angle)), 5f + random.Next(7) * 0.5f, ticks: 3) ? 1 : 0;
            }
            Snapshot s = Seen(TeamId.Team1);
            Assert.That(client.UpdateWalls(s), Is.True);
            int revision = client.Grid.Revision;
            Assert.That(client.UpdateWalls(s), Is.False, "nothing new");
            Assert.That(client.Grid.Revision, Is.EqualTo(revision), "so routes are not planned again");
            (int d, int o) = Differing(client);
            differ += d;
            shut += open - o;
            while (_world.Terrain.Count > 0) _match.Step();
            Assert.That(client.UpdateWalls(Seen(TeamId.Team1)), Is.True);
            Assert.That(Differing(client).Differ, Is.Zero, "every cell open again");
        }
        TestContext.Progress.WriteLine($"WALLS {walls} walls shut {shut} cells; {differ} differ");
        Assert.That(shut, Is.GreaterThan(1500));
        Assert.That(differ, Is.LessThan(shut / 50));
        Assert.Throws<ArgumentNullException>(() => client.UpdateWalls(null!));
    }

    private (int Differ, int Open) Differing(ClientNavigation client)
    {
        NavGrid server = _world.Navigation!;
        int differ = 0, open = 0;
        for (int row = 0; row < server.Rows; row++)
            for (int col = 0; col < server.Columns; col++)
            {
                Vec2 c = server.CellCentre(col, row);
                if (server.IsOpen(c)) open++;
                if (client.Grid.IsOpen(c) != server.IsOpen(c)) differ++;
            }
        return (differ, open);
    }

    [Test]
    public void A_wall_that_moves_or_lasts_longer_replaces_the_one_before()
    {
        var client = new ClientNavigation(Content);
        Vec2 first = new Vec2(110f, 64f), second = new Vec2(100f, 64f);
        Raise(first, new Vec2(1f, 0f), ticks: 5);
        client.UpdateWalls(Seen(TeamId.Team1));
        Assert.That((client.Grid.IsOpen(first), client.Grid.IsOpen(second)), Is.EqualTo((false, true)));
        while (_world.Terrain.Count > 0) _match.Step();
        Raise(second, new Vec2(1f, 0f), ticks: 5);
        client.UpdateWalls(Seen(TeamId.Team1));
        Assert.That((client.Grid.IsOpen(first), client.Grid.IsOpen(second)), Is.EqualTo((true, false)), "one for one, in the same place in the list");
    }

    // ---------------- On screen ----------------

    [Test]
    public void The_scene_has_the_newest_snapshots_walls()
    {
        var field = new FieldScene(new EffectLooks(Content, Wire));
        var units = new UnitScene(new UnitLooks(Content, Wire));
        var history = new SnapshotHistory();
        history.Capture(_world, TeamId.Team1, Wire);
        _match.Step();
        Raise(new Vec2(110f, 64f), new Vec2(1f, 0f), ticks: 60);
        Snapshot newest = history.Capture(_world, TeamId.Team1, Wire);
        var interpolator = new SnapshotInterpolator();
        interpolator.Update(history, newest.Tick, newest.Tick - 1);
        units.Update(interpolator);
        field.Update(interpolator, units, newest);
        Assert.That(field.WallCount, Is.EqualTo(1), "before the moment drawn has come to it");
        SceneWall w = field.Wall(0);
        Assert.That((w.Team, w.Thickness, w.Left), Is.EqualTo((TeamId.Team1, 1f, 2f)));
        Assert.That(Vec2.Distance(w.From, new Vec2(110f, 60.5f)) + Vec2.Distance(w.To, new Vec2(110f, 67.5f)), Is.LessThan(0.02f));
        Assert.Throws<ArgumentOutOfRangeException>(() => field.Wall(1));
        field.Update(interpolator, units, null);
        Assert.That(field.WallCount, Is.Zero);
    }

    [Test]
    public void Telling_and_shutting_allocates_nothing()
    {
        var client = new ClientNavigation(Content);
        Raise(new Vec2(110f, 64f), new Vec2(0.6f, 0.8f));
        Snapshot with = Seen(TeamId.Team1), without = new Snapshot();
        var s = new Snapshot();
        var w = new BitWriter(Buffer);
        World empty = new World(16, seed: 5);
        without.Capture(empty, TeamId.Team1, Wire);
        void Once()
        {
            s.Capture(_world, TeamId.Team1, Wire);
            w.Reset();
            s.Write(w);
            client.UpdateWalls(with);
            client.UpdateWalls(without);
        }
        for (int i = 0; i < 50; i++) Once();
        // Once a run, at any round, the runtime itself takes up to 8 KB (4,000 rounds counted one by one: a single one,
        // anywhere in here). What the code allocates it allocates every time, so in the least of three as well.
        long least = long.MaxValue;
        for (int window = 0; window < 3; window++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 50; i++) Once();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.That(least, Is.Zero);
    }
}
