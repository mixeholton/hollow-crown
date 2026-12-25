using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>The sixth five of the forty (docs/BLUEPRINT.md §13), and Beatrice's loaf.</summary>
    public static partial class BodyShapes
    {
        /// <summary>The Cooper: he wears a cask, hoops and all, with the bung over his heart, and a mallet.</summary>
        private static void Cuthbert(PaintedMesh mesh, Color side)
        {
            Color oak = PalaceProps.Hex(0xA27C50), shirt = PalaceProps.Hex(0x6A6250);
            Person(mesh, shirt, Wood * 0.6f, 0.36f, 0.42f, side);
            Staves(mesh, oak, 0f, 0.36f, 0f, 0.4f, 1.02f);
            Shine(mesh, side, () => mesh.Bar(V(0f, 0.84f, 0f), V(0f, 0.9f, 0f), 0.505f, 0.505f, 14));
            mesh.Colour = Wood * 0.6f;
            mesh.Bar(V(0f, 1.02f, 0.44f), V(0f, 1.02f, 0.55f), 0.07f, 0.055f, 8);
            Shine(mesh, Ember, () => mesh.Bar(V(0f, 0.96f, 0.5f), V(0f, 0.72f, 0.51f), 0.022f, 0.012f, 5)); // it leaks light
            mesh.Colour = shirt;
            mesh.Bar(V(0f, 1.38f, 0f), V(0f, 1.52f, 0f), 0.25f, 0.18f, 10);
            Eyes(mesh, 0.06f, 1.64f, 0.165f, 0.032f);
            mesh.Colour = Wood * 0.75f; // a tub for a cap
            mesh.Bar(V(0f, 1.74f, -0.01f), V(0f, 1.92f, -0.02f), 0.21f, 0.24f, 12);
            mesh.Colour = Iron * 1.3f;
            mesh.Bar(V(0f, 1.79f, -0.01f), V(0f, 1.83f, -0.01f), 0.235f, 0.24f, 12);
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.56f, 0.6f, 0.14f), V(0.56f, 1.34f, 0.4f), 0.033f, 0.033f, 6);
                mesh.Colour = oak * 0.75f;
                mesh.Bar(V(0.56f, 1.42f, 0.2f), V(0.56f, 1.25f, 0.62f), 0.15f, 0.15f, 9);
                mesh.Colour = Iron * 1.3f;
                mesh.Bar(V(0.56f, 1.4f, 0.24f), V(0.56f, 1.385f, 0.28f), 0.165f, 0.165f, 9);
                mesh.Bar(V(0.56f, 1.285f, 0.54f), V(0.56f, 1.27f, 0.58f), 0.165f, 0.165f, 9);
            });
        }

        /// <summary>A cask of staves standing on its end, narrower above and below, bound with three hoops.</summary>
        private static void Staves(PaintedMesh mesh, Color oak, float x, float y, float z, float radius, float height)
        {
            const int staves = 14;
            float[] at = { 0f, 0.22f, 0.5f, 0.78f, 1f }, wide = { 0.86f, 1.08f, 1.18f, 1.08f, 0.86f };
            for (int ring = 0; ring + 1 < at.Length; ring++)
                for (int i = 0; i < staves; i++)
                {
                    mesh.Colour = i % 2 == 0 ? oak : oak * 0.84f;
                    Vector3 low = V(x, y + height * at[ring], z), high = V(x, y + height * at[ring + 1], z);
                    mesh.Quad(low + Around(i / (float)staves, radius * wide[ring], 0f), low + Around((i + 1f) / staves, radius * wide[ring], 0f),
                        high + Around((i + 1f) / staves, radius * wide[ring + 1], 0f), high + Around(i / (float)staves, radius * wide[ring + 1], 0f));
                    mesh.Quad(low + Around((i + 1f) / staves, radius * wide[ring], 0f), low + Around(i / (float)staves, radius * wide[ring], 0f),
                        high + Around(i / (float)staves, radius * wide[ring + 1], 0f), high + Around((i + 1f) / staves, radius * wide[ring + 1], 0f));
                }
            mesh.Colour = Iron * 1.3f;
            foreach (float hoop in new[] { 0.1f, 0.24f, 0.76f, 0.9f })
            {
                float r = radius * (hoop > 0.2f && hoop < 0.8f ? 1.13f : 1.0f);
                mesh.Bar(V(x, y + height * hoop - 0.025f, z), V(x, y + height * hoop + 0.025f, z), r, r, staves);
            }
        }

        /// <summary>The Ploughman: a smock and a wide straw hat, a yoke across his shoulders, the share of a plough in his hands.</summary>
        private static void Dunstan(PaintedMesh mesh, Color side)
        {
            Color smock = PalaceProps.Hex(0x7C7058), earth = PalaceProps.Hex(0x5E4630), straw = PalaceProps.Hex(0xBCA05E);
            Person(mesh, smock, earth, 0.42f, 0.32f, side);
            Eyes(mesh, 0.06f, 1.6f, 0.165f, 0.03f);
            mesh.Colour = straw;
            mesh.Bar(V(0f, 1.7f, 0f), V(0f, 1.74f, 0f), 0.44f, 0.38f, 14);
            mesh.Bar(V(0f, 1.74f, 0f), V(0f, 1.9f, -0.02f), 0.2f, 0.15f, 10);
            mesh.Colour = earth;
            mesh.Bar(V(0f, 1.745f, 0f), V(0f, 1.785f, 0f), 0.212f, 0.206f, 10);
            mesh.Colour = Wood * 0.9f; // the yoke
            mesh.Bar(V(-0.74f, 1.36f, -0.1f), V(-0.3f, 1.47f, -0.12f), 0.05f, 0.075f, 7);
            mesh.Bar(V(-0.3f, 1.47f, -0.12f), V(0.3f, 1.47f, -0.12f), 0.075f, 0.075f, 7);
            mesh.Bar(V(0.3f, 1.47f, -0.12f), V(0.74f, 1.36f, -0.1f), 0.075f, 0.05f, 7);
            mesh.Colour = Iron * 1.2f;
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Bar(V(0.68f * s, 1.36f, -0.1f), V(0.68f * s, 0.98f, -0.1f), 0.014f, 0.014f, 4);
                mesh.Bar(V(0.68f * s, 1.0f, -0.1f), V(0.68f * s, 0.8f, -0.1f), 0.07f, 0.09f, 7);
                Shine(mesh, Ember, () => mesh.Bar(V(0.68f * s, 0.86f, -0.1f), V(0.68f * s, 0.93f, -0.1f), 0.092f, 0.085f, 7)); // a lantern at each end
            }
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.4f, 1.12f, 0.02f), V(0.42f, 0.42f, 0.62f), 0.04f, 0.045f, 6);
                mesh.Bar(V(0.22f, 1.14f, 0.04f), V(0.4f, 0.6f, 0.48f), 0.03f, 0.035f, 6);
                mesh.Colour = Steel;
                Vector3 heel = V(0.42f, 0.46f, 0.56f), tip = V(0.42f, 0.1f, 1.02f), wing = V(0.72f, 0.5f, 0.6f), edge = V(0.3f, 0.2f, 0.6f);
                mesh.Triangle(heel, wing, tip);
                mesh.Triangle(tip, wing, heel);
                mesh.Triangle(heel, tip, edge);
                mesh.Triangle(edge, tip, heel);
                mesh.Colour = Steel * 0.7f;
                mesh.Bar(V(0.42f, 0.56f, 0.52f), V(0.42f, 0.14f, 0.94f), 0.03f, 0.02f, 5);
            });
        }

        /// <summary>The Organist: a black gown, a collar of organ pipes that stands about her head, and light in the mouth of each.</summary>
        private static void Cecily(PaintedMesh mesh, Color side)
        {
            Color gown = PalaceProps.Hex(0x3E3A46), tin = PalaceProps.Hex(0xC8BE9C);
            Person(mesh, gown, gown * 0.7f, 0.42f, 0.23f, side);
            Eyes(mesh, 0.055f, 1.61f, 0.155f, 0.028f);
            mesh.Colour = gown * 1.4f;
            mesh.Bar(V(0f, 1.66f, -0.02f), V(0f, 1.8f, -0.05f), 0.19f, 0.12f, 9);
            for (int i = -4; i <= 4; i++) // the longest in the middle, behind her head
            {
                float x = 0.105f * i, z = -0.27f + 0.012f * i * i, top = 2.17f - 0.08f * Mathf.Abs(i);
                mesh.Colour = i % 2 == 0 ? tin : tin * 0.82f;
                mesh.Bar(V(x * 0.8f, 1.06f, z), V(x * 0.85f, 1.2f, z), 0.012f, 0.045f, 7);
                mesh.Bar(V(x * 0.85f, 1.2f, z), V(x, top, z), 0.045f, 0.045f, 7);
                Shine(mesh, Ember, () => mesh.Box(V(x * 0.87f, 1.26f, z - 0.042f), 0.045f, 0.03f, 0.012f));
                mesh.Colour = PalaceProps.Hex(0x14101A);
                mesh.Bar(V(x, top, z), V(x, top + 0.006f, z), 0.034f, 0.034f, 7);
            }
            mesh.Colour = PalaceProps.Bone; // a row of keys down the front of the gown
            for (int key = 0; key < 7; key++) mesh.Box(V(0f, 0.42f + 0.1f * key, 0.37f - 0.022f * key), 0.17f, 0.075f, 0.035f);
            mesh.Colour = PalaceProps.Hex(0x14101A);
            for (int key = 0; key < 6; key++) mesh.Box(V(-0.035f, 0.49f + 0.1f * key, 0.385f - 0.022f * key), 0.1f, 0.035f, 0.03f);
            Held(mesh, () =>
            {
                for (int p = 0; p < 3; p++) // three small pipes to play from her hand
                {
                    mesh.Colour = tin * (1.1f - 0.12f * p);
                    mesh.Bar(V(0.36f + 0.075f * p, 0.92f, 0.34f), V(0.36f + 0.075f * p, 1.42f - 0.1f * p, 0.4f), 0.032f, 0.032f, 7);
                    Shine(mesh, Ember, () => mesh.Box(V(0.36f + 0.075f * p, 1.0f, 0.375f), 0.035f, 0.025f, 0.015f));
                }
                mesh.Colour = Wood;
                mesh.Box(V(0.435f, 0.9f, 0.34f), 0.25f, 0.06f, 0.09f);
            });
        }

        /// <summary>The Tinker: small under a pack of pans and kettles that clatters behind her, a nail gun of brass and bellows.</summary>
        private static void Tamsin(PaintedMesh mesh, Color side)
        {
            Color coat = PalaceProps.Hex(0x6A5A66), copper = PalaceProps.Hex(0xB87848), brass = PalaceProps.Hex(0xB89A5A);
            Person(mesh, coat, Wood * 0.6f, 0.31f, 0.23f, side);
            Eyes(mesh, 0.06f, 1.62f, 0.155f, 0.03f);
            mesh.Colour = copper; // a pan for a hat, its handle to the side
            mesh.Bar(V(0f, 1.74f, 0f), V(0f, 1.8f, 0f), 0.27f, 0.25f, 12);
            mesh.Bar(V(0f, 1.8f, 0f), V(0f, 1.85f, 0f), 0.25f, 0.12f, 12);
            mesh.Colour = Iron;
            mesh.Bar(V(-0.24f, 1.78f, 0f), V(-0.56f, 1.86f, -0.04f), 0.025f, 0.02f, 5);
            mesh.Colour = Wood * 0.9f; // the frame on her back
            mesh.Box(V(0f, 0.62f, -0.31f), 0.56f, 0.86f, 0.18f);
            mesh.Colour = side;
            mesh.Bar(V(-0.31f, 1.5f, -0.31f), V(0.31f, 1.5f, -0.31f), 0.1f, 0.1f, 8);
            Color[] metals = { copper, Iron * 1.5f, brass, copper * 0.8f, Steel };
            for (int i = 0; i < 5; i++)
            {
                float x = i % 2 == 0 ? -0.15f : 0.16f, y = 0.72f + 0.16f * i;
                mesh.Colour = metals[i];
                mesh.Bar(V(x, y, -0.4f), V(x, y, -0.47f), 0.13f - 0.01f * i, 0.11f - 0.01f * i, 10);
                mesh.Bar(V(x, y - 0.12f, -0.43f), V(x, y - 0.26f, -0.43f), 0.018f, 0.014f, 4);
            }
            mesh.Colour = brass; // a kettle at her side
            mesh.Bar(V(-0.36f, 0.74f, -0.14f), V(-0.36f, 0.92f, -0.14f), 0.12f, 0.09f, 9);
            mesh.Bar(V(-0.44f, 0.8f, -0.1f), V(-0.54f, 0.92f, -0.04f), 0.03f, 0.016f, 5);
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.34f, 0.98f, 0.04f), V(0.34f, 1.02f, 0.3f), 0.06f, 0.05f, 7);
                mesh.Colour = brass;
                mesh.Bar(V(0.34f, 1.02f, 0.3f), V(0.34f, 1.05f, 0.74f), 0.045f, 0.034f, 8);
                mesh.Bar(V(0.34f, 1.05f, 0.72f), V(0.34f, 1.052f, 0.78f), 0.055f, 0.055f, 8);
                mesh.Colour = copper;
                mesh.Bar(V(0.34f, 1.08f, 0.34f), V(0.34f, 1.24f, 0.32f), 0.08f, 0.09f, 9); // the hopper, full of nails
                mesh.Colour = Steel;
                for (int n = 0; n < 5; n++) mesh.Bar(V(0.3f + 0.02f * n, 1.22f, 0.3f + 0.015f * (n % 2)), V(0.28f + 0.03f * n, 1.33f, 0.28f + 0.03f * (n % 2)), 0.008f, 0.014f, 4);
                Shine(mesh, Ember, () => mesh.Bar(V(0.34f, 1.052f, 0.775f), V(0.34f, 1.053f, 0.79f), 0.03f, 0.03f, 7));
            });
        }

        /// <summary>The Baker: round and floured, the mouth of an oven alight in her middle, a tall soft cap, a peel with a loaf on it.</summary>
        private static void Beatrice(PaintedMesh mesh, Color side)
        {
            Color dress = PalaceProps.Hex(0x8A6A54), flour = PalaceProps.Hex(0xDCD2B8), brick = PalaceProps.Hex(0x8C5C44);
            Person(mesh, dress, dress * 0.7f, 0.46f, 0.32f, side);
            Apron(mesh, 0.2f, 0.42f, 0.47f);
            for (int i = 0; i < 9; i++) // the oven's arch
            {
                float turn = Mathf.PI * i / 8f;
                mesh.Colour = i % 2 == 0 ? brick : brick * 0.8f;
                mesh.Box(V(0.19f * Mathf.Cos(turn), 0.82f + 0.17f * Mathf.Sin(turn), 0.42f), 0.085f, 0.085f, 0.07f);
            }
            Shine(mesh, Ember, () => mesh.Box(V(0f, 0.81f, 0.405f), 0.28f, 0.13f, 0.05f));
            Eyes(mesh, 0.065f, 1.6f, 0.17f, 0.032f);
            mesh.Colour = flour;
            mesh.Bar(V(0f, 1.7f, 0f), V(0f, 1.8f, 0f), 0.2f, 0.19f, 11);
            mesh.Bar(V(0f, 1.8f, 0f), V(0f, 1.9f, -0.01f), 0.19f, 0.28f, 11);
            mesh.Bar(V(0f, 1.9f, -0.01f), V(0f, 2.02f, -0.03f), 0.28f, 0.14f, 11);
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Colour = flour; // rolled sleeves, white to the elbow
                mesh.Bar(V(0.42f * s, 1.12f, 0.03f), V(0.45f * s, 0.86f, 0.12f), 0.1f, 0.085f, 8);
            }
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.48f, 0.3f, 0.12f), V(0.48f, 1.42f, 0.32f), 0.028f, 0.028f, 6);
                mesh.Colour = Wood * 1.3f;
                mesh.Box(V(0.48f, 1.4f, 0.34f), 0.36f, 0.44f, 0.035f);
                Bun(mesh, V(0.48f, 1.62f, 0.4f), 0.13f, 0.1f);
            });
        }

        /// <summary>A round loaf, crossed on top.</summary>
        private static void Bun(PaintedMesh mesh, Vector3 at, float radius, float height)
        {
            Color crust = PalaceProps.Hex(0xC8965A);
            mesh.Colour = crust * 0.8f;
            mesh.Bar(at, at + V(0f, height * 0.4f, 0f), radius * 0.92f, radius, 11);
            mesh.Colour = crust;
            mesh.Bar(at + V(0f, height * 0.4f, 0f), at + V(0f, height * 0.8f, 0f), radius, radius * 0.72f, 11);
            mesh.Bar(at + V(0f, height * 0.8f, 0f), at + V(0f, height, 0f), radius * 0.72f, radius * 0.2f, 11);
            mesh.Colour = PalaceProps.Hex(0xEAD9B0);
            mesh.Box(at + V(0f, height * 0.94f, 0f), radius * 1.1f, height * 0.1f, radius * 0.16f);
            mesh.Box(at + V(0f, height * 0.94f, 0f), radius * 0.16f, height * 0.1f, radius * 1.1f);
        }

        /// <summary>What Beatrice sets down: a loaf on a cloth of her side's colour, warm enough to glow at the edge.</summary>
        private static void Loaf(PaintedMesh mesh, Color side)
        {
            Shine(mesh, side, () =>
            {
                mesh.Quad(V(-0.36f, 0.03f, -0.3f), V(-0.3f, 0.03f, 0.36f), V(0.36f, 0.03f, 0.3f), V(0.3f, 0.03f, -0.36f));
            });
            Shine(mesh, Ember, () => mesh.Bar(V(0f, 0.035f, 0f), V(0f, 0.05f, 0f), 0.26f, 0.25f, 12));
            Bun(mesh, V(0f, 0.05f, 0f), 0.24f, 0.24f);
            mesh.Colour = side; // a band baked round it
            mesh.Bar(V(0f, 0.13f, 0f), V(0f, 0.18f, 0f), 0.275f, 0.25f, 12);
        }
    }
}
