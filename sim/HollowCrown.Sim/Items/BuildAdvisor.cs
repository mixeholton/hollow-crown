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
    public sealed partial class BuildAdvisor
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
            into.Reset();
            if (!_natures.TryGetValue(claimant, out Nature own)) return;
            IReadOnlyList<RegaliaDefinition> build = _catalogue.BuildFor(own.Claimant.Strengths);
            for (int i = 0; i < build.Count; i++) into.Add(build[i]);
            if (role == Hunting.Role) Hunt(own.Claimant, held, into);

            StatId harm = into.Harm = HarmOf(build);
            into.Buyer = BuyerOf(own.Claimant, harm);
            Judge(team, level, muster, harm == StatId.AttackDamage, into);
            JudgeHealing(me, team, muster, into);
            Boots(held, into);
            Guard(held, into);
            Keep(held, into, true);
            int seat = muster.SeatOf(me);
            bool falls = seat >= 0 && muster.Deaths(seat) >= FallsOften && muster.Deaths(seat) > muster.Kills(seat) + muster.Assists(seat);
            if (!Save(held, harm, falls, into) && falls) Sooner(into);
            Pierce(held, harm, in own, level, into);
            Fester(held, into);
            Bite(held, into);
            Keep(held, into, false);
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

        private static Buyer BuyerOf(ClaimantDefinition claimant, StatId harm)
        {
            ClaimantStrength first = claimant.Strengths.Length > 0 ? claimant.Strengths[0] : ClaimantStrength.Control;
            if (first == ClaimantStrength.Tank) return Buyer.Guard;
            if (first == ClaimantStrength.Healer || first == ClaimantStrength.Protector || first == ClaimantStrength.Control) return Buyer.Aid;
            return harm == StatId.AttackDamage ? Buyer.Blade : Buyer.Candle;
        }

        // ---------------------------------------------------------------- the enemies

        private void Judge(TeamId team, int level, Muster muster, bool byArmor, BuildAdvice into)
        {
            float physical = 0f, magic = 0f, tough = 0f, toughest = float.MinValue, loudestPhysical = 0f, loudestMagic = 0f;
            float bulk = 0f, thickest = 0f;
            int foes = 0, blade = -1, candle = -1;
            for (int s = 0; s < muster.Count; s++)
            {
                if (muster.Team(s) == team || !_natures.TryGetValue(muster.Claimant(s), out Nature foe)) continue;
                foes++;
                float weight = foe.Harm * Math.Min(MostFed, 1f + PerKill * muster.Kills(s));
                float ownPhysical = weight * foe.Physical, ownMagic = weight * (1f - foe.Physical), defence = Base(foe.Claimant, byArmor ? StatId.Armor : StatId.Resist, level), health = 0f;
                for (int r = 0; r < Inventory.Slots; r++)
                {
                    if (!(muster.Regalia(s, r) is RegaliaDefinition piece)) continue;
                    if (Gives(piece, StatId.AttackDamage)) ownPhysical += piece.Cost / GoldPerFoe;
                    else if (Gives(piece, StatId.AbilityPower)) ownMagic += piece.Cost / GoldPerFoe;
                    defence += Flat(piece, byArmor ? StatId.Armor : StatId.Resist);
                    health += HealthOf(piece);
                }
                physical += ownPhysical;
                magic += ownMagic;
                tough += defence;
                bulk += health;
                if (health > thickest) (thickest, into.Thickest) = (health, s);
                if (ownPhysical > loudestPhysical) (loudestPhysical, blade) = (ownPhysical, s);
                if (ownMagic > loudestMagic) (loudestMagic, candle) = (ownMagic, s);
                if (defence > toughest) (toughest, into.Toughest) = (defence, s);
            }
            if (foes == 0) return;
            into.PhysicalShare = physical / (physical + magic);
            into.Toughness = tough / foes;
            into.Bulk = bulk / foes;
            into.Loudest = into.PhysicalShare >= 0.5f ? blade : candle;
        }

        /// <summary>Who of them heals, and who already does something about it, on either side.</summary>
        private void JudgeHealing(UnitId me, TeamId team, Muster muster, BuildAdvice into)
        {
            float most = 0f, second = 0f;
            for (int s = 0; s < muster.Count; s++)
            {
                bool festers = false, own = muster.Team(s) == team;
                float heals = _natures.TryGetValue(muster.Claimant(s), out Nature foe) && Heals(foe.Claimant) ? 1f : 0f;
                for (int r = 0; r < Inventory.Slots; r++)
                {
                    if (!(muster.Regalia(s, r) is RegaliaDefinition piece)) continue;
                    if (piece.Festers + piece.FestersBack > 0f) festers = true;
                    if (RegaliaWays.Goes(piece, AdviceWay.Steals) || piece.Rests + piece.Rallies > 0f) heals += piece.Cost / GoldPerFoe;
                }
                if (own)
                {
                    if (festers && muster.Unit(s) != me) into.MateFesters = true;
                    continue;
                }
                if (festers) into.FoeFesters = s;
                if (!(heals > 0f)) continue;
                heals *= Math.Min(MostFed, 1f + PerKill * muster.Kills(s));
                into.Mending += heals;
                if (heals > most) (most, second, into.Mender, into.SecondMender) = (heals, most, s, into.Mender);
                else if (heals > second) (second, into.SecondMender) = (heals, s);
            }
        }

        private static bool Heals(ClaimantDefinition claimant) => claimant.Leech > 0f || Array.IndexOf(claimant.Strengths, ClaimantStrength.Healer) >= 0;

        /// <summary>The max health a piece gives: half grown, and a share of what one has late in a match.</summary>
        private static float HealthOf(RegaliaDefinition piece) =>
            Flat(piece, StatId.MaxHealth) + Reckoning.Of(piece.GrowthStats, piece.GrowthValues, StatId.MaxHealth) * piece.GrowsMost / 2f +
            Reckoning.Of(piece.PercentStats, piece.PercentValues, StatId.MaxHealth) * LateHealth;

        private const float LateHealth = 2500f;

        private static float Base(ClaimantDefinition claimant, StatId stat, int level)
        {
            for (int i = 0; i < claimant.Stats.Length; i++)
                if (claimant.Stats[i] == stat) return claimant.Base[i] + claimant.PerLevel[i] * (level - 1);
            return 0f;
        }

        // ---------------------------------------------------------------- the answers

        /// <summary>Its piece of the hunt, first; whichever it holds, for there is only one and none is taken back for another.</summary>
        private void Hunt(ClaimantDefinition claimant, ReadOnlySpan<RegaliaDefinition?> held, BuildAdvice into)
        {
            RegaliaDefinition? piece = _catalogue.HuntFor(claimant.Strengths);
            for (int s = 0; s < held.Length; s++) if (held[s] is RegaliaDefinition own && own.Kind == RegaliaKind.Hunt && own.Components.Length > 0) piece = own;
            int last = into.Count - 1;
            while (last >= 0 && into[last].Kind == RegaliaKind.Draught) last--;
            if (last < 0 || piece == null) return;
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
        /// the place of the last of its own, and next: false for those with guard enough.
        /// </summary>
        private bool Save(ReadOnlySpan<RegaliaDefinition?> held, StatId harm, bool falls, BuildAdvice into)
        {
            RegaliaDefinition? saves = harm == StatId.AttackDamage ? _catalogue.Answers.SavesBlade : _catalogue.Answers.SavesCandle;
            if (saves == null) return false;
            if (into.PlaceOf(saves) >= 0) return true;
            if (!falls) return false;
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
            if (piercing == null || into.PlaceOf(piercing) >= 0 || into.Toughness < ToughFrom) return;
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

        /// <summary>
        /// Against enemies who heal the piece that makes it less, third, in the place of the last of its own: one of a side is
        /// enough, so not if another has one. Whoever has begun it ends it.
        /// </summary>
        private void Fester(ReadOnlySpan<RegaliaDefinition?> held, BuildAdvice into)
        {
            RegaliaDefinition? against = _catalogue.Ways.Against(into);
            if (against == null || HasIt(into) || (!BegunAgainst(held, against) && (into.Mending < MendingFrom || into.MateFesters))) return;
            int last = LastToGive(held, into, true);
            if (last < 0) return;
            into.Set(last, against);
            into.Because(last, AdviceReason.Heals);
            into.Forward(last, Math.Min(last, AfterFalls));
        }

        /// <summary>From this much bought health on average a piece that bites is worth its slot.</summary>
        public const float BulkyFrom = 600f;

        /// <summary>
        /// Against enemies who have bought much health one who lives by its blows takes the piece that takes a share of it, in
        /// the place of the last of its own, third.
        /// </summary>
        private void Bite(ReadOnlySpan<RegaliaDefinition?> held, BuildAdvice into)
        {
            if (into.Bulk < BulkyFrom || into.Buyer == Buyer.Guard || into.Buyer == Buyer.Aid) return;
            RegaliaDefinition[] pieces = _catalogue.Ways.Of(AdviceWay.Bites, into.Buyer);
            if (pieces.Length == 0 || into.PlaceOf(pieces[0]) >= 0) return;
            int last = LastToGive(held, into, true);
            if (last < 0) return;
            into.Set(last, pieces[0]);
            into.Because(last, AdviceReason.Bulky);
            into.Forward(last, Math.Min(last, AfterFalls));
        }

        /// <summary>It holds the piece, or the part of it that works against healing: the rest of it goes into other things too.</summary>
        private static bool BegunAgainst(ReadOnlySpan<RegaliaDefinition?> held, RegaliaDefinition against)
        {
            for (int s = 0; s < held.Length; s++)
                if (held[s] is RegaliaDefinition piece && RegaliaWays.Goes(piece, AdviceWay.Festers) && (piece == against || IsPartOf(piece, against))) return true;
            return false;
        }

        private static bool HasIt(BuildAdvice into)
        {
            for (int i = 0; i < into.Count; i++) if (RegaliaWays.Goes(into[i], AdviceWay.Festers)) return true;
            return false;
        }

        /// <summary>From here on their healing is worth a piece against it: one who lives by healing.</summary>
        public const float MendingFrom = 1f;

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
