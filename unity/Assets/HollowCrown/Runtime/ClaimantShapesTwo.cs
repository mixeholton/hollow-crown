using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>The first five of the forty (docs/BLUEPRINT.md §13): a tool, a silhouette from above and colours of their own.</summary>
    public static partial class BodyShapes
    {
        /// <summary>The Bellringer: a stooped, broad man under a cracked bell as big as himself, a mallet in his hand.</summary>
        private static void Tobias(PaintedMesh mesh, Color side)
        {
            Color sack = PalaceProps.Hex(0x7D6A55), bronze = PalaceProps.Hex(0xA8874F);
            Person(mesh, sack, sack * 0.6f, 0.36f, 0.36f, side);
            mesh.Colour = sack * 0.8f;
            mesh.Bar(V(0f, 1.72f, 0.03f), V(0f, 1.82f, 0.01f), 0.14f, 0.08f, 7);
            mesh.Colour = bronze; // mouth down, hung from a yoke over his shoulders
            mesh.Bar(V(0f, 0.55f, -0.5f), V(0f, 0.68f, -0.5f), 0.44f, 0.36f, 12);
            mesh.Bar(V(0f, 0.68f, -0.5f), V(0f, 1.3f, -0.46f), 0.36f, 0.25f, 12);
            mesh.Colour = bronze * 1.2f;
            mesh.Bar(V(0f, 1.3f, -0.46f), V(0f, 1.44f, -0.45f), 0.25f, 0.08f, 12);
            mesh.Colour = PalaceProps.Night; // the crack
            mesh.Triangle(V(0.1f, 0.58f, -0.93f), V(0.18f, 0.58f, -0.92f), V(0.05f, 1.12f, -0.75f));
            mesh.Colour = Wood;
            mesh.Bar(V(-0.4f, 1.47f, -0.3f), V(0.4f, 1.47f, -0.3f), 0.05f, 0.05f, 5);
            mesh.Bar(V(0f, 1.47f, -0.3f), V(0f, 1.44f, -0.46f), 0.04f, 0.04f, 5);
            Held(mesh, () =>
            {
                mesh.Colour = Wood * 1.1f;
                mesh.Bar(V(0.45f, 0.92f, 0.15f), V(0.46f, 1.05f, 0.72f), 0.035f, 0.035f, 5);
                mesh.Colour = sack * 1.25f;
                mesh.Bar(V(0.32f, 1.06f, 0.74f), V(0.6f, 1.06f, 0.74f), 0.11f, 0.11f, 8);
            });
        }

        /// <summary>The Whisperer: a slip of a woman, a cloak like a falling drop trailing behind her, a dagger, a snuffer for candles.</summary>
        private static void Linnet(PaintedMesh mesh, Color side)
        {
            Color dusk = PalaceProps.Hex(0x4A4553), silver = PalaceProps.Hex(0xBFC4C9);
            mesh.Place(HollowCrown.Sim.Core.Vec2.Zero, 0f, new HollowCrown.Sim.Core.Vec2(0f, 1f), 0.93f, 0f);
            Person(mesh, dusk * 1.3f, dusk, 0.24f, 0.22f, side);
            mesh.Moving(PaintedMotion.Wind, 0.09f, 1.45f);
            const int folds = 6;
            for (int f = 0; f < folds; f++)
            {
                float a = 0.55f + 0.4f * f / folds, b = 0.55f + 0.4f * (f + 1) / folds; // round her back, longest in the middle
                float ra = 0.34f + 0.34f * Mathf.Sin(Mathf.PI * f / folds), rb = 0.34f + 0.34f * Mathf.Sin(Mathf.PI * (f + 1) / folds);
                mesh.Colour = dusk * (f % 2 == 0 ? 1.15f : 0.9f);
                mesh.Quad(Around(a, ra, 0.25f), Around(a, 0.17f, 1.46f), Around(b, 0.17f, 1.46f), Around(b, rb, 0.25f));
            }
            mesh.Still();
            mesh.Colour = dusk * 0.9f; // the hood, drawn forward
            mesh.Bar(V(0f, 1.5f, -0.04f), V(0f, 1.78f, -0.01f), 0.17f, 0.15f, 8);
            mesh.Bar(V(0f, 1.78f, -0.01f), V(0f, 1.9f, 0.06f), 0.15f, 0.02f, 8);
            mesh.Colour = side;
            mesh.Bar(V(0f, 1.4f, -0.01f), V(0f, 1.54f, 0f), 0.25f, 0.16f, 8);
            mesh.Phase = 0.5f;
            mesh.Moving(PaintedMotion.Step, 0.25f, 1.38f);
            mesh.Colour = Iron * 1.3f; // the snuffer
            mesh.Bar(V(-0.3f, 0.96f, 0.28f), V(-0.32f, 1.1f, 0.85f), 0.015f, 0.015f, 4);
            mesh.Bar(V(-0.32f, 1.02f, 0.85f), V(-0.32f, 1.16f, 0.85f), 0.06f, 0f, 6);
            mesh.Phase = 0f;
            mesh.Moving(PaintedMotion.Step, 0.25f, 1.38f);
            mesh.Colour = silver;
            mesh.Bar(V(0.3f, 0.97f, 0.28f), V(0.3f, 1f, 0.72f), 0.03f, 0f, 4);
            mesh.Still();
        }

        /// <summary>The Stargazer: a night-blue robe, a brass ring of stars around her, a glass to look through.</summary>
        private static void Ysolt(PaintedMesh mesh, Color side)
        {
            Color night = PalaceProps.Hex(0x3C4478), brass = PalaceProps.Hex(0xA08A5C), star = PalaceProps.Hex(0xF1E9C6);
            Person(mesh, night, night * 0.7f, 0.36f, 0.22f, side);
            mesh.Colour = PalaceProps.Hex(0xC9BBE8);
            mesh.Bar(V(0f, 1.68f, 0f), V(0f, 1.82f, -0.03f), 0.15f, 0.12f, 8);
            mesh.Bar(V(0f, 1.8f, -0.08f), V(0f, 1.93f, -0.12f), 0.08f, 0.05f, 6); // a knot of white hair
            mesh.Colour = brass;
            const int parts = 14;
            for (int p = 0; p < parts; p++) mesh.Bar(Tilted(p / (float)parts), Tilted((p + 1f) / parts), 0.022f, 0.022f, 3);
            Shine(mesh, star, () =>
            {
                for (int s = 0; s < 5; s++) mesh.Box(Tilted(s / 5f + 0.05f) - V(0f, 0.05f, 0f), 0.1f, 0.1f, 0.1f, 45f);
            });
            Held(mesh, () =>
            {
                mesh.Colour = brass * 1.1f;
                mesh.Bar(V(0.3f, 0.98f, 0.24f), V(0.3f, 1.1f, 0.5f), 0.04f, 0.05f, 7);
                mesh.Bar(V(0.3f, 1.1f, 0.5f), V(0.3f, 1.2f, 0.74f), 0.055f, 0.07f, 7);
            });
        }

        /// <summary>A place on Ysolt's ring: around her, higher behind than before.</summary>
        private static Vector3 Tilted(float turn)
        {
            Vector3 at = Around(turn, 0.62f, 1.3f);
            return at - V(0f, at.z * 0.55f, 0f);
        }

        /// <summary>The Longbowman: a bow taller than he is, held upright, a sheaf of arrows on his back, a feathered cap.</summary>
        private static void Gawen(PaintedMesh mesh, Color side)
        {
            Color russet = PalaceProps.Hex(0x8A5A3A), yew = PalaceProps.Hex(0xB8A06A), goose = PalaceProps.Hex(0xE4DFD0);
            Person(mesh, russet, Wool * 0.8f, 0.27f, 0.27f, side);
            mesh.Colour = russet * 0.7f;
            mesh.Bar(V(0f, 1.7f, 0.05f), V(0f, 1.76f, 0.03f), 0.21f, 0.17f, 9);
            mesh.Bar(V(0f, 1.76f, 0.03f), V(0f, 1.87f, -0.06f), 0.15f, 0.07f, 8);
            mesh.Colour = goose;
            mesh.Triangle(V(0.14f, 1.76f, 0.05f), V(0.17f, 1.8f, -0.08f), V(0.24f, 2.02f, -0.34f));
            mesh.Colour = Wood; // the quiver, across his back
            mesh.Bar(V(0.2f, 0.85f, -0.3f), V(-0.2f, 1.45f, -0.3f), 0.1f, 0.12f, 7);
            for (int a = 0; a < 5; a++)
            {
                float x = -0.2f + 0.05f * (a - 2), z = -0.3f + 0.05f * (a % 2 == 0 ? 1 : -1);
                mesh.Colour = goose * (a % 2 == 0 ? 1f : 0.85f);
                mesh.Bar(V(x, 1.42f, z), V(x - 0.12f, 1.66f, z), 0.03f, 0.045f, 3);
            }
            mesh.Phase = 0.5f;
            mesh.Moving(PaintedMotion.Step, 0.06f, 1.38f);
            mesh.Colour = yew;
            Vector3 last = V(-0.36f, 0.1f, 0.16f);
            for (int i = 1; i <= 8; i++)
            {
                float a = i / 8f * 2f - 1f;
                Vector3 next = V(-0.36f, 1.1f + a, 0.42f - 0.26f * a * a);
                mesh.Bar(last, next, 0.034f, 0.034f, 4);
                last = next;
            }
            mesh.Colour = goose * 0.8f;
            mesh.Bar(V(-0.36f, 0.1f, 0.16f), V(-0.36f, 2.1f, 0.16f), 0.009f, 0.009f, 3);
            mesh.Still();
            mesh.Phase = 0f;
        }

        /// <summary>The Herald: a tabard in two halves, a long trumpet, his side's banner on his back.</summary>
        private static void Blaise(PaintedMesh mesh, Color side)
        {
            Color cream = PalaceProps.Hex(0xE7D9B0), rust = PalaceProps.Hex(0xB0643C), brass = PalaceProps.Hex(0xB59A5E);
            Person(mesh, rust, rust * 0.6f, 0.3f, 0.26f, side);
            mesh.Colour = cream; // the tabard, square before and behind
            mesh.Box(V(-0.12f, 0.55f, 0.24f), 0.24f, 0.8f, 0.04f);
            mesh.Box(V(0.12f, 0.55f, -0.24f), 0.24f, 0.8f, 0.04f);
            mesh.Bar(V(0f, 1.7f, 0.02f), V(0f, 1.8f, 0f), 0.2f, 0.19f, 8);
            mesh.Colour = rust;
            mesh.Bar(V(0f, 1.8f, 0f), V(0f, 1.84f, 0f), 0.24f, 0.2f, 8);
            mesh.Colour = Wood;
            mesh.Bar(V(0.16f, 0.8f, -0.3f), V(0.16f, 2.12f, -0.4f), 0.028f, 0.024f, 5);
            mesh.Bar(V(-0.3f, 2.02f, -0.4f), V(0.46f, 2.02f, -0.4f), 0.02f, 0.02f, 4);
            mesh.Moving(PaintedMotion.Wind, 0.08f, 2f);
            for (int s = 0; s < 3; s++) // it streams behind him, so it shows from above
            {
                float a = -0.3f + 0.25f * s, b = a + 0.25f, tail = s == 1 ? 0.95f : 1.15f;
                mesh.Colour = s == 1 ? cream : side;
                mesh.Quad(V(a, 2.02f, -0.41f), V(b, 2.02f, -0.41f), V(b, 1.4f, -tail), V(a, 1.4f, -tail));
            }
            mesh.Still();
            Held(mesh, () =>
            {
                mesh.Colour = brass;
                mesh.Bar(V(0.34f, 1.02f, 0.2f), V(0.34f, 1.2f, 0.9f), 0.02f, 0.03f, 5);
                mesh.Bar(V(0.34f, 1.2f, 0.9f), V(0.34f, 1.24f, 1.05f), 0.03f, 0.1f, 8);
            });
        }
    }
}
