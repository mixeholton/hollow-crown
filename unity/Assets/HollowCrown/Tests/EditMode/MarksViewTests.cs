using System.Linq;
using HollowCrown.Client;
using HollowCrown.Editor;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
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
    /// <summary>What has been left on a unit stands over its own bar. What a mark says is tested with the client.</summary>
    public class MarksViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private GameObject _eye = null!;
        private Camera _camera = null!;
        private InputActionMap _keys = null!;
        private UIDocument _document = null!;
        private PanelSettings _settings = null!;
        private RenderTexture _target = null!;
        private UnitBarsView _bars = null!;
        private MarksView _view = null!;
        private MarksScene _marks = null!;
        private MatchSession _session = null!;
        private WireContent _wire = null!;

        [SetUp]
        public void Build()
        {
            _eye = new GameObject("Eye");
            _camera = _eye.AddComponent<Camera>();
            _camera.aspect = 16f / 9f;
            _keys = ControlBindings.CreateDefault();
            _document = OwnHudView.CreateDocument(null);
            _settings = Object.Instantiate(_document.panelSettings);
            _document.panelSettings = _settings;
            _target = new RenderTexture(1920, 1080, 0);
            _settings.targetTexture = _target;
            var hud = new OwnHudView(_document.rootVisualElement, _keys);
            _bars = new UnitBarsView(hud.Screen);
            _view = new MarksView(_bars);
            _marks = new MarksScene();
            _wire = new WireContent(Content);
            MatchConfig config = MatchConfig.Standard(1, 3);
            config.Team1 = new[] { "claimant.hob" };
            _session = MatchFactory.Create(Content, config);
            for (int t = 0; t < 4; t++) _session.Match.Step();
            var mine = new OwnHud(Content, _wire); // nothing is laid out before the HUD knows whose it is
            var snapshot = new Snapshot();
            snapshot.Capture(_session.World, TeamId.Team1, _wire);
            mine.Update(snapshot, Hob.Id);
            hud.Apply(mine);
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

        private Unit Hob => _session.Team1[0];

        private void Show(Vec2 looksAt)
        {
            Vector3 there = MapSpace.ToWorld(looksAt);
            _eye.transform.position = there + new Vector3(0f, 14f, -9f);
            _eye.transform.LookAt(there);
            var history = new SnapshotHistory();
            Snapshot s = history.Capture(_session.World, TeamId.Team1, _wire);
            var now = new SnapshotInterpolator();
            Assert.That(now.Update(history, (uint)_session.World.Tick, _session.World.Tick), Is.True);
            var units = new UnitScene(new UnitLooks(Content, _wire));
            units.Update(now);
            _marks.Update(s, _session.World.Tick);
            RuntimePanels.Layout();
            _bars.Apply(units, _camera, Hob.Id, TeamId.Team1);
            _view.Apply(_marks);
            RuntimePanels.Layout();
        }

        private Rect BarOfHob() => _bars.FrameAt(Enumerable.Range(0, _bars.Count).Single(b => _bars.UnitAt(b) == Hob.Id));

        [Test]
        public void His_plates_are_two_lit_pips_over_the_middle_of_his_bar()
        {
            Show(Hob.Position);
            Assert.That(_view.Count, Is.EqualTo(1));
            MarksView.Badge badge = _view.At(0);
            Assert.That((badge.Unit, badge.Kind, badge.Lit, badge.Pips, badge.Line, badge.HasPicture), Is.EqualTo((Hob.Id, MarkKind.Plates, 2, 2, -1, true)));
            Rect bar = BarOfHob(), at = badge.worldBound;
            Assert.That(badge.resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(at.center.x, Is.EqualTo(bar.center.x).Within(1.5f));
            Assert.That(at.yMax, Is.LessThanOrEqualTo(bar.yMin).And.GreaterThan(bar.yMin - 12f), "over it and not far");
            Assert.That(() =>
            {
                for (int f = 0; f < 20; f++) _view.Apply(_marks);
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Two_marks_stand_beside_each_other_and_who_is_off_the_screen_shows_none()
        {
            AbilityDefinition hook = Content.Abilities.Get("rolf.on_the_hook");
            foreach (IEffect effect in hook.Effects.Where(e => e is WoundEffect))
                effect.Apply(new EffectContext(_session.World, _session.Team2[0], 1, Hob.Position, Hob, isBlow: true));
            Assume.That(Hob.Wound.IsOpen, Is.True);
            Show(Hob.Position);
            Assert.That(_view.Count, Is.EqualTo(2));
            Rect one = _view.At(0).worldBound, two = _view.At(1).worldBound;
            Assert.That(two.xMin - one.xMax, Is.EqualTo(MarksView.Gap).Within(0.6f));
            Assert.That((one.xMin + two.xMax) * 0.5f, Is.EqualTo(BarOfHob().center.x).Within(1.5f));
            Assert.That(_view.At(Enumerable.Range(0, 2).Single(i => _view.At(i).Kind == MarkKind.Wound)).Line, Is.GreaterThan(0));

            Show(Hob.Position + new Vec2(60f, 0f));
            Assert.That(_view.Count, Is.Zero);
            Assert.That(_view.At(0).resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
        }
    }
}
