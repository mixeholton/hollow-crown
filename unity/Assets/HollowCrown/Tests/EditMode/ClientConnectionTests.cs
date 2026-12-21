using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The Unity client against the real server (M6 entity views b): the headless server as its own process on this
    /// computer, joined over UDP from Unity's runtime with the same client code the bots use.
    /// </summary>
    public class ClientConnectionTests
    {
        private static string Root => Path.GetFullPath(Path.Combine(Application.dataPath, "..", ".."));
        /// <summary>Built by tools/unity.sh test before Unity starts.</summary>
        private static string ServerDll => Path.Combine(Root, "sim", "artifacts", "bin", "HollowCrown.Server", "release", "HollowCrown.Server.dll");
        private const int Port = 47771;

        private Process? _server;

        [SetUp]
        public void StartServer()
        {
            Assert.That(File.Exists(ServerDll), Is.True, $"no server at {ServerDll}: tools/unity.sh test builds it");
            var start = new ProcessStartInfo("dotnet", $"\"{ServerDll}\" --port {Port} --size 1 --seed 2 --stats-every 0 --content \"{Path.Combine(Root, "content")}\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                WorkingDirectory = Root,
            };
            start.EnvironmentVariables["DOTNET_ROLL_FORWARD"] = "Major"; // a newer runtime will do
            _server = Process.Start(start)!;
            string? first = _server.StandardOutput.ReadLine();
            Assert.That(first, Does.StartWith("server: ").And.Contain($"listening on UDP {Port}"), _server.HasExited ? _server.StandardError.ReadToEnd() : first);
        }

        [TearDown]
        public void StopServer()
        {
            if (_server == null) return;
            if (!_server.HasExited) _server.Kill();
            _server.WaitForExit(5000);
            _server.Dispose();
            _server = null;
        }

        [Test]
        public void The_unity_client_joins_the_server_and_draws_its_team_from_snapshots()
        {
            using var connection = new ClientConnection(ContentSource.Load(), "127.0.0.1", Port, TeamId.Team1, 0);
            ClientLink link = connection.Link;
            var clock = Stopwatch.StartNew();
            int frames = 0, drawn = 0;
            double joinedAt = double.NaN;
            while (clock.Elapsed.TotalSeconds < 15 && (double.IsNaN(joinedAt) || clock.Elapsed.TotalSeconds - joinedAt < 4))
            {
                double now = clock.Elapsed.TotalSeconds;
                if (connection.Frame(now)) drawn++;
                frames++;
                if (double.IsNaN(joinedAt) && connection.Session.State == ClientState.Joined) joinedAt = now;
                Thread.Sleep(8); // about a hundred frames a second
            }
            Debug.Log($"client: joined after {joinedAt:0.00} s, {link.Snapshots} snapshots, {link.InputsSent} inputs, " +
                      $"{drawn} of {frames} frames drawn, render tick {link.RenderTick:0.0} of {link.LatestTick}, clock snaps {link.Clock.Snaps}");
            Assert.That(connection.Session.State, Is.EqualTo(ClientState.Joined), $"refused: {connection.Session.Refusal}");
            Assert.That(joinedAt, Is.LessThan(5), "joined quickly");
            Assert.That(link.Snapshots, Is.InRange(100, 130), "about 30 a second for 4 s");
            Assert.That(link.InputsSent, Is.InRange(100, 130), "30 inputs a second");
            Assert.That(link.RenderTick, Is.InRange(link.LatestTick - 6.0, link.LatestTick - 1.5), "drawn about 100 ms behind");
            Assert.That(link.View.Tick, Is.EqualTo(link.LatestTick));
            bool mine = false;
            for (int i = 0; i < link.Interpolator.Count; i++) mine |= link.Interpolator[i].Id == connection.Session.Claimant;
            Assert.That(mine, Is.True, "its own Claimant is drawn");
            Assert.That(link.Interpolator.Count, Is.GreaterThan(10), "and its team's structures");
            UnitScene scene = connection.Scene;
            Assert.That(scene.Count, Is.EqualTo(link.Interpolator.Count), "the scene is drawn from the same frame");
            bool claimant = false;
            for (int i = 0; i < scene.Count; i++)
                claimant |= scene[i].Id == connection.Session.Claimant && scene[i].Kind == UnitKind.Claimant && scene[i].Team == TeamId.Team1;
            Assert.That(claimant, Is.True, "its Claimant is in the scene as one");
        }
    }
}
