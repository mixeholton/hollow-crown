using System;
using System.Collections.Generic;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Items
{
    /// <summary>
    /// What is best for a Claimant in this match (docs/BLUEPRINT.md §13): the build of its first strength, bent to the
    /// enemies by what the scoreboard tells of them (<see cref="Muster"/>). Of the pieces the catalogue names as answers
    /// it takes the guard and the boots against what they deal most, brings the guard forward for one that keeps
    /// falling, and when they have grown tough puts a piercing piece in for the last of its own, where it does most
    /// (<see cref="Reckoning"/>). What it holds already it keeps to, so the advice does not turn as it follows it. The
    /// same for the player's shop and the bots. Shared and unchanging; advising allocates nothing.
    /// </summary>
    public sealed class BuildAdvisor
    {
        /// <summary>With at least this share of one kind it is said to be most of what they deal.</summary>
        public const float Most = 0.55f;
        /// <summary>From this armor or resist on average a piercing piece is worth its slot.</summary>
        public const float ToughFrom = 60f;
        /// <summary>It keeps falling: this often, and more often than it had a hand in a kill.</summary>
        public const int FallsOften = 4;
        /// <summary>Every kill makes an enemy weigh this much more, up to <see cref="MostFed"/>.</summary>
        private const float PerKill = 0.15f, MostFed = 2.5f;
        /// <summary>Gold in blades or candles that weighs as much as one enemy made to hurt.</summary>
        private const float GoldPerFoe = 4000f;

        private readonly struct Nature
        {
            public readonly ClaimantDefinition Claimant;
            /// <summary>The share of what it deals that is physical, and how much it is made to hurt.</summary>
            public readonly float Physical, Harm;

            public Nature(ClaimantDefinition claimant, float physical, float harm)
            {
                Claimant = claimant;
                Physical = physical;
                Harm = harm;
            }
        }

        private readonly RegaliaCatalogue _catalogue;
        private readonly Dictionary<string, Nature> _natures = new Dictionary<string, Nature>(StringComparer.Ordinal);

        public BuildAdvisor(RegaliaCatalogue catalogue, ClaimantCatalogue claimants)
        {
            _catalogue = catalogue;
            for (int i = 0; i < claimants.Count; i++) _natures.Add(claimants[i].Id, NatureOf(claimants[i]));
        }

        /// <summary>The share of what this Claimant deals that is physical: its attacks and what its abilities say.</summary>
        public float PhysicalShare(string claimant) => _natures[claimant].Physical;

        /// <param name="role">What it plays: a hunter begins with its piece of the hunt, in the place of the last of its build.</param>
        /// <param name="held">Its six slots.</param>
        public void Advise(string claimant, ClaimantRole role, UnitId me, TeamId team, int level, ReadOnlySpan<RegaliaDefinition?> held, Muster muster, BuildAdvice into)
        {
            into.Clear();
            into.PhysicalShare = 0.5f;
            into.Toughness = 0f;
            into.Loudest = into.Toughest = -1;
            if (!_natures.TryGetValue(claimant, out Nature own)) return;
            IReadOnlyList<RegaliaDefinition> build = _catalogue.BuildFor(own.Claimant.Strengths);
            for (int i = 0; i < build.Count; i++) into.Add(build[i]);
            if (role == Hunting.Role) Hunt(own.Claimant, into);

            StatId harm = HarmOf(build);
            Judge(team, level, muster, harm == StatId.AttackDamage, into);
            Boots(held, into);
            Guard(held, into);
            int seat = muster.SeatOf(me);
            bool falls = seat >= 0 && muster.Deaths(seat) >= FallsOften && muster.Deaths(seat) > muster.Kills(seat) + muster.Assists(seat);
            if (!Save(held, harm, falls, into) && falls) Sooner(into);
            Pierce(held, harm, in own, level, into);
        }

        private static Nature NatureOf(ClaimantDefinition claimant)
        {
            ClaimantStrength first = claimant.Strengths.Length > 0 ? claimant.Strengths[0] : ClaimantStrength.Control;
            bool strikes = first == ClaimantStrength.Marksman || first == ClaimantStrength.Fighter || first == ClaimantStrength.Assassin;
            float physical = strikes ? 2f : 1f, magic = 0f; // the attacks
            for (int i = 0; i < claimant.KitCount; i++)
            {
                physical += claimant.Kit(i).PhysicalHits;
                magic += claimant.Kit(i).MagicHits;
            }
            float harm = first == ClaimantStrength.Fighter ? 0.8f : strikes || first == ClaimantStrength.Mage ? 1f : 0.4f;
            return new Nature(claimant, physical / (physical + magic), harm);
        }

        /// <summary>Ability power or attack damage: whichever more of the build gives.</summary>
        private static StatId HarmOf(IReadOnlyList<RegaliaDefinition> build)
        {
            int blades = 0;
            for (int i = 0; i < build.Count; i++)
            {
                if (Gives(build[i], StatId.AttackDamage)) blades++;
                if (Gives(build[i], StatId.AbilityPower)) blades--;
            }
            return blades >= 0 ? StatId.AttackDamage : StatId.AbilityPower;
        }

        // ---------------------------------------------------------------- the enemies

        private void Judge(TeamId team, int level, Muster muster, bool byArmor, BuildAdvice into)
        {
            float physical = 0f, magic = 0f, tough = 0f, toughest = float.MinValue, loudestPhysical = 0f, loudestMagic = 0f;
            int foes = 0, blade = -1, candle = -1;
            for (int s = 0; s < muster.Count; s++)
            {
                if (muster.Team(s) == team || !_natures.TryGetValue(muster.Claimant(s), out Nature foe)) continue;
                foes++;
                float weight = foe.Harm * Math.Min(MostFed, 1f + PerKill * muster.Kills(s));
                float ownPhysical = weight * foe.Physical, ownMagic = weight * (1f - foe.Physical), defence = Base(foe.Claimant, byArmor ? StatId.Armor : StatId.Resist, level);
                for (int r = 0; r < Inventory.Slots; r++)
                {
                    if (!(muster.Regalia(s, r) is RegaliaDefinition piece)) continue;
                    if (Gives(piece, StatId.AttackDamage)) ownPhysical += piece.Cost / GoldPerFoe;
                    else if (Gives(piece, StatId.AbilityPower)) ownMagic += piece.Cost / GoldPerFoe;
                    defence += Flat(piece, byArmor ? StatId.Armor : StatId.Resist);
                }
                physical += ownPhysical;
                magic += ownMagic;
                tough += defence;
                if (ownPhysical > loudestPhysical) (loudestPhysical, blade) = (ownPhysical, s);
                if (ownMagic > loudestMagic) (loudestMagic, candle) = (ownMagic, s);
                if (defence > toughest) (toughest, into.Toughest) = (defence, s);
            }
            if (foes == 0) return;
            into.PhysicalShare = physical / (physical + magic);
            into.Toughness = tough / foes;
            into.Loudest = into.PhysicalShare >= 0.5f ? blade : candle;
        }

        private static float Base(ClaimantDefinition claimant, StatId stat, int level)
        {
            for (int i = 0; i < claimant.Stats.Length; i++)
                if (claimant.Stats[i] == stat) return claimant.Base[i] + claimant.PerLevel[i] * (level - 1);
            return 0f;
        }

        // ---------------------------------------------------------------- the answers

        private void Hunt(ClaimantDefinition claimant, BuildAdvice into)
        {
            int last = into.Count - 1;
            while (last >= 0 && into[last].Kind == RegaliaKind.Draught) last--;
            if (last < 0 || !(_catalogue.HuntFor(claimant.Strengths) is RegaliaDefinition piece)) return;
            into.Set(last, piece);
            into.Because(last, AdviceReason.Hunts);
            into.Forward(last, 0);
        }

        private void Boots(ReadOnlySpan<RegaliaDefinition?> held, BuildAdvice into)
        {
            int at = -1;
            for (int i = 0; i < into.Count; i++) if (into[i].Kind == RegaliaKind.Boots) at = i;
            if (at < 0) return;
            for (int s = 0; s < held.Length; s++)
                if (held[s] is RegaliaDefinition worn && worn.Kind == RegaliaKind.Boots && worn.Components.Length > 0) into.Set(at, worn);
            RegaliaDefinition? armor = _catalogue.Answers.ArmorBoots, resist = _catalogue.Answers.ResistBoots;
            if (into[at] != armor && into[at] != resist) return; // it wants something else of its boots
            if (armor != null && resist != null && !Holds(held, into[at])) into.Set(at, into.PhysicalShare >= 0.5f ? armor : resist);
            Explain(into, at, into[at] == armor);
        }

        private void Guard(ReadOnlySpan<RegaliaDefinition?> held, BuildAdvice into)
        {
            RegaliaDefinition? armor = _catalogue.Answers.Armor, resist = _catalogue.Answers.Resist;
            if (armor == null || resist == null) return;
            int first = -1, second = -1;
            for (int i = 0; i < into.Count; i++)
            {
                if (into[i] != armor && into[i] != resist) continue;
                if (first < 0) first = i;
                else second = i;
            }
            if (first < 0) return;
            bool begunArmor = Begun(held, armor), begunResist = Begun(held, resist);
            bool wantsArmor = begunArmor != begunResist ? begunArmor : into.PhysicalShare >= 0.5f;
            into.Set(first, wantsArmor ? armor : resist);
            Explain(into, first, wantsArmor);
            if (second < 0) return;
            into.Set(second, wantsArmor ? resist : armor);
            Explain(into, second, !wantsArmor);
        }

        private static void Explain(BuildAdvice into, int at, bool armor)
        {
            float share = armor ? into.PhysicalShare : 1f - into.PhysicalShare;
            into.Because(at, share < Most ? AdviceReason.Suits : armor ? AdviceReason.Physical : AdviceReason.Magic);
        }

        /// <summary>
        /// Whoever keeps falling and builds little guard (one piece at most) gets the piece that heals who is nearly down, in
        /// the place of the last of its own, and next: false for those with guard enough. Held or not, one that has it keeps it.
        /// </summary>
        private bool Save(ReadOnlySpan<RegaliaDefinition?> held, StatId harm, bool falls, BuildAdvice into)
        {
            RegaliaDefinition? saves = harm == StatId.AttackDamage ? _catalogue.Answers.SavesBlade : _catalogue.Answers.SavesCandle;
            if (saves == null || (!falls && !Holds(held, saves))) return false;
            int guards = 0, last = -1;
            for (int i = 0; i < into.Count; i++)
            {
                if (into[i].Kind == RegaliaKind.Guard) guards++;
                else if (into[i].Kind != RegaliaKind.Draught && into[i].Kind != RegaliaKind.Hunt && Gives(into[i], harm) && !Holds(held, into[i])) last = i;
            }
            if (guards > 1 || last < 0) return false;
            into.Set(last, saves);
            into.Because(last, AdviceReason.Falls);
            into.Forward(last, Math.Min(last, AfterFalls));
            return true;
        }

        private const int AfterFalls = 2;

        /// <summary>The first piece of guard comes right after the first two: its boots, and one of its own or of the hunt.</summary>
        private static void Sooner(BuildAdvice into)
        {
            for (int i = 0; i < into.Count; i++)
            {
                if (into[i].Kind != RegaliaKind.Guard) continue;
                if (i <= AfterFalls) return;
                into.Because(i, AdviceReason.Falls);
                into.Forward(i, AfterFalls);
                return;
            }
        }

        private void Pierce(ReadOnlySpan<RegaliaDefinition?> held, StatId harm, in Nature own, int level, BuildAdvice into)
        {
            RegaliaDefinition? piercing = harm == StatId.AttackDamage ? _catalogue.Answers.ArmorPierce : _catalogue.Answers.ResistPierce;
            if (piercing == null || (into.Toughness < ToughFrom && !Begun(held, piercing))) return;
            int first = -1, last = -1, count = 0;
            for (int i = 0; i < into.Count; i++)
            {
                if (into[i].Kind == RegaliaKind.Draught || !Gives(into[i], harm)) continue;
                count++;
                if (first < 0) first = i;
                else if (!Holds(held, into[i]) && into.Reason(i) != AdviceReason.Falls) last = i;
            }
            if (count < 3 || last < 0) return;
            float swift = harm != StatId.AttackDamage ? 0f : own.Claimant.Strengths[0] == ClaimantStrength.Marksman ? 1f : 0.5f;
            var reckoning = new Reckoning(harm, Base(own.Claimant, StatId.AttackDamage, level), swift, into.Toughness);
            int to = first + 1; // the first place where it does more than what stands there
            while (to < last && (!Gives(into[to], harm) || reckoning.Deals(into, to, piercing) < reckoning.Deals(into, to, into[to]))) to++;
            into.Set(last, piercing);
            into.Because(last, harm == StatId.AttackDamage ? AdviceReason.Armored : AdviceReason.Warded);
            into.Forward(last, to);
        }

        private static bool Holds(ReadOnlySpan<RegaliaDefinition?> held, RegaliaDefinition piece)
        {
            for (int s = 0; s < held.Length; s++) if (held[s] == piece) return true;
            return false;
        }

        /// <summary>It holds the piece, or one that was made for it: a part that has parts itself.</summary>
        private static bool Begun(ReadOnlySpan<RegaliaDefinition?> held, RegaliaDefinition piece)
        {
            if (Holds(held, piece)) return true;
            for (int c = 0; c < piece.Components.Length; c++)
                if (piece.Components[c].Components.Length > 0 && Begun(held, piece.Components[c])) return true;
            return false;
        }

        private static bool Gives(RegaliaDefinition piece, StatId stat) => Flat(piece, stat) > 0f;

        private static float Flat(RegaliaDefinition piece, StatId stat) => Reckoning.Of(piece.FlatStats, piece.FlatValues, stat);
    }
}
