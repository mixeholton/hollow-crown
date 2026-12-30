using System;
using System.IO;
using System.Linq;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Items;

public class RegaliaTests
{
    private static string ContentPath(string relative)
    {
        var dir = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "content"))) dir = dir.Parent;
        Assert.That(dir, Is.Not.Null);
        return Path.Combine(dir!.FullName, "content", relative);
    }

    private static MapDefinition Map() => MapLoader.Load(File.ReadAllText(ContentPath("maps/hollow_court.json")));
    private static RegaliaCatalogue Catalogue() => RegaliaCatalogue.Load(File.ReadAllText(ContentPath("regalia/regalia.json")));
    private static Vec2 V(float x, float y) => new Vec2(x, y);

    private World _world = null!;
    private Match _match = null!;
    private RegaliaCatalogue _regalia = null!;
    private Vec2 _base;

    [SetUp]
    public void SetUp()
    {
        MapDefinition map = Map();
        _regalia = Catalogue();
        _world = new World(64, seed: 4) { Shop = new Shop(map, _regalia) };
        _base = _world.Shop.ShopOf(TeamId.Team1);
        _match = new Match(_world, new ISimSystem[] { new CommandSystem(), new EconomySystem(), new DeathSystem() });
    }

    private Unit Hero(Vec2 at)
    {
        Unit u = _world.Units.Spawn(TeamId.Team1, at, 0.5f);
        u.Role = UnitRole.Claimant;
        u.Stats.SetBase(StatId.MaxHealth, 600);
        u.Stats.SetBase(StatId.AttackDamage, 50);
        u.Stats.SetBase(StatId.AttackSpeed, 1);
        u.RestoreFullHealth();
        u.RespawnPoint = at;
        return u;
    }

    /// <summary>Gold the honest way: the hero kills something carrying that bounty.</summary>
    private void GiveGold(Unit hero, int amount)
    {
        Unit purse = _world.Units.Spawn(TeamId.Team2, hero.Position + V(1, 0), 0.3f);
        purse.Stats.SetBase(StatId.MaxHealth, 1);
        purse.RestoreFullHealth();
        purse.GoldBounty = amount;
        _world.Combat.Deal(hero, purse, DamageType.True, 10f);
        _match.Step();
    }

    private int Index(string id) => _regalia.Get(id).Index;

    private bool Buy(Unit hero, string id)
    {
        long rejected = _world.Commands.Rejected;
        _world.Commands.Enqueue(Command.Buy(hero.Id, Index(id)));
        _match.Step();
        return _world.Commands.Rejected == rejected;
    }

    private bool Sell(Unit hero, int slot)
    {
        long rejected = _world.Commands.Rejected;
        _world.Commands.Enqueue(Command.Sell(hero.Id, slot));
        _match.Step();
        return _world.Commands.Rejected == rejected;
    }

    // ---------------- Content ----------------

    [Test]
    public void Bad_regalia_content_reports_every_error()
    {
        const string json = """
        { "schema": 1, "shop": { "range": 0, "sellRefund": 1.5 },
          "regalia": [
            { "id": "a", "cost": 100.5, "stats": { "luck": 3 } },
            { "id": "b", "cost": 100, "buildsFrom": ["c"], "stats": { "armor": -1 } },
            { "id": "c", "cost": 150, "buildsFrom": ["a", "a"], "sparkle": true }
          ] }
        """;
        string all = string.Join("\n", Assert.Throws<ContentException>(() => RegaliaCatalogue.Load(json))!.Errors);

        Assert.That(all, Does.Contain("schema must be 2"));
        Assert.That(all, Does.Contain("range must be positive"));
        Assert.That(all, Does.Contain("sellRefund"));
        Assert.That(all, Does.Contain("positive whole number"));
        Assert.That(all, Does.Contain("unknown stat \"luck\""));
        Assert.That(all, Does.Contain("'c' is not a regalia listed above"), "no forward references, so no loops");
        Assert.That(all, Does.Contain("armor must be positive"));
        Assert.That(all, Does.Contain("less than its components"));
        Assert.That(all, Does.Contain("sparkle"));
    }

    [Test]
    public void Bad_content_of_the_hunt_reports_every_error()
    {
        const string json = """
        { "schema": 2, "shop": { "range": 5, "sellRefund": 0.5 },
          "regalia": [
            { "id": "a", "cost": 100, "monsterBounty": 0.5, "stats": { "armor": 1 } },
            { "id": "b", "cost": 100, "kind": "hunt", "monsterBounty": -0.5, "stats": { "armor": 1 } },
            { "id": "c", "cost": 100, "kind": "hunt", "monsterBounty": 0.5, "stats": { "armor": 1 } }
          ],
          "hunts": { "mage": "a", "tank": "nothing", "juggler": "c", "healer": "c" } }
        """;
        string[] all = Assert.Throws<ContentException>(() => RegaliaCatalogue.Load(json))!.Errors.ToArray();
        Assert.That(all.Count(e => e.Contains("monsterBounty is a share, and only for a piece of the hunt")), Is.EqualTo(2), "one beyond the hunt, one below nothing");
        Assert.That(all, Has.One.Contain("mage: 'a' is no piece of the hunt"));
        Assert.That(all, Has.One.Contain("tank: 'nothing' is no piece of the hunt"));
        Assert.That(all, Has.One.Contain("\"juggler\" is no strength"));
        Assert.That(string.Join(" ", all), Does.Not.Contain("healer"));
    }

    /// <summary>
    /// What a piece gives for its price, by what the parts cost: no finished piece is worth less than its price in parts
    /// (or nobody would build it), and none half as much again (or everybody would).
    /// </summary>
    [Test]
    public void Every_finished_piece_is_worth_its_price()
    {
        var worth = new System.Collections.Generic.Dictionary<StatId, float>
        {
            [StatId.AttackDamage] = 40f, [StatId.AttackSpeed] = 2500f, [StatId.AbilityPower] = 21.75f, [StatId.Armor] = 20f, [StatId.Resist] = 22.5f,
            [StatId.MaxHealth] = 2.67f, [StatId.MoveSpeed] = 750f, [StatId.MaxResource] = 2f, [StatId.ResourceRegen] = 250f, [StatId.HealthRegen] = 167f,
            [StatId.AbilityHaste] = 35f, [StatId.ArmorPierce] = 40f, [StatId.ResistPierce] = 40f,
            [StatId.MonsterDamage] = 8f, [StatId.MonsterMending] = 10f,
            [StatId.AttackSteal] = 55f, [StatId.AbilitySteal] = 55f, // of some 250 a second in a fight: 2.5 back for each
        };
        const float Late = 2500f, Bitten = 1500f; // the health of one who buys health, late; and of whoever is struck, on average
        for (int i = 0; i < _regalia.Count; i++)
        {
            RegaliaDefinition d = _regalia[i];
            if (d.Kind == RegaliaKind.Device) continue; // no stats to weigh
            float value = 0f, grown = 0f;
            for (int s = 0; s < d.FlatStats.Length; s++) value += d.FlatValues[s] * worth[d.FlatStats[s]];
            for (int s = 0; s < d.PercentStats.Length; s++) value += d.PercentValues[s] * worth[d.PercentStats[s]] * (d.PercentStats[s] switch { StatId.AbilityPower => 450f, StatId.MaxHealth => Late, _ => 1f }); // of all there is late
            value += d.Festers * 1250f + d.FestersBack * 875f;
            value += d.Rests * 10000f + d.Rallies * 3200f; // of some 2400 health: 48 a second between fights; 600 once in nearly every fight, half of it in time
            value += d.Brawn * Late * Brawn.PowerForDamage * worth[StatId.AbilityPower]; // one lives by one or the other: the dearer
            if (d.BiteShare > 0f) value += d.BiteEveryTicks == 0 ? d.BiteShare * Bitten * 24f : d.BiteShare * Bitten / (d.BiteEveryTicks / 30f) * 35f; // as damage that only attacks have; else by the second
            for (int s = 0; s < d.GrowthStats.Length; s++) grown += d.GrowthValues[s] * d.GrowsMost * worth[d.GrowthStats[s]];
            if (d.Kind == RegaliaKind.Draught)
            {
                // For three minutes: much for its price while it works, and gone after.
                Assert.That(value / d.Cost, Is.InRange(3f, 4f), d.Id);
                continue;
            }
            Assert.That((value + grown) / d.Cost, Is.InRange(0.99f, 1.5f), $"{d.Id}: {value:0} and {grown:0} grown, for {d.Cost}");
            if (d.Kind != RegaliaKind.Part && d.Components.Length > 0) Assert.That((value + grown) / d.Cost, Is.GreaterThan(1.04f), d.Id);
        }
    }

    // ---------------- Buying ----------------

    [Test]
    public void The_parts_of_a_part_count_too()
    {
        Unit hero = Hero(_base);
        GiveGold(hero, 5000);
        foreach (string part in new[] { "iron_band", "quick_gauntlet", "iron_band", "quick_gauntlet" }) Assert.That(Buy(hero, "regalia." + part), Is.True);
        int gold = hero.Gold;
        Assert.That(Buy(hero, "regalia.regicide"), Is.True, "through a Kingsbane it never held");
        Assert.That(gold - hero.Gold, Is.EqualTo(2900 - 2 * 400 - 2 * 300));
        Assert.That(hero.Regalia.Count, Is.EqualTo(1));

        Assert.That(Buy(hero, "regalia.iron_band"), Is.True);
        Assert.That(Shop.PriceFor(hero, _regalia.Get("regalia.regicide"), out int used), Is.EqualTo(2500), "one band is counted once");
        Assert.That(used, Is.EqualTo(0b10));
    }

    [Test]
    public void One_of_each_finished_piece_and_one_pair_of_boots()
    {
        Unit hero = Hero(_base);
        GiveGold(hero, 50000);
        Assert.That(Buy(hero, "regalia.ashen_scepter"), Is.True);
        Assert.That(Buy(hero, "regalia.ashen_scepter"), Is.False, "a second");
        Assert.That(Buy(hero, "regalia.pyre_scepter"), Is.True, "what is made of it");
        Assert.That(Buy(hero, "regalia.ashen_scepter"), Is.True, "the first is gone into the pyre");
        Assert.That(Buy(hero, "regalia.pilgrim_boots"), Is.True);
        Assert.That(Buy(hero, "regalia.pilgrim_boots"), Is.False);
        Assert.That(Buy(hero, "regalia.vigil_boots"), Is.True, "out of the pair it has");
        Assert.That(Buy(hero, "regalia.pilgrim_boots"), Is.False, "a lesser pair");
        Assert.That(Buy(hero, "regalia.ruby_heart") && Buy(hero, "regalia.ruby_heart"), Is.True, "parts as often as one likes");
    }

    [Test]
    public void Buying_in_base_costs_gold_and_gives_stats_and_is_refused_elsewhere_or_when_poor()
    {
        Unit hero = Hero(_base);
        GiveGold(hero, 500);

        Assert.That(Buy(hero, "regalia.iron_band"), Is.True);
        Assert.That(hero.Gold, Is.EqualTo(100));
        Assert.That(hero.Stats.Get(StatId.AttackDamage), Is.EqualTo(60f));
        Assert.That(hero.Regalia[0], Is.SameAs(_regalia.Get("regalia.iron_band")));

        Assert.That(Buy(hero, "regalia.iron_band"), Is.False, "100 gold is not enough");
        Assert.That(hero.Gold, Is.EqualTo(100));

        Unit roamer = Hero(_base + V(_regalia.ShopRange + 1f, 0));
        GiveGold(roamer, 500);
        Assert.That(Buy(roamer, "regalia.iron_band"), Is.False, "out of the shop's range");

        _world.Combat.Deal(null, roamer, DamageType.True, 1e6f);
        _match.Step();
        Assert.That(roamer.IsDead, Is.True);
        Assert.That(Buy(roamer, "regalia.iron_band"), Is.True, "the dead may shop anywhere");

        Unit levy = Hero(_base);
        levy.Role = UnitRole.Expendable;
        Assert.That(Buy(levy, "regalia.pilgrim_boots"), Is.False, "Claimants only");
        _world.Commands.Enqueue(Command.Buy(hero.Id, 999));
        long rejected = _world.Commands.Rejected;
        _match.Step();
        Assert.That(_world.Commands.Rejected, Is.EqualTo(rejected + 1), "no such regalia");
    }

    /// <summary>The owner (2026-12-24): press the item and buy whatever I can if I can not get all of it.</summary>
    [Test]
    public void A_piece_out_of_reach_is_begun_with_whatever_parts_can_be_paid()
    {
        string Holds(Unit u) => string.Join(" ", Enumerable.Range(0, Inventory.Slots).Select(s => u.Regalia[s]?.Id.Replace("regalia.", "") ?? "-"));
        Unit hero = Hero(_base);
        GiveGold(hero, 750);
        Assert.That(Buy(hero, "regalia.regicide"), Is.True); // 2900: a Kingsbane (1300: a band and a gauntlet) and more
        Assert.That((Holds(hero), hero.Gold), Is.EqualTo(("iron_band quick_gauntlet - - - -", 50)), "the dearest first, then what is left buys");
        Assert.That(Buy(hero, "regalia.regicide"), Is.False, "50 gold begins nothing");

        GiveGold(hero, 550);
        Assert.That(Buy(hero, "regalia.regicide"), Is.True);
        Assert.That((Holds(hero), hero.Gold), Is.EqualTo(("kingsbane - - - - -", 0)), "what it holds of a part goes into that part");

        Unit full = Hero(_base);
        GiveGold(full, 700 + 4 * 400 + 600 + 400);
        foreach (string part in new[] { "iron_band", "quick_gauntlet", "ruby_heart", "ruby_heart", "ruby_heart", "ruby_heart" }) Buy(full, "regalia." + part);
        Assert.That(Buy(full, "regalia.regicide"), Is.True);
        Assert.That((Holds(full), full.Gold), Is.EqualTo(("kingsbane iron_band ruby_heart ruby_heart ruby_heart ruby_heart", 0)), "what goes into a part leaves room for the next");

        Unit laden = Hero(_base);
        GiveGold(laden, 6 * 400 + 700);
        for (int i = 0; i < 6; i++) Assert.That(Buy(laden, "regalia.ruby_heart"), Is.True);
        Assert.That(Buy(laden, "regalia.regicide"), Is.False, "nothing is handed in for a part");
        Assert.That((laden.Gold, laden.Regalia.Count), Is.EqualTo((700, 6)));
    }

    [Test]
    public void Owned_components_are_used_up_and_count_toward_the_price()
    {
        Unit hero = Hero(_base);
        GiveGold(hero, 2000);
        Assert.That(Buy(hero, "regalia.iron_band"), Is.True);
        Assert.That(Buy(hero, "regalia.ruby_heart"), Is.True);
        Assert.That(Buy(hero, "regalia.quick_gauntlet"), Is.True);
        Assert.That(hero.Gold, Is.EqualTo(2000 - 400 - 400 - 300));

        Assert.That(Buy(hero, "regalia.kingsbane"), Is.True);
        Assert.That(hero.Gold, Is.EqualTo(900 - (1300 - 400 - 300)), "pays the rest of the price");
        Assert.That(hero.Regalia.Count, Is.EqualTo(2), "two components became one piece; the heart stays");
        Assert.That(hero.Regalia.Holds(_regalia.Get("regalia.ruby_heart")), Is.True);
        Assert.That(hero.Stats.Get(StatId.AttackDamage), Is.EqualTo(80f), "kingsbane only, the band's +10 is gone");
        Assert.That(hero.Stats.Get(StatId.AttackSpeed), Is.EqualTo(1.25f).Within(1e-5f));
    }

    [Test]
    public void With_no_slot_free_the_cheapest_piece_is_handed_in_for_a_dearer_one()
    {
        Unit hero = Hero(_base);
        GiveGold(hero, 5000);
        Assert.That(Buy(hero, "regalia.pilgrim_boots") && Buy(hero, "regalia.quick_gauntlet"), Is.True);
        for (int i = 0; i < 4; i++) Assert.That(Buy(hero, "regalia.ruby_heart"), Is.True);
        Assert.That(hero.Regalia.Count, Is.EqualTo(Inventory.Slots));

        int gold = hero.Gold;
        Assert.That(Buy(hero, "regalia.ward_plate"), Is.False, "one for another of the same price helps nobody");
        Assert.That(hero.Gold, Is.EqualTo(gold));
        Assert.That(Buy(hero, "regalia.iron_band"), Is.True);
        Assert.That(gold - hero.Gold, Is.EqualTo(400 - 210), "the gauntlet at what it sells for");
        Assert.That(hero.Regalia[1], Is.SameAs(_regalia.Get("regalia.iron_band")), "in its place");
        Assert.That(hero.Regalia[0], Is.SameAs(_regalia.Get("regalia.pilgrim_boots")), "never the boots");
        Assert.That(hero.Stats.Get(StatId.AttackSpeed), Is.EqualTo(1f), "what it gave is gone");
        Assert.That(Buy(hero, "regalia.iron_band"), Is.False, "a second click changes nothing");

        gold = hero.Gold;
        Assert.That(Buy(hero, "regalia.gaolers_mantle"), Is.True, "a heart is a part of it and makes room");
        Assert.That((hero.Regalia.Count, gold - hero.Gold), Is.EqualTo((Inventory.Slots, 1100 - 400)));
    }

    [Test]
    public void What_grows_is_handed_in_last()
    {
        Unit hero = Hero(_base);
        GiveGold(hero, 9000);
        Assert.That(Buy(hero, "regalia.notched_axe"), Is.True);
        for (int i = 0; i < 5; i++) Assert.That(Buy(hero, "regalia.kingsbane") || Buy(hero, "regalia.iron_band"), Is.True);
        RegaliaDefinition axe = hero.Regalia[0]!, dear = _regalia.Get("regalia.regicide");
        var held = new RegaliaDefinition?[] { axe, _regalia.Get("regalia.hollow_heart"), axe, _regalia.Get("regalia.gaolers_mantle"), axe, _regalia.Get("regalia.pilgrim_boots") };
        Assert.That(Deal.For(_regalia, held, dear, 1, 0).HandedIn, Is.EqualTo(3), "the cheapest that does not grow");
        held[3] = _regalia.Get("regalia.gate_breaker");
        Assert.That(Deal.For(_regalia, held, dear, 1, 0).HandedIn, Is.EqualTo(3), "though the axe cost less");
        held[1] = held[3] = axe;
        Assert.That(Deal.For(_regalia, held, dear, 1, 0).HandedIn, Is.Zero, "nothing else left");
    }

    [Test]
    public void Other_boots_take_the_place_of_those_worn()
    {
        Unit hero = Hero(_base);
        GiveGold(hero, 5000);
        Assert.That(Buy(hero, "regalia.iron_band") && Buy(hero, "regalia.vigil_boots"), Is.True);
        int gold = hero.Gold;
        Assert.That(Buy(hero, "regalia.vigil_boots"), Is.False, "the same pair");
        Assert.That(Buy(hero, "regalia.pilgrim_boots"), Is.False, "a lesser pair");
        Assert.That(Buy(hero, "regalia.iron_sabatons"), Is.True, "with slots free as well");
        Assert.That((gold - hero.Gold, hero.Regalia.Count, hero.Regalia[1]), Is.EqualTo((900 - 630, 2, _regalia.Get("regalia.iron_sabatons"))));
        Assert.That(hero.Stats.Get(StatId.AbilityHaste), Is.Zero);
        Assert.That(Buy(hero, "regalia.quick_gauntlet"), Is.True);
        gold = hero.Gold;
        Assert.That(Buy(hero, "regalia.courier_greaves"), Is.True, "the gauntlet is a part of it: 600 to pay, 630 for the old pair");
        Assert.That((hero.Gold, hero.Regalia.Count), Is.EqualTo((gold, 2)), "a swap never pays out");
    }

    [Test]
    public void Selling_refunds_part_of_the_price_and_takes_the_stats_away()
    {
        Unit hero = Hero(_base);
        GiveGold(hero, 400);
        Assert.That(Buy(hero, "regalia.ruby_heart"), Is.True);
        Assert.That(hero.Stats.Get(StatId.MaxHealth), Is.EqualTo(750f));
        hero.RestoreFullHealth();

        Assert.That(Sell(hero, 1), Is.False, "empty slot");
        Assert.That(Sell(hero, 0), Is.True);
        Assert.That(hero.Gold, Is.EqualTo((int)(400 * _regalia.SellRefund)));
        Assert.That(hero.Stats.Get(StatId.MaxHealth), Is.EqualTo(600f));
        Assert.That(hero.Health, Is.EqualTo(600f), "health comes down with max health");
        Assert.That(hero.Regalia.Count, Is.EqualTo(0));
    }

    [Test]
    public void Shopping_is_deterministic_and_allocation_free()
    {
        ulong Play()
        {
            SetUp();
            Unit hero = Hero(_base);
            GiveGold(hero, 100000);
            long allocated = 0;
            string[] cycle = { "regalia.iron_band", "regalia.quick_gauntlet", "regalia.kingsbane" };
            for (int i = 0; i < 60; i++)
            {
                if (i % 4 == 3) _world.Commands.Enqueue(Command.Sell(hero.Id, 0));
                else _world.Commands.Enqueue(Command.Buy(hero.Id, Index(cycle[i % 4])));
                long before = GC.GetAllocatedBytesForCurrentThread();
                _match.Step();
                if (i > 4) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Assert.That(allocated, Is.EqualTo(0));
            return new StateHasher().Hash(_world);
        }

        ulong first = Play();
        ulong second = Play();
        Assert.That(second, Is.EqualTo(first));
    }
}
