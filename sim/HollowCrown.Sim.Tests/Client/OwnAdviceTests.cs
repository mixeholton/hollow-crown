using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>What is best for the player to buy now, and what an expensive piece is made of.</summary>
public class OwnAdviceTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly WireContent Wire = new WireContent(Content);

    private MatchSession _s = null!;
    private Unit _me = null!;
    private readonly Snapshot _snapshot = new Snapshot();
    private OwnHud _hud = null!;

    private void Play(string who, params string[] foes)
    {
        _s = MatchFactory.Create(Content, new MatchConfig { Seed = 3, Team1 = new[] { who, "hob", "hugh", "rolf", "tibb" }.Take(foes.Length).Select(w => "claimant." + w).ToArray(), Team2 = foes.Select(f => "claimant." + f).ToArray() });
        _me = _s.Team1[0];
        _hud = new OwnHud(Content, Wire);
        Step();
    }

    private void Step(int ticks = 1)
    {
        for (int t = 0; t < ticks; t++) _s.Match.Step();
        Show();
    }

    private void Show()
    {
        _snapshot.Capture(_s.World, TeamId.Team1, Wire);
        Assert.That(_hud.Update(_snapshot, _me.Id), Is.True);
    }

    private void Purse(int gold)
    {
        Unit purse = _s.World.Units.Spawn(TeamId.Team2, _me.Position + new Vec2(1f, 0f), 0.3f);
        purse.Stats.SetBase(StatId.MaxHealth, 10f);
        purse.RestoreFullHealth();
        purse.GoldBounty = gold;
        _s.World.Combat.Deal(_me, purse, DamageType.True, 1e5f);
        Step();
    }

    private static RegaliaDefinition Piece(string id) => Content.Regalia.Get("regalia." + id);
    private void Buy(int index) => Assert.That(_s.World.Shop!.TryBuy(_s.World, _me, index), Is.True);
    private string Step(out string why)
    {
        why = AdviceText.Why(_hud, _hud.Advice.Goal);
        return AdviceText.Step(_hud);
    }

    [Test]
    public void It_says_what_to_buy_now_and_why_step_by_step_to_the_end()
    {
        Play("gawen", "kesh");
        Assert.That(_hud.Advice.Build[_hud.Advice.Goal], Is.SameAs(Piece("courier_greaves")));
        Assert.That(Step(out string why), Is.EqualTo("Buy Pilgrim Boots: 300 gold").Or.EqualTo("Buy Quick Gauntlet: 300 gold"));
        Assert.That(why, Is.EqualTo("What a Marksman builds next, whoever the enemy is."));
        int version = _hud.Advice.Version;
        Show();
        Assert.That(_hud.Advice.Version, Is.EqualTo(version), "nothing new to say");
        Buy(_hud.Advice.Next);
        Show();
        Assert.That(_hud.Advice.Version, Is.Not.EqualTo(version));
        Assert.That(Step(out _), Is.EqualTo($"Save up: {600 - _hud.Gold} gold more"));
        (version, int gold) = (_hud.Advice.Version, _hud.Gold);
        Purse(10);
        Assert.That((_hud.Gold, _hud.Advice.Version == version), Is.EqualTo((gold + 10, false)), "less to save: to be written anew");

        EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(9));
        Purse(60000);
        var bought = new List<string>();
        for (int i = 0; i < 40 && _hud.Advice.Next >= 0 && _me.Regalia.Draught == null; i++)
        {
            ShopOffer offer = _hud.Shop[_hud.Advice.Next];
            Assert.That(offer.CanBuy, Is.True);
            Assert.That(Step(out why), Is.EqualTo($"Buy {HudText.Name(offer.Definition.Id)}: {offer.Price} gold"));
            if (offer.Definition == Piece("dungeon_plate")) Assert.That(why, Is.EqualTo("100% of what they deal is physical, most of it Kesh's."));
            if (offer.Definition == Piece("butchers_cleaver")) Assert.That(why, Is.EqualTo($"Their armor is only {_hud.Advice.Build.Toughness:0} on average and nobody of theirs lives by healing: hitting harder does most now."));
            if (offer.Definition == Piece("notched_axe")) Assert.That(why, Does.StartWith("Their armor is only ").And.EndWith(" and nobody of theirs lives by healing: there is time for one that grows."));
            if (offer.Definition.Kind == RegaliaKind.Draught) Assert.That(why, Is.EqualTo("You hold all you need: drink before a fight."));
            Buy(offer.Definition.Index);
            bought.Add(offer.Definition.Id);
            Step();
        }
        Assert.That(bought, Is.EqualTo(new[] { "regalia.courier_greaves", "regalia.regicide", "regalia.butchers_cleaver", "regalia.twin_stilettos", "regalia.notched_axe", "regalia.dungeon_plate", "regalia.wrath_cordial" }));
        Assert.That(Step(out _), Is.EqualTo("Still at work: nothing to buy"));
        Assert.That(_hud.Draught, Is.SameAs(Piece("wrath_cordial")));
        Assert.That(_hud.DraughtSeconds, Is.InRange(179.8f, 180f));

        Assert.That(_hud.Update(new Snapshot(), _me.Id), Is.False);
        Assert.That((_hud.Advice.Goal, _hud.Advice.Next, _hud.Advice.Build.Count, _hud.Draught), Is.EqualTo((-1, -1, 0, (RegaliaDefinition?)null)));
        Assert.That((AdviceText.Step(_hud), AdviceText.Why(_hud, 0)), Is.EqualTo(("", "")));
    }

    [Test]
    public void It_is_too_young_for_a_draught_and_has_all_it_needs_with_six_of_its_choice()
    {
        Play("gawen", "quill");
        Purse(60000);
        foreach (RegaliaDefinition piece in _hud.Advice.Build.Take(6).ToArray()) Buy(piece.Index);
        Show();
        Assert.That(Step(out _), Is.EqualTo("Sold from level 9"));
        Play("gawen", "quill");
        Purse(60000);
        foreach (string id in new[] { "courier_greaves", "pyre_scepter", "regicide", "dungeon_plate", "royal_shroud", "lasting_taper" }) Buy(Piece(id).Index);
        Show();
        Assert.That((_hud.Advice.Goal, _hud.Advice.Build.Take(6).All(p => _me.Regalia.Holds(p))), Is.EqualTo((6, true)), "six of its own choice are as good: nobody is sent back for others");
        Assert.That(_hud.Advice.Choices.Count, Is.Zero);
    }

    [Test]
    public void The_reasons_name_the_enemy_they_are_about()
    {
        Play("brakka", "quill");
        Assert.That(AdviceText.Why(_hud, 0), Does.Match("^[789][0-9]% of what they deal is magic, most of it Quill's\\.$"));
        Play("quill", "brakka");
        EconomySystem.GrantExperience(_s.Team2[0], Progression.TotalExperienceFor(18));
        EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(18));
        Show();
        int at = _hud.Advice.Build.PlaceOf(Piece("silver_snuffer"));
        Assert.That(AdviceText.Why(_hud, at), Is.EqualTo($"Their resist is {_hud.Advice.Build.Toughness:0} on average, Brakka's the highest."));
        Play("ilse", "brakka");
        EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(18));
        Show();
        at = _hud.Advice.Build.PlaceOf(Piece("gate_breaker"));
        Assert.That(AdviceText.Why(_hud, at), Is.EqualTo($"Their armor is {_hud.Advice.Build.Toughness:0} on average, Brakka's the highest."));
        Assert.That(AdviceText.Why(_hud, _hud.Advice.Build.PlaceOf(Piece("regicide"))), Is.EqualTo("What a Marksman builds next, whoever the enemy is."), "not that there is only a little of it");
    }

    [Test]
    public void Those_who_heal_are_named_and_what_is_begun_is_ended()
    {
        Play("ilse", "wren");
        int at = _hud.Advice.Build.PlaceOf(Piece("rusted_saw"));
        Assert.That((at, AdviceText.Why(_hud, at)), Is.EqualTo((2, "Mother Wren heals, and nobody of yours stops it: 40% less for whoever you harm.")));
        Play("brakka", "lenore", "wren", "gawen");
        at = _hud.Advice.Build.PlaceOf(Piece("briar_mail"));
        Assert.That(AdviceText.Why(_hud, at), Is.EqualTo("Lenore and Mother Wren heal, and nobody of yours stops it: 40% less for whoever strikes you."));
        Play("ilse", "kesh");
        Purse(60000);
        foreach (string id in new[] { "courier_greaves", "leech_jar", "regicide", "butchers_cleaver", "hourglass", "rusty_nail" }) Buy(Piece(id).Index);
        Show();
        at = _hud.Advice.Build.PlaceOf(Piece("rusted_saw"));
        Assert.That(AdviceText.Why(_hud, at), Is.EqualTo("They heal, and nobody of yours stops it: 40% less for whoever you harm."));
    }

    [Test]
    public void Much_bought_health_is_told_with_its_number_as_soon_as_it_is_seen()
    {
        Play("ilse", "brakka");
        Unit foe = _s.Team2[0];
        typeof(Unit).GetProperty(nameof(Unit.Gold))!.GetSetMethod(true)!.Invoke(foe, new object[] { 60000 });
        foreach (string id in new[] { "hollow_heart", "dungeon_plate" }) Assert.That(_s.World.Shop!.TryBuy(_s.World, foe, Piece(id).Index), Is.True);
        Step(2);
        Assert.That(_hud.Advice.Build.PlaceOf(Piece("flensing_knife")), Is.EqualTo(-1), "not seen yet");
        foe.Position = _me.Position + new Vec2(4f, 0f);
        Step(2);
        int at = _hud.Advice.Build.PlaceOf(Piece("flensing_knife"));
        Assert.That(AdviceText.Why(_hud, at), Is.EqualTo("They have bought 1200 health each, Brakka the most: 3% of the whole bar goes with each attack."));
        Assert.That(Other(AdviceWay.Bites, "steelyard"), Is.EqualTo("Against big health: They have bought 1200 health each, Brakka the most: 6% of the whole bar goes with an attack, once in 4 s."));
        Assert.That(Other(AdviceWay.Bites, "rendering_cauldron"), Does.EndWith("4% of the whole bar goes with an ability, once in 3 s."));
    }

    private string[] Others() => Enumerable.Range(0, _hud.Advice.Choices.Count).Select(i => $"{AdviceText.Way(_hud, _hud.Advice.Choices[i].Way)}: {AdviceText.Why(_hud, _hud.Advice.Choices[i])}").ToArray();
    private string Other(AdviceWay way, string piece) => AdviceText.Way(_hud, way) + ": " + AdviceText.Why(_hud, new AdviceChoice(Piece(piece), way));

    [Test]
    public void The_other_ways_say_what_speaks_for_them()
    {
        Play("ilse", "kesh", "wren", "gawen");
        Assert.That(Others(), Has.Length.EqualTo(2).And.Some.EqualTo("Against healing: Mother Wren heals: 40% less for whoever you harm."));
        Assert.That(Other(AdviceWay.Guards, "dungeon_plate"), Does.Match("^Take less: [0-9]+% of what they deal is physical, most of it (Kesh|Gawen)'s\\.$"));
        Assert.That(Other(AdviceWay.Guards, "royal_shroud"), Does.Match("^Take less: [0-9]+% of what they deal is magic\\.$"));
        Assert.That(Other(AdviceWay.Strikes, "regicide"), Is.EqualTo("Hit harder: It works at once and waits for nothing."));
        Assert.That(Other(AdviceWay.Grows, "notched_axe"), Is.EqualTo("Stronger later: The sooner you hold it, the more it comes to."));
        Assert.That(Other(AdviceWay.Saves, "surgeons_needle"), Is.EqualTo("Stay alive: You have fallen 0 times: it heals you when you are nearly down."));
        Assert.That(Other(AdviceWay.Steals, "butchers_cleaver"), Is.EqualTo("Life steal: You live by what you take, and none of them makes healing less."));
        Assert.That(Other(AdviceWay.Pierces, "gate_breaker"), Does.Match("^Through their armor: It is [0-9]+ on average, (Kesh|Mother Wren|Gawen)'s the highest\\.$"));
        Assert.That(ShopText.About(_hud, _hud.Advice.Choices[0].Piece), Does.Contain("Against healing: Mother Wren heals"));
        Assert.That(ShopText.About(_hud, _hud.Advice.Build[_hud.Advice.Goal]), Does.Contain("Best for you now. "));
        Assert.That(ShopText.About(_hud, Piece("hollow_heart")), Does.StartWith("Grows, Health, Healing\n").And.Not.Contain("Best"));
        Play("quill", "brakka");
        Assert.That(Other(AdviceWay.Pierces, "silver_snuffer"), Does.StartWith("Through their resist: It is "));
        Assert.That(_hud.Advice.Choices.Count, Is.EqualTo(2));
        _hud.Update(new Snapshot(), _me.Id);
        Assert.That(_hud.Advice.Choices.Count, Is.Zero, "nobody to advise");
    }

    [Test]
    public void One_that_falls_often_is_told_how_often()
    {
        Play("ilse", "kesh");
        for (int i = 0; i < 4; i++)
        {
            _s.World.Combat.Deal(null, _me, DamageType.True, 1e6f);
            for (int t = 0; t < 3000 && (t < 3 || _me.IsDead); t++) _s.Match.Step();
        }
        Show();
        Assert.That(_hud.Deaths, Is.EqualTo(4));
        Assert.That(AdviceText.Why(_hud, _hud.Advice.Build.PlaceOf(Piece("surgeons_needle"))), Is.EqualTo("You have fallen 4 times: staying alive comes first."));
    }

    // ---------------------------------------------------------------- the tree

    private static string Tree(string piece, out int columns, params string[] held)
    {
        var slots = new RegaliaDefinition?[Inventory.Slots];
        for (int i = 0; i < held.Length; i++) slots[i] = Piece(held[i]);
        var nodes = new List<TreeNode>();
        columns = RegaliaTree.Write(Piece(piece), slots, nodes);
        Assert.That(nodes[0].Left, Is.EqualTo(Shop.PriceFor(slots, Piece(piece), out _)), "the shop's own price");
        return string.Join("\n", nodes.Select(n => FormattableString.Invariant($"{new string(' ', n.Row)}{n.Piece.Id.Substring(8)} {n.Left}{(n.Held ? " held" : "")}{(n.Done ? " done" : "")} at {n.Column}")));
    }

    [Test]
    public void The_tree_shows_what_a_piece_is_made_of_what_is_held_and_what_is_left_to_pay()
    {
        Assert.That(Tree("regicide", out int columns), Is.EqualTo("regicide 2900 at 1.75\n kingsbane 1300 at 0.5\n  iron_band 400 at 0\n  quick_gauntlet 300 at 1\n iron_band 400 at 2\n quick_gauntlet 300 at 3"));
        Assert.That(columns, Is.EqualTo(4));
        Assert.That(Tree("regicide", out _, "iron_band"), Does.StartWith("regicide 2500 at 1.75\n kingsbane 900 at 0.5\n  iron_band 0 held at 0\n").And.Contain("\n iron_band 400 at 2"), "one band is counted once");
        Assert.That(Tree("regicide", out _, "kingsbane", "iron_band"), Is.EqualTo("regicide 1200 at 1.75\n kingsbane 0 held at 0.5\n  iron_band 0 done at 0\n  quick_gauntlet 0 done at 1\n iron_band 0 held at 2\n quick_gauntlet 300 at 3"));
        Assert.That(Tree("regicide", out _, "regicide"), Does.StartWith("regicide 2900"), "the piece itself is what is to be bought");
        Assert.That(Tree("iron_band", out columns), Is.EqualTo("iron_band 400 at 0"));
        Assert.That(columns, Is.EqualTo(1));
    }

    [Test]
    public void Every_tree_fits_its_place_and_agrees_with_the_shop_whatever_is_held()
    {
        var random = new Random(4);
        var nodes = new List<TreeNode>();
        RegaliaCatalogue all = Content.Regalia;
        for (int i = 0; i < all.Count; i++)
        {
            for (int round = 0; round < 60; round++)
            {
                var held = new RegaliaDefinition?[Inventory.Slots];
                for (int s = 0; s < held.Length; s++) if (random.Next(3) > 0) held[s] = all[random.Next(all.Count)];
                int columns = RegaliaTree.Write(all[i], held, nodes);
                Assert.That(columns, Is.InRange(1, RegaliaTree.MostColumns), all[i].Id);
                Assert.That(nodes.Max(n => n.Row), Is.LessThan(RegaliaTree.MostRows), all[i].Id);
                Assert.That(nodes[0].Left, Is.EqualTo(Shop.PriceFor(held, all[i], out int used)), all[i].Id);
                Assert.That(nodes.Count(n => n.Held), Is.EqualTo(System.Numerics.BitOperations.PopCount((uint)used)));
                foreach (var row in nodes.GroupBy(n => n.Row))
                {
                    float[] at = row.Select(n => n.Column).ToArray();
                    for (int k = 1; k < at.Length; k++) Assert.That(at[k] - at[k - 1], Is.GreaterThanOrEqualTo(1f), "none stand in one another");
                }
            }
        }
    }
}
