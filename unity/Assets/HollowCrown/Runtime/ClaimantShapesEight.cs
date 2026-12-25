using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>The seventh five of the forty (docs/BLUEPRINT.md §13), and Griselda's doll.</summary>
    public static partial class BodyShapes
    {
        /// <summary>The Turnkey: a cell door for a breastplate, a cage for a head with light in it, keys at his belt and a chain in his hand.</summary>
        private static void Godwin(PaintedMesh mesh, Color side)
        {
            Color coat = PalaceProps.Hex(0x4A4A50), iron = PalaceProps.Hex(0x86807A), brass = PalaceProps.Hex(0xA89A78);
            Person(mesh, coat, coat * 0.7f, 0.46f, 0.42f, side);
            mesh.Colour = iron; // the door on his chest
            mesh.Box(V(0f, 0.62f, 0.4f), 0.52f, 0.78f, 0.07f);
            mesh.Colour = iron * 0.7f;
            foreach (float y in new[] { 0.72f, 1.02f, 1.32f }) mesh.Box(V(0f, y, 0.44f), 0.56f, 0.05f, 0.03f);
            mesh.Colour = PalaceProps.Hex(0x14101A);
            mesh.Box(V(0f, 1.12f, 0.44f), 0.26f, 0.14f, 0.012f);
            Shine(mesh, Ember, () => mesh.Box(V(0f, 1.14f, 0.45f), 0.24f, 0.1f, 0.006f));
            mesh.Colour = iron;
            for (int bar = -1; bar <= 1; bar++) mesh.Bar(V(0.08f * bar, 1.11f, 0.465f), V(0.08f * bar, 1.27f, 0.465f), 0.014f, 0.014f, 5);
            mesh.Colour = iron * 0.8f; // the cage about his head
            mesh.Bar(V(0f, 1.42f, 0f), V(0f, 1.48f, 0f), 0.25f, 0.25f, 12);
            mesh.Bar(V(0f, 1.84f, 0f), V(0f, 1.94f, 0f), 0.25f, 0.1f, 12);
            for (int i = 0; i < 8; i++) mesh.Bar(V(0f, 1.46f, 0f) + Around((i + 0.5f) / 8f, 0.235f, 0f), V(0f, 1.86f, 0f) + Around((i + 0.5f) / 8f, 0.235f, 0f), 0.018f, 0.018f, 5);
            Eyes(mesh, 0.06f, 1.65f, 0.17f, 0.034f);
            mesh.Colour = brass; // his keys
            for (int k = 0; k < 4; k++)
            {
                float x = -0.4f - 0.03f * (k % 2), z = -0.08f + 0.09f * k;
                mesh.Bar(V(x, 0.86f, z), V(x - 0.03f, 0.6f, z), 0.015f, 0.015f, 5);
                mesh.Box(V(x - 0.03f, 0.6f, z + 0.03f), 0.02f, 0.06f, 0.06f);
            }
            mesh.Bar(V(-0.38f, 0.87f, 0.05f), V(-0.42f, 0.87f, 0.05f), 0.15f, 0.15f, 12);
            Held(mesh, () =>
            {
                Vector3 at = V(0.56f, 1.0f, 0.2f);
                for (int link = 0; link < 7; link++) // links, each turned a quarter from the last
                {
                    Vector3 next = at + V(0.012f * link, -0.1f, 0.035f);
                    mesh.Colour = link % 2 == 0 ? Steel : Steel * 0.75f;
                    if (link % 2 == 0) mesh.Box((at + next) * 0.5f - V(0f, 0.065f, 0f), 0.1f, 0.13f, 0.03f);
                    else mesh.Box((at + next) * 0.5f - V(0f, 0.065f, 0f), 0.03f, 0.13f, 0.1f);
                    at = next;
                }
                mesh.Colour = iron; // the shackle at its end
                mesh.Bar(at + V(0f, -0.14f, -0.05f), at + V(0f, -0.14f, 0.05f), 0.15f, 0.15f, 11);
                mesh.Colour = PalaceProps.Hex(0x14101A);
                mesh.Bar(at + V(0f, -0.14f, 0.05f), at + V(0f, -0.14f, 0.056f), 0.09f, 0.09f, 11);
            });
        }

        /// <summary>The Furrier: a great ruff, the head of a beast for a hood with her own light under it, pelts at her belt, a flensing knife.</summary>
        private static void Hedda(PaintedMesh mesh, Color side)
        {
            Color leather = PalaceProps.Hex(0x6A4E36), fur = PalaceProps.Hex(0x9A7450), wolf = PalaceProps.Hex(0x8E8A86), hide = PalaceProps.Hex(0xB0A282);
            Person(mesh, leather, leather * 0.7f, 0.36f, 0.24f, side);
            for (int i = 0; i < 16; i++) // the ruff, tuft by tuft
            {
                mesh.Colour = i % 2 == 0 ? fur : fur * 0.78f;
                Vector3 root = V(0f, 1.4f, -0.02f) + Around(i / 16f, 0.2f, 0f);
                mesh.Bar(root, V(0f, 1.3f + 0.05f * (i % 3), -0.02f) + Around((i + 0.3f) / 16f, 0.4f, 0f), 0.085f, 0.012f, 5);
            }
            Eyes(mesh, 0.055f, 1.58f, 0.165f, 0.03f);
            mesh.Colour = fur; // the hood: a brow, a muzzle over her face, two ears
            mesh.Bar(V(0f, 1.62f, -0.06f), V(0f, 1.86f, -0.05f), 0.23f, 0.12f, 10);
            mesh.Bar(V(0f, 1.76f, 0.02f), V(0f, 1.72f, 0.36f), 0.14f, 0.06f, 8);
            mesh.Colour = PalaceProps.Hex(0x14101A);
            mesh.Bar(V(0f, 1.72f, 0.35f), V(0f, 1.72f, 0.385f), 0.045f, 0.03f, 6);
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Colour = fur * 0.8f;
                mesh.Bar(V(0.11f * s, 1.8f, -0.06f), V(0.17f * s, 2.04f, -0.08f), 0.07f, 0.008f, 5);
                Shine(mesh, Ember, () => mesh.Bar(V(0.075f * s, 1.81f, 0.1f), V(0.08f * s, 1.815f, 0.125f), 0.022f, 0.018f, 6));
                mesh.Colour = PalaceProps.Bone; // its teeth at her brow
                mesh.Bar(V(0.06f * s, 1.68f, 0.27f), V(0.06f * s, 1.6f, 0.28f), 0.018f, 0.004f, 5);
            }
            Color[] skins = { wolf, hide, fur * 1.15f };
            for (int i = 0; i < 3; i++) // what hangs at her belt
            {
                float x = -0.26f + 0.26f * i, z = i == 1 ? -0.36f : -0.28f;
                mesh.Colour = skins[i];
                mesh.Box(V(x, 0.42f, z), 0.2f, 0.44f, 0.05f);
                mesh.Bar(V(x, 0.44f, z), V(x, 0.2f, z - 0.03f), 0.04f, 0.012f, 5);
            }
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.42f, 0.86f, 0.12f), V(0.42f, 0.98f, 0.3f), 0.032f, 0.036f, 7);
                mesh.Colour = Steel;
                Vector3 heel = V(0.42f, 0.94f, 0.32f), back = V(0.42f, 1.1f, 0.42f), tip = V(0.42f, 1.34f, 0.74f), belly = V(0.42f, 0.98f, 0.66f);
                Blade(mesh, heel, back, tip);
                Blade(mesh, heel, tip, belly);
            });
        }

        /// <summary>One face of a thin blade, seen from both sides.</summary>
        private static void Blade(PaintedMesh mesh, Vector3 a, Vector3 b, Vector3 c)
        {
            mesh.Triangle(a, b, c);
            mesh.Triangle(c, b, a);
        }

        /// <summary>The Dollmaker: a doll herself, porcelain with a crack in it, button for one eye, pins in her hair, small ones on strings.</summary>
        private static void Griselda(PaintedMesh mesh, Color side)
        {
            Color dress = PalaceProps.Hex(0x5E4A5E), china = PalaceProps.Hex(0xD8CCC0), lace = PalaceProps.Hex(0xB6A8B4), cloth = PalaceProps.Hex(0xC8AE92);
            Person(mesh, dress, dress * 0.7f, 0.48f, 0.2f, side);
            mesh.Colour = lace; // a flounce at the hem and one at the neck
            mesh.Bar(V(0f, 0.38f, 0f), V(0f, 0.46f, 0f), 0.52f, 0.47f, 14);
            mesh.Bar(V(0f, 1.36f, 0f), V(0f, 1.42f, 0f), 0.26f, 0.15f, 14);
            mesh.Colour = china; // the face
            mesh.Bar(V(0f, 1.46f, 0.03f), V(0f, 1.6f, 0.04f), 0.1f, 0.165f, 12);
            mesh.Bar(V(0f, 1.6f, 0.04f), V(0f, 1.74f, 0.02f), 0.165f, 0.12f, 12);
            mesh.Colour = PalaceProps.Hex(0x14101A); // the eye that is a button, and the crack over the other
            mesh.Bar(V(-0.065f, 1.62f, 0.185f), V(-0.065f, 1.62f, 0.21f), 0.036f, 0.036f, 9);
            mesh.Bar(V(0.07f, 1.66f, 0.18f), V(0.12f, 1.74f, 0.13f), 0.007f, 0.004f, 4);
            mesh.Bar(V(0.07f, 1.59f, 0.185f), V(0.1f, 1.5f, 0.13f), 0.007f, 0.004f, 4);
            Shine(mesh, Ember, () => mesh.Bar(V(0.065f, 1.62f, 0.185f), V(0.065f, 1.62f, 0.21f), 0.034f, 0.03f, 8));
            mesh.Colour = PalaceProps.Hex(0x4A3A36); // hair in a knot, stuck with pins
            mesh.Bar(V(0f, 1.62f, -0.06f), V(0f, 1.82f, -0.06f), 0.17f, 0.12f, 11);
            mesh.Bar(V(0f, 1.8f, -0.08f), V(0f, 1.96f, -0.1f), 0.11f, 0.07f, 10);
            Vector3 knot = V(0f, 1.87f, -0.09f);
            for (int p = 0; p < 5; p++)
            {
                Vector3 way = V(-0.24f + 0.12f * p, 0.2f - 0.04f * Mathf.Abs(p - 2), -0.02f);
                mesh.Colour = Steel;
                mesh.Bar(knot, knot + way, 0.007f, 0.007f, 4);
                mesh.Colour = p % 2 == 0 ? side : lace;
                mesh.Bar(knot + way * 0.95f, knot + way * 1.15f, 0.028f, 0.02f, 7);
            }
            for (int s = -1; s <= 1; s += 2) Mannikin(mesh, V(0.32f * s, 0.66f, 0.3f), 0.3f, cloth); // two of them on her apron strings
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Box(V(0.44f, 1.3f, 0.36f), 0.36f, 0.035f, 0.05f); // the cross the strings hang from
                mesh.Box(V(0.44f, 1.302f, 0.36f), 0.05f, 0.035f, 0.32f);
                mesh.Colour = PalaceProps.Bone;
                foreach (float x in new[] { -0.15f, 0f, 0.15f }) mesh.Bar(V(0.44f + x, 1.3f, 0.36f), V(0.44f + x * 0.6f, 0.92f, 0.36f), 0.005f, 0.005f, 3);
                Mannikin(mesh, V(0.44f, 0.56f, 0.36f), 0.42f, cloth);
            });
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

        /// <summary>The Moneylender: a strongbox on his back, scales on his shoulders, a tall narrow hat, a hand cannon that shoots coin.</summary>
        private static void Ambrose(PaintedMesh mesh, Color side)
        {
            Color coat = PalaceProps.Hex(0x4E4A3C), brass = PalaceProps.Hex(0xB89C5E), felt = PalaceProps.Hex(0x2E2A30);
            Person(mesh, coat, coat * 0.65f, 0.34f, 0.24f, side);
            mesh.Colour = PalaceProps.Hex(0x7A6648); // a waistcoat, buttoned with coin
            mesh.Box(V(0f, 0.8f, 0.215f), 0.26f, 0.5f, 0.05f);
            mesh.Colour = brass;
            for (int b = 0; b < 4; b++) mesh.Bar(V(0f, 0.86f + 0.12f * b, 0.24f), V(0f, 0.86f + 0.12f * b, 0.256f), 0.03f, 0.03f, 8);
            Eyes(mesh, 0.055f, 1.61f, 0.155f, 0.026f);
            mesh.Bar(V(-0.055f, 1.61f, 0.165f), V(-0.055f, 1.61f, 0.185f), 0.05f, 0.05f, 10); // an eyeglass
            mesh.Colour = felt;
            mesh.Bar(V(0f, 1.74f, 0f), V(0f, 1.77f, 0f), 0.29f, 0.28f, 14);
            mesh.Bar(V(0f, 1.77f, 0f), V(0f, 2.1f, -0.03f), 0.16f, 0.19f, 12);
            mesh.Colour = side;
            mesh.Bar(V(0f, 1.78f, 0f), V(0f, 1.84f, 0f), 0.172f, 0.174f, 12);
            mesh.Colour = Iron * 1.2f; // the strongbox
            mesh.Box(V(0f, 0.78f, -0.36f), 0.46f, 0.44f, 0.28f);
            mesh.Colour = Iron * 0.8f;
            mesh.Box(V(-0.14f, 0.77f, -0.36f), 0.05f, 0.47f, 0.3f);
            mesh.Box(V(0.14f, 0.77f, -0.36f), 0.05f, 0.47f, 0.3f);
            Shine(mesh, Ember, () => mesh.Box(V(0f, 1.2f, -0.36f), 0.38f, 0.03f, 0.24f)); // the lid does not quite shut
            mesh.Colour = Iron * 1.2f;
            mesh.Box(V(0f, 1.23f, -0.37f), 0.47f, 0.07f, 0.29f);
            for (int s = -1; s <= 1; s += 2) // his shoulders weigh everything
            {
                mesh.Colour = brass;
                mesh.Bar(V(0.2f * s, 1.42f, 0f), V(0.44f * s, 1.46f, 0f), 0.022f, 0.016f, 5);
                mesh.Bar(V(0.44f * s, 1.46f, 0f), V(0.44f * s, 1.24f, 0f), 0.007f, 0.007f, 3);
                mesh.Bar(V(0.44f * s, 1.2f, 0f), V(0.44f * s, 1.24f, 0f), 0.05f, 0.12f, 10);
            }
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.36f, 0.94f, 0.06f), V(0.36f, 1.0f, 0.26f), 0.055f, 0.05f, 7);
                mesh.Colour = brass * 0.9f;
                mesh.Bar(V(0.36f, 1.0f, 0.26f), V(0.36f, 1.03f, 0.56f), 0.055f, 0.045f, 9);
                mesh.Bar(V(0.36f, 1.03f, 0.56f), V(0.36f, 1.045f, 0.68f), 0.045f, 0.095f, 10); // a mouth as wide as a purse
                Shine(mesh, Ember, () => mesh.Bar(V(0.36f, 1.046f, 0.675f), V(0.36f, 1.047f, 0.686f), 0.07f, 0.07f, 9));
                mesh.Colour = brass;
                for (int c = 0; c < 4; c++) mesh.Bar(V(0.36f, 1.07f + 0.022f * c, 0.36f), V(0.36f, 1.086f + 0.022f * c, 0.36f), 0.05f, 0.05f, 9); // a stack to feed it
            });
        }

        /// <summary>The Alewife: broad and merry, a barrel under her arm with a tap that glows, a foaming jug for a head-dress, a tankard.</summary>
        private static void Gisela(PaintedMesh mesh, Color side)
        {
            Color dress = PalaceProps.Hex(0x7A5A3A), ale = PalaceProps.Hex(0xD2A25A), froth = PalaceProps.Hex(0xE6DCC0), oak = PalaceProps.Hex(0x9A744A);
            Person(mesh, dress, dress * 0.7f, 0.46f, 0.3f, side);
            Apron(mesh, 0.18f, 0.46f, 0.46f);
            Eyes(mesh, 0.065f, 1.6f, 0.17f, 0.032f);
            mesh.Colour = oak; // the jug on her head, and what runs over
            mesh.Bar(V(0f, 1.7f, 0f), V(0f, 1.94f, 0f), 0.17f, 0.21f, 12);
            mesh.Colour = Iron * 1.3f;
            mesh.Bar(V(0f, 1.75f, 0f), V(0f, 1.78f, 0f), 0.186f, 0.188f, 12);
            mesh.Bar(V(0f, 1.87f, 0f), V(0f, 1.9f, 0f), 0.205f, 0.208f, 12);
            mesh.Colour = froth;
            for (int i = 0; i < 7; i++)
            {
                Vector3 at = V(0f, 1.9f, 0f) + Around(i / 7f, 0.13f, 0f);
                mesh.Bar(at, at + V(0f, 0.09f, 0f), 0.095f, 0.05f, 7);
            }
            mesh.Bar(V(0f, 1.94f, 0f), V(0f, 2.06f, 0f), 0.13f, 0.05f, 9);
            mesh.Bar(V(0.13f, 1.93f, 0.13f), V(0.16f, 1.72f, 0.15f), 0.05f, 0.022f, 6);
            Barrel(mesh, oak, V(-0.52f, 0.86f, -0.24f), V(-0.52f, 0.9f, 0.34f), 0.2f); // the cask she carries
            mesh.Colour = Iron * 1.4f;
            mesh.Bar(V(-0.52f, 0.8f, 0.34f), V(-0.52f, 0.8f, 0.45f), 0.025f, 0.02f, 6);
            mesh.Bar(V(-0.52f, 0.8f, 0.42f), V(-0.52f, 0.88f, 0.42f), 0.012f, 0.02f, 5);
            Shine(mesh, Ember, () => mesh.Bar(V(-0.52f, 0.78f, 0.44f), V(-0.52f, 0.66f, 0.45f), 0.012f, 0.02f, 5));
            Held(mesh, () =>
            {
                mesh.Colour = oak * 1.1f;
                mesh.Bar(V(0.5f, 0.98f, 0.28f), V(0.5f, 1.22f, 0.3f), 0.105f, 0.095f, 10);
                mesh.Colour = Iron * 1.3f;
                mesh.Bar(V(0.5f, 1.02f, 0.284f), V(0.5f, 1.045f, 0.286f), 0.11f, 0.11f, 10);
                mesh.Bar(V(0.5f, 1.16f, 0.295f), V(0.5f, 1.185f, 0.297f), 0.102f, 0.102f, 10);
                mesh.Colour = oak * 0.8f;
                mesh.Bar(V(0.6f, 1.18f, 0.29f), V(0.68f, 1.15f, 0.29f), 0.02f, 0.02f, 5);
                mesh.Bar(V(0.68f, 1.16f, 0.29f), V(0.68f, 1.04f, 0.29f), 0.02f, 0.02f, 5);
                mesh.Bar(V(0.68f, 1.04f, 0.29f), V(0.6f, 1.02f, 0.29f), 0.02f, 0.02f, 5);
                mesh.Colour = froth;
                mesh.Bar(V(0.5f, 1.21f, 0.3f), V(0.5f, 1.3f, 0.3f), 0.105f, 0.05f, 9);
                Shine(mesh, ale, () => mesh.Bar(V(0.5f, 1.2f, 0.3f), V(0.5f, 1.215f, 0.3f), 0.108f, 0.108f, 10));
            });
        }

        /// <summary>A small cask lying on its side from one end to the other.</summary>
        private static void Barrel(PaintedMesh mesh, Color oak, Vector3 from, Vector3 to, float radius)
        {
            Vector3 third = (to - from) / 3f;
            mesh.Colour = oak;
            mesh.Bar(from, from + third, radius * 0.84f, radius, 11);
            mesh.Bar(from + third, to - third, radius, radius, 11);
            mesh.Bar(to - third, to, radius, radius * 0.84f, 11);
            mesh.Colour = Iron * 1.3f;
            foreach (float hoop in new[] { 0.12f, 0.33f, 0.67f, 0.88f })
            {
                Vector3 at = from + (to - from) * hoop, half = (to - from) * 0.025f;
                float r = hoop > 0.2f && hoop < 0.8f ? radius * 1.03f : radius * 0.93f;
                mesh.Bar(at - half, at + half, r, r, 11);
            }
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
    }
}
