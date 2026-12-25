using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>The third five of the forty (docs/BLUEPRINT.md §13).</summary>
    public static partial class BodyShapes
    {
        /// <summary>The Miller: broad and floury, a sack for a hood, a small millstone on a haft.</summary>
        private static void Wat(PaintedMesh mesh, Color side)
        {
            Color flour = PalaceProps.Hex(0xCFC4A6), stone = PalaceProps.Hex(0x9A9283);
            Person(mesh, flour * 0.85f, Wool, 0.43f, 0.38f, side);
            mesh.Colour = flour;
            mesh.Bar(V(0f, 1.44f, -0.05f), V(0f, 1.68f, -0.04f), 0.26f, 0.2f, 9);
            mesh.Bar(V(0f, 1.68f, -0.04f), V(0f, 1.86f, -0.1f), 0.2f, 0.05f, 9);
            Apron(mesh, 0.22f, 0.43f, 0.46f);
            mesh.Colour = Wood * 0.8f;
            mesh.Bar(V(0f, 0.96f, 0f), V(0f, 1.02f, 0f), 0.3f, 0.3f, 10);
            mesh.Colour = flour * 1.1f; // a full sack on his shoulder
            mesh.Bar(V(-0.44f, 1.42f, -0.24f), V(-0.4f, 1.5f, 0.02f), 0.12f, 0.17f, 8);
            mesh.Bar(V(-0.4f, 1.5f, 0.02f), V(-0.38f, 1.44f, 0.26f), 0.17f, 0.08f, 8);
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.5f, 0.45f, 0.26f), V(0.5f, 1.62f, 0.34f), 0.035f, 0.035f, 6);
                mesh.Colour = stone;
                mesh.Bar(V(0.38f, 1.62f, 0.34f), V(0.62f, 1.62f, 0.34f), 0.27f, 0.27f, 12);
                mesh.Colour = stone * 0.6f;
                mesh.Bar(V(0.36f, 1.62f, 0.34f), V(0.64f, 1.62f, 0.34f), 0.07f, 0.07f, 6);
            });
        }

        /// <summary>The Chimney Sweep: thin and black from top to toe but for the eyes, a tall hat, a round brush on a long rod over the shoulder.</summary>
        private static void Corvin(PaintedMesh mesh, Color side)
        {
            Color soot = PalaceProps.Hex(0x3A3638), ash = PalaceProps.Hex(0x6E6763);
            Person(mesh, soot, soot * 0.8f, 0.27f, 0.22f, side);
            mesh.Colour = soot * 1.2f;
            mesh.Bar(V(0f, 1.7f, 0.02f), V(0f, 1.73f, 0.02f), 0.23f, 0.22f, 10);
            mesh.Bar(V(0f, 1.73f, 0.02f), V(0.03f, 2.02f, -0.02f), 0.13f, 0.15f, 9);
            mesh.Colour = ash;
            mesh.Bar(V(0f, 1.74f, 0.02f), V(0.005f, 1.79f, 0.015f), 0.142f, 0.144f, 9);
            Eyes(mesh, 0.05f, 1.62f, 0.15f, 0.03f);
            mesh.Moving(PaintedMotion.Wind, 0.14f, 1.4f);
            mesh.Colour = ash * 0.8f; // a scarf's two ends
            mesh.Quad(V(-0.1f, 0.85f, -0.42f), V(-0.09f, 1.44f, -0.18f), V(0.02f, 1.44f, -0.18f), V(0.03f, 0.92f, -0.4f));
            mesh.Quad(V(0.06f, 1f, -0.36f), V(0.04f, 1.44f, -0.18f), V(0.13f, 1.44f, -0.16f), V(0.18f, 0.94f, -0.38f));
            mesh.Still();
            Held(mesh, () =>
            {
                mesh.Colour = Wood * 0.8f;
                mesh.Bar(V(0.3f, 0.82f, 0.42f), V(0.36f, 1.7f, -0.42f), 0.02f, 0.02f, 5);
                mesh.Colour = Iron;
                mesh.Bar(V(0.35f, 1.66f, -0.38f), V(0.375f, 1.8f, -0.51f), 0.05f, 0.05f, 6);
                const int hairs = 11;
                for (int h = 0; h < hairs; h++)
                {
                    mesh.Colour = soot * (h % 2 == 0 ? 1.5f : 1f);
                    float turn = h / (float)hairs * 2f * Mathf.PI;
                    Vector3 root = V(0.362f, 1.73f, -0.445f), out1 = V(Mathf.Cos(turn), Mathf.Sin(turn) * 0.7f, Mathf.Sin(turn) * 0.7f);
                    mesh.Bar(root, root + out1 * 0.27f, 0.045f, 0.02f, 4);
                }
            });
        }

        /// <summary>The Clockmaker: tidy, spectacled, a clock's face on his back like a shield, a pendulum on a chain.</summary>
        private static void Lambert(PaintedMesh mesh, Color side)
        {
            Color coat = PalaceProps.Hex(0x4F5A4C), brass = PalaceProps.Hex(0xB08D4C), dial = PalaceProps.Hex(0xE6DDC0);
            Person(mesh, coat, Wool * 0.7f, 0.31f, 0.25f, side);
            mesh.Colour = PalaceProps.Hex(0xC9C2B2); // white hair at the sides, none on top
            for (int s = -1; s <= 1; s += 2) mesh.Bar(V(0.11f * s, 1.58f, 0f), V(0.14f * s, 1.72f, -0.04f), 0.05f, 0.06f, 5);
            Shine(mesh, brass * 1.2f, () =>
            {
                for (int s = -1; s <= 1; s += 2) mesh.Bar(V(0.055f * s, 1.65f, 0.15f), V(0.055f * s, 1.65f, 0.175f), 0.042f, 0.042f, 8);
            });
            mesh.Colour = brass;
            mesh.Bar(V(0f, 1.2f, -0.28f), V(0f, 1.2f, -0.36f), 0.42f, 0.42f, 18);
            mesh.Colour = dial;
            mesh.Bar(V(0f, 1.2f, -0.35f), V(0f, 1.2f, -0.375f), 0.36f, 0.36f, 18);
            mesh.Colour = PalaceProps.Night;
            for (int h = 0; h < 12; h++)
            {
                float turn = h / 12f * 2f * Mathf.PI;
                mesh.Bar(ClockAt(turn, 0.27f), ClockAt(turn, 0.33f), 0.012f, 0.012f, 4);
            }
            mesh.Bar(ClockAt(0f, 0f), ClockAt(0.35f, 0.25f), 0.016f, 0.008f, 4);
            mesh.Bar(ClockAt(0f, 0f), ClockAt(2.2f, 0.17f), 0.02f, 0.012f, 4);
            Held(mesh, () =>
            {
                mesh.Colour = brass * 0.8f;
                mesh.Bar(V(0.33f, 0.98f, 0.32f), V(0.36f, 0.42f, 0.46f), 0.013f, 0.013f, 4);
                mesh.Colour = brass * 1.2f;
                mesh.Bar(V(0.36f, 0.34f, 0.43f), V(0.36f, 0.34f, 0.5f), 0.13f, 0.13f, 12);
                mesh.Colour = Iron;
                mesh.Bar(V(-0.34f, 0.98f, 0.3f), V(-0.34f, 1.02f, 0.52f), 0.02f, 0.02f, 5); // his key
                mesh.Bar(V(-0.42f, 1.02f, 0.54f), V(-0.26f, 1.02f, 0.54f), 0.035f, 0.035f, 5);
            });
        }

        private static Vector3 ClockAt(float turn, float far) => V(-Mathf.Sin(turn) * far, 1.2f + Mathf.Cos(turn) * far, -0.38f);

        /// <summary>The Fletcher: a goose feather in a small cap, a quiver as wide as a barrel, a bow with three heads on one string.</summary>
        private static void Piers(PaintedMesh mesh, Color side)
        {
            Color jerkin = PalaceProps.Hex(0x7C6A44), feather = PalaceProps.Hex(0xDDD6C4);
            Person(mesh, jerkin, Fur * 1.2f, 0.29f, 0.25f, side);
            mesh.Colour = jerkin * 0.7f;
            mesh.Bar(V(0f, 1.7f, 0.02f), V(0.02f, 1.84f, -0.04f), 0.16f, 0.06f, 8);
            mesh.Colour = feather;
            mesh.Quad(V(0.13f, 1.72f, 0.02f), V(0.11f, 1.82f, -0.02f), V(0.2f, 2.02f, -0.3f), V(0.24f, 1.9f, -0.26f));
            mesh.Quad(V(0.24f, 1.9f, -0.26f), V(0.2f, 2.02f, -0.3f), V(0.11f, 1.82f, -0.02f), V(0.13f, 1.72f, 0.02f));
            mesh.Colour = Wood;
            mesh.Bar(V(-0.06f, 0.75f, -0.3f), V(0.1f, 1.4f, -0.38f), 0.13f, 0.18f, 9);
            for (int a = 0; a < 7; a++)
            {
                float turn = a / 7f * 2f * Mathf.PI;
                Vector3 foot = V(0.1f + 0.11f * Mathf.Cos(turn), 1.36f, -0.38f + 0.11f * Mathf.Sin(turn)), top = foot + V(0.05f, 0.32f, -0.03f);
                mesh.Colour = Wood * 1.3f;
                mesh.Bar(foot, top, 0.012f, 0.012f, 4);
                mesh.Colour = a % 3 == 0 ? feather : a % 3 == 1 ? PalaceProps.Hex(0x9A5C48) : PalaceProps.Hex(0x7F8A74);
                mesh.Bar(top - V(0f, 0.12f, 0f), top, 0.04f, 0.025f, 3);
            }
            Held(mesh, () =>
            {
                mesh.Colour = Wood * 1.15f;
                Vector3 last = BowAt(-1f);
                for (int i = 1; i <= 8; i++)
                {
                    Vector3 next = BowAt(-1f + i * 0.25f);
                    mesh.Bar(last, next, 0.026f, 0.026f, 5);
                    last = next;
                }
                mesh.Colour = feather;
                mesh.Bar(BowAt(-1f), BowAt(1f), 0.006f, 0.006f, 3);
                Color[] heads = { Steel * 1.2f, PalaceProps.Hex(0x9A4F52), Wood * 1.5f };
                for (int h = 0; h < 3; h++)
                {
                    float x = 0.28f + 0.05f * (h - 1);
                    mesh.Colour = Wood * 1.3f;
                    mesh.Bar(V(x, 1.05f, 0.24f), V(x, 1.05f, 0.74f), 0.01f, 0.01f, 4);
                    mesh.Colour = heads[h];
                    if (h == 2) mesh.Bar(V(x, 1.05f, 0.74f), V(x, 1.05f, 0.82f), 0.03f, 0.035f, 5);
                    else mesh.Bar(V(x, 1.05f, 0.72f), V(x, 1.05f, h == 0 ? 0.92f : 0.86f), h == 0 ? 0.022f : 0.045f, 0f, 4);
                }
            });
        }

        /// <summary>The bow lies across: -1 one tip, 1 the other, bent forward in the middle.</summary>
        private static Vector3 BowAt(float t) => V(0.28f + 0.5f * t, 1.05f, 0.3f + 0.3f * (1f - t * t));

        /// <summary>The Draper: tall in many layers, a bolt of cloth across her back whose end trails after her, a pin as long as a sword.</summary>
        private static void Edith(PaintedMesh mesh, Color side)
        {
            Color plum = PalaceProps.Hex(0x6B4C68), cream = PalaceProps.Hex(0xD6C6AE), dusk = PalaceProps.Hex(0x43354A);
            Person(mesh, plum, dusk, 0.41f, 0.24f, side);
            mesh.Moving(PaintedMotion.Wind, 0.06f, 1.1f);
            for (int layer = 0; layer < 2; layer++)
            {
                mesh.Colour = layer == 0 ? cream * 0.9f : dusk * 1.3f;
                mesh.Bar(V(0f, 0.6f + 0.22f * layer, 0f), V(0f, 1f, 0f), 0.39f - 0.07f * layer, 0.215f + 0.01f * layer, 11);
            }
            mesh.Still();
            mesh.Colour = Fur;
            mesh.Bar(V(0f, 1.66f, -0.06f), V(0f, 1.86f, -0.1f), 0.13f, 0.09f, 8); // her hair, put up
            mesh.Colour = Steel * 1.3f;
            mesh.Bar(V(-0.17f, 1.84f, -0.08f), V(0.17f, 1.78f, -0.1f), 0.012f, 0.012f, 4);
            mesh.Colour = cream;
            mesh.Bar(V(-0.52f, 1.12f, -0.33f), V(0.46f, 1.38f, -0.33f), 0.14f, 0.14f, 10);
            mesh.Colour = Wood;
            mesh.Bar(V(-0.6f, 1.1f, -0.33f), V(0.54f, 1.4f, -0.33f), 0.04f, 0.04f, 6);
            mesh.Moving(PaintedMotion.Wind, 0.16f, 1.1f);
            mesh.Colour = cream * 0.92f;
            mesh.Quad(V(-0.38f, 0.22f, -0.66f), V(-0.32f, 1.1f, -0.46f), V(0.1f, 1.2f, -0.46f), V(0.04f, 0.3f, -0.7f));
            mesh.Quad(V(0.04f, 0.3f, -0.7f), V(0.1f, 1.2f, -0.46f), V(-0.32f, 1.1f, -0.46f), V(-0.38f, 0.22f, -0.66f));
            mesh.Still();
            Held(mesh, () =>
            {
                mesh.Colour = Steel * 1.3f;
                mesh.Bar(V(0.33f, 0.88f, 0.18f), V(0.33f, 1.12f, 1.02f), 0.02f, 0f, 5);
                mesh.Colour = PalaceProps.Bone;
                mesh.Bar(V(0.33f, 0.84f, 0.06f), V(0.33f, 0.89f, 0.2f), 0.055f, 0.05f, 7);
                mesh.Colour = dusk * 1.6f;
                mesh.Bar(V(-0.32f, 0.94f, 0.26f), V(-0.32f, 0.94f, 0.4f), 0.06f, 0.06f, 7); // a reel of thread
            });
        }
    }
}
