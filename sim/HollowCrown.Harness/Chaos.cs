using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Harness
{
    public sealed class ChaosOptions
    {
        public int TeamSize = 5;
        public ulong Seed = 4;
        public string Bots = "medium";
        /// <summary>Mean one-way delay, each way, in milliseconds of match time.</summary>
        public int LatencyMs = 75;
        /// <summary>The one-way delay varies by up to this much either side.</summary>
        public int JitterMs = 15;
        public int LossPercent = 5;
        /// <summary>
        /// Match time per wall time: 1 is real time. At N the server ticks N times as often and the link's delays are
        /// cut by N, so a delay is the same number of ticks (the library's own resend timers are not scaled).
        /// </summary>
        public int Speed = 1;
        /// <summary>Stop after this many ticks (0: play to a winner, at most an hour).</summary>
        public long Ticks;
        public int JoinTimeoutMs = 10_000;
        /// <summary>
        /// Every this many ticks one client's connection drops (0: none), in seat order, turn about: a hang-up that
        /// comes back after <see cref="ReconnectAfterTicks"/>, or a silent loss of its socket that comes back at once
        /// from a new one (the server meets the token before it sees the old connection time out).
        /// </summary>
        public int DropEveryTicks;
        public int ReconnectAfterTicks = 30;
        /// <summary>
        /// A client that hangs up after this tick stays away until the match ends (0: every one comes back). The
        /// server closes an ended match to newcomers, so one still away then is told the match is over.
        /// </summary>
        public long ReturnUntilTick;
        /// <summary>
        /// Who plays the clients: <see cref="RelayBots"/> thinking on the server's world (false), or
        /// <see cref="SnapshotBots"/> thinking on each client's snapshots alone (true).
        /// </summary>
        public bool FromSnapshots;
    }

    /// <summary>What a chaos run saw, and every way it went wrong.</summary>
    public sealed class ChaosReport
    {
        public MatchResult Result;
        public long EndTick;
        public TimeSpan Wall;
        /// <summary>Commands the bots issued; each is relayed, offline or unsent.</summary>
        public long Issued;
        /// <summary>Snapshot bots played the clients (else relay bots).</summary>
        public bool FromSnapshots;
        public long Relayed, Recorded, LateCommands;
        /// <summary>Connections dropped on purpose, sessions that came back, frames given up on coming back, commands issued while offline.</summary>
        public long Drops, Reconnects, FramesLost, Offline;
        /// <summary>Clients away when the match ended: each tried to come back and was told the match is over.</summary>
        public int EndedAway;
        /// <summary>Of those, the ones still on their way back (hung up before <see cref="ChaosOptions.ReturnUntilTick"/>, or lost their socket).</summary>
        public int EndedReturning;
        /// <summary>Clients in the match; per-client figures divide by it. Stops the server ordered for dropped clients.</summary>
        public int Clients = 1;
        public long ServerCommands;
        /// <summary>The server's bandwidth summary, a line for all clients and one per client (BandwidthLog.Final).</summary>
        public List<string> Bandwidth = new List<string>();
        /// <summary>Payload bytes per second down: the mean over every client, the highest client 95th percentile, the worst second.</summary>
        public double MeanDownBytes;
        public int P95DownBytes, WorstDownBytes;
        public long InputsSent, InputsAccepted, InputsRefused, CommandsDropped;
        /// <summary>Input frames the clients made, the server applied, and the server saw again (resends).</summary>
        public long Frames, FramesApplied, FramesRepeated, FramesDeferred;
        /// <summary>Frames and commands held by clients away at the end, which the match ended before they could send.</summary>
        public long FramesHeldAway, CommandsHeldAway;
        public long FullSnapshots, Deltas, SnapshotsDropped, BytesReceived;
        /// <summary>Snapshots the server sent reliable: full ones, deltas over one datagram, the last one.</summary>
        public long SentReliable;
        public int MaxLagTicks;
        /// <summary>The worst lag after the first two seconds (joining waits for a first acknowledgement).</summary>
        public int MaxLagAfterJoinTicks;
        /// <summary>99 % of client ticks after the first two seconds were at most this far behind.</summary>
        public int P99LagTicks;
        /// <summary>The longest run of ticks in which no input message from a client reached the server.</summary>
        public int MaxInputGapTicks;
        /// <summary>Ticks the pacer dropped because the process fell behind (a stall, a busy machine).</summary>
        public long DroppedTicks;
        public double MeanLagTicks;
        public LinkStats Link;
        public string ReplaySummary = "";
        public readonly List<string> Failures = new List<string>();
        public bool Passed => Failures.Count == 0;

        public string Summary()
        {
            var c = CultureInfo.InvariantCulture;
            double seconds = EndTick / (double)SimInfo.TicksPerSecond;
            return string.Format(c,
                "chaos: {0} at tick {1} ({2:F1} min) in {3:F0} s wall; {4} commands relayed, {38} the server's own, {5} recorded, {6} arrived after the end\n" +
                "  inputs {7} sent, {8} taken, {9} refused; frames {30} made, {31} applied, {32} resends skipped, {33} deferred; {10} commands dropped\n" +
                "  snapshots per client: {11:F0} full, {12:F0} deltas, {13:F0} dropped, {28:F1} sent reliable; {14:F1} kB/s down per client; lag mean {15:F1}, p99 {26}, max {16} ticks ({25} after the first 2 s); {27} ticks dropped by the pacer; inputs stalled at most {29} ticks\n" +
                "  link: {17} up, {18} lost ({19:F1} %); {20} down, {21} lost ({22:F1} %)\n" +
                "  drops: {34} connections dropped, {35} tried to come back ({40} away at the end, {43} of them on the way back, told it was over, holding {41} frames and {42} commands), {36} frames given up, {37} commands while offline\n" +
                "  replay: {23}\n" +
                "  {39}\n" +
                "{24}",
                Result, EndTick, seconds / 60, Wall.TotalSeconds, Relayed, Recorded, LateCommands,
                InputsSent, InputsAccepted, InputsRefused, CommandsDropped,
                FullSnapshots / (double)Clients, Deltas / (double)Clients, SnapshotsDropped / (double)Clients,
                seconds > 0 ? BytesReceived / seconds / Clients / 1000 : 0, MeanLagTicks, MaxLagTicks,
                Link.ToServer, Link.ToServerDropped, Link.ToServer > 0 ? 100.0 * Link.ToServerDropped / Link.ToServer : 0,
                Link.ToClients, Link.ToClientsDropped, Link.ToClients > 0 ? 100.0 * Link.ToClientsDropped / Link.ToClients : 0,
                ReplaySummary,
                Passed ? "CHAOS: PASS" : "CHAOS: FAIL\n  " + string.Join("\n  ", Failures), MaxLagAfterJoinTicks, P99LagTicks, DroppedTicks, SentReliable / (double)Clients, MaxInputGapTicks, Frames, FramesApplied, FramesRepeated, FramesDeferred,
                Drops, Reconnects, FramesLost, Offline, ServerCommands, Bandwidth.Count > 0 ? Bandwidth[0] : "bandwidth: not measured", EndedAway,
                FramesHeldAway, CommandsHeldAway, EndedReturning);
        }
    }

    /// <summary>
    /// The network's worst day (docs/BLUEPRINT.md §3, M5): a server, a <see cref="LinkProxy"/> with delay, jitter
    /// and loss in front of it, and a client over UDP in every seat, played by relay bots or snapshot bots. Passes when the match
    /// ends (unless stopped at a tick), every input arrives once and in order, every command the bots sent is
    /// recorded (or arrived after the end), every client ends holding exactly its team's last view, and the
    /// server's replay plays back to the same hashes.
    /// </summary>
    public static class Chaos
    {
        public const string Usage =
            "       chaos [--size 1|3|5] [--seed N] [--bots dummy|easy|medium|hard] [--latency MS] [--jitter MS] [--loss P]\n" +
            "             [--speed N] [--ticks N] [--drop-every N] [--play relay|snapshots] [--content DIR]";

        /// <summary><c>chaos [options]</c>: exit code 0 on a pass, 1 on a failure, 2 for a bad command line.</summary>
        public static int Command(string[] args, Func<string?, GameContent> load)
        {
            ChaosOptions o;
            string? content;
            try
            {
                (o, content) = Parse(args);
            }
            catch (Exception e) when (e is ArgumentException || e is FormatException || e is OverflowException)
            {
                Console.Error.WriteLine(e.Message);
                Console.Error.WriteLine(Program.Usage);
                return 2;
            }
            Console.WriteLine($"chaos: {o.TeamSize}v{o.TeamSize} {o.Bots} {(o.FromSnapshots ? "snapshot" : "relay")} bots over UDP, seed {o.Seed}, {o.LatencyMs}±{o.JitterMs} ms each way, " +
                              $"{o.LossPercent}% loss each way, {o.Speed}x speed" + (o.Ticks > 0 ? $", {o.Ticks} ticks" : ", to a winner"));
            ChaosReport report = Run(load(content), o, Console.WriteLine);
            Console.WriteLine(report.Summary());
            for (int i = 1; i < report.Bandwidth.Count; i++) Console.WriteLine(report.Bandwidth[i]);
            return report.Passed ? 0 : 1;
        }

        public static (ChaosOptions, string?) Parse(string[] args)
        {
            if (args.Length == 0 || args[0] != "chaos") throw new ArgumentException("not a chaos command line");
            var o = new ChaosOptions();
            string? content = null;
            for (int i = 1; i < args.Length; i++)
            {
                string flag = args[i];
                if (i + 1 >= args.Length) throw new ArgumentException($"{flag} needs a value");
                string value = args[++i];
                int Whole(int lo, int hi)
                {
                    int v = int.Parse(value, CultureInfo.InvariantCulture);
                    if (v < lo || v > hi) throw new ArgumentException($"{flag} is {lo} to {hi}");
                    return v;
                }
                switch (flag)
                {
                    case "--size":
                        o.TeamSize = Whole(1, 5);
                        if (o.TeamSize == 2 || o.TeamSize == 4) throw new ArgumentException("--size is 1, 3 or 5");
                        break;
                    case "--seed": o.Seed = ulong.Parse(value, CultureInfo.InvariantCulture); break;
                    case "--bots": Soak.Bots(value); o.Bots = value; break;
                    case "--latency": o.LatencyMs = Whole(0, 2000); break;
                    case "--jitter": o.JitterMs = Whole(0, 2000); break;
                    case "--loss": o.LossPercent = Whole(0, 100); break;
                    case "--speed": o.Speed = Whole(1, 100); break;
                    case "--ticks": o.Ticks = Whole(1, int.MaxValue); break;
                    case "--drop-every": o.DropEveryTicks = Whole(1, int.MaxValue); break;
                    case "--return-until": o.ReturnUntilTick = Whole(1, int.MaxValue); break;
                    case "--play":
                        if (value != "relay" && value != "snapshots") throw new ArgumentException("--play is relay or snapshots");
                        o.FromSnapshots = value == "snapshots";
                        break;
                    case "--content": content = value; break;
                    default: throw new ArgumentException($"unknown option {flag}");
                }
            }
            return (o, content);
        }

        public static ChaosReport Run(GameContent content, ChaosOptions o, Action<string>? log = null)
        {
            if (o.Speed < 1) throw new ArgumentOutOfRangeException(nameof(o), "speed is 1 or more");
            var report = new ChaosReport();
            MatchConfig config = MatchConfig.Standard(o.TeamSize, o.Seed);
            using var transport = new LiteNetTransport(maxConnections: 2 * o.TeamSize + 2);
            var options = new ServerOptions { Bots = null };
            var server = new MatchServer(content, config, transport, options);
            transport.Start(server, port: 0);
            int min = Math.Max(0, o.LatencyMs - o.JitterMs) / o.Speed, max = (o.LatencyMs + o.JitterMs) / o.Speed;
            using var proxy = new LinkProxy(new IPEndPoint(IPAddress.Loopback, transport.Port), 0, min, max, o.LossPercent, o.Seed);
            var links = new List<LiteNetClientTransport>();
            var sessions = new List<ClientSession>();
            try
            {
                foreach (TeamId team in new[] { TeamId.Team1, TeamId.Team2 })
                    for (int pick = 0; pick < o.TeamSize; pick++)
                    {
                        var link = new LiteNetClientTransport();
                        var session = new ClientSession(server.Wire, link, team, pick);
                        link.Connect(session, "127.0.0.1", proxy.Port);
                        links.Add(link);
                        sessions.Add(session);
                    }
                void Poll()
                {
                    transport.Poll();
                    for (int i = 0; i < links.Count; i++) links[i].Poll();
                }
                bool Until(Func<bool> done, int ms)
                {
                    var c = Stopwatch.StartNew();
                    while (c.ElapsedMilliseconds < ms)
                    {
                        Poll();
                        if (done()) return true;
                        Thread.Sleep(1);
                    }
                    return false;
                }
                if (!Until(() => sessions.TrueForAll(s => s.State == ClientState.Joined), o.JoinTimeoutMs))
                {
                    report.Failures.Add($"not every client joined within {o.JoinTimeoutMs} ms");
                    return report;
                }

                IBot[] seated = BotMatch.Seat(server.Session, content, config, Soak.Bots(o.Bots));
                IClientBots bots = o.FromSnapshots ? new SnapshotBots(content, seated, sessions) : new RelayBots(server.World, seated, sessions);
                long limit = o.Ticks > 0 ? o.Ticks : 60L * 60 * SimInfo.TicksPerSecond;
                // Paced like the real host (ServerHost): a stall drops its backlog instead of racing through it.
                var pacer = new Pacer(SimInfo.TicksPerSecond * o.Speed, Stopwatch.Frequency);
                var bandwidth = new BandwidthLog(server, transport);
                var clock = Stopwatch.StartNew();
                long lagSum = 0, lagSamples = 0, t = 0;
                var lagCounts = new long[SnapshotHistory.DefaultCapacity + 1];
                var lastAccepted = new int[sessions.Count];
                var gapSince = new long[sessions.Count];
                // Per client: the loop tick and server tick it last joined at, and when a hung-up one comes back.
                var joinedAt = new long[sessions.Count];
                var joinedTick = new uint[sessions.Count];
                var wasJoined = new bool[sessions.Count];
                var reconnectAt = new long[sessions.Count];
                var stayingAway = new bool[sessions.Count];
                for (int i = 0; i < sessions.Count; i++)
                {
                    wasJoined[i] = true;
                    reconnectAt[i] = -1;
                }
                int dropNext = 0;
                while (t < limit && !server.IsOver)
                {
                    int due = pacer.Due(clock.ElapsedTicks);
                    if (due == 0)
                    {
                        Poll();
                        if (pacer.UntilNext(clock.ElapsedTicks) * 1000 / Stopwatch.Frequency >= 2) Thread.Sleep(1);
                        else Thread.Yield();
                        continue;
                    }
                    for (int d = 0; d < due && t < limit && !server.IsOver; d++, t++)
                    {
                        bots.Think();
                        Poll();
                        server.Tick();
                        if (o.DropEveryTicks > 0 && t > 0 && t % o.DropEveryTicks == 0)
                        {
                            int i = dropNext++ % sessions.Count;
                            if (sessions[i].State == ClientState.Joined)
                            {
                                if (report.Drops++ % 2 == 1) links[i].Reconnect(abrupt: true);
                                else
                                {
                                    links[i].Disconnect();
                                    stayingAway[i] = o.ReturnUntilTick > 0 && t > o.ReturnUntilTick;
                                    reconnectAt[i] = stayingAway[i] ? -1 : t + o.ReconnectAfterTicks;
                                }
                            }
                        }
                        for (int i = 0; i < sessions.Count; i++)
                        {
                            ClientSession s = sessions[i];
                            if (reconnectAt[i] >= 0 && t >= reconnectAt[i] && s.State == ClientState.Disconnected)
                            {
                                links[i].Reconnect();
                                reconnectAt[i] = -1;
                            }
                            bool joined = s.State == ClientState.Joined;
                            if (joined && !wasJoined[i])
                            {
                                joinedAt[i] = t;
                                joinedTick[i] = s.JoinedAtTick;
                            }
                            wasJoined[i] = joined;
                            // Lag counts once this connection's first snapshot is in; offline, nothing counts.
                            if (!joined || s.LatestTick < joinedTick[i])
                            {
                                gapSince[i] = t;
                                continue;
                            }
                            bool settled = t - joinedAt[i] >= 2 * SimInfo.TicksPerSecond;
                            int lag = (int)((uint)server.World.Tick - s.LatestTick);
                            lagSum += lag;
                            lagSamples++;
                            int accepted = Accepted(server, s);
                            if (accepted != lastAccepted[i])
                            {
                                lastAccepted[i] = accepted;
                                gapSince[i] = t;
                            }
                            else if (settled && t - gapSince[i] > report.MaxInputGapTicks) report.MaxInputGapTicks = (int)(t - gapSince[i]);
                            if (lag > report.MaxLagTicks) report.MaxLagTicks = lag;
                            if (settled)
                            {
                                if (lag > report.MaxLagAfterJoinTicks) report.MaxLagAfterJoinTicks = lag;
                                lagCounts[Math.Min(lag, lagCounts.Length - 1)]++;
                            }
                        }
                        if (log != null && t > 0 && t % (5 * 60 * SimInfo.TicksPerSecond) == 0)
                        {
                            log($"  {t / 1800} min: {bots.Relayed} commands relayed, worst lag {report.MaxLagTicks} ticks, {pacer.Dropped} ticks dropped");
                            foreach (string line in bandwidth.Report()) log("  " + line);
                        }
                    }
                }
                report.DroppedTicks = pacer.Dropped;
                report.P99LagTicks = Percentile(lagCounts, 0.99);
                report.Wall = clock.Elapsed;
                report.MeanLagTicks = lagSamples > 0 ? lagSum / (double)lagSamples : 0;

                // Settle on a clean link: inputs in flight arrive; a stopped run then steps once more so every
                // client has a last snapshot to agree on (an ended match already sent its last one, reliably).
                proxy.SetConditions(0, 0, 0);
                // A client away when the match ended comes back to a closed match: the server turns it away, saying so
                // (it learns the result elsewhere). Every other one takes its seat again.
                var away = new bool[sessions.Count];
                for (int i = 0; i < sessions.Count; i++)
                {
                    away[i] = server.IsOver && sessions[i].State != ClientState.Joined;
                    if (away[i]) report.EndedAway++;
                    if (away[i] && !stayingAway[i]) report.EndedReturning++;
                    if (sessions[i].State == ClientState.Disconnected) links[i].Reconnect();
                }
                // The server may have let one back in just before the end, its answer still under way: that one has its seat.
                // After the end nobody is let in, so a seat given at the last tick is a mistake of the server's.
                bool JustBack(int i) => away[i] && !stayingAway[i] && sessions[i].State == ClientState.Joined && sessions[i].JoinedAtTick < (uint)server.World.Tick;
                bool Settled(int i) => away[i] ? sessions[i].State == ClientState.Refused || JustBack(i) : sessions[i].State == ClientState.Joined;
                if (!Until(() => Enumerable.Range(0, sessions.Count).All(Settled), 5000))
                    for (int i = 0; i < sessions.Count; i++)
                        if (!Settled(i))
                            report.Failures.Add(away[i]
                                ? $"{sessions[i].Team} pick {sessions[i].Pick}, away at the end, was not turned away ({sessions[i].State})"
                                : $"{sessions[i].Team} pick {sessions[i].Pick} did not come back ({sessions[i].State})");
                for (int i = 0; i < sessions.Count; i++)
                {
                    if (!JustBack(i)) continue;
                    away[i] = false;
                    report.EndedAway--;
                    report.EndedReturning--;
                }
                for (int i = 0; i < sessions.Count; i++)
                    if (away[i] && sessions[i].State == ClientState.Refused && sessions[i].Refusal != RefusalReason.MatchOver)
                        report.Failures.Add($"{sessions[i].Team} pick {sessions[i].Pick} was turned away as {sessions[i].Refusal}, not MatchOver");
                var resend = Stopwatch.StartNew();
                Until(() =>
                {
                    if (resend.ElapsedMilliseconds >= 33)
                    {
                        foreach (ClientSession s in sessions) s.SendInput(); // frames go until acknowledged
                        resend.Restart();
                    }
                    return Enumerable.Range(0, sessions.Count).All(i => away[i] || Stats(server, sessions[i]).FramesApplied == sessions[i].Stats.Frames);
                }, 5000);
                // One more step, and on (as the match would) while a client that has only just joined again has no
                // snapshot of the tick: until its acknowledgement (sent with its input) is in, the server sends it a
                // full one only every FullSnapshotEveryTicks.
                bool AllHold() => Enumerable.Range(0, sessions.Count).All(i => away[i] || sessions[i].LatestTick == (uint)server.World.Tick);
                if (!server.IsOver) server.Tick();
                for (int settle = 0; !Until(AllHold, 2000) && !server.IsOver && settle < 2 * options.FullSnapshotEveryTicks; settle++)
                {
                    foreach (ClientSession s in sessions) s.SendInput();
                    Until(() => false, 20);
                    server.Tick();
                }
                if (!Until(AllHold, 5000)) report.Failures.Add("not every client received the last tick");

                report.Result = server.World.Result;
                report.EndTick = server.World.Tick;
                report.Issued = bots.Issued;
                report.FromSnapshots = bots is SnapshotBots;
                report.Relayed = bots.Relayed;
                report.Offline = bots.Offline;
                report.Clients = sessions.Count;
                report.ServerCommands = server.OwnCommands;
                report.Bandwidth = bandwidth.Final();
                long seconds = 0, down = 0;
                foreach (ClientSession s in sessions)
                {
                    BandwidthStats b = server.SeatBandwidth(s.Team, s.Pick);
                    seconds += b.Seconds;
                    down += b.BytesDown;
                    report.P95DownBytes = Math.Max(report.P95DownBytes, b.P95Down);
                    report.WorstDownBytes = Math.Max(report.WorstDownBytes, b.WorstDown);
                }
                report.MeanDownBytes = seconds > 0 ? down / (double)seconds : 0;
                report.Recorded = server.Recording!.Commands.Count;
                report.LateCommands = server.World.Commands.Count;
                report.Link = proxy.Stats;
                var seen = new Snapshot();
                for (int i = 0; i < sessions.Count; i++)
                {
                    ClientSession s = sessions[i];
                    PeerStats st = server.SeatStats(s.Team, s.Pick);
                    report.Reconnects += s.Stats.Reconnects;
                    report.FramesLost += s.Stats.FramesLost;
                    report.InputsSent += s.Stats.InputsSent;
                    report.InputsAccepted += st.InputsAccepted;
                    report.InputsRefused += st.InputsRefused;
                    report.CommandsDropped += st.CommandsDropped;
                    report.Frames += s.Stats.Frames;
                    report.FramesApplied += st.FramesApplied;
                    report.FramesRepeated += st.FramesRepeated;
                    report.FramesDeferred += st.FramesDeferred;
                    report.SentReliable += st.Reliable;
                    report.FullSnapshots += s.Stats.FullSnapshots;
                    report.Deltas += s.Stats.Deltas;
                    report.SnapshotsDropped += s.Stats.SnapshotsDropped;
                    report.BytesReceived += s.Stats.BytesReceived;
                    seen.Capture(server.World, s.Team, server.Wire);
                    // One away at the end holds its view from before it left: it is never sent the last one.
                    if (!away[i] && (s.Latest == null || !s.Latest.ContentEquals(seen))) report.Failures.Add($"{s.Team} pick {s.Pick} does not hold its team's last view");
                    if (s.Stats.Refused > 0) report.Failures.Add($"{s.Team} pick {s.Pick} refused {s.Stats.Refused} messages from the server");
                    // One away at the end may hold a frame it made before it hung up, or commands it queued: refused
                    // once the match is over, it can never send them. Counted from what the server applied.
                    if (away[i])
                    {
                        int held = s.CommandsNotApplied(st.FramesApplied);
                        if (held < 0) report.Failures.Add($"{s.Team} pick {s.Pick}, away at the end, made {s.Stats.Frames} frames, the server applied {st.FramesApplied}, and that does not fit what it holds");
                        else
                        {
                            report.FramesHeldAway += s.Stats.Frames - s.Stats.FramesLost - st.FramesApplied;
                            report.CommandsHeldAway += held;
                        }
                    }
                }

                if (o.Ticks == 0 && !server.IsOver) report.Failures.Add("no Throne fell within an hour");
                if (report.Reconnects != report.Drops) report.Failures.Add($"{report.Drops} connections dropped but {report.Reconnects} tried to come back");
                if (report.FramesLost > 0) report.Failures.Add($"{report.FramesLost} input frames given up on coming back");
                if (bots.Issued != bots.Relayed + bots.Offline + bots.Unsent)
                    report.Failures.Add($"{bots.Issued} commands issued but {bots.Relayed} relayed, {bots.Offline} offline and {bots.Unsent} unsent");
                if (bots.Unsent > 0 || bots.Overflowed > 0) report.Failures.Add($"{bots.Unsent} commands unsent, {bots.Overflowed} overflowed");
                if (report.FramesApplied + report.FramesHeldAway != report.Frames)
                    report.Failures.Add($"{report.Frames - report.FramesApplied - report.FramesHeldAway} input frames never applied");
                if (report.InputsRefused > 0) report.Failures.Add($"{report.InputsRefused} input messages refused (malformed or a frame skipped)");
                if (report.MaxInputGapTicks >= SnapshotHistory.DefaultCapacity / 2)
                    report.Failures.Add($"a client's inputs stalled {report.MaxInputGapTicks} ticks");
                if (report.CommandsDropped > 0) report.Failures.Add($"{report.CommandsDropped} commands dropped by the server");
                if (report.Recorded + report.LateCommands + report.CommandsHeldAway != report.Relayed + report.ServerCommands)
                    report.Failures.Add($"{report.Relayed} relayed and {report.ServerCommands} the server's own, but {report.Recorded} recorded, {report.LateCommands} late and {report.CommandsHeldAway} held by clients away at the end");
                if (report.MaxLagTicks >= SnapshotHistory.DefaultCapacity) report.Failures.Add($"a client fell {report.MaxLagTicks} ticks behind");
                // Each client away at the end is turned away once; nothing else is refused.
                if (server.Refused != report.EndedAway)
                    report.Failures.Add($"the server refused {server.Refused} messages ({report.EndedAway} clients away at the end)");

                ReplayCheck check = ReplayPlayer.Check(content, server.FinishReplay());
                report.ReplaySummary = check.Summary;
                if (!check.Matches) report.Failures.Add("the server's replay does not play back: " + check.Summary);
                return report;
            }
            finally
            {
                foreach (LiteNetClientTransport l in links) l.Dispose();
            }
        }

        private static int Percentile(long[] counts, double share)
        {
            long total = 0;
            foreach (long c in counts) total += c;
            long seen = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                seen += counts[i];
                if (seen >= share * total) return i;
            }
            return counts.Length - 1;
        }

        private static int Accepted(MatchServer server, ClientSession s) => Stats(server, s).InputsAccepted;

        /// <summary>The seat's counts over every connection that held it (a reconnect starts a new connection).</summary>
        private static PeerStats Stats(MatchServer server, ClientSession s) => server.SeatStats(s.Team, s.Pick);
    }
}
