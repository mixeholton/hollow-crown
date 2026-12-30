using System;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Items
{
    /// <summary>What a piece that bites bites with.</summary>
    public enum BitesWith : byte
    {
        Nothing,
        Attacks,
        Abilities,
        Both,
    }

    /// <summary>
    /// The pieces against much health (docs/BLUEPRINT.md, Regalia; asked for by the owner on 2026-12-30): a blow of their
    /// owner takes a share of its target's max health as well. It is part of the blow: of its kind, less by armor or resist,
    /// and stolen from as the rest of it. Of Claimants, and of the monsters of the Hollows, but of those no more than
    /// <see cref="MostOfMonsters"/>, or the Hound would be nothing to them; not of Levies and not of walls. One that bites
    /// only once in a while bites all that is struck in the same tick.
    /// </summary>
    public static class Biting
    {
        /// <summary>The most a blow takes so from a monster, before its armor.</summary>
        public const float MostOfMonsters = 30f;

        /// <summary>What this blow takes besides, before armor or resist.</summary>
        internal static float Of(Unit source, Unit target, bool attack, long tick)
        {
            if (source.Role != UnitRole.Claimant || source.IsLikeness || source.Team == target.Team) return 0f;
            bool monster = target.Brain.Kind == BrainKind.Monster;
            if (!monster && target.Role != UnitRole.Claimant) return 0f;
            Inventory bag = source.Regalia;
            float takes = 0f;
            for (int s = 0; s < Inventory.Slots; s++)
            {
                if (!(bag[s] is { BiteShare: > 0f } piece) || piece.Bites == (attack ? BitesWith.Abilities : BitesWith.Attacks) || !bag.Bite(s, piece.BiteEveryTicks, tick)) continue;
                float bite = piece.BiteShare * target.MaxHealth;
                takes += monster ? Math.Min(bite, MostOfMonsters) : bite;
            }
            return takes;
        }
    }
}
