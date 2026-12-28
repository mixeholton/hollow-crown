using System;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace HollowCrown.Tests
{
    /// <summary>The headless match server as its own process on this computer, for tests that join it over UDP.</summary>
    public sealed class TestServer : IDisposable
    {
        public static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        /// <summary>Built by tools/unity.sh test before Unity starts.</summary>
        public static string ServerDll => Path.Combine(Root, "sim", "artifacts", "bin", "HollowCrown.Server", "release", "HollowCrown.Server.dll");

        private readonly Process _process;

        private TestServer(Process process) => _process = process;

        /// <summary>A match on this port, bots in every seat nobody joins, begun when <paramref name="wait"/> players are in; returns once the server says it listens. With <paramref name="lobby"/> private matches instead; with <paramref name="pick"/> that Claimant plays in Team 1.</summary>
        public static TestServer Start(int port, int seed = 2, int size = 1, int wait = 0, bool choose = false, bool lobby = false, string? pick = null)
        {
            Assert.That(File.Exists(ServerDll), Is.True, $"no server at {ServerDll}: tools/unity.sh test builds it");
            var start = new ProcessStartInfo("dotnet", $"\"{ServerDll}\" --port {port} --size {size} --stats-every 0{(lobby ? " --lobby 3" : $" --wait {wait} --seed {seed}{(choose ? " --choose 0" : "")}{(pick != null ? " --pick " + pick : "")}")} --content \"{Path.Combine(Root, "content")}\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = Root,
            };
            start.EnvironmentVariables["DOTNET_ROLL_FORWARD"] = "Major"; // a newer runtime will do
            Process process = Process.Start(start)!;
            string? first = process.StandardOutput.ReadLine();
            if (first == null || !first.StartsWith("server: ") || !first.Contains($"listening on UDP {port}"))
            {
                string why = process.HasExited ? process.StandardError.ReadToEnd() : first ?? "(nothing)";
                if (!process.HasExited) process.Kill();
                process.Dispose();
                Assert.Fail($"the server did not start: {why}");
            }
            return new TestServer(process);
        }

        public void Dispose()
        {
            if (!_process.HasExited) _process.Kill();
            _process.WaitForExit(5000);
            _process.Dispose();
        }
    }
}
