using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>The last five of the forty (docs/BLUEPRINT.md §13), and Nell's snare.</summary>
    public static partial class BodyShapes
    {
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

        /// <summary>The Wheelwright: a cart wheel on his back, a hub for a helmet with light in it, a leather apron, a long mallet.</summary>
        private static void Hugh(PaintedMesh mesh, Color side)
        {
            Color shirt = PalaceProps.Hex(0x5A4A3A), wood = PalaceProps.Hex(0xA88A5E), iron = PalaceProps.Hex(0x8C8A88);
            Person(mesh, shirt, shirt * 0.7f, 0.42f, 0.38f, side);
            Apron(mesh, 0.17f, 0.42f, 0.44f);
            Vector3 hub = V(0f, 1.16f, -0.42f);
            mesh.Colour = iron; // the tyre
            Hoop(mesh, hub, V(0.6f, 0f, 0f), V(0f, 0.6f, 0f), 0.035f, 18);
            mesh.Colour = wood;
            Hoop(mesh, hub, V(0.54f, 0f, 0f), V(0f, 0.54f, 0f), 0.045f, 18);
            for (int i = 0; i < 8; i++) mesh.Bar(hub, hub + V(Mathf.Cos(i * 0.7854f) * 0.52f, Mathf.Sin(i * 0.7854f) * 0.52f, 0f), 0.034f, 0.026f, 5);
            mesh.Colour = wood * 0.7f;
            mesh.Bar(hub + V(0f, 0f, -0.1f), hub + V(0f, 0f, 0.08f), 0.11f, 0.12f, 10);
            Shine(mesh, side, () => mesh.Bar(hub + V(0f, 0f, -0.112f), hub + V(0f, 0f, -0.1f), 0.06f, 0.07f, 9));
            mesh.Colour = wood * 0.85f; // a hub for a helmet
            mesh.Bar(V(0f, 1.46f, 0f), V(0f, 1.6f, 0f), 0.2f, 0.23f, 12);
            mesh.Bar(V(0f, 1.72f, 0f), V(0f, 1.92f, 0f), 0.23f, 0.15f, 12);
            mesh.Colour = iron;
            mesh.Bar(V(0f, 1.71f, 0f), V(0f, 1.75f, 0f), 0.245f, 0.245f, 12);
            mesh.Bar(V(0f, 1.57f, 0f), V(0f, 1.61f, 0f), 0.24f, 0.245f, 12);
            mesh.Bar(V(0f, 1.92f, 0f), V(0f, 1.98f, 0f), 0.08f, 0.06f, 8);
            Eyes(mesh, 0.07f, 1.66f, 0.17f, 0.032f);
            for (int s = -1; s <= 1; s += 2) // half a felloe on each shoulder
            {
                mesh.Colour = wood;
                Hoop(mesh, V(0.4f * s, 1.34f, 0f), V(0f, 0f, 0.19f), V(0.05f * s, 0.15f, 0f), 0.05f, 6, 0f, 0.5f);
            }
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.52f, 0.5f, 0.12f), V(0.52f, 1.62f, 0.4f), 0.032f, 0.036f, 7);
                mesh.Colour = wood;
                mesh.Bar(V(0.52f, 1.68f, 0.18f), V(0.52f, 1.6f, 0.62f), 0.13f, 0.13f, 10);
                mesh.Colour = iron;
                mesh.Bar(V(0.52f, 1.672f, 0.22f), V(0.52f, 1.664f, 0.265f), 0.138f, 0.138f, 10);
                mesh.Bar(V(0.52f, 1.616f, 0.535f), V(0.52f, 1.608f, 0.58f), 0.138f, 0.138f, 10);
            });
        }

        /// <summary>The Poacher: a slouched hat with a hare's ears through it, a long coat hung with loops of wire, a hooded lantern, a billhook.</summary>
        private static void Nell(PaintedMesh mesh, Color side)
        {
            Color coat = PalaceProps.Hex(0x4C5038), hare = PalaceProps.Hex(0x9A8468), wire = PalaceProps.Hex(0xA8A294), felt = PalaceProps.Hex(0x3A3426);
            Person(mesh, coat, coat * 0.65f, 0.36f, 0.22f, side);
            mesh.Colour = coat * 1.25f; // a cape over her shoulders
            mesh.Bar(V(0f, 1.12f, -0.02f), V(0f, 1.42f, -0.01f), 0.36f, 0.16f, 11);
            mesh.Colour = side; // a kerchief to the eyes
            mesh.Bar(V(0f, 1.42f, 0.02f), V(0f, 1.57f, 0.03f), 0.12f, 0.17f, 10);
            Eyes(mesh, 0.055f, 1.63f, 0.155f, 0.026f);
            mesh.Colour = felt;
            mesh.Bar(V(0f, 1.71f, -0.01f), V(0f, 1.74f, -0.02f), 0.33f, 0.3f, 13);
            mesh.Bar(V(0f, 1.73f, -0.02f), V(0f, 1.92f, -0.07f), 0.19f, 0.1f, 11);
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Colour = hare; // the ears, one of them bent
                Vector3 root = V(0.09f * s, 1.8f, -0.05f), bend = V(0.13f * s, 2.0f, -0.09f), tip = s > 0 ? V(0.3f, 1.95f, -0.1f) : V(-0.16f, 2.16f, -0.13f);
                mesh.Bar(root, bend, 0.03f, 0.05f, 6);
                mesh.Bar(bend, tip, 0.05f, 0.012f, 6);
            }
            mesh.Colour = wire;
            for (int i = 0; i < 4; i++) // loops ready to be set
            {
                float x = -0.3f + 0.2f * i;
                Hoop(mesh, V(x, 0.62f - 0.03f * (i % 2), 0.36f - 0.12f * Mathf.Abs(i - 1.5f)), V(0.085f, 0f, 0.02f), V(0f, 0.11f, 0f), 0.011f, 10);
            }
            Hoop(mesh, V(-0.02f, 1.12f, 0f), V(0.3f, 0.22f, 0f), V(0f, 0f, 0.34f), 0.02f, 14); // and a coil over one shoulder
            mesh.Colour = hare; // what hangs at her back
            mesh.Bar(V(-0.12f, 0.95f, -0.36f), V(-0.12f, 0.6f, -0.42f), 0.05f, 0.1f, 8);
            mesh.Bar(V(-0.12f, 0.6f, -0.42f), V(-0.12f, 0.46f, -0.42f), 0.08f, 0.05f, 8);
            mesh.Bar(V(-0.15f, 0.48f, -0.42f), V(-0.19f, 0.3f, -0.42f), 0.025f, 0.012f, 5);
            mesh.Bar(V(-0.09f, 0.48f, -0.42f), V(-0.06f, 0.3f, -0.42f), 0.025f, 0.012f, 5);
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.42f, 0.8f, 0.14f), V(0.42f, 1.08f, 0.36f), 0.03f, 0.034f, 7);
                mesh.Colour = Steel;
                Vector3 heel = V(0.42f, 1.04f, 0.4f), back = V(0.42f, 1.14f, 0.32f), top = V(0.42f, 1.42f, 0.56f), hook = V(0.42f, 1.3f, 0.78f), beak = V(0.42f, 1.16f, 0.74f), inner = V(0.42f, 1.24f, 0.62f);
                Blade(mesh, heel, back, top);
                Blade(mesh, heel, top, inner);
                Blade(mesh, inner, top, hook);
                Blade(mesh, inner, hook, beak);
            });
        }

        /// <summary>The Jester: a coat of two halves, a cap of three horns with a light in each bell, a grin painted on a white mask, pins in the air.</summary>
        private static void Pell(PaintedMesh mesh, Color side)
        {
            Color plum = PalaceProps.Hex(0x6E4E6E), straw = PalaceProps.Hex(0xC09058), mask = PalaceProps.Hex(0xDCD2C4), dark = PalaceProps.Hex(0x14101A);
            Person(mesh, plum, straw * 0.6f, 0.36f, 0.22f, side);
            mesh.Colour = straw; // the other half of him, and a ruff of points
            mesh.Box(V(0.12f, 0.72f, 0.05f), 0.2f, 0.66f, 0.4f);
            for (int i = 0; i < 9; i++)
            {
                mesh.Colour = i % 2 == 0 ? straw : plum * 1.3f;
                Vector3 root = V(0f, 1.42f, 0f) + Around(i / 9f, 0.12f, 0f);
                mesh.Bar(root, V(0f, 1.3f, 0f) + Around(i / 9f, 0.38f, 0f), 0.09f, 0.008f, 5);
            }
            mesh.Colour = mask;
            mesh.Bar(V(0f, 1.48f, 0.03f), V(0f, 1.6f, 0.04f), 0.09f, 0.165f, 12);
            mesh.Bar(V(0f, 1.6f, 0.04f), V(0f, 1.74f, 0.02f), 0.165f, 0.14f, 12);
            mesh.Colour = dark; // the grin
            Hoop(mesh, V(0f, 1.6f, 0.17f), V(0.085f, 0f, -0.012f), V(0f, 0.075f, -0.02f), 0.012f, 6, 0.55f, 0.95f);
            Eyes(mesh, 0.06f, 1.65f, 0.185f, 0.028f);
            Color[] horns = { plum, straw, plum * 1.3f };
            for (int h = 0; h < 3; h++)
            {
                float x = h - 1f;
                Vector3 root = V(0.07f * x, 1.76f, -0.02f), bend = V(0.2f * x, 1.98f, h == 1 ? -0.14f : -0.04f), tip = V(0.38f * x, 1.86f, h == 1 ? -0.38f : -0.02f);
                mesh.Colour = horns[h];
                mesh.Bar(root, bend, 0.13f, 0.09f, 9);
                mesh.Bar(bend, tip, 0.09f, 0.025f, 9);
                Shine(mesh, Ember, () => mesh.Bar(tip + V(0f, 0.02f, 0f), tip + V(0f, -0.07f, 0f), 0.03f, 0.042f, 8));
            }
            Held(mesh, () =>
            {
                Pin(mesh, V(0.46f, 1.0f, 0.28f), V(0.1f, 0.38f, 0.1f), straw, side);
                Pin(mesh, V(0.62f, 1.5f, 0.3f), V(-0.28f, 0.2f, 0.05f), plum * 1.4f, side);
            });
            Pin(mesh, V(-0.6f, 1.24f, 0.24f), V(0.06f, 0.36f, 0.06f), plum * 1.4f, side);
        }

        /// <summary>A juggling pin from its foot along <paramref name="way"/>.</summary>
        private static void Pin(PaintedMesh mesh, Vector3 foot, Vector3 way, Color colour, Color band)
        {
            mesh.Colour = colour;
            mesh.Bar(foot, foot + way * 0.35f, 0.04f, 0.07f, 9);
            mesh.Bar(foot + way * 0.35f, foot + way * 0.75f, 0.07f, 0.024f, 9);
            mesh.Bar(foot + way * 0.75f, foot + way, 0.024f, 0.04f, 8);
            mesh.Colour = band;
            mesh.Bar(foot + way * 0.32f, foot + way * 0.4f, 0.073f, 0.072f, 9);
        }

        /// <summary>The Drover: ox horns on a broad hat, a long split coat, a great bell at his breast with a light for a clapper, a whip in a coil.</summary>
        private static void Osmund(PaintedMesh mesh, Color side)
        {
            Color coat = PalaceProps.Hex(0x5E4632), hide = PalaceProps.Hex(0xA6805A), brass = PalaceProps.Hex(0xA08A5A);
            Person(mesh, coat, coat * 0.65f, 0.4f, 0.28f, side);
            for (int s = -1; s <= 1; s += 2) // the skirts of his coat
            {
                mesh.Colour = coat * 0.85f;
                mesh.Bar(V(0.14f * s, 0.86f, -0.14f), V(0.2f * s, 0.2f, -0.26f), 0.14f, 0.18f, 7);
            }
            mesh.Colour = hide; // a hide over his shoulders
            mesh.Bar(V(0f, 1.16f, -0.02f), V(0f, 1.42f, -0.01f), 0.4f, 0.17f, 9);
            mesh.Colour = brass; // the bell
            mesh.Bar(V(0f, 0.92f, 0.38f), V(0f, 1.12f, 0.34f), 0.12f, 0.07f, 9);
            mesh.Bar(V(0f, 1.12f, 0.34f), V(0f, 1.18f, 0.32f), 0.03f, 0.03f, 6);
            Shine(mesh, Ember, () => mesh.Bar(V(0f, 0.86f, 0.38f), V(0f, 0.93f, 0.38f), 0.035f, 0.05f, 7));
            Eyes(mesh, 0.06f, 1.6f, 0.16f, 0.03f);
            mesh.Colour = coat * 0.7f; // the hat
            mesh.Bar(V(0f, 1.7f, 0f), V(0f, 1.74f, 0f), 0.36f, 0.33f, 14);
            mesh.Bar(V(0f, 1.73f, 0f), V(0f, 1.94f, -0.01f), 0.19f, 0.14f, 11);
            mesh.Colour = side;
            mesh.Bar(V(0f, 1.75f, 0f), V(0f, 1.8f, 0f), 0.2f, 0.195f, 11);
            mesh.Colour = PalaceProps.Bone;
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Bar(V(0.17f * s, 1.8f, 0f), V(0.38f * s, 1.86f, 0.04f), 0.055f, 0.045f, 8);
                mesh.Bar(V(0.38f * s, 1.86f, 0.04f), V(0.46f * s, 2.08f, 0.08f), 0.045f, 0.008f, 8);
            }
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.46f, 0.86f, 0.14f), V(0.46f, 1.12f, 0.42f), 0.03f, 0.024f, 7);
                mesh.Colour = hide;
                Vector3 last = V(0.46f, 1.12f, 0.42f);
                for (int i = 1; i <= 12; i++) // the lash, falling in a wave to a knot at its end
                {
                    float t = i / 12f;
                    Vector3 next = V(0.46f + 0.13f * Mathf.Sin(t * 9f), 1.12f + 0.34f * Mathf.Sin(t * 3.4f) - 0.55f * t, 0.42f + 0.34f * t);
                    mesh.Bar(last, next, 0.022f - 0.011f * t, 0.021f - 0.011f * t, 5);
                    last = next;
                }
                Shine(mesh, Ember, () => mesh.Bar(last, last + V(0.02f, -0.04f, 0.02f), 0.02f, 0.006f, 5));
            });
            mesh.Colour = hide * 0.8f; // and another, coiled at his belt
            for (int c = 0; c < 3; c++) Hoop(mesh, V(-0.42f - 0.02f * c, 0.66f, 0.02f), V(0f, 0f, 0.13f - 0.02f * c), V(0f, 0.15f - 0.02f * c, 0f), 0.017f, 12);
        }

        /// <summary>The Chandler: wax has run down over her head and shoulders from the candles on it; tapers hang by their wicks at her belt; a snuffer on a long pole.</summary>
        private static void Mabel(PaintedMesh mesh, Color side)
        {
            Color dress = PalaceProps.Hex(0x6A5C48), wax = PalaceProps.Hex(0xE0CFA0), brass = PalaceProps.Hex(0xA89A78);
            Person(mesh, dress, dress * 0.7f, 0.44f, 0.24f, side);
            Apron(mesh, 0.16f, 0.44f, 0.44f);
            mesh.Colour = wax; // over her shoulders, in long drops
            mesh.Bar(V(0f, 1.26f, 0f), V(0f, 1.44f, 0f), 0.3f, 0.15f, 12);
            for (int i = 0; i < 11; i++)
            {
                Vector3 at = V(0f, 1.28f, 0f) + Around(i / 11f, 0.275f, 0f);
                mesh.Bar(at, at + V(0f, -0.1f - 0.05f * (i * 5 % 4), 0f) + Around(i / 11f, 0.03f, 0f), 0.05f, 0.022f, 6);
            }
            mesh.Bar(V(0f, 1.7f, -0.02f), V(0f, 1.8f, -0.02f), 0.21f, 0.15f, 12); // and over her head
            for (int i = 0; i < 7; i++)
            {
                float turn = 0.62f + i * 0.127f; // not before her eyes
                Vector3 at = V(0f, 1.72f, -0.02f) + Around(turn, 0.18f, 0f);
                mesh.Bar(at, at + V(0f, -0.12f - 0.05f * (i % 3), 0f), 0.045f, 0.02f, 6);
            }
            Eyes(mesh, 0.06f, 1.6f, 0.165f, 0.03f);
            Lit(mesh, V(0f, 1.78f, -0.02f), 0.2f, 0.055f, wax);
            for (int s = -1; s <= 1; s += 2)
            {
                Lit(mesh, V(0.12f * s, 1.75f, -0.02f), 0.13f, 0.042f, wax);
                Lit(mesh, V(0.36f * s, 1.32f, -0.04f), 0.1f, 0.05f, wax);
            }
            mesh.Colour = Wood; // the rod her tapers hang from
            mesh.Bar(V(-0.36f, 0.88f, 0.36f), V(0.3f, 0.88f, 0.38f), 0.016f, 0.016f, 5);
            for (int t = 0; t < 6; t++)
            {
                float x = -0.32f + 0.12f * t;
                mesh.Colour = t % 3 == 1 ? side : wax * 0.95f;
                mesh.Bar(V(x, 0.8f, 0.37f), V(x, 0.54f + 0.03f * (t % 2), 0.38f), 0.012f, 0.026f, 6);
            }
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.5f, 0.3f, 0.2f), V(0.5f, 1.86f, 0.34f), 0.02f, 0.022f, 6);
                mesh.Colour = brass;
                mesh.Bar(V(0.5f, 1.86f, 0.34f), V(0.5f, 1.94f, 0.46f), 0.018f, 0.018f, 5);
                mesh.Bar(V(0.5f, 1.94f, 0.46f), V(0.5f, 1.88f, 0.56f), 0.018f, 0.018f, 5);
                mesh.Bar(V(0.5f, 1.9f, 0.56f), V(0.5f, 1.72f, 0.56f), 0.015f, 0.085f, 9); // the cone that puts them out
                mesh.Bar(V(0.5f, 1.72f, 0.56f), V(0.5f, 1.7f, 0.56f), 0.1f, 0.1f, 9);
            });
        }

        /// <summary>A candle that burns.</summary>
        private static void Lit(PaintedMesh mesh, Vector3 foot, float height, float radius, Color wax)
        {
            mesh.Colour = wax;
            mesh.Bar(foot, foot + V(0f, height, 0f), radius * 1.1f, radius * 0.9f, 8);
            Vector3 top = foot + V(0f, height, 0f);
            Shine(mesh, Ember, () =>
            {
                mesh.Bar(top + V(0f, 0.01f, 0f), top + V(0f, radius * 1.1f, 0f), radius * 0.25f, radius * 0.6f, 6);
                mesh.Bar(top + V(0f, radius * 1.1f, 0f), top + V(0f, radius * 2.6f, 0f), radius * 0.6f, 0.003f, 6);
            });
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
