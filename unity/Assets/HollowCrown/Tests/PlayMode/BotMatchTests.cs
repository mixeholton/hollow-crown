using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
        private UdpRelay? _relay;
        private ClientConnection? _other;
        private ClientRunner? _runner;
        private HomeRunner? _home;
        private int _frameRate, _vSync;
        private string _seats = "";
        private readonly List<string> _warnings = new List<string>();

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            (_frameRate, _vSync) = (Application.targetFrameRate, QualitySettings.vSyncCount);
            (Application.targetFrameRate, QualitySettings.vSyncCount) = (60, 0);
            _seats = Path.Combine(Application.temporaryCachePath, "seats-" + Guid.NewGuid().ToString("N"));
            _warnings.Clear();
            Application.logMessageReceived += Hear;
        }

        public override void TearDown()
        {
            Application.logMessageReceived -= Hear;
            if (_runner != null) Object.DestroyImmediate(_runner.gameObject);
            _runner = null;
            if (_home != null)
            {
                if (_home.Match != null) Object.DestroyImmediate(_home.Match.gameObject);
                Object.DestroyImmediate(_home.gameObject);
            }
            _home = null;
            _other?.Dispose();
            _other = null;
            _relay?.Dispose();
            _relay = null;
            _server?.Dispose();
            _server = null;
            if (Directory.Exists(_seats)) Directory.Delete(_seats, true);
            (Application.targetFrameRate, QualitySettings.vSyncCount) = (_frameRate, _vSync);
            SideColours.Use(false);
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
            yield return Load(Port, team, pick);
            yield return InTheMatch();
        }

        private IEnumerator InTheMatch()
        {
            yield return Until(10, "joined, with its panel shown and its Claimant drawn", () => _runner!.Connection?.Session.State == ClientState.Joined && _runner.Hud!.Shown &&
                _runner.Views!.TryGet(_runner.Connection.Session.Claimant, out _));
        }

        private IEnumerator Load(int port, TeamId team, int pick)
        {
            yield return SceneManager.LoadSceneAsync("Greybox", LoadSceneMode.Single);
            yield return StartGame(port, team, pick);
        }

        private IEnumerator StartGame(int port, TeamId team, int pick)
        {
            var holder = new GameObject("Client");
            holder.SetActive(false);
            _runner = holder.AddComponent<ClientRunner>();
            _runner.Join("127.0.0.1", port, team, pick, _seats);
            holder.SetActive(true);
            yield return null;
            yield return null;
        }

        /// <summary>As tools/play.sh starts it: by name into that seat; and its picture shows the match, letters and all.</summary>
        [UnityTest]
        public IEnumerator Started_with_a_name_it_is_in_that_seat_and_takes_its_picture()
        {
            _server = TestServer.Start(Port, size: 5, wait: 1);
            yield return SceneManager.LoadSceneAsync("Greybox", LoadSceneMode.Single);
            _runner = PlayerLaunch.Start(LaunchOptions.Parse(new[] { "-hc-join", "127.0.0.1:" + Port, "-hc-seat", "Quill" }), _seats);
            yield return InTheMatch();
            ClientConnection connection = _runner.Connection!;
            Assert.That(connection.Session.Team, Is.EqualTo(TeamId.Team2));
            SceneUnit me = default;
            for (int i = 0; i < connection.Scene.Count; i++)
                if (connection.Scene[i].Id == connection.Session.Claimant) me = connection.Scene[i];
            Assert.That(connection.Scene.Looks[me.Archetype].Id, Is.EqualTo("claimant.quill"));

            string file = Path.Combine(Application.temporaryCachePath, "launch-" + Guid.NewGuid().ToString("N") + ".png");
            int done = -1;
            yield return PlayerLaunch.TakePicture(_runner, file, 1, code => done = code);
            Assert.That(done, Is.EqualTo(0), "6: it had no letters");
            var picture = new Texture2D(2, 2);
            Assert.That(picture.LoadImage(File.ReadAllBytes(file)), Is.True);
            File.Delete(file);
            Assert.That((picture.width, picture.height), Is.EqualTo((1920, 1080)));
            Assert.That(picture.GetPixels32().Select(p => (p.r / 16, p.g / 16, p.b / 16)).Distinct().Count(), Is.GreaterThan(20), "more than an empty screen");
            Object.Destroy(picture);
            yield return null;
            Assert.That(_runner.Connection!.Session.State, Is.EqualTo(ClientState.Joined), "it plays on");
        }

        /// <summary>As tools/play.sh starts it without a name: the page, a click on a portrait, the button, and the match with them.</summary>
        [UnityTest, Timeout(60_000)]
        public IEnumerator Without_a_name_the_player_chooses_on_the_page_and_plays_them()
        {
            _server = TestServer.Start(Port, size: 5, wait: 1, choose: true);
            yield return SceneManager.LoadSceneAsync("Greybox", LoadSceneMode.Single);
            yield return StartGame(Port, TeamId.Team1, 0);
            yield return Until(10, "the page, with everybody's portrait", () => _runner!.Choose is { IsWhole: true });
            ChoosePage page = _runner!.Page!;
            int maud = Enumerable.Range(0, page.Count).Single(i => page[i].Definition.Id == "claimant.maud");
            yield return null;
            yield return Click(_runner.Choose!.Tiles[maud].worldBound.center, _mouse.leftButton);
            yield return Until(5, "the server has her down", () => page.Chosen == maud);
            Assert.That((_runner.Choose.Name.text, _runner.Hud!.Shown), Is.EqualTo(("Maud", false)));
            foreach (char c in "quill") InputSystem.QueueTextEvent(_keyboard, c);
            yield return null;
            yield return null;
            Assert.That((page.List.Count, page.List.Search, page.Looked), Is.EqualTo((1, "quill", maud)), "typing looks for somebody, and leans to nobody");
            yield return Tap(_keyboard.enterKey);
            yield return Until(5, "Enter looks at whom was found", () => page.Chosen == page.List[0]);
            for (int i = 0; i < 5; i++) yield return Tap(_keyboard.backspaceKey);
            Assert.That(page.List.IsNarrowed, Is.False);
            yield return Click(_runner.Choose.Tiles[maud].worldBound.center, _mouse.leftButton);
            yield return Until(5, "and back to her", () => page.Chosen == maud);
            SettingsDoor door = _runner.Menu!.Door;
            yield return Click(_runner.Choose.Settings.worldBound.center, _mouse.leftButton);
            yield return Until(1, "the settings over the page", () => door.IsOpen);
            yield return null;
            int nell = Enumerable.Range(0, page.Count).Single(i => page[i].Definition.Id == "claimant.nell");
            Vector2 other = _runner.Choose.Tiles[nell].worldBound.center;
            yield return Click(other, _mouse.leftButton);
            InputSystem.QueueTextEvent(_keyboard, 'x');
            yield return null;
            yield return null;
            Assert.That(page.List.Search, Is.Empty, "with the settings over it, nothing is searched");
            SettingsView view = door.View!;
            yield return Click(view.Screen, view.Keys.worldBound.center, _mouse.leftButton);
            yield return Click(view.Screen, view.KeyBox(0).worldBound.center, _mouse.leftButton);
            yield return Tap(_keyboard.gKey);
            yield return Tap(_keyboard.escapeKey);
            Assert.That((door.IsOpen, page.Chosen, page.Looked, _runner.Connection!.Session.State), Is.EqualTo((false, maud, maud, ClientState.Choosing)), "only the settings were clicked, and left");
            yield return Until(10, "the page again", () => _runner.Choose is { IsWhole: true });
            yield return null;
            Assert.That((_runner.Page == page, _runner.Choose!.AbilityName(0).text), Is.EqualTo((true, "G  " + HudText.Name(page[maud].Definition.Abilities[0].Id))), "with the new key");
            yield return Click(_runner.Choose.Button.worldBound.center, _mouse.leftButton);
            yield return InTheMatch();
            Assert.That((_runner.Choose, _runner.Page), Is.EqualTo(((ChooseView?)null, (ChoosePage?)null)), "the page is gone");
            UnitScene scene = _runner.Connection!.Scene;
            int me = Enumerable.Range(0, scene.Count).Single(i => scene[i].Id == _runner.Connection.Session.Claimant);
            Assert.That(scene.Looks[scene[me].Archetype].Id, Is.EqualTo("claimant.maud"));
        }

        /// <summary>
        /// M9: a private match from the page to its end for this player: opened, a friend let in by its code, the seat changed
        /// to the other side, played; the game closed and started again, back in the seat; and a code that is nobody's.
        /// </summary>
        [UnityTest, Timeout(120_000)]
        public IEnumerator A_private_match_is_opened_joined_by_its_code_and_come_back_to()
        {
            _server = TestServer.Start(Port, size: 5, lobby: true);
            yield return SceneManager.LoadSceneAsync("Greybox", LoadSceneMode.Single);
            (Color blue, Color red) = (FindMap().Materials.Team1!.color, FindMap().Materials.Team2!.color);
            LaunchOptions options = LaunchOptions.Parse(new[] { "-hc-lobby", "127.0.0.1:" + Port });
            HomeRunner home = _home = PlayerLaunch.StartHome(options, _seats);
            yield return null;
            yield return null;
            Assert.That((home.Page!.Left, home.Match), Is.EqualTo(("", (ClientRunner?)null)));
            yield return Click(home.View!.Screen, home.View.Open.worldBound.center, _mouse.leftButton);
            yield return Until(15, "the page to choose on", () => home.Match?.Choose is { IsWhole: true });
            ClientRunner runner = home.Match!;
            ChooseView choose = runner.Choose!;
            ChoosePage page = runner.Page!;
            Assert.That((home.View.Screen.resolvedStyle.display, page.Code.Length), Is.EqualTo((DisplayStyle.None, 5)));
            string code = page.Code;
            Assert.That(HollowCrown.Net.RoomCode.TryParse(code, out uint room), Is.True);

            _other = new ClientConnection(Content, "127.0.0.1", Port, TeamId.Team1, 0, null, new MatchWish(room, 0, HollowCrown.Sim.Bots.BotTier.Easy));
            void Other() => _other.Frame(Now);
            yield return Until(5, "the friend is seen", () => page.Seat(1).Who == Chooser.Ally, Other);
            yield return Click(choose.Screen, choose.Strip.Seat(7).worldBound.center, _mouse.leftButton);
            yield return Until(5, "sits on the other side", () => runner.Connection!.Session.Team == TeamId.Team2 && page.Seat(2).Who == Chooser.Own, Other);
            int maud = Enumerable.Range(0, page.Count).Single(i => page[i].Definition.Id == "claimant.maud");
            yield return Click(choose.Screen, choose.Tiles[maud].worldBound.center, _mouse.leftButton);
            yield return Until(5, "the server has her down", () => page.Chosen == maud, Other);
            _other.Session.Choose(_other.Session.Wire.ArchetypeIndex("claimant.nell"), true);
            yield return Click(choose.Screen, choose.Button.worldBound.center, _mouse.leftButton);
            bool Playing() => home.Match?.Connection?.Session.State == ClientState.Joined && home.Match.Hud is { Shown: true } && home.Match.Views!.TryGet(home.Match.Connection.Session.Claimant, out _);
            yield return Until(15, "in the match", Playing, Other);
            UnitId mine = runner.Connection!.Session.Claimant;
            Assert.That((runner.Connection.Link.View.Team, runner.Choose), Is.EqualTo((TeamId.Team2, (ChooseView?)null)));
            Assert.That((FindMap().Materials.Team1!.color, FindMap().Materials.Team2!.color), Is.EqualTo((red, blue)), "the own side is blue on either side");
            Assert.That(runner.GetComponentsInChildren<UIDocument>().Length, Is.EqualTo(1), "one panel");
            Assert.That(Object.FindObjectsByType<AudioListener>().Length, Is.EqualTo(1), "and it is heard");
            yield return Until(5, "a while played", () => runner.Connection.Link.Snapshots > 60, Other);
            Assert.That((runner.Notice!.Shown, _other.Session.State), Is.EqualTo((false, ClientState.Joined)));
            yield return Tap(_keyboard.escapeKey);
            yield return null;
            Assert.That((home.Match == runner, runner.Menu!.Door.IsOpen), Is.EqualTo((true, true)), "Escape alone is not the way out of a match that runs");
            yield return null;
            yield return Click(runner.Menu.Door.View!.Screen, runner.Menu.Door.View.Leave.worldBound.center, _mouse.leftButton);
            yield return Until(5, "out of it", () => home.Match == null);
            yield return null;
            Assert.That((home.Page.Left, home.View.Screen.resolvedStyle.display), Is.EqualTo((code, DisplayStyle.Flex)), "and it can be come back to");
            Assert.That(Object.FindObjectsByType<UIDocument>().Length, Is.EqualTo(1));

            Object.Destroy(home.gameObject);
            yield return null;
            yield return null;
            Assert.That(FindMap().Materials.Team1!.color, Is.EqualTo(blue), "as it was, for the next match");
            home = _home = PlayerLaunch.StartHome(options, _seats);
            yield return null;
            yield return null;
            Assert.That(home.Page!.Left, Is.EqualTo(code));
            foreach (char c in "zzzzz") InputSystem.QueueTextEvent(_keyboard, c);
            yield return null;
            yield return null;
            Assert.That(home.Page.Code, Is.EqualTo("ZZZZZ"));
            yield return Tap(_keyboard.enterKey);
            yield return Until(15, "told that nobody's match has this code", () => home.Match == null && home.Page.Message.StartsWith("No match has this code", StringComparison.Ordinal));
            Assert.That(home.View!.Screen.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            yield return Click(home.View.Screen, home.View.Return.worldBound.center, _mouse.leftButton);
            yield return Until(15, "back in the match", Playing);
            Assert.That((home.Match!.Connection!.Session.Claimant, home.Match.Connection.Session.Team), Is.EqualTo((mine, TeamId.Team2)));
            Assert.That(_warnings, Is.Empty);
        }

        /// <summary>
        /// The game as a player starts it, with nothing else on the computer: practice and a match with bots on its own server,
        /// come back to from the page; with the address of a server for friends, matches go there and practice stays here.
        /// </summary>
        [UnityTest, Timeout(120_000)]
        public IEnumerator Started_without_a_word_it_plays_on_a_server_of_its_own()
        {
            yield return SceneManager.LoadSceneAsync("Greybox", LoadSceneMode.Single);
            Directory.CreateDirectory(_seats);
            LaunchOptions options = LaunchOptions.Parse(Array.Empty<string>());
            HomeRunner home = _home = PlayerLaunch.StartHome(options, _seats, _seats);
            yield return null;
            yield return null;
            Assert.That((home.Page!.HasFriends, home.Page.Message, home.Own == null), Is.EqualTo((false, "", true)));
            yield return Click(home.View!.Screen, home.View.Open.worldBound.center, _mouse.leftButton);
            yield return Until(15, "the page to choose on", () => home.Match?.Choose is { IsWhole: true });
            ClientSession session = home.Match!.Connection!.Session;
            Assert.That((home.Match.Page!.Invites, home.Match.Page.Code.Length), Is.EqualTo((false, 5)));
            yield return null;
            Assert.That((home.Match.Choose!.Strip.Root.resolvedStyle.display, home.Match.Choose.Strip.Code.resolvedStyle.display), Is.EqualTo((DisplayStyle.Flex, DisplayStyle.None)), "the seats, but no code: nobody else can come");
            session.Choose(session.Wire.ArchetypeIndex("claimant.vesper"), true);
            yield return Until(15, "in the match", () => session.State == ClientState.Joined && home.Match.Connection.Link.Snapshots > 60);
            UnitId mine = session.Claimant;
            Assert.That(home.Match.Views!.Live, Is.GreaterThanOrEqualTo(5));
            yield return Leave(home);
            yield return Click(home.View.Screen, home.View.Return.worldBound.center, _mouse.leftButton);
            yield return Until(15, "back in it", () => home.Match?.Connection?.Session.State == ClientState.Joined);
            Assert.That(home.Match!.Connection!.Session.Claimant, Is.EqualTo(mine));
            HollowCrown.Server.OwnServer own = home.Own!;
            Object.DestroyImmediate(home.Match.gameObject);
            Object.DestroyImmediate(home.gameObject);
            Assert.That(own.IsRunning, Is.False, "it ends with the game");

            _server = TestServer.Start(Port, size: 1, lobby: true);
            File.WriteAllText(Path.Combine(_seats, ServerFile.Name), "127.0.0.1:" + Port);
            home = _home = PlayerLaunch.StartHome(options, _seats, _seats);
            yield return null;
            yield return null;
            Assert.That(home.Page!.HasFriends, Is.True);
            yield return Click(home.View!.Screen, home.View.Open.worldBound.center, _mouse.leftButton);
            yield return Until(15, "to choose on the friends' server", () => home.Match?.Choose is { IsWhole: true });
            Assert.That((home.Match!.Page!.Invites, home.Own == null), Is.EqualTo((true, true)));
            yield return Tap(_keyboard.escapeKey);
            yield return Until(5, "out of it", () => home.Match == null);
            yield return null;
            yield return Click(home.View.Screen, home.View.Practice.worldBound.center, _mouse.leftButton);
            yield return Until(15, "to choose for practice", () => home.Match?.Choose is { IsWhole: true });
            Assert.That((home.Match!.Page!.Invites, home.Own is { IsRunning: true }), Is.EqualTo((false, true)));
            Assert.That(_warnings, Is.Empty);
        }

        private IEnumerator Leave(HomeRunner home)
        {
            yield return Tap(_keyboard.escapeKey);
            yield return null;
            yield return null;
            SettingsDoor door = home.Match!.Menu!.Door;
            yield return Click(door.View!.Screen, door.View.Leave.worldBound.center, _mouse.leftButton);
            yield return Until(5, "out of it", () => home.Match == null);
            yield return null;
        }

        /// <summary>
        /// M10: the server says that a match is over, and how it went. The page about it comes, and leads to looking at the match again
        /// and to the start. A match takes half an hour, so the two messages are handed to the client in the midst of one.
        /// </summary>
        [UnityTest, Timeout(120_000)]
        public IEnumerator At_the_end_stands_how_it_went_and_the_ways_on()
        {
            _server = TestServer.Start(Port, size: 5, lobby: true);
            yield return SceneManager.LoadSceneAsync("Greybox", LoadSceneMode.Single);
            HomeRunner home = _home = PlayerLaunch.StartHome(LaunchOptions.Parse(new[] { "-hc-lobby", "127.0.0.1:" + Port }), _seats);
            yield return null;
            yield return null;
            yield return Over(home);
            ClientRunner runner = home.Match!;
            ReportDoor door = runner.Menu!.Report;
            Assert.That((runner.Notice!.Shown, door.View!.Title.text, door.View.MayWatch), Is.EqualTo((false, "Victory", true)));
            Assert.That(runner.GetComponentsInChildren<UIDocument>().Length, Is.EqualTo(2), "the match's panel and the page");
            yield return Click(door.View.Screen, door.View.Watch.worldBound.center, _mouse.leftButton);
            yield return Until(20, "the film, drawn", () => home.Match != null && home.Match != runner && home.Match.Deck != null && home.Match.Hud is { Shown: true } && home.Match.Views!.TryGet(home.Match.Connection!.Session.Claimant, out _));
            Assert.That((runner == null, home.List), Is.EqualTo((true, (MatchesView?)null)));
            yield return Tap(_keyboard.escapeKey);
            yield return Until(5, "back at the start", () => home.Match == null);
            yield return null;
            Assert.That((home.Page!.Left, home.Page.Message, home.View!.Screen.resolvedStyle.display), Is.EqualTo(("", "", DisplayStyle.Flex)), "there is nothing to come back to");

            yield return Over(home);
            door = home.Match!.Menu!.Report;
            yield return Click(door.View!.Screen, door.View.Leave.worldBound.center, _mouse.leftButton);
            yield return Until(5, "at the start again", () => home.Match == null);
            yield return null;
            Assert.That((home.View.Screen.resolvedStyle.display, Directory.GetFiles(Path.Combine(_seats, MatchShelf.Name)).Length), Is.EqualTo((DisplayStyle.Flex, 2)));
            Assert.That(_warnings, Is.Empty);
        }

        /// <summary>From the page into a match with bots, and to its end.</summary>
        private IEnumerator Over(HomeRunner home)
        {
            yield return Click(home.View!.Screen, home.View.Open.worldBound.center, _mouse.leftButton);
            yield return Until(15, "the page to choose on", () => home.Match?.Choose is { IsWhole: true });
            ClientSession session = home.Match!.Connection!.Session;
            session.Choose(session.Wire.ArchetypeIndex("claimant.vesper"), true);
            yield return Until(15, "in the match", () => session.State == ClientState.Joined && home.Match.Hud is { Shown: true });
            Assert.That(home.Match.Menu!.Report.IsOpen, Is.False);
            byte[] report = Won(session.Wire);
            byte[] film = File.ReadAllBytes(Path.Combine(Application.dataPath, "..", "..", "replays", "golden", "1v1_medium.hcr"));
            session.OnReceived(report, report.Length);
            session.OnReceived(new[] { (byte)HollowCrown.Net.MessageType.Recording }.Concat(film).ToArray(), film.Length + 1);
            yield return Until(2, "told in a word", () => home.Match.Notice is { Shown: true, Title: { text: "Victory" } });
            yield return Until(6, "the page about it", () => home.Match.Menu.Report.View != null && home.Match.Menu.Report.View.Leave.worldBound.width > 0f);
            yield return null;
        }

        /// <summary>What a server says of a match that Team 1 has won: one of these where the Orchard's Bulwarks and the Throne fall at once.</summary>
        private static byte[] Won(HollowCrown.Net.WireContent wire)
        {
            HollowCrown.Sim.Setup.MatchSession match = HollowCrown.Sim.Setup.MatchFactory.Create(Content, HollowCrown.Sim.Setup.MatchConfig.Standard(5, 3));
            for (int tier = 1; tier <= 5; tier++) // 4: the Throne's guards
            {
                foreach (Unit u in match.World.Units)
                    if (u.Team == TeamId.Team2 && (tier == 5 ? u.Brain.Kind == BrainKind.Throne : tier == 4 && u.Brain.Kind == BrainKind.Knight || u.Brain.Kind == BrainKind.Bulwark && (u.Brain.Lane == null || u.Brain.Lane.Id == "orchard") && u.Brain.Tier == tier))
                        match.World.Combat.Deal(match.Team1[tier - 1], u, HollowCrown.Sim.Combat.DamageType.True, 1e7f);
                match.Match.Step();
            }
            var report = new HollowCrown.Net.MatchReport();
            report.Capture(match.World, wire);
            var writer = new HollowCrown.Net.BitWriter(new byte[4096]);
            Assert.That((report.Result, report.Write(writer)), Is.EqualTo((HollowCrown.Sim.MatchResult.Team1Won, true)));
            return writer.Buffer.Take(writer.ByteCount).ToArray();
        }

        /// <summary>
        /// M9: a match that was played, from the page to the list, looked at: it goes by itself, jumps, stops, shows another
        /// one's side, and Escape leads back to the list and to the page. No server runs.
        /// </summary>
        [UnityTest, Timeout(120_000)]
        public IEnumerator A_match_that_was_played_is_looked_at_again()
        {
            string shelf = Path.Combine(_seats, MatchShelf.Name);
            Directory.CreateDirectory(shelf);
            File.Copy(Path.Combine(Application.dataPath, "..", "..", "replays", "golden", "1v1_medium.hcr"), Path.Combine(shelf, "2026-12-26_180509_1-1.hcr"));
            yield return SceneManager.LoadSceneAsync("Greybox", LoadSceneMode.Single);
            Color blue = FindMap().Materials.Team1!.color;
            HomeRunner home = _home = PlayerLaunch.StartHome(LaunchOptions.Parse(new[] { "-hc-lobby", "127.0.0.1:" + Port }), _seats);
            yield return null;
            yield return null;
            yield return Click(home.View!.Screen, home.View.Matches.worldBound.center, _mouse.leftButton);
            yield return Until(5, "the list", () => home.List != null && home.List.Row(0).worldBound.width > 0f);
            yield return null;
            yield return Click(home.View.Screen, home.List!.Row(0).worldBound.center, _mouse.leftButton);
            yield return Until(20, "the film, drawn", () => home.Match?.Deck != null && home.Match.Hud is { Shown: true } && home.Match.Views!.TryGet(home.Match.Connection!.Session.Claimant, out _));
            ClientRunner runner = home.Match!;
            Film film = runner.Deck!.Film;
            (UnitViews views, long at) = (runner.Views!, film.Tick);
            yield return Until(5, "it goes", () => film.Tick > at + 30);
            yield return Until(60, "a minute of it played", () => film.Tape.Ready > 2400);
            yield return Tap(_keyboard.rightArrowKey);
            yield return Tap(_keyboard.rightArrowKey);
            yield return Until(5, "twenty seconds on", () => film.Tick > at + 600 && runner.Connection!.Session == film.Session && runner.Connection.Link.Drawn);
            Assert.That(runner.GetComponentsInChildren<UIDocument>().Length, Is.EqualTo(2), "the match's panel and the bar");
            Assert.That((runner.Views!.TryGet(film.Session.Claimant, out _), runner.Views == views, views.Live), Is.EqualTo((true, true, runner.Connection!.Scene.Count)), "the same bodies, and nobody left over");

            yield return Tap(_keyboard.enterKey);
            yield return null;
            long stands = film.Tick;
            for (int i = 0; i < 20; i++) yield return null;
            Assert.That((film.IsPaused, film.Tick, Time.timeScale), Is.EqualTo((true, stands, 0f)));
            yield return Tap(_keyboard.digit2Key);
            yield return Until(5, "the other side", () => runner.Connection!.Session == film.Session && film.Session.Team == TeamId.Team2 && runner.Connection.Link.Drawn);
            Assert.That((film.Tick, FindMap().Materials.Team2!.color), Is.EqualTo((stands, blue)), "whom one looks at is blue");
            yield return Until(5, "drawn at a stand", () => runner.Views!.TryGet(film.Session.Claimant, out _));

            yield return Tap(_keyboard.enterKey);
            yield return Until(5, "it goes on", () => film.Tick > stands);
            UIDocument bar = runner.GetComponentsInChildren<UIDocument>().Single(d => d.rootVisualElement.Q("film") != null);
            yield return Click(bar.rootVisualElement, Bar(bar, "Settings"), _mouse.leftButton);
            SettingsDoor door = runner.Menu!.Door;
            yield return Until(1, "the settings over the film", () => door.IsOpen);
            yield return null;
            yield return Click(door.View!.Screen, door.View.More(Setting.Colours).worldBound.center, _mouse.leftButton);
            yield return Click(door.View.Screen, door.View.Less(Setting.HudSize).worldBound.center, _mouse.leftButton);
            yield return Click(door.View.Screen, door.View.Less(Setting.HudSize).worldBound.center, _mouse.leftButton);
            yield return Tap(_keyboard.enterKey);
            yield return Tap(_keyboard.escapeKey);
            Assert.That((door.IsOpen, home.Match == runner, film.IsPaused), Is.EqualTo((false, true, false)), "the keys were the settings', and Escape led only out of them");
            yield return Until(5, "drawn in other colours", () => runner.Hud is { Shown: true } && runner.Views!.TryGet(film.Session.Claimant, out _) && runner.Hud.Panel.worldBound.width is > 800f and < 950f);
            yield return null;
            Assert.That((SideColours.AreClear, runner.Size!.Fit.Scale), Is.EqualTo((true, 0.8f)), "smaller: the tests' window is too narrow for larger");

            yield return Tap(_keyboard.escapeKey);
            yield return Until(5, "back at the list", () => home.Match == null);
            yield return null;
            Assert.That((home.List != null, home.View.Screen.resolvedStyle.display, Time.timeScale), Is.EqualTo((true, DisplayStyle.Flex, 1f)));
            Assert.That(FindMap().Materials.Team1!.color, Is.EqualTo(blue));
            yield return Tap(_keyboard.escapeKey);
            yield return null;
            Assert.That((home.List, home.Match), Is.EqualTo(((MatchesView?)null, (ClientRunner?)null)));
            Assert.That(_warnings, Is.Empty);
        }

        /// <summary>
        /// M10: Escape opens the settings over a match that goes on; a key, a colour and the camera are set there with the mouse,
        /// hold as they close, and are there in the game's next match. Meanwhile the keys are the page's alone.
        /// </summary>
        [UnityTest, Timeout(60_000)]
        public IEnumerator The_game_is_set_in_the_middle_of_a_match()
        {
            yield return Join(1, TeamId.Team1, 0);
            ClientRunner runner = _runner!;
            SettingsDoor door = runner.Menu!.Door;
            yield return Tap(_keyboard.aKey);
            Assert.That(runner.Controls!.Controls!.IsAiming, Is.True);
            yield return Tap(_keyboard.escapeKey);
            yield return null;
            Assert.That((runner.Controls.Controls.IsAiming, door.IsOpen), Is.EqualTo((false, false)), "it had an aim to end");
            Color red = FindMap().Materials.Team2!.color;

            yield return Tap(_keyboard.escapeKey);
            yield return null;
            Assert.That(door.IsOpen, Is.True);
            SettingsView view = door.View!;
            int snapshots = runner.Connection!.Link.Snapshots, sent = runner.Controls.Sent;
            IEnumerator On(VisualElement box) => Click(view.Screen, box.worldBound.center, _mouse.leftButton);
            yield return On(view.More(Setting.Colours));
            yield return On(view.More(Setting.CameraLocked));
            yield return On(view.Less(Setting.HudSize));
            yield return On(view.Less(Setting.HudSize));
            Assert.That((runner.View!.Rig.Locked, runner.Size!.Fit.Scale), Is.EqualTo((true, 0.8f)), "at once");
            yield return On(view.Keys);
            yield return null;
            int attack = KeyTable.IndexOf(ControlBindings.AttackMove);
            yield return On(view.KeyBox(attack));
            Assert.That(view.KeyWords(attack).text, Is.EqualTo("..."));
            yield return Tap(_keyboard.sKey); // where Stop is
            yield return On(view.KeyBox(0));
            yield return Tap(_keyboard.gKey);
            Assert.That((view.KeyWords(attack).text, view.KeyWords(0).text, runner.Controls.Sent), Is.EqualTo(("S", "G", sent)));
            Assert.That(runner.Connection.Link.Snapshots, Is.GreaterThan(snapshots), "the match goes on");
            yield return On(view.KeyBox(1));
            yield return Tap(_keyboard.escapeKey);
            Assert.That((door.IsOpen, door.Page!.Asking), Is.EqualTo((true, -1)), "Escape leaves the key as it is, and then the page");
            yield return Tap(_keyboard.escapeKey);
            Assert.That(door.IsOpen, Is.False);
            yield return Until(5, "the match again", () => runner.Hud is { Shown: true } && runner.Views!.TryGet(runner.Connection.Session.Claimant, out _));
            Assert.That(runner.Hud!.Ability(0).Key.text, Is.EqualTo("G"), "made anew");
            Assert.That((red, FindMap().Materials.Team2!.color), Is.EqualTo((red, (Color)SideColours.Enemy)));
            Assert.That((SideColours.AreClear, runner.View!.Rig.Locked, Object.FindObjectsByType<UIDocument>().Length), Is.EqualTo((true, true, 1)));
            yield return Tap(_keyboard.sKey);
            Assert.That(runner.Controls!.Controls!.AimingAttackMove, Is.True);

            Object.Destroy(runner.gameObject);
            yield return null;
            yield return null;
            Assert.That(FindMap().Materials.Team2!.color, Is.EqualTo(red), "the scene's own are as they were");
            yield return StartGame(Port, TeamId.Team1, 0);
            yield return InTheMatch();
            Assert.That((_runner!.Hud!.Ability(0).Key.text, _runner.View!.Rig.Locked, SideColours.AreClear), Is.EqualTo(("G", true, true)));
            Assert.That(_warnings, Is.Empty);
        }

        /// <summary>Where the button with this word is.</summary>
        private static Vector2 Bar(UIDocument document, string word) => document.rootVisualElement.Query<Label>().Where(l => l.text == word).First().worldBound.center;

        /// <summary>Where the match of the page stands, for a wait that has run out.</summary>
        private string Standing()
        {
            ClientRunner? runner = _home != null ? _home.Match : _runner;
            if (runner == null) return "no match" + (_home != null ? ": " + _home.Page?.Message : "");
            ClientConnection? to = runner.Connection;
            if (to == null) return "no connection";
            return $"{to.Session.State}, {to.Session.Refusal}, {to.Session.Team} {to.Session.Pick}, {to.Session.Claimant}, {to.Link.Snapshots} snapshots, tick {to.Link.LatestTick}, "
                + $"{to.Scene.Count} units, panel {runner.Hud?.Shown}, dead {to.Link.Hud.IsDead}";
        }

        private IEnumerator Until(double seconds, string what, Func<bool> done, Action? everyFrame = null)
        {
            double end = Now + seconds;
            while (!done())
            {
                Assert.That(Now, Is.LessThan(end), $"not within {seconds} s: {what} ({Standing()})");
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

        private IEnumerator Click(Vector2 place, ButtonControl button) =>
            Click(_runner!.Hud!.Screen.parent, place, button); // the document's root: the panel itself is hidden while one chooses

        private IEnumerator Click(VisualElement page, Vector2 place, ButtonControl button)
        {
            Rect whole = page.worldBound;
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
            int missiles = 0, casts = 0, hurt = 0, bars = 0;
            using var allocated = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");

            void Check()
            {
                frames++;
                times.Add(Time.unscaledDeltaTime * 1000f);
                garbage.Add(allocated.LastValue);
                Assert.That(runner.Connection.Session.State, Is.EqualTo(ClientState.Joined));
                Assert.That(runner.Views!.Live, Is.EqualTo(runner.Connection.Scene.Count), "every unit in the scene is drawn");
                Assert.That((runner.Field!.Missiles, runner.Field.Circles), Is.EqualTo((runner.Connection.Field.ShotCount, runner.Connection.Field.AreaCount)), "so is every missile and circle");
                missiles = Math.Max(missiles, runner.Field.Missiles);
                Assert.That((runner.Casts!.Count, runner.Field.Blocks), Is.EqualTo((runner.Connection.Casts.Count, runner.Connection.Field.WallCount)), "and every cast and raised wall");
                casts = Math.Max(casts, runner.Casts.Count);
                bars = Math.Max(bars, runner.Bars!.Count); // at the end she may just have fallen, and nobody be near
                for (int i = 0; i < runner.Connection.Scene.Count; i++)
                    if (runner.Connection.Hits.Flash(runner.Connection.Scene[i].Id) > 0f) hurt++;
                Assert.That(runner.Hud!.Shown, Is.True);
            }

            Assert.That(link.Score.Count, Is.EqualTo(10));
            Assert.That(FindMap().Built, Is.Not.Null);
            Vec2 start = Mine();

            // The match waited: the first gold and skill point are the player's. Q does nothing yet, and says why; Ctrl + Q learns it.
            Assert.That((link.Hud.Gold, link.Hud.SkillPoints), Is.EqualTo((Content.Economy.StartingGold, 1)));
            yield return Tap(_keyboard.qKey);
            Assert.That((runner.Hud!.Why.Shown, runner.Hud.Why.Label.text), Is.EqualTo((true, "Not learned yet: click the + over it")));
            yield return Tap(_keyboard.escapeKey);
            yield return Until(3, "said long enough", () => !runner.Hud.Why.Shown, Check);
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
            yield return Click(runner.Shop.Card(Content.Regalia.Get("regalia.watch_candle").Index).Root.worldBound.center, _mouse.leftButton);
            yield return Until(3, "a candle bought", () => link.Hud.Carried(Content.Devices[0]) == 1, Check);
            piece = Enumerable.Range(0, link.Hud.Shop.Count).Last(i => link.Hud.Shop[i].CanBuy && link.Hud.Shop[i].Definition.Device == null);
            yield return Click(runner.Shop.Card(piece).Root.worldBound.center, _mouse.leftButton);
            yield return Until(3, "another bought", () => link.Hud.Regalia(0)?.Id == Content.Regalia[piece].Id, Check);
            yield return Tap(_keyboard.pKey);
            Assert.That(runner.Shop.Shown, Is.False);

            // D and a click set the candle down.
            yield return Tap(_keyboard.dKey);
            Rect whole = runner.Hud.Screen.worldBound;
            Vector3 beside = Camera.main.WorldToViewportPoint(MapSpace.ToWorld(Mine() + new Vec2(-2f, 0f)));
            yield return Click(whole.position + new Vector2(whole.width * beside.x, whole.height * (1f - beside.y)), _mouse.leftButton);
            yield return Until(3, "the candle set down", () => Enumerable.Range(0, runner.Connection.Scene.Count).Any(i => runner.Connection.Scene[i].Kind == UnitKind.Device), Check);
            Assert.That(link.Hud.Carried(Content.Devices[0]), Is.Zero);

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

            // A right click on the minimap walks down the middle lane; the camera stays, until Space is held. Y keeps it there.
            var lane = new Vec2(48f, 64f);
            yield return Click(runner.Map!.PlaceOf(lane), _mouse.rightButton);
            yield return Until(20, "walked to the lane", () => Vec2.Distance(Mine(), start) > 25f, Check);
            Vector3 Seen() => Camera.main.WorldToViewportPoint(MapSpace.ToWorld(Mine()));
            bool InTheMiddle(Vector3 at) => at.z > 0f && at.x > 0.25f && at.x < 0.75f && at.y > 0.25f && at.y < 0.75f;
            Assert.That(InTheMiddle(Seen()), Is.False, $"the camera is the player's to move: {Seen()}");
            Press(_keyboard.spaceKey, queueEventOnly: true);
            yield return Until(1, "Space shows the own Claimant", () => InTheMiddle(Seen()), Check);
            Release(_keyboard.spaceKey, queueEventOnly: true);
            yield return Tap(_keyboard.yKey);
            Assert.That(runner.View!.Rig.Locked, Is.True);

            // The ability learned: its key aims, a left click on the ground beside the Claimant casts.
            const int slot = 0;
            Assert.That(link.Hud.Ability(slot).CooldownSeconds, Is.Zero);
            Set(_mouse.position, new Vector2(Screen.width * 0.6f, Screen.height * 0.5f), queueEventOnly: true);
            Assert.That(runner.Aim!.Bar.Shown, Is.False);
            yield return Tap(_keyboard.qKey);
            yield return null;
            Assert.That(runner.Aim.Bar.Shown, Is.True, "where it would go is seen before the click");
            Assert.That(runner.Aim.Bar.Material.GetColor("_BaseColor"), Is.EqualTo(AimView.ReadyColour));
            yield return Click(whole.position + new Vector2(whole.width * 0.6f, whole.height * 0.5f), _mouse.leftButton);
            yield return null;
            Assert.That(runner.Aim.Bar.Shown, Is.False, "and no longer after it");
            yield return Until(3, "the ability cast", () => link.Hud.Ability(slot).CooldownSeconds > 0f, Check);

            // A and a left click on the minimap: on toward the middle, fighting what comes.
            float before = Mine().X;
            yield return Tap(_keyboard.aKey);
            yield return Click(runner.Map.PlaceOf(new Vec2(110f, 64f)), _mouse.leftButton);
            yield return Until(10, "walking on", () => Mine().X > before + 5f, Check);
            yield return Until(70, "a minute played", () => Now - joined > 60, Check);

            double seconds = Now - joined;
            times.Sort();
            garbage.Sort();
            Debug.Log($"smoke: {frames} frames in {seconds:0.0} s, {Screen.width} x {Screen.height}, frame p50 {times[times.Count / 2]:0.0} ms, " +
                      $"p99 {times[(int)(times.Count * 0.99)]:0.0} ms, worst {times[times.Count - 1]:0.0} ms; {link.Snapshots - snapshots} snapshots, " +
                      $"clock snaps {link.Clock.Snaps}, {runner.Views!.Created} unit objects, {missiles} missiles and {casts} casts at once, {hurt} flashes; {link.Hud.Gold} gold, level {link.Hud.Level}; {_warnings.Count} warnings; " +
                      $"garbage a frame, the test's own included: p50 {garbage[garbage.Count / 2]} B, p99 {garbage[(int)(garbage.Count * 0.99)]} B");
            Assert.That((link.Snapshots - snapshots) / seconds, Is.InRange(28, 31), "thirty snapshots a second");
            Assert.That(link.Hud.MatchSeconds, Is.GreaterThan(58));
            Assert.That(bars, Is.GreaterThan(0));
            Assert.That(missiles, Is.GreaterThan(0), "somebody shot in a minute, and it was seen");
            Assert.That(hurt, Is.GreaterThan(0), "and somebody was hurt");
            Assert.That(_warnings, Is.Empty);

            // Gone, it leaves nothing of its own behind.
            Object.Destroy(runner.gameObject);
            _runner = null;
            yield return null;
            yield return null;
            Assert.That(Object.FindObjectsByType<UIDocument>(), Is.Empty);
            Assert.That(Object.FindObjectsByType<Transform>().Count(t => t.name == "Unit" || t.name == "Missile" || t.name == "Circle"), Is.Zero);
        }

        /// <summary>M10: who walks up to the enemy's Bulwarks falls, and is told by whom until they are back.</summary>
        [UnityTest, Timeout(150_000)]
        public IEnumerator The_fallen_are_told_what_felled_them()
        {
            yield return Join(1, TeamId.Team1, 0);
            ClientRunner runner = _runner!;
            RecapView view = runner.Recap!;
            Vec2 there = Content.Map.Structures.First(s => s.Team == TeamId.Team2 && s.Kind == HollowCrown.Sim.Maps.StructureKind.Throne).Position;
            yield return Click(runner.Map!.PlaceOf(there), _mouse.rightButton);
            yield return Until(110, "fallen", () => runner.Hud!.Shown && runner.Connection!.Link.Hud.IsDead, () => Assert.That(view.Shown && !runner.Connection!.Link.Hud.IsDead, Is.False));
            yield return Until(2, "told", () => view.Shown);
            RecapHud recap = runner.Connection!.Link.Recap;
            Assert.That((view.Title.text.StartsWith("Killed by ", StringComparison.Ordinal), recap.Total > 100, view.Count > 1), Is.EqualTo((true, true, true)), view.Title.text);
            Debug.Log($"{recap.Title}: {recap.Summary}. {recap.Advice}");
            yield return Tap(_keyboard.pKey);
            yield return null;
            Assert.That((runner.Shop!.Shown, view.Shown), Is.EqualTo((true, false)), "the shop stands there");
            yield return Tap(_keyboard.pKey);
            yield return null;
            Assert.That((runner.Shop.Shown, view.Shown), Is.EqualTo((false, true)));
            yield return Until(40, "back", () => !runner.Connection.Link.Hud.IsDead);
            yield return null;
            Assert.That(view.Shown, Is.False);
            Assert.That(_warnings, Is.Empty);
        }

        /// <summary>
        /// M7: started before its server, the client says so and joins when it is there; it waits for the other player
        /// and says so; the network cut in the middle of the match, it says so, and comes back to its seat by itself.
        /// </summary>
        [UnityTest, Timeout(120_000)]
        public IEnumerator The_player_is_told_what_goes_on_and_a_lost_connection_comes_back_by_itself()
        {
            _relay = new UdpRelay(Port);
            yield return Load(_relay.Port, TeamId.Team1, 0);
            ClientRunner runner = _runner!;
            NoticeView notice = runner.Notice!;
            ClientSession session = runner.Connection!.Session;
            Assert.That(Application.runInBackground, Is.True);
            Assert.That((notice.Shown, notice.Title.text), Is.EqualTo((true, "Connecting")));
            Assert.That((notice.Escape.text, notice.Escape.resolvedStyle.display), Is.EqualTo(("Escape: leave the game", DisplayStyle.Flex)));
            yield return Until(15, "told that nobody answers", () => notice.Detail.text.StartsWith("No answer", StringComparison.Ordinal));
            Assert.That(runner.Menu!.Leaves, Is.False);
            Press(_keyboard.escapeKey, queueEventOnly: true);
            yield return Until(1, "and Escape leads out", () => runner.Menu.Leaves); // for one frame: the editor does not quit
            Release(_keyboard.escapeKey, queueEventOnly: true);
            Assert.That(runner.Menu.Door.IsOpen, Is.False);

            _server = TestServer.Start(Port, size: 1, wait: 2);
            yield return Until(15, "in, and told to wait", () => notice.Title.text == "Waiting for the other players");
            Assert.That((session.State, runner.Hud!.Shown, notice.Shown), Is.EqualTo((ClientState.Joined, false, true)));

            _other = new ClientConnection(Content, "127.0.0.1", Port, TeamId.Team2, 0);
            void Other() => _other.Frame(Now);
            yield return Until(10, "the match begun", () => runner.Hud.Shown && !notice.Shown, Other);
            double begun = Now;
            yield return Until(5, "two seconds played", () => Now > begun + 2, () => { Other(); Assert.That(notice.Shown, Is.False); });

            _relay.Cut = true;
            double cut = Now;
            yield return Until(4, "told of the silence", () => notice.Title.text == "The server is silent" && notice.Shown, Other);
            double silent = Now;
            yield return Until(15, "told that the connection is lost", () => notice.Title.text == "Connection lost", Other);
            double lost = Now;
            Assert.That(runner.Hud.Shown, Is.True, "the match stays on screen as it was");
            Assert.That((notice.Detail.text, notice.Escape.text), Is.EqualTo(("Coming back to your seat", "Escape: leave the game")));
            yield return Until(5, "a while longer", () => Now > lost + 1, Other);

            _relay.Cut = false;
            double mended = Now;
            yield return Until(15, "back", () => session.State == ClientState.Joined && !notice.Shown, Other);
            Debug.Log($"cut: silence told after {silent - cut:0.0} s, the loss after {lost - cut:0.0} s, back {Now - mended:0.0} s after the network was, " +
                      $"{session.Stats.Reconnects} tries, {session.Stats.FramesLost} frames lost");
            Assert.That(session.Stats.Reconnects, Is.GreaterThanOrEqualTo(1));

            // And it plays on: an order given now is obeyed.
            int snapshots = runner.Connection.Link.Snapshots;
            Vec2 from = Mine();
            yield return Click(runner.Map!.PlaceOf(new Vec2(48f, 64f)), _mouse.rightButton);
            yield return Until(5, "walking", () => Vec2.Distance(Mine(), from) > 3f, () => { Other(); Assert.That(notice.Shown, Is.False); });
            Assert.That(runner.Connection.Link.Snapshots, Is.GreaterThan(snapshots + 5));
            Assert.That(_warnings, Is.Empty);
        }

        /// <summary>M10: what others made and its licences, from the start page and back, with no match and no server.</summary>
        [UnityTest, Timeout(60_000)]
        public IEnumerator The_credits_are_read_from_the_start_page_and_left_again()
        {
            yield return SceneManager.LoadSceneAsync("Greybox", LoadSceneMode.Single);
            HomeRunner home = _home = PlayerLaunch.StartHome(LaunchOptions.Parse(new[] { "-hc-lobby", "127.0.0.1:" + Port }), _seats);
            yield return null;
            yield return null;
            foreach (bool button in new[] { true, false })
            {
                yield return Click(home.View!.Screen, home.View.Credits.worldBound.center, _mouse.leftButton);
                yield return Until(5, "the credits", () => home.Credits != null && home.Credits.Row(1).worldBound.width > 0f);
                yield return Click(home.View.Screen, home.Credits!.Row(1).worldBound.center, _mouse.leftButton);
                yield return null;
                Assert.That((home.Credits.Name.text, home.Credits.Text.text.Contains("Ruslan Pyrch"), home.Match == null), Is.EqualTo(("LiteNetLib", true, true)));
                yield return button ? Click(home.View.Screen, home.Credits.Back.worldBound.center, _mouse.leftButton) : Tap(_keyboard.escapeKey);
                yield return Until(2, "the start page again", () => home.Credits == null);
                Assert.That(home.View.Screen.childCount, Is.EqualTo(home.View.Screen.Children().Count(child => child.name != "credits")));
            }
            Assert.That(_warnings, Is.Empty);
        }

        /// <summary>M10: an error in the game is written down, and the next time the start page tells of it and shows where.</summary>
        [UnityTest, Timeout(60_000)]
        public IEnumerator An_error_is_written_down_and_the_start_page_tells_of_it_the_next_time()
        {
            string folder = Path.Combine(_seats, Reports.Name);
            yield return SceneManager.LoadSceneAsync("Greybox", LoadSceneMode.Single);
            try
            {
                ErrorWatch.Begin(folder);
                Debug.Log("Hollow Crown: about to fail");
                LogAssert.Expect(LogType.Exception, "InvalidOperationException: on purpose");
                Debug.LogException(new InvalidOperationException("on purpose"));
                ErrorWatch.End();
                string text = File.ReadAllText(Directory.GetFiles(folder).Single());
                Assert.That(text, Does.Contain("InvalidOperationException: on purpose").And.Contain("about to fail").And.Contain("protocol " + HollowCrown.Net.Protocol.Version));

                ErrorWatch.Begin(folder);
                HomeRunner home = _home = PlayerLaunch.StartHome(LaunchOptions.Parse(new[] { "-hc-lobby", "127.0.0.1:" + Port }), _seats);
                var shown = new List<string>();
                home.ShowFolder = shown.Add; // not on this computer's screen
                yield return null;
                yield return null;
                Assert.That((home.Page!.HasReport, home.View!.Report.resolvedStyle.display), Is.EqualTo((true, DisplayStyle.Flex)));
                yield return Click(home.View.Screen, home.View.Report.worldBound.center, _mouse.leftButton);
                yield return Until(2, "shown", () => shown.Count > 0);
                Assert.That((shown.Single(), home.Page.HasReport, ErrorWatch.Reports!.HasNew, ErrorWatch.Reports.Where!()), Is.EqualTo((folder, false, false, "in no match")));
            }
            finally
            {
                ErrorWatch.End();
            }
            Assert.That(_warnings, Is.Empty);
        }

        /// <summary>M10: the start page without a server: the player reads that nobody answers, stops trying and may ask again.</summary>
        [UnityTest, Timeout(60_000)]
        public IEnumerator Without_a_server_the_start_page_says_so_and_Escape_stops_the_trying()
        {
            yield return SceneManager.LoadSceneAsync("Greybox", LoadSceneMode.Single);
            HomeRunner home = _home = PlayerLaunch.StartHome(LaunchOptions.Parse(new[] { "-hc-lobby", "127.0.0.1:" + Port }), _seats);
            yield return null;
            yield return null;
            for (int time = 0; time < 2; time++)
            {
                Assert.That((home.Page!.Waits, home.View!.Stop.resolvedStyle.display), Is.EqualTo((false, DisplayStyle.None)));
                yield return Click(home.View.Screen, home.View.Open.worldBound.center, _mouse.leftButton);
                yield return Until(15, "told that nobody answers", () => home.Page.Message.StartsWith("No answer", StringComparison.Ordinal));
                yield return null;
                Assert.That((home.Page.Waits, home.View.Stop.resolvedStyle.display, home.View.Screen.resolvedStyle.display), Is.EqualTo((true, DisplayStyle.Flex, DisplayStyle.Flex)));
                yield return Tap(_keyboard.escapeKey);
                yield return Until(2, "no longer tried", () => home.Match == null && !home.Page.Waits);
                yield return null;
                yield return null;
                Assert.That(home.Page.Message, Is.Empty);
            }
            Assert.That(_warnings, Is.Empty);
        }

        /// <summary>M10: a game whose files are broken says so in place of a dark window.</summary>
        [UnityTest, Timeout(60_000)]
        public IEnumerator A_game_that_cannot_begin_says_so()
        {
            var holder = new GameObject("Client");
            holder.SetActive(false);
            _runner = holder.AddComponent<ClientRunner>();
            _runner.enabled = false; // as one whose start has failed: it never gets a connection
            holder.SetActive(true);
            _runner.StartCoroutine(PlayerLaunch.Mourn(_runner));
            yield return Until(2, "a word on the screen", () => holder.GetComponentInChildren<UIDocument>() != null);
            yield return null;
            Label[] words = holder.GetComponentInChildren<UIDocument>().rootVisualElement.Query<Label>().ToList().Where(l => l.text.Length > 0).ToArray();
            Assert.That(words.Select(l => l.text), Is.EqualTo(new[] { ClientNotice.Broken.Title, ClientNotice.Broken.Detail, "Escape: leave the game" }));
        }

        /// <summary>M7: the game closed in the middle of a match and started again is back in its seat, with what was won there.</summary>
        [UnityTest, Timeout(60_000)]
        public IEnumerator A_game_closed_and_started_again_is_back_in_its_seat()
        {
            yield return Join(1, TeamId.Team1, 0);
            ClientLink link = _runner!.Connection!.Link;
            UnitId mine = _runner.Connection.Session.Claimant;
            Press(_keyboard.leftCtrlKey, queueEventOnly: true);
            yield return Tap(_keyboard.qKey);
            Release(_keyboard.leftCtrlKey, queueEventOnly: true);
            yield return Until(3, "the first ability learned", () => link.Hud.Ability(0).Rank == 1);
            double played = link.Hud.MatchSeconds;

            Object.Destroy(_runner.gameObject);
            _runner = null;
            yield return null;
            yield return null;
            Assert.That(Object.FindObjectsByType<UIDocument>(), Is.Empty);

            double started = Now;
            yield return StartGame(Port, TeamId.Team1, 0);
            yield return InTheMatch();
            link = _runner!.Connection!.Link;
            Debug.Log($"restart: back in the match {Now - started:0.00} s after the game started, at {link.Hud.MatchSeconds:0.0} s");
            Assert.That(_runner.Connection.Session.Claimant, Is.EqualTo(mine));
            Assert.That(link.Hud.Ability(0).Rank, Is.EqualTo(1), "what was learned is learned");
            Assert.That(link.Hud.MatchSeconds, Is.GreaterThanOrEqualTo(played), "the same match");
            Assert.That(_runner.Notice!.Shown, Is.False);
            Assert.That(_warnings, Is.Empty);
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
            Assert.That(mine.Model!.Team!.color, Is.EqualTo(blue.color), "a model: its side is a material");
            Color32[] painted = runner.Views.Body("levy.footman", TeamId.Team2).colors32;
            bool Wears(Color side) // a body painted in code: its side is in its vertices
            {
                Color32 wanted = side;
                foreach (Color32 c in painted)
                    if (c.r == wanted.r && c.g == wanted.g && c.b == wanted.b) return true;
                return false;
            }
            Assert.That((Wears(blue.color), Wears(red.color)), Is.EqualTo((true, false)));
        }

        private static MapView FindMap() => Object.FindAnyObjectByType<MapView>();
    }
}
