using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Commands;
using HollowCrown.Server;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Bots;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

public class ClientBotTests
{
    private static GameContent Content => MatchFactoryTests.Content();
    private static WireContent? _wire;
    private static WireContent Wire => _wire ??= new WireContent(Content);

    private static readonly TeamId[] Teams = { TeamId.Team1, TeamId.Team2 };
    private readonly byte[] _buffer = new byte[64 * 1024];
    private readonly Snapshot _sent = new Snapshot();
    private readonly Snapshot[] _backs = { new Snapshot(), new Snapshot() };

    /// <summary>What <paramref name="team"/>'s client receives this tick: the server's snapshot, written and read.</summary>
    private Snapshot Received(World world, int team)
    {
        _sent.Capture(world, Teams[team], Wire);
        var writer = new BitWriter(_buffer);
        Assert.That(_sent.Write(writer), Is.True);
        Assert.That(_backs[team].TryRead(new BitReader(_buffer, writer.ByteCount), Wire), Is.True);
        return _backs[team];
    }

    private static List<Unit> Units(World world)
    {
        var all = new List<Unit>();
        foreach (Unit u in world.Units) all.Add(u);
        return all;
    }

    private static TeamId TeamOf(MatchSession s, IBot bot) => s.Team1.Any(u => u.Id == bot.Unit) ? TeamId.Team1 : TeamId.Team2;

    private static ClientBot[] Clients(MatchSession s, IBot[] bots) =>
        bots.Select(b => new ClientBot(b, Content, Wire, TeamOf(s, b))).ToArray();

    /// <summary>One tick played by clients alone: each thinks on its team's snapshot and its commands go to the server.</summary>
    private long Tick(MatchSession s, ClientBot[] clients, bool measure = false)
    {
        Snapshot one = Received(s.World, 0), two = Received(s.World, 1);
        long allocated = 0;
        for (int i = 0; i < clients.Length; i++)
        {
            Snapshot mine = clients[i].View.Team == TeamId.Team1 ? one : two;
            long before = measure ? GC.GetAllocatedBytesForCurrentThread() : 0;
            CommandQueue commands = clients[i].Think(mine);
            if (measure) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            for (int c = 0; c < commands.Count; c++) Assert.That(s.World.Commands.Enqueue(in commands[c]), Is.True);
        }
        s.Match.Step();
        return allocated;
    }

    /// <summary>The server bots' own opening (BotMatchTests), with every bot a client that sees only its snapshots.</summary>
    [Test]
    public void In_the_first_ninety_seconds_every_snapshot_only_bot_shops_learns_and_walks_out()
    {
        var (s, bots) = BotMatchTests.Seat(5, seed: 4, BotMatchTests.Utility);
        ClientBot[] clients = Clients(s, bots);
        while (s.World.Tick < 90 * 30) Tick(s, clients);
        foreach (Unit u in s.Team1.Concat(s.Team2))
        {
            Assert.That(Enumerable.Range(0, Sim.Items.Inventory.Slots).Any(i => u.Regalia[i] != null), Is.True, $"{u} bought something");
            Assert.That(u.SkillPoints, Is.EqualTo(0), $"{u} spent its points");
            Assert.That(Vec2.Distance(u.Position, u.RespawnPoint), Is.GreaterThan(20f), $"{u} left the fountain");
        }
        foreach (ClientBot c in clients)
        {
            Assert.That(c.Snapshots, Is.EqualTo(90 * 30), $"{c.Bot.Unit}: a snapshot every tick");
            Assert.That(c.Now, Is.EqualTo(90 * 30 - 1), $"{c.Bot.Unit}: its clock is the last snapshot's");
        }
    }

    /// <summary>
    /// Snapshot-only bots play a Medium 5v5: within seven minutes everybody has levels to show for it, and to
    /// its end a team wins in under an hour with both teams losing Claimants and structures; after the opening the
    /// clients allocate nothing. (Whether anybody falls so early is the line-up's luck while no bot leaves its place to
    /// help another, so that is asked of the whole match alone.)
    /// </summary>
    [TestCase(12_000, false)]
    [TestCase(108_000, true, Category = "FullMatch")]
    public void Snapshot_only_bots_play_a_match(int ticks, bool toTheEnd)
    {
        var (s, bots) = BotMatchTests.Seat(5, seed: 9, BotMatchTests.Utility);
        ClientBot[] clients = Clients(s, bots);
        int structures = Units(s.World).Count(u => u.Role == UnitRole.Structure && !u.IsDead);
        var structuresOf = Teams.ToDictionary(t => t, t => Units(s.World).Count(u => u.Role == UnitRole.Structure && !u.IsDead && u.Team == t));
        var deaths = Teams.ToDictionary(t => t, _ => 0);
        var wasDead = new Dictionary<UnitId, bool>();
        long allocated = 0;
        while (s.World.Tick < ticks && !s.World.IsOver)
        {
            allocated += Tick(s, clients, measure: s.World.Tick >= 30 * 30);
            foreach (Unit u in s.Team1.Concat(s.Team2))
            {
                if (u.IsDead && !wasDead.GetValueOrDefault(u.Id)) deaths[u.Team]++;
                wasDead[u.Id] = u.IsDead;
            }
        }
        long issued = clients.Sum(c => c.Issued);
        TestContext.Out.WriteLine($"{s.World.Tick / 30 / 60.0:F1} min, {s.World.Result}, deaths {deaths[TeamId.Team1]}-{deaths[TeamId.Team2]}, " +
                                  $"structures left {Units(s.World).Count(u => u.Role == UnitRole.Structure && !u.IsDead)}/{structures}, {issued} commands");
        Assert.That(allocated, Is.EqualTo(0), "the clients allocate nothing per tick");
        foreach (Unit u in s.Team1.Concat(s.Team2))
            Assert.That(u.Stats.Level, Is.GreaterThanOrEqualTo(3), $"{u}");
        foreach (TeamId t in Teams)
        {
            if (!toTheEnd) continue;
            Assert.That(deaths[t], Is.GreaterThan(0), $"{t}'s Claimants fell");
            Assert.That(Units(s.World).Count(u => u.Role == UnitRole.Structure && !u.IsDead && u.Team == t), Is.LessThan(structuresOf[t]), $"{t} lost a structure");
        }
        if (toTheEnd)
        {
            Assert.That(s.World.IsOver, Is.True, "the match ended within an hour");
            Assert.That(s.World.Result, Is.Not.EqualTo(MatchResult.Draw));
        }
    }

    private static bool Same(in Command a, in Command b) =>
        a.Type == b.Type && a.Unit == b.Unit && a.Target == b.Target && a.Slot == b.Slot && Vec2.Distance(a.Point, b.Point) <= 1f;

    /// <summary>
    /// The server bots play 15 minutes; beside each, its twin thinks on its team's snapshots alone. Where either
    /// issues commands, the twin's are the server bot's (the same kinds, units, targets and slots, points within a
    /// metre) on most of those ticks, and its team brain's plan (duty, push lane, Gaoler pit) is the server's on all
    /// but a few: what a client is shown is enough to play as the server plays. Bounds below what was measured.
    /// </summary>
    [Test]
    public void A_snapshot_only_twin_mostly_issues_what_the_server_bot_issues()
    {
        // Of the 32 line-ups the one whose teams plan first, at 9:30; most start after 13:00, some after the test's end.
        const ulong Seed = 9;
        var (s, bots) = BotMatchTests.Seat(5, Seed, BotMatchTests.Utility);
        var (_, twins) = BotMatchTests.Seat(5, Seed, BotMatchTests.Utility); // the same ids, seats and phases
        ClientBot[] clients = Clients(s, twins);
        var queue = new CommandQueue(256);
        var driver = new BotDriver(s.World, bots, queue);
        var server = new List<Command>();
        int busy = 0, agreed = 0, planned = 0, planSame = 0, bottick = 0, partings = 0;
        long parted = -2;
        var kinds = new HashSet<CommandType>();
        while (s.World.Tick < 27_000 && !s.World.IsOver)
        {
            Snapshot one = Received(s.World, 0), two = Received(s.World, 1);
            queue.Clear();
            driver.Think();
            for (int i = 0; i < clients.Length; i++)
            {
                CommandQueue mine = clients[i].Think(clients[i].View.Team == TeamId.Team1 ? one : two);
                TeamBrain theirs = driver.Brain(clients[i].View.Team), ours = clients[i].Team;
                Duty duty = theirs.DutyOf(twins[i].Unit);
                bottick++;
                if (duty != Duty.Lane) planned++;
                if (ours.DutyOf(twins[i].Unit) == duty && ours.PushLane == theirs.PushLane && ours.MonsterPit == theirs.MonsterPit) planSame++;
                else if (parted != s.World.Tick)
                {
                    if (parted != s.World.Tick - 1) partings++;
                    parted = s.World.Tick;
                }
                server.Clear();
                for (int c = 0; c < queue.Count; c++) if (queue[c].Unit == twins[i].Unit) server.Add(queue[c]);
                if (server.Count == 0 && mine.Count == 0) continue;
                busy++;
                bool same = server.Count == mine.Count;
                for (int c = 0; same && c < mine.Count; c++) same = Same(server[c], mine[c]);
                if (!same) continue;
                agreed++;
                for (int c = 0; c < mine.Count; c++) kinds.Add(mine[c].Type);
            }
            for (int c = 0; c < queue.Count; c++) s.World.Commands.Enqueue(in queue[c]);
            s.Match.Step();
        }
        double share = (double)agreed / busy;
        TestContext.Out.WriteLine($"agreed on {agreed} of {busy} busy bot-ticks ({share:P1}); kinds {string.Join(",", kinds)}; " +
                                  $"plans the same on {planSame} of {bottick} bot-ticks, {planned} off the lane");
        Assert.That(busy, Is.GreaterThan(3000));
        Assert.That(planned, Is.GreaterThan(5000), "plans that take bots off their lanes");
        // It is told health and places rounded, so a plan right on an edge may part them; and whoever is sent, goes on.
        // Over 16 line-ups they part 2 to 11 times and agree on 94 % or more; with health read 2 % too low, on 87 % or less.
        Assert.That(partings, Is.LessThanOrEqualTo(12), "its team brain plans as the server's");
        Assert.That(bottick - planSame, Is.LessThan(bottick / 200));
        Assert.That(share, Is.GreaterThan(0.93));
        Assert.That(kinds, Is.SupersetOf(new[] { CommandType.Move, CommandType.Attack, CommandType.Cast, CommandType.Buy, CommandType.LevelUp }));
    }

    [Test]
    public void It_knows_nothing_and_does_nothing_before_its_first_snapshot()
    {
        var (s, bots) = BotMatchTests.Seat(1, seed: 4, BotMatchTests.Utility);
        var client = new ClientBot(bots[0], Content, Wire, TeamOf(s, bots[0]));
        for (int i = 0; i < 40; i++) Assert.That(client.Think((Snapshot?)null).Count, Is.EqualTo(0));
        Assert.That(client.Think(new Snapshot()).Count, Is.EqualTo(0), "an empty snapshot is no snapshot");
        Assert.That((client.Now, client.Snapshots, client.Issued), Is.EqualTo((0L, 0L, 0L)));
        Assert.That(client.Think(Received(s.World, 0)).Count, Is.GreaterThan(0), "at the first it shops and learns");
    }

    /// <summary>
    /// Its clock counts on by one with no newer snapshot (a lost or repeated one), jumps to a newer snapshot's
    /// tick, and never goes back for a late one; meanwhile it keeps thinking on what it last saw.
    /// </summary>
    [Test]
    public void Its_clock_counts_on_between_snapshots_and_never_goes_back()
    {
        var (s, bots) = BotMatchTests.Seat(1, seed: 4, BotMatchTests.Utility);
        TeamId team = TeamOf(s, bots[0]);
        int index = team == TeamId.Team1 ? 0 : 1;
        var client = new ClientBot(bots[0], Content, Wire, team);
        var at = new Snapshot[12];
        for (int i = 0; i < at.Length; i++)
        {
            Received(s.World, index);
            at[i] = Copy(_backs[index]);
            s.Match.Step();
        }
        client.Think(at[0]);
        Assert.That(client.Now, Is.EqualTo(at[0].Tick));
        client.Think((Snapshot?)null);
        client.Think(at[0]); // repeated: the session's latest until a newer one comes
        client.Think((Snapshot?)null);
        Assert.That((client.Now, client.Snapshots), Is.EqualTo((at[0].Tick + 3, 1L)));
        client.Think(at[2]); // older than the clock, newer than the view: taken, the clock still on
        Assert.That((client.Now, client.View.Tick, client.Snapshots), Is.EqualTo((at[0].Tick + 4, at[2].Tick, 2L)));
        client.Think(at[1]); // older than the view: dropped
        Assert.That((client.Now, client.View.Tick, client.Snapshots), Is.EqualTo((at[0].Tick + 5, at[2].Tick, 2L)));
        client.Think(at[11]); // newer than the clock: it jumps
        Assert.That((client.Now, client.View.Tick, client.Snapshots), Is.EqualTo((at[11].Tick, at[11].Tick, 3L)));
        long issued = client.Issued;
        for (int i = 0; i < 60; i++) client.Think((Snapshot?)null);
        Assert.That(client.Now, Is.EqualTo(at[11].Tick + 60));
        Assert.That(client.Issued, Is.GreaterThan(issued), "it keeps thinking on what it last saw");
    }

    private Snapshot Copy(Snapshot snapshot)
    {
        var writer = new BitWriter(_buffer);
        Assert.That(snapshot.Write(writer), Is.True);
        var copy = new Snapshot();
        Assert.That(copy.TryRead(new BitReader(_buffer, writer.ByteCount), Wire), Is.True);
        return copy;
    }

    [Test]
    public void Another_teams_snapshot_Claimant_or_perception_or_no_bot_is_refused()
    {
        var (s, bots) = BotMatchTests.Seat(1, seed: 4, BotMatchTests.Utility);
        var client = new ClientBot(bots[0], Content, Wire, TeamOf(s, bots[0]));
        int other = TeamOf(s, bots[0]) == TeamId.Team1 ? 1 : 0;
        Assert.Throws<ArgumentException>(() => client.Think(Received(s.World, other)));
        Assert.Throws<ArgumentNullException>(() => new ClientBot(null!, Content, Wire, TeamId.Team1));
        Assert.Throws<ArgumentNullException>(() => new ClientBot(bots[0], null!, Wire, TeamId.Team1));
        Assert.Throws<ArgumentNullException>(() => client.Think((ClientSession)null!));
        var enemy = new Chatty { Unit = (TeamOf(s, bots[0]) == TeamId.Team1 ? s.Team2 : s.Team1)[0].Id };
        var lost = new ClientBot(enemy, Content, Wire, TeamOf(s, bots[0]));
        Assert.That((lost.Think(Received(s.World, 1 - other)).Count, enemy.Thoughts), Is.EqualTo((0, 0L)), "an enemy Claimant is not its own");
        Assert.Throws<ArgumentException>(() => new ClientPerception(Content, Wire, TeamId.Team1)
            .Fill(new ClientMatchView(Content, Wire, TeamId.Team1), new TeamPerception(TeamId.Team2, Snapshot.MaxUnits)));
    }
    /// <summary>Stops its Claimant <see cref="Count"/> times a think.</summary>
    private sealed class Chatty : IBot
    {
        public UnitId Unit { get; set; }
        public int ReactionTicks => 0;
        public int Count = 3;
        public long Thoughts;

        public void Think(BotContext context)
        {
            Thoughts++;
            for (int i = 0; i < Count; i++) context.Commands.Enqueue(Command.Stop(Unit));
        }
    }

    /// <summary>
    /// Over a session it thinks on the session's latest snapshot and queues its commands for the next input: none
    /// before the first snapshot, all of them while joined (those past a frame's room refused), and none, every one
    /// refused, once the connection is down even with a snapshot in hand.
    /// </summary>
    [Test]
    public void Over_a_session_its_commands_go_to_the_next_input_while_joined()
    {
        var loop = new Loopback();
        var server = new MatchServer(Content, MatchConfig.Standard(1, 3), loop, new ServerOptions { Bots = null });
        loop.Server = server;
        ClientSession session = loop.Join(TeamId.Team1, 0);
        var bot = new Chatty();
        var client = new ClientBot(bot, Content, Wire, TeamId.Team1);
        Assert.That((client.Think(session), bot.Thoughts, session.Queued), Is.EqualTo((0, 0L, 0)), "nothing before the first snapshot");
        for (int i = 0; i < 3 && session.Latest == null; i++)
        {
            loop.Pump();
            server.Tick();
            loop.Pump();
        }
        Assert.That((session.State, session.Latest), Is.EqualTo((ClientState.Joined, session.Latest)).And.Not.Null);
        bot.Unit = session.Claimant;
        Assert.That((client.Think(session), bot.Thoughts, session.Queued), Is.EqualTo((0, 1L, 3)));
        bot.Count = ClientInput.MaxCommandsPerFrame;
        Assert.That((client.Think(session), session.Queued), Is.EqualTo((3, ClientInput.MaxCommandsPerFrame)), "a full frame refuses the rest");
        Assert.That(session.SendInput(), Is.True);
        session.OnDisconnected(null, 0);
        Assert.That((client.Think(session), bot.Thoughts), Is.EqualTo((ClientInput.MaxCommandsPerFrame, 3L)), "down: it thinks, nothing is taken");
    }
}
