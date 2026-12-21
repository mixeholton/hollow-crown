using System;
using System.Collections.Generic;
using System.IO;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// Plays the golden replays in whatever runtime runs this (the editor's Mono, a Mono player, an IL2CPP player) and
    /// says whether the sim there plays the server's matches to the server's hashes (docs/BLUEPRINT.md, Unity
    /// project row). A player started with <see cref="Flag"/> runs the check before its first scene, writes the
    /// report to the file named after the flag and quits: exit 0 when every replay matched, 3 when one did not, 4 when
    /// the check could not run. <c>tools/unity.sh players</c> builds such players and reads their reports.
    /// </summary>
    public static class PlayerReplayCheck
    {
        public const string Flag = "-hc-replay-check";
        public const string Matched = "REPLAY CHECK: MATCH";
        public const string Different = "REPLAY CHECK: DIFFERENT";

        public sealed class Report
        {
            public readonly List<string> Lines = new List<string>();
            public bool AllMatch { get; internal set; }
            /// <summary>Of 100,000 random pairs, how many <c>a * a + b * b</c> this runtime rounds otherwise than .NET.</summary>
            public int WiderFloatSums { get; internal set; }
        }

        /// <summary>The runtime this was compiled for: a player's scripting backend, or the editor's.</summary>
        public static string Runtime
        {
            get
            {
#if ENABLE_IL2CPP
                return "IL2CPP";
#else
                return Application.isEditor ? "Mono (editor)" : "Mono";
#endif
            }
        }

        /// <summary>In a player, the replays copied in beside the content at build time; in the editor, the repository's.</summary>
        public static string ReplayFolder => Application.isEditor
            ? Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "replays", "golden"))
            : Path.Combine(Application.streamingAssetsPath, "replays");

        /// <summary>The file a player was asked to write its report to, or null when it was started without <see cref="Flag"/>.</summary>
        public static string? ReportFile(string[] args)
        {
            for (int i = 0; i < args.Length; i++)
                if (args[i] == Flag)
                    return i + 1 < args.Length && !args[i + 1].StartsWith("-", StringComparison.Ordinal)
                        ? args[i + 1]
                        : throw new ArgumentException($"{Flag} needs a file to write the report to");
            return null;
        }

        /// <summary>Every *.hcr in <paramref name="replays"/> (by name) played on <paramref name="content"/>.</summary>
        public static Report Run(GameContent content, string replays)
        {
            var report = new Report();
            report.Lines.Add($"runtime: {Runtime}, Unity {Application.unityVersion}");
            report.WiderFloatSums = WiderFloatSums();
            report.Lines.Add($"float sums: {report.WiderFloatSums} of 100000 rounded otherwise than .NET");

            string[] files = Directory.GetFiles(replays, "*.hcr");
            Array.Sort(files, StringComparer.Ordinal);
            if (files.Length == 0) throw new InvalidOperationException($"no replays in {replays}");
            bool all = true;
            foreach (string file in files)
            {
                Replay replay;
                using (FileStream stream = File.OpenRead(file)) replay = Replay.Read(stream);
                ReplayCheck check = ReplayPlayer.Check(content, replay);
                all &= check.Matches && !check.ContentChanged;
                report.Lines.Add($"{Path.GetFileName(file)}: {check.Summary}");
            }
            report.AllMatch = all;
            report.Lines.Add(all ? Matched : Different);
            return report;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void FromCommandLine()
        {
            if (Application.isEditor) return;
            string? file;
            try { file = ReportFile(Environment.GetCommandLineArgs()); }
            catch (ArgumentException e) { Debug.LogError(e.Message); Application.Quit(4); return; }
            if (file == null) return;

            int code;
            string text;
            try
            {
                Report report = Run(ContentSource.Load(), ReplayFolder);
                text = string.Join("\n", report.Lines) + "\n";
                code = report.AllMatch ? 0 : 3;
            }
            catch (Exception e)
            {
                text = $"runtime: {Runtime}\nthe check failed: {e}\nREPLAY CHECK: FAILED\n";
                code = 4;
            }
            File.WriteAllText(file, text);
            Debug.Log("Hollow Crown: " + text);
            Application.Quit(code);
        }

        private static float _p, _q, _r;

        /// <summary>
        /// How many of 100,000 seeded pairs this runtime computes <c>a * a + b * b</c> for otherwise than .NET, which
        /// rounds each product to float: the editor's Mono keeps the sum at double width (about a quarter differ).
        /// </summary>
        public static int WiderFloatSums()
        {
            var rng = new System.Random(7);
            int wider = 0;
            for (int i = 0; i < 100_000; i++)
            {
                float a = (float)(rng.NextDouble() * 200 - 100), b = (float)(rng.NextDouble() * 200 - 100);
                Plain(a, b);
                Strict(a, b);
                // Compared as stored: a float local or a return value may still be held wide by an optimising JIT.
                if (_r != _p) wider++;
            }
            return wider;
        }

        /// <summary>The sum as the sim writes it, stored once: Mono rounds the double-width sum here, once.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void Plain(float a, float b) => _r = a * a + b * b;

        /// <summary>Each step stored to a static float field, which the runtime must hold as 32 bits: .NET's result.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void Strict(float a, float b)
        {
            _p = a * a;
            _q = b * b;
            _p += _q;
        }
    }
}
