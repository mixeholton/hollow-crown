using System;
using System.Collections.Generic;
using System.IO;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Harness
{
    /// <summary>
    /// <c>replay record</c>, <c>replay check</c> and <c>replay rerecord</c> (docs/BLUEPRINT.md §10, golden replays).
    /// A recording plays the soak's first line-up for the options given and keeps those options in the replay's note,
    /// so <c>rerecord</c> can make it again after an intended gameplay change. Exit 0: all matched (or recorded);
    /// 1: a replay went another way; 2: a bad command line or file.
    /// </summary>
    public static class ReplayCommands
    {
        public static int Run(string[] args)
        {
            try
            {
                string verb = args.Length > 1 ? args[1] : "";
                switch (verb)
                {
                    case "record": return Record(args);
                    case "check": return Check(args);
                    case "rerecord": return Rerecord(args);
                    default: throw new ArgumentException("replay needs 'record', 'check' or 'rerecord'");
                }
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidDataException || e is IOException)
            {
                Console.Error.WriteLine(e.Message);
                Console.Error.WriteLine(Program.Usage);
                return 2;
            }
        }

        /// <summary>Plays and records the match the options describe (the soak's line-up 0) to its end or the time limit.</summary>
        public static Replay Record(GameContent content, SoakOptions options, string note)
        {
            MatchConfig config = Soak.Lineup(content, options, 0);
            MatchSession session = MatchFactory.Create(content, config);
            BotMatch.Factory one = Soak.Bots(options.Team1Bots), two = Soak.Bots(options.Team2Bots);
            IBot[] bots = BotMatch.Seat(session, content, config, (u, seat, phase) => u.Team == TeamId.Team1 ? one(u, seat, phase) : two(u, seat, phase));
            var driver = new BotDriver(session.World, bots);
            var recorder = new ReplayRecorder(session, content, config, note);
            long maxTicks = (long)(options.MaxMinutes * 60 * SimInfo.TicksPerSecond);
            while (!session.World.IsOver && session.World.Tick < maxTicks)
            {
                driver.Think();
                recorder.Step();
            }
            return recorder.Finish();
        }

        /// <summary>The options of a <c>replay record</c> command line, without --out and --content (which belong to one machine).</summary>
        public static (SoakOptions Options, string Out, string? Content, string Note) ParseRecord(string[] args)
        {
            var rest = new List<string>();
            string? output = null;
            for (int i = 2; i < args.Length; i++)
            {
                if (args[i] == "--out")
                {
                    if (i + 1 >= args.Length) throw new ArgumentException("--out needs a file");
                    output = args[++i];
                }
                else rest.Add(args[i]);
            }
            if (output == null) throw new ArgumentException("replay record needs --out FILE");
            var options = new SoakOptions { Command = "replay", Matches = 1 };
            string[] list = rest.ToArray();
            string? content = Program.ReadOptions(list, 0, options);
            var kept = new List<string>();
            for (int i = 0; i < list.Length; i++)
            {
                if (list[i] == "--content") { i++; continue; }
                kept.Add(list[i]);
            }
            return (options, output, content, string.Join(" ", kept));
        }

        private static int Record(string[] args)
        {
            var (options, output, contentDir, note) = ParseRecord(args);
            GameContent content = Load(contentDir);
            Replay replay = Record(content, options, note);
            Save(replay, output);
            Console.WriteLine($"recorded {output}: {Describe(replay)}");
            return 0;
        }

        private static int Check(string[] args)
        {
            var (files, contentDir) = Files(args);
            GameContent content = Load(contentDir);
            int different = 0;
            foreach (string file in files)
            {
                ReplayCheck check = ReplayPlayer.Check(content, LoadReplay(file));
                if (!check.Matches) different++;
                Console.WriteLine($"  {Path.GetFileName(file)}: {check.Summary}");
            }
            Console.WriteLine(different == 0
                ? $"REPLAYS: PASS ({files.Count} matched)"
                : $"REPLAYS: FAIL ({different} of {files.Count} went another way; if the change is intended, run 'replay rerecord' and commit the files with the reason)");
            return different == 0 ? 0 : 1;
        }

        private static int Rerecord(string[] args)
        {
            var (files, contentDir) = Files(args);
            GameContent content = Load(contentDir);
            foreach (string file in files)
            {
                Replay old = LoadReplay(file);
                string[] recordArgs = ("replay record --out " + file + " " + old.Note).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                var (options, _, _, note) = ParseRecord(recordArgs);
                Replay replay = Record(content, options, note);
                Save(replay, file);
                Console.WriteLine($"recorded {file} again: {Describe(replay)}");
            }
            return 0;
        }

        private static (List<string> Files, string? Content) Files(string[] args)
        {
            var files = new List<string>();
            string? content = null;
            for (int i = 2; i < args.Length; i++)
            {
                if (args[i] == "--content")
                {
                    if (i + 1 >= args.Length) throw new ArgumentException("--content needs a folder");
                    content = args[++i];
                }
                else if (args[i].StartsWith("--", StringComparison.Ordinal)) throw new ArgumentException($"unknown option {args[i]}");
                else files.Add(args[i]);
            }
            if (files.Count == 0) throw new ArgumentException("name at least one replay file");
            return (files, content);
        }

        public static string Describe(Replay r)
        {
            long seconds = r.EndTick / SimInfo.TicksPerSecond;
            return $"{string.Join(",", r.Team1)} v {string.Join(",", r.Team2)}, {r.Result} at {seconds / 60}:{seconds % 60:00}, " +
                   $"{r.Commands.Count} commands, {r.Checkpoints.Count} checkpoints ({r.Note})";
        }

        private static GameContent Load(string? contentDir)
        {
            string root = contentDir ?? Program.FindContent();
            return GameContent.Load(relative => File.ReadAllText(Path.Combine(root, relative)));
        }

        private static Replay LoadReplay(string file)
        {
            using FileStream stream = File.OpenRead(file);
            return Replay.Read(stream);
        }

        private static void Save(Replay replay, string file)
        {
            string? dir = Path.GetDirectoryName(Path.GetFullPath(file));
            if (dir != null) Directory.CreateDirectory(dir);
            using FileStream stream = File.Create(file);
            replay.Write(stream);
        }
    }
}
