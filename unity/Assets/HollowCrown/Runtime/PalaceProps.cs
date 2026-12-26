using System;
using HollowCrown.Client;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// The shapes of what stands about the palace grounds (docs/THEME.md): each <see cref="DressingKind"/> painted into a
    /// <see cref="PaintedMesh"/> at the place <see cref="MapDressing"/> gives it, no higher than it says.
    /// </summary>
    public static class PalaceProps
    {
        public static readonly Color Stone = Hex(0x8A857D), StoneDark = Hex(0x5A5650), Wood = Hex(0x5A4433), WoodPale = Hex(0x75604A), Iron = Hex(0x3A3C42),
            Candlelight = Hex(0xFFB454), Flame = Hex(0xFFD98A), Wax = Hex(0xE4D8BC), DeadGrass = Hex(0x6E7357), Hedge = Hex(0x3A5A3A), HedgeTip = Hex(0x7C8F55),
            Rose = Hex(0xC98A94), Bone = Hex(0xD9CFB4), Feather = Hex(0x1E1D24), Cloth = Hex(0x6E6779), Night = Hex(0x14171C);

        public static Color Hex(int rgb) => new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        /// <param name="side">The colour of the side whose banner it is; not used for nobody's.</param>
        public static void Paint(PaintedMesh mesh, in Dressing d, Color side)
        {
            mesh.Place(d.Position, d.Foot, d.Facing, d.Scale, d.Phase);
            float shade = 0.88f + 0.24f * d.Phase; // no two quite alike
            switch (d.Kind)
            {
                case DressingKind.Grass: Tuft(mesh, d.Phase, shade); break;
                case DressingKind.TallGrass: TallGrass(mesh, d.Phase, shade); break;
                case DressingKind.Flagstone: Slab(mesh, Stone * (0.86f * shade), 0.58f, 0.03f, d.Phase); break;
                case DressingKind.Plank: Plank(mesh, shade); break;
                case DressingKind.Petals: Petals(mesh, d.Phase); break;
                case DressingKind.Rubble: Rubble(mesh, d.Phase, shade); break;
                case DressingKind.Candles: Candles(mesh, d.Phase); break;
                case DressingKind.Lamp: Lamp(mesh); break;
                case DressingKind.Banner: Banner(mesh, d.Team == HollowCrown.Sim.Units.TeamId.Neutral ? Cloth : side, d.Phase); break;
                case DressingKind.Merlon: Merlon(mesh, shade); break;
                case DressingKind.Raven: Raven(mesh); break;
                case DressingKind.VigilCandle: Candle(mesh, Vector3.zero, 0.05f, 0.12f, d.Phase); break;
                case DressingKind.Chain: Chain(mesh); break;
                case DressingKind.Bones: Bones(mesh, d.Phase); break;
                case DressingKind.Tree: Tree(mesh, d.Phase, shade); break;
                case DressingKind.Arch: Arch(mesh, d.Phase, shade); break;
                default: throw new ArgumentOutOfRangeException(nameof(d), d.Kind.ToString());
            }
        }

        /// <summary>A number from 0 to 1 that is always the same for the same thing and part.</summary>
        internal static float Chance(float phase, int part)
        {
            float x = Mathf.Sin(phase * 127.1f + part * 311.7f) * 43758.5453f;
            return x - Mathf.Floor(x);
        }

        private static Vector3 Around(float turn, float radius, float up = 0f) =>
            new Vector3(Mathf.Cos(turn * 2f * Mathf.PI) * radius, up, Mathf.Sin(turn * 2f * Mathf.PI) * radius);

        private static void Tuft(PaintedMesh mesh, float phase, float shade)
        {
            mesh.Moving(PaintedMotion.Wind, 0.18f, 0f);
            for (int b = 0; b < 6; b++)
            {
                float turn = b / 6f + phase, lean = 0.06f + 0.12f * Chance(phase, b), height = 0.11f + 0.09f * Chance(phase, b + 9);
                Vector3 foot = Around(turn, 0.05f), side = Around(turn + 0.25f, 0.022f);
                mesh.Colour = Color.Lerp(DeadGrass, HedgeTip, Chance(phase, b + 20)) * (0.8f * shade);
                mesh.Triangle(foot - side, foot + side, Around(turn, 0.05f + lean, height));
            }
        }

        private static void TallGrass(PaintedMesh mesh, float phase, float shade)
        {
            mesh.Moving(PaintedMotion.Wind, 0.16f, 0f);
            const int blades = 13;
            for (int b = 0; b < blades; b++)
            {
                float turn = b * 0.381966f + phase, outward = 0.34f * Mathf.Sqrt((b + 0.5f) / blades), height = 0.55f + 0.3f * Chance(phase, b);
                Vector3 foot = Around(turn, outward), side = Around(Chance(phase, b + 30), 0.045f);
                Vector3 bend = Around(turn, 0.05f + 0.10f * Chance(phase, b + 60));
                Vector3 knee = foot + bend * 0.4f + new Vector3(0f, height * 0.55f, 0f), tip = foot + bend * 1.6f + new Vector3(0f, height, 0f);
                mesh.Colour = Hedge * (0.75f * shade);
                mesh.Quad(foot - side, foot + side, knee + side * 0.8f, knee - side * 0.8f);
                mesh.Colour = Color.Lerp(Hedge, HedgeTip, 0.35f + 0.4f * Chance(phase, b + 90)) * shade;
                mesh.Triangle(knee - side * 0.8f, knee + side * 0.8f, tip);
            }
        }

        /// <summary>A worn stone lying flat, with six uneven corners and a dark rim.</summary>
        private static void Slab(PaintedMesh mesh, Color colour, float radius, float height, float phase)
        {
            const int corners = 6;
            Vector3 Corner(int i, float grow, float up) => Around((i % corners + 0.5f * Chance(phase, i % corners)) / corners, radius * grow * (0.82f + 0.18f * Chance(phase, i % corners + 11)), up);
            for (int i = 0; i < corners; i++)
            {
                mesh.Colour = colour;
                mesh.Triangle(new Vector3(0f, height, 0f), Corner(i, 0.94f, height), Corner(i + 1, 0.94f, height));
                mesh.Colour = colour * 0.62f;
                mesh.Quad(Corner(i, 0.94f, height), Corner(i, 1f, 0f), Corner(i + 1, 1f, 0f), Corner(i + 1, 0.94f, height));
            }
        }

        private static void Plank(PaintedMesh mesh, float shade)
        {
            mesh.Colour = Color.Lerp(Wood, WoodPale, shade - 0.6f) * shade;
            mesh.Box(Vector3.zero, 4.4f, 0.04f, 0.62f);
            mesh.Colour = Iron * 0.8f;
            mesh.Ring(new Vector3(-1.9f, 0.045f, 0f), 0f, 0.05f, 5);
            mesh.Ring(new Vector3(1.9f, 0.045f, 0f), 0f, 0.05f, 5);
        }

        private static void Petals(PaintedMesh mesh, float phase)
        {
            for (int p = 0; p < 9; p++)
            {
                Vector3 at = Around(Chance(phase, p), 0.6f * Mathf.Sqrt(Chance(phase, p + 20)), 0.018f + 0.0003f * p), along = Around(Chance(phase, p + 40), 0.07f), side = Around(Chance(phase, p + 40) + 0.25f, 0.04f);
                mesh.Colour = Color.Lerp(Rose, Wax, 0.5f * Chance(phase, p + 60)) * 0.95f;
                mesh.Quad(at - along, at + side, at + along, at - side);
            }
        }

        private static void Rubble(PaintedMesh mesh, float phase, float shade)
        {
            for (int s = 0; s < 4; s++)
            {
                float size = 0.09f + 0.16f * Chance(phase, s);
                mesh.Colour = Color.Lerp(StoneDark, Stone, Chance(phase, s + 5)) * shade;
                mesh.Box(new Vector3((s - 1.5f) * 0.24f, 0f, 0.1f * Chance(phase, s + 9)), size * 1.4f, Mathf.Min(0.2f, size * 0.8f), size, 90f * Chance(phase, s + 14));
            }
        }

        /// <summary>A stub of wax with its flame.</summary>
        public static void Candle(PaintedMesh mesh, Vector3 foot, float radius, float height, float phase)
        {
            mesh.Still();
            mesh.Colour = Wax * 0.95f;
            Vector3 top = foot + new Vector3(0f, height, 0f);
            mesh.Bar(foot, top, radius * 1.25f, radius, 6);
            mesh.Colour = Color.Lerp(Wax, Candlelight, 0.35f);
            mesh.Ring(foot + new Vector3(0f, 0.012f, 0f), 0f, radius * 2.1f, 7); // run down
            Fire(mesh, top, radius * 0.9f, 0.08f);
        }

        /// <summary>A flame of several tongues, paler within, so that it is one from above too.</summary>
        public static void Fire(PaintedMesh mesh, Vector3 foot, float radius, float height)
        {
            mesh.Glow = 1f;
            if (radius > 0.2f)
            {
                float phase = mesh.Phase;
                const int tongues = 6;
                mesh.Moving(PaintedMotion.Flame, 0.09f, foot.y);
                for (int t = 0; t < tongues; t++)
                {
                    float turn = t / (float)tongues, tall = height * (0.55f + 0.3f * Chance(turn + 0.1f, t));
                    mesh.Phase = phase + turn * 2.3f; // each licks by itself
                    mesh.Colour = Candlelight * (t % 2 == 0 ? 0.92f : 0.78f);
                    mesh.Bar(foot + Around(turn, radius * 0.62f), foot + Around(turn + 0.05f, radius * 0.95f, tall), radius * 0.34f, 0f, 4);
                }
                mesh.Phase = phase;
                mesh.Colour = Flame;
                mesh.Bar(foot, foot + new Vector3(0f, height, 0f), radius * 0.6f, 0f, 5);
            }
            else
            {
                Vector3 belly = foot + new Vector3(0f, height * 0.35f, 0f);
                mesh.Moving(PaintedMotion.Flame, 0.22f, foot.y);
                mesh.Colour = Flame;
                mesh.Bar(foot, belly, radius * 0.4f, radius, 5);
                mesh.Colour = Candlelight;
                mesh.Bar(belly, foot + new Vector3(0f, height, 0f), radius, 0f, 5);
            }
            mesh.Still();
        }

        private static void Candles(PaintedMesh mesh, float phase)
        {
            Candle(mesh, new Vector3(-0.17f, 0f, 0.02f), 0.055f, 0.30f, phase);
            Candle(mesh, new Vector3(0.02f, 0f, 0.05f), 0.065f, 0.16f + 0.08f * phase, phase);
            Candle(mesh, new Vector3(0.19f, 0f, 0f), 0.05f, 0.22f, phase);
            Candle(mesh, new Vector3(0.09f, 0f, 0.16f), 0.045f, 0.09f, phase);
        }

        /// <summary>A caged flame on an iron arm: hollow, with the light inside.</summary>
        private static void Lamp(PaintedMesh mesh)
        {
            mesh.Colour = Iron;
            mesh.Bar(new Vector3(0f, 0.5f, -0.1f), new Vector3(0f, 0.52f, 0.34f), 0.025f, 0.02f, 4);
            mesh.Bar(new Vector3(0f, 0.2f, -0.1f), new Vector3(0f, 0.5f, 0.2f), 0.02f, 0.015f, 4);
            var hang = new Vector3(0f, 0f, 0.32f);
            mesh.Bar(hang + new Vector3(0f, 0.42f, 0f), hang + new Vector3(0f, 0.55f, 0f), 0.16f, 0f, 6);
            mesh.Bar(hang, hang + new Vector3(0f, 0.05f, 0f), 0.1f, 0.13f, 6);
            for (int b = 0; b < 6; b++) mesh.Bar(hang + Around(b / 6f, 0.13f, 0.05f), hang + Around(b / 6f, 0.13f, 0.42f), 0.014f, 0.014f, 3);
            Fire(mesh, hang + new Vector3(0f, 0.08f, 0f), 0.08f, 0.26f);
        }

        /// <summary>Cloth down a wall from its rod, torn below, with the hollow crown's ring on it.</summary>
        private static void Banner(PaintedMesh mesh, Color cloth, float phase)
        {
            const float top = 1.62f, half = 0.42f;
            mesh.Colour = Wood;
            mesh.Bar(new Vector3(-0.55f, top, 0.06f), new Vector3(0.55f, top, 0.06f), 0.03f, 0.03f, 5);
            mesh.Moving(PaintedMotion.Wind, 0.075f, top);
            const int rows = 6, strips = 4;
            float Fold(int strip) => 0.05f + 0.035f * (strip % 2);
            for (int s = 0; s < strips; s++)
            {
                float x0 = -half + 2f * half * s / strips, x1 = x0 + 2f * half / strips, end = 0.08f + 0.3f * Chance(phase, s);
                for (int r = 0; r < rows; r++)
                {
                    float y0 = Mathf.Lerp(top, end, r / (float)rows), y1 = Mathf.Lerp(top, end, (r + 1f) / rows);
                    mesh.Colour = cloth * ((s % 2 == 0 ? 0.92f : 0.78f) * (1f - 0.06f * r));
                    if (r < rows - 1) mesh.Quad(new Vector3(x0, y0, Fold(s)), new Vector3(x1, y0, Fold(s + 1)), new Vector3(x1, y1, Fold(s + 1)), new Vector3(x0, y1, Fold(s)));
                    else mesh.Triangle(new Vector3(x0, y0, Fold(s)), new Vector3(x1, y0, Fold(s + 1)), new Vector3((x0 + x1) * 0.5f, y1, Fold(s)));
                }
            }
            mesh.Colour = Color.Lerp(cloth, Bone, 0.75f);
            var middle = new Vector3(0f, 1.1f, 0.1f);
            for (int i = 0; i < 9; i++) // a ring with a piece missing: the crown is cracked
            {
                float a = (i + 0.9f) / 10f * 2f * Mathf.PI, b = (i + 1.9f) / 10f * 2f * Mathf.PI;
                Vector3 p = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f), q = new Vector3(Mathf.Sin(b), Mathf.Cos(b), 0f);
                mesh.Quad(middle + p * 0.15f, middle + p * 0.21f, middle + q * 0.21f, middle + q * 0.15f);
            }
        }

        private static void Merlon(PaintedMesh mesh, float shade)
        {
            mesh.Colour = Stone * (0.94f * shade);
            mesh.Box(Vector3.zero, 0.72f, 0.42f, 0.5f);
            mesh.Colour = Stone * (1.08f * shade);
            mesh.Box(new Vector3(0f, 0.42f, 0f), 0.8f, 0.08f, 0.58f);
        }

        private static void Raven(PaintedMesh mesh)
        {
            mesh.Colour = Feather;
            mesh.Bar(new Vector3(0f, 0.08f, -0.14f), new Vector3(0f, 0.16f, 0.06f), 0.03f, 0.075f, 5);
            mesh.Quad(new Vector3(-0.035f, 0.09f, -0.12f), new Vector3(0.035f, 0.09f, -0.12f), new Vector3(0.05f, 0.06f, -0.27f), new Vector3(-0.05f, 0.06f, -0.27f));
            mesh.Colour = Iron;
            mesh.Bar(new Vector3(-0.03f, 0f, 0.01f), new Vector3(-0.03f, 0.1f, 0f), 0.008f, 0.008f, 3);
            mesh.Bar(new Vector3(0.03f, 0f, 0.01f), new Vector3(0.03f, 0.1f, 0f), 0.008f, 0.008f, 3);
            mesh.Moving(PaintedMotion.Bird, 0.9f, 0.1f); // only what is above the breast goes down
            mesh.Colour = Feather * 1.25f;
            mesh.Bar(new Vector3(0f, 0.16f, 0.07f), new Vector3(0f, 0.27f, 0.13f), 0.06f, 0.035f, 5);
            mesh.Colour = Hex(0x55524A);
            mesh.Bar(new Vector3(0f, 0.24f, 0.14f), new Vector3(0f, 0.22f, 0.23f), 0.018f, 0f, 4);
        }

        private static void Chain(PaintedMesh mesh)
        {
            for (int l = 0; l < 6; l++)
            {
                mesh.Colour = Iron * (l % 2 == 0 ? 1.25f : 0.95f);
                var at = new Vector3((l - 2.5f) * 0.24f, 0.035f, 0.05f * Mathf.Sin(l * 1.7f));
                if (l % 2 == 0) mesh.Ring(at, 0.075f, 0.15f, 7);
                else mesh.Bar(at - new Vector3(0.13f, 0f, 0f), at + new Vector3(0.13f, 0f, 0f), 0.03f, 0.03f, 4);
            }
        }

        private static void Bones(PaintedMesh mesh, float phase)
        {
            for (int b = 0; b < 3; b++)
            {
                mesh.Colour = Bone * (0.72f + 0.2f * Chance(phase, b));
                float turn = Chance(phase, b + 5);
                Vector3 middle = Around(b / 3f, 0.16f, 0.035f), along = Around(turn, 0.17f);
                mesh.Bar(middle - along, middle + along, 0.028f, 0.02f, 4);
                mesh.Bar(middle + along * 0.9f, middle + along * 1.15f, 0.045f, 0.035f, 4);
            }
        }

        /// <summary>A bare tree of the queen's; some still bear a few roses.</summary>
        private static void Tree(PaintedMesh mesh, float phase, float shade)
        {
            mesh.Colour = Wood * (0.7f * shade);
            var fork = new Vector3(0.25f * (Chance(phase, 1) - 0.5f), 2f, 0.25f * (Chance(phase, 2) - 0.5f));
            mesh.Bar(Vector3.zero, fork, 0.24f, 0.15f, 6);
            bool blooms = Chance(phase, 3) < 0.55f;
            for (int b = 0; b < 5; b++)
            {
                float turn = b / 5f + 0.1f * Chance(phase, b + 10);
                Vector3 elbow = fork + Around(turn, 0.9f, 0.8f + 0.5f * Chance(phase, b + 20)), tip = elbow + Around(turn + 0.12f, 0.55f, 0.9f + 0.6f * Chance(phase, b + 30));
                mesh.Colour = Wood * (0.7f * shade);
                mesh.Bar(fork, elbow, 0.11f, 0.06f, 5);
                mesh.Bar(elbow, tip, 0.06f, 0f, 4);
                if (!blooms) continue;
                mesh.Colour = Color.Lerp(Rose, StoneDark, 0.25f + 0.3f * Chance(phase, b + 40)) * 0.8f;
                mesh.Bar(elbow - new Vector3(0f, 0.15f, 0f), elbow + new Vector3(0f, 0.35f, 0f), 0.3f, 0.55f, 6);
                mesh.Bar(elbow + new Vector3(0f, 0.35f, 0f), elbow + new Vector3(0f, 0.95f, 0f), 0.55f, 0f, 6);
            }
        }

        /// <summary>What still stands of a hall: two pillars, a broken arch, a window with somebody's light in it.</summary>
        private static void Arch(PaintedMesh mesh, float phase, float shade)
        {
            Color stone = StoneDark * (0.85f * shade);
            mesh.Colour = stone;
            mesh.Box(new Vector3(-1.5f, 0f, 0f), 0.8f, 3.6f, 0.9f);
            mesh.Box(new Vector3(1.5f, 0f, 0f), 0.8f, 3.6f, 0.9f);
            int stones = 5 + (int)(4f * Chance(phase, 1)); // of nine: it has a gap
            for (int s = 0; s < stones; s++)
            {
                float a = Mathf.PI * s / 9f, b = Mathf.PI * (s + 1f) / 9f;
                Vector3 In(float t, float r, float z) => new Vector3(-Mathf.Cos(t) * r, 3.6f + Mathf.Sin(t) * r, z);
                mesh.Colour = stone * (s % 2 == 0 ? 1.05f : 0.92f);
                mesh.Quad(In(a, 1.1f, -0.45f), In(a, 1.9f, -0.45f), In(b, 1.9f, -0.45f), In(b, 1.1f, -0.45f));
                mesh.Quad(In(a, 1.1f, 0.45f), In(a, 1.9f, 0.45f), In(b, 1.9f, 0.45f), In(b, 1.1f, 0.45f));
                mesh.Quad(In(a, 1.9f, -0.45f), In(a, 1.9f, 0.45f), In(b, 1.9f, 0.45f), In(b, 1.9f, -0.45f));
                mesh.Quad(In(a, 1.1f, -0.45f), In(a, 1.1f, 0.45f), In(b, 1.1f, 0.45f), In(b, 1.1f, -0.45f));
            }
            if (Chance(phase, 2) > 0.45f) return;
            mesh.Colour = Candlelight * 0.75f;
            mesh.Glow = 1f;
            mesh.Quad(new Vector3(-1.62f, 1.6f, 0.46f), new Vector3(-1.38f, 1.6f, 0.46f), new Vector3(-1.38f, 2.4f, 0.46f), new Vector3(-1.62f, 2.4f, 0.46f));
            mesh.Still();
        }
    }
}
