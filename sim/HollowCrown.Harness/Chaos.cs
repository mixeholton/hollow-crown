using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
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
    }

    /// <summary>What a chaos run saw, and every way it went wrong.</summary>
    public sealed class ChaosReport
    {
        public MatchResult Result;
        public long EndTick;
        public TimeSpan Wall;
        public long Relayed, Recorded, LateCommands;
        public long InputsSent, InputsAccepted, InputsRefused, CommandsDropped;
        /// <summary>Input frames the clients made, the server applied, and the server saw again (resends).</summary>
        public long Frames, FramesApplied, FramesRepeated, FramesDeferred;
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
                "chaos: {0} at tick {1} ({2:F1} min) in {3:F0} s wall; {4} commands relayed, {5} recorded, {6} arrived after the end\n" +
                "  inputs {7} sent, {8} taken, {9} refused; frames {30} made, {31} applied, {32} resends skipped, {33} deferred; {10} commands dropped\n" +
                "  snapshots per client: {11:F0} full, {12:F0} deltas, {13:F0} dropped, {28:F1} sent reliable; {14:F1} kB/s down per client; lag mean {15:F1}, p99 {26}, max {16} ticks ({25} after the first 2 s); {27} ticks dropped by the pacer; inputs stalled at most {29} ticks\n" +
                "  link: {17} up, {18} lost ({19:F1} %); {20} down, {21} lost ({22:F1} %)\n" +
                "  replay: {23}\n" +
                "{24}",
                Result, EndTick, seconds / 60, Wall.TotalSeconds, Relayed, Recorded, LateCommands,
                InputsSent, InputsAccepted, InputsRefused, CommandsDropped,
                FullSnapshots / 10.0, Deltas / 10.0, SnapshotsDropped / 10.0, seconds > 0 ? BytesReceived / seconds / 10 / 1000 : 0, MeanLagTicks, MaxLagTicks,
                Link.ToServer, Link.ToServerDropped, Link.ToServer > 0 ? 100.0 * Link.ToServerDropped / Link.ToServer : 0,
                Link.ToClients, Link.ToClientsDropped, Link.ToClients > 0 ? 100.0 * Link.ToClientsDropped / Link.ToClients : 0,
                ReplaySummary,
                Passed ? "CHAOS: PASS" : "CHAOS: FAIL\n  " + string.Join("\n  ", Failures), MaxLagAfterJoinTicks, P99LagTicks, DroppedTicks, SentReliable / 10.0, MaxInputGapTicks, Frames, FramesApplied, FramesRepeated, FramesDeferred);
        }
    }

    /// <summary>
    /// The network's worst day (docs/BLUEPRINT.md §3, M5): a server, a <see cref="LinkProxy"/> with delay, jitter
    /// and loss in front of it, and a client over UDP in every seat, played by relay bots. Passes when the match
    /// ends (unless stopped at a tick), every input arrives once and in order, every command the bots sent is
    /// recorded (or arrived after the end), every client ends holding exactly its team's last view, and the
    /// server's replay plays back to the same hashes.
    /// </summary>
    public static class Chaos
    {
        public const string Usage =
            "       chaos [--size 1|3|5] [--seed N] [--bots dummy|easy|medium|hard] [--latency MS] [--jitter MS] [--loss P]\n" +
            "             [--speed N] [--ticks N] [--content DIR]";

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
            Console.WriteLine($"chaos: {o.TeamSize}v{o.TeamSize} {o.Bots} relay bots over UDP, seed {o.Seed}, {o.LatencyMs}±{o.JitterMs} ms each way, " +
                              $"{o.LossPercent}% loss each way, {o.Speed}x speed" + (o.Ticks > 0 ? $", {o.Ticks} ticks" : ", to a winner"));
            ChaosReport report = Run(load(content), o, Console.WriteLine);
            Console.WriteLine(report.Summary());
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
            var server = new MatchServer(content, config, transport, new ServerOptions { Bots = null });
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

                var bots = new RelayBots(server.World, BotMatch.Seat(server.Session, content, config, Soak.Bots(o.Bots)), sessions);
                long limit = o.Ticks > 0 ? o.Ticks : 60L * 60 * SimInfo.TicksPerSecond;
                // Paced like the real host (ServerHost): a stall drops its backlog instead of racing through it.
                var pacer = new Pacer(SimInfo.TicksPerSecond * o.Speed, Stopwatch.Frequency);
                var clock = Stopwatch.StartNew();
                long lagSum = 0, t = 0;
                var lagCounts = new long[SnapshotHistory.DefaultCapacity + 1];
                var lastAccepted = new int[sessions.Count];
                var gapSince = new long[sessions.Count];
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
                        for (int i = 0; i < sessions.Count; i++)
                        {
                            int lag = (int)((uint)server.World.Tick - sessions[i].LatestTick);
                            lagSum += lag;
                            int accepted = Accepted(server, sessions[i]);
                            if (accepted != lastAccepted[i])
                            {
                                lastAccepted[i] = accepted;
                                gapSince[i] = t;
                            }
                            else if (t >= 2 * SimInfo.TicksPerSecond && t - gapSince[i] > report.MaxInputGapTicks) report.MaxInputGapTicks = (int)(t - gapSince[i]);
                            if (lag > report.MaxLagTicks) report.MaxLagTicks = lag;
                            if (t >= 2 * SimInfo.TicksPerSecond)
                            {
                                if (lag > report.MaxLagAfterJoinTicks) report.MaxLagAfterJoinTicks = lag;
                                lagCounts[Math.Min(lag, lagCounts.Length - 1)]++;
                            }
                        }
                        if (log != null && t > 0 && t % (5 * 60 * SimInfo.TicksPerSecond) == 0)
                            log($"  {t / 1800} min: {bots.Relayed} commands relayed, worst lag {report.MaxLagTicks} ticks, {pacer.Dropped} ticks dropped");
                    }
                }
                report.DroppedTicks = pacer.Dropped;
                report.P99LagTicks = Percentile(lagCounts, 0.99);
                report.Wall = clock.Elapsed;
                report.MeanLagTicks = server.World.Tick > 0 ? lagSum / (double)(server.World.Tick * sessions.Count) : 0;

                // Settle on a clean link: inputs in flight arrive; a stopped run then steps once more so every
                // client has a last snapshot to agree on (an ended match already sent its last one, reliably).
                proxy.SetConditions(0, 0, 0);
                var resend = Stopwatch.StartNew();
                Until(() =>
                {
                    if (resend.ElapsedMilliseconds >= 33)
                    {
                        foreach (ClientSession s in sessions) s.SendInput(); // frames go until acknowledged
                        resend.Restart();
                    }
                    return sessions.TrueForAll(s => Stats(server, s).FramesApplied == s.Stats.Frames);
                }, 5000);
                if (!server.IsOver) server.Tick();
                uint last = (uint)server.World.Tick;
                if (!Until(() => sessions.TrueForAll(s => s.LatestTick == last), 5000))
                    report.Failures.Add("not every client received the last tick");

                report.Result = server.World.Result;
                report.EndTick = server.World.Tick;
                report.Relayed = bots.Relayed;
                report.Recorded = server.Recording!.Commands.Count;
                report.LateCommands = server.World.Commands.Count;
                report.Link = proxy.Stats;
                var seen = new Snapshot();
                foreach (ClientSession s in sessions)
                {
                    server.TryGetStats(server.PeerAt(s.Team, s.Pick), out PeerStats st);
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
                    if (s.Latest == null || !s.Latest.ContentEquals(seen)) report.Failures.Add($"{s.Team} pick {s.Pick} does not hold its team's last view");
                    if (s.Stats.Refused > 0) report.Failures.Add($"{s.Team} pick {s.Pick} refused {s.Stats.Refused} messages from the server");
                }

                if (o.Ticks == 0 && !server.IsOver) report.Failures.Add("no Throne fell within an hour");
                if (bots.Unsent > 0 || bots.Overflowed > 0) report.Failures.Add($"{bots.Unsent} commands unsent, {bots.Overflowed} overflowed");
                if (report.FramesApplied != report.Frames) report.Failures.Add($"{report.Frames - report.FramesApplied} input frames never applied");
                if (report.InputsRefused > 0) report.Failures.Add($"{report.InputsRefused} input messages refused (malformed or a frame skipped)");
                if (report.MaxInputGapTicks >= SnapshotHistory.DefaultCapacity / 2)
                    report.Failures.Add($"a client's inputs stalled {report.MaxInputGapTicks} ticks");
                if (report.CommandsDropped > 0) report.Failures.Add($"{report.CommandsDropped} commands dropped by the server");
                if (report.Recorded + report.LateCommands != report.Relayed)
                    report.Failures.Add($"{report.Relayed} relayed but {report.Recorded} recorded and {report.LateCommands} late");
                if (report.MaxLagTicks >= SnapshotHistory.DefaultCapacity) report.Failures.Add($"a client fell {report.MaxLagTicks} ticks behind");
                if (server.Refused > 0) report.Failures.Add($"the server refused {server.Refused} messages");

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

        private static PeerStats Stats(MatchServer server, ClientSession s) =>
            server.TryGetStats(server.PeerAt(s.Team, s.Pick), out PeerStats st) ? st : new PeerStats { InputsAccepted = -1, FramesApplied = -1 };
    }
}
