using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>The second five of the forty (docs/BLUEPRINT.md §13), and what two of them bring with them.</summary>
    public static partial class BodyShapes
    {
        /// <summary>The Tanner: a barrel of a man under a whole raw hide, horns and all, the two-handled fleshing beam before him.</summary>
        private static void Bram(PaintedMesh mesh, Color side)
        {
            Color tan = PalaceProps.Hex(0xA67B4E), bark = PalaceProps.Hex(0x5F452E);
            Person(mesh, bark, bark * 0.7f, 0.42f, 0.4f, side);
            mesh.Moving(PaintedMotion.Wind, 0.04f, 1.5f);
            const int folds = 7;
            for (int f = 0; f < folds; f++) // the hide, ragged at its foot
            {
                float a = 0.5f + 0.5f * f / folds, b = 0.5f + 0.5f * (f + 1) / folds;
                mesh.Colour = tan * (f % 2 == 0 ? 1.05f : 0.85f);
                mesh.Quad(Around(a, 0.62f, f % 2 == 0 ? 0.3f : 0.5f), Around(a, 0.4f, 1.52f), Around(b, 0.4f, 1.52f), Around(b, 0.62f, f % 2 == 0 ? 0.5f : 0.3f));
            }
            mesh.Still();
            mesh.Colour = tan;
            mesh.Bar(V(0f, 1.44f, -0.06f), V(0f, 1.62f, -0.04f), 0.5f, 0.24f, 9);
            mesh.Bar(V(0f, 1.62f, -0.06f), V(0f, 1.86f, -0.02f), 0.2f, 0.12f, 8); // the beast's scalp over his own
            mesh.Colour = PalaceProps.Bone;
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Bar(V(0.14f * s, 1.76f, -0.02f), V(0.34f * s, 1.84f, 0.02f), 0.06f, 0.045f, 6);
                mesh.Bar(V(0.34f * s, 1.84f, 0.02f), V(0.4f * s, 2f, 0.1f), 0.045f, 0f, 6);
            }
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(-0.62f, 0.98f, 0.4f), V(-0.4f, 0.98f, 0.46f), 0.04f, 0.04f, 6);
                mesh.Bar(V(0.4f, 0.98f, 0.46f), V(0.62f, 0.98f, 0.4f), 0.04f, 0.04f, 6);
                mesh.Colour = Steel;
                mesh.Box(V(0f, 0.92f, 0.5f), 0.84f, 0.13f, 0.03f);
            });
        }

        /// <summary>The Ratcatcher: a lean woman in a flat broad hat, a wriggling sack on her back, dead rats on a pole.</summary>
        private static void Maud(PaintedMesh mesh, Color side)
        {
            Color moss = PalaceProps.Hex(0x5E6242), sack = PalaceProps.Hex(0x9A8672);
            Person(mesh, moss, Wool * 0.7f, 0.3f, 0.26f, side);
            mesh.Colour = Fur * 1.2f;
            mesh.Bar(V(0f, 1.72f, 0.03f), V(0f, 1.76f, 0.03f), 0.34f, 0.32f, 10);
            mesh.Bar(V(0f, 1.76f, 0.03f), V(0f, 1.9f, 0f), 0.16f, 0.12f, 8);
            mesh.Moving(PaintedMotion.Wind, 0.12f, 1.35f); // it is never quite still
            mesh.Colour = sack;
            mesh.Bar(V(0f, 0.55f, -0.44f), V(0f, 0.95f, -0.46f), 0.2f, 0.33f, 9);
            mesh.Bar(V(0f, 0.95f, -0.46f), V(0f, 1.32f, -0.34f), 0.33f, 0.09f, 9);
            mesh.Colour = sack * 0.75f; // something looks out of it
            mesh.Bar(V(0.06f, 1.26f, -0.36f), V(0.14f, 1.42f, -0.26f), 0.08f, 0.02f, 5);
            mesh.Still();
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(-0.34f, 0.5f, 0.3f), V(-0.36f, 2f, 0.38f), 0.025f, 0.025f, 5);
                mesh.Bar(V(-0.62f, 1.86f, 0.38f), V(-0.1f, 1.86f, 0.38f), 0.018f, 0.018f, 4);
                mesh.Colour = Fur * 1.4f;
                for (int r = 0; r < 3; r++) mesh.Bar(V(-0.58f + 0.22f * r, 1.84f, 0.38f), V(-0.58f + 0.22f * r, 1.55f, 0.38f), 0.015f, 0.055f, 5);
                mesh.Colour = Steel;
                mesh.Bar(V(0.34f, 0.96f, 0.3f), V(0.34f, 1.02f, 0.68f), 0.035f, 0f, 4);
            });
        }

        /// <summary>The Alchemist: a round old man in a stained apron, a glowing flask in each hand and a rack of them on his back.</summary>
        private static void Aldous(PaintedMesh mesh, Color side)
        {
            Color plum = PalaceProps.Hex(0x5C4358), acid = PalaceProps.Hex(0xB6C24A);
            Person(mesh, plum, plum * 0.7f, 0.42f, 0.28f, side);
            mesh.Colour = PalaceProps.Hex(0xB9A98A); // the apron, eaten through
            Apron(mesh, 0.18f, 0.42f, 0.47f);
            mesh.Colour = PalaceProps.Night;
            mesh.Quad(V(-0.13f, 0.6f, 0.43f), V(-0.11f, 0.7f, 0.39f), V(-0.04f, 0.71f, 0.39f), V(-0.03f, 0.58f, 0.44f));
            mesh.Quad(V(0.07f, 0.8f, 0.36f), V(0.08f, 0.88f, 0.33f), V(0.13f, 0.87f, 0.33f), V(0.12f, 0.79f, 0.36f));
            mesh.Colour = PalaceProps.Hex(0xC9C2B2);
            mesh.Bar(V(0f, 1.6f, 0.12f), V(0f, 1.3f, 0.24f), 0.1f, 0f, 6); // his beard
            mesh.Colour = plum * 1.25f;
            mesh.Bar(V(0f, 1.72f, 0f), V(0f, 1.84f, -0.02f), 0.16f, 0.1f, 8);
            mesh.Colour = Wood;
            mesh.Box(V(0f, 0.85f, -0.36f), 0.6f, 0.05f, 0.18f);
            mesh.Box(V(0f, 1.25f, -0.36f), 0.6f, 0.05f, 0.18f);
            for (int s = -1; s <= 1; s += 2) mesh.Box(V(0.29f * s, 0.75f, -0.36f), 0.05f, 0.75f, 0.18f);
            for (int b = 0; b < 3; b++)
            {
                Color brew = b == 0 ? acid : b == 1 ? Ember : PalaceProps.Hex(0x93A35C);
                Shine(mesh, brew * 0.8f, () => mesh.Bar(V(-0.17f + 0.17f * b, 1.3f, -0.36f), V(-0.17f + 0.17f * b, 1.45f, -0.36f), 0.075f, 0.05f, 6));
                mesh.Colour = Wood * 0.8f;
                mesh.Bar(V(-0.17f + 0.17f * b, 1.45f, -0.36f), V(-0.17f + 0.17f * b, 1.53f, -0.36f), 0.03f, 0.03f, 5);
            }
            Held(mesh, () =>
            {
                Shine(mesh, acid, () =>
                {
                    mesh.Bar(V(0.36f, 0.92f, 0.36f), V(0.36f, 1.04f, 0.36f), 0.03f, 0.12f, 8);
                    mesh.Bar(V(0.36f, 1.04f, 0.36f), V(0.36f, 1.18f, 0.36f), 0.12f, 0.03f, 8);
                });
                mesh.Colour = PalaceProps.Bone;
                mesh.Bar(V(0.36f, 1.18f, 0.36f), V(0.36f, 1.32f, 0.36f), 0.03f, 0.04f, 6);
                Shine(mesh, Ember, () => mesh.Bar(V(-0.36f, 0.94f, 0.36f), V(-0.36f, 1.12f, 0.36f), 0.09f, 0.03f, 7));
            });
        }

        /// <summary>An apron from the breast down to <paramref name="foot"/>, lying on a coat with that hem.</summary>
        private static void Apron(PaintedMesh mesh, float half, float hem, float foot)
        {
            float low = Mathf.Lerp(hem, 0.2f, (foot - 0.42f) / 0.58f) + 0.05f;
            mesh.Quad(V(-half * 1.15f, foot, low), V(-half, 1f, 0.26f), V(half, 1f, 0.26f), V(half * 1.15f, foot, low));
            mesh.Quad(V(-half, 1f, 0.26f), V(-half * 0.8f, 1.25f, 0.3f), V(half * 0.8f, 1.25f, 0.3f), V(half, 1f, 0.26f));
        }

        /// <summary>The Bloodletter: thin and pale in a long dark coat, a bird's beak of a mask, a crossbow that throws lancets, a bowl at her belt.</summary>
        private static void Lenore(PaintedMesh mesh, Color side)
        {
            Color wine = PalaceProps.Hex(0x5E2C3E), linen = PalaceProps.Hex(0xD9CFC4);
            Person(mesh, wine, Fur, 0.32f, 0.22f, side);
            mesh.Colour = linen; // sleeves turned back, a stained cloth before her
            Apron(mesh, 0.1f, 0.32f, 0.6f);
            mesh.Bar(V(0f, 1.6f, 0.12f), V(0f, 1.52f, 0.4f), 0.08f, 0.01f, 6);
            mesh.Colour = wine * 0.8f;
            mesh.Bar(V(0f, 1.68f, 0f), V(0f, 1.74f, 0f), 0.24f, 0.22f, 10);
            mesh.Bar(V(0f, 1.74f, 0f), V(0f, 1.92f, -0.01f), 0.13f, 0.12f, 8);
            mesh.Moving(PaintedMotion.Wind, 0.1f, 1.3f);
            mesh.Colour = wine;
            mesh.Quad(V(-0.3f, 0.2f, -0.42f), V(-0.2f, 1.36f, -0.16f), V(0f, 1.38f, -0.18f), V(-0.04f, 0.28f, -0.5f)); // tails of her coat
            mesh.Quad(V(0.04f, 0.28f, -0.5f), V(0f, 1.38f, -0.18f), V(0.2f, 1.36f, -0.16f), V(0.3f, 0.2f, -0.42f));
            mesh.Still();
            mesh.Colour = PalaceProps.Hex(0xA08A5C);
            mesh.Bar(V(-0.26f, 0.84f, 0.12f), V(-0.26f, 0.93f, 0.12f), 0.05f, 0.12f, 8);
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.28f, 1.02f, 0.1f), V(0.24f, 1.06f, 0.72f), 0.035f, 0.03f, 6);
                mesh.Colour = Steel;
                mesh.Bar(V(0.24f, 1.07f, 0.66f), V(-0.06f, 1.07f, 0.5f), 0.02f, 0.012f, 4);
                mesh.Bar(V(0.24f, 1.07f, 0.66f), V(0.54f, 1.07f, 0.5f), 0.02f, 0.012f, 4);
                mesh.Colour = linen;
                mesh.Bar(V(-0.06f, 1.07f, 0.5f), V(0.54f, 1.07f, 0.5f), 0.007f, 0.007f, 3);
                mesh.Colour = Steel * 1.3f;
                mesh.Bar(V(0.245f, 1.1f, 0.4f), V(0.235f, 1.11f, 0.95f), 0.018f, 0f, 4);
            });
        }

        /// <summary>The Glazier: panes of coloured glass in a frame on his back like folded wings, a staff with a lens.</summary>
        private static void Perrin(PaintedMesh mesh, Color side)
        {
            Color smock = PalaceProps.Hex(0x8FA59A), lead = PalaceProps.Hex(0x4E5254), light = PalaceProps.Hex(0xF4F1DA);
            Person(mesh, smock, Wool * 0.8f, 0.32f, 0.25f, side);
            mesh.Colour = smock * 0.7f;
            mesh.Bar(V(0f, 1.7f, 0.02f), V(0f, 1.84f, -0.04f), 0.15f, 0.07f, 7);
            Color[] panes = { PalaceProps.Hex(0xB9D4CC), PalaceProps.Hex(0xD9A860), PalaceProps.Hex(0x7FA08A) };
            for (int s = -1; s <= 1; s += 2)
                for (int p = 0; p < 3; p++)
                {
                    float x0 = 0.05f + 0.2f * p, x1 = x0 + 0.18f, foot = 0.62f + 0.12f * p, top = 1.95f - 0.16f * p, z = -0.3f - 0.05f * p;
                    mesh.Colour = panes[p];
                    mesh.Glow = 0.35f;
                    mesh.Quad(V(x0 * s, foot, z), V(x0 * s, top, z), V(x1 * s, top - 0.1f, z - 0.05f), V(x1 * s, foot + 0.08f, z - 0.05f));
                    mesh.Quad(V(x1 * s, foot + 0.08f, z - 0.05f), V(x1 * s, top - 0.1f, z - 0.05f), V(x0 * s, top, z), V(x0 * s, foot, z));
                    mesh.Still();
                    mesh.Colour = lead;
                    mesh.Bar(V(x1 * s, foot, z - 0.05f), V(x1 * s, top - 0.06f, z - 0.05f), 0.016f, 0.016f, 4);
                }
            mesh.Colour = lead;
            mesh.Bar(V(0f, 0.6f, -0.3f), V(0f, 2f, -0.3f), 0.022f, 0.022f, 5);
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.35f, 0.1f, 0.32f), V(0.35f, 1.62f, 0.36f), 0.025f, 0.025f, 5);
                mesh.Colour = lead * 1.4f;
                const int parts = 10;
                for (int i = 0; i < parts; i++) mesh.Bar(Lens(i / (float)parts), Lens((i + 1f) / parts), 0.02f, 0.02f, 4);
                Shine(mesh, light, () => mesh.Bar(V(0.35f, 1.78f, 0.34f), V(0.35f, 1.78f, 0.38f), 0.13f, 0.13f, 10));
            });
        }

        private static Vector3 Lens(float turn) =>
            V(0.35f + 0.16f * Mathf.Cos(turn * 2f * Mathf.PI), 1.78f + 0.16f * Mathf.Sin(turn * 2f * Mathf.PI), 0.36f);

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
    }
}
