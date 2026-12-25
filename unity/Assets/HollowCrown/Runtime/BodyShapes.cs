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
                case "monster.ember_hound": Hound(mesh, HoundKind.Ember); break;
                case "monster.barrow_hound": Hound(mesh, HoundKind.Barrow); break;
                case "monster.thorn_hound": Hound(mesh, HoundKind.Thorn); break;
                case "monster.gale_hound": Hound(mesh, HoundKind.Gale); break;
                case "monster.moor_hound": Hound(mesh, HoundKind.Moor); break;
                case "monster.gaoler_of_rams": Gaoler(mesh, GaolerKind.Rams); break;
                case "monster.gaoler_of_lashes": Gaoler(mesh, GaolerKind.Lashes); break;
                case "monster.gaoler_of_keys": Gaoler(mesh, GaolerKind.Keys); break;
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
                case "claimant.bram": Bram(mesh, side); break;
                case "claimant.maud": Maud(mesh, side); break;
                case "claimant.aldous": Aldous(mesh, side); break;
                case "claimant.lenore": Lenore(mesh, side); break;
                case "claimant.perrin": Perrin(mesh, side); break;
                case "claimant.wat": Wat(mesh, side); break;
                case "claimant.corvin": Corvin(mesh, side); break;
                case "claimant.lambert": Lambert(mesh, side); break;
                case "claimant.piers": Piers(mesh, side); break;
                case "claimant.edith": Edith(mesh, side); break;
                case "claimant.hob": Hob(mesh, side); break;
                case "claimant.rolf": Rolf(mesh, side); break;
                case "claimant.emeric": Emeric(mesh, side); break;
                case "claimant.rafe": Rafe(mesh, side); break;
                case "claimant.joan": Joan(mesh, side); break;
                case "claimant.osric": Osric(mesh, side); break;
                case "claimant.wilmot": Wilmot(mesh, side); break;
                case "claimant.isolde": Isolde(mesh, side); break;
                case "claimant.fulk": Fulk(mesh, side); break;
                case "claimant.agnes": Agnes(mesh, side); break;
                case "claimant.cuthbert": Cuthbert(mesh, side); break;
                case "claimant.dunstan": Dunstan(mesh, side); break;
                case "claimant.cecily": Cecily(mesh, side); break;
                case "claimant.tamsin": Tamsin(mesh, side); break;
                case "claimant.beatrice": Beatrice(mesh, side); break;
                case "summon.rat": Rat(mesh, side); break;
                case "summon.glass": LookingGlass(mesh, side); break;
                case "summon.rod": LightningRod(mesh, side); break;
                case "summon.grave": Grave(mesh, side); break;
                case "summon.hawk": Hawk(mesh, side); break;
                case "summon.loaf": Loaf(mesh, side); break;
                case "claimant.godwin": Godwin(mesh, side); break;
                case "claimant.hedda": Hedda(mesh, side); break;
                case "claimant.griselda": Griselda(mesh, side); break;
                case "claimant.ambrose": Ambrose(mesh, side); break;
                case "claimant.gisela": Gisela(mesh, side); break;
                case "summon.doll": Doll(mesh, side); break;
                case "claimant.hugh": Hugh(mesh, side); break;
                case "claimant.nell": Nell(mesh, side); break;
                case "claimant.pell": Pell(mesh, side); break;
                case "claimant.osmund": Osmund(mesh, side); break;
                case "claimant.mabel": Mabel(mesh, side); break;
                case "summon.snare": Snare(mesh, side); break;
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
    }
}
