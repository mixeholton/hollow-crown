using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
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
    /// <summary>Warnings and bursts on the ground (M7): one for each cast, where it lands, as large as it hits, in its side's colour.</summary>
    public class CastGroundViewTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private GreyboxMaterials _materials = null!;
        private GameObject _root = null!;
        private CastGroundView _view = null!;
        private World _world = null!;
        private Match _match = null!;
        private SnapshotHistory _history = null!;
        private WireContent _wire = null!;
        private CastScene _scene = null!;
        private UnitScene _units = null!;
        private EffectLooks _looks = null!;
        private readonly SnapshotInterpolator _interpolator = new SnapshotInterpolator();

        [SetUp]
        public void Build()
        {
            _materials = GreyboxMaterials.CreateDefault();
            _root = new GameObject("Root");
            _wire = new WireContent(Content);
            _looks = new EffectLooks(Content, _wire);
            _view = new CastGroundView(_root.transform, _materials.SeenBy(TeamId.Team2), _looks);
            _world = new World(16, seed: 1);
            _match = new Match(_world, new ISimSystem[] { new CommandSystem(), new CastingSystem() });
            _history = new SnapshotHistory();
            _scene = new CastScene(_looks);
            _units = new UnitScene(new UnitLooks(Content, _wire));
        }

        [TearDown]
        public void Free()
        {
            _view.Dispose();
            Object.DestroyImmediate(_root);
            foreach (Material? m in _materials.All)
                if (m != null) Object.DestroyImmediate(m);
        }

        private Unit Spawn(string id, TeamId team, Vec2 at)
        {
            Unit u = ClaimantSetup.Spawn(_world, Content.Claimants.Get(id), team, at);
            for (int slot = 0; slot < 4; slot++) u.Abilities.Learn(slot);
            u.Stats.SetBase(StatId.MaxResource, 5000);
            u.RestoreFullResource();
            return u;
        }

        private void Play(int ticks, double behind = 0)
        {
            for (int t = 0; t < ticks; t++)
            {
                _match.Step();
                _history.Capture(_world, TeamId.Team2, _wire);
            }
            Assert.That(_interpolator.Update(_history, (uint)_world.Tick, _world.Tick - behind), Is.True);
            _units.Update(_interpolator);
            _history.TryGet((uint)_world.Tick, out Snapshot newest);
            _scene.Update(_interpolator, _units, newest);
            _view.Apply(_scene);
        }

        [Test]
        public void A_warning_is_as_wide_as_it_hits_fills_up_and_bursts_in_the_abilitys_colour()
        {
            Unit quill = Spawn("claimant.quill", TeamId.Team1, new Vec2(20f, 20f));
            _world.Commands.Enqueue(Command.Cast(quill.Id, 3, new Vec2(23f, 22f), UnitId.None));
            Play(10); // nine of its eighteen ticks
            Assert.That((_view.Count, _view.Made), Is.EqualTo((1, 1)));
            CastGroundView.Spot spot = _view.SpotAt(0);
            Transform t = spot.Object.transform;
            Assert.That(Vec2.Distance(MapSpace.ToSim(t.position), new Vec2(23f, 22f)), Is.LessThan(0.02f));
            Assert.That(Vec2.Distance(MapSpace.ToSim(t.TransformPoint(1f, 0f, 0f)), new Vec2(26.5f, 22f)), Is.LessThan(0.02f), "3.5 m");
            Assert.That(spot.Material.GetFloat("_Radius"), Is.EqualTo(3.5f).Within(1e-4f));
            Assert.That((spot.Material.GetFloat("_Windup"), spot.Material.GetFloat("_Burst")), Is.EqualTo((0.5f, -1f)));
            Assert.That(spot.Material.GetColor("_BaseColor"), Is.EqualTo(_materials.Team2!.color), "the other side is red, whichever team it is");
            Assert.That(spot.Material.GetColor("_Inside"), Is.EqualTo(FieldView.Rgb(0xFFB454)));

            Play(12); // three after it fell
            Assert.That(spot.Material.GetFloat("_Windup"), Is.EqualTo(1f));
            Assert.That(spot.Material.GetFloat("_Burst"), Is.EqualTo(0.1f / CastScene.BurstSeconds).Within(0.01f));
            Play(12);
            Assert.That((_view.Count, spot.Shown, _view.Made), Is.EqualTo((0, false, 1)));
        }

        [Test]
        public void One_on_a_body_is_round_its_feet_and_wide_enough_to_be_seen()
        {
            Unit kesh = Spawn("claimant.grael", TeamId.Team2, new Vec2(20f, 20f));
            _world.Commands.Enqueue(Command.Cast(kesh.Id, 3, kesh.Position, kesh.Id));
            Play(2);
            Assert.That(_view.Count, Is.EqualTo(1));
            Assert.That(_scene[0].OnBody, Is.True);
            CastGroundView.Spot spot = _view.SpotAt(0);
            Assert.That(Vec2.Distance(MapSpace.ToSim(spot.Object.transform.position), kesh.Position), Is.LessThan(0.02f));
            Assert.That(spot.Object.transform.localScale.x, Is.EqualTo(kesh.Radius + CastGroundView.BodyMargin).Within(0.02f));
            Assert.That(spot.Material.GetColor("_BaseColor"), Is.EqualTo(_materials.Team1!.color), "the own side is blue");
        }

        [Test]
        public void The_shader_works_the_aim_lies_over_it_and_drawing_allocates_nothing()
        {
            Unit quill = Spawn("claimant.quill", TeamId.Team1, new Vec2(20f, 20f));
            Unit grael = Spawn("claimant.grael", TeamId.Team2, new Vec2(24f, 20f));
            _world.Commands.Enqueue(Command.Cast(quill.Id, 3, new Vec2(23f, 22f), UnitId.None));
            _world.Commands.Enqueue(Command.Cast(grael.Id, 3, grael.Position, grael.Id));
            Play(3);
            Assert.That(_view.Count, Is.EqualTo(2));
            Material material = _view.SpotAt(0).Material;
            Assert.That((material.shader.name, material.shader.isSupported), Is.EqualTo(("HollowCrown/Cast", true)));
            Assert.That(material.renderQueue, Is.LessThan(Resources.Load<Material>(AimView.MaterialName).renderQueue));
            Assert.That(material.renderQueue, Is.GreaterThan(Resources.Load<Material>(FieldView.AreaMaterial).renderQueue), "over what lies there");
            foreach (Renderer r in _view.Root.GetComponentsInChildren<Renderer>(true)) Assert.That(r.shadowCastingMode, Is.EqualTo(UnityEngine.Rendering.ShadowCastingMode.Off));
            void Frames()
            {
                for (int i = 0; i < 100; i++) _view.Apply(_scene);
            }
            Frames();
            Assert.That(Frames, UnityEngine.TestTools.Constraints.ConstraintExtensions.AllocatingGCMemory(Is.Not));
            Assert.Throws<ArgumentNullException>(() => _view.Apply(null!));
            Assert.Throws<ArgumentNullException>(() => _ = new CastGroundView(null, null!, _looks));
            Assert.Throws<ArgumentNullException>(() => _ = new CastGroundView(null, _materials, null!));
        }
    }
}
