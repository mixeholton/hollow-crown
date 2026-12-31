using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Net;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>Playtest (10): who was killed is told from who is only out of sight, falls over and lies there a while.</summary>
public class FallenTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);
    private static readonly byte[] Buffer = new byte[64 * 1024];

    private static Unit Spawn(World world, TeamId team, float x, string archetype = "levy.footman", UnitRole role = UnitRole.Expendable)
    {
        Unit u = world.Units.Spawn(team, new Vec2(x, 10f), 0.45f);
        u.Archetype = archetype;
        u.Role = role;
        u.Stats.SetBase(StatId.MaxHealth, 100);
        u.RestoreFullHealth();
        return u;
    }

    private static void Kill(World world, Unit u) => world.Combat.Deal(null, u, DamageType.True, 1e6f);

    private static Match Bare(World world) => new Match(world, new ISimSystem[] { new DeathSystem() });

    private static UnitId[] Told(Snapshot s) => Enumerable.Range(0, s.FallenCount).Select(i => s.Fallen(i).Id).ToArray();

    [Test]
    public void The_log_keeps_the_Levies_and_monsters_that_were_killed()
    {
        var world = new World(16, seed: 1);
        Match match = Bare(world);
        Unit levy = Spawn(world, TeamId.Team2, 10), candle = Spawn(world, TeamId.Team2, 12, role: UnitRole.Device);
        Unit claimant = Spawn(world, TeamId.Team2, 14, "claimant.grael", UnitRole.Claimant), gone = Spawn(world, TeamId.Team2, 16);
        UnitId id = levy.Id;
        foreach (Unit u in new[] { levy, candle, claimant }) Kill(world, u);
        world.Units.Despawn(gone.Id);
        match.Step();
        Assert.That(world.Fallen.Count, Is.EqualTo(1), "not a candle, nor a Claimant who will be back, nor what was only taken away");
        Assert.That((world.Fallen[0].Id, world.Fallen[0].Tick), Is.EqualTo((id, world.Tick)));
        Assert.That(() => world.Fallen[1], Throws.InstanceOf<ArgumentOutOfRangeException>());
        match.Step();
        Assert.That(world.Fallen.Count, Is.EqualTo(1), "once");
    }

    [Test]
    public void A_full_log_lets_the_oldest_go()
    {
        var world = new World(256, seed: 1);
        Match match = Bare(world);
        var ids = Enumerable.Range(0, FallenLog.Capacity + 3).Select(i => Spawn(world, TeamId.Team2, i * 0.5f)).ToArray();
        UnitId[] all = ids.Select(u => u.Id).ToArray();
        foreach (Unit u in ids) Kill(world, u);
        match.Step();
        Assert.That(world.Fallen.Count, Is.EqualTo(FallenLog.Capacity));
        Assert.That((world.Fallen[0].Id, world.Fallen[FallenLog.Capacity - 1].Id), Is.EqualTo((all[3], all[^1])));
        var s = new Snapshot();
        s.Capture(world, TeamId.Team1, Wire);
        Assert.That(Told(s), Is.EqualTo(all.TakeLast(Snapshot.MaxFallen)), "with more than fit, the latest");
        var back = new Snapshot();
        var w = new BitWriter(Buffer);
        Assert.That(s.Write(w), Is.True);
        Assert.That(back.TryRead(new BitReader(Buffer, w.ByteCount), Wire), Is.True);
        Assert.That(back.ContentEquals(s), Is.True);
    }

    [Test]
    public void Only_who_saw_it_go_is_told_and_for_twelve_ticks()
    {
        var world = new World(16, seed: 1);
        Match match = Bare(world);
        for (int i = 0; i < 20; i++) match.Step();
        Unit seen = Spawn(world, TeamId.Team2, 10), unseen = Spawn(world, TeamId.Team2, 60);
        UnitId a = seen.Id, b = unseen.Id;
        world.Vision = null;
        Kill(world, seen);
        match.Step();
        long fell = world.Tick;
        var s = new Snapshot();
        for (int age = 0; age < Snapshot.FallenTicks; age++)
        {
            s.Capture(world, TeamId.Team1, Wire);
            Assert.That(Told(s), Is.EqualTo(new[] { a }), $"{age} ticks after");
            Assert.That(((long)s.Fallen(0).Tick, s.Fell(a, 0), s.Fell(b, 0)), Is.EqualTo((fell, true, false)));
            match.Step();
        }
        s.Capture(world, TeamId.Team1, Wire);
        Assert.That((s.FallenCount, s.Fell(a, 0)), Is.EqualTo((0, false)));
        Assert.That(() => s.Fallen(0), Throws.InstanceOf<ArgumentOutOfRangeException>());

        var hidden = new LoggedFall { SeenByTeam2 = true };
        Assert.That((hidden.SeenBy(TeamId.Team1), hidden.SeenBy(TeamId.Team2), hidden.SeenBy(TeamId.Neutral)), Is.EqualTo((false, true, false)));
        hidden = new LoggedFall { SeenByTeam1 = true };
        Assert.That((hidden.SeenBy(TeamId.Team1), hidden.SeenBy(TeamId.Team2)), Is.EqualTo((true, false)));
    }

    /// <summary>In a real match, both teams, every tick: a unit told as fallen was in sight until then, and is gone for good.</summary>
    [Test]
    public void In_a_match_every_Levy_seen_to_go_is_told_and_nobody_else()
    {
        var match = new LiveMatch(7);
        TeamId[] teams = { TeamId.Team1, TeamId.Team2 };
        const int Lag = 5;
        var sent = new Snapshot[2, Lag + 1];
        for (int t = 0; t < 2; t++) for (int k = 0; k <= Lag; k++) sent[t, k] = new Snapshot();
        var delta = new Snapshot();
        int fell = 0, hid = 0, unseen = 0;
        while (match.World.Tick < 6000)
        {
            if (match.World.Tick % 400 == 399) KillInTheDark(match.World);
            match.Step();
            long tick = match.World.Tick;
            for (int t = 0; t < 2; t++)
            {
                Snapshot now = sent[t, tick % (Lag + 1)], last = sent[t, (tick + Lag) % (Lag + 1)], old = sent[t, (tick + 1) % (Lag + 1)];
                now.Capture(match.World, teams[t], Wire);
                if (tick <= Lag) continue;
                for (int i = 0; i < last.Count; i++)
                {
                    if (last[i].Role != UnitRole.Expendable || Holds(now, last[i].Id)) continue;
                    bool lives = match.World.Units.TryGet(last[i].Id, out _);
                    Assert.That(now.Fell(last[i].Id, 0), Is.EqualTo(!lives), $"tick {tick}: {last[i].Id}");
                    if (lives) hid++;
                    else fell++;
                }
                for (int i = 0; i < now.FallenCount; i++) Assert.That(match.World.Units.TryGet(now.Fallen(i).Id, out _), Is.False);
                for (int i = 0; i < match.World.Fallen.Count; i++)
                    if (match.World.Fallen[i].Tick == tick && !match.World.Fallen[i].SeenBy(teams[t]))
                    {
                        unseen++;
                        Assert.That(now.Fell(match.World.Fallen[i].Id, 0), Is.False, "who did not see it is not told");
                    }

                var w = new BitWriter(Buffer);
                Assert.That(now.WriteDelta(w, old), Is.True);
                Assert.That(delta.TryReadDelta(new BitReader(Buffer, w.ByteCount), old, Wire), Is.True);
                Assert.That((delta.FallenCount, delta.ContentEquals(now)), Is.EqualTo((now.FallenCount, true)), $"tick {tick}");
            }
        }
        Assert.That((fell > 20, hid > 0, unseen > 0), Is.EqualTo((true, true, true)), $"{fell} fell, {hid} went out of sight, {unseen} fell unseen");
    }

    /// <summary>In lane somebody always looks on, so one is killed at home.</summary>
    private static void KillInTheDark(World world)
    {
        foreach (Unit u in world.Units)
            if (u.Role == UnitRole.Expendable && u.Team == TeamId.Team2 && !world.CanSee(TeamId.Team1, u))
            {
                Kill(world, u);
                return;
            }
    }

    private static bool Holds(Snapshot s, UnitId id)
    {
        for (int i = 0; i < s.Count; i++) if (s[i].Id == id) return true;
        return false;
    }

    private static int? Forged(uint tick, params int[] ages)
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
        SnapshotNewsTests.WriteEmptyNews(w);
        w.WriteRanged(0, 0, Sim.Scoring.MatchScore.MaxSeats);
        w.WriteRanged(0, 0, Snapshot.MaxPings);
        w.WriteRanged(0, 0, Snapshot.MaxJourneys);
        w.WriteVarBits((uint)ages.Length, 4);
        foreach (int age in ages)
        {
            w.WriteRanged(age, 0, Snapshot.FallenTicks - 1);
            w.WriteRanged(1, 0, Snapshot.MaxUnits - 1);
            w.WriteVarUInt(1);
        }
        w.WriteRanged(0, 0, Snapshot.MaxLanterns);
        w.WriteRanged(0, 0, Snapshot.MaxWalls);
        w.WriteVarBits(0, 4); // no marks
        w.WriteVarBits(0, 4);
        w.WriteVarBits(0, 4);
        w.WriteRanged(0, 0, Snapshot.MaxUnits);
        w.WriteRanged(0, 0, Snapshot.MaxProjectiles);
        w.WriteRanged(0, 0, Snapshot.MaxAreas);
        w.WriteRanged(0, 0, Snapshot.MaxClaimants);
        var s = new Snapshot();
        return s.TryRead(new BitReader(Buffer, w.ByteCount), Wire) ? s.FallenCount : null;
    }

    [Test]
    public void Forged_falls_are_refused()
    {
        Assert.That(Forged(100, 11, 3, 3, 0), Is.EqualTo(4));
        Assert.That(Forged(100, 3, 4), Is.Null, "out of order");
        Assert.That(Forged(2, 2), Is.EqualTo(1));
        Assert.That(Forged(2, 3), Is.Null, "before the match");
        Assert.That(Forged(100, new int[Snapshot.MaxFallen]), Is.EqualTo(Snapshot.MaxFallen));
        Assert.That(Forged(100, new int[Snapshot.MaxFallen + 1]), Is.Null, "more than there can be");
    }

    // ---------------------------------------------------------------- as drawn

    [Test]
    public void The_scene_says_who_of_the_gone_was_killed()
    {
        var world = new World(16, seed: 1);
        Match match = Bare(world);
        Unit levy = Spawn(world, TeamId.Team2, 10), other = Spawn(world, TeamId.Team2, 12);
        UnitId a = levy.Id, b = other.Id;
        var history = new SnapshotHistory();
        var now = new SnapshotInterpolator();
        var scene = new UnitScene(new UnitLooks(Content, Wire));
        void Draw()
        {
            history.Capture(world, TeamId.Team1, Wire);
            Assert.That(now.Update(history, (uint)world.Tick, world.Tick), Is.True);
            scene.Update(now);
        }
        other.Shields.Add(world.NewModifierSource(), 30f, 1000);
        match.Step();
        Draw();
        Assert.That((scene.Count, scene.GoneCount), Is.EqualTo((2, 0)));
        Assert.That((scene[0].Life, scene[1].Life), Is.EqualTo((100, 130)), "its shield as well");
        Kill(world, levy);
        world.Units.Despawn(b); // to the drawer no other than one gone into the dark
        for (int i = 0; i < 5; i++) match.Step(); // four snapshots missed
        Draw();
        var gone = Enumerable.Range(0, scene.GoneCount).ToDictionary(scene.Gone, scene.GoneFell);
        Assert.That(gone, Is.EquivalentTo(new[] { new System.Collections.Generic.KeyValuePair<UnitId, bool>(a, true), new(b, false) }));
        Assert.That(() => scene.GoneFell(2), Throws.InstanceOf<ArgumentOutOfRangeException>());
        match.Step();
        Draw();
        Assert.That(scene.GoneCount, Is.Zero, "once");
    }

    [Test]
    public void It_topples_lies_there_and_sinks()
    {
        Assert.That((Topple.Tilt(-1), Topple.Tilt(0), Topple.Sunk(0), Topple.Shown(0)), Is.EqualTo((0f, 0f, 0f, true)));
        float last = 0f, step = 0f;
        for (int i = 1; i <= 9; i++) // quicker and quicker
        {
            float tilt = Topple.Tilt(i * Topple.TopplesSeconds / 9.0);
            Assert.That(tilt - last, Is.GreaterThan(step - 1e-4f));
            (step, last) = (tilt - last, tilt);
        }
        Assert.That(last, Is.EqualTo(1f).Within(1e-3f));
        Assert.That(Topple.Tilt(Topple.TopplesSeconds + 0.125), Is.InRange(0.9f, 0.97f), "a small bounce");
        Assert.That(Topple.Tilt(Topple.TopplesSeconds + 0.3), Is.EqualTo(1f));
        double lain = Topple.TopplesSeconds + Topple.LiesSeconds;
        Assert.That((Topple.Sunk(lain - 0.01), Topple.Tilt(lain)), Is.EqualTo((0f, 1f)));
        Assert.That(Topple.Sunk(lain + Topple.SinksSeconds / 2), Is.EqualTo(0.5f).Within(1e-3f));
        Assert.That(Topple.Shown(lain + Topple.SinksSeconds - 0.01), Is.True);
        Assert.That((Topple.Sunk(lain + 9), Topple.Shown(lain + Topple.SinksSeconds + 0.01)), Is.EqualTo((1f, false)));
        Assert.That(Topple.Sunk(lain + 1, 1.45f), Is.Zero, "one whose own fall takes longer");
        Assert.That((Topple.Sunk(double.PositiveInfinity), Topple.Shown(double.PositiveInfinity)), Is.EqualTo((1f, false)), "fallen before anybody looked");
    }
}
