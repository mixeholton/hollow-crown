using System;
using System.Globalization;
using System.IO;
using HollowCrown.Sim;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Harness
{
    /// <summary>
    /// <c>dotnet run --project sim/HollowCrown.Harness -c Release -- soak [options]</c>. Exit code 0 when every match
    /// kept every invariant, 1 when one broke, 2 for a bad command line.
    /// </summary>
    public static class Program
    {
        public const string Usage =
            "usage: soak|balance [--matches N] [--size 1|3|5] [--seed N] [--bots dummy|easy|medium|hard] [--vs ...]\n" +
            "            [--minutes M] [--parallel P] [--mirror] [--roster first|all] [--content DIR]\n" +
            "       replay record --out FILE [--size --seed --bots --vs --minutes --content]\n" +
            "       replay check FILE... [--content DIR]   |   replay rerecord FILE... [--content DIR]\n" + Chaos.Usage;

        public static int Main(string[] args)
        {
            if (args.Length > 0 && args[0] == "replay") return ReplayCommands.Run(args);
            if (args.Length > 0 && args[0] == "chaos")
                return Chaos.Command(args, dir =>
                {
                    string root = dir ?? FindContent();
                    return GameContent.Load(relative => File.ReadAllText(Path.Combine(root, relative)));
                });
            SoakOptions options;
            string? contentDir;
            try
            {
                (options, contentDir) = Parse(args);
            }
            catch (ArgumentException e)
            {
                Console.Error.WriteLine(e.Message);
                Console.Error.WriteLine(Usage);
                return 2;
            }

            string root = contentDir ?? FindContent();
            GameContent content = GameContent.Load(relative => File.ReadAllText(Path.Combine(root, relative)));
            Console.WriteLine($"{options.Command}: {options.Matches} matches, {options.TeamSize}v{options.TeamSize}, {options.Team1Bots} v {options.Team2Bots}, " +
                              $"seed {options.Seed}, {options.Parallel} at once");
            SoakReport report = Soak.Run(content, options, m => Console.WriteLine(Line(m)));
            Console.WriteLine(Summary(report, options));
            if (options.Command == "balance") Console.WriteLine(Balance.Of(report.Matches).Report()); // a report, never a failure
            return report.Passed ? 0 : 1;
        }

        public static string Line(MatchReport m)
        {
            string result = m.Result == MatchResult.Team1Won ? "team 1 won" : m.Result == MatchResult.Team2Won ? "team 2 won" : "no winner";
            string failures = m.Failures.Count == 0 ? "" : "  FAILED: " + string.Join("; ", m.Failures);
            return $"  #{m.Index,-3} {string.Join(",", Short(m.Team1))} v {string.Join(",", Short(m.Team2))}: {result} at {m.Minutes:F1} min, {m.AllocatedBytes / 1024} KiB allocated, hash {m.Hash:x16}{failures}";
        }

        public static string Summary(SoakReport r, SoakOptions options)
        {
            int one = 0, two = 0;
            foreach (MatchReport m in r.Matches)
            {
                if (m.Result == MatchResult.Team1Won) one++;
                else if (m.Result == MatchResult.Team2Won) two++;
            }
            string timing = string.Format(CultureInfo.InvariantCulture, "ms/tick p50 {0:F3} p95 {1:F3} p99 {2:F3} max {3:F3}", r.P50Ms, r.P95Ms, r.P99Ms, r.MaxMs);
            string noisy = options.Parallel > 1 ? $" ({options.Parallel} matches at once: use --parallel 1 for clean timings)" : "";
            return $"soak: team 1 won {one}, team 2 won {two} of {r.Matches.Count}; {timing}{noisy}; wall {r.Wall.TotalSeconds:F1} s\n" +
                   (r.Passed ? "SOAK: PASS" : $"SOAK: FAIL ({r.Failures} broken invariants)");
        }

        private static string[] Short(string[] ids) => Array.ConvertAll(ids, id => id.StartsWith("claimant.", StringComparison.Ordinal) ? id.Substring(9) : id);

        public static (SoakOptions, string?) Parse(string[] args)
        {
            if (args.Length == 0 || (args[0] != "soak" && args[0] != "balance")) throw new ArgumentException("the commands are 'soak', 'balance', 'replay' and 'chaos'");
            var o = new SoakOptions { Command = args[0] };
            if (o.Command == "balance")
            {
                // docs/BLUEPRINT.md §6.3: Hard against Hard, every five-a-side line-up once.
                o.Team1Bots = o.Team2Bots = "hard";
                o.Matches = 32;
            }
            return (o, ReadOptions(args, 1, o));
        }

        /// <summary>Reads the match options from <paramref name="args"/>[<paramref name="start"/>] on into <paramref name="o"/>; returns --content.</summary>
        public static string? ReadOptions(string[] args, int start, SoakOptions o)
        {
            string? content = null;
            for (int i = start; i < args.Length; i++)
            {
                string flag = args[i];
                if (flag == "--mirror")
                {
                    o.Mirror = true;
                    continue;
                }
                if (i + 1 >= args.Length) throw new ArgumentException($"{flag} needs a value");
                string value = args[++i];
                switch (flag)
                {
                    case "--matches": o.Matches = Positive(flag, value); break;
                    case "--size":
                        o.TeamSize = Positive(flag, value);
                        if (o.TeamSize != 1 && o.TeamSize != 3 && o.TeamSize != 5) throw new ArgumentException("--size is 1, 3 or 5");
                        break;
                    case "--seed": o.Seed = ulong.Parse(value, CultureInfo.InvariantCulture); break;
                    case "--bots": Soak.Bots(value); o.Team1Bots = value; break;
                    case "--vs": Soak.Bots(value); o.Team2Bots = value; break;
                    case "--minutes":
                        o.MaxMinutes = double.Parse(value, CultureInfo.InvariantCulture);
                        if (!(o.MaxMinutes > 0)) throw new ArgumentException("--minutes must be above 0");
                        break;
                    case "--roster":
                        if (value != "first" && value != "all") throw new ArgumentException($"--roster is first (two of every role) or all, not '{value}'");
                        o.Roster = value;
                        break;
                    case "--parallel": o.Parallel = Positive(flag, value); break;
                    case "--content": content = value; break;
                    default: throw new ArgumentException($"unknown option {flag}");
                }
            }
            return content;
        }

        private static int Positive(string flag, string value)
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) || n < 1)
                throw new ArgumentException($"{flag} needs a whole number of 1 or more, not '{value}'");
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
