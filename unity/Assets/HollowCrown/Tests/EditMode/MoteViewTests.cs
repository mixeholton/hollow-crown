using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>What flies about (the second playtest: "juice"): one square for each mote, where the scene has it, all in one draw.</summary>
    public class MoteViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();
        private static readonly Vec2 Home = new Vec2(110f, 64f);

        private GameObject _root = null!;
        private MoteView _view = null!;
        private MoteScene _motes = null!;
        private World _world = null!;
        private Match _match = null!;
        private Unit _me = null!;
        private WireContent _wire = null!;
        private UnitScene _units = null!;
        private FieldScene _field = null!;
        private CastScene _casts = null!;
        private SnapshotHistory _history = null!;
        private SnapshotInterpolator _interpolator = null!;
        private HitScene _hits = null!;

        private void Build(string claimant)
        {
            _root = new GameObject("Root");
            _view = new MoteView(_root.transform);
            _wire = new WireContent(Content);
            var looks = new EffectLooks(Content, _wire);
            _motes = new MoteScene(looks);
            _units = new UnitScene(new UnitLooks(Content, _wire));
            _field = new FieldScene(looks);
            _casts = new CastScene(looks);
            _hits = new HitScene();
            _history = new SnapshotHistory();
            _interpolator = new SnapshotInterpolator();
            _world = new World(16, seed: 1);
            _match = new Match(_world, new ISimSystem[] { new CommandSystem(), new CastingSystem(), new AreaSystem() });
            _me = ClaimantSetup.Spawn(_world, Content.Claimants.Get(claimant), TeamId.Team1, Home);
            for (int slot = 0; slot < 4; slot++) _me.Abilities.Learn(slot);
            _me.Stats.SetBase(StatId.MaxResource, 5000);
            _me.RestoreFullResource();
            Play(3);
        }

        [TearDown]
        public void Free()
        {
            _view.Dispose();
            Object.DestroyImmediate(_root);
        }

        private void Play(int ticks)
        {
            for (int t = 0; t < ticks; t++)
            {
                _match.Step();
                _history.Capture(_world, TeamId.Team1, _wire);
                Assert.That(_interpolator.Update(_history, (uint)_world.Tick, _world.Tick), Is.True);
                _units.Update(_interpolator);
                _history.TryGet((uint)_world.Tick, out Snapshot newest);
                _field.Update(_interpolator, _units, newest);
                _casts.Update(_interpolator, _units, newest);
                _hits.Update(_interpolator, _units, newest, _me.Id);
                _motes.Update(_interpolator, _units, _field, _casts, _hits, Home);
                _view.Apply(_motes);
            }
        }

        [TestCase("claimant.vesper", MoteShape.Smoke)]
        [TestCase("claimant.sorrel", MoteShape.Spark)]
        [TestCase("claimant.quill", MoteShape.Spark)]
        public void Every_mote_is_a_square_where_the_scene_has_it(string claimant, MoteShape shape)
        {
            Build(claimant);
            Assert.That((_view.Count, _view.Mesh.GetSubMesh(0).indexCount), Is.EqualTo((0, 0)));
            _world.Commands.Enqueue(Command.Cast(_me.Id, 3, Home + new Vec2(2f, 1f), UnitId.None));
            bool seen = false;
            int most = 0;
            for (int t = 0; t < 45; t++)
            {
                Play(1);
                Assert.That(_view.Count, Is.EqualTo(_motes.Count));
                Assert.That(_view.Mesh.GetSubMesh(0).indexCount, Is.EqualTo(_motes.Count * 6));
                most = Math.Max(most, _motes.Count);
                for (int i = 0; i < _motes.Count; i++)
                {
                    SceneMote m = _motes[i];
                    seen |= m.Shape == shape;
                    Vector2 sum = Vector2.zero;
                    for (int k = 0; k < 4; k++)
                    {
                        MoteView.Corner c = _view.CornerAt(i * 4 + k);
                        sum += new Vector2(c.Square.x, c.Square.y);
                        if (c.Centre != MapSpace.ToWorld(m.Position, m.Height) || (int)c.Flight.w != (int)m.Shape || c.Flight.y != m.Climb) Assert.Fail($"corner {k} of mote {i}");
                        Assert.That((c.Colour.r << 16 | c.Colour.g << 8 | c.Colour.b), Is.EqualTo(m.Colour));
                        Assert.That(c.Square.z, Is.InRange(0.2f * m.Size, 0.9f * m.Size));
                        if (m.Size > 2f) Assert.That(c.Colour.a, Is.LessThan(180), "a wide flash does not blind");
                    }
                    Assert.That(sum, Is.EqualTo(Vector2.zero), "four different corners");
                }
            }
            Assert.That(seen, Is.True);
            Assert.That(most, Is.GreaterThan(20));
        }

        [Test]
        public void It_works_lies_over_the_ground_and_allocates_nothing()
        {
            Build("claimant.vesper");
            Assert.That((_view.Renderer.sharedMaterial.shader.name, _view.Renderer.sharedMaterial.shader.isSupported), Is.EqualTo(("HollowCrown/Mote", true)));
            Assert.That(_view.Renderer.sharedMaterial.renderQueue, Is.GreaterThan(Resources.Load<Material>(CastGroundView.MaterialName).renderQueue));
            Assert.That(_view.Renderer.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
            _world.Commands.Enqueue(Command.Cast(_me.Id, 3, Home, UnitId.None));
            Play(30);
            Assert.That(_view.Count, Is.GreaterThan(20));
            _view.Apply(_motes);
            Assert.That(() => { _view.Apply(_motes); }, Is.Not.AllocatingGCMemory());
            Assert.Throws<ArgumentNullException>(() => _view.Apply(null!));
        }
    }
}
