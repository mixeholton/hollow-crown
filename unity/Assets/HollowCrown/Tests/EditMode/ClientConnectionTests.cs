using System;
using System.Diagnostics;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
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
        private const int Port = 47771;

        private TestServer? _server;

        [SetUp]
        public void StartServer() => _server = TestServer.Start(Port);

        [TearDown]
        public void StopServer()
        {
            _server?.Dispose();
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

        /// <summary>
        /// M6 prediction (c): sent 6 m up open ground, the own Claimant's object walks within a few frames, ahead of
        /// where the snapshots drawn have it, never backward, and stops where the server stops it.
        /// </summary>
        [Test]
        public void The_own_claimants_object_walks_where_it_is_predicted_ahead_of_the_snapshots()
        {
            var root = new GameObject("Units");
            GreyboxMaterials materials = GreyboxMaterials.CreateDefault();
            var views = new UnitViews(root.transform, materials);
            var cameraObject = new GameObject("Camera");
            var camera = cameraObject.AddComponent<Camera>();
            var player = new PlayerCamera(camera, ContentSource.Load().Map);
            player.Rig.Locked = true;
            using UnityEngine.InputSystem.InputActionMap map = ControlBindings.CreateDefault();
            var driver = new ControlsDriver(map);
            try
            {
                using var connection = new ClientConnection(ContentSource.Load(), "127.0.0.1", Port, TeamId.Team1, 0);
                ClientLink link = connection.Link;
                var clock = Stopwatch.StartNew();
                Vector3 Frame()
                {
                    double at = clock.Elapsed.TotalSeconds;
                    connection.Frame(at);
                    player.Frame(at, driver, false, connection.Scene, connection.Session.Claimant);
                    views.Apply(connection.Scene, at);
                    Thread.Sleep(8);
                    return views.TryGet(connection.Session.Claimant, out UnitObject view) ? view.Root.transform.localPosition : Vector3.zero;
                }
                while (clock.Elapsed.TotalSeconds < 10 && link.Own.Id.IsNone) Frame();
                Assert.That(link.Own.Id, Is.EqualTo(connection.Session.Claimant), $"joined: {connection.Session.State}");
                // A bot had the seat until we joined and may have walked it off: home first, and standing.
                var home = new Vec2(5, 64);
                var target = new Vec2(5, 70);
                connection.Session.Queue(Command.Move(connection.Session.Claimant, home));
                Vector3 start = Vector3.zero;
                double homeBy = clock.Elapsed.TotalSeconds + 10, stoodFrom = clock.Elapsed.TotalSeconds;
                while (clock.Elapsed.TotalSeconds < homeBy && clock.Elapsed.TotalSeconds < stoodFrom + 0.5)
                {
                    start = Frame();
                    if (Vector3.Distance(start, MapSpace.ToWorld(home)) > 0.005f) stoodFrom = clock.Elapsed.TotalSeconds;
                }
                Assert.That(Vector3.Distance(start, MapSpace.ToWorld(home)), Is.LessThan(0.01f), "home");

                connection.Session.Queue(Command.Move(connection.Session.Claimant, target));
                double clicked = clock.Elapsed.TotalSeconds, moved = double.NaN, stopped = double.NaN;
                Vector3 goal = MapSpace.ToWorld(target), last = start;
                float back = 0f, aheadSum = 0f, offCentre = 0f;
                int walking = 0;
                while (clock.Elapsed.TotalSeconds < clicked + 4)
                {
                    double now = clock.Elapsed.TotalSeconds - clicked;
                    Vector3 at = Frame();
                    Assert.That(Vector3.Distance(at, MapSpace.ToWorld(link.Own.Position)), Is.LessThan(1e-4f), "the object is where it is predicted");
                    if (double.IsNaN(moved) && Vector3.Distance(at, start) > 0.01f) moved = now;
                    if (double.IsNaN(stopped) && Vector3.Distance(at, goal) < 0.01f) stopped = now;
                    back = Mathf.Max(back, Vector3.Distance(at, goal) - Vector3.Distance(last, goal));
                    last = at;
                    offCentre = Mathf.Max(offCentre, Vector3.Distance(at, MapSpace.ToWorld(player.Rig.Focus)));
                    if (now < 0.3 || !double.IsNaN(stopped)) continue;
                    for (int i = 0; i < link.Interpolator.Count; i++)
                    {
                        if (link.Interpolator[i].Id != link.Own.Id) continue;
                        aheadSum += Vector3.Distance(MapSpace.ToWorld(link.Interpolator[i].Position), goal) - Vector3.Distance(at, goal);
                        walking++;
                    }
                }
                float ahead = walking > 0 ? aheadSum / walking : 0f;
                Debug.Log($"own claimant: moved {moved * 1000:0} ms after the order, {ahead:0.00} m ahead of the snapshots drawn over {walking} frames, " +
                          $"back by {back * 100:0.0} cm at most, there after {stopped:0.00} s; lead {link.Prediction.Lead:0.0} ticks; at most {offCentre:0.00} m off the camera's centre");
                Assert.That(moved, Is.LessThan(0.1), "a frame, the input's tick and the tick it applies on");
                Assert.That(walking, Is.GreaterThan(50));
                Assert.That(ahead, Is.GreaterThan(0.3f), "a hundred milliseconds and the line's length ahead");
                Assert.That(back, Is.LessThan(0.03f), "never pulled back enough to see");
                Assert.That(stopped, Is.LessThan(2.5), "6 m at a walk");
                Assert.That(Vector3.Distance(last, goal), Is.LessThan(0.01f), "and stands there");
                Assert.That(offCentre, Is.InRange(0.1f, 0.6f), "the locked camera walks with it, a tenth of a second behind");
                Assert.That(Vector3.Distance(MapSpace.ToWorld(player.Rig.Focus), goal), Is.LessThan(0.02f));
            }
            finally
            {
                views.Dispose();
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(root);
                foreach (Material? m in materials.All)
                    if (m != null) UnityEngine.Object.DestroyImmediate(m);
            }
        }
    }
}
