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
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>Isolde's threads run from one to the other over the ground, and the lines between Emeric's rods lie where the lightning strikes. Which lines there are is tested with the client.</summary>
    public class ArcsViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private GreyboxMaterials _materials = null!;
        private GameObject _root = null!;
        private MatchSession _session = null!;
        private WireContent _wire = null!;
        private UnitScene _units = null!;
        private CastScene _casts = null!;
        private ArcScene _arcs = null!;
        private readonly MarksScene _marks = new MarksScene();
        private ArcsView _view = null!;

        [SetUp]
        public void Build() => Build("claimant.emeric");

        private void Build(string mine)
        {
            if (_root != null) Free();
            _materials = GreyboxMaterials.CreateDefault();
            _root = new GameObject("Root");
            _wire = new WireContent(Content);
            MatchConfig config = MatchConfig.Standard(3, 3);
            config.Team1 = new[] { mine, "claimant.grael", "claimant.sorrel" };
            _session = MatchFactory.Create(Content, config);
            _units = new UnitScene(new UnitLooks(Content, _wire));
            _casts = new CastScene(new EffectLooks(Content, _wire));
            _arcs = new ArcScene(Content, _wire);
            _view = new ArcsView(_root.transform, _materials);
        }

        [TearDown]
        public void Free()
        {
            _view.Dispose();
            Object.DestroyImmediate(_root);
            _root = null!;
            foreach (Material? m in _materials.All)
                if (m != null) Object.DestroyImmediate(m);
        }

        private Unit Me => _session.Team1[0];

        private void Rod(Vec2 at)
        {
            AbilityDefinition rod = Content.Abilities.Get("emeric.rod");
            foreach (IEffect effect in rod.Effects) effect.Apply(new EffectContext(_session.World, Me, 1, at, null));
        }

        private void Show()
        {
            for (int t = 0; t < 4; t++) _session.Match.Step();
            var history = new SnapshotHistory();
            history.Capture(_session.World, TeamId.Team1, _wire);
            var now = new SnapshotInterpolator();
            Assert.That(now.Update(history, (uint)_session.World.Tick, _session.World.Tick), Is.True);
            _units.Update(now);
            _marks.Update(history.TryGet((uint)_session.World.Tick, out Snapshot newest) ? newest : null, _session.World.Tick);
            _arcs.Update(_units, _casts, _marks);
            _view.Apply(_arcs);
        }

        private static void Near(Vec2 actual, Vec2 expected) => Assert.That(Vec2.Distance(actual, expected), Is.LessThan(0.03f), $"{actual}, not {expected}");

        private static Vec2 Corner(AimView.Shape shape, float x, float z) => MapSpace.ToSim(shape.Object.transform.TransformPoint(x, 0f, z));

        [Test]
        public void A_line_runs_from_him_to_the_rod_as_wide_as_it_strikes_and_faint_while_it_waits()
        {
            Show();
            Assert.That(_view.Lines.Count(l => l.Shown), Is.Zero);
            Vec2 at = Me.Position, rod = at + new Vec2(4f, 0f);
            Rod(rod);
            Show();
            AimView.Shape line = _view.Lines.Single(l => l.Shown);
            Near(Corner(line, -1f, 0f), at);
            Near(Corner(line, 1f, 0f), rod);
            Assert.That(Vec2.Distance(Corner(line, 0f, -1f), Corner(line, 0f, 1f)), Is.EqualTo(_arcs[0].Width).Within(0.03f));
            Color colour = line.Material.GetColor("_BaseColor"), side = _materials.SideColour(TeamId.Team1);
            Assert.That(colour.a, Is.EqualTo(ArcsView.WaitingAlpha).Within(1e-3f));
            Assert.That(new Vector3(colour.r - side.r, colour.g - side.g, colour.b - side.b).magnitude, Is.LessThan(1e-3f));
            Assert.That(line.Object.transform.position.y, Is.LessThan(AimView.Lift), "under what the player aims");
            Assert.That(() =>
            {
                for (int f = 0; f < 20; f++) _view.Apply(_arcs);
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void A_thread_hangs_between_two_who_are_tied()
        {
            Unit[] all = { _session.Team2[0], _session.Team2[1], _session.Team2[2] };
            for (int i = 0; i < 3; i++) all[i].Position = Me.Position + new Vec2(3f + 2f * i, 0f);
            for (int t = 0; t < 4; t++) _session.Match.Step();
            foreach (IEffect effect in Content.Abilities.Get("isolde.thread").Effects) effect.Apply(new EffectContext(_session.World, Me, 1, all[0].Position, all[0]));
            Show();
            AimView.Shape thread = _view.Threads.Single(l => l.Shown);
            float[] ends = { Corner(thread, -1f, 0f).X - all[0].Position.X, Corner(thread, 1f, 0f).X - all[0].Position.X };
            Unit other = all.Skip(1).Single(u => u.Thread.IsTied); // they have pushed each other about a little since
            Assert.That(ends.OrderBy(x => Mathf.Abs(x)), Is.EqualTo(new[] { 0f, other.Position.X - all[0].Position.X }).Within(0.05f));
            Assert.That(thread.Object.transform.position.y, Is.EqualTo(ArcsView.ThreadLift).Within(0.01f));
            Assert.That((_view.Lines.Count(l => l.Shown), thread.Material.GetColor("_BaseColor").a), Is.EqualTo((0, 1f)));
        }

        /// <summary>The Sawyers' saw: its blade from hand to hand at the height of a waist, and how wide it cuts on the ground.</summary>
        [Test]
        public void The_saw_hangs_between_its_two_and_its_cut_lies_under_it()
        {
            Build("claimant.odo");
            Unit fen = Me.BodyAt(1)!;
            fen.Position = Me.Position + new Vec2(4f, 0f);
            Show();
            AimView.Shape blade = _view.Threads.Single(l => l.Shown), cut = _view.Lines.Single(l => l.Shown);
            Vec2 way = (fen.Position - Me.Position).Normalized;
            Near(Corner(blade, -1f, 0f), Me.Position + way * ArcsView.Hands);
            Near(Corner(blade, 1f, 0f), fen.Position - way * ArcsView.Hands);
            Near(Corner(cut, -1f, 0f), Me.Position);
            Near(Corner(cut, 1f, 0f), fen.Position);
            Assert.That(Vec2.Distance(Corner(cut, 0f, -1f), Corner(cut, 0f, 1f)), Is.EqualTo(1.4f).Within(0.03f));
            Assert.That((blade.Object.transform.position.y > 0.9f, cut.Object.transform.position.y < AimView.Lift), Is.EqualTo((true, true)));
            Assert.That((blade.Material.GetColor("_BaseColor").a, cut.Material.GetColor("_BaseColor").a), Is.EqualTo((1f, ArcsView.WaitingAlpha)));
            Assert.That(() => _view.Apply(_arcs), Is.Not.AllocatingGCMemory());
            fen.Position = Me.Position + way * BodySystem.Beside;
            Show();
            Assert.That(_view.Threads.Count(l => l.Shown), Is.Zero, "side by side it is in their hands");
        }

        [Test]
        public void With_two_rods_there_are_three_and_none_when_they_are_gone()
        {
            Rod(Me.Position + new Vec2(4f, 0f));
            Rod(Me.Position + new Vec2(0f, 4f));
            Show();
            Assert.That((_arcs.Count, _view.Lines.Count(l => l.Shown)), Is.EqualTo((3, 3)));
            _arcs.Update(new UnitScene(new UnitLooks(Content, _wire)), _casts, _marks);
            _view.Apply(_arcs);
            Assert.That(_view.Lines.Count(l => l.Shown), Is.Zero);
        }
    }
}
