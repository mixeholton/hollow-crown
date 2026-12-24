using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UIElements;
using Is = NUnit.Framework.Is;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>
    /// From the first playtest: the rings of the Bulwarks near the player, the line from the one that shoots at it, the
    /// words that say so, and the grey world of the dead. What reaches how far is tested with the client.
    /// </summary>
    public class TowersViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private GreyboxMaterials _materials = null!;
        private GameObject _root = null!;
        private MatchSession _session = null!;
        private WireContent _wire = null!;
        private SnapshotHistory _history = null!;
        private ClientMatchView _known = null!;
        private UnitScene _units = null!;
        private OwnHud _hud = null!;
        private TowerScene _towers = null!;
        private TowersView _view = null!;

        [SetUp]
        public void Build()
        {
            _materials = GreyboxMaterials.CreateDefault();
            _root = new GameObject("Root");
            _wire = new WireContent(Content);
            _session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
            _history = new SnapshotHistory();
            _known = new ClientMatchView(Content, _wire, TeamId.Team1);
            var looks = new UnitLooks(Content, _wire);
            _units = new UnitScene(looks);
            _hud = new OwnHud(Content, _wire);
            _towers = new TowerScene(Content, _known, looks);
            _view = new TowersView(_root.transform, _materials, TeamId.Team1);
        }

        [TearDown]
        public void Free()
        {
            _view.Dispose();
            Object.DestroyImmediate(_root);
            foreach (Material? m in _materials.All)
                if (m != null) Object.DestroyImmediate(m);
        }

        private Unit Me => _session.Team1[0];

        private Unit Outer(TeamId team)
        {
            foreach (Unit u in _session.World.Units)
                if (u.Team == team && u.Brain.Kind == BrainKind.Bulwark && !u.IsInvulnerable) return u;
            throw new InvalidOperationException("no outer Bulwark");
        }

        /// <summary>The player held this far west of a Bulwark for a few ticks, and what is shown then.</summary>
        private void At(Unit tower, float metres)
        {
            for (int t = 0; t < 6; t++)
            {
                Me.Position = tower.Position - new Vec2(metres, 0f);
                _session.Match.Step();
            }
            Show();
        }

        private void Show()
        {
            Snapshot s = _history.Capture(_session.World, TeamId.Team1, _wire);
            _known.Update(s);
            _hud.Update(s, Me.Id);
            var now = new SnapshotInterpolator();
            Assert.That(now.Update(_history, (uint)_session.World.Tick, _session.World.Tick), Is.True);
            _units.Update(now);
            _towers.Update(_units, Me.Id, _hud.AimedAtBy);
            _view.Apply(_towers, 0);
        }

        private static void Near(Vec2 actual, Vec2 expected) => Assert.That(Vec2.Distance(actual, expected), Is.LessThan(0.02f), $"{actual}, not {expected}");

        private static Vec2 Corner(AimView.Shape shape, float x) => MapSpace.ToSim(shape.Object.transform.TransformPoint(x, 0f, 0f));

        [Test]
        public void A_ring_is_faint_fainter_for_ones_own_and_as_wide_as_the_reach()
        {
            Unit theirs = Outer(TeamId.Team2), ours = Outer(TeamId.Team1);
            At(ours, 4f);
            AimView.Shape own = _view.Rings.Single(r => r.Shown && Vec2.Distance(MapSpace.ToSim(r.Object.transform.position), ours.Position) < 0.1f);
            Color colour = own.Material.GetColor("_BaseColor"), side = _materials.SideColour(TeamId.Team1);
            Assert.That(colour.a, Is.EqualTo(TowersView.OwnAlpha).Within(1e-3f));
            Assert.That(new Vector3(colour.r - side.r, colour.g - side.g, colour.b - side.b).magnitude, Is.LessThan(1e-3f));

            At(theirs, 12f);
            Assert.That(_view.Rings.Count(r => r.Shown), Is.EqualTo(_towers.Count));
            TowerReach reach = Enumerable.Range(0, _towers.Count).Select(i => _towers[i]).Single(t => t.Id == theirs.Id);
            AimView.Shape ring = _view.Rings.Single(r => r.Shown && Vec2.Distance(MapSpace.ToSim(r.Object.transform.position), theirs.Position) < 0.1f);
            Near(Corner(ring, 1f), theirs.Position + new Vec2(reach.Reach, 0f));
            Assert.That(ring.Material.GetColor("_BaseColor").a, Is.EqualTo(reach.Shown * TowersView.EnemyAlpha).Within(1e-3f).And.InRange(0.1f, TowersView.EnemyAlpha));
            Assert.That((_view.Line.Shown, _view.Feet.Shown), Is.EqualTo((false, false)), "out of its reach nothing aims");
            Assert.That(ring.Object.transform.position.y, Is.LessThan(AimView.Lift), "under what the player aims");
        }

        [Test]
        public void The_one_that_shoots_at_the_player_draws_a_line_to_its_feet()
        {
            Unit tower = Outer(TeamId.Team2);
            At(tower, 6f);
            Assert.That(_towers.Aiming, Is.GreaterThanOrEqualTo(0));
            Assert.That((_view.Line.Shown, _view.Feet.Shown), Is.EqualTo((true, true)));
            Near(Corner(_view.Line, -1f), tower.Position);
            Near(Corner(_view.Line, 1f), Me.Position + new Vec2(TowersView.FeetRadius, 0f));
            Near(MapSpace.ToSim(_view.Feet.Object.transform.position), Me.Position);
            Assert.That(_view.Rings[_towers.Aiming].Material.GetColor("_BaseColor").a, Is.EqualTo(TowersView.AimingAlpha).Within(1e-3f));

            float bright = _view.Line.Material.GetColor("_BaseColor").a;
            _view.Apply(_towers, 0.5 / TowersView.BeatsPerSecond);
            float dim = _view.Line.Material.GetColor("_BaseColor").a;
            Assert.That(bright, Is.EqualTo(1f).Within(0.01f));
            Assert.That(dim, Is.EqualTo(0.4f).Within(0.01f), "it beats, and never goes out");
            double now = 0;
            Assert.That(() =>
            {
                for (int f = 0; f < 20; f++) _view.Apply(_towers, now += 0.016);
            }, Is.Not.AllocatingGCMemory());

            At(tower, 40f);
            Assert.That((_view.Line.Shown, _view.Feet.Shown), Is.EqualTo((false, false)));
        }

        [TestCase(1920, 1080)]
        [TestCase(1024, 768)]
        public void The_words_under_the_clock_say_who_shoots_and_how_long_the_dead_wait(int width, int height)
        {
            using InputActionMap keys = ControlBindings.CreateDefault();
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            var target = new RenderTexture(width, height, 0);
            settings.targetTexture = target;
            document.panelSettings = settings;
            try
            {
                var hud = new OwnHudView(document.rootVisualElement, keys);
                var view = new DangerView(hud.Screen);
                void Frame()
                {
                    hud.Apply(_hud);
                    view.Apply(_hud);
                    RuntimePanels.Layout();
                }
                void Whole(string title, string detail)
                {
                    Frame();
                    Assert.That((view.Title.text, view.Detail.text, view.Box.resolvedStyle.display), Is.EqualTo((title, detail, DisplayStyle.Flex)));
                    Rect box = view.Box.worldBound, whole = document.rootVisualElement.worldBound;
                    Assert.That(whole.Contains(box.min) && whole.Contains(box.max), Is.True);
                    Assert.That(box.yMin, Is.GreaterThan(hud.Clock.worldBound.yMax), "under the clock");
                    Assert.That(box.yMax, Is.LessThan(whole.height * 0.3f), "out of the fight");
                    Assert.That(box.center.x, Is.EqualTo(whole.center.x).Within(1f));
                    Assert.That(box.Contains(view.Title.worldBound.min) && box.Contains(view.Title.worldBound.max), Is.True);
                }

                Unit tower = Outer(TeamId.Team2);
                At(tower, 40f);
                Frame();
                Assert.That(view.Box.resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "nothing to say");
                At(tower, 6f);
                Whole(DangerView.Aimed, "");
                Assert.That(() =>
                {
                    for (int f = 0; f < 20; f++) view.Apply(_hud);
                }, Is.Not.AllocatingGCMemory());
                for (int t = 0; t < 45; t++)
                {
                    Me.RestoreFullHealth();
                    At(tower, 6f);
                }
                Assert.That(_hud.BulwarkHeat, Is.GreaterThan(1.1f));
                Whole(DangerView.Aimed, System.FormattableString.Invariant($"its blows: {Mathf.FloorToInt(_hud.BulwarkHeat * 10f + 0.01f) / 10f:0.0} times as hard"));

                _session.World.Combat.Deal(tower, Me, DamageType.True, 1e6f);
                _session.Match.Step();
                Show();
                Assert.That(_hud.IsDead, Is.True);
                Whole(DangerView.Fallen, $"back in {Mathf.CeilToInt(_hud.RespawnSeconds)}");
                for (int t = 0; t < 45; t++) _session.Match.Step();
                Show();
                Whole(DangerView.Fallen, $"back in {Mathf.CeilToInt(_hud.RespawnSeconds)}");
                while (Me.IsDead) _session.Match.Step();
                Show();
                Frame();
                Assert.That(view.Box.resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "back");
            }
            finally
            {
                Object.DestroyImmediate(document.gameObject);
                Object.DestroyImmediate(settings);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void The_world_goes_grey_and_gets_its_colour_back()
        {
            using var grey = new GreyedWorld();
            grey.Apply(false, 10);
            Assert.That((grey.Amount, Shader.GetGlobalFloat(GreyedWorld.Id)), Is.EqualTo((0f, 0f)));
            grey.Apply(true, 11); // dead for as long as the last frame took
            float first = grey.Amount;
            Assert.That(first, Is.EqualTo(1f), "a long frame does not start it late");
            grey.Apply(false, 11 + GreyedWorld.ReturnSeconds / 2);
            Assert.That(grey.Amount, Is.EqualTo(0.5f).Within(1e-3f));
            grey.Apply(true, 11 + GreyedWorld.ReturnSeconds / 2 + GreyedWorld.GoSeconds / 4);
            Assert.That(grey.Amount, Is.EqualTo(0.75f).Within(1e-3f));
            Assert.That(Shader.GetGlobalFloat(GreyedWorld.Id), Is.InRange(0.75f, 1f));
            grey.Dispose();
            Assert.That(Shader.GetGlobalFloat(GreyedWorld.Id), Is.Zero, "the next match begins in colour");
        }

        [Test]
        public void Every_shader_of_the_games_own_goes_grey_with_it()
        {
            string[] files = System.IO.Directory.GetFiles(System.IO.Path.Combine(Application.dataPath, "HollowCrown", "Shaders"), "*.shader");
            Assert.That(files, Has.Length.GreaterThanOrEqualTo(6));
            foreach (string file in files) Assert.That(System.IO.File.ReadAllText(file), Does.Contain("Greyed("), file);
        }
    }
}
