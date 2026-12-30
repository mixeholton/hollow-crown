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
        StatId.ArmorPierce or StatId.ResistPierce or StatId.AttackSteal or StatId.AbilitySteal => 0f,
        _ => 3f,
    };

    private static AbilityDefinition Ability(string id) =>
        Enumerable.Range(0, Content.Claimants.Count).SelectMany(c => Content.Claimants[c].Abilities.Concat(Content.Claimants[c].Pairs)).Single(a => a.Id == id);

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
            "The target takes 181 (117 + 80% attack damage) physical damage and is slowed by 30% for 1.5 s.\n\n" +
            "Next rank: damage 181 to 220, cooldown 6 to 5.6 s"));
        string unlearned = AbilityText.Of(Ability("brakka.chisel_strike"), 0, Stats);
        Assert.That(unlearned, Does.StartWith("Not learned yet\nCosts 40, again after 6.4 s").And.Contain("takes 142 (78 + 80%"), "what its first rank would do");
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
    [TestCase("quill.glyph_of_fire", 1, "A glyph of 2.2 m lasts for 3 s: enemies in it take 23 (16 + 17% ability power) magic damage a second. Written over your other glyph, both are gone and enemies within 3 m of the middle take 96 (78 + 45% ability power) magic damage and are stunned for 0.75 s.")]
    [TestCase("quill.glyph_of_binding", 1, "A glyph of 2.2 m lasts for 3 s: enemies in it are slowed by 35%. Written over your other glyph, both are gone and enemies within 3 m of the middle take 96 (78 + 45% ability power) magic damage and are stunned for 0.75 s.")]
    [TestCase("vesper.lantern", 1, "Your side sees everything within 7 m of the spot for 6 s, in bushes and behind walls too. Enemy candles and traps within 7 m of the spot are gone at once. Enemies within 7 m of the spot are slowed by 20% for 1.25 s.")]
    [TestCase("vesper.snuff", 1, "A circle of 3.5 m lasts for 4 s: enemies in it see 70% less far and take 26 (20 + 16% ability power) magic damage a second.")]
    [TestCase("vesper.lights_out", 1, "A circle of 8 m around you lasts for 4 s: enemies in it see 90% less far and are slowed by 20%. Enemies within 8 m take 186 (160 + 65% ability power) magic damage.")]
    [TestCase("ilse.piercing_arrow", 1, "The first 3 enemies it hits take 134 (66 + 85% attack damage) physical damage.")]
    [TestCase("ilse.slip_the_line", 1, "With 3 threads on the target you leap 5 m away from it, and the threads are spent. With fewer, the target is slowed by 20% for 1 s.")]
    [TestCase("ilse.reel_in", 1, "With 3 threads on the target it is hauled 5 m toward you, and the threads are spent. With fewer, the target takes 72 (40 + 40% attack damage) physical damage.")]
    [TestCase("ilse.grand_hunt", 1, "You have +30% attack speed and +1.5 m attack range for 6 s.")]
    [TestCase("rook.bolt", 1, "The first enemy it hits takes 170 (70 + 125% attack damage) physical damage and is pushed 1.5 m away.")]
    [TestCase("rook.recoil", 1, "You dash 4 m.")]
    [TestCase("rook.deploy", 1, "Sets your ballista up in 0.5 s: +3 m attack range and +25% attack damage, but you cannot walk. Cast again to pack it up in 1.25 s.")]
    [TestCase("sorrel.seed", 1, "After 2 s, allies within 2.5 m of the spot are healed for 74 (60 + 35% ability power). An enemy who steps on it before then destroys it.")]
    [TestCase("sorrel.dead_queens_garden", 1, "A circle of 6 m around you lasts for 4 s: allies in it are healed for 68 (60 + 20% ability power) a second.")]
    [TestCase("wren.vow", 1, "Binds the ally to the nearest allied Claimant within 6 m, or to you, for 4 s: each takes 50% of the damage dealt to the other. It breaks if they are over 8 m apart. If it holds, both are healed for 115 (95 + 50% ability power).")]
    [TestCase("wren.last_rites", 1, "You and allies within 8 m are healed for 182 (150 + 80% ability power) and gain a shield of 112 (100 + 30% ability power) for 3 s.")]
    [TestCase("tobias.toll", 1, "Enemies within 3.5 m take 50 (35 + 30% armor) magic damage and take 65% of what your bell has stored as magic damage. If the bell was full, enemies within 3.5 m are stunned for 1 s.")]
    [TestCase("tobias.last_bell", 1, "3 times 1 s apart, enemies within 5 m take 97 (70 + 30% ability power + 1.5% max health) magic damage and are thrown into the air for 0.4 s.")]
    [TestCase("linnet.stiletto", 1, "If the enemy does not see you, or has for less than 1.5 s, the target takes 173 (85 + 110% attack damage) physical damage and cannot use abilities for 0.75 s. Otherwise the target takes 114 (50 + 80% attack damage) physical damage.")]
    [TestCase("linnet.word_in_the_dark", 1, "You dash up to 5 m to the target. If the enemy does not see you, or has for less than 1.5 s, the target takes 372 (260 + 140% attack damage) physical damage. Otherwise the target takes 250 (170 + 100% attack damage) physical damage.")]
    [TestCase("ysolt.foretell", 1, "You foretell that the target loses 15% of its max health within 4 s. Come true: the target takes 106 (80 + 65% ability power) magic damage and is stunned for 1 s. If not: the target is slowed by 25% for 1 s.")]
    [TestCase("ysolt.conjunction", 1, "After 0.4 s, 3 times 0.6 s apart, enemies within 3.5 m of the spot take 122 (105 + 42% ability power) magic damage.")]
    [TestCase("gawen.arrow_storm", 1, "After 0.6 s, a circle of 4 m lasts for 2.9 s: enemies in it take 120 (80 + 50% attack damage) physical damage a second and are slowed by 25%.")]
    [TestCase("blaise.standard", 1, "A circle of 4 m lasts for 6 s: allies in it have +8% attack damage and +8 armor. It works only while no more enemy Claimants than your own stand in it, and falls to enemies alone in it.")]
    [TestCase("blaise.to_me", 1, "You and allies within 6 m gain a shield of 64 (50 + 35% ability power) and have +15% move speed for 2.5 s.")]
    [TestCase("wat.the_mill_turns", 1, "3 times 0.8 s apart, enemies within 5 m take 80 (60 + 2% max health) physical damage and are drawn 1.6 m in.")]
    [TestCase("corvin.soot", 1, "Darkness lies 3 m around you for 3 s: nobody outside sees into it, and enemies in it are slowed by 25%.")]
    [TestCase("corvin.up_the_flue", 1, "Darkness lies 2 m around you for 1.5 s: nobody outside sees into it. You dash 4.5 m. You have +15% move speed for 2 s.")]
    [TestCase("lambert.pendulum", 1, "Enemies it hits take 70 (50 + 50% ability power) magic damage. Then it swings back to where you stand and may hit each of them once more.")]
    [TestCase("lambert.mark_the_hour", 1, "Marks where the target stands. 2.5 s later it is thrown back there, 5 m at most, and it takes 95 (75 + 50% ability power) magic damage.")]
    [TestCase("piers.fan_of_five", 1, "5 fly side by side, and of each the first enemy it hits takes 49 (25 + 30% attack damage) physical damage.")]
    [TestCase("piers.three_on_a_string", 1, "For 5 s each of your attacks carries all three heads at once. You have +15 attack damage for 5 s.")]
    [TestCase("edith.curtain", 1, "A curtain 5 m long hangs across the way for 4 s. Anyone may walk through it, nobody sees through it, and it stops the enemy's shots, but not attacks.")]
    [TestCase("perrin.shaft_of_light", 1, "Enemies it hits take 80 (60 + 50% ability power) magic damage. Allies it hits are healed for 56 (40 + 40% ability power). Where it meets your looking glass it leaps on, up to 7 m, at the nearest enemy.")]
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
            "Enemies within 4 m of the spot lose 20 armor for 2 s.\n\nNext rank: damage 10 to 20"));
    }

    [Test]
    public void The_next_rank_names_each_change_once()
    {
        Assert.That(Next("blaise.kings_silence", 1), Is.EqualTo("damage 138 to 218, lasts 1.5 to 1.75 s, shield 116 to 176, cooldown 92 to 80 s"));
        Assert.That(Next("tobias.toll", 1), Is.EqualTo("damage 50 to 70, bell 65 to 75%, cooldown 9.6 to 8.8 s"));
        Assert.That(Next("rook.deploy", 1), Is.EqualTo("reach 3 to 4 m, attack damage 25 to 35%"));
        Assert.That(Next("march", 1), Is.EqualTo("move speed 20 to 25%, attack speed 20 to 25%, cooldown 12.8 to 12 s"));

        static string Next(string id, int rank) =>
            AbilityText.Of(Ability(id == "march" ? "mordaunt.march_to_the_block" : id), rank, Stats).Split("\n\nNext rank: ")[1];
    }

    [TestCase("osric.hammer", "Enemies on a line of 3 m take 60 (60 + 70% attack damage) physical damage. White hot, your iron is quenched in it: enemies on a line of 3 m take 45 (45 + 50% attack damage) physical damage and take 10 magic damage every 0.5 s for 2 s.")]
    [TestCase("osric.bellows", "Your iron is hotter by 2. You have +25% attack speed for 4 s and +15% move speed for 2 s.")]
    [TestCase("wilmot.dig", "A grave lies open there for 40 s, or until struck 2 times. The first enemy Claimant to set foot in one falls in. Of more than 3 the oldest is filled in.")]
    [TestCase("wilmot.up_again", "You go down and come up out of the one of your graves nearest to the spot, up to 14 m from you, and it is filled in. There, enemies within 2.6 m of you take 60 (60 + 2% max health) magic damage. You gain a shield of 60 (60 + 4% max health) for 3 s. Without a grave in reach, or while you cannot move, it is not cast.")]
    [TestCase("isolde.thread", "The target takes 55 (55 + 35% ability power) magic damage and is tied to the nearest other enemy within 6 m of it, a Claimant if there is one, for 5 s: 30% of what hurts one hurts the other too, until they are over 8 m apart.")]
    [TestCase("isolde.draw_tight", "Everyone you have tied is thrown together with the one at the other end of the thread, which is gone, and takes 50 (50 + 35% ability power) magic damage and is stunned for 0.7 s. You have +20% move speed for 2 s.")]
    [TestCase("fulk.loose", "The target takes 50 (50 + 50% attack damage) physical damage. Your hawk sits on it for 7 s, or until struck 2 times: your side sees 3 m around it, and it strikes with each of your attacks.")]
    [TestCase("agnes.guards", "The ally has +12% move speed for 2 s and has your bees about it for 5 s: at most every 0.8 s, whoever hurts it from within 8 m takes 22 (22 + 12% ability power) magic damage and is slowed by 20% for 1 s.")]
    [TestCase("agnes.the_whole_hive", "You and allies within 6 m are healed for 90 (90 + 40% ability power) and have your bees about them for 6 s: at most every 0.6 s, whoever hurts one of them from within 8 m takes 35 (35 + 15% ability power) magic damage and is slowed by 30% for 1 s.")]
    public void What_the_fifth_five_do(string id, string text) => Assert.That(AbilityText.Does(Ability(id), 1), Is.EqualTo(text));

    [TestCase("cuthbert.stave_in", "Enemies within 3 m take 56 (56 + 3% max health) physical damage and 90% of what is in your cask besides, which is empty then.")]
    [TestCase("cuthbert.the_great_tun", "For 5 s 60% of every enemy blow runs into your cask. Enemies within 3.5 m take 100 (100 + 4% max health) physical damage and are stunned for 0.9 s.")]
    [TestCase("dunstan.furrow", "Enemies on a line of 6 m take 55 (55 + 70% attack damage) physical damage. A furrow 6 m long lies open for 4 s. Every 0.5 s allies in it have +20% move speed for 0.6 s. Enemies in it are slowed by 25% for 0.6 s.")]
    [TestCase("dunstan.harrow", "Enemies within 2.6 m take 45 (45 + 50% attack damage) physical damage. Whoever of them stands in a furrow of yours also takes 25 (25 + 30% attack damage) physical damage and cannot walk for 0.8 s.")]
    [TestCase("dunstan.break_the_field", "Enemies on a line of 8 m take 140 (140 + 70% attack damage) physical damage. 3 furrows 8 m long lie open side by side for 6 s. Every 0.5 s allies in it have +25% move speed for 0.6 s. Enemies in it are slowed by 35% for 0.6 s and take 10 (10 + 5% attack damage) physical damage.")]
    [TestCase("cecily.deep_pipe", "You play a low note. The first 4 enemies it hits take 78 (78 + 65% ability power) magic damage.")]
    [TestCase("cecily.full_organ", "Enemies within 3.5 m of the spot take 120 (120 + 50% ability power) magic damage. The last three notes you played sound with it, and are gone. One, two or three low ones: enemies within 3.5 m of the spot take 70/140/230 (70/140/230 + 25% ability power) magic damage. One, two or three middle ones: enemies within 3.5 m of the spot are stunned for 0.6/1.1/1.6 s. One, two or three high ones: allies within 3.5 m of the spot gain a shield of 80/170/270 (80/170/270 + 30% ability power) for 4 s.")]
    [TestCase("tamsin.a_whole_box", "For 6 s your nails spring on up to 3 times, each time with 70% of the damage before. You have +12 attack damage for 6 s.")]
    [TestCase("beatrice.loaf", "A fresh loaf lies there for 30 s. Once it has cooled for 0.5 s, the first hurt Claimant of your side to step on one eats it; an enemy who gets there first spoils it. Of more than 5 the oldest goes.")]
    [TestCase("beatrice.the_long_table", "You and allies within 5.5 m are healed for 90 (90 + 40% ability power). 5 fresh loaves lie in a ring 2.8 m from you for 30 s. Once it has cooled for 0.5 s, the first hurt Claimant of your side to step on one eats it; an enemy who gets there first spoils it. Of more than 5 the oldest goes.")]
    public void What_the_sixth_five_do(string id, string text) => Assert.That(AbilityText.Does(Ability(id), 1), Is.EqualTo(text));

    [TestCase("godwin.ring_of_keys", "Enemies on a line of 3.2 m take 60 (60 + 60% attack damage) physical damage and are slowed by 25% for 1.2 s.")]
    [TestCase("godwin.shackle", "The target takes 40 (40 + 2% max health) physical damage and is chained to you for 3.5 s: at most every 1 s, one who is over 4 m away is jerked back to you and takes 25 (25 + 1% max health) physical damage and is slowed by 30% for 0.8 s. A dash breaks the chain.")]
    [TestCase("godwin.iron_door", "You gain a shield of 70 (70 + 5% max health) and have +12 armor for 3.5 s.")]
    [TestCase("godwin.nobody_leaves", "Enemies within 4.2 m take 120 (120 + 3% max health) physical damage and are chained to you for 4 s: at most every 1 s, one who is over 4.2 m away is jerked back to you and takes 40 (40 + 1% max health) physical damage and is stunned for 0.4 s. A dash breaks the chain.")]
    [TestCase("hedda.skinning_knife", "Enemies on a line of 2.8 m take 55 (55 + 65% attack damage) physical damage and take 6 physical damage every 0.5 s for 2 s.")]
    [TestCase("hedda.put_it_on", "You put on the skin of the last beast you killed.")]
    [TestCase("hedda.down_the_run", "You dash 5 m. You have +10 attack damage for 3 s.")]
    [TestCase("hedda.the_whole_hunt", "You put on the skins of all four beasts at once, 2 ranks finer than this ability. Enemies within 3 m take 90 (90 + 60% attack damage) physical damage.")]
    [TestCase("griselda.long_needle", "The first 3 enemies it hits take 70 (70 + 60% ability power) magic damage.")]
    [TestCase("griselda.likeness", "The target takes 40 (40 + 30% ability power) magic damage. A doll made after it stands beside you for 5 s: the enemy feels 60% of what your side does to the doll. It breaks when an enemy Claimant treads on it, or when the one it is made after is over 14 m away.")]
    [TestCase("griselda.pins", "After 0.55 s, enemies within 2.2 m of the spot take 60 (60 + 50% ability power) magic damage and cannot walk for 0.9 s.")]
    [TestCase("griselda.pull_the_strings", "Enemies within 3.4 m of the spot take 160 (160 + 75% ability power) magic damage and are drawn 2.6 m in.")]
    [TestCase("ambrose.call_it_in", "Enemies within 8 m who owe you anything take 25 (25 + 30% attack damage) physical damage and 80% of what they owe, and are quit of it.")]
    [TestCase("ambrose.handful_of_coin", "5 fly side by side, and of each the first enemy it hits takes 36 (36 + 30% attack damage) physical damage and owes you 15 more.")]
    [TestCase("ambrose.out_of_the_back", "You dash 4 m. You have +20% attack speed for 4 s.")]
    [TestCase("ambrose.foreclosure", "The first 6 enemies it hits owe you 120 more, take 130 (130 + 70% attack damage) physical damage and cannot walk for 1 s.")]
    [TestCase("gisela.small_ale", "Allies within 2.4 m of the spot are healed for 60 (60 + 40% ability power). Enemies within 2.4 m of the spot take 55 (55 + 40% ability power) magic damage.")]
    [TestCase("gisela.strong_ale", "The first 2 enemies it hits take 60 (60 + 45% ability power) magic damage, are tipsy, so that what they aim goes 18 degrees wide, left and right by turns, for 2.5 s and are slowed by 25% for 1.5 s.")]
    [TestCase("gisela.froth", "The ally gains a shield of 70 (70 + 40% ability power) for 3 s and has +20% move speed for 2 s.")]
    [TestCase("gisela.on_the_house", "Enemies within 5 m take 100 (100 + 50% ability power) magic damage and are tipsy, so that what they aim goes 18 degrees wide, left and right by turns, for 3 s. You and allies within 5 m are healed for 110 (110 + 50% ability power) and have +25% attack speed for 4 s.")]
    public void What_the_seventh_five_do(string id, string text) => Assert.That(AbilityText.Does(Ability(id), 1), Is.EqualTo(text));

    [TestCase("ingram.stand_fast", "You take post where you stand, as if you had kept every watch there. You gain a shield of 60 (60 + 5% max health) for 3 s.")]
    [TestCase("tibb.the_last_post", "Enemies on a line of 6.5 m take 130 (130 + 80% attack damage) physical damage. You dash 6.5 m. For 5 s each of your attacks brings your abilities nearer, whomever it hits. You have +30% attack speed for 5 s.")]
    [TestCase("alard.turn_of_the_tide", "Your tide turns at once, and lasts as long as any. You have +14% move speed for 2 s.")]
    [TestCase("barnaby.ferry_over", "You cross 5 m and take along the nearest allied Claimant within 2.5 m, unless it is casting or cannot move; everybody aboard gains a shield of 35 (35 + 30% ability power) for 2.5 s.")]
    [TestCase("barnaby.everyone_aboard", "Enemies on a line of 8 m take 90 (90 + 40% ability power) magic damage and are slowed by 45% for 1.5 s. You cross 8 m and take along every allied Claimant within 5 m, but for those who are casting or cannot move; everybody aboard gains a shield of 100 (100 + 40% ability power) for 3 s.")]
    [TestCase("hugh.spoke", "Enemies on a line of 3 m take 60 (60 + 60% attack damage) physical damage and take 5 physical damage more for each metre of your run, which is spent. From a full run, they are stunned for 0.8 s.")]
    [TestCase("hugh.grease", "For 3 s neither a turn nor standing still costs you your run. You have +20% move speed for 3 s.")]
    [TestCase("emeric.rod", "Enemies within 1.6 m of the spot take 30 (30 + 20% ability power) magic damage. You stand an iron rod there for 20 s, or until struck 2 times. Of more than 3 the oldest goes.")]
    [TestCase("hugh.iron_tyre", "You gain a shield of 80 (80 + 4% max health) for 3 s. Enemies within 2.6 m take 40 (40 + 40% attack damage) physical damage.")]
    [TestCase("hugh.the_great_wheel", "For 5 s you roll as if from a full run, and no blow uses it up. You have +20% move speed for 5 s. Enemies within 3.2 m take 100 (100 + 50% attack damage) physical damage.")]
    [TestCase("nell.billhook", "Enemies on a line of 2.6 m take 60 (60 + 75% attack damage) physical damage.")]
    [TestCase("nell.snare", "You set a snare there for 45 s. After 0.6 s a snare holds the first enemy Claimant or beast to tread in it. Enemies see it only from 3 m, and one blow breaks it. Of more than 8 the oldest goes.")]
    [TestCase("nell.through_the_hedge", "You dash 5 m. You have +20% attack speed for 3 s.")]
    [TestCase("nell.wire_everywhere", "Enemies within 3 m of the spot take 90 (90 + 60% attack damage) physical damage and are slowed by 40% for 1.5 s. You set 5 snares in a ring 2.4 m from the middle for 20 s. After 0.6 s a snare holds the first enemy Claimant or beast to tread in it. Enemies see it only from 3 m, and one blow breaks it. Of more than 8 the oldest goes.")]
    [TestCase("pell.juggling_pin", "The first 3 enemies it hits take 82 (82 + 60% ability power) magic damage and are slowed by 20% for 1 s.")]
    [TestCase("pell.change_places", "The first enemy it hits takes 60 (60 + 35% ability power) magic damage and changes places with you, unless it is a beast.")]
    [TestCase("pell.jack_in_the_box", "After 1.1 s, enemies within 2.2 m take 78 (78 + 55% ability power) magic damage and are stunned for 0.8 s.")]
    [TestCase("pell.everybody_change", "Enemies within 3.6 m of the spot take 140 (140 + 65% ability power) magic damage and cannot use abilities for 1 s. Enemy Claimants within 3.6 m of the spot change places, each to where the next stood; one alone changes places with you.")]
    [TestCase("osmund.crack", "Enemies on a line of 6 m take 60 (60 + 70% attack damage) physical damage and are pushed 1.5 m away and turned round.")]
    [TestCase("osmund.goad", "You have +25% attack speed and +10% move speed for 4 s.")]
    [TestCase("osmund.head_them_off", "You dash 4.5 m. You have +8 attack damage for 3 s.")]
    [TestCase("osmund.stampede", "The first 8 enemies it hits take 120 (120 + 70% attack damage) physical damage, are pushed 3 m away and turned round and are slowed by 30% for 1.5 s.")]
    [TestCase("mabel.hot_wax", "Enemies within 1.8 m of the spot take 60 (60 + 45% ability power) magic damage and are slowed by 25% for 1.5 s.")]
    [TestCase("mabel.taper", "The ally gains a shield of 40 (40 + 20% ability power) for 2 s and has a candle lit for it that heals 10 (10 + 7% ability power) every 0.5 s, each time 15% more, for 5 s. Any hit by an enemy Claimant puts it out.")]
    [TestCase("mabel.snuffer", "The first 2 enemies it hits take 60 (60 + 40% ability power) magic damage and cannot use abilities for 1 s.")]
    [TestCase("mabel.every_candle", "You and allies within 6 m are healed for 80 (80 + 35% ability power) and have a candle lit for them that heals 14 (14 + 7% ability power) every 0.5 s, each time 15% more, for 5 s. Nothing puts it out.")]
    [TestCase("ursel.flare_up", "The first 3 enemies it hits take 80 (80 + 65% ability power) magic damage.")]
    [TestCase("ursel.spilt_dripping", "After 0.3 s, a circle of 2.4 m lasts for 3.1 s: enemies in it are slowed by 35%.")]
    [TestCase("ursel.packed_in_salt", "The ally gains a shield of 55 (55 + 35% ability power) for 3 s.")]
    [TestCase("ursel.fat_in_the_fire", "After 0.4 s, a circle of 2.2 m lasts for 3 s: enemies in it take 42 (42 + 28% ability power) magic damage a second.")]
    [TestCase("ursel.spitting_pan", "Enemies within 3 m take 50 (50 + 40% ability power) magic damage and are pushed 2.5 m away.")]
    [TestCase("ursel.broth", "You and allies within 4 m are healed for 40 (40 + 25% ability power).")]
    [TestCase("ursel.everything_on_the_stove", "Enemies within 3.4 m of the spot take 150 (150 + 65% ability power) magic damage. All your other abilities are ready again.")]
    [TestCase("sidony.self_portrait", "A likeness of you steps out for 7 s, as whole as you are, and your enemies cannot see which is you.")]
    [TestCase("sidony.spatter", "The first 2 enemies it hits take 55 (55 + 60% attack damage) physical damage and are slowed by 25% for 1.5 s.")]
    [TestCase("sidony.the_other_one", "You are your likeness nearest to where you point, and it is you: you trade places, health and all you were doing. Your enemies see nothing of it.")]
    [TestCase("sidony.full_gallery", "Enemies within 3.2 m take 100 (100 + 60% attack damage) physical damage. 2 likenesses of you step out for 8 s, as whole as you are, and your enemies cannot see which is you.")]
    [TestCase("odo.crosscut", "Every enemy between your bodies, within 0.7 m of the line from the one to the other, is struck once: it takes 70 (70 + 70% attack damage) physical damage.")]
    [TestCase("odo.wedge", "From where Fen stands: enemies within 1.5 m of the spot take 50 (50 + 40% attack damage) physical damage and are slowed by 35% for 1.5 s.")]
    [TestCase("odo.change_ends", "Your bodies change places, each at once to where the other stood. You gain a shield of 60 (60 + 4% max health) for 2.5 s.")]
    [TestCase("odo.timber", "Every enemy between your bodies, within 1.1 m of the line from the one to the other, is struck once: it takes 150 (150 + 80% attack damage) physical damage and is thrown into the air for 1 s. A felled trunk lies in the way from the one of your bodies to the other for 3 s.")]
    public void What_the_last_five_and_the_cook_do(string id, string text) => Assert.That(AbilityText.Does(Ability(id), 1), Is.EqualTo(text));

    [TestCase("florian.glissade", "Enemies on a line of 4.5 m take 40 (40 + 50% attack damage) physical damage. You dash up to 4 m.")]
    [TestCase("florian.pirouette", "Enemies within 2.5 m take 38 (38 + 50% attack damage) physical damage.")]
    [TestCase("florian.deep_bow", "You gain a shield of 42 (42 + 5% max health) for 2 s. Enemies within 2.5 m are slowed by 25% for 1.25 s.")]
    [TestCase("florian.the_last_waltz", "There is music for 6 s: every ability you begin is on the beat. Enemies within 3 m take 80 (80 + 60% attack damage) physical damage. You have +15% move speed and +20% attack speed for 6 s.")]
    [TestCase("duke.ankle_biters", "Each of your bodies does this where it stands: enemies within 1.9 m take 28 (28 + 30% attack damage) physical damage.")]
    [TestCase("duke.between_your_legs", "The target takes 45 (45 + 40% attack damage) physical damage. Your first body runs through between the legs of the target and comes out behind it, the others that are within 9 m run to either side, and all of them strike at it. The target is slowed by 25% for 1.5 s.")]
    [TestCase("duke.loose_buttons", "Each of your bodies does this where it stands: a circle of 1.4 m around you lasts for 2.5 s: enemies in it take 16 physical damage a second and are slowed by 30%. You have +16% move speed for 2.5 s.")]
    [TestCase("duke.the_whole_duke", "Your other bodies climb back into the coat for 8 s: you are one, and strike with the whole of your attack damage. Then they tumble out again. Enemies within 3 m take 120 (120 + 60% attack damage) physical damage. You gain a shield of 180 (180 + 8% max health), have +30% attack damage and +0.6 m attack range for 8 s.")]
    [TestCase("mags.lime_twig", "The first 3 enemies it hits take 60 (60 + 60% ability power) magic damage.")]
    [TestCase("mags.rattle", "Enemies within 3 m take 55 (55 + 50% ability power) magic damage and are slowed by 30% for 1.25 s.")]
    [TestCase("mags.off_you_go", "Your magpie flies there and sits for 20 s, or until struck 2 times: your side sees 4 m around it, and it says your abilities after you from there.")]
    [TestCase("mags.every_cage_open", "Enemies it hits take 150 (150 + 65% ability power) magic damage and cannot use abilities for 1 s.")]
    [TestCase("fitch.squib", "The first enemy it hits takes 55 (55 + 65% attack damage) physical damage and is slowed by 30% for 1.25 s.")]
    [TestCase("fitch.fresh_fuses", "All your tubes are full again at once, also while you load. You have +20% attack speed for 4 s.")]
    [TestCase("fitch.jumping_jack", "After 0.4 s, enemies within 1.8 m of the spot take 40 (40 + 30% attack damage) physical damage. You dash up to 4.5 m.")]
    [TestCase("fitch.grand_finale", "Your tubes are full, and for 5 s you need not load and every shot bursts as your last one does. You have +20% attack speed for 5 s.")]
    [TestCase("capel.butt", "Enemies on a line of 4.5 m take 62 (62 + 45% ability power) magic damage, are pushed 1.5 m away and get every burden you bear, for as long as was left of it, and you are rid of them. You dash 3.5 m.")]
    [TestCase("capel.lay_it_on_me", "The ally is rid of what enemies have laid on it, but for stuns and throws, and you bear it for a share of the time (up to 6 burdens) and gains a shield of 66 (66 + 45% ability power) for 2.5 s.")]
    [TestCase("capel.thorn_patch", "A circle of 2 m lasts for 2.5 s: enemies in it take 32 (32 + 16% ability power) magic damage a second and are slowed by 22%.")]
    [TestCase("capel.into_the_wilderness", "You and allies within 7 m are rid of what enemies have laid on them, but for stuns and throws, and you bear it for a share of the time (up to 6 burdens), gain a shield of 130 (130 + 45% ability power) and have +25% move speed for 3 s.")]
    public void What_the_tenth_five_do(string id, string text) => Assert.That(AbilityText.Does(Ability(id), 1), Is.EqualTo(text));

    [Test]
    public void Every_ability_at_every_rank_has_a_text_in_whole_sentences()
    {
        int texts = 0;
        for (int c = 0; c < Content.Claimants.Count; c++)
            foreach (AbilityDefinition a in Content.Claimants[c].Abilities.Concat(Content.Claimants[c].Pairs))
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
                    if (!hurts.Success || Regex.IsMatch(text, "a second|times|If |if |With|glyph|damage every|side by side|swings back|each plate|is struck once|whoever hurts|you have tied|in it: you gain|come up|skins of all four|owe you anything|Each of your bodies|all of them strike")) continue;
                    me.Position = new Vec2(108f, 64f);
                    foe.Position = new Vec2(109.6f, 64f);
                    session.Match.Step();
                    while (me.Beat.Rule?.IsOn(session.World.Tick + 1) == true) session.Match.Step(); // in step he does more, and says so elsewhere
                    session.World.Commands.Enqueue(Command.Cast(me.Id, slot, foe.Position, ability.Targeting.Type == TargetingType.Unit ? foe.Id : UnitId.None));
                    long until = me.Echo.Rule.IsAny ? 28 : 100; // before her magpie says it again
                    for (int t = 0; t < until; t++) session.Match.Step();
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
        Assert.That(StatsText.Meaning(s => s == StatId.AttackSteal ? 12f : s == StatId.AbilitySteal ? 7.5f : 0f), Does.EndWith("sooner\nLife steal: 12% of what attacks take comes back, 7.5% of what abilities take"));
    }

    [TestCase("claimant.brakka", "Strengths: Tank, Control")]
    [TestCase("claimant.wat", "Strengths: Tank, Fighter, Control\n\nThe third blow: every third blow on the same enemy is heavy: it takes 12 (12 + 2.5% max health) physical damage and is stunned for 0.4 s. The count is lost with another enemy, or after 4 s.")]
    [TestCase("claimant.mordaunt", "Strengths: Fighter, Control\n\nSentence: 100% of the health you take from an enemy is its Sentence. It fades once you have not hurt that enemy for 4 s.")]
    [TestCase("claimant.ilse", "Strengths: Marksman, Control\n\nThreads: each attack ties a thread to its target, up to 3. They hold for 4 s.")]
    [TestCase("claimant.tobias", "Strengths: Tank, Protector\n\nThe bell: 30% of every enemy blow is stored in your bell, up to 20% of your max health. It dies away 5 s after the last blow.")]
    [TestCase("claimant.hob", "Strengths: Tank\n\nFired clay: you wear 2 plates. Each swallows whole what one enemy's ability does to you, and breaks. A new one is fired every 14 s.")]
    [TestCase("claimant.rafe", "Strengths: Marksman, Burst\n\nThe edge: sharp, your attacks deal 30% more. Every blow takes an equal part of that, until after 8 there is none. 1.5 s after your last attack it grinds itself sharp again in 2.5 s.")]
    [TestCase("claimant.osric", "Strengths: Fighter, Burst\n\nHot iron: each of your attacks makes your iron hotter by 1. At 5 it is white hot, and the next ability that says so does more and quenches it. 5 s after it was last heated it cools by 1 a second.")]
    [TestCase("claimant.wilmot", "Strengths: Tank, Builder\n\nThe parish dead: where somebody dies within 9 m of you a grave lies open, at most every 10 s. The first enemy Claimant to set foot in one falls in: it takes 50 (50 + 2% max health) magic damage and cannot walk for 0.9 s. All of it grows at levels 6, 11 and 16.")]
    [TestCase("claimant.fulk", "Strengths: Marksman, Scout\n\nTalons: while your hawk sits on somebody, each of your attacks on them brings its talons too: it takes 12 (12 + 18% attack damage) physical damage. It grows at levels 6, 11 and 16.")]
    [TestCase("claimant.cuthbert", "Strengths: Tank, Control, Fighter\n\nThe cask: 30% of every enemy blow does not hurt you at once but runs into your cask, and drips out of your health over 5 s.")]
    [TestCase("claimant.tamsin", "Strengths: Marksman, Sweep\n\nBright nails: each of your attacks springs on from its target to the nearest other enemy within 4 m, with 45% of the damage.")]
    [TestCase("claimant.hedda", "Strengths: Fighter, Trophies\n\nThe last skin: the skin of the last beast you killed hangs over your shoulder, and you can put it on. A wolf's or a hound's: You have +30% attack speed for 4 s and +20% move speed for 2.5 s. A golem's: You gain a shield of 80 (80 + 40% attack damage) for 3.5 s and have +15 armor for 4 s. A raven's: Enemies within 3 m take 55 (55 + 50% attack damage) physical damage and are blinded, so that attacks miss, for 1 s. A boar's or a hart's: You are healed for 70 (70 + 40% attack damage) and have +15 resist for 4 s. Before the first you have only homespun: You have +15% move speed for 2.5 s.")]
    [TestCase("claimant.ambrose", "Strengths: Marksman, Patience\n\nOn loan: whomever you attack owes you 20% of the damage besides, 80 at most and 15 more a level. It grows by 12% a second, whoever hurts you works it off, and 6 s after the last loan it is written off.")]
    [TestCase("claimant.hugh", "Strengths: Fighter, Momentum\n\nOn a roll: each metre you run straight on, up to 10, makes you 1% faster and your next attack 5% harder. A sharp turn loses it, and so does standing still for 0.8 s or being thrown.")]
    [TestCase("claimant.nell", "Strengths: Assassin, Trapper\n\nWire: who treads in a snare of yours is caught: it takes 40 (40 + 30% attack damage) physical damage and cannot walk for 1 s. It grows at levels 6, 11 and 16. Your attacks deal 25% more to whoever cannot move.")]
    [TestCase("claimant.osmund", "Strengths: Marksman, Pursuit, Control\n\nFrom behind: your attacks deal 30% more to whoever has their back to you.")]
    [TestCase("claimant.beatrice", "Strengths: Healer, Builder\n\nFresh bread: a hurt friend, or you, who steps on a loaf of yours eats it: it is healed for 60 (60 + 35% ability power) and has +12% move speed for 1.5 s. It grows at levels 6, 11 and 16.")]
    [TestCase("claimant.gawen", "Strengths: Marksman\n\nLong shot: attacks hit 6% harder for each metre beyond 3, up to 24%.")]
    [TestCase("claimant.sidony", "Strengths: Marksman, Trickster\n\nLikenesses: to your enemies each looks like you in everything. One deals 25% of your damage and takes 2 times as much, and does whatever you do; you can send it another way. It is gone when it breaks, when its time is up, when you fall, or more than 14 m from you. Slows, burns and marks show on you alone.")]
    [TestCase("claimant.odo", "Strengths: Fighter, Band, Control\n\nTwo bodies: Odo and Fen each go where you send them, strike by themselves with 52% of your attack damage. They never part by more than 13 m. Each has a health of its own, Odo 75% of yours and Fen 62%; if one falls, you fall. What you heal or shield yourself with goes to each.")]
    public void What_a_Claimant_can_by_nature(string id, string text) => Assert.That(StatsText.Nature(Content.Claimants.Get(id)), Is.EqualTo(text));
}
