using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// Which unit the pointer is on. It is on a body as that is drawn, from its feet to its top, and not only on the
    /// ground it stands on: the camera looks down aslant, so behind a pointer on somebody's head lies the ground a metre
    /// or two further back. A little beside a body still counts. Where several are near, one the pointer is really on goes
    /// before one it is beside, a Claimant before a Levy, and a structure or oneself behind everybody else.
    /// </summary>
    public static class Pointing
    {
        /// <summary>How far beside a body still counts, in metres on the ground: a Claimant's, and any other.</summary>
        public const float ClaimantMargin = 0.6f, Margin = 0.35f;
        /// <summary>How much a Claimant is preferred, and a structure or oneself put behind, against <see cref="Off"/>.</summary>
        public const float ClaimantFirst = 0.5f, Last = 1f;

        /// <summary>The living unit pointed at that <paramref name="filter"/> lets through, by its place in the scene; −1 for none.</summary>
        /// <param name="ground">Where the pointer meets the ground.</param>
        /// <param name="lean">How far over the ground the pointer's ray moves for each metre up, away from the camera; none from straight above.</param>
        /// <param name="team">The player's side.</param>
        /// <param name="me">The player's own Claimant: the last to be meant.</param>
        public static int At(UnitScene scene, Vec2 ground, Vec2 lean, TeamId team, TargetFilter filter, UnitId me)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (!ground.IsFinite || !lean.IsFinite) return -1;
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < scene.Count; i++)
            {
                ref readonly SceneUnit u = ref scene[i];
                if (u.Dead || !Fits(filter, u.Team == team, u.Kind)) continue;
                if (filter == TargetFilter.Companion && u.Id == me || filter == TargetFilter.OwnLevy && SummonKinds.Of(scene.Looks[u.Archetype].Id) != SummonKind.None) continue;
                bool claimant = u.Kind == UnitKind.Claimant;
                float off = Off(in u, ground, lean);
                if (off > (claimant ? ClaimantMargin : Margin)) continue;
                if (u.Id == me || u.Kind == UnitKind.Structure) off += Last;
                else if (claimant) off -= ClaimantFirst;
                if (off >= least) continue;
                best = i;
                least = off;
            }
            return best;
        }

        public static bool Fits(TargetFilter filter, bool own, UnitKind kind) => filter switch
        {
            TargetFilter.Enemy => !own,
            TargetFilter.Rival => !own && kind == UnitKind.Claimant,
            TargetFilter.Ally or TargetFilter.Companion => own,
            TargetFilter.OwnLevy => own && kind == UnitKind.Levy,
            TargetFilter.Beast => !own && (kind == UnitKind.Levy || kind == UnitKind.Monster),
            _ => true,
        };

        /// <summary>
        /// How far the pointer is off a body: beside it in metres from its edge, on it from 0 at the edge down to −1 in the
        /// middle, so that a small body is hit as squarely as a large one.
        /// </summary>
        public static float Off(in SceneUnit u, Vec2 ground, Vec2 lean)
        {
            // On the ground the body covers a strip: from its feet to where the ray over its top comes down.
            Vec2 strip = lean * u.Height, from = ground - u.Position;
            float length = strip.LengthSquared;
            float along = length > 0f ? Math.Min(1f, Math.Max(0f, (from.X * strip.X + from.Y * strip.Y) / length)) : 0f;
            float edge = Vec2.Distance(from, strip * along) - u.Radius;
            return edge < 0f ? edge / u.Radius : edge;
        }
    }
}
