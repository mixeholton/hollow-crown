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

        /// <summary>As the player's camera looks down, whichever way it walks: enough of what shows bears the side's colour.</summary>
        [TestCaseSource(nameof(Ids))]
        public void The_side_of_a_model_is_seen_whichever_way_it_goes(string id)
        {
            UnitModel model = _models.Take(id, _root.transform);
            float least = 1f;
            string said = "";
            foreach (Clip clip in new[] { Clip.Idle, Clip.Run })
            {
                model.Apply(At(clip, 0f), _team);
                var mesh = new Mesh();
                model.Renderer.BakeMesh(mesh, true);
                Matrix4x4 toRoot = model.Root.transform.worldToLocalMatrix * model.Renderer.transform.localToWorldMatrix;
                for (int turned = 0; turned < 360; turned += 90)
                {
                    Matrix4x4 seen = Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.Euler(PlayerCamera.Pitch, 0f, 0f)) * Quaternion.Euler(0f, turned, 0f)) * toRoot;
                    float share = ShareOf(_team, mesh, model.Renderer.sharedMaterials, seen);
                    least = Mathf.Min(least, share);
                    said += $" {clip} {turned}: {share:P0}";
                }
                Object.DestroyImmediate(mesh);
            }
            Debug.Log($"{id}, its side's colour as the camera sees it,{said}");
            Assert.That(least, Is.GreaterThan(0.12f), said);
        }

        /// <summary>Looked at along +z, square by square of 2 cm: how much of what is nearest bears <paramref name="of"/>.</summary>
        private static float ShareOf(Material of, Mesh mesh, Material[] surfaces, Matrix4x4 seen)
        {
            const float square = 0.02f;
            const int wide = 260;
            Vector3[] at = mesh.vertices.Select(v => seen.MultiplyPoint3x4(v)).ToArray();
            var near = Enumerable.Repeat(float.MaxValue, wide * wide).ToArray();
            var whose = new int[wide * wide];
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                int[] corners = mesh.GetTriangles(s);
                for (int c = 0; c < corners.Length; c += 3)
                {
                    Vector3 p = at[corners[c]], q = at[corners[c + 1]], r = at[corners[c + 2]];
                    int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max((q - p).magnitude, (r - p).magnitude, (r - q).magnitude) / square * 1.5f));
                    for (int i = 0; i <= steps; i++)
                        for (int j = 0; j <= steps - i; j++)
                        {
                            Vector3 v = p + (q - p) * i / steps + (r - p) * j / steps;
                            int here = Mathf.FloorToInt(v.y / square + wide / 2) * wide + Mathf.FloorToInt(v.x / square + wide / 2);
                            if (v.z >= near[here]) continue;
                            near[here] = v.z;
                            whose[here] = surfaces[s] == of ? 2 : 1;
                        }
                }
            }
            return whose.Count(w => w == 2) / (float)whose.Count(w => w > 0);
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
            var all = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < content.Claimants.Count; i++)
            {
                all.Add(content.Claimants[i].Id);
                if (content.Claimants[i].Bodies is { Likeness: null }) foreach (HollowCrown.Sim.Claimants.BodyDefinition other in content.Claimants[i].Bodies!.Others) all.Add(other.Id);
            }
            Assert.That(Ids, Is.EquivalentTo(all), "each of its bodies too");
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

        /// <summary>Whoever strikes on the way: from the thighs down as it runs, above them as it strikes.</summary>
        [TestCaseSource(nameof(Ids))]
        public void Its_legs_run_under_a_blow(string id)
        {
            string[] legs = { "thigh_L", "thigh_R", "shin_L", "shin_R", "foot_L", "foot_R" };
            UnitModel model = _models.Take(id, _root.transform);
            Transform[] bones = model.Renderer.bones;
            Quaternion[] Turned() => bones.Select(b => b.localRotation).ToArray();
            float blow = ClipSet.ByUnit[id][Clip.Attack].Blow, stride = ClipSet.ByUnit[id][Clip.Run].Length * 0.2f;
            model.Apply(At(Clip.Run, stride), _team);
            Quaternion[] running = Turned();
            model.Apply(At(Clip.Attack, blow), _team);
            Quaternion[] striking = Turned();
            ClipPose both = At(Clip.Attack, blow);
            (both.Legs, both.LegsTime) = (1f, stride);
            model.Apply(both, _team);
            Quaternion[] mixed = Turned();
            float apart = 0f;
            for (int i = 0; i < bones.Length; i++)
            {
                bool leg = legs.Contains(bones[i].name);
                if (leg) apart = Mathf.Max(apart, Quaternion.Angle(running[i], striking[i]));
                Assert.That(Quaternion.Angle(mixed[i], leg ? running[i] : striking[i]), Is.LessThan(0.5f), bones[i].name);
            }
            Assert.That(bones.Count(b => legs.Contains(b.name)), Is.EqualTo(6));
            Assert.That(apart, Is.GreaterThan(5f), "it can be told apart");
            model.Apply(At(Clip.Attack, blow), _team);
            Assert.That(Turned().Zip(striking, Quaternion.Angle).Max(), Is.LessThan(0.5f), "and stands again");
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
