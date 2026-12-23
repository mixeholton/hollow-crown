using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Harness
{
    /// <summary>What a soak run plays.</summary>
    public sealed class SoakOptions
    {
        /// <summary>"soak", or "balance": the same matches with a report of win rates per Claimant and Regalia.</summary>
        public string Command { get; set; } = "soak";
        public int Matches { get; set; } = 20;
        /// <summary>Claimants a side: 5 walks the role splits (every Claimant plays), 1 and 3 use the standard line-ups.</summary>
        public int TeamSize { get; set; } = 5;
        /// <summary>The first match's seed; match <c>i</c> uses <c>Seed + i</c>.</summary>
        public ulong Seed { get; set; } = 1;
        /// <summary>Team 1's bots: "dummy", "easy", "medium" or "hard".</summary>
        public string Team1Bots { get; set; } = "medium";
        public string Team2Bots { get; set; } = "medium";
        /// <summary>A match still going after this many minutes breaks the "every match ends" invariant.</summary>
        public double MaxMinutes { get; set; } = 60;
        /// <summary>
        /// Both teams field Team 1's line-up: the same Claimants on both sides, so only the map side can decide a
        /// match (a check for side bias).
        /// </summary>
        public bool Mirror { get; set; }
        /// <summary>
        /// Who plays five a side: "first", the first two of every role (the ten every tuned number was made with, and
        /// every line-up of them in 32 matches), or "all", everybody in turn (<see cref="Soak.Pairing"/>).
        /// </summary>
        public string Roster { get; set; } = "first";
        /// <summary>Matches played at once. More than one makes the tick timings noisier: use 1 for a clean profile.</summary>
        public int Parallel { get; set; } = Environment.ProcessorCount;
    }

    /// <summary>One match of a soak.</summary>
    public sealed class MatchReport
    {
        public int Index { get; set; }
        public ulong Seed { get; set; }
        public string[] Team1 { get; set; } = Array.Empty<string>();
        public string[] Team2 { get; set; } = Array.Empty<string>();
        public MatchResult Result { get; set; }
        public long Ticks { get; set; }
        /// <summary>The state hash at the end: the same options give the same hashes.</summary>
        public ulong Hash { get; set; }
        /// <summary>Every invariant it broke (empty if none), with the tick it was first seen.</summary>
        public List<string> Failures { get; } = new List<string>();
        /// <summary>Who played (both teams, Team 1 first) and the Regalia each held when the match ended.</summary>
        public List<Seat> Seats { get; } = new List<Seat>();
        /// <summary>Bytes the match's thread allocated while it played (setup excluded): 0 is the sim's goal (§3).</summary>
        public long AllocatedBytes { get; set; }
        /// <summary>Wall time of each tick (the bots' think and the sim step), in Stopwatch ticks.</summary>
        internal long[] TickTimes = Array.Empty<long>();

        public double Minutes => Ticks / (60.0 * SimInfo.TicksPerSecond);
    }

    /// <summary>One Claimant in one match: its id, its team and the Regalia it held at the end (each once).</summary>
    public readonly struct Seat
    {
        public readonly string Claimant;
        public readonly TeamId Team;
        public readonly string[] Regalia;

        public Seat(string claimant, TeamId team, string[] regalia)
        {
            Claimant = claimant;
            Team = team;
            Regalia = regalia;
        }
    }

    /// <summary>A whole soak: its matches and the tick timings over all of them.</summary>
    public sealed class SoakReport
    {
        public IReadOnlyList<MatchReport> Matches { get; init; } = Array.Empty<MatchReport>();
        public double P50Ms { get; init; }
        public double P95Ms { get; init; }
        public double P99Ms { get; init; }
        public double MaxMs { get; init; }
        public TimeSpan Wall { get; init; }
        public int Failures => Matches.Sum(m => m.Failures.Count);
        public bool Passed => Failures == 0;
    }

    /// <summary>
    /// Plays bot matches headless at full speed and checks what must always hold (docs/BLUEPRINT.md §6.3): no
    /// exception, every position and health finite, no Claimant stuck on a move order, every match won before
    /// <see cref="SoakOptions.MaxMinutes"/>. Gold and experience conservation is not checked yet: the sim keeps no
    /// ledger to check it against.
    /// </summary>
    public static class Soak
    {
        public static SoakReport Run(GameContent content, SoakOptions options, Action<MatchReport>? onMatch = null)
        {
            if (options.Matches < 1) throw new ArgumentOutOfRangeException(nameof(options), "at least one match");
            var reports = new MatchReport[options.Matches];
            var gate = new object();
            Stopwatch wall = Stopwatch.StartNew();
            Parallel.For(0, options.Matches, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, options.Parallel) }, i =>
            {
                MatchReport r = Play(content, options, i);
                reports[i] = r;
                if (onMatch != null) lock (gate) onMatch(r);
            });
            wall.Stop();

            long[] all = reports.SelectMany(r => r.TickTimes).ToArray();
            Array.Sort(all);
            return new SoakReport
            {
                Matches = reports,
                P50Ms = Percentile(all, 0.50),
                P95Ms = Percentile(all, 0.95),
                P99Ms = Percentile(all, 0.99),
                MaxMs = all.Length == 0 ? 0 : ToMs(all[all.Length - 1]),
                Wall = wall.Elapsed,
            };
        }

        /// <summary>The nearest-rank percentile of sorted Stopwatch ticks, in milliseconds (0 when empty).</summary>
        public static double Percentile(long[] sorted, double share)
        {
            if (sorted.Length == 0) return 0;
            int rank = (int)Math.Ceiling(share * sorted.Length);
            return ToMs(sorted[Math.Clamp(rank - 1, 0, sorted.Length - 1)]);
        }

        private static double ToMs(long stopwatchTicks) => stopwatchTicks * 1000.0 / Stopwatch.Frequency;

        /// <summary>Match <paramref name="index"/>'s line-up: for five a side the role splits in turn, each split also swapped.</summary>
        public static MatchConfig Lineup(GameContent content, SoakOptions options, int index)
        {
            MatchConfig config = Split(content, options, index);
            if (options.Mirror) config.Team2 = config.Team1.ToArray();
            return config;
        }

        private static MatchConfig Split(GameContent content, SoakOptions options, int index)
        {
            ulong seed = options.Seed + (ulong)index;
            if (options.TeamSize != 5) return MatchConfig.Standard(options.TeamSize, seed);
            var roles = new List<string>[5];
            for (int r = 0; r < roles.Length; r++) roles[r] = new List<string>();
            for (int i = 0; i < content.Claimants.Count; i++) roles[(int)content.Claimants[i].Role].Add(content.Claimants[i].Id);
            if (roles.Any(r => r.Count < 2))
                throw new InvalidOperationException("five-a-side soaks need two Claimants of every role");
            bool everybody = options.Roster == "all";
            int mask = (index / 2) % 16; // the Solo pair is fixed: the other half of each split is its swap
            var one = new string[5];
            var two = new string[5];
            for (int r = 0; r < 5; r++)
            {
                int pick = r == 0 ? 0 : (mask >> (r - 1)) & 1;
                (int a, int b) = everybody ? Pairing(roles[r].Count, r, index / 2) : (pick, 1 - pick);
                one[r] = roles[r][a];
                two[r] = roles[r][b];
            }
            bool swapped = index % 2 == 1;
            return new MatchConfig { Seed = seed, Team1 = swapped ? two : one, Team2 = swapped ? one : two };
        }

        /// <summary>
        /// Which two of a role's <paramref name="count"/> Claimants meet in split <paramref name="split"/>. Every pair
        /// meets once before any meets again, in an order drawn anew for each role and round, so everybody plays as
        /// often as the others of their role and with ever different company. The same for every seed.
        /// </summary>
        public static (int One, int Two) Pairing(int count, int role, int split)
        {
            int pairs = count * (count - 1) / 2;
            var order = new (int, int)[pairs];
            int n = 0;
            for (int a = 0; a < count; a++)
                for (int b = a + 1; b < count; b++) order[n++] = (a, b);
            var random = new Pcg32((ulong)(split / pairs * 5 + role), stream: 0x51);
            for (int i = pairs - 1; i > 0; i--)
            {
                int j = random.NextInt(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            (int one, int two) = order[split % pairs];
            return (new Pcg32((ulong)(split * 5 + role), stream: 0x52).NextInt(2) == 0) ? (one, two) : (two, one);
        }

        /// <summary>
        /// When each seat's bot thinks, drawn from the match's seed: the only thing a seed changes, since neither the
        /// rules nor the bots roll dice. Without it every match of a line-up was the same match, and a soak of 96 was
        /// 32 matches three times over. The same for both teams, so neither side sees first.
        /// </summary>
        public static int[] Phases(ulong seed, int teamSize)
        {
            var random = new Pcg32(seed, stream: 0x50);
            var phases = new int[teamSize];
            for (int i = 0; i < teamSize; i++) phases[i] = random.NextInt(UtilityBot.ThinkEveryTicks);
            return phases;
        }

        public static BotMatch.Factory Bots(string name)
        {
            switch (name.ToLowerInvariant())
            {
                case "dummy": return (u, seat, phase) => new DummyBot(u, seat, phase);
                case "easy": return (u, seat, phase) => new UtilityBot(u, seat, phase, BotProfile.Easy);
                case "medium": return (u, seat, phase) => new UtilityBot(u, seat, phase, BotProfile.Medium);
                case "hard": return (u, seat, phase) => new UtilityBot(u, seat, phase, BotProfile.Hard);
                default: throw new ArgumentException($"unknown bots '{name}' (dummy, easy, medium, hard)", nameof(name));
            }
        }

        private static MatchReport Play(GameContent content, SoakOptions options, int index)
        {
            MatchConfig config = Lineup(content, options, index);
            var report = new MatchReport
            {
                Index = index,
                Seed = config.Seed,
                Team1 = config.Team1.ToArray(),
                Team2 = config.Team2.ToArray(),
            };
            long maxTicks = (long)(options.MaxMinutes * 60 * SimInfo.TicksPerSecond);
            var times = new long[maxTicks];
            long played = 0;
            try
            {
                MatchSession session = MatchFactory.Create(content, config);
                BotMatch.Factory one = Bots(options.Team1Bots), two = Bots(options.Team2Bots);
                int[] shift = Phases(config.Seed, options.TeamSize);
                IBot[] bots = BotMatch.Seat(session, content, config, (u, seat, phase) => (u.Team == TeamId.Team1 ? one : two)(u, seat, shift[phase]));
                var driver = new BotDriver(session.World, bots);
                var watch = new Invariants();
                World world = session.World;
                long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
                while (!world.IsOver && world.Tick < maxTicks)
                {
                    long start = Stopwatch.GetTimestamp();
                    driver.Think();
                    session.Match.Step();
                    times[played++] = Stopwatch.GetTimestamp() - start;
                    watch.Check(world, report.Failures);
                }
                report.AllocatedBytes = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
                for (int t = 0; t < 2; t++)
                {
                    IReadOnlyList<Unit> team = t == 0 ? session.Team1 : session.Team2;
                    IReadOnlyList<string> ids = t == 0 ? config.Team1 : config.Team2;
                    for (int i = 0; i < team.Count; i++)
                    {
                        var held = new SortedSet<string>(StringComparer.Ordinal);
                        for (int slot = 0; slot < HollowCrown.Sim.Items.Inventory.Slots; slot++)
                            if (team[i].Regalia[slot] is { } r) held.Add(r.Id);
                        report.Seats.Add(new Seat(ids[i], team[i].Team, held.ToArray()));
                    }
                }
                report.Result = world.Result;
                report.Ticks = world.Tick;
                report.Hash = new StateHasher().Hash(world);
                if (!world.IsOver) report.Failures.Add($"unfinished after {options.MaxMinutes} minutes");
            }
            catch (Exception e)
            {
                report.Failures.Add($"exception at tick {played}: {e.GetType().Name}: {e.Message}");
            }
            report.TickTimes = times.AsSpan(0, (int)played).ToArray();
            return report;
        }
    }

    /// <summary>
    /// The per-tick checks of a soak. Each kind of failure is reported once a match, at the first tick it is seen,
    /// so one broken unit does not drown the report.
    /// </summary>
    public sealed class Invariants
    {
        /// <summary>How long a living Claimant may hold a move order without getting anywhere.</summary>
        public const long StuckTicks = 10 * SimInfo.TicksPerSecond;
        /// <summary>How far it must get from where it last made progress to count as moving.</summary>
        public const float ProgressMetres = 0.5f;

        private readonly Dictionary<UnitId, (Vec2 At, long Since)> _anchors = new Dictionary<UnitId, (Vec2, long)>();
        private bool _reportedFinite, _reportedStuck;

        public void Check(World world, List<string> failures)
        {
            long tick = world.Tick;
            foreach (Unit u in world.Units)
            {
                if (!_reportedFinite && (!Finite(u.Position) || float.IsNaN(u.Health) || float.IsInfinity(u.Health)))
                {
                    failures.Add($"tick {tick}: {u.Id} has position {u.Position.X},{u.Position.Y} and health {u.Health}");
                    _reportedFinite = true;
                }
                if (u.Role != UnitRole.Claimant) continue;
                bool held = u.IsDead || u.Order.Type != OrderType.Move || u.Casting.IsActive ||
                            u.Statuses.Has(StatusKind.Stun, tick) || u.Statuses.Has(StatusKind.Root, tick) || u.Statuses.Has(StatusKind.KnockUp, tick);
                if (held || !_anchors.TryGetValue(u.Id, out var anchor) || Vec2.DistanceSquared(u.Position, anchor.At) > ProgressMetres * ProgressMetres)
                {
                    _anchors[u.Id] = (u.Position, tick);
                    continue;
                }
                if (!_reportedStuck && tick - anchor.Since > StuckTicks)
                {
                    failures.Add($"tick {tick}: {u.Id} stuck at {u.Position.X:F1},{u.Position.Y:F1} on a move to {u.Order.Point.X:F1},{u.Order.Point.Y:F1}");
                    _reportedStuck = true;
                }
            }
        }

        private static bool Finite(Vec2 v) => !float.IsNaN(v.X) && !float.IsNaN(v.Y) && !float.IsInfinity(v.X) && !float.IsInfinity(v.Y);
    }
}
