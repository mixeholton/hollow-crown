using System.Diagnostics;
using System.Threading;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using Debug = UnityEngine.Debug;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The player's input in a running client (M6 input c2): the Input System's test mouse and keyboard, through the
    /// default keys and <see cref="ClientControls"/>, onto a real server over UDP; the Claimant is seen to obey.
    /// </summary>
    public class ClientControlsTests : InputTestFixture
    {
        private const int Port = 47772;
        private static readonly Vec2 Centre = new Vec2(110, 61);
        /// <summary>
        /// 9 m north of Team 1's fountain (5, 64): open ground, which the sim reaches exactly. Not toward the map's
        /// centre: 6 m east lies inside a blocked spot, and a move there stops at the nearest reachable point 3.5 m short.
        /// </summary>
        private static readonly Vec2 Open = new Vec2(5, 73);

        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private Keyboard _keyboard = null!;
        private Mouse _mouse = null!;
        private InputActionMap _map = null!;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _map = ControlBindings.CreateDefault();
            _map.Enable();
        }

        public override void TearDown()
        {
            _map.Disable();
            _map.Dispose();
            base.TearDown();
        }

        /// <summary>Runs client frames (input first, as the runner does) for the given seconds or until done says so.</summary>
        private static void Run(ClientConnection connection, ClientControls controls, Stopwatch clock, double seconds,
            System.Func<bool> done, bool onGround, Vec2 ground)
        {
            double until = clock.Elapsed.TotalSeconds + seconds;
            while (clock.Elapsed.TotalSeconds < until && !done())
            {
                InputSystem.Update(); // a frame: what was pressed last frame is no longer "this frame"
                controls.Frame(connection.Session, connection.Scene, onGround, ground);
                connection.Frame(clock.Elapsed.TotalSeconds);
                Thread.Sleep(8);
            }
        }

        private static bool Mine(ClientConnection connection, out Vec2 position)
        {
            int at = connection.Scene.Find(connection.Session.Claimant);
            position = at >= 0 ? connection.Scene[at].Position : Vec2.Zero;
            return connection.Session.State == ClientState.Joined && at >= 0;
        }

        [Test]
        public void A_right_click_on_the_ground_walks_the_claimant_there_on_the_real_server()
        {
            using TestServer server = TestServer.Start(Port);
            using var connection = new ClientConnection(Content, "127.0.0.1", Port, TeamId.Team1, 0);
            var controls = new ClientControls(connection.Kits, new ControlsDriver(_map));
            var clock = Stopwatch.StartNew();

            // Drawn from the first snapshot on; the controls, which go first in a frame, are there the frame after.
            Run(connection, controls, clock, 10, () => Mine(connection, out _) && controls.Controls != null, false, Vec2.Zero);
            Assert.That(Mine(connection, out Vec2 start), Is.True, $"joined and drawn: {connection.Session.State} {connection.Session.Refusal}");
            Assert.That(controls.Controls, Is.Not.Null);
            Assert.That(controls.Controls!.Me, Is.EqualTo(connection.Session.Claimant));
            Assert.That(controls.Sent, Is.Zero, "nothing pressed, nothing sent");

            Vec2 target = Open;
            Assert.That(Vec2.Distance(start, target), Is.GreaterThan(5f), "a walk, not a step");
            Press(_mouse.rightButton, queueEventOnly: true);
            InputSystem.Update(); // one frame: the click
            controls.Frame(connection.Session, connection.Scene, true, target);
            connection.Frame(clock.Elapsed.TotalSeconds);
            Assert.That(controls.Sent, Is.EqualTo(1));
            Assert.That(controls.Marker.Kind, Is.EqualTo(MarkerKind.Move));
            Assert.That(controls.Marker.Point, Is.EqualTo(target));
            Release(_mouse.rightButton, queueEventOnly: true);

            double clickedAt = clock.Elapsed.TotalSeconds;
            Run(connection, controls, clock, 5, () => Mine(connection, out Vec2 p) && Vec2.Distance(p, target) < 0.3f, true, target);
            Mine(connection, out Vec2 end);
            float left = Vec2.Distance(end, target);
            Debug.Log($"controls: from {start} to {target}: {left:0.00} m left after {clock.Elapsed.TotalSeconds - clickedAt:0.00} s; sent {controls.Sent}, refused {controls.Refused}");
            Assert.That(left, Is.LessThan(0.3f), "the Claimant walked to the click");
            Assert.That(controls.Sent, Is.EqualTo(1), "one click, one order");
            Assert.That(controls.Refused, Is.Zero);

            Press(_keyboard.bKey, queueEventOnly: true);
            InputSystem.Update();
            controls.Frame(connection.Session, connection.Scene, false, Vec2.Zero);
            connection.Frame(clock.Elapsed.TotalSeconds);
            bool Recalling() => connection.Session.Latest!.Private(0).Order == OrderType.Recall;
            Run(connection, controls, clock, 3, Recalling, false, Vec2.Zero);
            Assert.That(Recalling(), Is.True, "B: the server has the Claimant channel home");
        }

        /// <summary>Ursel's keys work in twos: the first shows on her panel and sends nothing, the second casts.</summary>
        [Test]
        public void The_first_of_two_keys_waits_and_the_second_casts_on_the_real_server()
        {
            using TestServer server = TestServer.Start(Port, wait: 1, pick: "ursel");
            using var connection = new ClientConnection(Content, "127.0.0.1", Port, TeamId.Team1, 0);
            var settings = new GameSettings();
            settings.SetCast(0, CastMode.Quick);
            var controls = new ClientControls(connection.Kits, new ControlsDriver(_map), settings);
            var clock = Stopwatch.StartNew();
            OwnHud hud = connection.Link.Hud;
            void Frames(double seconds, System.Func<bool> done)
            {
                double until = clock.Elapsed.TotalSeconds + seconds;
                do
                {
                    InputSystem.Update();
                    controls.Frame(connection.Session, connection.Scene, true, Open, own: hud);
                    connection.Frame(clock.Elapsed.TotalSeconds);
                    Thread.Sleep(8);
                }
                while (clock.Elapsed.TotalSeconds < until && !done());
            }
            void Tap(UnityEngine.InputSystem.Controls.KeyControl key)
            {
                Press(key, queueEventOnly: true);
                Frames(0, () => true);
                Release(key, queueEventOnly: true);
                Frames(0, () => true);
            }
            Frames(10, () => hud.Claimant != null && controls.Controls != null);
            Assert.That(hud.Claimant?.Id, Is.EqualTo("claimant.ursel"));
            Tap(_keyboard.qKey);
            Assert.That((hud.Begun, controls.Sent, hud.Why.Text), Is.EqualTo((-1, 0, "Not learned yet: click the + over it")));
            Assert.That(connection.Session.Queue(HollowCrown.Sim.Commands.Command.LevelUp(connection.Session.Claimant, 0)), Is.True);
            Frames(5, () => hud.Ability(0).Rank == 1);
            Assert.That(hud.Ability(0).Rank, Is.EqualTo(1));
            Tap(_keyboard.qKey);
            Assert.That((hud.Begun, hud.SlotOf(1), controls.Sent), Is.EqualTo((0, HollowCrown.Sim.Units.AbilitySlots.PairOf(0, 1), 0)));
            Frames(0.5, () => false);
            Assert.That((hud.Begun, hud.Ability(0).CooldownSeconds), Is.EqualTo((0, 0f)), "it waits");
            Tap(_keyboard.qKey);
            Assert.That((hud.Begun, controls.Sent), Is.EqualTo((-1, 1)));
            Frames(5, () => hud.Ability(0).CooldownSeconds > 0f);
            Assert.That(hud.Ability(0).CooldownSeconds, Is.GreaterThan(0f));
        }

        [Test]
        public void The_Crown_where_it_lies_reaches_the_controls()
        {
            using TestServer server = TestServer.Start(Port);
            using var connection = new ClientConnection(Content, "127.0.0.1", Port, TeamId.Team1, 0);
            var controls = new ClientControls(connection.Kits, new ControlsDriver(_map));
            var clock = Stopwatch.StartNew();
            Run(connection, controls, clock, 10, () => Mine(connection, out _), false, Vec2.Zero);
            Assert.That(connection.Link.CrownOnGround, Is.Null, "20 minutes too early");
            Press(_mouse.rightButton, queueEventOnly: true);
            InputSystem.Update();
            controls.Frame(connection.Session, connection.Scene, true, Centre, Centre + new Vec2(0.5f, 0f));
            Assert.That((controls.Sent, controls.Marker.Kind), Is.EqualTo((1, MarkerKind.Claim)));
        }

        [Test]
        public void No_order_counts_while_the_match_waits_for_the_other_player()
        {
            using TestServer server = TestServer.Start(Port, wait: 2);
            using var connection = new ClientConnection(Content, "127.0.0.1", Port, TeamId.Team1, 0);
            var controls = new ClientControls(connection.Kits, new ControlsDriver(_map));
            var clock = Stopwatch.StartNew();
            Run(connection, controls, clock, 10, () => connection.Session.State == ClientState.Joined, false, Vec2.Zero);
            Assert.That(connection.Session.State, Is.EqualTo(ClientState.Joined));
            Press(_mouse.rightButton);
            Run(connection, controls, clock, 1, () => false, true, Open);
            Assert.That((connection.Link.Snapshots, controls.Sent, controls.Refused, controls.Marker.Kind), Is.EqualTo((0, 0, 0, MarkerKind.None)));

            using var other = new ClientConnection(Content, "127.0.0.1", Port, TeamId.Team2, 0);
            Run(connection, controls, clock, 5, () =>
            {
                other.Frame(clock.Elapsed.TotalSeconds);
                return Mine(connection, out _);
            }, false, Vec2.Zero);
            Assert.That(Mine(connection, out _), Is.True, "begun, and drawn");
            Assert.That((connection.Link.Hud.Gold, connection.Link.Hud.SkillPoints), Is.EqualTo((Content.Economy.StartingGold, 1)));
        }

        [Test]
        public void Nothing_is_queued_before_the_session_joins()
        {
            using var connection = new ClientConnection(Content, "127.0.0.1", Port + 1, TeamId.Team1, 0); // nobody listens
            var controls = new ClientControls(connection.Kits, new ControlsDriver(_map));
            Press(_mouse.rightButton);
            controls.Frame(connection.Session, connection.Scene, true, Centre);
            Assert.That(connection.Session.State, Is.Not.EqualTo(ClientState.Joined));
            Assert.That(controls.Controls, Is.Null);
            Assert.That(controls.Sent + controls.Refused, Is.Zero);
            Assert.That(connection.Session.Queued, Is.Zero);
            Assert.That(controls.Marker.Kind, Is.EqualTo(MarkerKind.None));
        }

        [Test]
        public void New_controls_for_a_new_claimant_cast_as_the_player_has_set_it_and_the_marker_serial_grows()
        {
            var wire = new WireContent(Content);
            var settings = new GameSettings();
            var controls = new ClientControls(new ClaimantKits(Content, wire), new ControlsDriver(_map), settings);
            Assert.That(controls.Ready(UnitId.None, TeamId.Team1), Is.Null);

            var first = new UnitId(3, 1);
            PlayerControls one = controls.Ready(first, TeamId.Team1)!;
            Assert.That(controls.Ready(first, TeamId.Team1), Is.SameAs(one), "the same Claimant keeps its controls");
            settings.SetCast(2, CastMode.Quick);
            settings[Setting.QuickAttackMove] = 1;
            controls.Ready(first, TeamId.Team1);
            Assert.That((one.Modes[2], one.Modes[1], one.QuickAttackMove), Is.EqualTo((CastMode.Quick, CastMode.Normal, true)), "at once");
            one.Frame(0, Vec2.Zero, true, new Vec2(5, 5), Pointed.None);
            one.Secondary();
            one.Secondary();
            Assert.That(controls.Marker.Serial, Is.EqualTo(2));

            PlayerControls two = controls.Ready(new UnitId(7, 1), TeamId.Team1)!;
            Assert.That(two, Is.Not.SameAs(one));
            Assert.That(two.Modes[2], Is.EqualTo(CastMode.Quick));
            Assert.That(two.QuickAttackMove, Is.True);
            Assert.That(controls.Marker.Kind, Is.EqualTo(MarkerKind.None), "no click yet with the new controls");
            two.Frame(0, Vec2.Zero, true, new Vec2(6, 6), Pointed.None);
            two.Secondary();
            Assert.That(controls.Marker.Serial, Is.EqualTo(3), "a marker view that showed serial 1 still sees a new click");
            Assert.That(controls.Marker.Point, Is.EqualTo(new Vec2(6, 6)));

            Assert.That(controls.Ready(new UnitId(7, 1), TeamId.Team2), Is.Not.SameAs(two), "another team is another player");
        }
    }

    /// <summary>The click marker (M6 input c2): shown at once where the order went, in the order's colour, then gone.</summary>
    public class ClickMarkerViewTests
    {
        private GameObject _root = null!;
        private ClickMarkerView _view = null!;

        [SetUp]
        public void Build()
        {
            _root = new GameObject("Root");
            _view = new ClickMarkerView(_root.transform);
        }

        [TearDown]
        public void Free()
        {
            _view.Dispose();
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void A_new_click_shows_at_its_point_in_its_colour_and_shrinks_away()
        {
            Assert.That(_view.Shown, Is.False);
            Assert.That(_view.Ring.transform.parent, Is.SameAs(_root.transform));
            Assert.That(_view.Ring.GetComponent<Collider>(), Is.Null, "a marker is never clicked on");

            _view.Apply(new ClickMarker(new Vec2(12, 30), MarkerKind.Move, UnitId.None, 1), 10.0);
            Assert.That(_view.Shown, Is.True);
            Assert.That(_view.Kind, Is.EqualTo(MarkerKind.Move));
            Assert.That(_view.Ring.transform.localPosition, Is.EqualTo(new Vector3(12, ClickMarkerView.Lift, 30)));
            Assert.That(_view.Ring.transform.localScale.x, Is.EqualTo(ClickMarkerView.StartSize).Within(1e-5f));
            Assert.That(_view.Ring.transform.localScale.y, Is.EqualTo(ClickMarkerView.Thickness).Within(1e-6f));
            Renderer renderer = _view.Ring.GetComponent<Renderer>();
            Assert.That(renderer.sharedMaterial.color, Is.EqualTo(ClickMarkerView.MoveColour));

            _view.Apply(new ClickMarker(new Vec2(12, 30), MarkerKind.Move, UnitId.None, 1), 10.3);
            float half = (ClickMarkerView.StartSize + ClickMarkerView.EndSize) / 2f;
            Assert.That(_view.Ring.transform.localScale.x, Is.EqualTo(half).Within(1e-4f));
            Assert.That(_view.Ring.transform.localScale.z, Is.EqualTo(half).Within(1e-4f));

            _view.Apply(new ClickMarker(new Vec2(12, 30), MarkerKind.Move, UnitId.None, 1), 10.0 + ClickMarkerView.Lifetime - 0.001);
            Assert.That(_view.Shown, Is.True, "still there just before its time is up");
            Assert.That(_view.Ring.transform.localScale.x, Is.EqualTo(ClickMarkerView.EndSize).Within(0.01f));
            _view.Apply(new ClickMarker(new Vec2(12, 30), MarkerKind.Move, UnitId.None, 1), 10.0 + ClickMarkerView.Lifetime + 0.001);
            Assert.That(_view.Shown, Is.False, "gone once its time is up");
            _view.Apply(new ClickMarker(new Vec2(12, 30), MarkerKind.Move, UnitId.None, 1), 10.7);
            Assert.That(_view.Shown, Is.False, "the same click is not shown twice");
        }

        [Test]
        public void Each_kind_has_its_colour_and_a_new_click_moves_the_marker_at_once()
        {
            _view.Apply(new ClickMarker(new Vec2(1, 2), MarkerKind.Attack, new UnitId(9, 2), 4), 1.0);
            Renderer renderer = _view.Ring.GetComponent<Renderer>();
            Assert.That(renderer.sharedMaterial.color, Is.EqualTo(ClickMarkerView.AttackColour));
            _view.Apply(new ClickMarker(new Vec2(5, 6), MarkerKind.AttackMove, UnitId.None, 5), 1.1);
            Assert.That(renderer.sharedMaterial.color, Is.EqualTo(ClickMarkerView.AttackMoveColour));
            Assert.That(_view.Kind, Is.EqualTo(MarkerKind.AttackMove));
            Assert.That(_view.Ring.transform.localPosition, Is.EqualTo(new Vector3(5, ClickMarkerView.Lift, 6)));
            _view.Apply(new ClickMarker(new Vec2(5, 6), MarkerKind.Claim, UnitId.None, 6), 1.1);
            Assert.That(renderer.sharedMaterial.color, Is.EqualTo(ClickMarkerView.ClaimColour));
            Assert.That(_view.Ring.transform.localScale.x, Is.EqualTo(ClickMarkerView.StartSize).Within(1e-5f), "starts over");
            Assert.That(ClickMarkerView.MoveColour, Is.Not.EqualTo(ClickMarkerView.AttackColour));
            Assert.That(ClickMarkerView.AttackMoveColour, Is.Not.EqualTo(ClickMarkerView.AttackColour));
        }

        [Test]
        public void No_click_shows_nothing()
        {
            _view.Apply(default, 1.0);
            Assert.That(_view.Shown, Is.False);
            _view.Apply(new ClickMarker(new Vec2(1, 2), MarkerKind.None, UnitId.None, 3), 1.0);
            Assert.That(_view.Shown, Is.False);
        }
    }
}
