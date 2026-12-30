using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Units;
using HollowCrown.View;
using NUnit.Framework;
using UnityEngine;

namespace HollowCrown.Tests
{
    /// <summary>Bodies painted in code (docs/THEME.md §3, §5): each unit of the game has its own, as big as the sim says, in its side's colour.</summary>
    public class BodyShapesTests
    {
        private static readonly Color Blue = new Color(0.2f, 0.42f, 0.85f), Red = new Color(0.82f, 0.25f, 0.22f);

        private static IEnumerable<UnitLook> Looks()
        {
            var content = ContentSource.Load();
            var looks = new UnitLooks(content, new WireContent(content));
            for (int a = 1; a < looks.Count; a++)
                if (looks[a].Kind != UnitKind.Structure && !ClipSet.ByUnit.ContainsKey(looks[a].Id)) yield return looks[a]; // those with a model: UnitModelsTests
        }

        private static Mesh Paint(string id, Color side)
        {
            var mesh = new PaintedMesh(_ => 0.3f);
            BodyShapes.Paint(mesh, id, side);
            return mesh.ToMesh(id);
        }

        private static bool Flies(string id) => id == "monster.raven" || id == "summon.hawk";

        [Test]
        public void Every_unit_has_its_own_body_within_the_budget()
        {
            var seen = new Dictionary<(int, float, float), string>();
            int count = 0;
            foreach (UnitLook look in Looks())
            {
                Mesh mesh = Paint(look.Id, Blue);
                int triangles = mesh.triangles.Length / 3, most = look.Kind == UnitKind.Levy || look.Kind == UnitKind.Device ? 1000 : look.Id.StartsWith("monster.gaoler") ? 10000 : 8000;
                Assert.That(triangles, Is.InRange(50, most), look.Id);
                var key = (mesh.vertexCount, mesh.vertices[mesh.vertexCount / 2].x, mesh.bounds.size.x);
                Assert.That(seen.TryGetValue(key, out string other), Is.False, $"{look.Id} looks like {other}");
                seen[key] = look.Id;
                Object.DestroyImmediate(mesh);
                count++;
            }
            Assert.That(count, Is.GreaterThanOrEqualTo(26), "three Levies, fourteen monsters, the knights, what is set down and what is summoned");
        }

        [Test]
        public void A_body_stands_on_the_ground_as_tall_as_it_says_and_about_as_wide_as_it_is_hit()
        {
            foreach (UnitLook look in Looks())
            {
                Mesh mesh = Paint(look.Id, Blue);
                float low = float.MaxValue, high = 0f, left = 0f, right = 0f, close = 0f;
                foreach (Vector3 v in mesh.vertices)
                {
                    low = Mathf.Min(low, v.y);
                    high = Mathf.Max(high, v.y);
                    left = Mathf.Min(left, v.x);
                    right = Mathf.Max(right, v.x);
                    if (new Vector2(v.x, v.z).magnitude < look.Radius) close++;
                }
                bool flies = Flies(look.Id);
                Assert.That(low, flies ? Is.GreaterThan(0.5f) : Is.InRange(-0.01f, 0.1f), $"{look.Id}'s feet");
                float says = BodyShapes.Height(look.Id);
                Assert.That(high, Is.InRange(says * 0.8f, says * 1.1f), $"{look.Id}'s head, what is drawn over it stands at {says}");
                Assert.That(right - left, Is.InRange(look.Radius * 0.8f, look.Radius * 4f), $"{look.Id}'s width, radius {look.Radius}");
                Assert.That(close / mesh.vertexCount, Is.GreaterThan(0.5f), $"{look.Id}: most of it is where it can be hit");
                Object.DestroyImmediate(mesh);
            }
        }

        /// <summary>From above, as the player looks: the share of what shows that bears the side's colour.</summary>
        [Test]
        public void The_side_s_colour_is_seen_from_above_and_monsters_have_none()
        {
            foreach (UnitLook look in Looks())
            {
                Mesh blue = Paint(look.Id, Blue), red = Paint(look.Id, Red);
                Color32[] a = blue.colors32, b = red.colors32;
                Vector3[] at = blue.vertices, normals = blue.normals;
                int[] triangles = blue.triangles;
                float sided = 0f, all = 0f;
                for (int t = 0; t < triangles.Length; t += 3)
                {
                    int i = triangles[t];
                    Vector3 cross = Vector3.Cross(at[triangles[t + 1]] - at[i], at[triangles[t + 2]] - at[i]);
                    float up = Mathf.Abs(cross.y) * 0.5f;
                    if (at[i].y < 0.35f * BodyShapes.Height(look.Id)) continue; // hidden under the rest
                    all += up;
                    if (a[i].r != b[i].r) sided += up;
                    Assert.That(float.IsNaN(normals[i].x), Is.False, look.Id);
                }
                if (look.Id.StartsWith("monster.")) Assert.That(sided, Is.Zero, look.Id);
                else Assert.That(sided / all, Is.GreaterThan(0.12f), look.Id);
                Object.DestroyImmediate(blue);
                Object.DestroyImmediate(red);
            }
        }

        [Test]
        public void Whoever_walks_has_legs_that_take_turns_and_only_the_mangonel_throws()
        {
            var more = new List<Vector4>();
            foreach (UnitLook look in Looks())
            {
                Mesh mesh = Paint(look.Id, Blue);
                mesh.GetUVs(0, more);
                bool one = false, other = false, throws = false, flaps = false;
                foreach (Vector4 m in more)
                {
                    if (m.w == (float)PaintedMotion.Step && m.z > 0f && m.y == 0f) one = true;
                    if (m.w == (float)PaintedMotion.Step && m.z > 0f && m.y == 0.5f) other = true;
                    if (m.w == (float)PaintedMotion.Throw && m.z > 0f) throws = true;
                    if (m.w == (float)PaintedMotion.Flap && m.z > 0f) flaps = true;
                }
                bool walks = look.Id != "levy.mangonel" && look.Id != "monster.raven" && look.Kind != UnitKind.Device;
                Assert.That((one, other), Is.EqualTo((walks, walks)), look.Id);
                Assert.That((throws, flaps), Is.EqualTo((look.Id == "levy.mangonel", Flies(look.Id) || look.Id == "summon.magpie")), look.Id); // it ruffles its wings where it sits
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void A_Claimant_nobody_has_painted_yet_is_somebody_in_a_coat()
        {
            Mesh mesh = Paint("claimant.new", Red);
            Assert.That(mesh.vertexCount, Is.GreaterThan(100));
            Assert.That(BodyShapes.Height("claimant.new"), Is.EqualTo(2f));
            Object.DestroyImmediate(mesh);
        }
    }
}
