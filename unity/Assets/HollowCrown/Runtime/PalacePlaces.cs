using UnityEngine;
using HollowCrown.Sim.Core;

namespace HollowCrown.View
{
    /// <summary>The places of the grounds that mean something, painted: fountains, the crown's dais, the Gaoler's pit, and what is left in the rooms.</summary>
    public static class PalacePlaces
    {
        /// <summary>What is left in a room, by turns: a fire, a table laid for nobody, the household's crates.</summary>
        public static void Furnish(PaintedMesh mesh, Vec2 middle, int number, float room = 3f)
        {
            int what = number % 7 % 3;
            if (what == 1 && room < 2.4f) what = 2; // no room for a table
            if (what == 2 && room < 1.8f) what = 0;
            float phase = number * 0.381966f % 1f;
            mesh.Place(middle, PalaceGrounds.Floor, new Vec2(0f, -1f), 1f, phase);
            mesh.Colour = PalaceProps.Iron;
            switch (what)
            {
                case 0:
                    mesh.Bar(new Vector3(0f, 0f, 0f), new Vector3(0f, 0.45f, 0f), 0.3f, 0.14f, 7);
                    mesh.Bar(new Vector3(0f, 0.45f, 0f), new Vector3(0f, 0.75f, 0f), 0.2f, 0.62f, 9);
                    PalaceProps.Fire(mesh, new Vector3(0f, 0.72f, 0f), 0.42f, 0.8f);
                    mesh.Glow = 1f;
                    mesh.Colour = PalaceProps.Candlelight;
                    for (int m = 0; m < 10; m++) mesh.Mote(new Vector3(0.1f * (m % 3 - 1), 0.9f, 0.1f * (m % 4 - 1)), 0.035f, -2.6f, (m + phase) / 10f);
                    mesh.Still();
                    break;
                case 1:
                    mesh.Colour = PalaceProps.Wood;
                    mesh.Box(new Vector3(0f, 0.6f, 0f), 4.6f, 0.1f, 1.2f);
                    mesh.Box(new Vector3(-1.9f, 0f, 0f), 0.2f, 0.6f, 0.9f);
                    mesh.Box(new Vector3(1.9f, 0f, 0f), 0.2f, 0.6f, 0.9f);
                    mesh.Colour = PalaceProps.WoodPale * 0.8f;
                    mesh.Box(new Vector3(0f, 0f, 1.1f), 3.8f, 0.4f, 0.35f);
                    mesh.Box(new Vector3(0.4f, 0f, -1.15f), 3.4f, 0.4f, 0.35f, 8f);
                    for (int c = 0; c < 5; c++) PalaceProps.Candle(mesh, new Vector3((c - 2) * 0.85f, 0.7f, 0.15f * (c % 2)), 0.06f, 0.18f + 0.05f * (c % 3), phase + c * 0.2f);
                    break;
                default:
                    for (int b = 0; b < 6; b++)
                    {
                        mesh.Colour = (b % 2 == 0 ? PalaceProps.Wood : PalaceProps.WoodPale) * 0.9f;
                        mesh.Box(new Vector3((b % 3 - 1) * 1.1f, 0f, b / 3 * 1.2f - 0.9f), 0.85f, 0.6f + 0.2f * (b % 2), 0.8f, 17f * b);
                    }
                    PalaceProps.Candle(mesh, new Vector3(0f, 0.8f, -0.9f), 0.08f, 0.25f, phase);
                    PalaceProps.Candle(mesh, new Vector3(1.1f, 0.6f, 0.3f), 0.07f, 0.2f, phase + 0.4f);
                    break;
            }
        }

        /// <summary>Where a side rises again: a paved round with its colour in the stone, a little alight.</summary>
        public static void Fountain(PaintedMesh mesh, Vec2 at, float radius, Color side)
        {
            mesh.Place(at, 0f, new Vec2(0f, -1f), 1f, 0f);
            Rounds(mesh, radius, 5, PalaceProps.Stone * 0.75f);
            mesh.Colour = side;
            mesh.Glow = 0.55f;
            mesh.Ring(new Vector3(0f, 0.045f, 0f), radius - 0.28f, radius - 0.08f, 40);
            mesh.Ring(new Vector3(0f, 0.045f, 0f), radius * 0.42f, radius * 0.47f, 28);
            for (int i = 0; i < 28; i++) // low flames at the rim: it burns whoever is not of that side
                PalaceProps.Fire(mesh, new Vector3(Mathf.Cos(i / 14f * Mathf.PI), 0f, Mathf.Sin(i / 14f * Mathf.PI)) * (radius - 0.2f), 0.19f, 0.25f);
            mesh.Colour = side;
            mesh.Glow = 0.55f;
            for (int i = 0; i < 8; i++) // the points of a crown, all round
            {
                float a = i / 8f * 2f * Mathf.PI, wide = 0.11f;
                Vector3 Out(float t, float r) => new Vector3(Mathf.Cos(t) * r, 0.045f, Mathf.Sin(t) * r);
                mesh.Triangle(Out(a - wide, radius * 0.5f), Out(a + wide, radius * 0.5f), Out(a, radius * 0.84f));
            }
            mesh.Still();
        }

        private static void Rounds(PaintedMesh mesh, float radius, int rounds, Color stone)
        {
            for (int r = 0; r < rounds; r++)
            {
                float inner = radius * r / rounds, outer = radius * (r + 1f) / rounds;
                int stones = 6 + 6 * r;
                for (int s = 0; s < stones; s++)
                {
                    float a = (s + 0.5f * (r % 2)) / stones * 2f * Mathf.PI, b = a + 2f * Mathf.PI / stones, gap = 0.03f / Mathf.Max(outer, 0.3f);
                    Vector3 P(float t, float far) => new Vector3(Mathf.Cos(t) * far, 0.035f, Mathf.Sin(t) * far);
                    float shade = 0.85f + 0.3f * Mathf.Abs(Mathf.Sin(s * 12.9f + r * 78.2f));
                    mesh.Colour = stone * shade;
                    mesh.Quad(P(a + gap, inner + 0.03f), P(a + gap, outer), P(b - gap, outer), P(b - gap, inner + 0.03f));
                }
            }
        }

        /// <summary>Where the crown will lie: worn steps of pale stone, and its own gold run into the cracks.</summary>
        public static void Dais(PaintedMesh mesh, Vec2 at)
        {
            mesh.Place(at, 0f, new Vec2(0f, -1f), 1f, 0f);
            mesh.Colour = PalaceProps.StoneDark * 0.7f;
            mesh.Ring(new Vector3(0f, 0.025f, 0f), 0f, MapGreybox.ObjectiveRadius + 0.1f, 36);
            Rounds(mesh, MapGreybox.ObjectiveRadius, 5, PalaceProps.Stone * 1.05f);
            mesh.Colour = PalaceProps.Hex(0xEDC75C);
            mesh.Glow = 0.8f;
            for (int c = 0; c < 5; c++)
            {
                float turn = c * 1.2566f + 0.4f;
                Vector3 from = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * 0.5f;
                for (int k = 0; k < 4; k++)
                {
                    turn += k % 2 == 0 ? 0.28f : -0.34f;
                    Vector3 to = from + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * 0.58f, side = new Vector3(-Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * (0.05f - 0.01f * k), up = new Vector3(0f, 0.042f, 0f);
                    mesh.Quad(from + side + up, to + side * 0.7f + up, to - side * 0.7f + up, from - side + up);
                    from = to;
                }
            }
            mesh.Still();
        }

        /// <summary>The King's Hound's: a hollow it has turned itself round in for years, and the stake it has pulled out of the ground.</summary>
        public static void Lair(PaintedMesh mesh, Vec2 at)
        {
            const int stalks = 90;
            mesh.Place(at, 0f, new Vec2(0f, -1f), 1f, 0f);
            mesh.Colour = PalaceProps.Stone * 0.7f;
            mesh.Ring(new Vector3(0f, 0.03f, 0f), 2.5f, MapGreybox.ObjectiveRadius, 28);
            mesh.Colour = PalaceProps.Night * 1.3f;
            mesh.Ring(new Vector3(0f, 0.02f, 0f), 0f, 2.55f, 28);
            for (int s = 0; s < stalks; s++) // dead grass, laid down round and round
            {
                float a = s * 2.399963f, r = 0.9f + 1.5f * (s * 0.7548777f % 1f), b = a + 0.45f;
                mesh.Colour = PalaceProps.DeadGrass * (0.7f + 0.4f * (s * 0.5698403f % 1f));
                mesh.Bar(new Vector3(Mathf.Cos(a) * r, 0.05f, Mathf.Sin(a) * r), new Vector3(Mathf.Cos(b) * r, 0.05f, Mathf.Sin(b) * r), 0.06f, 0.02f, 3);
            }
            mesh.Colour = PalaceProps.Iron * 1.2f;
            mesh.Bar(new Vector3(2.72f, 0.09f, 0.1f), new Vector3(2.95f, 0.12f, 1f), 0.1f, 0.07f, 6);
            for (int l = 0; l < 6; l++) // the chain, broken
            {
                mesh.Colour = PalaceProps.Iron * (l % 2 == 0 ? 1.35f : 1.05f);
                mesh.Box(new Vector3(2.5f - 0.24f * l, 0.03f, 0.4f + 0.09f * l * (l % 3 - 1)), l % 2 == 0 ? 0.24f : 0.1f, 0.05f, l % 2 == 0 ? 0.1f : 0.2f, 14f * (l % 3 - 1));
            }
        }

        /// <summary>The Gaoler's: an iron grate over the dark, with a light far down.</summary>
        public static void Pit(PaintedMesh mesh, Vec2 at)
        {
            mesh.Place(at, 0f, new Vec2(0f, -1f), 1f, 0f);
            mesh.Colour = PalaceProps.Stone * 0.7f;
            mesh.Ring(new Vector3(0f, 0.03f, 0f), 2.5f, MapGreybox.ObjectiveRadius, 28);
            mesh.Colour = PalaceProps.Night * 0.7f;
            mesh.Ring(new Vector3(0f, 0.02f, 0f), 0f, 2.55f, 28);
            mesh.Glow = 1f;
            const int fades = 7;
            for (int f = 0; f < fades; f++) // the light far down, weaker outwards
            {
                mesh.Colour = Color.Lerp(PalaceProps.Candlelight * 0.55f, PalaceProps.Night * 0.7f, Mathf.Sqrt((f + 0.5f) / fades));
                mesh.Ring(new Vector3(0f, 0.024f, 0f), 1.9f * f / fades, 1.9f * (f + 1f) / fades, 22);
            }
            mesh.Still();
            mesh.Colour = PalaceProps.Iron * 1.2f;
            for (int b = -3; b <= 3; b++)
            {
                float half = Mathf.Sqrt(2.5f * 2.5f - b * 0.7f * (b * 0.7f));
                mesh.Box(new Vector3(b * 0.7f, 0f, 0f), 0.11f, 0.05f, 2f * half);
                mesh.Box(new Vector3(0f, 0f, b * 0.7f), 2f * half, 0.045f, 0.11f);
            }
        }
    }
}
