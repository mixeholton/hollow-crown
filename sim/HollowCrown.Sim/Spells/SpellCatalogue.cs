using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Spells
{
    /// <summary>
    /// The spells any Claimant may choose in the shop, two at a time, for nothing: content/spells/spells.json. They have
    /// two ability slots of their own, cost no resource, grow by themselves with the Claimant's level and take no haste.
    /// A cooldown is never won back by choosing: a new spell waits out what the old one in its slot had left, and a
    /// spell that changes slots takes its own along. Strict loading, every error at once.
    /// </summary>
    public sealed class SpellCatalogue
    {
        public const int SchemaVersion = 1;
        /// <summary>How many a Claimant has, and the ability slot of the first.</summary>
        public const int Places = 2, FirstSlot = AbilitySlots.FirstPair - Places;

        /// <summary>One of the slots of a Claimant's that hold a spell.</summary>
        public static bool IsSlot(int slot) => slot >= FirstSlot && slot < FirstSlot + Places;
        /// <summary>The most there may be: a choice names its spell and its place in one small number.</summary>
        public const int MostSpells = 32;

        /// <summary>The levels a spell's ranks come at.</summary>
        public static readonly int[] RankLevels = { 1, 6, 11, 16 };

        private readonly AbilityDefinition[] _all;
        private readonly int[][] _advice;

        private SpellCatalogue(AbilityDefinition[] all, int[][] advice)
        {
            _all = all;
            _advice = advice;
        }

        public int Count => _all.Length;
        public AbilityDefinition this[int index] => _all[index];

        /// <summary>A spell's place in the catalogue; −1 for null or what is no spell.</summary>
        public int IndexOf(AbilityDefinition? spell) => spell == null ? -1 : Array.IndexOf(_all, spell);

        /// <summary>Which spell suits this role in this place: what bots take and the shop marks.</summary>
        public int Advised(ClaimantRole role, int place) => _advice[(int)role][place];

        public static int RankAt(int level)
        {
            int rank = 0;
            while (rank < RankLevels.Length && level >= RankLevels[rank]) rank++;
            return rank;
        }

        /// <summary>What <see cref="Commands.Command.Choose"/> carries: which spell, for which place.</summary>
        public static int Code(int spell, int place) => spell * Places + place;

        /// <summary>
        /// Puts a spell in a Claimant's slot. One it has in the other slot changes places with what is in this one, each
        /// with its cooldown. False if nothing changes, or while it casts: a spell cannot become another half-way.
        /// </summary>
        internal bool Choose(Unit claimant, int code)
        {
            if (code < 0 || code >= _all.Length * Places || claimant.Casting.IsActive) return false;
            AbilityDefinition spell = _all[code / Places];
            AbilitySlot slot = claimant.Abilities[FirstSlot + code % Places], other = claimant.Abilities[FirstSlot + 1 - code % Places];
            if (slot.Definition == spell) return false;
            if (IsOfSpell(claimant.HeldCast.Order)) claimant.HeldCast = default; // asked for with the spell that was there
            if (IsOfSpell(claimant.Order)) claimant.Order = UnitOrder.None;
            if (other.Definition == spell) other.Exchange(slot);
            else slot.Replace(spell, RankAt(claimant.Stats.Level));
            return true;
        }

        private static bool IsOfSpell(in UnitOrder order) => order.Type == OrderType.Cast && order.Slot >= FirstSlot;

        /// <summary>After a level is gained: its spells keep up with it.</summary>
        internal static void Grow(Unit claimant)
        {
            for (int p = 0; p < Places; p++) claimant.Abilities[FirstSlot + p].GrowTo(RankAt(claimant.Stats.Level));
        }

        public static SpellCatalogue Load(string json, EffectRegistry effects)
        {
            JsonValue root;
            try
            {
                root = JsonReader.Parse(json);
            }
            catch (JsonException e)
            {
                throw new ContentException(new[] { e.Message });
            }

            var errors = new List<string>();
            var r = new ObjectReader(root, "spells", errors);
            int schema = r.OptionalInt("schema", -1);
            if (schema != SchemaVersion) r.Error($"schema must be {SchemaVersion} (found {schema})");
            IReadOnlyList<JsonValue> list = r.RequireArray("spells");
            if (list.Count < Places || list.Count > MostSpells) r.Error($"there must be from {Places} to {MostSpells} spells");
            var all = new List<AbilityDefinition>();
            for (int i = 0; i < list.Count; i++)
            {
                AbilityDefinition? spell = AbilityLibrary.ReadAbility(new ObjectReader(list[i], $"spells[{i}]", errors), effects);
                if (spell == null) continue;
                if (!spell.Id.StartsWith("spell.", StringComparison.Ordinal)) r.Error($"{spell.Id}: id must begin with \"spell.\"");
                if (all.Exists(other => other.Id == spell.Id)) r.Error($"duplicate spell id '{spell.Id}'");
                if (spell.MaxRank != 1 && spell.MaxRank != RankLevels.Length) r.Error($"{spell.Id}: give one value or {RankLevels.Length}, one for each rank");
                if (spell.Cost.Max > 0f) r.Error($"{spell.Id}: a spell costs nothing");
                spell.IsSpell = true;
                all.Add(spell);
            }
            int[][] advice = ReadAdvice(r.RequireObject("advice"), all);
            r.ReportUnknownProperties();
            if (errors.Count > 0) throw new ContentException(errors);
            return new SpellCatalogue(all.ToArray(), advice);
        }

        private static int[][] ReadAdvice(ObjectReader? r, List<AbilityDefinition> all)
        {
            var roles = (ClaimantRole[])Enum.GetValues(typeof(ClaimantRole));
            var advice = new int[roles.Length][];
            if (r == null || !r.IsObject) return advice;
            foreach (ClaimantRole role in roles)
            {
                IReadOnlyList<JsonValue> two = r.RequireArray(role.ToString());
                var places = new int[Places];
                if (two.Count != Places) r.Error($"{role} must name {Places} spells");
                for (int p = 0; p < Places && p < two.Count; p++)
                {
                    string id = two[p].Kind == JsonKind.String ? two[p].AsString() : "";
                    places[p] = all.FindIndex(s => s.Id == id);
                    if (places[p] < 0) r.Error($"{role} names '{id}', which is no spell");
                }
                if (places[0] == places[1]) r.Error($"{role} names the same spell twice");
                advice[(int)role] = places;
            }
            r.ReportUnknownProperties();
            return advice;
        }
    }
}
