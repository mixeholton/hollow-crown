using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// What the two houses fight over, painted (docs/THEME.md): a Bulwark is a hollow stone tower whose top is a crown with
    /// a fire in it; a Throne is the king's empty chair on its steps under a broken ring. Both no higher than
    /// <see cref="MapGreybox.BulwarkHeight"/> and <see cref="MapGreybox.ThroneHeight"/>, and what is left of them is no
    /// higher than <see cref="RuinHeight"/>, since people walk over it. The side's colour is what one sees from above.
    /// </summary>
    public static class StructureShapes
    {
        public const float RuinHeight = 0.3f;

        /// <summary>The light of a Bulwark's own fire on its stones.</summary>
        public static float BulwarkLight(Vector3 at) => Near(at, new Vector3(0f, 3.1f, 0f), 1.9f);
        public static float ThroneLight(Vector3 at) => 0.45f * Mathf.Clamp01(1f - at.y / 2.4f);

        private static float Near(Vector3 at, Vector3 light, float reach)
        {
            float far = (at - light).sqrMagnitude / (reach * reach);
            return far < 1f ? (1f - far) * (1f - far) : 0f;
        }

        private static Vector3 Around(float turn, float radius, float up) =>
            new Vector3(Mathf.Cos(turn * 2f * Mathf.PI) * radius, up, Mathf.Sin(turn * 2f * Mathf.PI) * radius);

        /// <summary>A course of blocks round the middle, each a little apart from the next, over a dark core.</summary>
        private static void Course(PaintedMesh mesh, float low, float high, float lowRadius, float highRadius, int blocks, int number, Color stone)
        {
            // The core stays behind the middle of each block, where it is nearest to the axis.
            float behind = Mathf.Cos(Mathf.PI / blocks), l = lowRadius * behind - 0.03f, h = highRadius * behind - 0.03f;
            mesh.Colour = PalaceProps.StoneDark * 0.55f;
            for (int b = 0; b < blocks; b++)
                mesh.Quad(Around(b / (float)blocks, l, low), Around(b / (float)blocks, h, high), Around((b + 1f) / blocks, h, high), Around((b + 1f) / blocks, l, low));
            const float gap = 0.003f, joint = 0.012f;
            for (int b = 0; b < blocks; b++)
            {
                float a = (b + 0.5f * (number % 2)) / blocks + gap, z = a + 1f / blocks - 2f * gap, shade = 0.86f + 0.26f * Mathf.Abs(Mathf.Sin(b * 12.9f + number * 78.2f));
                mesh.Colour = stone * shade;
                Vector3 p = Around(a, lowRadius, low + joint), q = Around(z, lowRadius, low + joint), r = Around(z, highRadius, high - joint), s = Around(a, highRadius, high - joint);
                mesh.Quad(p, s, r, q);
                mesh.Quad(s, Around(a, highRadius - 0.09f, high), Around(z, highRadius - 0.09f, high), r);
            }
        }

        /// <param name="tier">1 the outermost: the nearer to the Throne, the more cloth hangs on it.</param>
        public static void Bulwark(PaintedMesh mesh, int tier, Color side)
        {
            mesh.PlaceInWorld();
            Course(mesh, 0f, 0.36f, 1.2f, 1.14f, 12, 0, PalaceProps.Stone * 0.8f);
            mesh.Colour = PalaceProps.Stone * 0.7f;
            mesh.Ring(new Vector3(0f, 0.355f, 0f), 0.8f, 1.1f, 12);
            const int courses = 6;
            for (int c = 0; c < courses; c++)
                Course(mesh, 0.36f + 0.38f * c, 0.74f + 0.38f * c, 0.98f - 0.025f * c, 0.955f - 0.025f * c, 9, c + 1, PalaceProps.Stone * 0.95f);
            Course(mesh, 2.64f, 2.86f, 0.86f, 1.12f, 12, 8, PalaceProps.Stone * 0.85f);

            // The crown: eight points round a floor in the side's colour, and the fire inside.
            mesh.Colour = side;
            mesh.Glow = 0.45f;
            mesh.Ring(new Vector3(0f, 2.88f, 0f), 0f, 1.03f, 16);
            mesh.Still();
            for (int p = 0; p < 8; p++) Point(mesh, p / 8f, p % 2 == 0 ? 3.75f : 3.35f, side);
            mesh.Colour = PalaceProps.Iron;
            mesh.Bar(new Vector3(0f, 2.86f, 0f), new Vector3(0f, 3.1f, 0f), 0.2f, 0.46f, 9);
            PalaceProps.Fire(mesh, new Vector3(0f, 3.06f, 0f), 0.34f, 0.72f);
            mesh.Colour = PalaceProps.Candlelight;
            mesh.Glow = 1f;
            for (int m = 0; m < 5; m++) mesh.Mote(new Vector3(0.12f * (m - 2), 3.3f, 0.1f * (m % 3 - 1)), 0.03f, -2f, m / 5f);
            mesh.Still();

            int cloths = 2 + tier;
            for (int c = 0; c < cloths; c++) Cloth(mesh, c / (float)cloths - 0.25f, side); // one always to the south, where it is seen
        }

        private static void Point(PaintedMesh mesh, float turn, float tip, Color side)
        {
            const float half = 0.047f, inner = 0.9f, outer = 1.12f, foot = 2.86f, shoulder = 3.12f;
            Vector3 a = Around(turn - half, outer, foot), b = Around(turn + half, outer, foot), c = Around(turn + half, inner, foot), d = Around(turn - half, inner, foot);
            Vector3 up = new Vector3(0f, shoulder - foot, 0f), top = Around(turn, 1.06f, tip);
            mesh.Colour = PalaceProps.Stone * 1.05f;
            mesh.Quad(a, a + up, b + up, b);
            mesh.Quad(c, c + up, d + up, d);
            mesh.Quad(b, b + up, c + up, c);
            mesh.Quad(d, d + up, a + up, a);
            mesh.Colour = Color.Lerp(PalaceProps.Stone, side, 0.75f);
            mesh.Triangle(a + up, top, b + up);
            mesh.Triangle(b + up, top, c + up);
            mesh.Triangle(c + up, top, d + up);
            mesh.Triangle(d + up, top, a + up);
        }

        /// <summary>A strip of cloth down the tower, torn at its end.</summary>
        private static void Cloth(PaintedMesh mesh, float turn, Color side)
        {
            const float half = 0.05f, top = 2.6f;
            const int rows = 5;
            mesh.Moving(PaintedMotion.Wind, 0.05f, top);
            for (int r = 0; r < rows; r++)
            {
                float y0 = top - 0.32f * r, y1 = y0 - 0.32f, r0 = 0.94f + 0.03f * r, r1 = r0 + 0.03f;
                mesh.Colour = side * (0.95f - 0.07f * r);
                if (r < rows - 1) mesh.Quad(Around(turn - half, r0, y0), Around(turn + half, r0, y0), Around(turn + half, r1, y1), Around(turn - half, r1, y1));
                else
                {
                    mesh.Triangle(Around(turn - half, r0, y0), Around(turn, r0, y0), Around(turn - half * 0.6f, r1, y1));
                    mesh.Triangle(Around(turn, r0, y0), Around(turn + half, r0, y0), Around(turn + half * 0.4f, r1, y1 - 0.12f));
                }
            }
            mesh.Still();
        }

        /// <summary>The king's empty chair, looking along +Z.</summary>
        public static void Throne(PaintedMesh mesh, Color side)
        {
            mesh.PlaceInWorld();
            for (int s = 0; s < 3; s++)
            {
                float radius = 3f - 0.5f * s, low = 0.28f * s, high = low + 0.28f;
                Course(mesh, low, high, radius, radius - 0.02f, 20 - 3 * s, s, PalaceProps.Stone * 0.9f);
                mesh.Colour = PalaceProps.Stone * (0.78f + 0.06f * s);
                mesh.Ring(new Vector3(0f, high - 0.004f, 0f), s < 2 ? radius - 0.55f : 0f, radius - 0.08f, 24);
                mesh.Colour = side * 0.9f; // a carpet down to whoever comes
                mesh.Box(new Vector3(0f, high - 0.01f, radius - 0.42f), 1.1f, 0.025f, 0.84f);
                mesh.Quad(new Vector3(-0.55f, low, radius + 0.02f), new Vector3(-0.55f, high, radius + 0.02f), new Vector3(0.55f, high, radius + 0.02f), new Vector3(0.55f, low, radius + 0.02f));
            }
            const float floor = 0.84f;
            mesh.Colour = PalaceProps.Iron * 1.5f;
            mesh.Box(new Vector3(0f, floor, -0.2f), 1.9f, 0.7f, 1.5f);
            mesh.Box(new Vector3(-0.9f, floor + 0.7f, -0.1f), 0.28f, 0.5f, 1.3f);
            mesh.Box(new Vector3(0.9f, floor + 0.7f, -0.1f), 0.28f, 0.5f, 1.3f);
            mesh.Colour = side * 0.8f;
            mesh.Box(new Vector3(0f, floor + 0.7f, -0.05f), 1.45f, 0.12f, 1.15f);
            // The back is a frame round nothing: nobody has leant on it for a long time.
            mesh.Colour = PalaceProps.Iron * 1.3f;
            mesh.Box(new Vector3(-0.82f, floor + 0.7f, -0.85f), 0.36f, 2.3f, 0.3f);
            mesh.Box(new Vector3(0.82f, floor + 0.7f, -0.85f), 0.36f, 2.3f, 0.3f);
            mesh.Box(new Vector3(0f, floor + 1.7f, -0.85f), 1.3f, 0.22f, 0.24f);
            mesh.Box(new Vector3(0f, floor + 2.85f, -0.85f), 2f, 0.25f, 0.34f);
            for (int p = -2; p <= 2; p++)
                mesh.Bar(new Vector3(p * 0.45f, floor + 3.05f, -0.85f), new Vector3(p * 0.62f, floor + (p % 2 == 0 ? 4.7f : 4.1f), -0.95f), 0.16f, 0f, 4);
            Halo(mesh, new Vector3(0f, floor + 3.6f, -1f), side);
            for (int c = 0; c < 14; c++)
            {
                if (c == 3 || c == 4) continue; // the carpet's
                PalaceProps.Candle(mesh, Around(c / 14f, 2.25f, 0.56f), 0.055f, 0.14f + 0.07f * (c % 3), c * 0.381966f % 1f);
            }
        }

        /// <summary>A ring with a piece missing, upright behind the chair: the crown that is gone.</summary>
        private static void Halo(PaintedMesh mesh, Vector3 middle, Color side)
        {
            mesh.Colour = side;
            mesh.Glow = 0.6f;
            const int parts = 20;
            for (int i = 0; i < parts - 3; i++)
            {
                Vector3 p = Around((i + 7f) / parts, 1f, 0f), q = Around((i + 8f) / parts, 1f, 0f);
                (p, q) = (new Vector3(p.x, p.z, 0f), new Vector3(q.x, q.z, 0f));
                var deep = new Vector3(0f, 0f, 0.14f);
                mesh.Quad(middle + p * 1.1f + deep, middle + p * 1.32f + deep, middle + q * 1.32f + deep, middle + q * 1.1f + deep);
                mesh.Quad(middle + p * 1.32f, middle + p * 1.32f + deep, middle + q * 1.32f + deep, middle + q * 1.32f);
            }
            mesh.Still();
        }

        /// <summary>What is left where one stood: its lowest stones, blocks strewn about, a scrap of its cloth, embers.</summary>
        public static void Ruin(PaintedMesh mesh, float radius, Color side)
        {
            mesh.PlaceInWorld();
            int stones = Mathf.RoundToInt(16 * radius);
            for (int i = 0; i < stones; i++)
            {
                float a = Mathf.Abs(Mathf.Sin(i * 12.9f + 1f)), b = Mathf.Abs(Mathf.Sin(i * 78.2f + 2f)), size = 0.2f + 0.22f * b;
                mesh.Colour = PalaceProps.Stone * (0.6f + 0.35f * a);
                mesh.Box(Around(i * 0.381966f, radius * (0.25f + 0.75f * b), 0f), size * 1.4f, Mathf.Min(RuinHeight, size * 0.7f), size, 360f * a);
            }
            mesh.Colour = PalaceProps.Night;
            mesh.Ring(new Vector3(0f, 0.045f, 0f), 0f, radius * 0.8f, 14);
            mesh.Colour = side * 0.6f;
            for (int c = 0; c < 3; c++)
            {
                Vector3 at = Around(0.2f + c * 0.33f, radius * 0.75f, 0.06f);
                mesh.Triangle(at, at + new Vector3(0.5f, 0.1f, 0.12f), at + new Vector3(0.2f, 0.02f, 0.45f));
            }
            mesh.Colour = PalaceProps.Candlelight;
            mesh.Glow = 1f;
            for (int m = 0; m < 6; m++) mesh.Mote(Around(m / 6f, radius * 0.5f, 0.1f), 0.028f, -1.6f, m / 6f);
            mesh.Still();
        }
    }
}
