using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>What the painted Claimants share: those whose models are still to come (docs/THEME.md §4: tool, silhouette from above, own colours).</summary>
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
    }
}
