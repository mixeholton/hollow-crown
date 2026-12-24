using System;
using System.Text;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Client
{
    /// <summary>The player's own stats in words: the block on the panel, what each means, and what its Claimant can by nature.</summary>
    public static class StatsText
    {
        /// <summary>The block's rows, left column then right, in the order of <see cref="Values"/>.</summary>
        public static readonly string[] Names = { "Attack\nPower\nArmor\nResist\nHaste", "Att. speed\nRange\nSpeed\nHealth/s\nMana/s" };

        private static readonly StatId[][] Rows =
        {
            new[] { StatId.AttackDamage, StatId.AbilityPower, StatId.Armor, StatId.Resist, StatId.AbilityHaste },
            new[] { StatId.AttackSpeed, StatId.AttackRange, StatId.MoveSpeed, StatId.HealthRegen, StatId.ResourceRegen },
        };

        /// <summary>A column's values, a line each beside its name: whole numbers on the left, two places on the right.</summary>
        public static string Values(int column, Func<StatId, float> stats)
        {
            var text = new StringBuilder();
            foreach (StatId stat in Rows[column])
            {
                if (text.Length > 0) text.Append('\n');
                text.Append(HudText.Number(stats(stat), column == 0 ? "0" : "0.0#"));
            }
            return text.ToString();
        }

        /// <summary>What the numbers do.</summary>
        public static string Meaning(Func<StatId, float> stats)
        {
            float attack = stats(StatId.AttackDamage), speed = stats(StatId.AttackSpeed), haste = Math.Max(0f, stats(StatId.AbilityHaste));
            return $"Attack and speed: {N(attack, "0")} physical damage, {N(speed, "0.0#")} times a second: {N(attack * speed, "0")} a second\n" +
                   $"Power: {N(stats(StatId.AbilityPower), "0")}, what abilities add a share of\n" +
                   $"Armor: {Less(StatId.Armor)} physical damage\n" +
                   $"Resist: {Less(StatId.Resist)} magic damage\n" +
                   $"Haste: abilities are ready {N(100f - 10000f / (100f + haste), "0")}% sooner" +
                   Pierces(StatId.ArmorPierce, "armor") + Pierces(StatId.ResistPierce, "resist") +
                   (stats(StatId.MonsterDamage) > 0f ? $"\nMonsters: {N(stats(StatId.MonsterDamage), "0.#")}% more damage, {N(stats(StatId.MonsterMending), "0.#")}% of it back as health" : "");

            string Pierces(StatId stat, string what)
            {
                float share = Math.Min(stats(stat), CombatService.MostPierced * 100f);
                return share > 0f ? $"\nPiercing: ignores {N(share, "0.#")}% of their {what}" : "";
            }

            string Less(StatId defence)
            {
                float taken = CombatService.Mitigation(stats(defence));
                return taken <= 1f ? N((1f - taken) * 100f, "0") + "% less" : N((taken - 1f) * 100f, "0") + "% more";
            }
        }

        private static string N(float value, string format) => HudText.Number(value, format);

        /// <summary>What a Claimant is good at and its trait, if it has one: no button shows either.</summary>
        public static string Nature(ClaimantDefinition claimant)
        {
            if (claimant == null) throw new ArgumentNullException(nameof(claimant));
            string trait = Trait(claimant);
            string strong = "Strengths: " + string.Join(", ", claimant.Strengths);
            return trait.Length == 0 ? strong : strong + "\n\n" + trait;
        }

        private static string Trait(ClaimantDefinition c)
        {
            if (c.SentenceRatio > 0f)
                return $"Sentence: {Percent(c.SentenceRatio)} of the health you take from an enemy is its Sentence. " +
                       $"It fades once you have not hurt that enemy for {N(SentenceSystem.FadeDelaySeconds, "0.#")} s.";
            if (c.TetherLimit > 0)
                return $"Threads: each attack ties a thread to its target, up to {c.TetherLimit}. They hold for {N(c.TetherSeconds, "0.#")} s.";
            if (c.PealRatio > 0f)
                return $"The bell: {Percent(c.PealRatio)} of every enemy blow is stored in it, up to {Percent(c.PealCap)} of your max health. " +
                       $"It dies away {N(PealSystem.FadeDelaySeconds, "0.#")} s after the last blow.";
            if (c.LongShot.Max > 0f)
                return $"Long shot: attacks hit {Percent(c.LongShot.PerMetre)} harder for each metre beyond {N(c.LongShot.From, "0.#")}, up to {Percent(c.LongShot.Max)}.";
            return "";
        }

        private static string Percent(float share) => N(share * 100f, "0.#") + "%";
    }
}
