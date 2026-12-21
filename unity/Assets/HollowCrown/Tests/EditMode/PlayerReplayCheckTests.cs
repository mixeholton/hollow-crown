using System;
using System.IO;
using HollowCrown.View;
using NUnit.Framework;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The replay check a player runs (the IL2CPP determinism check, M6), run here in the editor's Mono, which is
    /// known to play another match (ProjectTests): so the report must say so, not claim a match.
    /// </summary>
    public class PlayerReplayCheckTests
    {
        [Test]
        public void A_player_is_asked_for_the_check_by_a_flag_and_a_file()
        {
            Assert.That(PlayerReplayCheck.ReportFile(new[] { "HollowCrown.exe", "-batchmode" }), Is.Null);
            Assert.That(PlayerReplayCheck.ReportFile(new[] { "HollowCrown.exe", "-batchmode", "-hc-replay-check", @"C:\r.txt", "-logFile", "x" }),
                Is.EqualTo(@"C:\r.txt"));
            Assert.Throws<ArgumentException>(() => PlayerReplayCheck.ReportFile(new[] { "HollowCrown.exe", "-hc-replay-check" }));
            Assert.Throws<ArgumentException>(() => PlayerReplayCheck.ReportFile(new[] { "HollowCrown.exe", "-hc-replay-check", "-logFile" }));
        }

        [Test]
        public void In_the_editor_the_report_says_the_replay_went_another_way_and_why()
        {
            string folder = Path.Combine(Path.GetTempPath(), "hc-replay-check-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                File.Copy(Path.Combine(PlayerReplayCheck.ReplayFolder, "1v1_medium.hcr"), Path.Combine(folder, "1v1_medium.hcr"));
                PlayerReplayCheck.Report report = PlayerReplayCheck.Run(ContentSource.Load(), folder);
                UnityEngine.Debug.Log(string.Join("\n", report.Lines));

                Assert.That(report.Lines[0], Does.StartWith("runtime: Mono (editor), Unity 6000."));
                Assert.That(report.WiderFloatSums, Is.GreaterThan(10_000), "the editor rounds a quarter of the sums wide");
                Assert.That(report.Lines[1], Is.EqualTo($"float sums: {report.WiderFloatSums} of 100000 rounded otherwise than .NET"));
                Assert.That(report.Lines[2], Does.StartWith("1v1_medium.hcr: went another way by "));
                Assert.That(report.AllMatch, Is.False);
                Assert.That(report.Lines[^1], Is.EqualTo(PlayerReplayCheck.Different));
                Assert.That(report.Lines.Count, Is.EqualTo(4));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Test]
        public void A_folder_without_replays_is_an_error_not_a_match()
        {
            string folder = Path.Combine(Path.GetTempPath(), "hc-replay-check-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try
            {
                Assert.Throws<InvalidOperationException>(() => PlayerReplayCheck.Run(ContentSource.Load(), folder));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
