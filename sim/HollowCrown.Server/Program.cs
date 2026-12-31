#if NET // not in the game, which takes the server in too (OwnServer)
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Server
{
    /// <summary>The headless match server: <c>dotnet run --project sim/HollowCrown.Server -c Release -- [options]</c>.</summary>
    public static class Program
    {
        public const string Usage =
            "usage: [--port N] [--size 1|3|5] [--seed N] [--no-bots] [--bots easy|medium|hard] [--pick CLAIMANT,... | --choose SECONDS] [--wait PLAYERS] [--ticks N] [--fast]\n" +
            "       [--replay FILE] [--latency MIN-MAX] [--loss PERCENT] [--stats-every SECONDS] [--content DIR] [--reports DIR] [--stop-on-input] [--fight | --practice]\n" +
            "       or, for private matches that players open and join by a code: --lobby ROOMS [--port N] [--size 1|3|5] [--latency MIN-MAX] [--loss PERCENT] [--stats-every SECONDS] [--content DIR] [--reports DIR] [--stop-on-input] [--per-address N]\n" +
            "       or, to ask whether a server on this computer lives: --probe PORT";

        public sealed class Options
        {
            public int Port = 7770;
            public int Size = 5;
            public ulong Seed = 1;
            public bool Bots = true;
            /// <summary>How well the bots play, where there are any.</summary>
            public BotTier Tier = BotTier.Medium;
            /// <summary>Ends the match, as Ctrl+C does, when a line or the end of the input comes: for whoever started the server.</summary>
            public bool StopOnInput;
            /// <summary>Clients in seats before the match begins (0: at once); bots play the other seats.</summary>
            public int Wait;
            public long Ticks = 60 * 60 * ServerHost.TicksPerSecond;
            public bool Fast;
            public string? Replay;
            public int MinLatency, MaxLatency, Loss;
            public string? Content;
            /// <summary>Claimants that must be in the match; the standard line-ups give up the seats of their roles.</summary>
            public string[] Picks = Array.Empty<string>();
            /// <summary>
            /// The players choose in the game before the match is made, this many seconds long (0: as long as they like), and the
            /// seats left are filled from the whole roster; −1: the line-ups are made here.
            /// </summary>
            public int Choose = -1;
            /// <summary>Private matches, this many at once, until the server is stopped (<see cref="Server.Lobby"/>); 0: one match.</summary>
            public int Lobby;
            /// <summary>Connections to private matches from one address at once, and a third as many matches opened by it; 0: no limits.</summary>
            public int PerAddress = 12;
            /// <summary>The port of a server to be asked whether it lives (<see cref="Server.Probe"/>); 0: none.</summary>
            public int Probe;
            /// <summary>One fight in the middle that never ends, to measure the game by, not to play.</summary>
            public bool Fight;
            /// <summary>A match to try a Claimant in, against dummies (<see cref="PracticeGround"/>): the picks are the players', in their order.</summary>
            public bool Practice;
            /// <summary>Where a match that fails is written down (<see cref="Failures"/>).</summary>
            public string Reports = "reports";
            /// <summary>Seconds of match time between bandwidth lines (0: only the summary at the end).</summary>
            public int StatsEvery = 60;
        }

        public static int Main(string[] args)
        {
            Options o;
            try
            {
                o = Parse(args);
            }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine(e.Message);
                Console.Error.WriteLine(Usage);
                return 2;
            }
            if (o.Probe > 0) return Server.Probe.Answers("127.0.0.1", o.Probe) ? 0 : 1;
            string root = o.Content ?? FindContent();
            GameContent content = GameContent.Load(relative => File.ReadAllText(Path.Combine(root, relative)));
            if (o.Lobby > 0) return LobbyProgram.Run(o, content);
            MatchConfig config;
            try
            {
                config = o.Practice ? Practising(content, o) : MatchConfig.WithPicks(content, o.Size, o.Seed, o.Picks);
            }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine(e.Message);
                return 2;
            }
            using var transport = new LiteNetTransport(maxConnections: 2 * o.Size + 4);
            var choosing = o.Choose < 0 ? null : new ChoosingServer(content, transport, new ChoosingOptions { TeamSize = o.Size, Seed = o.Seed, WaitForPlayers = Math.Max(1, o.Wait), Seconds = o.Choose, Bots = o.Bots ? o.Tier : null });
            MatchServer? server = choosing == null ? new MatchServer(content, config, transport, MatchOptions(o)) : null;
            // A bad link on purpose goes through a proxy in front of the server: clients connect to the proxy.
            transport.Start((IServerEvents?)choosing ?? server!, IsBad(o) ? 0 : o.Port);
            using LinkProxy? proxy = BadLink(o, transport);
            Console.WriteLine($"server: {o.Size}v{o.Size}, seed {o.Seed}, listening on UDP {(proxy != null ? proxy.Port : transport.Port)}, " +
                              $"key {LiteNetTransport.Key}" + (o.Fast ? ", unpaced" : ", 30 Hz") +
                              Says(proxy, o) +
                              (o.Wait > 0 ? $"; waiting for {o.Wait} player{(o.Wait == 1 ? "" : "s")}" : ""));
            if (choosing == null) Console.WriteLine(Seats(config));
            else Console.WriteLine("choosing: in the game" + (o.Choose == 0 ? "" : $", {o.Choose} s"));

            using var cancel = new CancellationTokenSource();
            CancelWith(cancel, o);
            if (choosing != null)
            {
                if (!ServerHost.Gather(choosing, transport, cancel.Token)) return 0;
                config = choosing.Config();
                server = new MatchServer(content, config, transport, MatchOptions(o));
                transport.Serve(server);
                choosing.HandOver(server);
                Console.WriteLine(Seats(config));
            }
            var host = new ServerHost(server!, transport, Console.WriteLine);
            var bandwidth = new BandwidthLog(server!, transport);
            long every = (long)o.StatsEvery * ServerHost.TicksPerSecond;
            try
            {
                host.Run(o.Ticks, paced: !o.Fast, cancel.Token, TimeSpan.FromSeconds(1), s =>
                {
                    if ((o.Wait > 0 || choosing != null) && s.World.Tick == 1) Console.WriteLine($"match: begun with {s.Players} in");
                    foreach (string line in StatsLines(bandwidth, s.World.Tick, every)) Console.WriteLine(line);
                });
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("match failed: " + e);
                new Failures(o.Reports, Console.WriteLine).Keep("match", e, server);
                return 3;
            }

            Console.WriteLine(Summary(server!, host));
            foreach (string line in bandwidth.Final()) Console.WriteLine(line);
            if (proxy != null)
            {
                LinkStats link = proxy.Stats;
                Console.WriteLine($"link: {link.Clients} clients; to server {link.ToServer} datagrams, {link.ToServerDropped} dropped; " +
                                  $"to clients {link.ToClients}, {link.ToClientsDropped} dropped");
            }
            if (o.Replay != null)
            {
                Replay replay = server!.FinishReplay();
                using FileStream file = File.Create(o.Replay);
                replay.Write(file);
                Console.WriteLine($"replay: {o.Replay} ({replay.Commands.Count} commands)");
            }
            return 0;
        }

        /// <summary>The clients are to come over a bad link on purpose: then the server listens elsewhere, and this in front of it.</summary>
        internal static bool IsBad(Options o) => o.MaxLatency > 0 || o.Loss > 0;

        internal static LinkProxy? BadLink(Options o, LiteNetTransport transport) => !IsBad(o) ? null
            : new LinkProxy(new IPEndPoint(IPAddress.Loopback, transport.Port), o.Port, o.MinLatency, o.MaxLatency, o.Loss, o.Seed);

        internal static string Says(LinkProxy? proxy, Options o) => proxy == null ? "" : $", through a link of {o.MinLatency}-{o.MaxLatency} ms each way and {o.Loss}% loss";

        internal static void CancelWith(CancellationTokenSource cancel, Options o)
        {
            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                cancel.Cancel();
            };
            if (o.StopOnInput) StopWith(Console.In, cancel);
        }

        private static void StopWith(TextReader input, CancellationTokenSource cancel)
        {
            new Thread(() =>
            {
                input.ReadLine();
                try { cancel.Cancel(); }
                catch (ObjectDisposedException) { } // the match was over first
            }) { IsBackground = true }.Start();
        }

        /// <summary>Every <paramref name="every"/> ticks (0: never), the time and a bandwidth line per client.</summary>
        public static List<string> StatsLines(BandwidthLog log, long tick, long every)
        {
            var lines = new List<string>();
            if (every <= 0 || tick % every != 0) return lines;
            lines.AddRange(log.Report());
            if (lines.Count > 0) lines.Insert(0, $"{tick / ServerHost.TicksPerSecond} s:");
            return lines;
        }

        public static string Summary(MatchServer server, ServerHost host)
        {
            var w = new StringWriter(CultureInfo.InvariantCulture);
            w.Write($"match: {server.World.Result} at tick {server.World.Tick} ({server.World.Tick / 1800.0:F1} min); " +
                    $"tick p50 {host.Times.Within(0.5):F2} ms, p99 {host.Times.Within(0.99):F2}, worst {host.Times.Worst:F2} (the {host.Times.WorstAt}.); {host.DroppedTicks} ticks dropped, {host.Stalls}, {server.Refused} messages refused");
            return w.ToString();
        }

        public static ServerOptions MatchOptions(Options o) => new ServerOptions
        {
            Bots = o.Bots ? (unit, seat, phase) => new UtilityBot(unit, seat, phase, BotProfile.For(o.Tier)) : (BotMatch.Factory?)null,
            WaitForPlayers = o.Choose < 0 ? o.Wait : 0, // whoever chose is in
            Fight = o.Fight,
            Practice = o.Practice,
        };

        /// <summary>The players in the first seats, a side each in turn, and dummies of the whole roster in the others.</summary>
        public static MatchConfig Practising(GameContent content, Options o)
        {
            if (o.Picks.Length > 2 * o.Size) throw new ArgumentException($"a practice match has {2 * o.Size} seats");
            string?[][] teams = { new string?[o.Size], new string?[o.Size] };
            for (int i = 0; i < o.Picks.Length; i++) teams[i % 2][i / 2] = MatchConfig.Named(content, o.Picks[i]).Id;
            return Lineup.Fill(content, o.Seed, teams[0], teams[1]);
        }

        /// <summary>
        /// "seats: brakka 1-1, mordaunt 1-2, ...": who sits where, as the game's -hc-seat takes it (tools/play.sh reads it).
        /// </summary>
        public static string Seats(MatchConfig config)
        {
            var seats = new List<string>();
            for (int team = 1; team <= 2; team++)
            {
                IReadOnlyList<string> side = team == 1 ? config.Team1 : config.Team2;
                for (int place = 0; place < side.Count; place++) seats.Add($"{side[place].Substring("claimant.".Length)} {team}-{place + 1}");
            }
            return "seats: " + string.Join(", ", seats);
        }

        public static Options Parse(string[] args)
        {
            var o = new Options();
            for (int i = 0; i < args.Length; i++)
            {
                string flag = args[i];
                switch (flag)
                {
                    case "--no-bots": o.Bots = false; continue;
                    case "--fast": o.Fast = true; continue;
                    case "--stop-on-input": o.StopOnInput = true; continue;
                    case "--fight": o.Fight = true; continue;
                    case "--practice": o.Practice = true; continue;
                }
                if (i + 1 >= args.Length) throw new ArgumentException($"{flag} needs a value");
                string value = args[++i];
                switch (flag)
                {
                    case "--port":
                        o.Port = Whole(flag, value, 0, 65535);
                        break;
                    case "--size":
                        o.Size = Whole(flag, value, 1, 5);
                        if (o.Size != 1 && o.Size != 3 && o.Size != 5) throw new ArgumentException("--size is 1, 3 or 5");
                        break;
                    case "--seed":
                        if (!ulong.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out o.Seed))
                            throw new ArgumentException($"--seed needs a whole number, not '{value}'");
                        break;
                    case "--bots":
                        o.Tier = value switch
                        {
                            "easy" => BotTier.Easy,
                            "medium" => BotTier.Medium,
                            "hard" => BotTier.Hard,
                            _ => throw new ArgumentException($"--bots is easy, medium or hard, not '{value}'"),
                        };
                        break;
                    case "--wait": o.Wait = Whole(flag, value, 0, 10); break;
                    case "--ticks": o.Ticks = Whole(flag, value, 1, int.MaxValue); break;
                    case "--replay": o.Replay = value; break;
                    case "--reports": o.Reports = value; break;
                    case "--loss": o.Loss = Whole(flag, value, 0, 100); break;
                    case "--latency":
                        string[] parts = value.Split('-');
                        if (parts.Length != 2) throw new ArgumentException("--latency is MIN-MAX in milliseconds, e.g. 60-90");
                        o.MinLatency = Whole(flag, parts[0], 0, 5000);
                        o.MaxLatency = Whole(flag, parts[1], o.MinLatency, 5000);
                        break;
                    case "--content": o.Content = value; break;
                    case "--pick": o.Picks = value.Split(',', StringSplitOptions.RemoveEmptyEntries); break;
                    case "--choose": o.Choose = Whole(flag, value, 0, Net.Choosing.MostSeconds); break;
                    case "--lobby": o.Lobby = Whole(flag, value, 1, 1000); break;
                    case "--per-address": o.PerAddress = Whole(flag, value, 0, 10000); break;
                    case "--probe": o.Probe = Whole(flag, value, 1, 65535); break;
                    case "--stats-every": o.StatsEvery = Whole(flag, value, 0, 3600); break;
                    default: throw new ArgumentException($"unknown option {flag}");
                }
            }
            if (o.Choose >= 0 && o.Picks.Length > 0) throw new ArgumentException("--pick chooses for the players, --choose lets them: not both");
            if (o.Fight && o.Replay != null) throw new ArgumentException("--fight cannot be recorded: no replay plays it again");
            if (o.Practice && (o.Fight || o.Replay != null)) throw new ArgumentException("--practice is no fight and cannot be recorded");
            if (o.Practice) o.Size = PracticeGround.TeamSize;
            if (o.Lobby > 0 && (o.Choose >= 0 || o.Picks.Length > 0 || o.Wait > 0 || o.Fight || o.Practice || o.Fast || o.Replay != null))
                throw new ArgumentException("--lobby takes only --port, --size, --latency, --loss, --stats-every, --content, --reports, --stop-on-input and --per-address: the players decide the rest");
            if (o.Wait > 2 * o.Size) throw new ArgumentException($"--wait {o.Wait}: a {o.Size}v{o.Size} has {2 * o.Size} seats");
            return o;
        }

        private static int Whole(string flag, string value, int min, int max)
        {
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int n) || n < min || n > max)
                throw new ArgumentException($"{flag} needs a whole number from {min} to {max}, not '{value}'");
            return n;
        }

        /// <summary>The repository's content folder: the nearest "content" above the working folder or the program.</summary>
        public static string FindContent()
        {
            foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
            {
                for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent)
                {
                    string candidate = Path.Combine(dir.FullName, "content");
                    if (Directory.Exists(Path.Combine(candidate, "claimants"))) return candidate;
                }
            }
            throw new DirectoryNotFoundException("no content folder found above the working folder; pass --content");
        }
    }
}
#endif
