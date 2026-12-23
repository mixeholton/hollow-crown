using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>Bulwarks and Thrones as drawn (M7): all of them, in their side's colour, standing until known to have fallen.</summary>
    public class StructuresViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private GreyboxMaterials _materials = null!;
        private GameObject _root = null!;
        private WireContent _wire = null!;
        private MatchSession _session = null!;
        private ClientMatchView _known = null!;
        private StructuresView _view = null!;

        [SetUp]
        public void Build()
        {
            _materials = GreyboxMaterials.CreateDefault();
            _root = new GameObject("Structures");
            _wire = new WireContent(Content);
            _session = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
            _known = new ClientMatchView(Content, _wire, TeamId.Team1);
            _view = new StructuresView(_root.transform, _materials, new UnitLooks(Content, _wire));
        }

        [TearDown]
        public void Free()
        {
            _view.Dispose();
            Object.DestroyImmediate(_root);
            foreach (Material? m in _materials.All)
                if (m != null) Object.DestroyImmediate(m);
        }

        private Snapshot Step()
        {
            _session.Match.Step();
            var snapshot = new Snapshot();
            snapshot.Capture(_session.World, TeamId.Team1, _wire);
            _known.Update(snapshot);
            return snapshot;
        }

        /// <summary>The first enemy Bulwark that can be hurt, far out of Team 1's sight, and its place in the view.</summary>
        private (Unit Unit, int Index) Outer()
        {
            for (int i = 0; i < _known.StructureCount; i++)
            {
                UnitView s = _known.Structure(i);
                if (s.Team != TeamId.Team2 || Content.Structures.Get(_wire.Archetype(s.Archetype)).Radius > 2f) continue;
                if (!_session.World.Units.TryGet(s.Id, out Unit? u) || u!.Archetype != "bulwark.tier1") continue;
                return (u, i);
            }
            throw new InvalidOperationException("no outer Bulwark");
        }

        [Test]
        public void Each_stands_where_the_map_puts_it_from_the_first_frame_seen_or_not()
        {
            _view.Apply(_known, 0);
            Assert.That(_view.Pieces, Has.Count.EqualTo(Content.Map.Structures.Count));
            for (int i = 0; i < _view.Pieces.Count; i++)
            {
                StructuresView.Piece piece = _view.Pieces[i];
                Assert.That(piece.Id, Is.EqualTo(_known.Structure(i).Id));
                Assert.That((piece.Standing.activeSelf, piece.Ruin.activeSelf), Is.EqualTo((true, false)));
                Assert.That(Vector3.Distance(piece.Standing.transform.position, MapSpace.ToWorld(_known.Structure(i).Position)), Is.LessThan(1e-3f));
                Assert.That(piece.Body.sharedMaterial.shader.name, Is.EqualTo("HollowCrown/Palace"));
            }
            Assert.That(_view.Pieces.Select(p => p.Standing.GetComponent<MeshFilter>().sharedMesh).Distinct().Count(), Is.EqualTo(10), "four tiers and a Throne a side share their meshes");
        }

        [Test]
        public void What_is_painted_fits_the_sims_radius_and_the_height_the_bars_reckon_with()
        {
            for (int tier = 1; tier <= 4; tier++) Fits(m => StructureShapes.Bulwark(m, tier, Color.blue), Content.Structures.Get($"bulwark.tier{tier}").Radius, MapGreybox.BulwarkHeight);
            float throne = Content.Structures.Get("throne").Radius;
            Fits(m => StructureShapes.Throne(m, Color.blue), throne, MapGreybox.ThroneHeight);
            Fits(m => StructureShapes.Ruin(m, 1.2f, Color.blue), 1.2f + 0.4f, StructureShapes.RuinHeight);
            Fits(m => StructureShapes.Ruin(m, throne, Color.blue), throne + 0.4f, StructureShapes.RuinHeight);
        }

        private static void Fits(Action<PaintedMesh> paint, float radius, float height)
        {
            var mesh = new PaintedMesh(_ => 0f);
            paint(mesh);
            Assert.That(mesh.TriangleCount, Is.InRange(100, 5000), "docs/THEME.md's budget for a Bulwark");
            Mesh made = mesh.ToMesh("one");
            Assert.That(made.vertices.Max(v => v.y), Is.LessThanOrEqualTo(height + 0.01f));
            Assert.That(made.vertices.Max(v => new Vector2(v.x, v.z).magnitude), Is.LessThanOrEqualTo(radius + 0.1f));
            Object.DestroyImmediate(made);
        }

        [Test]
        public void One_that_falls_in_the_fog_goes_down_and_leaves_a_ruin()
        {
            Step();
            _view.Apply(_known, 10.0);
            (Unit bulwark, int index) = Outer();
            _session.World.Combat.Deal(null, bulwark, DamageType.True, 100_000);
            Snapshot snapshot = Step();
            for (int i = 0; i < snapshot.Count; i++) Assert.That(snapshot[i].Id, Is.Not.EqualTo(bulwark.Id), "out of sight: only the news tells");
            StructuresView.Piece piece = _view.Pieces[index];

            _view.Apply(_known, 11.0);
            Assert.That((piece.Standing.activeSelf, piece.Ruin.activeSelf), Is.EqualTo((true, false)), "it begins to fall");
            float before = piece.Standing.transform.position.y;
            _view.Apply(_known, 11.0 + StructuresView.FallSeconds * 0.6);
            Assert.That(piece.Standing.transform.position.y, Is.LessThan(before - 1f), "on its way down");
            Assert.That((piece.Standing.activeSelf, piece.Ruin.activeSelf), Is.EqualTo((true, true)));
            _view.Apply(_known, 11.0 + StructuresView.FallSeconds);
            Assert.That((piece.Standing.activeSelf, piece.Ruin.activeSelf), Is.EqualTo((false, true)));
            Assert.That(_view.Pieces.Where(p => p != piece).All(p => p.Standing.activeSelf && !p.Ruin.activeSelf), Is.True, "and no other");

            using var late = new StructuresView(_root.transform, _materials, new UnitLooks(Content, _wire));
            late.Apply(_known, 0);
            Assert.That((late.Pieces[index].Standing.activeSelf, late.Pieces[index].Ruin.activeSelf), Is.EqualTo((false, true)), "whoever joins later finds the ruin");
        }

        [Test]
        public void Another_match_is_begun_afresh()
        {
            (Unit bulwark, int index) = Outer();
            _session.World.Combat.Deal(null, bulwark, DamageType.True, 100_000);
            Step();
            _view.Apply(_known, 1.0);
            Assert.That(_view.Pieces[index].Ruin.activeSelf, Is.True);
            GameObject was = _view.Pieces[index].Ruin;
            _view.Apply(new ClientMatchView(Content, _wire, TeamId.Team1), 2.0);
            Assert.That(was == null, Is.True);
            Assert.That((_view.Pieces.Count, _view.Pieces[index].Standing.activeSelf), Is.EqualTo((Content.Map.Structures.Count, true)));
        }

        [Test]
        public void A_player_sees_the_own_side_in_blue_on_either_team()
        {
            using var across = new StructuresView(_root.transform, _materials.SeenBy(TeamId.Team2), new UnitLooks(Content, _wire));
            _view.Apply(_known, 0);
            across.Apply(_known, 0);
            Color32 blue = _materials.SideColour(TeamId.Team1);
            for (int i = 0; i < _known.StructureCount; i++)
            {
                Assert.That(Has(_view.Pieces[i]), Is.EqualTo(_known.Structure(i).Team == TeamId.Team1));
                Assert.That(Has(across.Pieces[i]), Is.EqualTo(_known.Structure(i).Team == TeamId.Team2));
            }
            bool Has(StructuresView.Piece piece) =>
                piece.Standing.GetComponent<MeshFilter>().sharedMesh.colors32.Any(c => c.r == blue.r && c.g == blue.g && c.b == blue.b);
        }

        [Test]
        public void Drawing_them_allocates_nothing_and_disposing_frees_the_meshes()
        {
            _view.Apply(_known, 0);
            double now = 0;
            void Frames()
            {
                for (int i = 0; i < 100; i++) _view.Apply(_known, now += 0.016);
            }
            Frames();
            Assert.That(Frames, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(Is.Not));
            Mesh[] meshes = _root.GetComponentsInChildren<MeshFilter>(true).Select(f => f.sharedMesh).ToArray();
            _view.Dispose();
            Assert.That(meshes.All(m => m == null), Is.True);
            Assert.That(_root.transform.childCount, Is.EqualTo(0));
            Assert.Throws<ArgumentNullException>(() => _view.Apply(null!, 0));
            Assert.Throws<ArgumentNullException>(() => _ = new StructuresView(null!, _materials, new UnitLooks(Content, _wire)));
        }
    }
}
