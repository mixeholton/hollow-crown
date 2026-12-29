using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>What Claimants bring with them and set down (docs/BLUEPRINT.md §13): painted, as they themselves are no more.</summary>
    public static partial class BodyShapes
    {
        /// <summary>One of Maud's: a long low back, a longer tail, eyes that catch the light, a rag of her side's colour round its neck.</summary>
        private static void Rat(PaintedMesh mesh, Color side)
        {
            Color fur = PalaceProps.Hex(0x6A5C50);
            FourLegs(mesh, 0.09f, 0.14f, 0.12f, 0.05f, fur * 0.7f);
            mesh.Colour = fur;
            mesh.Bar(V(0f, 0.2f, -0.3f), V(0f, 0.24f, -0.06f), 0.09f, 0.17f, 7);
            mesh.Bar(V(0f, 0.24f, -0.06f), V(0f, 0.22f, 0.2f), 0.17f, 0.1f, 7);
            mesh.Bar(V(0f, 0.24f, 0.18f), V(0f, 0.17f, 0.44f), 0.1f, 0.02f, 6);
            mesh.Colour = side;
            mesh.Bar(V(0f, 0.245f, 0.04f), V(0f, 0.235f, 0.19f), 0.17f, 0.13f, 7); // a wide collar
            mesh.Colour = Skin * 0.9f;
            for (int s = -1; s <= 1; s += 2) mesh.Bar(V(0.06f * s, 0.3f, 0.2f), V(0.1f * s, 0.43f, 0.18f), 0.02f, 0.05f, 6);
            Eyes(mesh, 0.05f, 0.24f, 0.32f, 0.028f);
            mesh.Moving(PaintedMotion.Wind, 0.4f, 0.2f);
            mesh.Colour = Skin * 0.8f;
            mesh.Bar(V(0f, 0.2f, -0.28f), V(0.05f, 0.12f, -0.52f), 0.03f, 0.02f, 4);
            mesh.Bar(V(0.05f, 0.12f, -0.52f), V(-0.04f, 0.06f, -0.74f), 0.02f, 0f, 4);
            mesh.Still();
        }

        /// <summary>Perrin's looking-glass: an oval that shines a little, in a leaden frame on a foot, a ribbon of his side's colour on it.</summary>
        private static void LookingGlass(PaintedMesh mesh, Color side)
        {
            Color lead = PalaceProps.Hex(0x6A6E70);
            mesh.Colour = Wood;
            mesh.Bar(V(0f, 0f, 0f), V(0f, 0.07f, 0f), 0.34f, 0.26f, 9);
            mesh.Bar(V(0f, 0.07f, 0f), V(0f, 0.34f, 0f), 0.06f, 0.04f, 6);
            const int parts = 14;
            for (int i = 0; i < parts; i++)
            {
                Vector3 a = Oval(i / (float)parts, 1f), b = Oval((i + 1f) / parts, 1f), middle = V(0f, 0.9f, 0.02f), back = V(0f, 0.9f, -0.02f);
                mesh.Colour = lead;
                mesh.Bar(a, b, 0.045f, 0.045f, 4);
                mesh.Colour = PalaceProps.Hex(0xB9D4CC);
                mesh.Glow = 0.5f;
                mesh.Triangle(middle, b, a);
                mesh.Triangle(back, a, b);
                mesh.Still();
            }
            mesh.Colour = side;
            mesh.Bar(V(0f, 0.3f, 0f), V(0f, 0.4f, 0f), 0.09f, 0.13f, 7);
            mesh.Bar(V(0f, 1.44f, 0f), V(0f, 1.5f, 0f), 0.08f, 0.03f, 6);
            for (int s = -1; s <= 1; s += 2) mesh.Bar(V(0f, 1.43f, 0f), V(0.24f * s, 1.32f, 0f), 0.085f, 0.07f, 6); // a cloth thrown over its top
        }

        private static Vector3 Oval(float turn, float size) =>
            V(0.36f * size * Mathf.Cos(turn * 2f * Mathf.PI), 0.9f + 0.54f * size * Mathf.Sin(turn * 2f * Mathf.PI), 0f);

        /// <summary>What Emeric sets: an iron rod in a stone foot, three points at the top, his side's colour in a ring round it.</summary>
        private static void LightningRod(PaintedMesh mesh, Color side)
        {
            mesh.Colour = PalaceProps.Hex(0x7F7A70);
            mesh.Bar(V(0f, 0f, 0f), V(0f, 0.22f, 0f), 0.34f, 0.24f, 8);
            mesh.Colour = Iron * 1.2f;
            mesh.Bar(V(0f, 0.2f, 0f), V(0f, 2.05f, 0f), 0.05f, 0.035f, 6);
            mesh.Colour = Steel * 1.2f;
            mesh.Bar(V(0f, 2.05f, 0f), V(0f, 2.4f, 0f), 0.06f, 0f, 6);
            for (int i = 0; i < 3; i++)
            {
                Vector3 knee = Around(i / 3f, 0.2f, 1.9f);
                mesh.Bar(V(0f, 1.72f, 0f), knee, 0.02f, 0.02f, 5);
                mesh.Bar(knee, knee + V(0f, 0.24f, 0f), 0.028f, 0f, 5);
            }
            Shine(mesh, side, () => mesh.Bar(V(0f, 1.38f, 0f), V(0f, 1.48f, 0f), 0.1f, 0.1f, 9));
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

        /// <summary>Mags's magpie on the perch it has found: black and white, with a tail as long as itself, and a rag of its side's colour under its feet.</summary>
        private static void Magpie(PaintedMesh mesh, Color side)
        {
            Color black = PalaceProps.Hex(0x2C3038), white = PalaceProps.Hex(0xE6E0D0), pole = PalaceProps.Hex(0x6E5638);
            mesh.Colour = pole;
            mesh.Bar(V(0f, 0f, 0f), V(0f, 0.84f, 0f), 0.05f, 0.04f, 6);
            mesh.Bar(V(-0.3f, 0.86f, 0f), V(0.3f, 0.86f, 0f), 0.035f, 0.035f, 6);
            mesh.Colour = side;
            mesh.Box(V(0f, 0.88f, 0f), 0.46f, 0.03f, 0.3f);
            mesh.Moving(PaintedMotion.Wind, 0.1f, 1f);
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Quad(V(-0.2f, 0.9f, 0.15f * s), V(0.2f, 0.9f, 0.15f * s), V(0.16f, 0.6f, 0.2f * s), V(-0.16f, 0.6f, 0.2f * s));
                mesh.Quad(V(-0.16f, 0.6f, 0.2f * s), V(0.16f, 0.6f, 0.2f * s), V(0.2f, 0.9f, 0.15f * s), V(-0.2f, 0.9f, 0.15f * s));
            }
            mesh.Still();
            mesh.Colour = white;
            mesh.Bar(V(0f, 0.98f, -0.1f), V(0f, 1.08f, 0.08f), 0.09f, 0.1f, 8);
            mesh.Colour = black;
            mesh.Bar(V(0f, 1.07f, 0.06f), V(0f, 1.18f, 0.12f), 0.095f, 0.075f, 8);
            mesh.Bar(V(0f, 1.18f, 0.12f), V(0f, 1.27f, 0.14f), 0.075f, 0.03f, 8);
            mesh.Bar(V(0f, 1.18f, 0.18f), V(0f, 1.15f, 0.31f), 0.028f, 0f, 5);
            Eyes(mesh, 0.04f, 1.2f, 0.19f, 0.016f);
            mesh.Quad(V(-0.05f, 1.02f, -0.12f), V(0.05f, 1.02f, -0.12f), V(0.07f, 0.96f, -0.5f), V(-0.07f, 0.96f, -0.5f));
            mesh.Quad(V(-0.07f, 0.96f, -0.5f), V(0.07f, 0.96f, -0.5f), V(0.05f, 1.02f, -0.12f), V(-0.05f, 1.02f, -0.12f));
            mesh.Moving(PaintedMotion.Flap, 0.12f, 0.1f);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 shoulder = V(0.09f * s, 1.12f, 0.06f), back = V(0.13f * s, 1.02f, -0.22f), low = V(0.13f * s, 0.98f, 0f);
                mesh.Colour = black * 1.2f;
                mesh.Triangle(shoulder, back, low);
                mesh.Triangle(low, back, shoulder);
                mesh.Colour = white;
                mesh.Triangle(shoulder + V(0.012f * s, 0.01f, 0f), Vector3.Lerp(shoulder, back, 0.6f) + V(0.012f * s, 0.01f, 0f), Vector3.Lerp(shoulder, low, 0.6f) + V(0.012f * s, 0f, 0f));
                mesh.Triangle(Vector3.Lerp(shoulder, low, 0.6f) + V(0.012f * s, 0f, 0f), Vector3.Lerp(shoulder, back, 0.6f) + V(0.012f * s, 0.01f, 0f), shoulder + V(0.012f * s, 0.01f, 0f));
            }
            mesh.Still();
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

        /// <summary>A small doll of cloth: a round head with two stitched eyes, a body, arms out and legs down.</summary>
        private static void Mannikin(PaintedMesh mesh, Vector3 at, float height, Color cloth)
        {
            float h = height;
            mesh.Colour = cloth;
            mesh.Bar(at + V(0f, h * 0.28f, 0f), at + V(0f, h * 0.64f, 0f), h * 0.17f, h * 0.11f, 8);
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Bar(at + V(h * 0.08f * s, h * 0.3f, 0f), at + V(h * 0.13f * s, 0f, h * 0.02f), h * 0.075f, h * 0.06f, 6);
                mesh.Bar(at + V(h * 0.08f * s, h * 0.58f, 0f), at + V(h * 0.36f * s, h * 0.46f, h * 0.05f), h * 0.06f, h * 0.05f, 6);
            }
            mesh.Bar(at + V(0f, h * 0.62f, 0f), at + V(0f, h * 0.8f, 0f), h * 0.13f, h * 0.19f, 9);
            mesh.Bar(at + V(0f, h * 0.8f, 0f), at + V(0f, h * 0.98f, 0f), h * 0.19f, h * 0.08f, 9);
            mesh.Colour = PalaceProps.Hex(0x14101A);
            for (int s = -1; s <= 1; s += 2) mesh.Box(at + V(h * 0.075f * s, h * 0.78f, h * 0.17f), h * 0.06f, h * 0.06f, h * 0.05f);
            mesh.Box(at + V(0f, h * 0.32f, h * 0.135f), h * 0.03f, h * 0.28f, h * 0.04f);
        }

        /// <summary>What Griselda makes after somebody: a doll on a cushion of her side's colour, a needle through it, a light where its heart is.</summary>
        private static void Doll(PaintedMesh mesh, Color side)
        {
            Shine(mesh, side, () => mesh.Bar(V(0f, 0.02f, 0f), V(0f, 0.05f, 0f), 0.36f, 0.34f, 14));
            mesh.Colour = PalaceProps.Hex(0x5E4A5E);
            mesh.Bar(V(0f, 0.05f, 0f), V(0f, 0.11f, 0f), 0.31f, 0.27f, 14);
            Mannikin(mesh, V(0f, 0.1f, 0f), 0.68f, PalaceProps.Hex(0xC8AE92));
            mesh.Colour = side; // a cap and a little cape: whose it is has to be read from above
            mesh.Bar(V(0f, 0.63f, 0f), V(0f, 0.76f, -0.02f), 0.15f, 0.05f, 9);
            mesh.Bar(V(0f, 0.41f, -0.01f), V(0f, 0.53f, 0f), 0.19f, 0.09f, 9);
            Shine(mesh, Ember, () => mesh.Box(V(0.05f, 0.34f, 0.1f), 0.06f, 0.06f, 0.02f));
            mesh.Colour = Steel;
            mesh.Bar(V(0.3f, 0.66f, 0.26f), V(-0.2f, 0.3f, -0.18f), 0.013f, 0.006f, 5);
            mesh.Colour = side;
            mesh.Bar(V(0.29f, 0.652f, 0.252f), V(0.34f, 0.69f, 0.296f), 0.035f, 0.03f, 7);
        }

        /// <summary>A hoop of bars about <paramref name="centre"/>, in the plane of the two ways given, each as long as it is wide there.</summary>
        private static void Hoop(PaintedMesh mesh, Vector3 centre, Vector3 along, Vector3 up, float thick, int parts, float from = 0f, float to = 1f)
        {
            Vector3 last = At(from);
            for (int i = 1; i <= parts; i++)
            {
                Vector3 next = At(from + (to - from) * i / parts);
                mesh.Bar(last, next, thick, thick, 5);
                last = next;
            }

            Vector3 At(float turn) => centre + along * Mathf.Cos(turn * 2f * Mathf.PI) + up * Mathf.Sin(turn * 2f * Mathf.PI);
        }

        /// <summary>What Nell sets: a peg in the ground, a loop of wire held up on two twigs, a rag of her side's colour on the peg.</summary>
        private static void Snare(PaintedMesh mesh, Color side)
        {
            mesh.Colour = Wood;
            mesh.Bar(V(-0.24f, 0f, -0.06f), V(-0.28f, 0.3f, -0.08f), 0.035f, 0.04f, 7);
            for (int s = -1; s <= 1; s += 2) mesh.Bar(V(0.06f + 0.14f * s, 0f, 0.05f), V(0.06f + 0.13f * s, 0.14f, 0.05f), 0.014f, 0.011f, 5);
            mesh.Colour = Steel;
            Hoop(mesh, V(0.06f, 0.17f, 0.05f), V(0.17f, 0f, 0f), V(0f, 0.13f, 0.03f), 0.012f, 14);
            mesh.Bar(V(-0.1f, 0.14f, 0.04f), V(-0.27f, 0.2f, -0.07f), 0.01f, 0.01f, 5);
            Shine(mesh, side, () =>
            {
                mesh.Bar(V(-0.27f, 0.2f, -0.072f), V(-0.275f, 0.25f, -0.076f), 0.048f, 0.048f, 7);
                mesh.Bar(V(0.06f, 0.012f, 0.05f), V(0.06f, 0.022f, 0.05f), 0.2f, 0.19f, 12);
            });
        }
    }
}
