using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The whole client in play mode (M6): the greybox scene with a <see cref="ClientRunner"/> in it joins the real
    /// server, in its own process, whose bots play the other seats; a test mouse and keyboard play this one. Any error
    /// or exception logged on the way fails the test, as Unity's test runner has it.
    /// </summary>
    public class BotMatchTests : InputTestFixture
    {
        private const int Port = 47773;

        private Keyboard _keyboard = null!;
        private Mouse _mouse = null!;
        private TestServer? _server;
        private ClientRunner? _runner;
        private int _frameRate, _vSync;
        private readonly List<string> _warnings = new List<string>();

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            (_frameRate, _vSync) = (Application.targetFrameRate, QualitySettings.vSyncCount);
            (Application.targetFrameRate, QualitySettings.vSyncCount) = (60, 0);
            _warnings.Clear();
            Application.logMessageReceived += Hear;
        }

        public override void TearDown()
        {
            Application.logMessageReceived -= Hear;
            if (_runner != null) Object.DestroyImmediate(_runner.gameObject);
            _runner = null;
            _server?.Dispose();
            _server = null;
            (Application.targetFrameRate, QualitySettings.vSyncCount) = (_frameRate, _vSync);
            base.TearDown();
        }

        private void Hear(string message, string stack, LogType type)
        {
            if (type == LogType.Warning) _warnings.Add(message);
        }

        private static HollowCrown.Sim.Setup.GameContent? _content;
        private static HollowCrown.Sim.Setup.GameContent Content => _content ??= ContentSource.Load();

        private static double Now => Time.realtimeSinceStartupAsDouble;

        /// <summary>The scene, then the runner in it, and frames until it has joined and drawn.</summary>
        private IEnumerator Join(int size, TeamId team, int pick)
        {
            _server = TestServer.Start(Port, size: size, wait: 1);
            yield return SceneManager.LoadSceneAsync("Greybox", LoadSceneMode.Single);
            var holder = new GameObject("Client");
            holder.SetActive(false);
            _runner = holder.AddComponent<ClientRunner>();
            _runner.Join("127.0.0.1", Port, team, pick);
            holder.SetActive(true);
            yield return Until(10, "joined, with its panel shown and its Claimant drawn", () => _runner.Connection?.Session.State == ClientState.Joined && _runner.Hud!.Shown &&
                _runner.Views!.TryGet(_runner.Connection.Session.Claimant, out _));
        }

        private static IEnumerator Until(double seconds, string what, Func<bool> done, Action? everyFrame = null)
        {
            double end = Now + seconds;
            while (!done())
            {
                Assert.That(Now, Is.LessThan(end), $"not within {seconds} s: {what}");
                yield return null;
                everyFrame?.Invoke();
            }
        }

        /// <summary>Down for two frames, then up: what a tap is to a running game.</summary>
        private IEnumerator Tap(ButtonControl button)
        {
            Press(button, queueEventOnly: true);
            yield return null;
            yield return null;
            Release(button, queueEventOnly: true);
            yield return null;
        }

        private IEnumerator Click(Vector2 place, ButtonControl button)
        {
            Rect whole = _runner!.Hud!.Screen.worldBound;
            var pixel = new Vector2((place.x - whole.x) / whole.width * Screen.width, (1f - (place.y - whole.y) / whole.height) * Screen.height);
            Set(_mouse.position, pixel, queueEventOnly: true);
            yield return null;
            yield return Tap(button);
        }

        private Vec2 Mine()
        {
            UnitScene scene = _runner!.Connection!.Scene;
            for (int i = 0; i < scene.Count; i++)
                if (scene[i].Id == _runner.Connection.Session.Claimant) return scene[i].Position;
            Assert.Fail("the own Claimant is not in the scene");
            return default;
        }

        [UnityTest, Timeout(180_000)]
        public IEnumerator A_player_plays_the_first_minute_of_a_five_a_side_with_mouse_and_keyboard()
        {
            yield return Join(5, TeamId.Team1, 2);
            ClientRunner runner = _runner!;
            ClientLink link = runner.Connection!.Link;
            double joined = Now;
            int snapshots = link.Snapshots, frames = 0;
            var times = new List<float>();
            var garbage = new List<long>();
            using var allocated = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");

            void Check()
            {
                frames++;
                times.Add(Time.unscaledDeltaTime * 1000f);
                garbage.Add(allocated.LastValue);
                Assert.That(runner.Connection.Session.State, Is.EqualTo(ClientState.Joined));
                Assert.That(runner.Views!.Live, Is.EqualTo(runner.Connection.Scene.Count), "every unit in the scene is drawn");
                Assert.That(runner.Hud!.Shown, Is.True);
            }

            Assert.That(link.Score.Count, Is.EqualTo(10));
            Assert.That(FindMap().Built, Is.Not.Null);
            Vec2 start = Mine();

            // The match waited: the first gold and skill point are the player's. Ctrl + Q learns the first ability.
            Assert.That((link.Hud.Gold, link.Hud.SkillPoints), Is.EqualTo((Content.Economy.StartingGold, 1)));
            Press(_keyboard.leftCtrlKey, queueEventOnly: true);
            yield return Tap(_keyboard.qKey);
            Release(_keyboard.leftCtrlKey, queueEventOnly: true);
            yield return Until(3, "the first ability learned", () => link.Hud.Ability(0).Rank == 1, Check);

            // P opens the shop; a click buys, a click on the piece sells it, and another buys.
            yield return Tap(_keyboard.pKey);
            Assert.That(runner.Shop!.Shown, Is.True);
            yield return null;
            int piece = Enumerable.Range(0, link.Hud.Shop.Count).First(i => link.Hud.Shop[i].CanBuy);
            yield return Click(runner.Shop.Card(piece).Root.worldBound.center, _mouse.leftButton);
            yield return Until(3, "the piece bought", () => link.Hud.Regalia(0)?.Id == Content.Regalia[piece].Id, Check);
            int gold = link.Hud.Gold;
            yield return Click(runner.Shop.Held(0).worldBound.center, _mouse.leftButton);
            yield return Until(3, "the piece sold", () => link.Hud.Regalia(0) == null && link.Hud.Gold > gold, Check);
            piece = Enumerable.Range(0, link.Hud.Shop.Count).Last(i => link.Hud.Shop[i].CanBuy);
            yield return Click(runner.Shop.Card(piece).Root.worldBound.center, _mouse.leftButton);
            yield return Until(3, "another bought", () => link.Hud.Regalia(0)?.Id == Content.Regalia[piece].Id, Check);
            yield return Tap(_keyboard.pKey);
            Assert.That(runner.Shop.Shown, Is.False);

            // The board while Tab is held.
            Press(_keyboard.tabKey, queueEventOnly: true);
            yield return null;
            yield return null;
            Assert.That(runner.Score!.Shown, Is.True);
            Assert.That(runner.Score.Row(0, 2).Name.text, Is.EqualTo(link.Score[2].Name));
            Assert.That(link.Score[2].Side, Is.EqualTo(BarSide.Own));
            Release(_keyboard.tabKey, queueEventOnly: true);
            yield return null;
            yield return null;
            Assert.That(runner.Score.Shown, Is.False);

            // A right click on the minimap walks down the middle lane, and the camera goes along.
            var lane = new Vec2(45f, 55f);
            yield return Click(runner.Map!.PlaceOf(lane), _mouse.rightButton);
            yield return Until(20, "walked to the lane", () => Vec2.Distance(Mine(), start) > 25f, Check);
            Vector3 seen = Camera.main.WorldToViewportPoint(MapSpace.ToWorld(Mine()));
            Assert.That(seen.z > 0f && seen.x > 0.25f && seen.x < 0.75f && seen.y > 0.25f && seen.y < 0.75f, Is.True, $"the camera follows: {seen}");

            // The ability learned: its key aims, a left click on the ground beside the Claimant casts.
            const int slot = 0;
            Assert.That(link.Hud.Ability(slot).CooldownSeconds, Is.Zero);
            Rect whole = runner.Hud!.Screen.worldBound;
            Set(_mouse.position, new Vector2(Screen.width * 0.6f, Screen.height * 0.5f), queueEventOnly: true);
            yield return Tap(_keyboard.qKey);
            yield return Click(whole.position + new Vector2(whole.width * 0.6f, whole.height * 0.5f), _mouse.leftButton);
            yield return Until(3, "the ability cast", () => link.Hud.Ability(slot).CooldownSeconds > 0f, Check);

            // A and a left click on the minimap: on toward the middle, fighting what comes.
            float before = Mine().X;
            yield return Tap(_keyboard.aKey);
            yield return Click(runner.Map.PlaceOf(new Vec2(80f, 55f)), _mouse.leftButton);
            yield return Until(10, "walking on", () => Mine().X > before + 5f, Check);
            yield return Until(70, "a minute played", () => Now - joined > 60, Check);

            double seconds = Now - joined;
            times.Sort();
            garbage.Sort();
            Debug.Log($"smoke: {frames} frames in {seconds:0.0} s, {Screen.width} x {Screen.height}, frame p50 {times[times.Count / 2]:0.0} ms, " +
                      $"p99 {times[(int)(times.Count * 0.99)]:0.0} ms, worst {times[times.Count - 1]:0.0} ms; {link.Snapshots - snapshots} snapshots, " +
                      $"clock snaps {link.Clock.Snaps}, {runner.Views!.Created} unit objects; {link.Hud.Gold} gold, level {link.Hud.Level}; {_warnings.Count} warnings; " +
                      $"garbage a frame, the test's own included: p50 {garbage[garbage.Count / 2]} B, p99 {garbage[(int)(garbage.Count * 0.99)]} B");
            Assert.That((link.Snapshots - snapshots) / seconds, Is.InRange(28, 31), "thirty snapshots a second");
            Assert.That(link.Hud.MatchSeconds, Is.GreaterThan(58));
            Assert.That(runner.Bars!.Count, Is.GreaterThan(0));
            Assert.That(_warnings, Is.Empty);

            // Gone, it leaves nothing of its own behind.
            Object.Destroy(runner.gameObject);
            _runner = null;
            yield return null;
            yield return null;
            Assert.That(Object.FindObjectsByType<UIDocument>(), Is.Empty);
            Assert.That(Object.FindObjectsByType<Transform>().Count(t => t.name == "Unit"), Is.Zero);
        }

        /// <summary>A Team 2 player sees the own side in blue too: the map drawn again and the units in the swapped colours.</summary>
        [UnityTest, Timeout(60_000)]
        public IEnumerator A_team_2_player_sees_the_own_side_in_the_own_colour()
        {
            yield return SceneManager.LoadSceneAsync("Greybox", LoadSceneMode.Single);
            Material? blue = FindMap().Materials.Team1, red = FindMap().Materials.Team2;
            yield return Join(1, TeamId.Team2, 0);
            ClientRunner runner = _runner!;
            MapView map = FindMap();
            Assert.That((map.Materials.Team1!.color, map.Materials.Team2!.color), Is.EqualTo((red!.color, blue!.color)));
            Assert.That(map.transform.childCount, Is.EqualTo(1), "drawn once");
            runner.Views!.TryGet(runner.Connection!.Session.Claimant, out UnitObject mine);
            Assert.That(mine.Body.sharedMaterial.color, Is.EqualTo(blue.color));
        }

        private static MapView FindMap() => Object.FindAnyObjectByType<MapView>();
    }
}
