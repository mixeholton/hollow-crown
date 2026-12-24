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
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The player's keys (M6 input c1): the Input System's test keyboard and mouse pressed through the default
    /// bindings, the driver's calls checked by the commands <see cref="PlayerControls"/> sends. Quill's kit: 0, 1 and 3
    /// points, 2 a direction. Grael's: 0 an enemy unit, 1 a unit, 2 an ally unit, 3 himself.
    /// </summary>
    public class ControlsDriverTests : InputTestFixture
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();
        private static WireContent? _wire;
        private static WireContent Wire => _wire ??= new WireContent(Content);
        private static ClaimantKits? _kits;
        private static ClaimantKits Kits => _kits ??= new ClaimantKits(Content, Wire);

        private static readonly UnitId Me = new UnitId(3, 1);
        private static readonly Vec2 Here = new Vec2(10, 10), Ground = new Vec2(14, 12);

        private Keyboard _keyboard = null!;
        private Mouse _mouse = null!;
        private InputActionMap _map = null!;
        private ControlsDriver _driver = null!;

        public override void Setup()
        {
            base.Setup();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            _map = ControlBindings.CreateDefault();
            _map.Enable();
            _driver = new ControlsDriver(_map);
        }

        public override void TearDown()
        {
            _map.Disable();
            _map.Dispose();
            base.TearDown();
        }

        private static int Archetype(string claimant)
        {
            for (int a = 0; a < Wire.ArchetypeCount; a++)
                if (Wire.Archetype(a) == claimant) return a;
            throw new System.InvalidOperationException(claimant);
        }

        private static PlayerControls Controls(string claimant)
        {
            var controls = new PlayerControls(Kits, Me, TeamId.Team1);
            controls.Frame(Archetype(claimant), Here, true, Ground, Pointed.None);
            return controls;
        }

        private static Command Only(PlayerControls controls)
        {
            Assert.That(controls.CommandCount, Is.EqualTo(1));
            return controls.Command(0);
        }

        [Test]
        public void Every_action_starts_on_its_default_key()
        {
            string[] expected =
            {
                ControlBindings.Point, "<Pointer>/position", ControlBindings.Order, "<Mouse>/rightButton",
                ControlBindings.Confirm, "<Mouse>/leftButton", ControlBindings.AttackMove, "<Keyboard>/a",
                ControlBindings.Stop, "<Keyboard>/s", ControlBindings.Cancel, "<Keyboard>/escape",
                ControlBindings.Ability(0), "<Keyboard>/q", ControlBindings.Ability(1), "<Keyboard>/w",
                ControlBindings.Ability(2), "<Keyboard>/e", ControlBindings.Ability(3), "<Keyboard>/r",
                ControlBindings.Ability(4), "<Keyboard>/d", ControlBindings.Ability(5), "<Keyboard>/f",
                ControlBindings.Ability(6), "<Keyboard>/1", ControlBindings.Ability(7), "<Keyboard>/2",
                ControlBindings.CameraCentre, "<Keyboard>/space", ControlBindings.CameraLock, "<Keyboard>/y",
                ControlBindings.Recall, "<Keyboard>/b", ControlBindings.Shop, "<Keyboard>/p",
                ControlBindings.Score, "<Keyboard>/tab", ControlBindings.Music, "<Keyboard>/f9",
                ControlBindings.Quieter, "<Keyboard>/f10", ControlBindings.Louder, "<Keyboard>/f11",
            };
            for (int i = 0; i < expected.Length; i += 2)
            {
                InputAction action = _map.FindAction(expected[i], true);
                Assert.That(action.bindings.Count, Is.EqualTo(1), expected[i]);
                Assert.That(action.bindings[0].path, Is.EqualTo(expected[i + 1]), expected[i]);
            }
            InputAction self = _map.FindAction(ControlBindings.SelfCast, true);
            Assert.That(self.bindings.Count, Is.EqualTo(2));
            Assert.That(self.bindings[0].path, Is.EqualTo("<Keyboard>/leftAlt"));
            Assert.That(self.bindings[1].path, Is.EqualTo("<Keyboard>/rightAlt"));
            InputAction level = _map.FindAction(ControlBindings.LevelUp, true);
            Assert.That(level.bindings.Count, Is.EqualTo(2));
            Assert.That(level.bindings[0].path, Is.EqualTo("<Keyboard>/leftCtrl"));
            Assert.That(level.bindings[1].path, Is.EqualTo("<Keyboard>/rightCtrl"));
            Assert.That(_map.actions.Count, Is.EqualTo(24));
        }

        [Test]
        public void The_right_button_moves_to_the_ground_point()
        {
            PlayerControls controls = Controls("claimant.quill");
            Press(_mouse.rightButton);
            _driver.Apply(controls);
            Command sent = Only(controls);
            Assert.That(sent.Type, Is.EqualTo(CommandType.Move));
            Assert.That(sent.Point, Is.EqualTo(Ground));

            Release(_mouse.rightButton);
            _driver.Apply(controls);
            Assert.That(controls.CommandCount, Is.EqualTo(1), "a held or released button orders once");
        }

        [Test]
        public void Q_aims_and_the_left_button_casts_at_the_ground_point()
        {
            PlayerControls controls = Controls("claimant.quill");
            Press(_keyboard.qKey);
            _driver.Apply(controls);
            Assert.That(controls.Aiming, Is.EqualTo(0));
            Assert.That(controls.CommandCount, Is.Zero);

            Press(_mouse.leftButton);
            _driver.Apply(controls);
            Command sent = Only(controls);
            Assert.That(sent.Type, Is.EqualTo(CommandType.Cast));
            Assert.That(sent.Slot, Is.EqualTo(0));
            Assert.That(sent.Point, Is.EqualTo(Ground));
            Assert.That(controls.Aiming, Is.EqualTo(-1));
        }

        [Test]
        public void Each_ability_key_aims_its_own_slot()
        {
            ButtonControlFor[] keys =
            {
                new ButtonControlFor(0, k => k.qKey), new ButtonControlFor(1, k => k.wKey),
                new ButtonControlFor(2, k => k.eKey), new ButtonControlFor(3, k => k.rKey),
            };
            foreach (ButtonControlFor key in keys)
            {
                PlayerControls controls = Controls("claimant.quill");
                Press(key.Of(_keyboard));
                _driver.Apply(controls);
                Assert.That(controls.Aiming, Is.EqualTo(key.Slot), key.Slot.ToString());
                Release(key.Of(_keyboard));
            }
        }

        private readonly struct ButtonControlFor
        {
            public readonly int Slot;
            private readonly System.Func<Keyboard, UnityEngine.InputSystem.Controls.KeyControl> _key;
            public ButtonControlFor(int slot, System.Func<Keyboard, UnityEngine.InputSystem.Controls.KeyControl> key) { Slot = slot; _key = key; }
            public UnityEngine.InputSystem.Controls.KeyControl Of(Keyboard keyboard) => _key(keyboard);
        }

        [Test]
        public void Letting_go_casts_in_quick_with_indicator()
        {
            PlayerControls controls = Controls("claimant.quill");
            controls.Modes[1] = CastMode.QuickWithIndicator;
            Press(_keyboard.wKey);
            _driver.Apply(controls);
            Assert.That(controls.CommandCount, Is.Zero);
            Release(_keyboard.wKey);
            _driver.Apply(controls);
            Command sent = Only(controls);
            Assert.That(sent.Type, Is.EqualTo(CommandType.Cast));
            Assert.That(sent.Slot, Is.EqualTo(1));
        }

        [Test]
        public void Alt_held_casts_an_ally_spell_on_oneself()
        {
            PlayerControls controls = Controls("claimant.grael");
            Press(_keyboard.leftAltKey);
            Press(_keyboard.eKey);
            _driver.Apply(controls);
            Command sent = Only(controls);
            Assert.That(sent.Type, Is.EqualTo(CommandType.Cast));
            Assert.That(sent.Slot, Is.EqualTo(2));
            Assert.That(sent.Target, Is.EqualTo(Me));
        }

        [Test]
        public void Ctrl_held_levels_the_ability_up_instead_of_casting_it()
        {
            PlayerControls controls = Controls("claimant.quill");
            Press(_keyboard.leftCtrlKey);
            Press(_keyboard.wKey);
            _driver.Apply(controls);
            Command sent = Only(controls);
            Assert.That((sent.Type, sent.Slot), Is.EqualTo((CommandType.LevelUp, 1)));
            Assert.That(controls.Aiming, Is.EqualTo(-1));
            Release(_keyboard.wKey);
            Release(_keyboard.leftCtrlKey);
            controls.ClearCommands();
            Press(_keyboard.wKey);
            _driver.Apply(controls);
            Assert.That((controls.CommandCount, controls.Aiming), Is.EqualTo((0, 1)), "let go, it casts again");
        }

        [Test]
        public void B_recalls()
        {
            PlayerControls controls = Controls("claimant.quill");
            Press(_keyboard.bKey);
            _driver.Apply(controls);
            Assert.That(Only(controls).Type, Is.EqualTo(CommandType.Recall));
        }

        [Test]
        public void Without_alt_the_ally_spell_aims()
        {
            PlayerControls controls = Controls("claimant.grael");
            Press(_keyboard.eKey);
            _driver.Apply(controls);
            Assert.That(controls.Aiming, Is.EqualTo(2));
            Assert.That(controls.CommandCount, Is.Zero);
        }

        [Test]
        public void A_then_the_left_button_attack_moves()
        {
            PlayerControls controls = Controls("claimant.quill");
            Press(_keyboard.aKey);
            _driver.Apply(controls);
            Assert.That(controls.AimingAttackMove, Is.True);
            Press(_mouse.leftButton);
            _driver.Apply(controls);
            Command sent = Only(controls);
            Assert.That(sent.Type, Is.EqualTo(CommandType.AttackMove));
            Assert.That(sent.Point, Is.EqualTo(Ground));
        }

        [Test]
        public void S_stops_and_escape_drops_the_aim()
        {
            PlayerControls controls = Controls("claimant.quill");
            Press(_keyboard.qKey);
            _driver.Apply(controls);
            Press(_keyboard.escapeKey);
            _driver.Apply(controls);
            Assert.That(controls.Aiming, Is.EqualTo(-1));
            Assert.That(controls.CommandCount, Is.Zero);

            Press(_keyboard.sKey);
            _driver.Apply(controls);
            Assert.That(Only(controls).Type, Is.EqualTo(CommandType.Stop));
        }

        [Test]
        public void A_key_and_a_click_in_one_frame_act_key_first()
        {
            PlayerControls controls = Controls("claimant.quill");
            // Q then the left button: the aim is made, then the click casts it. Click first would cast nothing.
            Press(_keyboard.qKey, queueEventOnly: true);
            Press(_mouse.leftButton, queueEventOnly: true);
            InputSystem.Update();
            _driver.Apply(controls);
            Command sent = Only(controls);
            Assert.That(sent.Type, Is.EqualTo(CommandType.Cast));
            Assert.That(sent.Slot, Is.EqualTo(0));
        }

        [Test]
        public void A_binding_override_moves_an_ability_to_another_key()
        {
            _map.FindAction(ControlBindings.Ability(0), true).ApplyBindingOverride("<Keyboard>/z");
            PlayerControls controls = Controls("claimant.quill");
            Press(_keyboard.qKey);
            _driver.Apply(controls);
            Assert.That(controls.Aiming, Is.EqualTo(-1), "Q no longer aims slot 0");
            Press(_keyboard.zKey);
            _driver.Apply(controls);
            Assert.That(controls.Aiming, Is.EqualTo(0));
        }

        /// <summary>The pointer on the panel: neither button orders, an aim waits, and the keys go on working.</summary>
        [Test]
        public void A_click_on_the_panel_is_no_order_but_a_key_is()
        {
            PlayerControls controls = Controls("claimant.quill");
            Press(_keyboard.qKey);
            _driver.Apply(controls, clicks: false);
            Assert.That(controls.Aiming, Is.EqualTo(0));
            Press(_mouse.leftButton);
            _driver.Apply(controls, clicks: false);
            Assert.That((controls.CommandCount, controls.Aiming), Is.EqualTo((0, 0)));
            Press(_mouse.rightButton);
            _driver.Apply(controls, clicks: false);
            Assert.That((controls.CommandCount, controls.Aiming), Is.EqualTo((0, 0)));
            Press(_keyboard.sKey);
            _driver.Apply(controls, clicks: false);
            Assert.That(Only(controls).Type, Is.EqualTo(CommandType.Stop));
        }

        [Test]
        public void The_pointer_reads_the_mouse_position()
        {
            Set(_mouse.position, new Vector2(321, 123));
            Assert.That(_driver.Pointer, Is.EqualTo(new Vector2(321, 123)));
        }

        [Test]
        public void A_missing_action_is_refused()
        {
            var map = new InputActionMap("Empty");
            Assert.Throws<System.ArgumentException>(() => new ControlsDriver(map));
            map.Dispose();
        }
    }

    /// <summary>The click point (M6 input c1): where the pointer's ray meets the ground, y = 0.</summary>
    public class GroundPickTests
    {
        [Test]
        public void A_ray_down_meets_the_ground()
        {
            Assert.That(GroundPick.TryPick(new Ray(new Vector3(0, 10, 0), new Vector3(1, -1, 2)), out Vec2 ground), Is.True);
            Assert.That(ground.X, Is.EqualTo(10f).Within(1e-4f));
            Assert.That(ground.Y, Is.EqualTo(20f).Within(1e-4f));
        }

        [Test]
        public void A_level_or_upward_ray_or_one_from_below_picks_nothing()
        {
            Assert.That(GroundPick.TryPick(new Ray(new Vector3(0, 10, 0), new Vector3(1, 0, 0)), out _), Is.False);
            Assert.That(GroundPick.TryPick(new Ray(new Vector3(0, 10, 0), new Vector3(0, 1, 1)), out _), Is.False);
            Assert.That(GroundPick.TryPick(new Ray(new Vector3(0, -1, 0), new Vector3(0, -1, 0)), out _), Is.False);
            Assert.That(GroundPick.TryPick(new Ray(new Vector3(0, 0, 0), new Vector3(0, -1, 0)), out _), Is.False);
        }

        [Test]
        public void The_overview_cameras_centre_picks_the_point_it_looks_at()
        {
            var go = new GameObject("Camera");
            try
            {
                var camera = go.AddComponent<Camera>();
                go.transform.position = new Vector3(80, 120, -35);
                go.transform.LookAt(new Vector3(80, 0, 52));
                var centre = new Vector2(camera.pixelWidth / 2f, camera.pixelHeight / 2f);
                Assert.That(GroundPick.TryPick(camera, centre, out Vec2 ground), Is.True);
                Assert.That(ground.X, Is.EqualTo(80f).Within(0.5f));
                Assert.That(ground.Y, Is.EqualTo(52f).Within(0.5f));
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
