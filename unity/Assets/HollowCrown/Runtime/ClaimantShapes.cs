using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>The nine Claimants whose models are still to come (docs/THEME.md §4: tool, silhouette from above, own colours).</summary>
    public static partial class BodyShapes
    {
        /// <summary>Somebody about 1.8 m tall in a coat, with a collar in the side's colour; the head is bare.</summary>
        private static void Person(PaintedMesh mesh, Color coat, Color legs, float hem, float shoulders, Color side)
        {
            Legs(mesh, 0.13f, 0.75f, 0.16f, legs);
            mesh.Moving(PaintedMotion.Wind, 0.05f, 1f);
            mesh.Colour = coat * 0.9f;
            mesh.Bar(V(0f, 0.42f, 0f), V(0f, 1f, 0f), hem, 0.2f, 8);
            mesh.Still();
            mesh.Colour = coat;
            mesh.Bar(V(0f, 0.95f, 0f), V(0f, 1.4f, 0f), 0.2f, shoulders, 8);
            Arm(mesh, -1, shoulders, coat);
            Arm(mesh, 1, shoulders, coat);
            mesh.Colour = side;
            mesh.Bar(V(0f, 1.3f, -0.03f), V(0f, 1.5f, 0f), shoulders + 0.12f, 0.13f, 9);
            mesh.Colour = Skin;
            mesh.Bar(V(0f, 1.46f, 0.02f), V(0f, 1.76f, 0.04f), 0.12f, 0.12f, 7);
        }

        private static void Arm(PaintedMesh mesh, int s, float shoulders, Color coat)
        {
            mesh.Phase = s < 0 ? 0.5f : 0f;
            mesh.Moving(PaintedMotion.Step, 0.25f, 1.38f);
            mesh.Colour = coat * 1.1f;
            mesh.Bar(V(shoulders * s, 1.36f, 0f), V((shoulders + 0.08f) * s, 0.98f, 0.22f), 0.08f, 0.065f, 5);
            mesh.Colour = Skin;
            mesh.Bar(V((shoulders + 0.08f) * s, 0.98f, 0.22f), V((shoulders + 0.08f) * s, 0.94f, 0.31f), 0.06f, 0.05f, 5);
            mesh.Still();
            mesh.Phase = 0f;
        }

        /// <summary>A long thing in the right hand, going with the arm.</summary>
        private static void Held(PaintedMesh mesh, System.Action paint)
        {
            mesh.Moving(PaintedMotion.Step, 0.06f, 1.38f);
            paint();
            mesh.Still();
        }

        /// <summary>The Royal Mason: the widest, square slabs for shoulders, a maul.</summary>
        private static void Brakka(PaintedMesh mesh, Color side)
        {
            Color lime = PalaceProps.Hex(0xC9BC9F), clay = PalaceProps.Hex(0xA8703F);
            Person(mesh, clay, clay * 0.6f, 0.4f, 0.4f, side);
            mesh.Colour = lime;
            mesh.Box(V(-0.47f, 1.28f, 0f), 0.36f, 0.22f, 0.5f, 4f);
            mesh.Box(V(0.47f, 1.28f, 0f), 0.36f, 0.22f, 0.5f, -4f);
            mesh.Box(V(0f, 0.5f, 0.3f), 0.36f, 0.6f, 0.06f);
            mesh.Colour = clay * 0.8f;
            mesh.Bar(V(0f, 1.74f, 0.03f), V(0f, 1.84f, 0.02f), 0.15f, 0.1f, 7);
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.5f, 0.85f, -0.25f), V(0.52f, 1.1f, 0.92f), 0.04f, 0.04f, 5);
                mesh.Colour = PalaceProps.Stone * 1.1f;
                mesh.Box(V(0.52f, 0.92f, 0.95f), 0.52f, 0.32f, 0.3f);
            });
        }

        /// <summary>The Oathbound: a shield as big as a door, bent to a half moon, with his vows nailed to it.</summary>
        private static void Grael(PaintedMesh mesh, Color side)
        {
            Color steel = PalaceProps.Hex(0x9AA0A0), parchment = PalaceProps.Hex(0xE6DAB8);
            Person(mesh, steel * 0.85f, steel * 0.55f, 0.32f, 0.31f, side);
            mesh.Colour = steel * 1.1f;
            mesh.Bar(V(0f, 1.5f, 0.02f), V(0f, 1.86f, 0.02f), 0.16f, 0.12f, 8);
            mesh.Colour = side;
            mesh.Box(V(0f, 1.82f, -0.04f), 0.05f, 0.14f, 0.34f);
            const int plates = 7;
            for (int p = 0; p < plates; p++)
            {
                float a = 0.25f + (p - plates / 2f) * 0.055f, b = a + 0.055f, edge = Mathf.Abs(p - 3) * 0.05f;
                Vector3 low = V(-0.08f, 0.22f + edge, -0.04f), high = V(-0.08f, 1.4f - edge, -0.04f);
                mesh.Colour = steel * (p % 2 == 0 ? 0.95f : 0.8f);
                mesh.Quad(Around(a, 0.62f, 0f) + low, Around(a, 0.6f, 0f) + high, Around(b, 0.6f, 0f) + high, Around(b, 0.62f, 0f) + low);
                mesh.Colour = steel * 1.25f; // its rim, seen from above
                mesh.Quad(Around(a, 0.52f, 0f) + high, Around(a, 0.64f, 0f) + high, Around(b, 0.64f, 0f) + high, Around(b, 0.52f, 0f) + high);
                if (p % 2 == 0) continue;
                mesh.Colour = parchment;
                float y = 0.75f + 0.12f * (p % 3);
                mesh.Quad(Around(a + 0.01f, 0.65f, y) + V(-0.08f, 0f, -0.04f), Around(a + 0.01f, 0.65f, y + 0.26f) + V(-0.08f, 0f, -0.04f), Around(b - 0.01f, 0.65f, y + 0.26f) + V(-0.08f, 0f, -0.04f), Around(b - 0.01f, 0.65f, y) + V(-0.08f, 0f, -0.04f));
            }
        }

        /// <summary>The Turncloak: small, a ragged diamond of a coat worn inside out, a pair of blades.</summary>
        private static void Kesh(PaintedMesh mesh, Color side)
        {
            Color moth = PalaceProps.Hex(0x7C7466), sour = PalaceProps.Hex(0x8C9A3C);
            mesh.Place(HollowCrown.Sim.Core.Vec2.Zero, 0f, new HollowCrown.Sim.Core.Vec2(0f, 1f), 0.92f, 0f);
            Person(mesh, sour * 0.85f, moth * 0.6f, 0.26f, 0.24f, side);
            mesh.Moving(PaintedMotion.Wind, 0.1f, 1.45f);
            for (int c = 0; c < 4; c++)
                for (int half = 0; half < 2; half++)
                {
                    float a = 0.25f * c + 0.125f * half, b = a + 0.125f; // corners at the front, back and sides, torn between
                    float ra = half == 0 ? 0.56f : 0.36f, rb = half == 0 ? 0.36f : 0.56f, ya = half == 0 ? 0.55f : 0.85f, yb = half == 0 ? 0.85f : 0.55f;
                    if (c == 1 && half == 0 || c == 0 && half == 1) (ra, rb) = (ra * 0.8f, rb * 0.8f);
                    mesh.Colour = moth * (half == 0 ? 1.05f : 0.85f);
                    mesh.Quad(Around(a, 0.14f, 1.45f), Around(a, ra, ya), Around(b, rb, yb), Around(b, 0.14f, 1.45f));
                }
            mesh.Still();
            mesh.Colour = side;
            mesh.Bar(V(0f, 1.36f, -0.02f), V(0f, 1.52f, 0f), 0.24f, 0.13f, 6);
            mesh.Colour = moth * 0.7f;
            mesh.Bar(V(0f, 1.6f, 0f), V(0f, 1.9f, -0.12f), 0.16f, 0f, 6);
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Phase = s < 0 ? 0.5f : 0f;
                mesh.Moving(PaintedMotion.Step, 0.25f, 1.38f);
                mesh.Colour = Steel * 1.15f;
                mesh.Triangle(V(0.32f * s, 0.98f, 0.28f), V(0.4f * s, 0.96f, 0.32f), V(0.3f * s, 1f, 0.86f));
                mesh.Still();
            }
            mesh.Phase = 0f;
        }

        /// <summary>The Headsman: a tall wedge, a hood, a broad square sword behind him.</summary>
        private static void Mordaunt(PaintedMesh mesh, Color side)
        {
            Color leather = PalaceProps.Hex(0x3A353A), bone = PalaceProps.Hex(0xD9CFB4);
            mesh.Place(HollowCrown.Sim.Core.Vec2.Zero, 0f, new HollowCrown.Sim.Core.Vec2(0f, 1f), 1.05f, 0f);
            Person(mesh, leather, leather * 0.8f, 0.3f, 0.36f, side);
            mesh.Colour = leather * 0.8f;
            mesh.Bar(V(0f, 1.44f, 0f), V(0f, 1.88f, -0.06f), 0.19f, 0.03f, 7);
            mesh.Colour = bone; // the mask
            mesh.Quad(V(-0.07f, 1.54f, 0.17f), V(-0.09f, 1.72f, 0.13f), V(0.09f, 1.72f, 0.13f), V(0.07f, 1.54f, 0.17f));
            mesh.Colour = Steel;
            Vector3 hilt = V(0.36f, 1.5f, -0.24f), tip = V(-0.42f, 0.5f, -0.62f), wide = V(0.09f, -0.07f, 0f);
            mesh.Quad(hilt - wide, hilt + wide, tip + wide * 1.3f, tip - wide * 1.3f);
            mesh.Colour = bone * 0.8f;
            mesh.Bar(hilt, hilt + V(0.18f, 0.23f, 0.09f), 0.03f, 0.035f, 5);
            mesh.Bar(hilt - wide * 1.7f, hilt + wide * 1.7f, 0.03f, 0.03f, 4);
        }

        /// <summary>The Court Scribe: thin, a round hat, a pen as long as a staff, a ledger on a chain.</summary>
        private static void Quill(PaintedMesh mesh, Color side)
        {
            Color ink = PalaceProps.Hex(0x5D4A92), paper = PalaceProps.Hex(0xEFE6CC);
            Person(mesh, ink, ink * 0.6f, 0.3f, 0.2f, side);
            mesh.Colour = ink * 0.8f;
            mesh.Bar(V(0f, 1.71f, 0.02f), V(0f, 1.75f, 0.02f), 0.36f, 0.34f, 14);
            mesh.Colour = ink;
            mesh.Bar(V(0f, 1.74f, 0.02f), V(0f, 1.9f, 0f), 0.17f, 0.13f, 8);
            mesh.Colour = paper;
            mesh.Box(V(-0.3f, 0.72f, 0.05f), 0.1f, 0.3f, 0.24f);
            Held(mesh, () =>
            {
                mesh.Colour = PalaceProps.Night * 1.5f;
                mesh.Bar(V(0.32f, 0.35f, 0.62f), V(0.32f, 1.2f, 0.2f), 0.012f, 0.03f, 4);
                mesh.Colour = paper;
                mesh.Quad(V(0.32f, 1f, 0.3f), V(0.17f, 1.45f, 0f), V(0.32f, 1.9f, -0.14f), V(0.33f, 1.4f, 0.1f));
                mesh.Colour = paper * 0.85f;
                mesh.Quad(V(0.32f, 1f, 0.3f), V(0.47f, 1.45f, 0f), V(0.32f, 1.9f, -0.14f), V(0.33f, 1.4f, 0.1f));
            });
        }

        /// <summary>The Huntmistress: a long bow across, a collar of antlers, a reel at the hip.</summary>
        private static void Ilse(PaintedMesh mesh, Color side)
        {
            Color bark = PalaceProps.Hex(0x6B4E35), moss = PalaceProps.Hex(0x6F8248);
            Person(mesh, moss, bark * 0.8f, 0.3f, 0.24f, side);
            mesh.Colour = bark;
            mesh.Bar(V(0f, 1.6f, 0f), V(0f, 1.86f, -0.1f), 0.15f, 0.05f, 7);
            mesh.Colour = PalaceProps.Bone;
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Bar(V(0.18f * s, 1.42f, -0.1f), V(0.42f * s, 1.66f, -0.2f), 0.035f, 0.025f, 4);
                mesh.Bar(V(0.42f * s, 1.66f, -0.2f), V(0.5f * s, 1.9f, -0.12f), 0.025f, 0f, 4);
                mesh.Bar(V(0.34f * s, 1.58f, -0.17f), V(0.56f * s, 1.66f, -0.34f), 0.025f, 0f, 4);
            }
            mesh.Colour = Iron;
            mesh.Bar(V(-0.28f, 0.9f, -0.02f), V(-0.38f, 0.9f, -0.02f), 0.11f, 0.11f, 9);
            Held(mesh, () =>
            {
                mesh.Colour = bark * 1.3f;
                Vector3 last = V(-0.75f, 1.02f, 0.2f);
                for (int i = 1; i <= 8; i++)
                {
                    float a = i / 8f * 2f - 1f;
                    Vector3 next = V(0.75f * a, 1.02f, 0.52f - 0.32f * a * a);
                    mesh.Bar(last, next, 0.03f, 0.03f, 4);
                    last = next;
                }
                mesh.Colour = Steel * 1.2f; // trap wire
                mesh.Bar(V(-0.75f, 1.02f, 0.2f), V(0.75f, 1.02f, 0.2f), 0.009f, 0.009f, 3);
            });
        }

        /// <summary>The Siege Engineer: a square frame on her back, a crank in her hand.</summary>
        private static void Rook(PaintedMesh mesh, Color side)
        {
            Color oak = PalaceProps.Hex(0x8A6238), verdigris = PalaceProps.Hex(0x4F9A86);
            Person(mesh, oak * 0.75f, oak * 0.5f, 0.27f, 0.27f, side);
            mesh.Colour = verdigris;
            mesh.Bar(V(0f, 1.68f, 0.02f), V(0f, 1.84f, 0f), 0.16f, 0.08f, 7);
            mesh.Box(V(0f, 1.6f, 0.13f), 0.24f, 0.08f, 0.06f); // goggles
            mesh.Colour = oak;
            Vector3 a = V(-0.52f, 0.7f, -0.26f), b = V(0.52f, 0.7f, -0.26f), c = V(0.52f, 1.62f, -0.5f), d = V(-0.52f, 1.62f, -0.5f);
            mesh.Bar(a, b, 0.05f, 0.05f, 4);
            mesh.Bar(b, c, 0.05f, 0.05f, 4);
            mesh.Bar(c, d, 0.05f, 0.05f, 4);
            mesh.Bar(d, a, 0.05f, 0.05f, 4);
            mesh.Colour = oak * 0.8f;
            mesh.Bar(a, c, 0.035f, 0.035f, 4);
            mesh.Bar(b, d, 0.035f, 0.035f, 4);
            mesh.Colour = verdigris;
            foreach (Vector3 corner in new[] { a, b, c, d }) mesh.Box(corner - V(0f, 0.08f, 0f), 0.16f, 0.16f, 0.16f);
            mesh.Bar(V(0f, 1.1f, -0.3f), V(0f, 1.18f, -0.48f), 0.12f, 0.12f, 8);
            Held(mesh, () =>
            {
                mesh.Colour = Iron * 1.2f;
                mesh.Bar(V(0.35f, 0.95f, 0.3f), V(0.35f, 1f, 0.72f), 0.03f, 0.03f, 4);
                mesh.Bar(V(0.22f, 1f, 0.72f), V(0.48f, 1f, 0.72f), 0.045f, 0.045f, 5);
            });
        }

        /// <summary>The Dead Queen's Gardener: a straw hat, a perfect circle; a long hoe, a satchel of seed.</summary>
        private static void Sorrel(PaintedMesh mesh, Color side)
        {
            Color rose = PalaceProps.Hex(0xC98A94), leaf = PalaceProps.Hex(0x7FA05A), straw = PalaceProps.Hex(0xC9B27A);
            Person(mesh, leaf, Wool * 0.7f, 0.33f, 0.23f, side);
            mesh.Colour = straw * 0.92f;
            mesh.Bar(V(0f, 1.66f, 0.02f), V(0f, 1.75f, 0.02f), 0.47f, 0.16f, 18);
            mesh.Colour = rose;
            mesh.Bar(V(0f, 1.74f, 0.02f), V(0f, 1.78f, 0.02f), 0.175f, 0.165f, 10);
            mesh.Colour = straw * 1.05f;
            mesh.Bar(V(0f, 1.77f, 0.02f), V(0f, 1.88f, 0.02f), 0.15f, 0.1f, 9);
            mesh.Colour = Wood;
            mesh.Box(V(-0.33f, 0.7f, -0.04f), 0.14f, 0.26f, 0.3f);
            Held(mesh, () =>
            {
                mesh.Colour = Wood * 1.2f;
                mesh.Bar(V(0.36f, 1.5f, -0.45f), V(0.36f, 0.6f, 0.85f), 0.025f, 0.025f, 4);
                mesh.Colour = Iron * 1.2f;
                mesh.Box(V(0.36f, 0.42f, 0.86f), 0.26f, 0.2f, 0.04f);
            });
        }

        /// <summary>The Abbess: a habit like a bell, a ring of candles on her shoulders, a bell on a crook.</summary>
        private static void Wren(PaintedMesh mesh, Color side)
        {
            Color wax = PalaceProps.Hex(0xF2EAD6), plum = PalaceProps.Hex(0x7A4C68), bronze = PalaceProps.Hex(0x93764C);
            mesh.Moving(PaintedMotion.Wind, 0.025f, 1f);
            for (int f = 0; f < 10; f++)
            {
                mesh.Colour = plum * (f % 2 == 0 ? 1f : 0.82f);
                mesh.Quad(Around(f / 10f, 0.55f, 0.02f), Around(f / 10f, 0.36f, 0.5f), Around((f + 1f) / 10f, 0.36f, 0.5f), Around((f + 1f) / 10f, 0.55f, 0.02f));
                mesh.Quad(Around(f / 10f, 0.36f, 0.5f), Around(f / 10f, 0.24f, 1.1f), Around((f + 1f) / 10f, 0.24f, 1.1f), Around((f + 1f) / 10f, 0.36f, 0.5f));
            }
            mesh.Still();
            mesh.Colour = plum;
            mesh.Bar(V(0f, 1.05f, 0f), V(0f, 1.38f, 0f), 0.24f, 0.28f, 9);
            Arm(mesh, -1, 0.26f, plum);
            Arm(mesh, 1, 0.26f, plum);
            mesh.Colour = side;
            mesh.Bar(V(0f, 1.3f, 0f), V(0f, 1.48f, 0f), 0.4f, 0.14f, 10);
            mesh.Colour = wax;
            mesh.Bar(V(0f, 1.44f, 0f), V(0f, 1.84f, -0.03f), 0.17f, 0.1f, 8);
            mesh.Colour = Skin;
            mesh.Box(V(0f, 1.54f, 0.12f), 0.15f, 0.18f, 0.05f);
            for (int c = 0; c < 7; c++) PalaceProps.Candle(mesh, Around(c / 7f + 0.04f, 0.31f, 1.38f), 0.03f, 0.13f + 0.04f * (c % 3), c * 0.381966f % 1f);
            mesh.Phase = 0f;
            Held(mesh, () =>
            {
                mesh.Colour = Wood;
                mesh.Bar(V(0.38f, 0.1f, 0.3f), V(0.38f, 1.8f, 0.3f), 0.028f, 0.028f, 5);
                mesh.Bar(V(0.38f, 1.8f, 0.3f), V(0.38f, 1.86f, 0.55f), 0.028f, 0.02f, 5);
                mesh.Colour = bronze;
                mesh.Bar(V(0.38f, 1.6f, 0.55f), V(0.38f, 1.8f, 0.55f), 0.12f, 0.05f, 8);
            });
        }
    }
}
