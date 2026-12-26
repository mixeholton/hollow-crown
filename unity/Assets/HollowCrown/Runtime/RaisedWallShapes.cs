using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// The stone of a wall raised during the match (Brakka's, and the spell's Fallen Stones), painted into a
    /// <see cref="PaintedMesh"/>. All in a cube of its own: from -0.5 to 0.5 across (X) and along (Z), which is where the
    /// sim stops people, and from 0 to 1 up; <see cref="FieldView"/> stretches it to the wall's size.
    /// </summary>
    public static class RaisedWallShapes
    {
        /// <summary>How high the walk between the battlements lies, and how wide it is.</summary>
        public const float WalkAt = 0.72f, WalkWidth = 0.36f;
        /// <summary>About how long a stone is, in metres, and the least and most stones in a row.</summary>
        public const float StoneMetres = 0.8f;
        public const int Fewest = 3, Most = 9;
        private const int Boulders = 4;

        /// <summary>Fresh from the quarry: paler than the palace's own old walls.</summary>
        private static readonly Color Cut = PalaceProps.Hex(0xAFA592), Joint = PalaceProps.Hex(0x4A4640);

        /// <summary>How many stones long, for a wall of this length: an odd number, so that both ends have a battlement.</summary>
        public static int StonesFor(float length) => Mathf.Clamp(2 * Mathf.RoundToInt((length / StoneMetres - 1f) * 0.5f) + 1, Fewest, Most);

        /// <summary>Two courses of squared stones with a walk along the top and battlements on both its sides.</summary>
        public static Mesh Masonry(int stones)
        {
            var mesh = new PaintedMesh(_ => BodyShapes.Candlelight);
            mesh.PlaceInWorld();
            mesh.Colour = Joint;
            mesh.Box(Vector3.zero, 0.92f, WalkAt - 0.06f, 0.98f); // under the lowest of the top stones
            float along = 1f / stones, joint = 0.035f / stones;
            const float course = WalkAt * 0.5f, inner = WalkWidth * 0.5f;
            for (int up = 0; up < 2; up++)
                for (int side = -1; side <= 1; side += 2)
                {
                    int row = stones + up; // the upper course is laid half a stone on
                    for (int i = 0; i < row; i++)
                    {
                        float from = -0.5f + (i - 0.5f * up) * along, to = Mathf.Min(0.5f, from + along - joint);
                        from = Mathf.Max(-0.5f, from);
                        int part = i + 20 * up + 50 * (side + 1);
                        float width = 0.5f - inner - 0.025f * PalaceProps.Chance(0.37f, part);
                        mesh.Colour = Cut * (0.78f + 0.12f * up + 0.2f * PalaceProps.Chance(0.71f, part));
                        mesh.Box(new Vector3(side * (inner + width * 0.5f), up * course, (from + to) * 0.5f), width, course - 0.015f - 0.02f * up * PalaceProps.Chance(0.13f, part), to - from);
                    }
                    mesh.Colour = Cut * (0.8f + 0.1f * up);
                    mesh.Box(new Vector3(0f, up * course, side * 0.48f), WalkWidth - 0.03f, course - 0.015f, 0.04f); // the ends
                    if (up == 0) continue;
                    for (int i = 0; i < stones; i += 2)
                    {
                        mesh.Colour = Cut * (0.98f + 0.14f * PalaceProps.Chance(0.53f, i + 9 * (side + 1)));
                        float low = i == 0 ? 0f : 0.05f * PalaceProps.Chance(0.29f, i + 9 * (side + 1));
                        mesh.Box(new Vector3(side * 0.345f, WalkAt - 0.04f, -0.5f + (i + 0.5f) * along), 0.27f, 1.04f - WalkAt - low, 0.74f * along);
                    }
                }
            return mesh.ToMesh("Raised wall");
        }

        /// <summary>Boulders thrown down in a heap, a row on either side and the highest between them.</summary>
        public static Mesh Heap()
        {
            var mesh = new PaintedMesh(_ => BodyShapes.Candlelight);
            mesh.PlaceInWorld();
            mesh.Colour = Joint;
            mesh.Box(Vector3.zero, 0.84f, 0.3f, 0.94f);
            for (int row = -1; row <= 1; row++)
                for (int i = 0; i < Boulders; i++)
                {
                    int part = i + 10 * (row + 1);
                    float height = row == 0 ? (i == 1 ? 1f : 0.7f + 0.2f * PalaceProps.Chance(0.41f, part)) : 0.4f + 0.25f * PalaceProps.Chance(0.41f, part);
                    mesh.Colour = Cut * (0.72f + 0.3f * PalaceProps.Chance(0.83f, part));
                    Boulder(mesh, new Vector3(row * 0.27f, 0f, -0.5f + (i + 0.5f + 0.18f * row) / Boulders), 0.29f, 0.66f / Boulders, height, part);
                }
            return mesh.ToMesh("Fallen stones");
        }

        private static void Boulder(PaintedMesh mesh, Vector3 foot, float across, float along, float height, int part)
        {
            const int corners = 6;
            Vector3 Corner(int i, float grow, float up)
            {
                i %= corners;
                float turn = (i + 0.6f * PalaceProps.Chance(0.19f, part * 7 + i)) / corners * 2f * Mathf.PI, far = grow * (0.8f + 0.2f * PalaceProps.Chance(0.67f, part * 7 + i));
                return new Vector3(Mathf.Clamp(foot.x + Mathf.Cos(turn) * across * far, -0.5f, 0.5f), up, Mathf.Clamp(foot.z + Mathf.Sin(turn) * along * far, -0.5f, 0.5f));
            }
            Color colour = mesh.Colour;
            for (int i = 0; i < corners; i++)
            {
                mesh.Colour = colour * 0.85f;
                mesh.Quad(Corner(i, 1f, 0f), Corner(i, 0.95f, 0.6f * height), Corner(i + 1, 0.95f, 0.6f * height), Corner(i + 1, 1f, 0f));
                mesh.Colour = colour;
                mesh.Quad(Corner(i, 0.95f, 0.6f * height), Corner(i, 0.6f, height), Corner(i + 1, 0.6f, height), Corner(i + 1, 0.95f, 0.6f * height));
                mesh.Triangle(new Vector3(foot.x, height, foot.z), Corner(i, 0.6f, height), Corner(i + 1, 0.6f, height));
            }
        }
    }
}
