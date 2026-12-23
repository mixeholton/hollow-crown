using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>What a Claimant sets down (docs/BLUEPRINT.md §13): small, but told at a glance from what the palace itself has lying about.</summary>
    public static partial class BodyShapes
    {
        /// <summary>A thick candle on an iron foot, a rag of its side's colour round it, and two hoops to keep the wind off.</summary>
        private static void WatchCandle(PaintedMesh mesh, Color side)
        {
            mesh.Colour = Iron;
            mesh.Bar(V(0f, 0f, 0f), V(0f, 0.05f, 0f), 0.27f, 0.24f, 9);
            mesh.Colour = Iron * 1.4f;
            mesh.Bar(V(0f, 0.05f, 0f), V(0f, 0.11f, 0f), 0.2f, 0.16f, 9);
            mesh.Colour = PalaceProps.Wax;
            mesh.Bar(V(0f, 0.1f, 0f), V(0f, 0.55f, 0f), 0.13f, 0.11f, 8);
            for (int d = 0; d < 3; d++) mesh.Bar(Around(d / 3f + 0.1f, 0.125f, 0.2f + 0.07f * d), Around(d / 3f + 0.1f, 0.11f, 0.54f), 0.035f, 0.02f, 4); // run down
            mesh.Colour = side;
            mesh.Bar(V(0f, 0.32f, 0f), V(0f, 0.42f, 0f), 0.21f, 0.14f, 9);
            mesh.Box(V(0.16f, 0.2f, 0.06f), 0.07f, 0.16f, 0.03f, 20f);
            mesh.Colour = Iron * 1.4f;
            for (int s = -1; s <= 1; s += 2)
            {
                mesh.Bar(V(0.23f * s, 0.04f, 0f), V(0.25f * s, 0.45f, 0f), 0.02f, 0.02f, 4);
                mesh.Bar(V(0.25f * s, 0.45f, 0f), V(0.14f * s, 0.68f, 0f), 0.02f, 0.015f, 4);
            }
            PalaceProps.Fire(mesh, V(0f, 0.55f, 0f), 0.09f, 0.25f);
        }

        /// <summary>Iron jaws lying open, red with rust, and on the plate between them a rag of its side's colour.</summary>
        private static void RustyShackle(PaintedMesh mesh, Color side)
        {
            Color rust = PalaceProps.Hex(0x9C6A4A);
            const int teeth = 5;
            for (int s = -1; s <= 1; s += 2)
                for (int t = 0; t <= teeth; t++)
                {
                    Vector3 at = Jaw(s, t / (float)teeth);
                    mesh.Colour = rust;
                    if (t < teeth) mesh.Bar(at, Jaw(s, (t + 1) / (float)teeth), 0.03f, 0.03f, 4);
                    mesh.Colour = Steel;
                    mesh.Bar(at, at + V(-0.05f * s, 0.12f, 0f), 0.03f, 0f, 4);
                }
            mesh.Colour = rust * 0.8f;
            mesh.Box(V(0f, 0f, 0f), 0.1f, 0.05f, 0.66f);
            mesh.Bar(V(0f, 0.03f, 0f), V(0f, 0.12f, 0f), 0.13f, 0.15f, 7);
            mesh.Colour = side;
            mesh.Ring(V(0f, 0.13f, 0f), 0f, 0.14f, 7);
            mesh.Colour = Iron;
            for (int c = 0; c < 3; c++) mesh.Box(V(0.04f * (c % 2), 0.01f, -0.36f - 0.07f * c), c % 2 == 0 ? 0.03f : 0.06f, 0.03f, 0.08f); // its chain
        }

        /// <summary>A jaw's edge from one hinge over its height to the other.</summary>
        private static Vector3 Jaw(int side, float along)
        {
            float turn = Mathf.PI * along;
            return V((0.03f + 0.27f * Mathf.Sin(turn)) * side, 0.05f + 0.12f * Mathf.Sin(turn), -0.3f * Mathf.Cos(turn));
        }
    }
}
