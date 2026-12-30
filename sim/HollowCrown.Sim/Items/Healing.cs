using System;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// The pieces that heal (docs/BLUEPRINT.md, Regalia; the owner's notes of 2026-12-29: "some items should have better
    /// health regen, so out of combat I will heal fast, or under 30 % health it will add some healing"). One that rests
    /// gives back a share of max health each second to an owner nobody has struck for a while; one that rallies gives back a
    /// larger share once, when the owner is nearly down, and then not again for long, whichever such piece it holds. Of two
    /// that rest, or two that rally, only the better one works. For one with several bodies: struck is whichever was, nearly
    /// down whichever has a health of its own and is.
    /// </summary>
    public static class Healing
    {
        public const float RestsAfterSeconds = 6f;
        /// <summary>The share of max health under which it rallies.</summary>
        public const float RalliesBelow = 0.3f;
        public const float RallySeconds = 4f, RallyEverySeconds = 75f;

        public static readonly long RallyTicks = SimInfo.SecondsToTicks(RallySeconds), RallyEveryTicks = SimInfo.SecondsToTicks(RallyEverySeconds);
        private static readonly long RestsAfterTicks = SimInfo.SecondsToTicks(RestsAfterSeconds);

        /// <summary>The share of max health a second that a rested owner of these gets back; 0 for none.</summary>
        public static float Rests(ReadOnlySpan<RegaliaDefinition?> held)
        {
            float most = 0f;
            for (int s = 0; s < held.Length; s++) if (held[s] is RegaliaDefinition d) most = Math.Max(most, d.Rests);
            return most;
        }

        /// <summary>The share of max health these give back when their owner is nearly down; 0 for none.</summary>
        public static float Rallies(ReadOnlySpan<RegaliaDefinition?> held)
        {
            float most = 0f;
            for (int s = 0; s < held.Length; s++) if (held[s] is RegaliaDefinition d) most = Math.Max(most, d.Rallies);
            return most;
        }

        /// <summary>Whether nobody has struck it for long enough.</summary>
        public static bool IsRested(Unit unit, long tick)
        {
            long struck = unit.StruckAtTick;
            return struck == 0 || tick - struck >= RestsAfterTicks;
        }

        /// <summary>One tick of a living Claimant.</summary>
        internal static void Tick(Unit unit, long tick)
        {
            Inventory bag = unit.Regalia;
            float rests = Rests(bag.AsSpan());
            if (rests > 0f && IsRested(unit, tick)) unit.Mend(rests * unit.Stats.Get(Stats.StatId.MaxHealth) * (float)SimInfo.SecondsPerTick);
            if (tick >= bag.RallyReadyAt && IsNearlyDown(unit) && Rallies(bag.AsSpan()) is > 0f and float share) bag.Rally(share, tick);
            if (tick < bag.RallyUntil) unit.Mend(bag.RallyShare * unit.Stats.Get(Stats.StatId.MaxHealth) / RallyTicks);
        }

        private static bool IsNearlyDown(Unit unit)
        {
            for (int b = 0; b < Unit.MaxBodies; b++)
                if (unit.BodyAt(b) is Unit body && !body.IsDead && !body.IsLikeness && body.Health < RalliesBelow * body.MaxHealth) return true;
            return false;
        }
    }
}
