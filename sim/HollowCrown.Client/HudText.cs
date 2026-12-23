using System;
using System.Globalization;
using System.Text;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Client
{
    /// <summary>Numbers and names as the HUD writes them. Each call makes a string: call when the value shown changes.</summary>
    public static class HudText
    {
        /// <summary>
        /// A name to show from a content id until there are texts to translate: the last part, its words with capitals
        /// ("brakka.chisel_strike" is "Chisel Strike").
        /// </summary>
        public static string Name(string id)
        {
            var name = new StringBuilder();
            bool start = true;
            for (int i = id.LastIndexOf('.') + 1; i < id.Length; i++)
            {
                if (id[i] == '_')
                {
                    start = true;
                    continue;
                }
                if (start && name.Length > 0) name.Append(' ');
                name.Append(start ? char.ToUpperInvariant(id[i]) : id[i]);
                start = false;
            }
            return name.ToString();
        }

        /// <summary>A Claimant's name without the title: "Brakka, the Royal Mason" is "Brakka".</summary>
        public static string ShortName(string name)
        {
            int comma = name.IndexOf(',');
            return comma < 0 ? name : name.Substring(0, comma);
        }

        /// <summary>A stat's name inside a line: "max health".</summary>
        public static string Stat(StatId stat)
        {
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
            return text.ToString();

            void Line(float value, string unit, StatId stat)
            {
                if (text.Length > 0) text.Append('\n');
                text.Append('+').Append(value.ToString("0.##", CultureInfo.InvariantCulture)).Append(unit).Append(' ').Append(Stat(stat));
            }
        }

        /// <summary>A number as the HUD writes it, the same in every country.</summary>
        internal static string Number(float value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

        /// <summary>
        /// What casting an ability takes at this rank, or at its first while not learned: "Rank 2 of 5", "Costs 40, again
        /// after 7.5 s, reaches 9 m". With haste, the wait it leaves.
        /// </summary>
        public static string Casting(AbilityDefinition ability, int rank, float haste = 0f)
        {
            int at = Math.Max(1, rank);
            float again = ability.Cooldown.At(at) * 100f / (100f + Math.Max(0f, haste));
            float cost = ability.Cost.At(at);
            string reach = ability.Targeting.Type == TargetingType.Self ? "" : $", reaches {Number(ability.Targeting.Range, "0.#")} m";
            return string.Format(CultureInfo.InvariantCulture, "{0}\n{1}, again after {2:0.#} s{3}",
                rank < 1 ? "Not learned yet" : $"Rank {rank} of {ability.MaxRank}",
                cost > 0f ? "Costs " + cost.ToString("0", CultureInfo.InvariantCulture) : "Costs nothing", again, reach);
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
