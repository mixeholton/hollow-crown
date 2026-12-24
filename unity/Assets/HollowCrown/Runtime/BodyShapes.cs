using System;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// Bodies painted by hand of code (docs/THEME.md): Levies, monsters, and a stand-in for each Claimant whose model from
    /// Blender is not made yet. Feet on the ground, looking along +Z, in metres. What bears the side's colour is seen from
    /// above. Legs and arms swing with the ground covered, in the shader (<see cref="PaintedMotion.Step"/>).
    /// </summary>
    public static partial class BodyShapes
    {
        private static readonly Color Skin = PalaceProps.Hex(0xB08D72), Wool = PalaceProps.Hex(0x6B5D4C), Steel = PalaceProps.Hex(0x9AA0A0),
            Iron = PalaceProps.Hex(0x5C5F68), Wood = PalaceProps.Hex(0x6E543E), Fur = PalaceProps.Hex(0x35313C), Ember = PalaceProps.Hex(0xFFB454);

        /// <summary>How much warm light falls on a body wherever it stands: enough to tell it from the ground.</summary>
        public const float Candlelight = 0.3f;

        /// <summary>How tall a unit's body is, for what is drawn over its head.</summary>
        public static float Height(string id) => UnitLooks.HeightOf(id);

        public static void Paint(PaintedMesh mesh, string id, Color side)
        {
            mesh.Place(Vec2.Zero, 0f, new Vec2(0f, 1f), 1f, 0f);
            switch (id)
            {
                case "levy.footman": Footman(mesh, side); break;
                case "levy.bowman": Bowman(mesh, side); break;
                case "levy.mangonel": Mangonel(mesh, side); break;
                case "monster.wolf": Wolf(mesh, false); break;
                case "monster.wolf_alpha": Wolf(mesh, true); break;
                case "monster.stone_golem": Golem(mesh); break;
                case "monster.raven": Raven(mesh); break;
                case "monster.bog_boar": Boar(mesh); break;
                case "monster.hound": Hound(mesh); break;
                case "monster.gaoler": Gaoler(mesh); break;
                case "device.watch_candle": WatchCandle(mesh, side); break;
                case "device.rusty_shackle": RustyShackle(mesh, side); break;
                case "claimant.brakka": Brakka(mesh, side); break;
                case "claimant.grael": Grael(mesh, side); break;
                case "claimant.kesh": Kesh(mesh, side); break;
                case "claimant.mordaunt": Mordaunt(mesh, side); break;
                case "claimant.quill": Quill(mesh, side); break;
                case "claimant.ilse": Ilse(mesh, side); break;
                case "claimant.rook": Rook(mesh, side); break;
                case "claimant.sorrel": Sorrel(mesh, side); break;
                case "claimant.wren": Wren(mesh, side); break;
                case "claimant.tobias": Tobias(mesh, side); break;
                case "claimant.linnet": Linnet(mesh, side); break;
                case "claimant.ysolt": Ysolt(mesh, side); break;
                case "claimant.gawen": Gawen(mesh, side); break;
                case "claimant.blaise": Blaise(mesh, side); break;
                default: Person(mesh, Wool, Wool * 0.8f, 0.32f, 0.27f, side); break;
            }
            mesh.Still();
        }

        private static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        private static Vector3 Around(float turn, float radius, float up) =>
            new Vector3(Mathf.Cos(turn * 2f * Mathf.PI) * radius, up, Mathf.Sin(turn * 2f * Mathf.PI) * radius);

        /// <summary>One that swings from its hip as it walks; <paramref name="phase"/> 0 and 0.5 take turns.</summary>
        private static void Leg(PaintedMesh mesh, float x, float z, float hip, float width, float phase, Color colour, float swing = 0.7f)
        {
            mesh.Colour = colour;
            mesh.Phase = phase;
            mesh.Moving(PaintedMotion.Step, swing, hip);
            mesh.Box(V(x, 0f, z), width, hip, width * 1.25f);
            mesh.Still();
            mesh.Phase = 0f;
        }

        private static void Legs(PaintedMesh mesh, float apart, float hip, float width, Color colour, float swing = 0.55f)
        {
            Leg(mesh, -apart, 0f, hip, width, 0f, colour, swing);
            Leg(mesh, apart, 0f, hip, width, 0.5f, colour, swing);
        }

        private static void FourLegs(PaintedMesh mesh, float x, float z, float hip, float width, Color colour)
        {
            for (int i = 0; i < 4; i++) Leg(mesh, i % 2 == 0 ? -x : x, i < 2 ? -z : z, hip, width, i == 0 || i == 3 ? 0f : 0.5f, colour);
        }

        private static void Shine(PaintedMesh mesh, Color colour, Action paint)
        {
            mesh.Colour = colour;
            mesh.Glow = 1f;
            paint();
            mesh.Still();
        }

        private static void Eyes(PaintedMesh mesh, float apart, float y, float z, float size)
        {
            mesh.Colour = Ember;
            mesh.Glow = 1f;
            mesh.Box(V(-apart, y, z), size, size, size);
            mesh.Box(V(apart, y, z), size, size, size);
            mesh.Still();
        }

        // ---- Levies: plain, patched, helmets too big ----

        private static void Conscript(PaintedMesh mesh, Color tunic)
        {
            Legs(mesh, 0.11f, 0.32f, 0.13f, Wool * 0.7f, 0.9f);
            mesh.Colour = tunic;
            mesh.Bar(V(0f, 0.24f, 0f), V(0f, 0.62f, 0f), 0.27f, 0.19f, 7);
            mesh.Colour = Wool; // a patch
            mesh.Box(V(-0.08f, 0.38f, -0.215f), 0.12f, 0.12f, 0.03f, 8f);
            mesh.Colour = Skin;
            mesh.Bar(V(0f, 0.6f, 0.02f), V(0f, 0.74f, 0.03f), 0.1f, 0.1f, 6);
        }

        private static void Footman(PaintedMesh mesh, Color side)
        {
            Conscript(mesh, side * 0.85f);
            mesh.Colour = Iron * 1.25f;
            mesh.Bar(V(0f, 0.7f, 0.02f), V(0f, 0.75f, 0.02f), 0.26f, 0.23f, 9);
            mesh.Colour = Iron * 1.5f;
            mesh.Bar(V(0f, 0.75f, 0.02f), V(0f, 0.92f, 0.01f), 0.18f, 0.09f, 9);
            mesh.Colour = side;
            mesh.Ring(V(0f, 0.925f, 0.01f), 0f, 0.09f, 9);
            mesh.Moving(PaintedMotion.Step, 0.12f, 0.6f);
            mesh.Colour = Wood;
            mesh.Bar(V(0.27f, 0.3f, -0.3f), V(0.27f, 0.52f, 0.42f), 0.022f, 0.022f, 4);
            mesh.Colour = Steel;
            mesh.Bar(V(0.27f, 0.51f, 0.4f), V(0.27f, 0.57f, 0.6f), 0.05f, 0f, 4);
            mesh.Still();
            mesh.Colour = Wood * 1.1f;
            mesh.Bar(V(-0.24f, 0.44f, 0.08f), V(-0.28f, 0.47f, 0.16f), 0.19f, 0.18f, 8);
            mesh.Colour = side;
            mesh.Bar(V(-0.275f, 0.466f, 0.15f), V(-0.29f, 0.48f, 0.19f), 0.1f, 0.05f, 6);
        }

        private static void Bowman(PaintedMesh mesh, Color side)
        {
            Conscript(mesh, Wool * 0.95f);
            mesh.Colour = side * 0.9f;
            mesh.Bar(V(0f, 0.48f, 0f), V(0f, 0.66f, 0f), 0.28f, 0.13f, 7);
            mesh.Colour = side;
            mesh.Bar(V(0f, 0.64f, 0f), V(0f, 0.93f, -0.07f), 0.17f, 0f, 7);
            mesh.Colour = Wood * 1.15f;
            Vector3 last = V(-0.42f, 0.5f, 0.14f);
            for (int i = 1; i <= 6; i++)
            {
                float a = i / 6f * 2f - 1f;
                Vector3 next = V(0.42f * a, 0.5f, 0.36f - 0.22f * a * a);
                mesh.Bar(last, next, 0.022f, 0.022f, 4);
                last = next;
            }
            mesh.Colour = PalaceProps.Bone;
            mesh.Bar(V(-0.42f, 0.5f, 0.14f), V(0.42f, 0.5f, 0.14f), 0.007f, 0.007f, 3);
            mesh.Colour = Wood * 0.8f;
            mesh.Bar(V(0.1f, 0.34f, -0.24f), V(0.16f, 0.72f, -0.22f), 0.06f, 0.07f, 5);
        }

        private static void Mangonel(PaintedMesh mesh, Color side)
        {
            for (int w = 0; w < 4; w++)
            {
                float x = w % 2 == 0 ? -0.42f : 0.42f, z = w < 2 ? -0.38f : 0.38f;
                mesh.Colour = Wood * 0.75f;
                mesh.Bar(V(x, 0.2f, z), V(x * 1.22f, 0.2f, z), 0.2f, 0.2f, 9);
                mesh.Colour = Iron;
                mesh.Bar(V(x * 1.2f, 0.2f, z), V(x * 1.3f, 0.2f, z), 0.06f, 0.05f, 6);
            }
            mesh.Colour = Wood;
            mesh.Box(V(-0.33f, 0.24f, 0f), 0.11f, 0.14f, 1.3f);
            mesh.Box(V(0.33f, 0.24f, 0f), 0.11f, 0.14f, 1.3f);
            mesh.Box(V(0f, 0.26f, -0.5f), 0.6f, 0.1f, 0.12f);
            mesh.Box(V(-0.3f, 0.36f, 0.12f), 0.09f, 0.42f, 0.12f);
            mesh.Box(V(0.3f, 0.36f, 0.12f), 0.09f, 0.42f, 0.12f);
            mesh.Colour = side; // a cloth over the cross-beam, and one over the front
            mesh.Box(V(0f, 0.76f, 0.12f), 0.74f, 0.1f, 0.2f);
            mesh.Box(V(0f, 0.36f, 0.45f), 0.6f, 0.05f, 0.34f);
            mesh.Moving(PaintedMotion.Throw, 1f, 0.42f);
            mesh.Colour = Wood * 1.2f;
            mesh.Bar(V(0f, 0.42f, 0.1f), V(0f, 0.86f, -0.52f), 0.05f, 0.04f, 5);
            mesh.Colour = Iron;
            mesh.Bar(V(0f, 0.82f, -0.52f), V(0f, 0.94f, -0.58f), 0.08f, 0.17f, 8);
            mesh.Colour = PalaceProps.Stone;
            mesh.Bar(V(0f, 0.92f, -0.57f), V(0f, 1.05f, -0.6f), 0.13f, 0.06f, 6);
            mesh.Still();
        }

        // ---- the Hollows: beasts with nothing in them but a light ----

        private static void Wolf(PaintedMesh mesh, bool alpha)
        {
            mesh.Place(Vec2.Zero, 0f, new Vec2(0f, 1f), alpha ? 1.33f : 1f, 0f);
            Color fur = alpha ? Fur * 1.25f : Fur;
            FourLegs(mesh, 0.13f, 0.3f, 0.46f, 0.09f, fur * 0.85f);
            mesh.Colour = fur;
            mesh.Bar(V(0f, 0.5f, -0.42f), V(0f, 0.55f, -0.02f), 0.13f, 0.16f, 7);
            mesh.Bar(V(0f, 0.55f, -0.02f), V(0f, 0.6f, 0.3f), 0.16f, 0.21f, 7);
            Shine(mesh, Ember * 0.9f, () => { for (int r = 0; r < 4; r++) mesh.Box(V(0f, 0.6f + 0.035f * r, -0.3f + 0.15f * r), 0.2f, 0.065f, 0.035f); }); // between the ribs
            mesh.Colour = alpha ? PalaceProps.Bone * 0.85f : fur * 1.2f;
            mesh.Bar(V(0f, 0.66f, 0.26f), V(0f, 0.74f, 0.5f), 0.15f, 0.12f, 6);
            mesh.Bar(V(0f, 0.72f, 0.48f), V(0f, 0.63f, 0.76f), 0.11f, 0.045f, 5);
            mesh.Colour = fur;
            mesh.Bar(V(-0.08f, 0.8f, 0.42f), V(-0.11f, 0.94f, 0.38f), 0.045f, 0f, 4);
            mesh.Bar(V(0.08f, 0.8f, 0.42f), V(0.11f, 0.94f, 0.38f), 0.045f, 0f, 4);
            Eyes(mesh, 0.075f, 0.77f, 0.55f, 0.045f);
            mesh.Moving(PaintedMotion.Wind, 0.3f, 0.55f);
            mesh.Colour = fur * 1.1f;
            mesh.Bar(V(0f, 0.53f, -0.4f), V(0f, 0.36f, -0.82f), 0.07f, 0f, 5);
            mesh.Still();
            if (!alpha) return;
            mesh.Colour = fur * 0.8f;
            for (int s = 0; s < 6; s++) mesh.Bar(V(0.07f * (s % 2 * 2 - 1), 0.7f, 0.28f - 0.09f * s), V(0.12f * (s % 2 * 2 - 1), 0.94f - 0.03f * s, 0.16f - 0.1f * s), 0.05f, 0f, 4);
        }

        /// <summary>A wall that has got up: courses of the palace's own stone round a fire.</summary>
        private static void Golem(PaintedMesh mesh)
        {
            Color stone = PalaceProps.Stone;
            Leg(mesh, -0.38f, 0f, 0.62f, 0.44f, 0f, stone * 0.75f, 0.45f);
            Leg(mesh, 0.38f, 0f, 0.62f, 0.44f, 0.5f, stone * 0.7f, 0.45f);
            mesh.Colour = stone * 0.85f;
            mesh.Box(V(0f, 0.58f, 0f), 1.25f, 0.42f, 0.85f, 3f);
            Shine(mesh, Ember * 0.95f, () => mesh.Box(V(0f, 0.98f, 0f), 1.02f, 0.2f, 0.72f));
            mesh.Colour = stone;
            for (int b = 0; b < 4; b++) mesh.Box(V(b % 2 == 0 ? -0.42f : 0.42f, 1.14f, b < 2 ? -0.24f : 0.25f), 0.8f, 0.4f, 0.48f, 5f * (b - 1.5f));
            mesh.Colour = PalaceProps.Hex(0x5F6E4A); // moss
            mesh.Box(V(-0.3f, 1.54f, -0.2f), 0.5f, 0.03f, 0.4f, 12f);
            mesh.Colour = stone * 1.1f;
            mesh.Box(V(0f, 1.5f, 0.34f), 0.46f, 0.4f, 0.42f, -6f);
            Eyes(mesh, 0.11f, 1.68f, 0.55f, 0.08f);
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Phase = s < 0 ? 0.5f : 0f;
                mesh.Moving(PaintedMotion.Step, 0.25f, 1.45f);
                mesh.Colour = stone * 0.9f;
                mesh.Box(V(0.98f * s, 0.8f, 0.05f), 0.4f, 0.66f, 0.46f, 6f * s);
                mesh.Colour = stone * 1.05f;
                mesh.Box(V(1.02f * s, 0.22f, 0.16f), 0.5f, 0.56f, 0.56f, -7f * s);
                mesh.Still();
            }
            mesh.Phase = 0f;
        }

        private static void Raven(PaintedMesh mesh)
        {
            Color feather = PalaceProps.Feather * 1.3f;
            mesh.Colour = feather;
            mesh.Bar(V(0f, 0.92f, -0.22f), V(0f, 1f, 0.12f), 0.05f, 0.13f, 6);
            mesh.Bar(V(0f, 1f, 0.12f), V(0f, 1.1f, 0.27f), 0.12f, 0.08f, 6);
            mesh.Quad(V(-0.05f, 0.93f, -0.2f), V(0.05f, 0.93f, -0.2f), V(0.13f, 0.9f, -0.5f), V(-0.13f, 0.9f, -0.5f));
            mesh.Colour = PalaceProps.Bone * 0.7f;
            mesh.Bar(V(0f, 1.1f, 0.26f), V(0f, 1.05f, 0.46f), 0.05f, 0f, 4);
            Eyes(mesh, 0.06f, 1.12f, 0.24f, 0.035f);
            mesh.Moving(PaintedMotion.Flap, 1.3f, 1f);
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Colour = feather * 1.15f;
                mesh.Quad(V(0.06f * s, 1f, 0.14f), V(0.42f * s, 1.12f, 0.16f), V(0.38f * s, 1.12f, -0.16f), V(0.06f * s, 1f, -0.12f));
                mesh.Colour = feather * 0.85f;
                mesh.Triangle(V(0.42f * s, 1.12f, 0.16f), V(0.8f * s, 1.25f, -0.1f), V(0.38f * s, 1.12f, -0.16f));
            }
            mesh.Still();
        }

        private static void Boar(PaintedMesh mesh)
        {
            Color hide = PalaceProps.Hex(0x4E4336);
            FourLegs(mesh, 0.26f, 0.45f, 0.42f, 0.2f, hide * 0.75f);
            mesh.Colour = hide;
            mesh.Bar(V(0f, 0.6f, -0.8f), V(0f, 0.68f, -0.25f), 0.28f, 0.44f, 8);
            mesh.Bar(V(0f, 0.68f, -0.25f), V(0f, 0.72f, 0.38f), 0.44f, 0.46f, 8);
            mesh.Colour = hide * 1.15f;
            mesh.Bar(V(0f, 0.68f, 0.36f), V(0f, 0.52f, 0.86f), 0.36f, 0.2f, 7);
            mesh.Colour = Skin * 0.7f;
            mesh.Bar(V(0f, 0.52f, 0.85f), V(0f, 0.51f, 0.95f), 0.17f, 0.16f, 7);
            mesh.Colour = PalaceProps.Bone;
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Bar(V(0.17f * s, 0.46f, 0.74f), V(0.33f * s, 0.6f, 0.92f), 0.05f, 0.04f, 5);
                mesh.Bar(V(0.33f * s, 0.6f, 0.92f), V(0.3f * s, 0.86f, 1f), 0.04f, 0f, 5);
            }
            Eyes(mesh, 0.17f, 0.8f, 0.6f, 0.06f);
            Shine(mesh, Ember * 0.85f, () => { for (int r = 0; r < 3; r++) mesh.Box(V(0f, 1.075f + 0.02f * r, -0.42f + 0.28f * r), 0.42f, 0.05f, 0.05f, 9f * (r - 1)); });
            mesh.Moving(PaintedMotion.Wind, 0.12f, 1f); // the bog grows on it
            for (int s = 0; s < 9; s++)
            {
                mesh.Colour = s % 2 == 0 ? PalaceProps.Hedge * 1.2f : PalaceProps.HedgeTip * 0.9f;
                float z = -0.62f + 0.125f * s, x = 0.13f * (s % 3 - 1);
                mesh.Bar(V(x, 1.02f, z), V(x * 1.6f, 1.32f, z - 0.12f), 0.06f, 0f, 4);
            }
            mesh.Still();
        }

        /// <summary>
        /// The dead king's dog, grown with waiting: a cage of ribs with one candle left burning in it, a long grey head, and
        /// a collar whose chain has snapped.
        /// </summary>
        private static void Hound(PaintedMesh mesh)
        {
            Color hide = PalaceProps.Hex(0x4B4754), grey = PalaceProps.Hex(0x8B8790);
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
            Shine(mesh, Ember * 0.7f, () => mesh.Bar(V(0f, 0.9f, -0.5f), V(0f, 0.92f, 0.5f), 0.1f, 0.12f, 6)); // what it lights inside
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
        }

        /// <summary>A giant in a robe of his own keys, and for a head the lamp of the cells he still guards.</summary>
        private static void Gaoler(PaintedMesh mesh)
        {
            Color robe = PalaceProps.Hex(0x3E3B47);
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
                if (s > 0) // a cell door's bar
                {
                    mesh.Bar(V(1.32f, 1.05f, 0.3f), V(1.32f, 1.1f, 2f), 0.06f, 0.06f, 6);
                    mesh.Box(V(1.32f, 0.9f, 2.05f), 0.46f, 0.42f, 0.34f);
                }
                else // and the ring with the keys to all of them
                {
                    mesh.Ring(V(-1.4f, 0.93f, 1.15f), 0.24f, 0.32f, 12);
                    for (int k = 0; k < 6; k++) mesh.Bar(V(-1.4f, 0.92f, 1.15f) + Around(k / 6f, 0.28f, 0f), V(-1.4f, 0.9f, 1.15f) + Around(k / 6f + 0.03f, 0.62f, 0f), 0.03f, 0.05f, 4);
                }
                mesh.Still();
            }
            mesh.Phase = 0f;
        }
    }
}
