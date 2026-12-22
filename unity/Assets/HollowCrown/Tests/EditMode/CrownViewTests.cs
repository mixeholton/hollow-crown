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
        private Material _gold = null!;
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
            _gold = GreyboxMaterials.CreateDefault().Objective!;
            _view = new CrownView(_root.transform, _gold);
        }

        [TearDown]
        public void Free()
        {
            _view.Dispose();
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void It_lies_where_the_news_says_as_big_as_its_click_spot()
        {
            _view.Apply(_news, _scene);
            Assert.That(_view.Shown, Is.False, "not there yet");
            _news.SetCrown(CrownStatus.OnGround, new Vec2(80, 55), TeamId.Neutral, UnitId.None);
            _view.Apply(_news, _scene);
            Assert.That(_view.Shown, Is.True);
            Assert.That(_view.Crown.transform.localPosition, Is.EqualTo(new Vector3(80, CrownView.Lift, 55)));
            Assert.That(_view.Crown.transform.localScale, Is.EqualTo(Vector3.one));
            Bounds bounds = _view.Crown.GetComponent<MeshRenderer>().bounds;
            Assert.That(bounds.extents.x, Is.EqualTo(PlayerControls.CrownPickRadius).Within(0.02f));
            Assert.That(_view.Crown.GetComponent<MeshRenderer>().sharedMaterial, Is.SameAs(_gold));
            Assert.That(_view.Crown.GetComponent<Collider>() == null, Is.True);
        }

        [Test]
        public void Worn_it_is_over_the_head_as_drawn_and_goes_with_the_wearer_out_of_sight()
        {
            _news.SetCrown(CrownStatus.Carried, new Vec2(1, 1), TeamId.Team1, _me.Id);
            _view.Apply(_news, _scene);
            Assert.That(_view.Shown, Is.True);
            Vector3 head = MapSpace.ToWorld(_scene[_scene.Find(_me.Id)].Position, UnitViews.ClaimantHeight + CrownView.Lift);
            Assert.That(Vector3.Distance(_view.Crown.transform.localPosition, head), Is.LessThan(1e-4f), "as drawn, not as the news has it");
            Assert.That(_view.Crown.transform.localScale.x, Is.EqualTo(CrownView.WornSize));
            _news.SetCrown(CrownStatus.Carried, new Vec2(1, 1), TeamId.Team2, new UnitId(900, 1));
            _view.Apply(_news, _scene);
            Assert.That(_view.Shown, Is.False, "the wearer is not drawn");
            _news.SetCrown(CrownStatus.OnGround, new Vec2(3, 4), TeamId.Neutral, UnitId.None);
            _view.Apply(_news, _scene);
            Assert.That((_view.Shown, _view.Crown.transform.localScale.x), Is.EqualTo((true, 1f)), "fallen: big again");
        }
    }
}
