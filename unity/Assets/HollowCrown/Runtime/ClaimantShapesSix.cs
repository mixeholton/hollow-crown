using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>The fifth five of the forty (docs/BLUEPRINT.md §13), Wilmot's grave and Fulk's hawk.</summary>
    public static partial class BodyShapes
    {
        /// <summary>The Smith: a barrel of a man in scorched leather, a furnace door for a chest, a hammer too big for a house.</summary>
        private static void Osric(PaintedMesh mesh, Color side)
        {
            Color leather = PalaceProps.Hex(0x5E4632), soot = PalaceProps.Hex(0x3A3532), skin = PalaceProps.Hex(0x7E6C60);
            Person(mesh, soot, Wool * 0.7f, 0.4f, 0.38f, side);
            mesh.Colour = leather;
            mesh.Quad(V(-0.27f, 1.36f, 0.32f), V(0.27f, 1.36f, 0.32f), V(0.34f, 0.26f, 0.43f), V(-0.34f, 0.26f, 0.43f));
            mesh.Quad(V(-0.34f, 0.26f, 0.42f), V(0.34f, 0.26f, 0.42f), V(0.27f, 1.36f, 0.31f), V(-0.27f, 1.36f, 0.31f));
            mesh.Bar(V(0f, 0.9f, 0f), V(0f, 0.98f, 0f), 0.38f, 0.38f, 11);
            mesh.Colour = Iron * 1.2f; // the furnace door
            mesh.Box(V(0f, 1.02f, 0.35f), 0.32f, 0.3f, 0.06f);
            Shine(mesh, Ember, () =>
            {
                for (int slot = 0; slot < 3; slot++) mesh.Box(V(0f, 1.07f + 0.08f * slot, 0.385f), 0.22f, 0.035f, 0.015f);
            });
            mesh.Colour = skin;
            mesh.Bar(V(0f, 1.38f, 0f), V(0f, 1.52f, 0.02f), 0.22f, 0.18f, 9);
            mesh.Colour = Iron; // a smith's mask, pushed down
            mesh.Bar(V(0f, 1.5f, 0.02f), V(0f, 1.8f, 0f), 0.2f, 0.19f, 10);
            mesh.Bar(V(0f, 1.8f, 0f), V(0f, 1.9f, -0.03f), 0.19f, 0.07f, 10);
            Shine(mesh, Ember, () => mesh.Box(V(0f, 1.63f, 0.2f), 0.24f, 0.035f, 0.02f));
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Colour = leather * 1.25f; // gauntlets
                mesh.Bar(V(0.46f * s, 0.98f, 0.08f), V(0.47f * s, 0.78f, 0.12f), 0.13f, 0.1f, 8);
            }
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.48f, 0.55f, 0.1f), V(0.48f, 1.5f, 0.42f), 0.035f, 0.035f, 6);
                mesh.Colour = Iron * 1.3f;
                mesh.Bar(V(0.48f, 1.6f, 0.14f), V(0.48f, 1.4f, 0.76f), 0.15f, 0.15f, 8);
                mesh.Colour = Steel;
                mesh.Bar(V(0.48f, 1.405f, 0.74f), V(0.48f, 1.39f, 0.79f), 0.17f, 0.17f, 8);
                Shine(mesh, Ember, () => mesh.Bar(V(0.48f, 1.39f, 0.785f), V(0.48f, 1.386f, 0.8f), 0.12f, 0.12f, 8));
            });
        }

        /// <summary>The Gravedigger: stooped under a slab he carries like a shield, a lantern at his belt, a long spade.</summary>
        private static void Wilmot(PaintedMesh mesh, Color side)
        {
            Color coat = PalaceProps.Hex(0x4C463B), earth = PalaceProps.Hex(0x6E5A46), slab = PalaceProps.Hex(0x8C887C);
            Person(mesh, coat, earth * 0.8f, 0.44f, 0.34f, side);
            mesh.Colour = earth * 0.75f; // a broad, sagging hat
            mesh.Bar(V(0f, 1.7f, 0.02f), V(0f, 1.74f, 0.02f), 0.36f, 0.33f, 12);
            mesh.Bar(V(0f, 1.74f, 0.02f), V(0f, 1.94f, -0.05f), 0.2f, 0.12f, 10);
            Eyes(mesh, 0.06f, 1.61f, 0.17f, 0.03f);
            mesh.Colour = slab; // a headstone on his back
            mesh.Box(V(0f, 0.5f, -0.38f), 0.66f, 0.92f, 0.11f);
            mesh.Bar(V(0f, 1.42f, -0.435f), V(0f, 1.42f, -0.325f), 0.33f, 0.33f, 14);
            mesh.Bar(V(0f, 1.42f, -0.325f), V(0f, 1.42f, -0.435f), 0.33f, 0.33f, 14);
            mesh.Colour = slab * 0.5f;
            mesh.Box(V(0f, 0.86f, -0.445f), 0.06f, 0.6f, 0.02f);
            mesh.Box(V(0f, 1.24f, -0.445f), 0.32f, 0.06f, 0.02f);
            mesh.Colour = Wood * 0.6f;
            mesh.Bar(V(-0.3f, 1.4f, 0.12f), V(-0.16f, 0.95f, 0.36f), 0.03f, 0.03f, 5);
            mesh.Bar(V(0.3f, 1.4f, 0.12f), V(0.16f, 0.95f, 0.36f), 0.03f, 0.03f, 5);
            mesh.Colour = Iron;
            mesh.Bar(V(-0.3f, 0.72f, 0.34f), V(-0.3f, 0.76f, 0.34f), 0.08f, 0.08f, 7);
            mesh.Bar(V(-0.3f, 0.92f, 0.34f), V(-0.3f, 1f, 0.34f), 0.09f, 0.02f, 7);
            Shine(mesh, Ember, () => mesh.Bar(V(-0.3f, 0.76f, 0.34f), V(-0.3f, 0.92f, 0.34f), 0.055f, 0.055f, 7));
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.5f, 0.42f, 0.38f), V(0.46f, 1.62f, 0.08f), 0.03f, 0.03f, 6);
                mesh.Bar(V(0.36f, 1.62f, 0.08f), V(0.56f, 1.62f, 0.08f), 0.03f, 0.03f, 6);
                mesh.Colour = Steel * 0.9f;
                Vector3 a = V(0.37f, 0.5f, 0.36f), b = V(0.63f, 0.5f, 0.36f), c = V(0.61f, 0.2f, 0.45f), d = V(0.39f, 0.2f, 0.45f), tip = V(0.5f, 0.06f, 0.48f);
                mesh.Quad(a, b, c, d);
                mesh.Quad(d, c, b, a);
                mesh.Triangle(d, c, tip);
                mesh.Triangle(tip, c, d);
            });
        }

        /// <summary>The Weaver: tall and narrow, a comb of bone for a crown, cloth still on the loom for a skirt, a shuttle in the air.</summary>
        private static void Isolde(PaintedMesh mesh, Color side)
        {
            Color gown = PalaceProps.Hex(0x7A6076), linen = PalaceProps.Hex(0xD6C49C), dark = PalaceProps.Hex(0x4A3B4C);
            Person(mesh, gown, dark, 0.38f, 0.22f, side);
            for (int band = 0; band < 4; band++)
            {
                mesh.Colour = band % 2 == 0 ? linen : dark; // woven bands
                mesh.Bar(V(0f, 0.34f + 0.12f * band, 0f), V(0f, 0.38f + 0.12f * band, 0f), 0.385f - 0.022f * band, 0.38f - 0.022f * band, 12);
            }
            Eyes(mesh, 0.055f, 1.62f, 0.15f, 0.028f);
            mesh.Colour = dark;
            mesh.Bar(V(0f, 1.6f, -0.05f), V(0f, 1.82f, -0.1f), 0.19f, 0.1f, 9);
            mesh.Colour = PalaceProps.Bone; // the reed of a loom for a comb
            mesh.Box(V(0f, 1.8f, -0.02f), 0.36f, 0.04f, 0.05f);
            for (int tooth = -3; tooth <= 3; tooth++) mesh.Bar(V(0.05f * tooth, 1.83f, -0.02f), V(0.062f * tooth, 2.04f - 0.012f * tooth * tooth, -0.03f), 0.012f, 0.006f, 4);
            mesh.Colour = linen; // the finished cloth falls from her shoulders
            mesh.Moving(PaintedMotion.Wind, 0.12f, 1.4f);
            mesh.Quad(V(-0.24f, 1.42f, -0.16f), V(0.24f, 1.42f, -0.16f), V(0.36f, 0.24f, -0.5f), V(-0.36f, 0.24f, -0.5f));
            mesh.Quad(V(-0.36f, 0.24f, -0.49f), V(0.36f, 0.24f, -0.49f), V(0.24f, 1.42f, -0.15f), V(-0.24f, 1.42f, -0.15f));
            mesh.Colour = gown * 0.8f;
            for (int stripe = 0; stripe < 3; stripe++)
            {
                float y = 0.42f + 0.3f * stripe, z = Mathf.Lerp(-0.5f, -0.16f, (y - 0.24f) / 1.18f) - 0.015f, half = Mathf.Lerp(0.36f, 0.24f, (y - 0.24f) / 1.18f);
                mesh.Quad(V(half, y, z), V(-half, y, z), V(-half, y + 0.08f, z + 0.02f), V(half, y + 0.08f, z + 0.02f));
            }
            mesh.Still();
            Held(mesh, () =>
            {
                Vector3 left = V(-0.4f, 1.02f, 0.38f), right = V(0.4f, 1.12f, 0.38f), over = V(0f, 1.24f, 0.56f);
                mesh.Colour = Wood * 1.3f;
                mesh.Bar(over + V(-0.17f, -0.02f, 0f), over, 0.01f, 0.055f, 6);
                mesh.Bar(over, over + V(0.17f, 0.02f, 0f), 0.055f, 0.01f, 6);
                Shine(mesh, linen, () =>
                {
                    mesh.Bar(left, over + V(-0.16f, -0.02f, 0f), 0.009f, 0.009f, 3);
                    mesh.Bar(over + V(0.16f, 0.02f, 0f), right, 0.009f, 0.009f, 3);
                    mesh.Bar(left, right + V(0f, -0.22f, 0f), 0.008f, 0.008f, 3);
                });
                mesh.Colour = linen;
                mesh.Bar(left + V(0f, -0.1f, 0f), left + V(0f, 0.1f, 0f), 0.06f, 0.06f, 8); // a spool in the hand
            });
        }

        /// <summary>The Falconer: a feathered hood and a feathered cape, a crossbow, one long glove held up for the bird.</summary>
        private static void Fulk(PaintedMesh mesh, Color side)
        {
            Color coat = PalaceProps.Hex(0x5A6048), feather = PalaceProps.Hex(0xB08E62), glove = PalaceProps.Hex(0x7A5236);
            Person(mesh, coat, Fur, 0.29f, 0.25f, side);
            mesh.Colour = feather;
            mesh.Bar(V(0f, 1.56f, -0.02f), V(0f, 1.78f, -0.03f), 0.19f, 0.16f, 9);
            mesh.Bar(V(0f, 1.78f, -0.03f), V(0f, 1.88f, -0.05f), 0.16f, 0.05f, 9);
            mesh.Colour = PalaceProps.Hex(0x4A4236);
            mesh.Bar(V(0f, 1.7f, 0.12f), V(0f, 1.6f, 0.3f), 0.06f, 0f, 6); // the hood has a beak
            mesh.Triangle(V(-0.02f, 1.84f, -0.04f), V(0.04f, 1.84f, -0.04f), V(0.02f, 2.06f, -0.2f));
            mesh.Triangle(V(0.02f, 2.06f, -0.2f), V(0.04f, 1.84f, -0.04f), V(-0.02f, 1.84f, -0.04f));
            Eyes(mesh, 0.075f, 1.66f, 0.155f, 0.026f);
            mesh.Moving(PaintedMotion.Wind, 0.08f, 1.4f);
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < 5; i++)
                {
                    float x = 0.115f * (i - 2), y = 1.42f - 0.3f * row, z = -0.2f - 0.06f * row;
                    mesh.Colour = (i + row) % 2 == 0 ? feather : feather * 0.72f;
                    Vector3 a = V(x - 0.075f, y, z), b = V(x + 0.075f, y, z), tip = V(x * 1.25f, y - 0.44f, z - 0.1f);
                    mesh.Triangle(a, b, tip);
                    mesh.Triangle(tip, b, a);
                }
            mesh.Still();
            Held(mesh, () =>
            {
                mesh.Colour = glove; // up, and empty while the bird is out
                mesh.Bar(V(-0.36f, 1.2f, 0.12f), V(-0.46f, 1.3f, 0.4f), 0.08f, 0.1f, 8);
                mesh.Bar(V(-0.46f, 1.3f, 0.4f), V(-0.46f, 1.42f, 0.46f), 0.075f, 0.065f, 7);
                mesh.Colour = PalaceProps.Hex(0xD9C9A4);
                mesh.Bar(V(-0.46f, 1.32f, 0.46f), V(-0.45f, 0.98f, 0.5f), 0.01f, 0.01f, 3); // the jess
                mesh.Colour = Wood;
                mesh.Bar(V(0.38f, 0.94f, 0.02f), V(0.38f, 1.02f, 0.66f), 0.035f, 0.03f, 6);
                mesh.Colour = Steel;
                mesh.Bar(V(0.38f, 1.02f, 0.6f), V(0.1f, 1.02f, 0.44f), 0.026f, 0.012f, 5);
                mesh.Bar(V(0.38f, 1.02f, 0.6f), V(0.66f, 1.02f, 0.44f), 0.026f, 0.012f, 5);
                mesh.Colour = PalaceProps.Bone;
                mesh.Bar(V(0.1f, 1.02f, 0.44f), V(0.38f, 1.02f, 0.26f), 0.007f, 0.007f, 3);
                mesh.Bar(V(0.66f, 1.02f, 0.44f), V(0.38f, 1.02f, 0.26f), 0.007f, 0.007f, 3);
            });
        }

        /// <summary>The Beekeeper: a skep of straw for a hood, a veil under it, another alight with honey on her back, a smoking pot.</summary>
        private static void Agnes(PaintedMesh mesh, Color side)
        {
            Color smock = PalaceProps.Hex(0x8C8468), straw = PalaceProps.Hex(0xD0A83E), veil = PalaceProps.Hex(0x4C4638);
            Person(mesh, smock, smock * 0.7f, 0.41f, 0.26f, side);
            Apron(mesh, 0.17f, 0.4f, 0.42f);
            mesh.Colour = veil;
            mesh.Bar(V(0f, 1.44f, 0f), V(0f, 1.68f, 0f), 0.24f, 0.21f, 11);
            Eyes(mesh, 0.065f, 1.58f, 0.22f, 0.03f);
            Skep(mesh, straw, 0f, 1.66f, 0f, 0.27f, 0.34f);
            Skep(mesh, straw * 0.9f, 0f, 0.78f, -0.42f, 0.27f, 0.56f);
            Shine(mesh, Ember, () => mesh.Bar(V(0f, 0.88f, -0.67f), V(0f, 0.88f, -0.7f), 0.065f, 0.06f, 8));
            mesh.Colour = side; // a cloth tied over it
            mesh.Bar(V(0f, 1.12f, -0.42f), V(0f, 1.17f, -0.42f), 0.245f, 0.215f, 11);
            mesh.Bar(V(0f, 1.17f, -0.42f), V(0f, 1.37f, -0.42f), 0.215f, 0.06f, 11);
            mesh.Colour = Wood * 0.8f;
            mesh.Bar(V(0f, 0.72f, -0.42f), V(0f, 0.79f, -0.42f), 0.31f, 0.31f, 10);
            Held(mesh, () =>
            {
                mesh.Colour = Iron * 1.3f; // the smoker
                mesh.Bar(V(0.4f, 0.86f, 0.32f), V(0.4f, 1.06f, 0.36f), 0.1f, 0.09f, 8);
                mesh.Bar(V(0.4f, 1.06f, 0.36f), V(0.4f, 1.2f, 0.46f), 0.09f, 0.03f, 8);
                mesh.Colour = Wood;
                mesh.Box(V(0.4f, 0.86f, 0.17f), 0.13f, 0.2f, 0.07f);
                mesh.Colour = PalaceProps.Hex(0xB9B2A2);
                mesh.Bar(V(0.4f, 1.22f, 0.49f), V(0.42f, 1.34f, 0.54f), 0.035f, 0.075f, 6);
                mesh.Bar(V(0.42f, 1.36f, 0.54f), V(0.38f, 1.5f, 0.56f), 0.07f, 0.03f, 6);
                for (int b = 0; b < 6; b++) // and those that never leave her
                {
                    Vector3 at = Around(b / 6f, 0.44f + 0.05f * (b % 2), 1.28f + 0.11f * (b % 3));
                    mesh.Colour = b % 2 == 0 ? straw * 1.2f : veil;
                    mesh.Bar(at, at + V(0.05f, 0.012f, 0.03f), 0.022f, 0.008f, 5);
                }
            });
        }

        /// <summary>A hive of coiled straw, narrower with every coil.</summary>
        private static void Skep(PaintedMesh mesh, Color straw, float x, float y, float z, float radius, float height)
        {
            const int coils = 5;
            float r = radius;
            for (int i = 0; i < coils; i++)
            {
                float next = radius * Mathf.Sqrt(1f - (i + 1f) * (i + 1f) / ((coils + 0.3f) * (coils + 0.3f)));
                mesh.Colour = i % 2 == 0 ? straw : straw * 0.78f;
                mesh.Bar(V(x, y + height * i / coils, z), V(x, y + height * (i + 1f) / coils, z), r, next, 11);
                r = next;
            }
        }

        /// <summary>What Wilmot digs: a dark hole with its earth thrown up around it, a stake with a rag of his side's colour at the head.</summary>
        private static void Grave(PaintedMesh mesh, Color side)
        {
            Color earth = PalaceProps.Hex(0x6E5A46);
            for (int i = 0; i < 10; i++)
            {
                Vector3 at = Around((i + 0.5f) / 10f, 0.56f, 0f);
                mesh.Colour = i % 2 == 0 ? earth : earth * 0.8f;
                mesh.Bar(at, at + V(0f, 0.11f + 0.05f * (i % 3), 0f), 0.2f, 0.06f, 6);
            }
            mesh.Colour = PalaceProps.Hex(0x0E0B12);
            mesh.Bar(V(0f, 0f, 0f), V(0f, 0.045f, 0f), 0.5f, 0.5f, 12);
            mesh.Colour = Wood;
            mesh.Bar(V(0f, 0f, -0.52f), V(0f, 0.6f, -0.54f), 0.03f, 0.025f, 5);
            mesh.Bar(V(-0.16f, 0.44f, -0.53f), V(0.16f, 0.44f, -0.53f), 0.025f, 0.025f, 5);
            Shine(mesh, side, () => mesh.Quad(V(-0.16f, 0.43f, -0.5f), V(0.16f, 0.43f, -0.5f), V(0.15f, 0.22f, -0.3f), V(-0.13f, 0.25f, -0.32f)));
        }

        /// <summary>Fulk's hawk, as it hangs over a shoulder with its wings spread; a feather in each dyed his side's colour, and the rings on its legs.</summary>
        private static void Hawk(PaintedMesh mesh, Color side)
        {
            Color back = PalaceProps.Hex(0x8C6A44), breast = PalaceProps.Hex(0xD9C9A4);
            mesh.Colour = back;
            mesh.Bar(V(0f, 2.12f, -0.14f), V(0f, 2.28f, 0.08f), 0.07f, 0.12f, 8);
            mesh.Colour = breast;
            mesh.Bar(V(0f, 2.28f, 0.08f), V(0f, 2.4f, 0.16f), 0.12f, 0.075f, 8);
            mesh.Colour = back * 0.8f;
            mesh.Bar(V(0f, 2.4f, 0.16f), V(0f, 2.5f, 0.2f), 0.075f, 0.04f, 8);
            mesh.Colour = Iron;
            mesh.Bar(V(0f, 2.45f, 0.24f), V(0f, 2.38f, 0.34f), 0.035f, 0f, 5);
            Eyes(mesh, 0.035f, 2.46f, 0.23f, 0.018f);
            mesh.Moving(PaintedMotion.Flap, 0.5f, 0.08f);
            for (int s = -1; s <= 1; s += 2)
                for (int f = 0; f < 4; f++)
                {
                    Vector3 from = V(0.08f * s, 2.34f - 0.02f * f, 0.06f - 0.05f * f), to = V((0.56f - 0.07f * f) * s, 2.52f - 0.1f * f, -0.04f - 0.11f * f), wide = V(0f, 0.01f, -0.13f);
                    mesh.Colour = f == 1 ? side : f == 0 ? back : back * 0.75f; // one feather dyed
                    mesh.Quad(from, to, to + wide, from + wide);
                    mesh.Quad(from + wide, to + wide, to, from);
                }
            mesh.Colour = back * 0.7f;
            mesh.Quad(V(-0.05f, 2.14f, -0.14f), V(0.05f, 2.14f, -0.14f), V(0.13f, 2.02f, -0.42f), V(-0.13f, 2.02f, -0.42f));
            mesh.Quad(V(-0.13f, 2.02f, -0.42f), V(0.13f, 2.02f, -0.42f), V(0.05f, 2.14f, -0.14f), V(-0.05f, 2.14f, -0.14f));
            mesh.Still();
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Colour = straw(1.1f);
                mesh.Bar(V(0.05f * s, 2.18f, 0f), V(0.06f * s, 2.02f, 0.05f), 0.02f, 0.014f, 5);
                Shine(mesh, side, () => mesh.Bar(V(0.054f * s, 2.12f, 0.02f), V(0.058f * s, 2.06f, 0.04f), 0.034f, 0.034f, 6));
            }

            static Color straw(float light) => PalaceProps.Hex(0xC79A3E) * light;
        }
    }
}
