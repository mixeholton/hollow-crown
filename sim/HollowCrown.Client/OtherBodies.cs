using System;
using HollowCrown.Net;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// Which units are the other bodies of a Claimant: the wire does not say, but they are of its side, of an archetype only
    /// they have, and were set up right after it, so theirs is the next number.
    /// </summary>
    public static class OtherBodies
    {
        /// <summary>The place of that body (from 1) in the snapshot; −1 if it is not shown.</summary>
        public static int Find(Snapshot snapshot, WireContent wire, in UnitView first, int body)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            int best = -1;
            for (int i = 0; i < snapshot.Count; i++)
            {
                ref readonly UnitView v = ref snapshot[i];
                if (v.Team == first.Team && IsNext(wire, first.Id, first.Archetype, v.Id, v.Archetype, body) && (best < 0 || v.Id.Index < snapshot[best].Id.Index)) best = i;
            }
            return best;
        }

        /// <summary>The place of this body (0 the first) of the Claimant among the units drawn; −1 if it is not.</summary>
        public static int Find(UnitScene scene, UnitId first, int body)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (first.IsNone) return -1;
            for (int i = 0; i < scene.Count; i++)
                if (scene[i].Body == body && scene[i].IsOf(first)) return i;
            return -1;
        }

        private static bool IsNext(WireContent wire, UnitId first, int archetype, UnitId id, int its, int body) =>
            wire.Body(its) == body && wire.FirstBody(its) == archetype && id.Index > first.Index;
    }
}
