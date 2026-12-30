using UnityEngine;

namespace HollowCrown.View
{
    public static partial class BodyShapes
    {
        /// <summary>
        /// The Empty Harness (docs/THEME.md): the armour of the last captain of the gate, nobody in it but a candle, whose light comes out
        /// at the visor and between the plates. It fights with the bar of the gate it guards, and bears its side's colour on
        /// shield, tabard and plume.
        /// </summary>
        private static void Harness(PaintedMesh mesh, Color side)
        {
            Color plate = Iron * 1.35f, dark = Iron * 0.7f;
            for (int s = -1; s <= 1; s += 2)
            {
                float phase = s < 0 ? 0f : 0.5f, x = 0.3f * s;
                Leg(mesh, x, 0f, 1.1f, 0.26f, phase, dark, 0.5f);
                mesh.Phase = phase;
                mesh.Moving(PaintedMotion.Step, 0.5f, 1.1f);
                mesh.Colour = plate;
                mesh.Bar(V(x, 0.08f, 0.02f), V(x, 0.52f, 0f), 0.2f, 0.17f, 8);
                mesh.Bar(V(x, 0.62f, 0f), V(x, 1.08f, 0f), 0.19f, 0.24f, 8);
                mesh.Box(V(x, 0f, 0.12f), 0.28f, 0.14f, 0.52f);
                mesh.Colour = Steel;
                mesh.Bar(V(x, 0.57f, 0.02f), V(x, 0.57f, 0.27f), 0.16f, 0.03f, 6); // the knee
                mesh.Still();
            }
            mesh.Phase = 0f;
            Shine(mesh, Ember, () => mesh.Bar(V(0f, 1.1f, 0f), V(0f, 1.32f, 0f), 0.27f, 0.3f, 8)); // light where nobody is
            mesh.Colour = plate;
            mesh.Bar(V(0f, 1.3f, 0f), V(0f, 1.62f, 0f), 0.36f, 0.46f, 10);
            mesh.Bar(V(0f, 1.62f, 0f), V(0f, 1.98f, 0f), 0.5f, 0.38f, 10);
            mesh.Colour = dark;
            for (int f = 0; f < 10; f++) mesh.Bar(Around(f / 10f, 0.34f, 1.28f), Around(f / 10f, 0.44f, 0.98f), 0.12f, 0.1f, 4); // the skirt of plates
            mesh.Moving(PaintedMotion.Wind, 0.04f, 1.75f);
            mesh.Colour = side;
            Cloth(mesh, 0.27f, 0.6f, 0.58f, 0.24f, 1.9f, 0.52f); // the tabard
            Cloth(mesh, 0.52f, 1.35f, -0.62f, 0.4f, 1.96f, -0.3f); // the mantle, torn below
            mesh.Colour = side * 0.8f;
            for (int t = -1; t <= 1; t++)
            {
                float at = 0.36f * t, low = t == 0 ? 0.55f : 0.72f;
                mesh.Triangle(V(at - 0.2f, 1.37f, -0.62f), V(at + 0.2f, 1.37f, -0.62f), V(at + 0.05f, low, -0.84f));
                mesh.Triangle(V(at + 0.2f, 1.37f, -0.62f), V(at - 0.2f, 1.37f, -0.62f), V(at + 0.05f, low, -0.84f));
            }
            mesh.Still();
            Helm(mesh, side, plate, dark);
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Phase = s < 0 ? 0.5f : 0f;
                mesh.Moving(PaintedMotion.Step, 0.12f, 1.85f);
                for (int p = 0; p < 3; p++) // three plates over each shoulder, the uppermost painted
                {
                    mesh.Colour = p == 0 ? side : Steel * 0.95f;
                    mesh.Bar(V((0.46f + 0.09f * p) * s, 1.98f - 0.13f * p, 0f), V((0.56f + 0.09f * p) * s, 1.8f - 0.13f * p, 0.01f), 0.2f, 0.29f - 0.03f * p, 8);
                }
                mesh.Colour = side;
                mesh.Bar(V(0.46f * s, 1.99f, 0f), V(0.5f * s, 2.03f, 0f), 0.2f, 0.12f, 8);
                mesh.Colour = plate;
                mesh.Bar(V(0.66f * s, 1.62f, 0.02f), V(0.72f * s, 1.3f, 0.16f), 0.14f, 0.13f, 7);
                mesh.Bar(V(0.72f * s, 1.3f, 0.16f), V(0.64f * s, 1.12f, 0.5f), 0.15f, 0.12f, 7);
                mesh.Colour = dark;
                mesh.Box(V(0.64f * s, 1.02f, 0.58f), 0.2f, 0.2f, 0.2f);
                if (s > 0) GateBar(mesh);
                else Shield(mesh, side);
                mesh.Still();
            }
            mesh.Phase = 0f;
        }

        /// <summary>A piece of cloth, seen from both sides: half its width, height and depth at its lower edge and at its upper.</summary>
        private static void Cloth(PaintedMesh mesh, float w0, float y0, float z0, float w1, float y1, float z1)
        {
            mesh.Quad(V(-w0, y0, z0), V(-w1, y1, z1), V(w1, y1, z1), V(w0, y0, z0));
            mesh.Quad(V(w0, y0, z0), V(w1, y1, z1), V(-w1, y1, z1), V(-w0, y0, z0));
        }

        private static void Helm(PaintedMesh mesh, Color side, Color plate, Color dark)
        {
            mesh.Colour = dark;
            mesh.Bar(V(0f, 1.96f, 0.02f), V(0f, 2.06f, 0.03f), 0.24f, 0.2f, 9);
            Shine(mesh, Ember, () => mesh.Bar(V(0f, 2.05f, 0.03f), V(0f, 2.34f, 0.03f), 0.17f, 0.17f, 8)); // the candle's light, seen through the slits
            mesh.Colour = plate * 1.1f;
            mesh.Bar(V(0f, 2.04f, 0.03f), V(0f, 2.2f, 0.03f), 0.22f, 0.23f, 10);
            mesh.Bar(V(0f, 2.26f, 0.03f), V(0f, 2.42f, 0.02f), 0.23f, 0.19f, 10);
            mesh.Bar(V(0f, 2.42f, 0.02f), V(0f, 2.52f, 0f), 0.19f, 0.05f, 10);
            mesh.Colour = Steel;
            mesh.Box(V(0f, 2.04f, 0.25f), 0.05f, 0.4f, 0.05f);
            for (int s = -1; s <= 1; s += 2) mesh.Box(V(0.15f * s, 2.18f, 0.18f), 0.04f, 0.1f, 0.06f, 30f * s);
            mesh.Moving(PaintedMotion.Wind, 0.05f, 2.5f);
            for (int p = 0; p < 5; p++) // the plume falls back over the helm
            {
                mesh.Colour = side * (p % 2 == 0 ? 1f : 0.8f);
                float a = p / 5f, b = (p + 1) / 5f;
                mesh.Bar(V(0f, 2.5f + 0.2f * Mathf.Sin(a * 2.4f), 0.04f - 0.62f * a), V(0f, 2.5f + 0.2f * Mathf.Sin(b * 2.4f) - 0.1f * b, 0.04f - 0.62f * b), 0.07f + 0.05f * a, 0.1f + 0.04f * b, 6);
            }
            mesh.Still();
        }

        /// <summary>Oak, shod with iron: it lay across the gate for a hundred years.</summary>
        private static void GateBar(PaintedMesh mesh)
        {
            mesh.Colour = Wood * 1.1f;
            mesh.Bar(V(0.68f, 0.82f, -0.35f), V(0.62f, 1.5f, 1.5f), 0.08f, 0.12f, 6);
            mesh.Colour = Iron * 1.5f;
            for (int b = 0; b < 3; b++) mesh.Bar(V(0.638f, 1.29f + 0.09f * b, 0.93f + 0.24f * b), V(0.634f, 1.33f + 0.09f * b, 1.02f + 0.24f * b), 0.15f, 0.15f, 6);
            mesh.Bar(V(0.62f, 1.5f, 1.5f), V(0.615f, 1.56f, 1.66f), 0.15f, 0.06f, 6);
        }

        /// <summary>A door's worth of it on the left arm, in the side's colour, with the crown it was made to guard.</summary>
        private static void Shield(PaintedMesh mesh, Color side)
        {
            mesh.Colour = Iron * 1.2f;
            mesh.Box(V(-0.72f, 0.5f, 0.66f), 0.78f, 1.22f, 0.08f, -14f);
            mesh.Colour = side;
            mesh.Box(V(-0.735f, 0.57f, 0.72f), 0.66f, 1.08f, 0.06f, -14f);
            mesh.Box(V(-0.72f, 1.72f, 0.66f), 0.78f, 0.05f, 0.14f, -14f);
            mesh.Colour = PalaceProps.Bone;
            for (int p = -1; p <= 1; p++) mesh.Box(V(-0.75f + 0.14f * p, 1.05f, 0.77f + 0.035f * p), 0.07f, p == 0 ? 0.34f : 0.26f, 0.04f, -14f);
            mesh.Box(V(-0.75f, 1f, 0.77f), 0.4f, 0.09f, 0.04f, -14f);
        }
    }
}
