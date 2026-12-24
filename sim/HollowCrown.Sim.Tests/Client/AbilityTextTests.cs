using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using HollowCrown.Client;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>What the panel says an ability does, held against what the sim does with it.</summary>
public class AbilityTextTests
{
    private static GameContent Content => MatchFactoryTests.Content();

    private static float Stats(StatId stat) => stat switch
    {
        StatId.AttackDamage => 80f,
        StatId.AbilityPower => 40f,
        StatId.MaxHealth => 1000f,
        StatId.Armor => 50f,
        StatId.Resist => -25f,
        StatId.AttackSpeed => 0.75f,
        StatId.AbilityHaste => 25f,
        StatId.HealthRegen => 1.85f,
        StatId.ArmorPierce or StatId.ResistPierce => 0f,
        _ => 3f,
    };

    private static AbilityDefinition Ability(string id) =>
        Enumerable.Range(0, Content.Claimants.Count).SelectMany(c => Content.Claimants[c].Abilities).Single(a => a.Id == id);

    private static string Words(string id, int rank) => AbilityText.Of(Ability(id), rank, Stats).Split("\n\n")[1];

    [Test]
    public void What_is_carried_says_how_many_are_left_and_what_it_does_once_set_down()
    {
        Assert.That(AbilityText.Of(Content.Devices[0].Ability, 2, Stats), Is.EqualTo(
            "2 left\nCosts nothing, again after 0.8 s, reaches 4 m\n\n" +
            "You set down a candle, and your side sees everything within 7.5 m of it. Its light shows enemy traps. " +
            "It stands for 150 s or until struck 3 times. Of more than 3 the oldest goes."));
        Assert.That(AbilityText.Of(Content.Devices[1].Ability, 0, Stats), Is.EqualTo(
            "None left: sold at the shop\nCosts nothing, again after 0.8 s, reaches 4 m\n\n" +
            "You set down a trap. The first enemy Claimant who comes within 0.8 m springs it: it takes 50 physical damage and cannot walk for 1 s. " +
            "Your side sees everything within 3 m of it for 3 s, in bushes and behind walls too. Enemies see it only from 3.5 m or in a light of theirs. " +
            "It stands for 120 s or until struck 2 times. Of more than 3 the oldest goes."));
    }

    [Test]
    public void A_text_says_what_it_takes_what_it_does_and_what_the_next_rank_brings()
    {
        Assert.That(AbilityText.Of(Ability("brakka.chisel_strike"), 2, Stats), Is.EqualTo(
            "Rank 2 of 5\nCosts 40, again after 6 s, reaches 2 m\n\n" +
            "The target takes 169 (105 + 80% attack damage) physical damage and is slowed by 30% for 1.5 s.\n\n" +
            "Next rank: damage 169 to 204, cooldown 6 to 5.6 s"));
        string unlearned = AbilityText.Of(Ability("brakka.chisel_strike"), 0, Stats);
        Assert.That(unlearned, Does.StartWith("Not learned yet\nCosts 40, again after 6.4 s").And.Contain("takes 134 (70 + 80%"), "what its first rank would do");
        Assert.That(unlearned, Does.Not.Contain("Next rank"));
        Assert.That(AbilityText.Of(Ability("brakka.chisel_strike"), 5, Stats), Does.Not.Contain("Next rank"), "none after the last");
        Assert.That(AbilityText.Of(Ability("vesper.wick_bolt"), 1), Is.EqualTo(
            "Rank 1 of 5\nCosts 45, again after 6 s, reaches 9 m\n\nThe first enemy it hits takes 70 (70 + 65% ability power) magic damage.\n\n" +
            "Next rank: damage 70 to 105, cooldown 6 to 5.5 s, cost 45 to 50"), "without stats, its own amounts");
    }

    // One of each kind of effect, circle, target and side, reckoned by hand.
    [TestCase("brakka.mortar_skin", 2, "You gain a shield of 180 (120 + 6% max health) and have +20 armor for 3 s.")]
    [TestCase("brakka.collapse", 1, "Enemies within 3.5 m of the spot take 199 (150 + 60% ability power + 50% armor) magic damage and are thrown into the air for 1 s. A wall 6 m long stands across the way for 4 s.")]
    [TestCase("grael.oath_of_advance", 1, "You swear to stay within 6 m of the target for 4 s. Kept, or if it dies: you have +20% attack damage and +20% move speed for 4 s. Broken: you are stunned for 1.5 s.")]
    [TestCase("grael.oath_of_guard", 1, "You swear to stay within 5 m of the ally for 4 s. Kept: you and allies within 5 m gain a shield of 150 (100 + 5% max health) for 4 s. Broken, or if it dies: you are stunned for 1.5 s.")]
    [TestCase("kesh.smoke_step", 1, "You dash up to 4 m. You have +20% move speed for 2 s.")]
    [TestCase("kesh.turncloak", 1, "You hide in an allied Levy for up to 6 s, and no enemy sees or hurts you. When you come out, enemies within 2.5 m take 128 (80 + 60% attack damage) physical damage and are slowed by 40% for 1.5 s. If the Levy dies first, you are stunned for 1.25 s.")]
    [TestCase("mordaunt.shackle", 1, "The first enemy it hits takes 80 (60 + 50% ability power) magic damage and cannot walk for 1 s.")]
    [TestCase("mordaunt.execution", 1, "If your Sentence on the target is above its health, it dies at once. Otherwise the target takes 214 (150 + 80% attack damage) physical damage.")]
    [TestCase("quill.glyph_of_fire", 1, "A glyph of 2.2 m lasts for 3 s: enemies in it take 24 (16 + 20% ability power) magic damage a second. Written over your other glyph, both are gone and enemies within 3 m of the middle take 110 (90 + 50% ability power) magic damage and are stunned for 0.75 s.")]
    [TestCase("quill.glyph_of_binding", 1, "A glyph of 2.2 m lasts for 3 s: enemies in it are slowed by 35%. Written over your other glyph, both are gone and enemies within 3 m of the middle take 110 (90 + 50% ability power) magic damage and are stunned for 0.75 s.")]
    [TestCase("vesper.lantern", 1, "Your side sees everything within 7 m of the spot for 6 s, in bushes and behind walls too. Enemy candles and traps within 7 m of the spot are gone at once. Enemies within 7 m of the spot are slowed by 20% for 1.25 s.")]
    [TestCase("vesper.snuff", 1, "A circle of 3.5 m lasts for 4 s: enemies in it see 70% less far and take 26 (20 + 16% ability power) magic damage a second.")]
    [TestCase("vesper.lights_out", 1, "A circle of 8 m around you lasts for 4 s: enemies in it see 90% less far and are slowed by 20%. Enemies within 8 m take 186 (160 + 65% ability power) magic damage.")]
    [TestCase("ilse.piercing_arrow", 1, "The first 3 enemies it hits take 128 (60 + 85% attack damage) physical damage.")]
    [TestCase("ilse.slip_the_line", 1, "With 3 threads on the target you leap 5 m away from it, and the threads are spent. With fewer, the target is slowed by 20% for 1 s.")]
    [TestCase("ilse.reel_in", 1, "With 3 threads on the target it is hauled 5 m toward you, and the threads are spent. With fewer, the target takes 72 (40 + 40% attack damage) physical damage.")]
    [TestCase("ilse.grand_hunt", 1, "You have +30% attack speed and +1.5 m attack range for 6 s.")]
    [TestCase("rook.bolt", 1, "The first enemy it hits takes 170 (70 + 125% attack damage) physical damage and is pushed 1.5 m away.")]
    [TestCase("rook.recoil", 1, "You dash 4 m.")]
    [TestCase("rook.deploy", 1, "Sets your ballista up in 0.5 s: +5 m attack range and +25% attack damage, but you cannot walk. Cast again to pack it up in 1.25 s.")]
    [TestCase("sorrel.seed", 1, "After 2 s, allies within 2.5 m of the spot are healed for 74 (60 + 35% ability power). An enemy who steps on it before then destroys it.")]
    [TestCase("sorrel.dead_queens_garden", 1, "A circle of 6 m around you lasts for 4 s: allies in it are healed for 68 (60 + 20% ability power) a second.")]
    [TestCase("wren.vow", 1, "Binds the ally to the nearest allied Claimant within 6 m, you included, for 4 s: each takes 50% of the damage dealt to the other. It breaks if they are over 8 m apart. If it holds, both are healed for 115 (95 + 50% ability power).")]
    [TestCase("wren.last_rites", 1, "You and allies within 8 m are healed for 182 (150 + 80% ability power) and gain a shield of 112 (100 + 30% ability power) for 3 s.")]
    [TestCase("tobias.toll", 1, "Enemies within 3.5 m take 50 (35 + 30% armor) magic damage and take 65% of what your bell has stored as magic damage. If the bell was full, enemies within 3.5 m are stunned for 1 s.")]
    [TestCase("tobias.last_bell", 1, "3 times 1 s apart, enemies within 5 m take 97 (70 + 30% ability power + 1.5% max health) magic damage and are thrown into the air for 0.4 s.")]
    [TestCase("linnet.stiletto", 1, "If the enemy does not see you, or has for less than 1.5 s, the target takes 173 (85 + 110% attack damage) physical damage and cannot use abilities for 0.75 s. Otherwise the target takes 114 (50 + 80% attack damage) physical damage.")]
    [TestCase("linnet.word_in_the_dark", 1, "You dash up to 5 m to the target. If the enemy does not see you, or has for less than 1.5 s, the target takes 372 (260 + 140% attack damage) physical damage. Otherwise the target takes 250 (170 + 100% attack damage) physical damage.")]
    [TestCase("ysolt.foretell", 1, "You foretell that the target loses 15% of its max health within 4 s. Come true: the target takes 120 (90 + 75% ability power) magic damage and is stunned for 1 s. If not: the target is slowed by 25% for 1 s.")]
    [TestCase("ysolt.conjunction", 1, "After 0.4 s, 3 times 0.6 s apart, enemies within 3.5 m of the spot take 160 (140 + 50% ability power) magic damage.")]
    [TestCase("gawen.arrow_storm", 1, "After 0.6 s, a circle of 4 m lasts for 2.9 s: enemies in it take 120 (80 + 50% attack damage) physical damage a second and are slowed by 25%.")]
    [TestCase("blaise.standard", 1, "A circle of 4 m lasts for 6 s: allies in it have +8% attack damage and +8 armor. It works only while no more enemy Claimants than your own stand in it, and falls to enemies alone in it.")]
    [TestCase("blaise.to_me", 1, "You and allies within 6 m gain a shield of 64 (50 + 35% ability power) and have +15% move speed for 2.5 s.")]
    public void Every_kind_of_effect_has_its_words(string id, int rank, string text) => Assert.That(Words(id, rank), Is.EqualTo(text));

    /// <summary>What no ability of today has: poison, a weakening, a line, a circle of exactly three beats, the same change twice.</summary>
    [Test]
    public void Words_for_what_comes_later()
    {
        const string json = @"{ ""schema"": 1, ""abilities"": [ { ""id"": ""test.later"", ""targeting"": { ""type"": ""Point"", ""range"": 8 }, ""cooldown"": 5, ""maxRank"": 2, ""effects"": [
            { ""type"": ""SpawnArea"", ""radius"": 2, ""duration"": 3, ""interval"": 1, ""onPulse"": [ { ""type"": ""Damage"", ""damageType"": ""True"", ""amount"": [10, 20] } ] },
            { ""type"": ""Damage"", ""damageType"": ""True"", ""amount"": [10, 20], ""area"": { ""shape"": ""Line"", ""length"": 6, ""width"": 1 } },
            { ""type"": ""ApplyStatus"", ""status"": ""DamageOverTime"", ""damageType"": ""Magic"", ""magnitude"": 4.5, ""interval"": 0.5, ""duration"": 2, ""area"": { ""shape"": ""Line"", ""length"": 6, ""width"": 1 } },
            { ""type"": ""ModifyStat"", ""stat"": ""armor"", ""kind"": ""Flat"", ""value"": -20, ""duration"": 2, ""affects"": ""Enemies"", ""area"": { ""shape"": ""Circle"", ""radius"": 4 } } ] } ] }";
        var effects = new EffectRegistry();
        StandardEffects.Register(effects);
        AbilityDefinition ability = AbilityLibrary.Load(json, effects).Get("test.later");
        Assert.That(AbilityText.Of(ability, 1, Stats), Does.EndWith("s, reaches 8 m\n\n" +
            "3 times 1 s apart, enemies within 2 m of the spot take 10 true damage. " +
            "Enemies on a line of 6 m take 10 true damage and take 4.5 magic damage every 0.5 s for 2 s. " +
            "Enemies within 4 m of the spot have -20 armor for 2 s.\n\nNext rank: damage 10 to 20"));
    }

    [Test]
    public void The_next_rank_names_each_change_once()
    {
        Assert.That(Next("blaise.kings_silence", 1), Is.EqualTo("damage 138 to 218, lasts 1.5 to 1.75 s, shield 116 to 176, cooldown 92 to 80 s"));
        Assert.That(Next("tobias.toll", 1), Is.EqualTo("damage 50 to 70, bell 65 to 75%, cooldown 9.6 to 8.8 s"));
        Assert.That(Next("rook.deploy", 1), Is.EqualTo("attack damage 25 to 35%"));
        Assert.That(Next("march", 1), Is.EqualTo("move speed 20 to 25%, attack speed 20 to 25%, cooldown 12.8 to 12 s"));

        static string Next(string id, int rank) =>
            AbilityText.Of(Ability(id == "march" ? "mordaunt.march_to_the_block" : id), rank, Stats).Split("\n\nNext rank: ")[1];
    }

    [Test]
    public void Every_ability_at_every_rank_has_a_text_in_whole_sentences()
    {
        int texts = 0;
        for (int c = 0; c < Content.Claimants.Count; c++)
            foreach (AbilityDefinition a in Content.Claimants[c].Abilities)
                for (int rank = 0; rank <= a.MaxRank; rank++)
                {
                    string[] parts = AbilityText.Of(a, rank, Stats).Split("\n\n");
                    Assert.That(parts.Length, Is.EqualTo(rank == 0 || rank == a.MaxRank ? 2 : 3), $"{a.Id} {rank}");
                    Assert.That(parts[1], Does.Match(@"^[A-Z0-9][^\n]*[a-z0-9%)]\.$"), a.Id);
                    Assert.That(parts[1], Does.Not.Match(@"\. [a-z]|  |\.\.|NaN|∞|-"), a.Id);
                    texts++;
                }
        Assert.That(texts, Is.GreaterThan(300));
    }

    /// <summary>Each ability that simply hurts, cast in a match at an enemy without armor or resist: it loses what the text says.</summary>
    [Test]
    public void The_damage_it_says_is_the_damage_done()
    {
        var wrong = new List<string>();
        int tried = 0;
        for (int c = 0; c < Content.Claimants.Count; c++)
            for (int slot = 0; slot < 4; slot++)
                for (int rank = 1; rank <= 2; rank++)
                {
                    ClaimantDefinition who = Content.Claimants[c];
                    AbilityDefinition ability = who.Abilities[slot];
                    MatchSession session = MatchFactory.Create(Content, new MatchConfig { Team1 = new[] { who.Id }, Team2 = new[] { "claimant.brakka" } });
                    Unit me = session.Team1[0], foe = session.Team2[0];
                    me.Stats.SetBase(StatId.AbilityPower, 73f);
                    foe.Stats.SetBase(StatId.MaxHealth, 50_000f);
                    foreach (StatId none in new[] { StatId.Armor, StatId.Resist, StatId.HealthRegen }) foe.Stats.SetBase(none, 0f);
                    foe.RestoreFullHealth();
                    me.Stats.SetBase(StatId.MaxResource, 1000f);
                    me.RestoreFullHealth();
                    for (int r = 0; r < rank; r++) me.Abilities.Learn(slot);
                    string text = AbilityText.Of(ability, rank, me.Stats.Get).Split("\n\n")[1];
                    System.Text.RegularExpressions.Match hurts = Regex.Match(text, @"takes? (\d+(?:\.\d)?) ");
                    if (!hurts.Success || Regex.IsMatch(text, "a second|times|If |if |With|glyph")) continue;
                    me.Position = new Vec2(108f, 64f);
                    foe.Position = new Vec2(109.6f, 64f);
                    session.Match.Step();
                    session.World.Commands.Enqueue(Command.Cast(me.Id, slot, foe.Position, ability.Targeting.Type == TargetingType.Unit ? foe.Id : UnitId.None));
                    for (int t = 0; t < 60; t++) session.Match.Step();
                    float said = float.Parse(hurts.Groups[1].Value, CultureInfo.InvariantCulture), lost = foe.Stats.Get(StatId.MaxHealth) - foe.Health;
                    if (Math.Abs(said - lost) > 0.51f) wrong.Add($"{ability.Id} {rank}: says {said}, did {lost}");
                    tried++;
                }
        Assert.That(wrong, Is.Empty);
        Assert.That(tried, Is.GreaterThanOrEqualTo(48), "or this proves nothing");
    }

    [Test]
    public void The_stats_say_what_they_do()
    {
        Assert.That(StatsText.Values(0, Stats), Is.EqualTo("80\n40\n50\n-25\n25"));
        Assert.That(StatsText.Values(1, Stats), Is.EqualTo("0.75\n3.0\n3.0\n1.85\n3.0"));
        for (int column = 0; column < 2; column++)
            Assert.That(StatsText.Names[column].Split('\n').Length, Is.EqualTo(StatsText.Values(column, Stats).Split('\n').Length), "a name to every value");
        Assert.That(StatsText.Meaning(Stats), Is.EqualTo(
            "Attack and speed: 80 physical damage, 0.75 times a second: 60 a second\nPower: 40, what abilities add a share of\n" +
            "Armor: 33% less physical damage\nResist: 20% more magic damage\nHaste: abilities are ready 20% sooner\nMonsters: 3% more damage, 3% of it back as health"));
        Assert.That(StatsText.Meaning(_ => -5f), Does.EndWith("ready 0% sooner"));
        Assert.That(StatsText.Meaning(s => s == StatId.ArmorPierce ? 30f : s == StatId.ResistPierce ? 95f : 0f),
            Does.EndWith("sooner\nPiercing: ignores 30% of their armor\nPiercing: ignores 60% of their resist"), "no more than the most there is");
    }

    [TestCase("claimant.brakka", "Strengths: Tank, Control")]
    [TestCase("claimant.mordaunt", "Strengths: Fighter, Control\n\nSentence: 100% of the health you take from an enemy is its Sentence. It fades once you have not hurt that enemy for 4 s.")]
    [TestCase("claimant.ilse", "Strengths: Marksman, Control\n\nThreads: each attack ties a thread to its target, up to 3. They hold for 4 s.")]
    [TestCase("claimant.tobias", "Strengths: Tank, Protector\n\nThe bell: 30% of every enemy blow is stored in it, up to 20% of your max health. It dies away 5 s after the last blow.")]
    [TestCase("claimant.gawen", "Strengths: Marksman\n\nLong shot: attacks hit 6% harder for each metre beyond 3, up to 24%.")]
    public void What_a_Claimant_can_by_nature(string id, string text) => Assert.That(StatsText.Nature(Content.Claimants.Get(id)), Is.EqualTo(text));
}
