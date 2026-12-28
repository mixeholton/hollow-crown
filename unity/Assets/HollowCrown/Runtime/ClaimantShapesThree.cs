using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>What Maud, Perrin and Emeric bring with them (docs/BLUEPRINT.md §13), who have models of their own; and an apron for those who have not.</summary>
    public static partial class BodyShapes
    {
        /// <summary>An apron from the breast down to <paramref name="foot"/>, lying on a coat with that hem.</summary>
        private static void Apron(PaintedMesh mesh, float half, float hem, float foot)
        {
            float low = Mathf.Lerp(hem, 0.2f, (foot - 0.42f) / 0.58f) + 0.05f;
            mesh.Quad(V(-half * 1.15f, foot, low), V(-half, 1f, 0.26f), V(half, 1f, 0.26f), V(half * 1.15f, foot, low));
            mesh.Quad(V(-half, 1f, 0.26f), V(-half * 0.8f, 1.25f, 0.3f), V(half * 0.8f, 1.25f, 0.3f), V(half, 1f, 0.26f));
        }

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
    }
}
