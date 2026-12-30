using System;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// The pieces against healing (docs/BLUEPRINT.md, Regalia; asked for by the owner on 2026-12-30). The wounds of whoever the
    /// owner of one that festers harms, by blow or ability, fester for a while, and all healing gives that Claimant less
    /// (<see cref="FesterState"/>); with one that festers back so do the wounds of whoever strikes its owner with an attack.
    /// </summary>
    public static class Festering
    {
        public const float Seconds = 3f;
        public static readonly long Ticks = SimInfo.SecondsToTicks(Seconds);

        /// <summary>The share by which healing is less for whom the holder of these harms; 0 for none.</summary>
        public static float Of(ReadOnlySpan<RegaliaDefinition?> held)
        {
            float most = 0f;
            for (int s = 0; s < held.Length; s++) if (held[s] is RegaliaDefinition d) most = Math.Max(most, d.Festers);
            return most;
        }

        /// <summary>The same for whoever strikes the holder of these.</summary>
        public static float Back(ReadOnlySpan<RegaliaDefinition?> held)
        {
            float most = 0f;
            for (int s = 0; s < held.Length; s++) if (held[s] is RegaliaDefinition d) most = Math.Max(most, d.FestersBack);
            return most;
        }

        /// <summary>One Claimant has harmed another of the other side, whether a shield took it or not.</summary>
        internal static void Harm(Unit source, Unit target, bool attack, long tick)
        {
            if (!target.IsLikeness && Of(source.Regalia.AsSpan()) is > 0f and float share) target.Fester.Catch(share, tick + Ticks);
            if (attack && !source.IsLikeness && Back(target.Regalia.AsSpan()) is > 0f and float back) source.Fester.Catch(back, tick + Ticks);
        }
    }
}
