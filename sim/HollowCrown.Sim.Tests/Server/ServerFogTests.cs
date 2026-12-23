using System.Collections.Generic;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using static HollowCrown.Sim.Tests.Server.MatchServerTests;

namespace HollowCrown.Sim.Tests.Server;

/// <summary>
/// Interest management end to end (docs/BLUEPRINT.md §3): everything a client decodes from what the server sent it,
/// deltas included, every tick of a bot match, checked against what its team could see at that tick. The rules are
/// re-applied here from the world itself (CanSee, the vision grid), not taken from the snapshot code.
/// </summary>
public class ServerFogTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    /// <summary>What went wrong, if anything; counts what was checked so a vacuous pass shows.</summary>
    private sealed class Leaks
    {
        public readonly List<string> Found = new List<string>();
        public MatchResult Result;
        public long EndTick;
        public long Units, Enemies, Shots, EnemyShots, Areas, EnemyAreas, Privates, CarriedCrowns;
        public readonly Dictionary<CrownStatus, long> Crown = new Dictionary<CrownStatus, long>();

        public void Add(string what)
        {
            if (Found.Count < 20) Found.Add(what);
        }
    }

    private static Dictionary<int, Projectile> ShotsBySlot(World world)
    {
        var all = new Dictionary<int, Projectile>();
        foreach (Projectile p in world.Projectiles) all[p.Slot] = p;
        return all;
    }

    private static Dictionary<int, GroundArea> AreasBySlot(World world)
    {
        var all = new Dictionary<int, GroundArea>();
        foreach (GroundArea a in world.Areas) all[a.Slot] = a;
        return all;
    }

    private static bool Seen(World world, TeamId team, UnitId id) =>
        id.IsNone || world.Units.TryGet(id, out Unit? u) && (u.Team == team || world.CanSee(team, u));

    private static void Check(World world, TeamId team, Snapshot s, Leaks leaks)
    {
        string at = $"tick {s.Tick} team {(int)team}";
        if (s.Team != team) leaks.Add($"{at}: got team {(int)s.Team}'s snapshot");
        for (int i = 0; i < s.Count; i++)
        {
            UnitView v = s[i];
            leaks.Units++;
            if (!world.Units.TryGet(v.Id, out Unit? u))
            {
                leaks.Add($"{at}: unit {v.Id} is not in the world");
                continue;
            }
            if (u.Team == team) continue;
            leaks.Enemies++;
            if (!world.CanSee(team, u)) leaks.Add($"{at}: unit {v.Id} ({u.Archetype}, team {(int)u.Team}) is sent but not seen");
        }
        for (int i = 0; i < s.PrivateCount; i++)
        {
            leaks.Privates++;
            UnitView owner = s[s.Private(i).View];
            if (owner.Team != team || owner.Role != UnitRole.Claimant) leaks.Add($"{at}: private block on {owner.Id} (team {(int)owner.Team})");
        }
        Dictionary<int, Projectile> shots = ShotsBySlot(world);
        for (int i = 0; i < s.ProjectileCount; i++)
        {
            ProjectileView v = s.Projectile(i);
            leaks.Shots++;
            if (!shots.TryGetValue(v.Slot, out Projectile? p))
            {
                leaks.Add($"{at}: shot {v.Slot} is not flying");
                continue;
            }
            if (p.Team == team) continue;
            leaks.EnemyShots++;
            if (world.Vision != null && !world.Vision.Sees(team, p.Position)) leaks.Add($"{at}: shot {v.Slot} is sent but where it is is not seen");
            if (!Seen(world, team, v.Source)) leaks.Add($"{at}: shot {v.Slot} names an unseen caster");
            if (!Seen(world, team, v.Target)) leaks.Add($"{at}: shot {v.Slot} names an unseen target");
        }
        Dictionary<int, GroundArea> areas = AreasBySlot(world);
        for (int i = 0; i < s.AreaCount; i++)
        {
            AreaView v = s.Area(i);
            leaks.Areas++;
            if (!areas.TryGetValue(v.Slot, out GroundArea? a))
            {
                leaks.Add($"{at}: area {v.Slot} is not on the ground");
                continue;
            }
            if (a.Team == team) continue;
            leaks.EnemyAreas++;
            if (world.Vision != null && !world.Vision.Sees(team, a.Center)) leaks.Add($"{at}: area {v.Slot} is sent but its centre is not seen");
            if (!Seen(world, team, v.Source)) leaks.Add($"{at}: area {v.Slot} names an unseen caster");
        }
        leaks.Crown[s.CrownStatus] = leaks.Crown.GetValueOrDefault(s.CrownStatus) + 1;
        if (!s.CrownCarrier.IsNone)
        {
            leaks.CarriedCrowns++;
            if (!Seen(world, team, s.CrownCarrier)) leaks.Add($"{at}: the Crown's wearer is named but not seen");
        }
    }

    /// <summary>
    /// A Medium 5v5 on the server, bots in eight seats and a test client in one seat of each team (their Claimants
    /// stand idle: the other eight do the fighting). Each tick both clients acknowledge, the server ticks, and what
    /// each decoded is checked against the world.
    /// </summary>
    private static Leaks Play(long ticks, BotProfile? profile = null)
    {
        var transport = new MemoryTransport();
        var options = new ServerOptions { RecordReplay = false };
        if (profile != null) options.Bots = (u, seat, phase) => new UtilityBot(u, seat, phase, profile);
        var server = new MatchServer(Content, Lineups.Draw(5, 4), transport, options);
        var one = new TestClient(server, transport, 1);
        var two = new TestClient(server, transport, 2);
        one.Hello(TeamId.Team1, 4);
        two.Hello(TeamId.Team2, 4);
        var leaks = new Leaks();
        while (server.World.Tick < ticks && !server.IsOver)
        {
            one.Send();
            two.Send();
            server.Tick();
            one.Pump();
            two.Pump();
            uint tick = (uint)server.World.Tick;
            if (one.History.TryGet(tick, out Snapshot a)) Check(server.World, TeamId.Team1, a, leaks);
            if (two.History.TryGet(tick, out Snapshot b)) Check(server.World, TeamId.Team2, b, leaks);
            transport.Sent.Clear();
            one.Rewind();
            two.Rewind();
        }
        leaks.Result = server.World.Result;
        leaks.EndTick = server.World.Tick;
        Assert.That((one.Undecoded, two.Undecoded), Is.EqualTo((0, 0)));
        Assert.That(one.Deltas + two.Deltas, Is.GreaterThan(leaks.EndTick * 1.9), "the check ran on delta-decoded snapshots");
        return leaks;
    }

    private static void Report(Leaks leaks)
    {
        TestContext.Out.WriteLine($"checked {leaks.Units} units ({leaks.Enemies} enemies), {leaks.Shots} shots ({leaks.EnemyShots} enemy), " +
            $"{leaks.Areas} areas ({leaks.EnemyAreas} enemy), {leaks.Privates} private blocks, {leaks.CarriedCrowns} carried Crowns; " +
            $"Crown {string.Join(", ", System.Linq.Enumerable.Select(leaks.Crown, kv => $"{kv.Key} {kv.Value}"))}; result {leaks.Result} at tick {leaks.EndTick}");
        Assert.That(leaks.Found, Is.Empty, string.Join("\n", leaks.Found));
        Assert.That(leaks.Enemies, Is.GreaterThan(0), "enemies were seen at all");
    }

    [Test]
    public void Six_minutes_through_the_server_show_each_team_only_what_it_sees()
    {
        Leaks leaks = Play(6 * 1800);
        Report(leaks);
        Assert.That(leaks.EnemyShots, Is.GreaterThan(0), "an enemy shot was seen");
    }

    [Test, Category(BotMatchTests.FullMatch)]
    public void A_whole_match_through_the_server_shows_each_team_only_what_it_sees()
    {
        // Hard bots that go for the Crown (by default neither tier does: it lost more than it won), so it is worn.
        Leaks leaks = Play(60 * 1800, BotProfile.Hard.ContestingTheCrown());
        Report(leaks);
        Assert.That(leaks.EnemyAreas, Is.GreaterThan(0));
        Assert.That(leaks.CarriedCrowns, Is.GreaterThan(0), "the Crown was worn and its wearer named");
    }
}
