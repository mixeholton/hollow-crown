using System;
using System.Globalization;
using System.Text;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Client
{
    /// <summary>Numbers and names as the HUD writes them. Each call makes a string: call when the value shown changes.</summary>
    public static class HudText
    {
        /// <summary>
        /// A name to show from a content id until there are texts to translate: the last part, its words with capitals
        /// ("brakka.chisel_strike" is "Chisel Strike"), but for the small ones between them ("Gaoler of Rams"), and the
        /// apostrophe an id cannot have ("spell.kings_brand" is "King's Brand").
        /// </summary>
        public static string Name(string id)
        {
            if (Named.TryGetValue(id, out string? own)) return own;
            var name = new StringBuilder();
            string[] words = id.Substring(id.LastIndexOf('.') + 1).Split('_');
            for (int i = 0; i < words.Length; i++)
            {
                string word = words[i];
                if (word.Length == 0) continue;
                bool between = i > 0 && i < words.Length - 1;
                if (name.Length > 0) name.Append(' ');
                name.Append(between && System.Array.IndexOf(Small, word) >= 0 ? word[0] : char.ToUpperInvariant(word[0]));
                if (i < words.Length - 1 && System.Array.IndexOf(Owners, word) >= 0) name.Append(word, 1, word.Length - 2).Append("'s");
                else name.Append(word, 1, word.Length - 1);
            }
            return name.ToString();
        }

        /// <summary>Those whose ids would give two abilities one name. The ids stay: replays and sounds go by them.</summary>
        private static readonly System.Collections.Generic.Dictionary<string, string> Named = new System.Collections.Generic.Dictionary<string, string>
        {
            ["rafe.the_great_wheel"] = "Keen Edge", // Hugh has the other
            ["godwin.shackle"] = "Ball and Chain", // and Mordaunt
            ["hedda.skinning_knife"] = "Flaying Knife", // and the shop
        };
        private static readonly string[] Small = { "of", "the", "and", "a", "to", "in", "on" };
        /// <summary>Whoever something in a name belongs to, as the ids write it.</summary>
        private static readonly string[] Owners = { "kings", "quarrymans", "queens", "gaolers", "headsmans", "riders", "servants", "potters", "travellers", "surgeons", "butchers", "hangmans", "bloodletters", "pilgrims" };

        /// <summary>A Claimant's name without the title: "Brakka, the Royal Mason" is "Brakka".</summary>
        public static string ShortName(string name)
        {
            int comma = name.IndexOf(',');
            return comma < 0 ? name : name.Substring(0, comma);
        }

        /// <summary>A role as the shop calls it.</summary>
        public static string Role(ClaimantRole role) => role == ClaimantRole.Jungle ? "Hunter" : role == ClaimantRole.Mid ? "Middle" : role.ToString();

        /// <summary>What one who plays it does.</summary>
        public static string Duty(ClaimantRole role) => role switch
        {
            ClaimantRole.Solo => "Holds the Moat, the long upper road, alone.",
            ClaimantRole.Jungle => "Clears the camps of the Hollows between the roads. The hunt's Regalia is sold to you alone.",
            ClaimantRole.Mid => "Holds the king's road, the shortest, and helps on either side.",
            ClaimantRole.Carry => "Gathers gold on the Orchard road and hits hardest late.",
            _ => "Keeps the carry alive on the Orchard road, and gives sight.",
        };

        /// <summary>A stat's name inside a line: "max health".</summary>
        public static string Stat(StatId stat)
        {
            switch (stat)
            {
                case StatId.MaxResource: return "max mana";
                case StatId.ResourceRegen: return "mana regeneration";
                case StatId.HealthRegen: return "health regeneration";
            }
            string id = stat.ToString();
            var name = new StringBuilder();
            for (int i = 0; i < id.Length; i++)
            {
                if (i > 0 && char.IsUpper(id[i])) name.Append(' ');
                name.Append(char.ToLowerInvariant(id[i]));
            }
            return name.ToString();
        }

        /// <summary>What a piece of Regalia gives, a line each: "+30 attack damage", "+25% attack speed".</summary>
        public static string Stats(RegaliaDefinition regalia)
        {
            var text = new StringBuilder();
            for (int i = 0; i < regalia.FlatStats.Length; i++) Line(regalia.FlatValues[i], "", regalia.FlatStats[i]);
            for (int i = 0; i < regalia.PercentStats.Length; i++) Line(regalia.PercentValues[i] * 100f, "%", regalia.PercentStats[i]);
            if (regalia.MonsterBounty > 0f) text.Append("\nmonsters are worth ").Append(Number(regalia.MonsterBounty * 100f, "0.#")).Append("% more gold and experience to you");
            if (regalia.Rests > 0f) Say($"after {Healing.RestsAfterSeconds:0} s in which nobody strikes you, {Number(regalia.Rests * 100f, "0.#")}% of your max health comes back each second");
            if (regalia.Rallies > 0f) Say($"below {Healing.RalliesBelow * 100f:0}% health {Number(regalia.Rallies * 100f, "0.#")}% of your max health comes back over {Healing.RallySeconds:0} s, once in {Healing.RallyEverySeconds:0} s whatever you hold");
            if (regalia.Festers > 0f) Say($"whoever you harm is healed {Number(regalia.Festers * 100f, "0.#")}% less for {Festering.Seconds:0} s");
            if (regalia.FestersBack > 0f) Say($"whoever strikes you is healed {Number(regalia.FestersBack * 100f, "0.#")}% less for {Festering.Seconds:0} s");
            if (regalia.Brawn > 0f) Say($"{Number(regalia.Brawn * 100f, "0.##")}% of your max health is attack damage, and {Number(regalia.Brawn * Brawn.PowerForDamage * 100f, "0.##")}% ability power");
            if (regalia.BiteShare > 0f)
                Say($"{(regalia.BiteEveryTicks > 0 ? $"once in {Number(regalia.BiteEveryTicks / (float)SimInfo.TicksPerSecond, "0.#")} s " : "")}{(regalia.Bites == BitesWith.Attacks ? "your attack" : regalia.Bites == BitesWith.Abilities ? "your ability" : "your attack or ability")} takes {Number(regalia.BiteShare * 100f, "0.#")}% of its target's max health besides, of a monster at most {Biting.MostOfMonsters:0}");
            return text.ToString();

            void Say(string line) => text.Append(text.Length > 0 ? "\n" : "").Append(line);

            void Line(float value, string unit, StatId stat)
            {
                if (stat == StatId.MonsterDamage || stat == StatId.MonsterMending)
                {
                    if (text.Length > 0) text.Append('\n');
                    string share = value.ToString("0.##", CultureInfo.InvariantCulture);
                    text.Append(stat == StatId.MonsterDamage ? $"+{share}% damage to monsters" : $"{share}% of it back as health");
                    return;
                }
                if (stat == StatId.AttackSteal || stat == StatId.AbilitySteal)
                {
                    Say($"{Number(value, "0.##")}% of what your {(stat == StatId.AttackSteal ? "attacks" : "abilities")} take comes back as health");
                    return;
                }
                if (stat == StatId.ArmorPierce || stat == StatId.ResistPierce)
                {
                    if (text.Length > 0) text.Append('\n');
                    text.Append("ignores ").Append(value.ToString("0.##", CultureInfo.InvariantCulture)).Append(stat == StatId.ArmorPierce ? "% of armor" : "% of resist");
                    return;
                }
                if (text.Length > 0) text.Append('\n');
                text.Append('+').Append(value.ToString("0.##", CultureInfo.InvariantCulture)).Append(unit).Append(' ').Append(Stat(stat));
            }
        }

        /// <summary>
        /// How a piece grows: "Grows by 0.5 attack damage with every Levy or monster you strike down, up to 60 times.";
        /// held, also how far it has come: "So far 12 times: +6 attack damage". Empty for one that does not.
        /// </summary>
        public static string Growth(RegaliaDefinition regalia, int grown = -1)
        {
            if (regalia.Grows == GrowsWith.Nothing) return "";
            var text = new StringBuilder("Grows by ");
            Gains(1, "");
            text.Append(regalia.Grows switch
            {
                GrowsWith.Blows => " with every Levy or monster you strike down",
                GrowsWith.Camps => " with every camp you clear or help to clear",
                GrowsWith.Falls => " with every enemy Claimant you fell or help to fell",
                GrowsWith.Duels => $" each time you and an enemy Claimant trade blows, once in {RegaliaGrowth.DuelEverySeconds:0} s",
                _ => " every minute you hold it",
            }).Append(", up to ").Append(regalia.GrowsMost).Append(" times.");
            if (grown < 0) return text.ToString();
            text.Append("\nSo far ").Append(grown).Append(grown == 1 ? " time" : " times");
            if (grown == 0) return text.Append('.').ToString();
            text.Append(": ");
            Gains(grown, "+");
            return text.Append('.').ToString();

            void Gains(int times, string sign)
            {
                for (int i = 0; i < regalia.GrowthStats.Length; i++)
                    text.Append(i == 0 ? "" : i == regalia.GrowthStats.Length - 1 ? " and " : ", ").Append(sign)
                        .Append(Number(regalia.GrowthValues[i] * times, "0.##")).Append(' ').Append(Stat(regalia.GrowthStats[i]));
            }
        }

        /// <summary>A number as the HUD writes it, the same in every country.</summary>
        internal static string Number(float value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

        /// <summary>A reach from here on is anywhere on the map: no number says more.</summary>
        internal const float AcrossTheMap = 300f;

        /// <summary>
        /// What casting an ability takes at this rank, or at its first while not learned: "Rank 2 of 5", "Costs 40, again
        /// after 7.5 s, reaches 9 m". With haste, the wait it leaves.
        /// </summary>
        public static string Casting(AbilityDefinition ability, int rank, float haste = 0f)
        {
            int at = Math.Max(1, rank);
            float again = ability.Cooldown.At(at) * 100f / (100f + (ability.IsSpell ? 0f : Math.Max(0f, haste)));
            float cost = ability.Cost.At(at);
            string reach = ability.Targeting.Type == TargetingType.Self || ability.Targeting.Range >= AcrossTheMap ? "" : $", reaches {Number(ability.Targeting.Range, "0.#")} m";
            return string.Format(CultureInfo.InvariantCulture, "{0}\n{1}, again after {2:0.#} s{3}",
                ability.IsSpell ? "A spell of your choice" : ability.IsCarried ? (rank < 1 ? "None left: sold at the shop" : $"{rank} left") : rank < 1 ? "Not learned yet" : $"Rank {rank} of {ability.MaxRank}",
                cost > 0f ? "Costs " + cost.ToString("0", CultureInfo.InvariantCulture) + (ability.CostsHealth ? " health" : "") : "Costs nothing", again, reach);
        }

        /// <summary>Minutes and seconds: "37:30".</summary>
        public static string Clock(double seconds)
        {
            int whole = (int)Math.Max(0, Math.Floor(seconds));
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", whole / 60, whole % 60);
        }

        /// <summary>Whole seconds, tenths in the last one, both rounded up (never 0 while it waits); nothing when ready.</summary>
        public static string Cooldown(float seconds)
        {
            int tenths = CooldownTenths(seconds);
            if (tenths == 0) return "";
            return seconds > 1f ? (tenths / 10).ToString(CultureInfo.InvariantCulture) : (tenths / 10f).ToString("0.0", CultureInfo.InvariantCulture);
        }

        /// <summary>What <see cref="Cooldown"/> writes, in tenths of a second: the same number, the same text.</summary>
        public static int CooldownTenths(float seconds) =>
            !(seconds > 0f) ? 0 : seconds > 1f ? 10 * (int)MathF.Ceiling(seconds) : (int)MathF.Ceiling(seconds * 10f);
    }
}
