using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Sim.Setup;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;
using Object = UnityEngine.Object;

namespace HollowCrown.Tests
{
    /// <summary>
    /// The models as they come out of Blender (docs/THEME.md §5): within their budget, as big and turned as the game
    /// needs them, with every clip as long as the client thinks it is, and posed as asked.
    /// </summary>
    public class UnitModelsTests
    {
        private static IEnumerable<string> Ids => ClipSet.ByUnit.Keys;

        private GameObject _root = null!;
        private UnitModels _models = null!;
        private Material _team = null!;

        [SetUp]
        public void Build()
        {
            _root = new GameObject("Models");
            _models = new UnitModels();
            _team = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        }

        [TearDown]
        public void Free()
        {
            _models.Dispose();
            Object.DestroyImmediate(_root);
            Object.DestroyImmediate(_team);
        }

        private static ClipPose At(Clip clip, float time) => new ClipPose { Clip = clip, From = clip, Time = time, Weight = 1f, Shown = true };

        private static Transform Bone(UnitModel model, string name) => model.Root.GetComponentsInChildren<Transform>().First(t => t.name == name);

        /// <summary>The skin as posed now, in the model's own space.</summary>
        private static Bounds Skin(UnitModel model)
        {
            var mesh = new Mesh();
            model.Renderer.BakeMesh(mesh, true);
            Matrix4x4 toRoot = model.Root.transform.worldToLocalMatrix * model.Renderer.transform.localToWorldMatrix;
            var bounds = new Bounds(toRoot.MultiplyPoint3x4(mesh.vertices[0]), Vector3.zero);
            foreach (Vector3 v in mesh.vertices) bounds.Encapsulate(toRoot.MultiplyPoint3x4(v));
            Object.DestroyImmediate(mesh);
            return bounds;
        }

        [TestCaseSource(nameof(Ids))]
        public void A_model_is_within_its_budget(string id)
        {
            UnitModel model = _models.Take(id, _root.transform);
            Mesh mesh = model.Renderer.sharedMesh;
            long triangles = 0;
            for (int i = 0; i < mesh.subMeshCount; i++) triangles += mesh.GetIndexCount(i) / 3;
            Debug.Log($"{id}: {triangles} triangles, {mesh.vertexCount} vertices, {model.Renderer.bones.Length} bones, {mesh.subMeshCount} surfaces, standing {Skin(model)}");
            Assert.That(triangles, Is.InRange(500, 8000));
            Assert.That(model.Renderer.bones.Length, Is.InRange(15, 30));
            Assert.That(mesh.subMeshCount, Is.LessThanOrEqualTo(4));
            Assert.That(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color), Is.True, "painted by its vertices");
        }

        /// <summary>Feet on the ground, as tall as docs/THEME.md says, looking along +Z, the tool in the right hand.</summary>
        [TestCaseSource(nameof(Ids))]
        public void A_model_stands_on_the_ground_and_looks_ahead(string id)
        {
            UnitModel model = _models.Take(id, _root.transform);
            model.Apply(At(Clip.Idle, 0f), _team);
            Bounds skin = Skin(model);
            Assert.That(skin.min.y, Is.EqualTo(0f).Within(0.06f));
            Assert.That(skin.max.y, Is.InRange(1.7f, 2.6f), "her lamp and all");
            Assert.That(model.Root.transform.InverseTransformPoint(Bone(model, "hand_R").position).x, Is.GreaterThan(0.1f), "right hand to the right");
            Vector3 left = Bone(model, "hand_L").position, right = Bone(model, "hand_R").position;
            Assert.That(left.x, Is.LessThan(right.x));

            model.Apply(At(Clip.Attack, ClipSet.ByUnit[id][Clip.Attack].Blow), _team);
            Vector3 struck = Bone(model, "tool").position - Bone(model, "hips").position;
            Assert.That(struck.z, Is.GreaterThan(0.2f), "the blow goes ahead");
        }

        [TestCaseSource(nameof(Ids))]
        public void Its_clips_are_as_long_as_the_client_thinks(string id)
        {
            AnimationClip[] clips = Resources.LoadAll<AnimationClip>(UnitModels.Folder + "/" + id);
            foreach (Clip clip in (Clip[])Enum.GetValues(typeof(Clip)))
            {
                AnimationClip file = clips.Single(c => c.name.EndsWith("|" + clip.ToString().ToLowerInvariant(), StringComparison.Ordinal) || string.Equals(c.name, clip.ToString(), StringComparison.OrdinalIgnoreCase));
                Assert.That(file.length, Is.EqualTo(ClipSet.ByUnit[id][clip].Length).Within(0.02f), clip.ToString());
            }
        }

        [Test]
        public void Every_unit_with_clips_is_in_the_content()
        {
            GameContent content = ContentSource.Load();
            foreach (string id in Ids) Assert.That(content.Claimants.Get(id), Is.Not.Null);
        }

        /// <summary>A fallen one lies: the pose follows the time asked for, forwards and back again.</summary>
        [TestCaseSource(nameof(Ids))]
        public void A_model_takes_the_pose_it_is_told(string id)
        {
            UnitModel model = _models.Take(id, _root.transform);
            Transform head = Bone(model, "head");
            float Height(ClipPose pose)
            {
                model.Apply(pose, _team);
                return head.position.y;
            }
            float standing = Height(At(Clip.Idle, 0f)), lying = Height(At(Clip.Death, ClipSet.ByUnit[id][Clip.Death].Length));
            Assert.That(lying, Is.LessThan(standing * 0.5f));
            Assert.That(Height(At(Clip.Idle, 0f)), Is.EqualTo(standing).Within(1e-3f), "back on its feet");

            ClipPose half = At(Clip.Death, ClipSet.ByUnit[id][Clip.Death].Length);
            half.From = Clip.Idle;
            half.Weight = 0.5f;
            Assert.That(Height(half), Is.InRange(lying + 0.1f, standing - 0.1f), "half way over from one to the other");
            half.Weight = 1f;
            Assert.That(Height(half), Is.EqualTo(lying).Within(1e-3f));
        }

        [Test]
        public void Its_team_shows_and_it_goes_when_told()
        {
            UnitModel model = _models.Take("claimant.vesper", _root.transform);
            model.Apply(At(Clip.Idle, 0f), _team);
            Assert.That(model.Team, Is.SameAs(_team));
            Assert.That(model.Renderer.sharedMaterials.Count(m => m == _team), Is.EqualTo(1));
            Assert.That(model.Renderer.sharedMaterials.Select(m => m.shader.name).Distinct(), Is.EquivalentTo(new[] { "HollowCrown/Painted", "Universal Render Pipeline/Lit" }));
            ClipPose gone = At(Clip.Death, 1.3f);
            gone.Shown = false;
            model.Apply(gone, _team);
            Assert.That(model.Root.activeSelf, Is.False);
            model.Apply(At(Clip.Idle, 0f), _team);
            Assert.That(model.Root.activeSelf, Is.True);
        }

        [TestCaseSource(nameof(Ids))]
        public void Hurt_its_paint_glows_and_its_team_pales_and_then_no_more(string id)
        {
            UnitModel model = _models.Take(id, _root.transform);
            model.Apply(At(Clip.Idle, 0f), _team);
            MaterialPropertyBlock glow = new MaterialPropertyBlock(), pale = new MaterialPropertyBlock(), seen = new MaterialPropertyBlock();
            glow.SetColor("_Glow", Color.grey);
            pale.SetColor("_BaseColor", Color.white);
            model.Flash(glow, pale);
            Material[] surfaces = model.Renderer.sharedMaterials;
            for (int i = 0; i < surfaces.Length; i++)
            {
                model.Renderer.GetPropertyBlock(seen, i);
                Assert.That((seen.HasColor("_Glow"), seen.HasColor("_BaseColor")), Is.EqualTo((surfaces[i].name == UnitModels.Body, surfaces[i] == _team)), surfaces[i].name);
            }
            model.Flash(null, null);
            for (int i = 0; i < surfaces.Length; i++)
            {
                model.Renderer.GetPropertyBlock(seen, i);
                Assert.That(seen.isEmpty, Is.True);
            }
        }

        [Test]
        public void A_model_put_away_is_given_out_again()
        {
            UnitModel first = _models.Take("claimant.vesper", _root.transform);
            UnitModel second = _models.Take("claimant.vesper", _root.transform);
            Assert.That(second, Is.Not.SameAs(first));
            _models.PutAway(first);
            Assert.That(first.Root.activeSelf, Is.False);
            Assert.That(_models.Take("claimant.vesper", _root.transform), Is.SameAs(first));
            Assert.That((first.Root.activeSelf, _models.Created), Is.EqualTo((true, 2)));
        }

        [Test]
        public void Posing_allocates_nothing()
        {
            UnitModel model = _models.Take("claimant.vesper", _root.transform);
            ClipPose idle = At(Clip.Idle, 0.3f), over = At(Clip.Q, 0.1f);
            over.From = Clip.Idle;
            over.Weight = 0.4f;
            model.Apply(idle, _team);
            model.Apply(over, _team);
            Assert.That(() => { model.Apply(idle, _team); model.Apply(over, _team); }, Is.Not.AllocatingGCMemory());
        }
    }
}
