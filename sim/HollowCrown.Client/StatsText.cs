using System;
using System.Linq;
using System.Text;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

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
                   Steals() +
                   (stats(StatId.MonsterDamage) > 0f ? $"\nMonsters: {N(stats(StatId.MonsterDamage), "0.#")}% more damage, {N(stats(StatId.MonsterMending), "0.#")}% of it back as health" : "");

            string Steals()
            {
                float attacks = stats(StatId.AttackSteal), abilities = stats(StatId.AbilitySteal);
                return attacks + abilities > 0f ? $"\nLife steal: {N(attacks, "0.#")}% of what attacks take comes back, {N(abilities, "0.#")}% of what abilities take" : "";
            }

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

        private static readonly (StatId Stat, string Name)[] Gained = { (StatId.MaxHealth, "health"), (StatId.AttackDamage, "attack"), (StatId.AbilityPower, "power"), (StatId.Armor, "armor"), (StatId.Resist, "resist") };

        /// <summary>How much stronger it has become by its levels: "Level 7: +92 health, +3.2 attack, +4 armor".</summary>
        public static string Gain(ClaimantDefinition claimant, int from, int to)
        {
            if (claimant == null) throw new ArgumentNullException(nameof(claimant));
            var text = new StringBuilder("Level ").Append(to);
            char before = ':';
            foreach ((StatId stat, string name) in Gained)
            {
                int at = Array.IndexOf(claimant.Stats, stat);
                float more = at < 0 ? 0f : claimant.PerLevel[at] * (to - from);
                if (!(more > 0f)) continue;
                text.Append(before).Append(" +").Append(N(more, "0.#")).Append(' ').Append(name);
                before = ',';
            }
            return text.ToString();
        }

        private static string N(float value, string format) => HudText.Number(value, format);

        /// <summary>What a Claimant is good at and its trait, if it has one.</summary>
        public static string Nature(ClaimantDefinition claimant)
        {
            if (claimant == null) throw new ArgumentNullException(nameof(claimant));
            string trait = Trait(claimant);
            string strong = "Strengths: " + string.Join(", ", claimant.Strengths);
            return trait.Length == 0 ? strong : strong + "\n\n" + trait;
        }

        /// <summary>What it can by nature: a name, a colon, and what that does; "" for none. <see cref="TraitText"/> takes it apart.</summary>
        internal static string Trait(ClaimantDefinition c)
        {
            if (c.SentenceRatio > 0f)
                return $"Sentence: {Percent(c.SentenceRatio)} of the health you take from an enemy is its Sentence. " +
                       $"It fades once you have not hurt that enemy for {N(SentenceSystem.FadeDelaySeconds, "0.#")} s.";
            if (c.TetherLimit > 0)
                return $"Threads: each attack ties a thread to its target, up to {c.TetherLimit}. They hold for {N(c.TetherSeconds, "0.#")} s.";
            if (c.PealRatio > 0f)
                return $"The bell: {Percent(c.PealRatio)} of every enemy blow is stored in your bell, up to {Percent(c.PealCap)} of your max health. " +
                       $"It dies away {N(PealSystem.FadeDelaySeconds, "0.#")} s after the last blow.";
            if (c.LongShot.Max > 0f)
                return $"Long shot: attacks hit {Percent(c.LongShot.PerMetre)} harder for each metre beyond {N(c.LongShot.From, "0.#")}, up to {Percent(c.LongShot.Max)}.";
            if (c.Leech > 0f)
                return $"Blood for blood: {Percent(c.Leech)} of the health you take from enemies becomes yours. Your abilities cost health, not mana.";
            if (c.Hide.Most > 0f)
                return $"Thick hide: every physical blow that lands on you loses {N(c.Hide.Flat, "0.#")} damage, and {N(c.Hide.PerLevel, "0.#")} more for each level, but never more than {Percent(c.Hide.Most)} of itself.";
            if (c.Plates > 0)
                return $"Fired clay: you wear {c.Plates} plates. Each swallows whole what one enemy's ability does to you, and breaks. A new one is fired every {N(c.PlateSeconds, "0.#")} s.";
            if (c.Edge.Bonus > 0f)
                return $"The edge: sharp, your attacks deal {Percent(c.Edge.Bonus)} more. Every blow takes an equal part of that, until after {c.Edge.Blows} there is none. " +
                       $"{N(c.Edge.AfterTicks / (float)Sim.SimInfo.TicksPerSecond, "0.#")} s after your last attack it grinds itself sharp again in {N(c.Edge.GrindTicks / (float)Sim.SimInfo.TicksPerSecond, "0.#")} s.";
            if (c.Heat.Most > 0)
                return $"Hot iron: each of your attacks makes your iron hotter by 1. At {c.Heat.Most} it is white hot, and the next ability that says so does more and quenches it. " +
                       $"{N(c.Heat.AfterTicks / (float)Sim.SimInfo.TicksPerSecond, "0.#")} s after it was last heated it cools by 1 a second.";
            if (c.Burial != null)
                return $"The parish dead: where somebody dies within {N(c.Burial.Within, "0.#")} m of you a grave lies open, at most every {N(c.Burial.EveryTicks / (float)Sim.SimInfo.TicksPerSecond, "0.#")} s. " +
                       $"The first enemy Claimant to set foot in one falls in: {Short(c.Burial.Fall)}. All of it grows at levels 6, 11 and 16.";
            if (c.Talons != null)
                return $"Talons: while your hawk sits on somebody, each of your attacks on them brings its talons too: {Short(c.Talons)}. It grows at levels 6, 11 and 16.";
            if (c.CaskShare > 0f)
                return $"The cask: {Percent(c.CaskShare)} of every enemy blow does not hurt you at once but runs into your cask, and drips out of your health over {N(c.CaskSeconds, "0.#")} s.";
            if (c.SpringShare > 0f)
                return $"Bright nails: each of your attacks springs on from its target to the nearest other enemy within {N(c.SpringReach, "0.#")} m, with {Percent(c.SpringShare)} of the damage.";
            if (c.Bread != null)
                return $"Fresh bread: a hurt friend, or you, who steps on a loaf of yours eats it: {Short(c.Bread).Replace("the ally", "it", StringComparison.OrdinalIgnoreCase)}. It grows at levels 6, 11 and 16.";
            if (c.Pelts != null)
                return "The last skin: the skin of the last beast you killed hangs over your shoulder, and you can put it on. " +
                       string.Join(" ", new[] { Pelt.Wolf, Pelt.Stone, Pelt.Raven, Pelt.Boar }.Select(p => $"{PeltName(p)}: {Short(c.Pelts[p])}.")) +
                       $" Before the first you have only homespun: {Short(c.Pelts[Pelt.Homespun])}.";
            if (c.Usury.IsAny)
                return $"On loan: whomever you attack owes you {Percent(c.Usury.Share)} of the damage besides, {N(c.Usury.Most, "0")} at most and {N(c.Usury.PerLevel, "0")} more a level. " +
                       $"It grows by {Percent(c.Usury.Interest)} a second, whoever hurts you works it off, and {N(c.Usury.LapseTicks / (float)Sim.SimInfo.TicksPerSecond, "0.#")} s after the last loan it is written off.";
            if (c.Roll.IsAny)
                return $"On a roll: each metre you run straight on, up to {N(c.Roll.Most, "0")}, makes you {Percent(c.Roll.Speed)} faster and your next attack {Percent(c.Roll.PerMetre)} harder. " +
                       $"A sharp turn loses it, and so does standing still for {N(Sim.Units.RollState.StandsTicks / (float)Sim.SimInfo.TicksPerSecond, "0.#")} s or being thrown.";
            if (c.Post.IsAny)
                return $"The watch: every {N(c.Post.EveryTicks / (float)Sim.SimInfo.TicksPerSecond, "0.#")} s you hold your ground, enemies hurt you {Percent(c.Post.Each)} less, up to {Percent(c.Post.Most * c.Post.Each)}. " +
                       $"More than {N(c.Post.Within, "0.#")} m from where you took post it begins anew.";
            if (c.RoundTicks > 0)
                return $"The round: an attack on somebody else than the last one brings your first three abilities {N(c.RoundTicks / (float)Sim.SimInfo.TicksPerSecond, "0.#")} s nearer. " +
                       $"After {N(Sim.Units.RoundState.ForgetsTicks / (float)Sim.SimInfo.TicksPerSecond, "0.#")} s without an attack anybody will do.";
            if (c.Tide.IsAny)
                return $"The tide: it turns every {N(c.Tide.Ticks / (float)Sim.SimInfo.TicksPerSecond, "0.#")} s. At the flood your attacks reach {N(c.Tide.Range, "0.##")} m further, at the ebb you attack {Percent(c.Tide.Speed)} faster, and {Percent(c.Tide.PerLevel)} more for each level.";
            if (c.Measure is Sim.Units.Measure measure)
                return $"The beat: it falls every {Seconds(measure.Ticks)} s, for you and for everybody. An ability of yours begun within {Seconds(measure.Within)} s of it is in step: {Short(measure.Step)}, and your first three are ready {Percent(measure.Sooner)} sooner. " +
                       $"The {Ordinal(measure.Row)} in step in a row is a flourish instead: {Short(measure.Flourish)}. Both grow at levels 6, 11 and 16.";
            if (c.Loading is Sim.Units.Loading loading)
                return $"Four in the tubes: after {loading.Shots} shots you load for {Seconds(loading.Ticks)} s and cannot attack. The last one bursts: {Short(loading.Last)}. That grows at levels 6, 11 and 16. " +
                       $"After {Seconds(loading.IdleTicks)} s without a shot you fill up what is missing.";
            if (c.Echo.IsAny)
                return $"Says it after you: while your magpie sits somewhere it does each of your abilities again from there, {Seconds(c.Echo.DelayTicks)} s later and with {Percent(c.Echo.Share)} of the damage. " +
                       $"Further than {N(c.Echo.Leash, "0.#")} m from you it comes back. Chased off, it says nothing for {Seconds(c.Echo.ScaredTicks)} s.";
            if (c.Burden.IsAny)
                return $"The scapegoat: what you take off a friend lies on you for {Percent(c.Burden.Share)} of the time it had left. You bear it for {Seconds(c.Burden.KeepsTicks)} s to butt it into an enemy, who has it for {Seconds(c.Burden.LeastTicks)} s at least.";
            if (c.Gang.IsAny && c.Bodies != null)
                return $"Three in a coat: {c.Bodies.First} and {string.Join(" and ", c.Bodies.Others.Select(o => o.Name))} each go where you send them and strike by themselves with {Percent(c.Bodies.Share)} of your attack damage, " +
                       $"{Percent(c.Gang.Each)} harder for each of the others that is at the same enemy from another side. They never part by more than {N(c.Bodies.Reach, "0.#")} m. They have one health: what strikes two of them strikes you twice.";
            if (c.Snares != null)
                return $"Wire: who treads in a snare of yours is caught: {Short(c.Snares.Caught)}. It grows at levels 6, 11 and 16. Your attacks deal {Percent(c.Snares.Held)} more to whoever cannot move.";
            if (c.Backs > 0f)
                return $"From behind: your attacks deal {Percent(c.Backs)} more to whoever has their back to you.";
            if (c.Blows != null) return Blows(c.Blows);
            if (c.Bodies?.Likeness is Sim.Claimants.LikenessRule likeness)
                return $"Likenesses: to your enemies each looks like you in everything. One deals {Percent(likeness.Blows)} of your damage and takes {N(likeness.Hurts, "0.#")} times as much, and does whatever you do; " +
                       $"you can send it another way. It is gone when it breaks, when its time is up, when you fall, or more than {N(c.Bodies.Reach, "0.#")} m from you. Slows, burns and marks show on you alone.";
            if (c.Bodies != null)
                return $"{(c.Bodies.Others.Length == 1 ? "Two" : "Three")} bodies: {c.Bodies.First} and {string.Join(" and ", c.Bodies.Others.Select(o => o.Name))} each go where you send them, strike by themselves with {Percent(c.Bodies.Share)} of your attack damage. " +
                       $"They never part by more than {N(c.Bodies.Reach, "0.#")} m. " +
                       (c.Bodies.Apart ? $"Each has a health of its own, {c.Bodies.First} {Percent(c.Bodies.Health)} of yours and {string.Join(" and ", c.Bodies.Others.Select(o => $"{o.Name} {Percent(o.Health)}"))}; if one falls, you fall. What you heal or shield yourself with goes to each."
                           : "They have one health: what strikes both strikes you twice.");
            if (c.HasPairs)
                return "Two in one: each of your first three abilities takes two presses. The same key twice makes that key's own; two different keys, in either order, make a third. " +
                       "What two make together is as good as the two of them: its rank lies halfway between theirs, rounded down.";
            return "";
        }

        private static string Seconds(long ticks) => N(ticks / (float)Sim.SimInfo.TicksPerSecond, "0.#");

        private static string PeltName(Pelt pelt) => pelt switch
        {
            Pelt.Wolf => "A wolf's or a hound's",
            Pelt.Stone => "A golem's",
            Pelt.Raven => "A raven's",
            Pelt.Boar => "A boar's or a hart's",
            _ => "Homespun",
        };

        /// <summary>What each blow of a rota does, at its first rank.</summary>
        private static string Blows(Sim.Combat.BlowRota rota)
        {
            string text = rota.SameTarget ? $"The {Ordinal(rota.Blows.Length)} blow: every {Ordinal(rota.Blows.Length)} blow on the same enemy is heavy" : $"Arrowheads: your attacks carry {rota.Blows.Length} heads in turn";
            for (int i = 0; i < rota.Blows.Length; i++)
                if (rota.Blows[i] is Sim.Abilities.AbilityDefinition blow)
                    text += (rota.SameTarget ? ": " : i == 0 ? ": " : "; ") + Short(blow);
            return text + (rota.SameTarget ? $". The count is lost with another enemy, or after {N(rota.Ticks / (float)Sim.SimInfo.TicksPerSecond, "0.#")} s." : ".");
        }

        /// <summary>What an ability nobody casts does at its first rank, of someone named already.</summary>
        private static string Short(Sim.Abilities.AbilityDefinition ability) => AbilityText.Does(ability, 1).Replace("The target", "it").TrimEnd('.');

        private static string Ordinal(int n) => n == 2 ? "second" : n == 3 ? "third" : n + "th";

        private static string Percent(float share) => N(share * 100f, "0.#") + "%";
    }
}
