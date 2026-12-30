using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>A pointer on any part of a body, through the player's own camera, means that body; and it is marked.</summary>
    public class MeantViewTests
    {
        private GameObject _root = null!;
        private GreyboxMaterials _materials = null!;
        private UnitScene _scene = null!;
        private PlayerControls _controls = null!;
        private Unit _me = null!, _foe = null!, _levy = null!;

        [SetUp]
        public void Build() => Build(null);

        private void Build(string? mine)
        {
            GameContent content = ContentSource.Load();
            var wire = new WireContent(content);
            MatchConfig config = MatchConfig.Standard(1, 3);
            if (mine != null) config.Team1 = new[] { mine };
            MatchSession session = MatchFactory.Create(content, config);
            (_me, _foe) = (session.Team1[0], session.Team2[0]);
            _me.Position = new Vec2(108f, 64f);
            _foe.Position = new Vec2(112f, 66f);
            if (mine != null) _me.BodyAt(1)!.Position = new Vec2(105f, 62f);
            _levy = session.World.Units.Spawn(TeamId.Team2, new Vec2(105f, 67f), content.Levies.Get("levy.footman").Radius);
            _levy.Archetype = "levy.footman";
            _levy.Stats.SetBase(StatId.MaxHealth, 100f);
            _levy.RestoreFullHealth();
            for (int t = 0; t < 6; t++) session.Match.Step();
            var history = new SnapshotHistory();
            history.Capture(session.World, TeamId.Team1, wire);
            var interpolator = new SnapshotInterpolator();
            interpolator.Update(history, (uint)session.World.Tick, session.World.Tick);
            _scene = new UnitScene(new UnitLooks(content, wire));
            _scene.Update(interpolator);
            if (_root != null) Object.DestroyImmediate(_root);
            _root = new GameObject("Root");
            _controls = new PlayerControls(new ClaimantKits(content, wire), _me.Id, TeamId.Team1);
            _controls.Frame(_scene, true, new Vec2(110f, 64f));
            _materials = GreyboxMaterials.CreateDefault();
        }

        [TearDown]
        public void Free() => Object.DestroyImmediate(_root);

        [Test]
        public void Feet_waist_and_head_of_whatever_is_drawn_are_the_unit_itself()
        {
            Camera camera = _root.AddComponent<Camera>();
            camera.pixelRect = new Rect(0, 0, 1920, 1080);
            var seen = new List<UnitKind>();
            int missedOnTheGround = 0;
            for (int i = 0; i < _scene.Count; i++)
            {
                SceneUnit u = _scene[i];
                foreach (Vec2 looksAt in new[] { u.Position, u.Position + new Vec2(7f, -4f), u.Position + new Vec2(-7f, 4f) })
                    foreach (float up in new[] { 0f, 0.5f, 0.95f })
                    {
                        PlayerCamera.Look(camera, looksAt);
                        Vector3 screen = camera.WorldToScreenPoint(MapSpace.ToWorld(u.Position, up * u.Height));
                        Assert.That(GroundPick.TryPick(camera, screen, out Vec2 ground, out Vec2 lean), Is.True);
                        TargetFilter side = u.Team == TeamId.Team1 ? TargetFilter.Ally : TargetFilter.Enemy;
                        int meant = Pointing.At(_scene, ground, lean, TeamId.Team1, side, UnitId.None);
                        Assert.That(meant, Is.EqualTo(i), $"{_scene.Looks[u.Archetype].Id} at {up} of its height, looked at from {looksAt}");
                        if (Vec2.Distance(ground, u.Position) > u.Radius + 0.3f) missedOnTheGround++;
                    }
                if (!seen.Contains(u.Kind)) seen.Add(u.Kind);
            }
            Assert.That(seen, Is.EquivalentTo(new[] { UnitKind.Claimant, UnitKind.Levy, UnitKind.Structure, UnitKind.Monster }), "the knights are the monsters");
            Assert.That(missedOnTheGround, Is.GreaterThan(_scene.Count), "as before, by the ground alone, these would have been clicks beside them");
        }

        [Test]
        public void Bodies_are_as_high_as_they_are_painted()
        {
            for (int a = 1; a < _scene.Looks.Count; a++)
            {
                UnitLook look = _scene.Looks[a];
                float drawn = look.Kind != UnitKind.Structure ? BodyShapes.Height(look.Id) * look.Size : look.Id == "throne" ? MapGreybox.ThroneHeight : MapGreybox.BulwarkHeight;
                Assert.That(look.Height, Is.EqualTo(drawn), look.Id);
            }
        }

        /// <summary>Which of the Sawyers the clicks are for is seen on the ground.</summary>
        [Test]
        public void A_pale_ring_lies_round_the_bodies_that_are_led()
        {
            using (var view = new MeantView(_root.transform, _materials))
            {
                view.Apply(_scene, -1, _controls);
                Assert.That((view.Led(0).Shown, view.Led(1).Shown), Is.EqualTo((false, false)), "nobody else has any");
            }
            Build("claimant.odo");
            using (var view = new MeantView(_root.transform, _materials))
            {
                view.Apply(_scene, -1, _controls);
                Assert.That((view.Led(0).Shown, view.Led(1).Shown, view.Led(2).Shown, view.Ring.Shown), Is.EqualTo((true, true, false, false)));
                _controls.LeadOther();
                view.Apply(_scene, -1, _controls);
                Assert.That((view.Led(0).Shown, view.Led(1).Shown), Is.EqualTo((false, true)));
                SceneUnit fen = _scene[_scene.Find(_me.BodyAt(1)!.Id)];
                Assert.That(view.Led(1).Object.transform.localPosition, Is.EqualTo(MapSpace.ToWorld(fen.Position, MeantView.Lift)));
                _controls.LeadOther();
                view.Apply(_scene, -1, _controls);
                Assert.That((view.Led(0).Shown, view.Led(1).Shown), Is.EqualTo((true, false)));
                view.Apply(_scene, -1);
                Assert.That((view.Led(0).Shown, view.Led(1).Shown), Is.EqualTo((false, false)), "a film has no leader");
            }
        }

        [Test]
        public void The_one_meant_has_a_ring_and_is_lighter_and_nobody_else()
        {
            using (var view = new MeantView(_root.transform, _materials))
            using (var units = new UnitViews(_root.transform, _materials))
            {
                view.Apply(_scene, -1);
                Assert.That(view.Ring.Shown, Is.False);
                int foe = _scene.Find(_foe.Id);
                view.Apply(_scene, foe);
                Assert.That(view.Ring.Shown, Is.True);
                Assert.That(view.Ring.Object.transform.localPosition, Is.EqualTo(MapSpace.ToWorld(_scene[foe].Position, MeantView.Lift)));
                Assert.That(view.Ring.Object.transform.localScale.x, Is.EqualTo(_foe.Radius + MeantView.Room).Within(1e-4f));

                units.Apply(_scene, 1d, null, _levy.Id);
                Assert.That((Lit(_levy), Lit(_foe), Lit(_me)), Is.EqualTo((true, false, false)));
                units.Apply(_scene, 1.1d, null, _foe.Id);
                Assert.That((Lit(_levy), Lit(_foe), Lit(_me)), Is.EqualTo((false, true, false)));
                units.Apply(_scene, 1.2d);
                Assert.That((Lit(_levy), Lit(_foe), Lit(_me)), Is.EqualTo((false, false, false)));
                view.Apply(_scene, -1);
                Assert.That(view.Ring.Shown, Is.False);

                bool Lit(Unit unit) => units.TryGet(unit.Id, out UnitObject body) && body.Flashing;
            }
        }
    }
}
