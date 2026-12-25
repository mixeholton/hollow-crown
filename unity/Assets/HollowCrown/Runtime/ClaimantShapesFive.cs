using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>The fourth five of the forty (docs/BLUEPRINT.md §13), and Emeric's rod.</summary>
    public static partial class BodyShapes
    {
        /// <summary>The Potter: a jug with its spout for a hood, tiles of fired clay over shoulders and chest, a kiln alight in his belly.</summary>
        private static void Hob(PaintedMesh mesh, Color side)
        {
            Color clay = PalaceProps.Hex(0xB06E48), fired = PalaceProps.Hex(0xC98F6A), raw = PalaceProps.Hex(0x7C6656);
            Person(mesh, raw, raw * 0.7f, 0.42f, 0.4f, side);
            mesh.Colour = clay;
            mesh.Bar(V(0f, 1.42f, 0f), V(0f, 1.6f, 0f), 0.15f, 0.24f, 11);
            mesh.Bar(V(0f, 1.6f, 0f), V(0f, 1.78f, 0f), 0.24f, 0.13f, 11);
            mesh.Bar(V(0f, 1.78f, 0f), V(0f, 1.92f, 0f), 0.13f, 0.18f, 11);
            mesh.Bar(V(0f, 1.86f, 0.12f), V(0f, 1.94f, 0.27f), 0.06f, 0.035f, 6);
            Eyes(mesh, 0.07f, 1.63f, 0.23f, 0.032f);
            for (int s = -1; s <= 1; s += 2)
                for (int row = 0; row < 3; row++)
                {
                    mesh.Colour = row % 2 == 0 ? fired : clay;
                    mesh.Bar(V(s * (0.36f + 0.07f * row), 1.44f - 0.12f * row, 0f), V(s * (0.44f + 0.07f * row), 1.35f - 0.12f * row, 0f), 0.12f, 0.2f - 0.02f * row, 7);
                }
            mesh.Colour = fired;
            mesh.Box(V(-0.13f, 1.12f, 0.3f), 0.23f, 0.24f, 0.05f, 5f);
            mesh.Box(V(0.13f, 1.12f, 0.3f), 0.23f, 0.24f, 0.05f, -5f);
            mesh.Colour = clay * 0.55f;
            mesh.Bar(V(0f, 0.86f, 0.3f), V(0f, 0.86f, 0.42f), 0.2f, 0.18f, 10);
            Shine(mesh, Ember, () => mesh.Bar(V(0f, 0.86f, 0.4f), V(0f, 0.86f, 0.425f), 0.13f, 0.13f, 9));
            mesh.Colour = Iron;
            for (int b = -1; b <= 1; b++) mesh.Bar(V(0.07f * b, 0.72f, 0.435f), V(0.07f * b, 1f, 0.435f), 0.012f, 0.012f, 4);
            Held(mesh, () =>
            {
                mesh.Colour = fired; // one ready to be thrown
                mesh.Bar(V(0.52f, 0.92f, 0.3f), V(0.52f, 1.08f, 0.3f), 0.09f, 0.17f, 9);
                mesh.Bar(V(0.52f, 1.08f, 0.3f), V(0.52f, 1.22f, 0.3f), 0.17f, 0.08f, 9);
                mesh.Bar(V(0.52f, 1.22f, 0.3f), V(0.52f, 1.3f, 0.3f), 0.08f, 0.11f, 9);
                mesh.Colour = PalaceProps.Bone;
                mesh.Bar(V(0.52f, 1.07f, 0.3f), V(0.52f, 1.09f, 0.3f), 0.175f, 0.175f, 9);
            });
        }

        /// <summary>The Butcher: all neck and forearms, a long stained apron, a cleaver as broad as a shield, a hook on a chain.</summary>
        private static void Rolf(PaintedMesh mesh, Color side)
        {
            Color shirt = PalaceProps.Hex(0xA99C8C), apron = PalaceProps.Hex(0xC8BBA2), stain = PalaceProps.Hex(0x7A3430), skin = PalaceProps.Hex(0x8F7F72);
            Person(mesh, shirt * 0.8f, Wool * 0.8f, 0.4f, 0.31f, side);
            mesh.Colour = skin;
            mesh.Bar(V(0f, 1.36f, 0f), V(0f, 1.52f, 0.02f), 0.2f, 0.17f, 9);
            mesh.Colour = stain * 0.8f; // a flat cap
            mesh.Bar(V(0f, 1.74f, 0.02f), V(0f, 1.8f, 0f), 0.18f, 0.2f, 9);
            mesh.Bar(V(0f, 1.8f, 0f), V(0f, 1.85f, -0.02f), 0.2f, 0.1f, 9);
            mesh.Colour = apron;
            mesh.Quad(V(-0.24f, 1.38f, 0.3f), V(0.24f, 1.38f, 0.3f), V(0.33f, 0.3f, 0.42f), V(-0.33f, 0.3f, 0.42f));
            mesh.Quad(V(-0.33f, 0.3f, 0.42f), V(0.33f, 0.3f, 0.42f), V(0.24f, 1.38f, 0.3f), V(-0.24f, 1.38f, 0.3f));
            mesh.Colour = stain;
            mesh.Quad(V(-0.16f, 1.08f, 0.34f), V(0.08f, 1.02f, 0.345f), V(0.2f, 0.42f, 0.425f), V(-0.04f, 0.36f, 0.43f));
            mesh.Bar(V(0.13f, 1.2f, 0.31f), V(0.13f, 1.2f, 0.335f), 0.05f, 0.05f, 7);
            mesh.Colour = Wood * 0.6f;
            mesh.Bar(V(0f, 0.92f, 0f), V(0f, 0.99f, 0f), 0.34f, 0.34f, 10);
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.5f, 0.8f, 0.2f), V(0.5f, 1.12f, 0.36f), 0.035f, 0.035f, 6);
                mesh.Colour = Steel * 1.15f;
                mesh.Box(V(0.5f, 1.08f, 0.5f), 0.035f, 0.52f, 0.36f);
                mesh.Colour = stain * 1.2f;
                mesh.Box(V(0.5f, 1.08f, 0.69f), 0.025f, 0.52f, 0.05f);
                mesh.Colour = Iron;
                mesh.Bar(V(-0.48f, 1.02f, 0.2f), V(-0.5f, 0.6f, 0.3f), 0.02f, 0.02f, 5);
                Vector3 last = HookAt(0);
                for (int i = 1; i <= 6; i++)
                {
                    Vector3 next = HookAt(i);
                    mesh.Bar(last, next, 0.03f, i == 6 ? 0f : 0.03f, 5);
                    last = next;
                }
            });
        }

        private static Vector3 HookAt(int i) => V(-0.5f, 0.5f - 0.13f * Mathf.Cos(i * 0.75f - 0.6f), 0.42f - 0.14f * Mathf.Cos(i * 0.75f + 0.5f));

        /// <summary>The Steeplejack: long and lean, a coil of rope across him, three rods on his back, a weathercock on his hat.</summary>
        private static void Emeric(PaintedMesh mesh, Color side)
        {
            Color coat = PalaceProps.Hex(0x4B5058), rope = PalaceProps.Hex(0xA89468), storm = PalaceProps.Hex(0xBFC4E0);
            Person(mesh, coat, coat * 0.7f, 0.27f, 0.22f, side);
            mesh.Colour = coat * 0.7f;
            mesh.Bar(V(0f, 1.7f, 0.01f), V(0f, 1.73f, 0.01f), 0.27f, 0.26f, 10);
            mesh.Bar(V(0f, 1.73f, 0.01f), V(0f, 1.86f, 0f), 0.15f, 0.11f, 9);
            mesh.Colour = Iron;
            mesh.Bar(V(0f, 1.86f, 0f), V(0f, 2.06f, 0f), 0.012f, 0.012f, 4);
            mesh.Colour = PalaceProps.Hex(0xB08D4C); // the cock turns with the wind
            mesh.Triangle(V(0f, 2.02f, 0.18f), V(0f, 2.06f, -0.06f), V(0f, 1.96f, -0.04f));
            mesh.Triangle(V(0f, 2.04f, -0.02f), V(0f, 2.16f, -0.2f), V(0f, 1.98f, -0.16f));
            mesh.Triangle(V(0f, 2.02f, 0.1f), V(0f, 2.13f, 0.14f), V(0f, 2.03f, 0.18f));
            Eyes(mesh, 0.05f, 1.62f, 0.15f, 0.028f);
            mesh.Colour = rope;
            for (int turn = 0; turn < 3; turn++)
            {
                float z = 0.235f + 0.025f * turn;
                mesh.Bar(V(-0.24f, 0.9f + 0.05f * turn, z), V(0.22f, 1.36f + 0.04f * turn, z - 0.04f), 0.024f, 0.024f, 5);
            }
            for (int r = -1; r <= 1; r++)
            {
                Vector3 foot = V(0.1f * r, 0.66f, -0.28f), top = V(0.26f * r, 1.95f + (r == 0 ? 0.06f : 0f), -0.4f);
                mesh.Colour = Iron * 1.2f;
                mesh.Bar(foot, top, 0.022f, 0.018f, 5);
                mesh.Colour = Steel;
                mesh.Bar(top, top + V(0.02f * r, 0.16f, -0.01f), 0.035f, 0f, 5);
            }
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.36f, 0.86f, 0.12f), V(0.36f, 1.05f, 0.62f), 0.028f, 0.028f, 6);
                mesh.Colour = Iron;
                mesh.Box(V(0.36f, 0.99f, 0.64f), 0.09f, 0.14f, 0.24f);
                Shine(mesh, storm, () =>
                {
                    Vector3 at = V(-0.34f, 1.0f, 0.3f); // and what he brought down in the other hand
                    mesh.Bar(at, at + V(-0.05f, 0.16f, 0.06f), 0.022f, 0.016f, 4);
                    mesh.Bar(at + V(-0.05f, 0.16f, 0.06f), at + V(0.05f, 0.24f, 0.08f), 0.016f, 0.014f, 4);
                    mesh.Bar(at + V(0.05f, 0.24f, 0.08f), at + V(-0.02f, 0.44f, 0.12f), 0.014f, 0f, 4);
                });
            });
        }

        /// <summary>The Knife-grinder: his wheel in its frame on his back, blades across his chest, one always in the hand.</summary>
        private static void Rafe(PaintedMesh mesh, Color side)
        {
            Color vest = PalaceProps.Hex(0x6B5A3E), stone = PalaceProps.Hex(0x9A9283), cloth = PalaceProps.Hex(0x8E4F3C);
            Person(mesh, vest, Fur, 0.3f, 0.25f, side);
            mesh.Colour = cloth; // a kerchief, knotted behind
            mesh.Bar(V(0f, 1.66f, 0f), V(0f, 1.8f, -0.02f), 0.17f, 0.09f, 8);
            mesh.Moving(PaintedMotion.Wind, 0.1f, 1.7f);
            mesh.Quad(V(-0.03f, 1.7f, -0.14f), V(0.05f, 1.72f, -0.14f), V(0.12f, 1.54f, -0.34f), V(0.02f, 1.5f, -0.34f));
            mesh.Still();
            mesh.Colour = Wood * 0.9f;
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Bar(V(0.16f * s, 0.62f, -0.26f), V(0.16f * s, 1.52f, -0.44f), 0.03f, 0.03f, 5);
                mesh.Bar(V(0.16f * s, 0.62f, -0.26f), V(0.16f * s, 1.1f, -0.7f), 0.026f, 0.026f, 5);
            }
            mesh.Colour = stone;
            mesh.Bar(V(-0.07f, 1.2f, -0.6f), V(0.07f, 1.2f, -0.6f), 0.36f, 0.36f, 16);
            mesh.Bar(V(0.05f, 1.2f, -0.6f), V(-0.07f, 1.2f, -0.6f), 0.36f, 0.36f, 16); // and its other face
            mesh.Colour = stone * 0.6f;
            mesh.Bar(V(-0.2f, 1.2f, -0.6f), V(0.2f, 1.2f, -0.6f), 0.05f, 0.05f, 7);
            for (int k = 0; k < 4; k++)
            {
                Vector3 at = V(-0.17f + 0.11f * k, 1.36f - 0.1f * k, 0.27f);
                mesh.Colour = Wood * 0.7f;
                mesh.Bar(at, at + V(0.03f, 0.1f, 0f), 0.02f, 0.02f, 4);
                mesh.Colour = Steel * 1.2f;
                mesh.Bar(at, at + V(-0.05f, -0.17f, 0.02f), 0.026f, 0f, 4);
            }
            Held(mesh, () =>
            {
                mesh.Colour = Wood * 0.8f;
                mesh.Bar(V(0.38f, 0.92f, 0.24f), V(0.38f, 0.98f, 0.4f), 0.026f, 0.026f, 5);
                mesh.Colour = Steel * 1.35f;
                mesh.Quad(V(0.38f, 0.93f, 0.4f), V(0.38f, 1.05f, 0.4f), V(0.38f, 1.16f, 0.84f), V(0.38f, 1.02f, 0.72f));
                mesh.Quad(V(0.395f, 1.02f, 0.72f), V(0.395f, 1.16f, 0.84f), V(0.395f, 1.05f, 0.4f), V(0.395f, 0.93f, 0.4f));
                Shine(mesh, Ember, () => mesh.Bar(V(0.388f, 0.92f, 0.42f), V(0.388f, 1.01f, 0.73f), 0.008f, 0.008f, 3)); // the edge
            });
        }

        /// <summary>The Laundress: wide skirts and a white cap, the full tub on her back, a beating paddle in both hands.</summary>
        private static void Joan(PaintedMesh mesh, Color side)
        {
            Color dress = PalaceProps.Hex(0x6E7F7C), linen = PalaceProps.Hex(0xD8D6CA), foam = PalaceProps.Hex(0xE4EAE4);
            Person(mesh, dress, dress * 0.75f, 0.43f, 0.27f, side);
            Apron(mesh, 0.18f, 0.4f, 0.42f);
            mesh.Colour = linen;
            mesh.Bar(V(0f, 1.6f, -0.03f), V(0f, 1.72f, -0.03f), 0.2f, 0.24f, 11);
            mesh.Bar(V(0f, 1.72f, -0.03f), V(0f, 1.86f, -0.05f), 0.24f, 0.07f, 11);
            mesh.Colour = Wood;
            mesh.Bar(V(0f, 0.92f, -0.44f), V(0f, 1.34f, -0.48f), 0.25f, 0.33f, 12);
            mesh.Colour = Iron;
            mesh.Bar(V(0f, 1.02f, -0.45f), V(0f, 1.06f, -0.455f), 0.285f, 0.29f, 12);
            mesh.Bar(V(0f, 1.24f, -0.47f), V(0f, 1.28f, -0.475f), 0.325f, 0.33f, 12);
            mesh.Colour = foam;
            for (int b = 0; b < 7; b++)
            {
                float turn = b / 7f * 2f * Mathf.PI, wide = 0.09f + 0.02f * (b % 3);
                Vector3 at = V(0.17f * Mathf.Cos(turn), 1.32f, -0.48f + 0.17f * Mathf.Sin(turn));
                mesh.Bar(at, at + V(0f, wide, 0f), wide, wide * 0.7f, 6);
            }
            mesh.Bar(V(0f, 1.34f, -0.48f), V(0f, 1.52f, -0.48f), 0.13f, 0.06f, 7);
            Held(mesh, () =>
            {
                mesh.Colour = Wood * 1.3f;
                mesh.Bar(V(-0.2f, 0.82f, 0.4f), V(0.3f, 1.12f, 0.42f), 0.028f, 0.028f, 6);
                Vector3 at = V(0.3f, 1.12f, 0.42f), on = V(0.38f, 0.23f, 0.02f), across = V(-0.055f, 0.095f, 0f);
                mesh.Quad(at - across, at + across, at + on + across, at + on - across);
                mesh.Quad(at + on - across + V(0f, 0f, 0.04f), at + on + across + V(0f, 0f, 0.04f), at + across + V(0f, 0f, 0.04f), at - across + V(0f, 0f, 0.04f));
                mesh.Quad(at + across, at + across + V(0f, 0f, 0.04f), at + on + across + V(0f, 0f, 0.04f), at + on + across);
            });
        }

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
