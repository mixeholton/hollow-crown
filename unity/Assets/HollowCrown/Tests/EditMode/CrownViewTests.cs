using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>The Crown drawn (M6): where it lies, over the one who wears it, and otherwise not at all.</summary>
    public class CrownViewTests
    {
        private GameObject _root = null!;
        private CrownView _view = null!;
        private MatchNews _news = null!;
        private UnitScene _scene = null!;
        private Unit _me = null!;

        [SetUp]
        public void Build()
        {
            GameContent content = ContentSource.Load();
            var wire = new WireContent(content);
            MatchSession session = MatchFactory.Create(content, MatchConfig.Standard(1, 3));
            session.Match.Step();
            var history = new SnapshotHistory();
            history.Capture(session.World, TeamId.Team1, wire);
            var interpolator = new SnapshotInterpolator();
            interpolator.Update(history, (uint)session.World.Tick, session.World.Tick);
            _scene = new UnitScene(new UnitLooks(content, wire));
            _scene.Update(interpolator);
            _me = session.Team1[0];
            _news = new ClientMatchView(content, wire, TeamId.Team1).News;
            _root = new GameObject("Root");
            _view = new CrownView(_root.transform);
        }

        [TearDown]
        public void Free()
        {
            _view.Dispose();
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void It_hovers_where_the_news_says_over_a_ring_as_big_as_its_click_spot()
        {
            _view.Apply(_news, _scene, 0);
            Assert.That((_view.Shown, _view.Spot.activeSelf), Is.EqualTo((false, false)), "not there yet");
            _news.SetCrown(CrownStatus.OnGround, new Vec2(80, 55), TeamId.Neutral, UnitId.None);
            _view.Apply(_news, _scene, 0);
            Assert.That((_view.Shown, _view.Spot.activeSelf), Is.EqualTo((true, true)));
            Assert.That(Vector3.Distance(_view.Crown.transform.localPosition, new Vector3(80, CrownView.LyingLift, 55)), Is.LessThan(1e-4f));
            Assert.That(_view.Spot.transform.localPosition, Is.EqualTo(new Vector3(80, 0, 55)));
            Assert.That(_view.Crown.transform.localScale.x, Is.EqualTo(CrownView.LyingSize));
            float widest = 0f;
            foreach (Vector3 v in _view.Spot.GetComponent<MeshFilter>().sharedMesh.vertices) widest = Mathf.Max(widest, new Vector2(v.x, v.z).magnitude);
            Assert.That(widest, Is.EqualTo(PlayerControls.CrownPickRadius).Within(0.02f));
            Assert.That(_view.Crown.GetComponent<Collider>() == null, Is.True);
        }

        [Test]
        public void It_turns_and_sways_without_ever_touching_the_ground_or_leaving_its_place()
        {
            _news.SetCrown(CrownStatus.OnGround, new Vec2(80, 55), TeamId.Neutral, UnitId.None);
            _view.Apply(_news, _scene, 0);
            Quaternion before = _view.Crown.transform.localRotation;
            _view.Apply(_news, _scene, 1);
            Assert.That(Quaternion.Angle(before, _view.Crown.transform.localRotation), Is.GreaterThan(CrownView.DegreesPerSecond * 0.5f));
            float low = float.MaxValue, high = 0f;
            for (int i = 0; i < 200; i++)
            {
                _view.Apply(_news, _scene, 50000 + i * 0.05);
                Vector3 at = _view.Crown.transform.localPosition;
                low = Mathf.Min(low, at.y);
                high = Mathf.Max(high, at.y);
                Assert.That((at.x, at.z), Is.EqualTo((80f, 55f)));
            }
            Assert.That(high - low, Is.InRange(0.1f, 0.3f), "it rises and sinks");
            Assert.That(low, Is.GreaterThan(0.4f));
        }

        [Test]
        public void Worn_it_is_over_the_head_as_drawn_and_goes_with_the_wearer_out_of_sight()
        {
            _news.SetCrown(CrownStatus.Carried, new Vec2(1, 1), TeamId.Team1, _me.Id);
            _view.Apply(_news, _scene, 0);
            Assert.That((_view.Shown, _view.Spot.activeSelf), Is.EqualTo((true, false)));
            Vector3 head = MapSpace.ToWorld(_scene[_scene.Find(_me.Id)].Position, UnitViews.ClaimantHeight * _scene.Looks[_scene[_scene.Find(_me.Id)].Archetype].Size + CrownView.WornLift);
            Assert.That(Vector3.Distance(_view.Crown.transform.localPosition, head), Is.LessThan(1e-4f), "as drawn, not as the news has it");
            Assert.That(_view.Crown.transform.localScale.x, Is.EqualTo(CrownView.WornSize));
            _news.SetCrown(CrownStatus.Carried, new Vec2(1, 1), TeamId.Team2, new UnitId(900, 1));
            _view.Apply(_news, _scene, 0);
            Assert.That(_view.Shown, Is.False, "the wearer is not drawn");
            _news.SetCrown(CrownStatus.OnGround, new Vec2(3, 4), TeamId.Neutral, UnitId.None);
            _view.Apply(_news, _scene, 0);
            Assert.That((_view.Shown, _view.Crown.transform.localScale.x), Is.EqualTo((true, CrownView.LyingSize)), "fallen: big again");
        }
    }
}
