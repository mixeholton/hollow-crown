using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The entity views (M6 c2): a 1v1 of Medium bots played in the editor, Team 1's snapshots captured each tick, and
    /// every frame each drawn object checked against the scene it was drawn from.
    /// </summary>
    public class UnitViewsTests
    {
        private static GameContent? _content;
        private static GameContent Content => _content ??= ContentSource.Load();

        private GreyboxMaterials _materials = null!;
        private GameObject _root = null!;
        private UnitViews _views = null!;

        [SetUp]
        public void Build()
        {
            _materials = GreyboxMaterials.CreateDefault();
            _root = new GameObject("Units");
            _views = new UnitViews(_root.transform, _materials);
        }

        [TearDown]
        public void Free()
        {
            _views.Dispose();
            Object.DestroyImmediate(_root);
            foreach (Material? m in _materials.All)
                if (m != null) Object.DestroyImmediate(m);
        }

        private sealed class Match
        {
            public readonly MatchSession Session;
            public readonly BotDriver Driver;
            public readonly WireContent Wire;
            public readonly SnapshotHistory History = new SnapshotHistory();
            public readonly SnapshotInterpolator Interpolator = new SnapshotInterpolator();
            public readonly UnitScene Scene;

            public Match(MatchConfig config)
            {
                Session = MatchFactory.Create(Content, config);
                Driver = new BotDriver(Session.World, BotMatch.Utilities(Session, Content, config));
                Wire = new WireContent(Content);
                Scene = new UnitScene(new UnitLooks(Content, Wire));
            }

            /// <summary>One tick and Team 1's snapshot of it; then the frames drawn three ticks behind.</summary>
            public void Tick(UnitViews views, Action check)
            {
                Driver.Think();
                Session.Match.Step();
                History.Capture(Session.World, TeamId.Team1, Wire);
                uint latest = (uint)Session.World.Tick;
                for (int f = 0; f < 2; f++)
                {
                    Interpolator.Update(History, latest, Math.Max(0, latest - 3.0 + 0.5 * f));
                    Scene.Update(Interpolator);
                    views.Apply(Scene, (latest - 3.0 + 0.5 * f) / 30);
                    check();
                }
            }
        }

        [Test]
        public void Whoever_was_made_ready_comes_without_anything_being_made()
        {
            var match = new Match(new MatchConfig { Seed = 3, Team1 = new[] { "claimant.mabel" }, Team2 = new[] { "claimant.vesper" } });
            match.Tick(_views, () => { });
            Assert.That(match.History.TryGet(1, out Snapshot first), Is.True);
            var sights = new FirstSights(match.Scene.Looks);
            while (sights.Next(first, out string id, out TeamId team)) _views.Prepare(id, team);
            int bodies = _views.Bodies, models = _views.Models, made = _views.Created;
            Assert.That((bodies > 30, models), Is.EqualTo((true, 1)), "Vesper has a model, everybody else is painted");
            foreach (Transform child in _root.transform)
                Assert.That(child.gameObject.activeSelf && child.name != "Unit", Is.False, "a model made ready is not seen");
            int most = 0;
            bool vesper = false;
            for (int t = 0; t < 180 * 30 && !(vesper && most > 12); t++)
                match.Tick(_views, () =>
                {
                    most = Math.Max(most, _views.Live);
                    for (int i = 0; i < match.Scene.Count; i++) vesper |= match.Scene[i].Kind == UnitKind.Claimant && match.Scene.Looks[match.Scene[i].Archetype].Id == "claimant.vesper";
                });
            Assert.That((vesper, most > 12), Is.EqualTo((true, true)), $"the enemy and a wave were seen (at most {most} at once)");
            Assert.That((_views.Bodies, _views.Models, _views.Created), Is.EqualTo((bodies, models, made)));
            for (int t = 0; t < 60 * 30 && _views.Down == 0; t++) match.Tick(_views, () => { });
            Assert.That((_views.Live > 0, _views.Down > 0), Is.EqualTo((true, true)));
            (bodies, models, made) = (_views.Bodies, _views.Models, _views.Created);
            _views.Empty();
            Assert.That((_views.Live, _views.Down, _views.Pooled, _views.Bodies, _views.Models), Is.EqualTo((0, 0, made, bodies, models)), "nobody is there, and what they were made of is kept");
            foreach (Transform child in _root.transform) Assert.That(child.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void Every_frame_each_unit_in_the_scene_is_one_object_where_and_as_the_scene_says()
        {
            var match = new Match(new MatchConfig { Seed = 3, Team1 = new[] { "claimant.mabel" }, Team2 = new[] { "claimant.vesper" } });
            int frames = 0, peak = 0, nonFacing = 0;
            var kinds = new Dictionary<UnitKind, int>();
            int mostDown = 0, deadClaimants = 0, rubble = 0, models = 0, lying = 0, walking = 0, striking = 0;
            Material? material = null;
            void Check()
            {
                frames++;
                UnitScene scene = match.Scene;
                Assert.That(_views.Live, Is.EqualTo(scene.Count), $"frame {frames}");
                Assert.That(_views.Live + _views.Pooled + _views.Down, Is.EqualTo(_views.Created), "every object made is in use, lies fallen or is put away");
                mostDown = Math.Max(mostDown, _views.Down);
                int active = 0;
                foreach (Transform child in _root.transform)
                    if (child.gameObject.activeSelf) active++;
                Assert.That(active, Is.EqualTo(scene.Count + _views.Down), "only the drawn ones and the fallen are active");
                peak = Math.Max(peak, scene.Count + _views.Down);
                for (int i = 0; i < scene.Count; i++)
                {
                    SceneUnit u = scene[i];
                    Assert.That(_views.TryGet(u.Id, out UnitObject view), Is.True);
                    Assert.That((view.Id, view.Kind, view.Root.activeSelf), Is.EqualTo((u.Id, u.Kind, true)));
                    Transform t = view.Root.transform;
                    Assert.That(Vector3.Distance(t.localPosition, MapSpace.ToWorld(u.Position)), Is.LessThan(1e-4f));
                    Assert.That(t.localScale, Is.EqualTo(Vector3.one * scene.Looks[u.Archetype].Size), "as big as its content says, also on an object that was another's");
                    Vector3 forward = t.forward;
                    float facing = Mathf.Atan2(forward.z, forward.x);
                    float diff = Mathf.Abs(Mathf.DeltaAngle(facing * Mathf.Rad2Deg, u.Facing * Mathf.Rad2Deg));
                    if (diff > 0.01f) nonFacing++;
                    bool structure = u.Kind == UnitKind.Structure;
                    if (view.Model != null)
                    {
                        models++;
                        Assert.That(scene.Looks[u.Archetype].Id, Is.EqualTo("claimant.vesper"));
                        Assert.That(view.Body.enabled, Is.False, "the model instead of the body");
                        Assert.That(view.Model.Root.transform.parent, Is.SameAs(view.Root.transform));
                        Assert.That(view.Model.Team, Is.SameAs(_views.Material(u)));
                        if (!u.Dead) Assert.That(view.Model.Root.activeSelf, Is.True);
                        else if (view.Model.Root.activeSelf) lying++;
                        if (u.Dead) deadClaimants++;
                        continue;
                    }
                    Assert.That(scene.Looks[u.Archetype].Id, Is.Not.EqualTo("claimant.vesper"));
                    if (structure || !u.Dead) Assert.That(view.Body.enabled, Is.EqualTo(!structure), $"{u.Id} {u.Kind}: structures are StructuresView's");
                    float turned = Quaternion.Angle(view.Body.transform.localRotation, Quaternion.identity);
                    if (!u.Dead) Assert.That((turned, view.Body.transform.localPosition), Is.EqualTo((0f, Vector3.zero)), "who lives stands");
                    if (!structure)
                    {
                        Assert.That(view.BodyMesh.sharedMesh, Is.SameAs(_views.Body(scene.Looks[u.Archetype].Id, u.Team)));
                        material ??= view.Body.sharedMaterial;
                        Assert.That(view.Body.sharedMaterial, Is.SameAs(material), "one for all bodies, so that they are drawn together");
                        uint said = view.Body.GetShaderUserValue();
                        Assert.That(said, Is.EqualTo(view.Motion.Pack(0f, u.Hidden)));
                        if (u.Kind == UnitKind.Levy && (said >> 8 & 255) == 255) walking++;
                        if (u.Kind == UnitKind.Levy && (said >> 16 & 255) == 127) striking++;
                    }
                    kinds[u.Kind] = kinds.TryGetValue(u.Kind, out int n) ? n + 1 : 1;
                    if (u.Dead && u.Kind == UnitKind.Claimant) deadClaimants++;
                    if (u.Dead && structure) rubble++;
                }
            }
            for (int tick = 0; tick < 6 * 60 * 30; tick++)
            {
                if (tick == 4 * 60 * 30) // the two may well keep out of each other's way for so long
                    foreach (Unit u in match.Session.World.Units)
                        if (u.Role == UnitRole.Claimant) match.Session.World.Combat.Deal(null, u, HollowCrown.Sim.Combat.DamageType.True, 1e7f);
                match.Tick(_views, Check);
            }

            Debug.Log($"unit views: {frames} frames, {_views.Created} objects made for at most {peak} drawn at once; " +
                      $"Claimant {Get(UnitKind.Claimant)}, Levy {Get(UnitKind.Levy)}, Structure {Get(UnitKind.Structure)}, " +
                      $"Monster {Get(UnitKind.Monster)}; Vesper {models}, dead Claimants {deadClaimants}, lying {lying}, rubble {rubble}; Levies walking {walking}, at the blow {striking}; facing off {nonFacing}");
            int Get(UnitKind k) => kinds.TryGetValue(k, out int n) ? n : 0;
            Assert.That(nonFacing, Is.EqualTo(0), "every object faces as its unit does");
            Assert.That(Get(UnitKind.Claimant), Is.GreaterThan(0));
            Assert.That(models, Is.GreaterThan(1000));
            Assert.That(deadClaimants, Is.GreaterThan(0));
            Assert.That(Get(UnitKind.Levy), Is.GreaterThan(0));
            Assert.That(Get(UnitKind.Structure), Is.GreaterThan(0));
            Assert.That(mostDown, Is.GreaterThan(2), "Levies lie about");
            Assert.That(walking, Is.GreaterThan(1000));
            Assert.That(striking, Is.GreaterThan(100), "blows are seen to land");
            Assert.That(_views.Created, Is.LessThanOrEqualTo(peak + 1), "objects are reused: no more made than ever drawn at once");
        }

        [Test]
        public void Materials_say_team_hidden_and_rubble()
        {
            Material Of(UnitKind kind, TeamId team, bool dead = false, bool hidden = false) =>
                _views.Material(new SceneUnit { Kind = kind, Team = team, Dead = dead, Hidden = hidden });
            Assert.That(Of(UnitKind.Levy, TeamId.Team1), Is.SameAs(_materials.Team1));
            Assert.That(Of(UnitKind.Claimant, TeamId.Team2), Is.SameAs(_materials.Team2));
            Assert.That(Of(UnitKind.Monster, TeamId.Neutral), Is.SameAs(_materials.Neutral));
            Assert.That(Of(UnitKind.Structure, TeamId.Team2, dead: true), Is.SameAs(_materials.Wall), "rubble");
            Assert.That(Of(UnitKind.Structure, TeamId.Team2), Is.SameAs(_materials.Team2));
            Material hidden1 = Of(UnitKind.Claimant, TeamId.Team1, hidden: true), hidden2 = Of(UnitKind.Claimant, TeamId.Team2, hidden: true);
            Assert.That(hidden1, Is.Not.SameAs(_materials.Team1));
            Assert.That(hidden2, Is.Not.SameAs(hidden1));
            Assert.That(hidden1.color.grayscale, Is.GreaterThan(_materials.Team1!.color.grayscale), "pale");
        }

        /// <summary>Two minutes of a match with the hits: whoever the scene says was just hurt is lighter, and nobody else.</summary>
        [Test]
        public void Who_is_hurt_flashes_and_is_itself_again()
        {
            var match = new Match(MatchConfig.Standard(1, 3));
            var hits = new HitScene();
            var flashed = new HashSet<UnitKind>();
            var block = new MaterialPropertyBlock();
            int glow = Shader.PropertyToID("_Glow"), after = 0;
            bool vesper = false;
            for (int tick = 0; tick < 3 * 60 * 30; tick++)
            {
                match.Tick(_views, () =>
                {
                    match.History.TryGet((uint)match.Session.World.Tick, out Snapshot newest);
                    hits.Update(match.Interpolator, match.Scene, newest, match.Session.Team1[0].Id);
                    _views.Apply(match.Scene, match.Interpolator.RenderTick / 30, hits);
                    for (int i = 0; i < match.Scene.Count; i++)
                    {
                        SceneUnit u = match.Scene[i];
                        _views.TryGet(u.Id, out UnitObject view);
                        float flash = hits.Flash(u.Id);
                        if (view.Flashing != flash > 0f) Assert.Fail($"{u.Kind} flash {flash}, drawn {view.Flashing}");
                        float said = (view.Body.GetShaderUserValue() >> 24 & 31) / 31f;
                        if (view.Model == null && u.Kind != UnitKind.Structure && Mathf.Abs(said - Mathf.Clamp01(flash)) > 0.02f) Assert.Fail($"{u.Kind} flash {flash}, its shader told {said}");
                        if (flash <= 0f) continue;
                        flashed.Add(u.Kind);
                        if (view.Model != null)
                        {
                            vesper = true;
                            Assert.That(view.Model.Renderer.HasPropertyBlock(), Is.True);
                            float brightest = 0f;
                            for (int m = 0; m < view.Model.Renderer.sharedMaterials.Length; m++)
                            {
                                view.Model.Renderer.GetPropertyBlock(block, m);
                                if (!block.isEmpty && block.HasColor(glow)) brightest = block.GetColor(glow).r;
                            }
                            Assert.That(brightest, Is.EqualTo(UnitViews.FlashGlow * flash).Within(1e-3f));
                        }
                        after++;
                    }
                });
            }
            Assert.That(after, Is.GreaterThan(500));
            Assert.That(flashed, Is.SupersetOf(new[] { UnitKind.Claimant, UnitKind.Levy }));
            Debug.Log($"flashes: {after} of {string.Join(", ", flashed)}; a model among them: {vesper}");

            match.Scene.Update(new SnapshotInterpolator());
            _views.Apply(match.Scene, 1000, hits);
            Assert.That(_views.Down, Is.Zero);
            foreach (MeshRenderer r in _root.GetComponentsInChildren<MeshRenderer>(true)) Assert.That(r.GetShaderUserValue(), Is.Zero, "put away as it was made");
        }

        /// <summary>One of each kind, killed in sight: on the ground, no more than its thickness high, and gone after a while.</summary>
        [Test]
        public void Whoever_is_killed_falls_lies_there_and_sinks([Values("levy.footman", "levy.bowman", "levy.mangonel", "monster.wolf", "monster.stone_golem", "monster.gaoler_of_rams", "monster.barrow_hound", "claimant.mabel", "claimant.osmund")] string id)
        {
            var world = new HollowCrown.Sim.World(8, 1);
            Unit unit = world.Units.Spawn(TeamId.Team2, new Vec2(20f, 30f), 0.45f), other = world.Units.Spawn(TeamId.Team2, new Vec2(24f, 30f), 0.45f);
            foreach (Unit u in new[] { unit, other })
            {
                u.Archetype = id;
                u.Role = id.StartsWith("claimant.", StringComparison.Ordinal) ? UnitRole.Claimant : UnitRole.Expendable;
                u.Stats.SetBase(HollowCrown.Sim.Stats.StatId.MaxHealth, 100);
                u.RestoreFullHealth();
            }
            UnitId fallen = unit.Id;
            var wire = new WireContent(Content);
            var match = new HollowCrown.Sim.Match(world, new HollowCrown.Sim.ISimSystem[] { new DeathSystem() });
            var history = new SnapshotHistory();
            var now = new SnapshotInterpolator();
            var scene = new UnitScene(new UnitLooks(Content, wire));
            void Draw(double at)
            {
                match.Step();
                history.Capture(world, TeamId.Team1, wire);
                now.Update(history, (uint)world.Tick, world.Tick);
                scene.Update(now);
                _views.Apply(scene, at);
            }
            Draw(10);
            Assert.That(_views.TryGet(fallen, out UnitObject view), Is.True);
            Bounds Box() // of the body itself, where it is
            {
                Vector3[] all = view.BodyMesh.sharedMesh.vertices;
                var box = new Bounds(view.Body.transform.TransformPoint(all[0]), Vector3.zero);
                foreach (Vector3 v in all) box.Encapsulate(view.Body.transform.TransformPoint(v));
                return box;
            }
            float height = Box().size.y;
            Assert.That(height, Is.GreaterThan(0.8f));
            world.Combat.Deal(null, unit, HollowCrown.Sim.Combat.DamageType.True, 1e6f);
            Draw(10.02);
            Draw(10.02 + Topple.TopplesSeconds / 2);
            Assert.That(Quaternion.Angle(view.Body.transform.localRotation, Quaternion.identity), Is.InRange(5f, 60f), "on its way down");
            Draw(12);
            Assert.That((view.Root.activeSelf, view.Body.enabled), Is.EqualTo((true, true)));
            Bounds lain = Box();
            Debug.Log($"{id}: {height:F2} m high, lies {lain.size.y:F2} m high from {lain.min.y:F2}");
            Assert.That(Quaternion.Angle(view.Body.transform.localRotation, Quaternion.identity), Is.EqualTo(90f).Within(0.1f));
            Assert.That(lain.min.y, Is.InRange(-0.8f, 0.05f), "on the ground, the stout ones a little in it");
            Draw(10.02 + Topple.TopplesSeconds + Topple.LiesSeconds + Topple.SinksSeconds - 0.02);
            Assert.That(Box().max.y, Is.LessThan(0.1f), "in the ground");
            Draw(20);
            Assert.That(view.Root.activeSelf && view.Body.enabled, Is.False);
            Assert.That((_views.Down, _views.TryGet(other.Id, out _)), Is.EqualTo((0, true)));
        }

        [Test]
        public void Whom_an_ultimate_hits_shivers_beside_where_it_stands_and_only_it()
        {
            var match = new Match(MatchConfig.Standard(1, 3));
            foreach (Unit u in new[] { match.Session.Team1[0], match.Session.Team2[0] }) u.Abilities.Learn(3); // theirs from the first
            var hits = new HitScene();
            var stops = new StopScene(new EffectLooks(Content, match.Wire));
            int aside = 0, held = 0;
            for (int tick = 0; tick < 5 * 60 * 30 && aside < 5; tick++)
            {
                match.Tick(_views, () =>
                {
                    match.History.TryGet((uint)match.Session.World.Tick, out Snapshot newest);
                    hits.Update(match.Interpolator, match.Scene, newest, match.Session.Team1[0].Id);
                    stops.Update(match.Interpolator, match.Scene, newest, hits);
                    _views.Apply(match.Scene, match.Interpolator.RenderTick / 30, hits, default, stops);
                    for (int i = 0; i < match.Scene.Count; i++)
                    {
                        SceneUnit u = match.Scene[i];
                        _views.TryGet(u.Id, out UnitObject view);
                        Transform t = view.Root.transform;
                        Vector3 off = t.localPosition - MapSpace.ToWorld(u.Position);
                        float shiver = u.Kind == UnitKind.Claimant ? stops.Shiver(u.Id) : 0f;
                        if ((off - shiver * (t.localRotation * Vector3.right)).magnitude > 1e-4f) Assert.Fail($"{u.Kind} is {off} beside its place, shivering {shiver}");
                        if (shiver != 0f) aside++;
                        if (stops.Behind(u.Id) > 0f) held++;
                    }
                });
            }
            Debug.Log($"{aside} frames aside, {held} held, by tick {match.Session.World.Tick}");
            Assert.That((aside >= 5, held > aside), Is.EqualTo((true, true)));
        }

        [Test]
        public void Who_only_went_out_of_sight_does_not_fall()
        {
            var match = new Match(MatchConfig.Standard(1, 3));
            for (int tick = 0; tick < 2500; tick++) match.Tick(_views, () => { });
            int live = _views.Live, down = _views.Down;
            Assert.That(live, Is.GreaterThan(5));
            match.Scene.Update(new SnapshotInterpolator());
            _views.Apply(match.Scene, 2500 / 30.0);
            Assert.That((_views.Live, _views.Down <= down), Is.EqualTo((0, true)));
        }

        [Test]
        public void Units_that_go_are_put_away_and_their_objects_reused()
        {
            var match = new Match(MatchConfig.Standard(1, 3));
            for (int tick = 0; tick < 4 * 60 * 30; tick++) match.Tick(_views, () => { });
            int created = _views.Created;
            Assert.That(created, Is.GreaterThan(5));

            var empty = new SnapshotInterpolator();
            match.Scene.Update(empty);
            _views.Apply(match.Scene, 260); // the last to fall have sunk away
            Assert.That((_views.Live, _views.Pooled, _views.Created), Is.EqualTo((0, created, created)), "all put away");
            foreach (Transform child in _root.transform) Assert.That(child.gameObject.activeSelf, Is.False);

            match.Scene.Update(match.Interpolator);
            _views.Apply(match.Scene, 261);
            Assert.That(_views.Live, Is.EqualTo(match.Scene.Count));
            Assert.That(_views.Created, Is.EqualTo(created), "and taken out again: none made");
        }
    }
}
