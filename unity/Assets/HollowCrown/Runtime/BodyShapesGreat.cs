using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>The great monsters of the two pits, one body for each kind there is (content/monsters/camps.json).</summary>
    public static partial class BodyShapes
    {
        private enum HoundKind { Ember, Barrow, Thorn, Gale, Moor }

        private enum GaolerKind { Rams, Lashes, Keys }

        /// <summary>The light over a moor at night, which leads people off the path.</summary>
        private static readonly Color Wisp = PalaceProps.Hex(0xC4DCA0);

        /// <summary>
        /// The dead king's dog, grown with waiting: a cage of ribs with one candle left burning in it, a long grey head, and
        /// a collar whose chain has snapped. Each kind wears where it has waited.
        /// </summary>
        private static void Hound(PaintedMesh mesh, HoundKind kind)
        {
            (Color hide, Color grey) = Coat(kind);
            for (int i = 0; i < 4; i++) // haunches and shoulders go with the legs
            {
                float x = i % 2 == 0 ? -0.36f : 0.36f, z = i < 2 ? -0.82f : 0.66f;
                Leg(mesh, x, z, 1.05f, 0.2f, i == 0 || i == 3 ? 0f : 0.5f, hide * 0.8f, 0.5f);
                mesh.Colour = hide * 0.95f;
                mesh.Box(V(x, 0f, z + 0.12f), 0.28f, 0.12f, 0.44f); // paws
            }
            mesh.Colour = hide;
            mesh.Bar(V(0f, 1.12f, -1.05f), V(0f, 1.2f, -0.55f), 0.34f, 0.4f, 9);
            mesh.Bar(V(0f, 1.3f, 0.42f), V(0f, 1.42f, 0.95f), 0.5f, 0.42f, 9);
            mesh.Colour = hide * 1.15f; // the spine
            mesh.Bar(V(0f, 1.52f, -0.65f), V(0f, 1.72f, 0.55f), 0.12f, 0.16f, 6);
            for (int r = 0; r < 5; r++) // the ribs, open, a light behind them
            {
                float z = -0.48f + 0.23f * r, top = 1.54f + 0.035f * r, wide = 0.42f + 0.03f * r;
                mesh.Colour = PalaceProps.Bone * (0.72f + 0.04f * r);
                for (int s = -1; s <= 1; s += 2)
                {
                    mesh.Bar(V(0.08f * s, top, z), V(wide * s, 1.28f, z + 0.03f), 0.05f, 0.05f, 5);
                    mesh.Bar(V(wide * s, 1.28f, z + 0.03f), V(0.16f * s, 0.88f, z + 0.06f), 0.05f, 0.035f, 5);
                }
            }
            PalaceProps.Candle(mesh, V(0f, 0.92f, -0.02f), 0.13f, 0.22f, 0.3f);
            Shine(mesh, kind == HoundKind.Moor ? Wisp * 0.7f : Ember * 0.7f, () => mesh.Bar(V(0f, 0.9f, -0.5f), V(0f, 0.92f, 0.5f), 0.1f, 0.12f, 6)); // what it lights inside
            mesh.Moving(PaintedMotion.Wind, 0.06f, 1.3f);
            for (int t = 0; t < 14; t++) // a mane of what is left of its coat
            {
                float side = 0.11f * (t % 5 - 2), z = 0.78f - 0.1f * (t / 2);
                mesh.Colour = hide * (t % 2 == 0 ? 1.3f : 0.95f);
                mesh.Bar(V(side, 1.66f, z), V(side * 2f, 2f - 0.02f * t, z - 0.24f), 0.09f, 0f, 4);
            }
            mesh.Still();
            mesh.Colour = hide * 1.05f;
            mesh.Bar(V(0f, 1.48f, 0.85f), V(0f, 1.78f, 1.2f), 0.36f, 0.27f, 8);
            mesh.Colour = Iron * 1.4f; // the collar and its last links
            mesh.Bar(V(0f, 1.52f, 0.95f), V(0f, 1.62f, 1.06f), 0.4f, 0.37f, 10);
            for (int l = 0; l < 4; l++) mesh.Box(V(0.03f * (l % 2 * 2 - 1), 1.1f - 0.13f * l, 1.18f), l % 2 == 0 ? 0.15f : 0.06f, 0.13f, l % 2 == 0 ? 0.06f : 0.15f);
            mesh.Colour = grey;
            mesh.Bar(V(0f, 1.82f, 1.05f), V(0f, 1.8f, 1.42f), 0.27f, 0.23f, 8);
            mesh.Bar(V(0f, 1.8f, 1.4f), V(0f, 1.66f, 1.85f), 0.19f, 0.11f, 7);
            mesh.Colour = grey * 0.7f; // the jaw, hanging
            mesh.Bar(V(0f, 1.64f, 1.32f), V(0f, 1.45f, 1.75f), 0.12f, 0.07f, 6);
            mesh.Colour = PalaceProps.Feather;
            mesh.Box(V(0f, 1.66f, 1.86f), 0.13f, 0.1f, 0.08f);
            mesh.Colour = PalaceProps.Bone;
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Bar(V(0.08f * s, 1.64f, 1.74f), V(0.08f * s, 1.48f, 1.78f), 0.03f, 0f, 4);
                mesh.Bar(V(0.1f * s, 1.65f, 1.55f), V(0.1f * s, 1.54f, 1.57f), 0.025f, 0f, 4);
            }
            mesh.Colour = hide * 0.9f; // ears, laid back
            for (int s = -1; s <= 1; s += 2) mesh.Bar(V(0.18f * s, 2f, 1.12f), V(0.3f * s, 2.16f, 0.82f), 0.11f, 0f, 5);
            Eyes(mesh, 0.15f, 1.88f, 1.4f, 0.085f);
            mesh.Moving(PaintedMotion.Wind, 0.25f, 1.1f);
            mesh.Colour = hide * 1.1f;
            mesh.Bar(V(0f, 1.2f, -1.02f), V(0f, 0.85f, -1.5f), 0.11f, 0.07f, 6);
            mesh.Bar(V(0f, 0.85f, -1.5f), V(0f, 0.75f, -1.85f), 0.07f, 0f, 6);
            mesh.Still();
            Worn(mesh, kind, hide);
        }

        private static (Color Hide, Color Grey) Coat(HoundKind kind) => kind switch
        {
            HoundKind.Ember => (PalaceProps.Hex(0x3A2E2C), PalaceProps.Hex(0x7C6C64)),
            HoundKind.Barrow => (PalaceProps.Hex(0x6A5A46), PalaceProps.Hex(0x9A8C74)),
            HoundKind.Thorn => (PalaceProps.Hex(0x7A7146), PalaceProps.Hex(0xA8A07C)),
            HoundKind.Gale => (PalaceProps.Hex(0x94928E), PalaceProps.Hex(0xC6C2B8)),
            _ => (PalaceProps.Hex(0x33403A), PalaceProps.Hex(0x7E8C7C)),
        };

        /// <summary>What tells one kind from another from above: along its back, where the player looks.</summary>
        private static void Worn(PaintedMesh mesh, HoundKind kind, Color hide)
        {
            switch (kind)
            {
                case HoundKind.Ember: // it burns along the spine
                    for (int f = 0; f < 5; f++)
                    {
                        mesh.Phase = 0.21f * f;
                        PalaceProps.Fire(mesh, V(0f, 1.58f + 0.03f * f, -0.62f + 0.3f * f), 0.21f, 0.42f);
                    }
                    mesh.Phase = 0f;
                    mesh.Still();
                    break;
                case HoundKind.Barrow: // the stones of the grave it lay on
                    for (int t = 0; t < 7; t++)
                    {
                        float x = t % 2 == 0 ? -0.24f : 0.24f, z = -0.85f + 0.27f * t;
                        mesh.Colour = PalaceProps.Stone * (t % 2 == 0 ? 1.25f : 0.8f);
                        mesh.Box(V(x, 1.4f + 0.03f * t, z), 0.34f, 0.38f + 0.06f * (t % 3), 0.13f, 14f * (t % 3 - 1));
                    }
                    break;
                case HoundKind.Thorn: // the hedge has grown through it
                    for (int t = 0; t < 30; t++)
                    {
                        int row = t % 5 - 2;
                        float z = -0.95f + 0.32f * (t / 5), spread = 0.17f * row;
                        mesh.Colour = t % 3 == 0 ? PalaceProps.Bone * 0.9f : PalaceProps.Wood * 0.8f;
                        mesh.Bar(V(spread, 1.5f - 0.05f * row * row, z), V(spread * 3.2f, 2.02f - 0.13f * row * row, z - 0.16f), 0.06f, 0f, 4);
                    }
                    break;
                case HoundKind.Gale: // the wind has never let go of its coat
                    for (int t = 0; t < 18; t++)
                    {
                        float side = t % 2 == 0 ? -1f : 1f, z = 0.7f - 0.085f * t;
                        mesh.Phase = 0.13f * t;
                        mesh.Moving(PaintedMotion.Wind, 0.16f, 1.3f);
                        mesh.Colour = hide * (t % 3 == 0 ? 1.25f : 1.05f);
                        mesh.Bar(V(0.16f * side, 1.62f, z), V((0.5f + 0.02f * t) * side, 1.5f, z - 0.85f), 0.08f, 0f, 4);
                    }
                    mesh.Phase = 0f;
                    mesh.Still();
                    break;
                default: // reeds, and the lights that lead people off the path
                    mesh.Moving(PaintedMotion.Wind, 0.1f, 1.4f);
                    for (int t = 0; t < 16; t++)
                    {
                        float x = 0.13f * (t % 4 - 1.5f), z = -0.8f + 0.11f * t;
                        mesh.Colour = t % 2 == 0 ? PalaceProps.Hedge * 1.3f : PalaceProps.HedgeTip;
                        mesh.Bar(V(x, 1.5f, z), V(x * 1.9f, 2.02f + 0.04f * (t % 3), z - 0.1f), 0.045f, 0.015f, 4);
                    }
                    mesh.Still();
                    for (int l = 0; l < 4; l++)
                    {
                        float x = l % 2 == 0 ? -0.34f : 0.34f, z = -0.6f + 0.4f * l;
                        Shine(mesh, Wisp, () => mesh.Bar(V(x, 1.66f, z), V(x, 1.86f, z), 0.13f, 0f, 6));
                    }
                    break;
            }
        }

        /// <summary>A giant in a robe of his own keys, and for a head the lamp of the cells he still guards. Each carries what he kept order with.</summary>
        private static void Gaoler(PaintedMesh mesh, GaolerKind kind)
        {
            Color robe = PalaceProps.Hex(kind == GaolerKind.Rams ? 0x54463A : kind == GaolerKind.Lashes ? 0x4E3C4A : 0x3E3B47);
            for (int f = 0; f < 11; f++) // folds
            {
                mesh.Colour = robe * (f % 2 == 0 ? 1.1f : 0.85f);
                mesh.Moving(PaintedMotion.Wind, 0.03f, 1.9f);
                mesh.Quad(Around(f / 11f, 1.3f, 0f), Around(f / 11f, 0.7f, 1.9f), Around((f + 1f) / 11f, 0.7f, 1.9f), Around((f + 1f) / 11f, 1.3f, 0f));
            }
            mesh.Still();
            mesh.Colour = Iron * 0.9f;
            mesh.Bar(V(0f, 1.75f, 0f), V(0f, 2.2f, 0f), 1.15f, 0.5f, 10);
            mesh.Colour = Iron * 1.3f;
            for (int r = 0; r < 10; r++) mesh.Bar(Around((r + 0.5f) / 10f, 1.0f, 1.86f), Around((r + 0.5f) / 10f, 1.12f, 1.98f), 0.07f, 0.03f, 5);
            mesh.Colour = Iron;
            mesh.Bar(V(0f, 2.18f, 0.05f), V(0f, 2.26f, 0.05f), 0.44f, 0.44f, 9);
            for (int b = 0; b < 8; b++) mesh.Bar(Around(b / 8f, 0.38f, 2.24f) + V(0f, 0f, 0.05f), Around(b / 8f, 0.38f, 2.85f) + V(0f, 0f, 0.05f), 0.035f, 0.035f, 4);
            mesh.Bar(V(0f, 2.84f, 0.05f), V(0f, 3.25f, 0.05f), 0.48f, 0f, 9);
            PalaceProps.Fire(mesh, V(0f, 2.27f, 0.05f), 0.25f, 0.5f);
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Phase = s < 0 ? 0.5f : 0f;
                mesh.Moving(PaintedMotion.Step, 0.15f, 1.95f);
                mesh.Colour = robe * 1.2f;
                mesh.Bar(V(0.95f * s, 1.95f, 0.05f), V(1.3f * s, 1.15f, 0.7f), 0.28f, 0.24f, 7);
                mesh.Colour = Skin * 0.75f;
                mesh.Box(V(1.32f * s, 0.95f, 0.8f), 0.3f, 0.28f, 0.3f);
                mesh.Colour = Iron * 1.2f;
                if (s > 0) Carried(mesh, kind);
                else // and the ring with the keys to all of them
                {
                    mesh.Ring(V(-1.4f, 0.93f, 1.15f), 0.24f, 0.32f, 12);
                    for (int k = 0; k < 6; k++) mesh.Bar(V(-1.4f, 0.92f, 1.15f) + Around(k / 6f, 0.28f, 0f), V(-1.4f, 0.9f, 1.15f) + Around(k / 6f + 0.03f, 0.62f, 0f), 0.03f, 0.05f, 4);
                }
                mesh.Still();
            }
            mesh.Phase = 0f;
        }

        /// <summary>In his right hand, out in front of him: a gate-ram, a scourge of chains, or the key to every cell.</summary>
        private static void Carried(PaintedMesh mesh, GaolerKind kind)
        {
            switch (kind)
            {
                case GaolerKind.Rams:
                    mesh.Colour = PalaceProps.WoodPale;
                    mesh.Bar(V(1.32f, 1.05f, -0.4f), V(1.32f, 1.12f, 1.75f), 0.17f, 0.17f, 8);
                    mesh.Colour = Iron * 1.35f;
                    for (int b = 0; b < 3; b++) mesh.Bar(V(1.32f, 1.07f + 0.02f * b, -0.2f + 0.8f * b), V(1.32f, 1.07f + 0.02f * b, -0.08f + 0.8f * b), 0.21f, 0.21f, 8);
                    mesh.Box(V(1.32f, 0.88f, 1.9f), 0.42f, 0.5f, 0.42f);
                    mesh.Bar(V(1.32f, 1.13f, 2.05f), V(1.32f, 1.05f, 2.45f), 0.2f, 0.12f, 7);
                    mesh.Colour = PalaceProps.Bone;
                    for (int s = -1; s <= 1; s += 2) // its horns, curled back
                    {
                        mesh.Bar(V(1.32f + 0.18f * s, 1.32f, 1.95f), V(1.32f + 0.46f * s, 1.38f, 1.75f), 0.1f, 0.08f, 6);
                        mesh.Bar(V(1.32f + 0.46f * s, 1.38f, 1.75f), V(1.32f + 0.56f * s, 1.24f, 2.08f), 0.08f, 0.05f, 6);
                        mesh.Bar(V(1.32f + 0.56f * s, 1.24f, 2.08f), V(1.32f + 0.4f * s, 1.16f, 2.28f), 0.05f, 0f, 6);
                    }
                    break;
                case GaolerKind.Lashes:
                    mesh.Colour = PalaceProps.Wood;
                    mesh.Bar(V(1.32f, 1.05f, 0.3f), V(1.32f, 1.25f, 1.25f), 0.08f, 0.1f, 7);
                    for (int c = 0; c < 5; c++)
                    {
                        float spread = 0.26f * (c - 2);
                        mesh.Moving(PaintedMotion.Step, 0.15f, 1.95f);
                        for (int l = 0; l < 6; l++) // links, falling to the ground before him
                        {
                            float far = l / 5f;
                            mesh.Colour = Iron * (l % 2 == 0 ? 1.45f : 1.1f);
                            mesh.Box(V(1.32f + spread * far, 1.18f - 1.05f * far * far, 1.3f + 0.75f * far), l % 2 == 0 ? 0.14f : 0.07f, 0.09f, 0.19f, 20f * (c - 2) * far);
                        }
                        mesh.Colour = PalaceProps.Bone * 0.8f;
                        mesh.Bar(V(1.32f + spread, 0.18f, 2.1f), V(1.32f + spread * 1.2f, 0.1f, 2.35f), 0.07f, 0f, 5);
                    }
                    break;
                default:
                    mesh.Colour = PalaceProps.Bone * 0.85f; // as long as he is tall, of old bone
                    mesh.Bar(V(1.32f, 1.08f, 0f), V(1.32f, 1.12f, 2.1f), 0.075f, 0.075f, 7);
                    mesh.Ring(V(1.32f, 1.08f, -0.3f), 0.18f, 0.36f, 12);
                    mesh.Bar(V(1.32f, 1.04f, 0.02f), V(1.32f, 1.05f, 0.1f), 0.15f, 0.15f, 7);
                    for (int t = 0; t < 3; t++) mesh.Box(V(1.32f - 0.22f, 1.04f, 1.6f + 0.21f * t), t == 1 ? 0.3f : 0.42f, 0.14f, 0.12f);
                    break;
            }
        }
    }
}
