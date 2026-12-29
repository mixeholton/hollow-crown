using System;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>The numbers over what the player hit (M7): what it says, where, and gone when it should be.</summary>
    public class HitNumbersViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private GameObject _eye = null!;
        private Camera _camera = null!;
        private InputActionMap _keys = null!;
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private OwnHudView _panel = null!;
        private UnitBarsView _bars = null!;
        private HitNumbersView _numbers = null!;

        private readonly Blows _blows = new Blows();
        private World _world = null!;
        private Match _match = null!;
        private Unit _me = null!, _foe = null!, _levy = null!;
        private SnapshotHistory _history = null!;
        private WireContent _wire = null!;
        private UnitScene _units = null!;
        private HitScene _hits = null!;
        private readonly SnapshotInterpolator _interpolator = new SnapshotInterpolator();

        private sealed class Blows : ISimSystem
        {
            public Action? Do;
            public string Name => "Blows";
            public SimPhase Phase => SimPhase.Combat;
            public void Tick(World world) => Do?.Invoke();
        }

        [SetUp]
        public void Build()
        {
            _eye = new GameObject("Eye");
            _camera = _eye.AddComponent<Camera>();
            _camera.aspect = 16f / 9f;
            PlayerCamera.Look(_camera, new Vec2(20f, 20f));
            _keys = ControlBindings.CreateDefault();
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _target = new RenderTexture(1920, 1080, 0);
            _settings.targetTexture = _target;
            _panel = new OwnHudView(_document.rootVisualElement, _keys);
            _bars = new UnitBarsView(_panel.Screen);
            _numbers = new HitNumbersView(_panel.Screen);

            _world = new World(64, seed: 1);
            _match = new Match(_world, new ISimSystem[] { _blows, new DeathSystem() });
            _me = Spawn(TeamId.Team1, new Vec2(20f, 20f), "claimant.vesper");
            _foe = Spawn(TeamId.Team2, new Vec2(23f, 21f), "claimant.grael");
            _levy = Spawn(TeamId.Team2, new Vec2(18f, 23f), "levy.footman");
            _levy.GoldBounty = 21;
            _wire = new WireContent(Content);
            _history = new SnapshotHistory();
            _units = new UnitScene(new UnitLooks(Content, _wire));
            _hits = new HitScene();
            var hud = new OwnHud(Content, _wire);
            Play(null);
            _history.TryGet((uint)_world.Tick, out Snapshot first);
            hud.Update(first, _me.Id);
            _panel.Apply(hud);
            RuntimePanels.Layout();
            Play(null);
        }

        [TearDown]
        public void Free()
        {
            Object.DestroyImmediate(_document.gameObject);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
            _keys.Dispose();
            Object.DestroyImmediate(_eye);
        }

        private Unit Spawn(TeamId team, Vec2 at, string archetype)
        {
            Unit u = _world.Units.Spawn(team, at, 0.5f);
            u.Archetype = archetype;
            u.Role = archetype.StartsWith("claimant", StringComparison.Ordinal) ? UnitRole.Claimant : UnitRole.Expendable;
            u.Stats.SetBase(StatId.MaxHealth, 1000);
            u.RestoreFullHealth();
            return u;
        }

        private void Play(Action? blows, int ticks = 1)
        {
            for (int t = 0; t < ticks; t++)
            {
                _blows.Do = t == 0 ? blows : null;
                _match.Step();
                _history.Capture(_world, TeamId.Team1, _wire);
                Assert.That(_interpolator.Update(_history, (uint)_world.Tick, _world.Tick), Is.True);
                _units.Update(_interpolator);
                _history.TryGet((uint)_world.Tick, out Snapshot newest);
                _hits.Update(_interpolator, _units, newest, _me.Id);
            }
            _numbers.Apply(_hits, _camera);
        }

        private static bool On(Label label) => label.style.display == DisplayStyle.Flex;
        private static Vector2 At(Label label) => new Vector2(label.style.translate.value.x.value, label.style.translate.value.y.value);

        [Test]
        public void It_says_what_was_hit_for_beside_the_body_and_rises_and_fades()
        {
            Assert.That(_numbers.Count, Is.Zero);
            Play(() => _world.Combat.Deal(_me, _foe, DamageType.True, 90f));
            Assert.That(_numbers.Count, Is.EqualTo(1));
            Label amount = _numbers.Amount(0);
            Assert.That((amount.text, On(amount), On(_numbers.Gold(0)), amount.style.opacity.value), Is.EqualTo(("90", true, false, 1f)));
            Vector3 view = _camera.WorldToViewportPoint(MapSpace.ToWorld(_foe.Position, HitNumbersView.Chest));
            Vector2 body = new Vector2(view.x * 1920f, (1f - view.y) * 1080f), start = At(amount);
            Assert.That(start.x - body.x, Is.InRange(15f, 60f), "at its side");
            Assert.That(start.y + HitNumbersView.Line * 0.5f, Is.EqualTo(body.y).Within(2f));

            Play(null, 6);
            Assert.That(body.y - At(amount).y, Is.GreaterThan(body.y - start.y + 10f), "up");
            Assert.That(amount.style.opacity.value, Is.EqualTo(1f));
            Play(null, 13);
            Assert.That(amount.style.opacity.value, Is.InRange(0.2f, 0.9f));
            Play(null, 8);
            Assert.That((_numbers.Count, On(amount)), Is.EqualTo((0, false)));
        }

        [Test]
        public void A_kill_pays_under_it_and_a_big_hit_is_big()
        {
            Play(() =>
            {
                _world.Combat.Deal(_me, _levy, DamageType.True, 5000f);
                _world.Combat.Deal(_me, _foe, DamageType.True, 300f);
            });
            Assert.That(_numbers.Count, Is.EqualTo(2));
            Assert.That((_numbers.Amount(1).text, _numbers.Gold(1).text, On(_numbers.Gold(1))), Is.EqualTo(("1000", "+21", true)), "those of one moment come by their ids");
            Assert.That(At(_numbers.Gold(1)).y, Is.GreaterThan(At(_numbers.Amount(1)).y + 10f), "below");
            Assert.That((_numbers.Amount(0).text, On(_numbers.Gold(0))), Is.EqualTo(("300", false)));
            Assert.That(_numbers.Amount(1).style.fontSize.value.value, Is.EqualTo(HitNumbersView.Size), "a Levy's is no big hit");
            Assert.That(_numbers.Amount(0).style.fontSize.value.value, Is.EqualTo(HitNumbersView.BigSize));
            Play(null, 20);
            Play(() => _world.Combat.Deal(_me, _foe, DamageType.True, 12f), 10);
            Assert.That((_numbers.Amount(0).text, _numbers.Amount(0).style.fontSize.value.value, On(_numbers.Gold(0))), Is.EqualTo(("12", (float)HitNumbersView.Size, false)), "the label used again");
        }

        [Test]
        public void Off_the_screen_there_is_none_they_lie_over_the_bars_and_still_ones_allocate_nothing()
        {
            Assert.That(_panel.Screen.IndexOf(_numbers.Layer), Is.EqualTo(_panel.Screen.IndexOf(_bars.Layer) + 1));
            Play(() => _world.Combat.Deal(_me, _foe, DamageType.True, 90f));
            PlayerCamera.Look(_camera, new Vec2(90f, 60f));
            _numbers.Apply(_hits, _camera);
            Assert.That(_numbers.Count, Is.Zero);
            PlayerCamera.Look(_camera, new Vec2(20f, 20f));
            void Frames()
            {
                for (int i = 0; i < 50; i++) _numbers.Apply(_hits, _camera);
            }
            Frames();
            Assert.That(_numbers.Count, Is.EqualTo(1));
            Assert.That(Frames, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(Is.Not));
            Assert.Throws<ArgumentNullException>(() => _numbers.Apply(null!, _camera));
            Assert.Throws<ArgumentNullException>(() => _numbers.Apply(_hits, null!));
            Assert.Throws<ArgumentNullException>(() => _ = new HitNumbersView(null!));
        }
    }
}
