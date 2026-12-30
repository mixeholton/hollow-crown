using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;
using NUnit.Framework;

namespace HollowCrown.Sim.Tests.Client;

/// <summary>M6 HUD (c): the shop as the player sees it, from snapshots alone.</summary>
public class OwnShopTests
{
    /// <summary>The standard content with gold coming in fast from the start, so every purse comes up.</summary>
    private static readonly GameContent Rich = GameContent.Load(path => path == "economy/economy.json"
        ? MatchFactoryTests.Read(path).Replace("\"passiveGoldPerSecond\": 3", "\"passiveGoldPerSecond\": 60").Replace("\"passiveGoldFromSeconds\": 90", "\"passiveGoldFromSeconds\": 0")
        : MatchFactoryTests.Read(path));
    private static readonly WireContent Wire = new WireContent(Rich);

    private sealed class Rig
    {
        public readonly MatchSession Session = MatchFactory.Create(Rich, MatchConfig.Standard(1, 3));
        public readonly OwnHud Hud = new OwnHud(Rich, Wire);
        private readonly Snapshot _snapshot = new Snapshot();

        public Unit Me => Session.Team1[0];
        public World World => Session.World;
        public OwnShop Shop => Hud.Shop;

        public void Step(int ticks = 1)
        {
            for (int t = 0; t < ticks; t++) Session.Match.Step();
            Show();
        }

        public void Show()
        {
            _snapshot.Capture(World, Me.Team, Wire);
            Assert.That(Hud.Update(_snapshot, Me.Id), Is.True);
        }

        public bool Buy(string id) => World.Shop!.TryBuy(World, Me, Rich.Regalia.Get(id).Index);
    }

    /// <summary>
    /// Thousands of purchases and sales tried on the server at random, in base, on the lane and fallen, with purses
    /// and slots of every kind: each goes through exactly when the shop said it would, for the gold it said.
    /// </summary>
    [Test]
    public void The_server_sells_and_buys_back_exactly_what_the_shop_says_for_what_it_says()
    {
        var rig = new Rig();
        var random = new Random(7);
        int bought = 0, sold = 0, away = 0, poor = 0, begun = 0, full = 0, parts = 0, fallen = 0, twice = 0, shod = 0, young = 0, drunk = 0, handed = 0, draughts = 0, laden = 0, devices = 0;
        rig.Step();
        for (int round = 0; round < 3_000; round++)
        {
            if (round == 1_500) EconomySystem.GrantExperience(rig.Me, Progression.TotalExperienceFor(9));
            rig.Step(random.Next(1, 30));
            if (round % 40 == 0) rig.World.Commands.Enqueue(Command.Move(rig.Me.Id, round % 80 == 0 ? new Vec2(26f, 60f) : rig.Me.RespawnPoint));
            if (round % 300 == 299) rig.World.Combat.Deal(null, rig.Me, DamageType.True, 1e7f);
            float edge = Vec2.Distance(rig.Me.Position, rig.World.Shop!.ShopOf(rig.Me.Team)) - Rich.Regalia.ShopRange;
            if (MathF.Abs(edge) < 0.02f && !rig.Me.IsDead) continue; // the wire rounds the place to the centimetre
            rig.Show();
            Assert.That(rig.Shop.IsOpen, Is.EqualTo(rig.World.Shop.CanShop(rig.Me)));
            if (!rig.Shop.IsOpen) away++;
            if (rig.Me.IsDead) fallen++;
            int gold = rig.Me.Gold;
            if (random.Next(5) == 0)
            {
                int slot = random.Next(Inventory.Slots), pays = rig.Shop.SellPrice(slot);
                bool holds = rig.Me.Regalia[slot] != null;
                Assert.That(pays > 0, Is.EqualTo(holds));
                bool did = rig.World.Shop.TrySell(rig.Me, slot);
                Assert.That(did, Is.EqualTo(holds && rig.Shop.IsOpen));
                Assert.That(rig.Me.Gold - gold, Is.EqualTo(did ? pays : 0));
                if (did) sold++;
                continue;
            }
            // Now and then one it holds already, which is hardly ever drawn else.
            ShopOffer offer = rig.Shop[random.Next(8) == 0 && rig.Me.Regalia[random.Next(Inventory.Slots)] is RegaliaDefinition mine ? mine.Index : random.Next(rig.Shop.Count)];
            RegaliaDefinition?[] before = Enumerable.Range(0, Inventory.Slots).Select(s => rig.Me.Regalia[s]).ToArray();
            var begins = rig.Shop.PartsOf(offer.Definition.Index).ToArray();
            bool went = rig.World.Shop.TryBuy(rig.World, rig.Me, offer.Definition.Index);
            string at = $"round {round}: {offer.Definition.Id} for {offer.Price} of {gold}";
            Assert.That(went, Is.EqualTo(offer.Sells), at);
            Assert.That(begins.Length > 0, Is.EqualTo(offer.PartsPrice > 0), at);
            Assert.That(offer.CanBuy, Is.EqualTo(rig.Shop.IsOpen && offer.Affordable && offer.Refusal == ShopRefusal.None), at);
            Assert.That(gold - rig.Me.Gold, Is.EqualTo(!went ? 0 : offer.CanBuy ? offer.Price : offer.PartsPrice), at);
            if (!offer.Affordable) poor++;
            if (offer.Refusal == ShopRefusal.NoRoom) full++;
            if (offer.Refusal == ShopRefusal.HasIt && offer.Affordable) twice++;
            if (offer.Refusal == ShopRefusal.WearsBoots) shod++;
            if (offer.Refusal == ShopRefusal.LevelTooLow) young++;
            if (offer.Refusal == ShopRefusal.StillDrunk) drunk++;
            if (offer.Refusal == ShopRefusal.CarriesEnough) laden++;
            if (round % 100 == 0) rig.World.Commands.Enqueue(Command.Cast(rig.Me.Id, DeviceCatalogue.FirstSlot + round / 100 % 2, rig.Me.Position));
            if (!went) continue;
            if (!offer.CanBuy)
            {
                begun++;
                Assert.That(rig.Me.Regalia.Holds(Rich.Regalia[begins[^1]]), Is.True, at);
                continue;
            }
            bought++;
            if (offer.Definition.Kind == RegaliaKind.Draught)
            {
                draughts++;
                Assert.That(rig.Me.Regalia.Draught, Is.SameAs(offer.Definition), at);
                Assert.That(Enumerable.Range(0, Inventory.Slots).Select(s => rig.Me.Regalia[s]), Is.EqualTo(before), at);
                continue;
            }
            if (offer.Definition.Device is DeviceDefinition device)
            {
                devices++;
                Assert.That(rig.Me.Abilities[device.Slot].Rank, Is.EqualTo(rig.Hud.Carried(device) + 1), at);
                Assert.That(Enumerable.Range(0, Inventory.Slots).Select(s => rig.Me.Regalia[s]), Is.EqualTo(before), at);
                continue;
            }
            if (offer.UsedSlots != 0) parts++;
            if (offer.HandedIn >= 0) handed++;
            int got = 0;
            for (int s = 0; s < Inventory.Slots; s++)
            {
                bool used = (offer.UsedSlots & (1 << s)) != 0 || s == offer.HandedIn;
                if (rig.Me.Regalia[s] == offer.Definition && before[s] != offer.Definition) got++;
                else Assert.That(rig.Me.Regalia[s], Is.SameAs(used ? null : before[s]), $"{at}, slot {s}");
            }
            Assert.That(got, Is.EqualTo(1), at);
        }
        TestContext.Progress.WriteLine($"bought {bought}, begun {begun} ({parts} with parts), sold {sold}; away {away}, fallen {fallen}, too dear {poor}, no room {full}, a second of one {twice}, boots {shod}, too young {young}, drunk {drunk}, handed in {handed}, draughts {draughts}");
        Assert.That(new[] { bought, begun, sold, away, poor, full, parts, fallen, twice, shod, young, drunk, handed }, Has.All.GreaterThan(20));
        Assert.That((laden > 20, devices > 10), Is.EqualTo((true, true)), $"{laden}, {devices}");
        Assert.That(draughts, Is.GreaterThan(2), "there is time for few");
    }

    [Test]
    public void The_parts_owned_come_off_the_price()
    {
        var rig = new Rig();
        rig.Step(60 * 30);
        int scepter = Rich.Regalia.Get("regalia.ashen_scepter").Index;
        Assert.That((rig.Shop[scepter].Price, rig.Shop[scepter].UsedSlots), Is.EqualTo((1250, 0)));
        Assert.That(rig.Buy("regalia.ember_shard"), Is.True);
        rig.Show();
        Assert.That((rig.Shop[scepter].Price, rig.Shop[scepter].UsedSlots), Is.EqualTo((815, 0b1)));
        Assert.That(rig.Buy("regalia.ward_plate"), Is.True);
        Assert.That(rig.Buy("regalia.ember_shard"), Is.True);
        rig.Show();
        Assert.That((rig.Shop[scepter].Price, rig.Shop[scepter].UsedSlots), Is.EqualTo((380, 0b101)));
        Assert.That(rig.Shop.SellPrice(1), Is.EqualTo(210));
        Assert.That(rig.Shop.SellPrice(3), Is.Zero);
    }

    /// <summary>The button says what it takes back, only where the shop is open, and as soon as the server has it.</summary>
    [Test]
    public void It_names_what_can_be_undone()
    {
        var rig = new Rig();
        rig.Step(60 * 30);
        Assert.That((rig.Shop.Undoes, ShopText.Undo(rig.Shop)), Is.EqualTo(((RegaliaDefinition?)null, "")));
        Assert.That(rig.Buy("regalia.ember_shard"), Is.True);
        rig.Show();
        Assert.That((rig.Shop.Undoes, rig.Shop.UndoesSale, ShopText.Undo(rig.Shop)), Is.EqualTo((Rich.Regalia.Get("regalia.ember_shard"), false, "Undo: Ember Shard bought")));
        Assert.That(rig.World.Shop!.TrySell(rig.Me, 0), Is.True);
        rig.Show();
        Assert.That((rig.Shop.UndoesSale, ShopText.Undo(rig.Shop)), Is.EqualTo((true, "Undo: Ember Shard sold")));
        typeof(Unit).GetProperty(nameof(Unit.Gold))!.SetValue(rig.Me, 700);
        Assert.That(rig.Buy("regalia.regicide"), Is.True);
        rig.Show();
        Assert.That((rig.Shop.UndoesParts, ShopText.Undo(rig.Shop)), Is.EqualTo((true, "Undo: parts of Regicide bought")));
        rig.Me.Position = new Vec2(60f, 64f);
        rig.Show();
        Assert.That((rig.Shop.Undoes, rig.Shop.UndoesSale, ShopText.Undo(rig.Shop)), Is.EqualTo(((RegaliaDefinition?)null, false, "")), "away from the shop, a moment before the server forgets it");
        rig.Step();
        Assert.That(rig.World.Shop.TryUndo(rig.Me), Is.False);
    }

    [Test]
    public void Exactly_the_price_is_enough()
    {
        var rig = new Rig();
        for (int t = 0; t < 60 * 30 && rig.Me.Gold != 1100; t++) rig.Step(); // 500 at first, 60 a second
        ShopOffer mantle = rig.Shop[Rich.Regalia.Get("regalia.gaolers_mantle").Index];
        Assert.That((rig.Me.Gold, mantle.Price, mantle.CanBuy), Is.EqualTo((1100, 1100, true)));
        Assert.That(rig.Buy("regalia.gaolers_mantle"), Is.True);
        Assert.That(rig.Me.Gold, Is.Zero);
    }

    [Test]
    public void Without_a_Claimant_it_is_shut_and_tells_full_prices()
    {
        var rig = new Rig();
        void Shut()
        {
            Assert.That(rig.Shop.IsOpen, Is.False);
            Assert.That(rig.Shop.Count, Is.EqualTo(Rich.Regalia.Count));
            for (int i = 0; i < rig.Shop.Count; i++)
            {
                ShopOffer o = rig.Shop[i];
                Assert.That((o.Definition, o.Price, o.UsedSlots), Is.EqualTo((Rich.Regalia[i], Rich.Regalia[i].Cost, 0)));
                Assert.That((o.Affordable, o.CanBuy, o.HandedIn), Is.EqualTo((false, false, -1)));
            }
            for (int s = 0; s < Inventory.Slots; s++) Assert.That(rig.Shop.SellPrice(s), Is.Zero);
        }
        Shut();
        rig.Step(10);
        Assert.That(rig.Buy("regalia.iron_band"), Is.True);
        rig.Show();
        Assert.That((rig.Shop.IsOpen, rig.Shop.SellPrice(0)), Is.EqualTo((true, 280)));
        Assert.That(rig.Hud.Update(new Snapshot(), rig.Me.Id), Is.False);
        Shut();
    }

    [TestCase("regalia.kingsbane", "+30 attack damage\n+25% attack speed")]
    [TestCase("regalia.quick_gauntlet", "+12% attack speed")]
    [TestCase("regalia.courier_greaves", "+0.8 move speed\n+15% attack speed")]
    [TestCase("regalia.abbey_chalice", "+2 mana regeneration\n+2.5 health regeneration")]
    [TestCase("regalia.mourning_rosary", "+350 max health\n+25 ability haste\n+3 mana regeneration\n+2.5 health regeneration")]
    [TestCase("regalia.gaolers_mantle", "+35 armor\n+250 max health")]
    [TestCase("regalia.skinning_knife", "+25% damage to monsters\n10% of it back as health\n+1 mana regeneration\nmonsters are worth 50% more gold and experience to you")]
    public void What_a_piece_gives(string id, string text) => Assert.That(HudText.Stats(Rich.Regalia.Get(id)), Is.EqualTo(text));

    [TestCase("notched_axe", -1, "Grows by 0.5 attack damage with every Levy or monster you strike down, up to 60 times.")]
    [TestCase("notched_axe", 1, "Grows by 0.5 attack damage with every Levy or monster you strike down, up to 60 times.\nSo far 1 time: +0.5 attack damage.")]
    [TestCase("black_ledger", 0, "Grows by 6 ability power with every enemy Claimant you fell or help to fell, up to 10 times.\nSo far 0 times.")]
    [TestCase("lasting_taper", 3, "Grows by 4 ability power, 20 max mana and 15 max health every minute you hold it, up to 10 times.\nSo far 3 times: +12 ability power, +60 max mana and +45 max health.")]
    [TestCase("boar_spear", 2, "Grows by 1.5 attack damage with every camp you clear or help to clear, up to 20 times.\nSo far 2 times: +3 attack damage.")]
    [TestCase("iron_band", 0, "")]
    public void How_a_piece_grows(string id, int grown, string text) =>
        Assert.That(HudText.Growth(Rich.Regalia.Get("regalia." + id), grown), Is.EqualTo(text));

    [TestCase("butchers_cleaver", "12% of what your attacks take comes back as health")]
    [TestCase("crimson_chalice", "12% of what your abilities take comes back as health")]
    [TestCase("rusted_saw", "whoever you harm is healed 40% less for 3 s")]
    [TestCase("briar_mail", "whoever strikes you is healed 40% less for 3 s")]
    [TestCase("paschal_candle", "+15% ability power")]
    [TestCase("travellers_cloak", "after 6 s in which nobody strikes you, 2% of your max health comes back each second")]
    [TestCase("last_ember", "below 30% health 30% of your max health comes back over 4 s, once in 75 s whatever you hold")]
    public void What_heals_says_when_and_how_much(string id, string text) =>
        Assert.That(HudText.Stats(Rich.Regalia.Get("regalia." + id)).Split('\n')[^1], Is.EqualTo(text));

    [TestCase("butchers_cleaver", "Attack, Life steal, Health")]
    [TestCase("briar_mail", "Anti-healing, Health, Armor, Healing")]
    [TestCase("twin_stilettos", "Attack, Attack speed, Speed")]
    [TestCase("pilgrims_almanac", "Power, Grows, Health, Haste, Mana")]
    [TestCase("silver_snuffer", "Power, Pierce, Haste")]
    [TestCase("dungeon_plate", "Health, Armor, Healing")]
    [TestCase("watch_candle", "")]
    public void A_piece_says_all_it_is_for(string id, string text) => Assert.That(ShopText.Uses(Rich.Regalia.Get("regalia." + id)), Is.EqualTo(text));

    [Test]
    public void A_hide_says_how_it_grows() =>
        Assert.That(HudText.Growth(Rich.Regalia.Get("regalia.patchwork_hide")), Is.EqualTo("Grows by 10 max health each time you and an enemy Claimant trade blows, once in 8 s, up to 40 times."));

    /// <summary>The owner's note of 2026-12-29: better visible in the shop what is yours and what is next.</summary>
    [Test]
    public void The_shelf_says_what_is_yours_what_is_next_and_what_to_buy_for_it()
    {
        var rig = new Rig();
        rig.Step();
        string Badge(string id) => ShopText.Badge(rig.Hud, Rich.Regalia.Get("regalia." + id));
        void Purse(int gold)
        {
            typeof(Unit).GetProperty(nameof(Unit.Gold))!.SetValue(rig.Me, gold);
            rig.Show();
        }
        BuildAdvice build = rig.Hud.Advice.Build;
        RegaliaDefinition goal = build[0], part = goal.Components[0];
        Purse(0);
        Assert.That((ShopText.Badge(rig.Hud, goal), ShopText.Badge(rig.Hud, build[5]), Badge("travellers_cloak"), rig.Hud.Advice.Next), Is.EqualTo(("next", "", "", -1)), "nothing to be had yet");
        Purse(part.Cost);
        Assert.That((ShopText.Badge(rig.Hud, goal), ShopText.Badge(rig.Hud, part), rig.Hud.Advice.Next), Is.EqualTo(("next", "buy now", part.Index)));
        Assert.That(rig.Buy(part.Id), Is.True);
        rig.Show();
        Assert.That((ShopText.Badge(rig.Hud, part), ShopText.Held(rig.Hud, part), ShopText.Held(rig.Hud, goal)), Is.EqualTo(("", 1, 0)), "a tick says it");
        Assert.That(rig.Hud.Advice.Choices.Count, Is.EqualTo(2));
        for (int i = 0; i < 2; i++) Assert.That((ShopText.Badge(rig.Hud, rig.Hud.Advice.Choices[i].Piece), ShopText.ChoiceOf(rig.Hud, rig.Hud.Advice.Choices[i].Piece)), Is.EqualTo(("or", i)));
        Purse(goal.Cost);
        Assert.That(ShopText.Badge(rig.Hud, goal), Is.EqualTo("next"), "the whole of it is the next, bought or begun");
        Assert.That(rig.Buy(goal.Id), Is.True);
        rig.Show();
        Assert.That((ShopText.Badge(rig.Hud, goal), ShopText.Held(rig.Hud, goal)), Is.EqualTo(("", 1)));

        // A piece made of two of a kind: the second is said to be one.
        RegaliaDefinition? twice = null;
        for (int round = 0; round < 12 && twice == null; round++)
        {
            goal = build[rig.Hud.Advice.Goal];
            Purse(450);
            int next = rig.Hud.Advice.Next;
            if (next < 0) break;
            RegaliaDefinition piece = Rich.Regalia[next];
            int held = ShopText.Held(rig.Hud, piece);
            Assert.That(ShopText.Badge(rig.Hud, piece), Is.EqualTo(piece == goal ? "next" : held == 0 ? "buy now" : held == 1 ? "buy 2nd" : "buy 3rd"));
            Assert.That(rig.Buy(piece.Id), Is.True);
            rig.Show();
            if (held > 0) Assert.That(ShopText.Badge(rig.Hud, twice = piece), Does.Match("^(x[23]|buy 3rd)$"));
        }
        Assert.That(twice, Is.Not.Null);
    }

    [Test]
    public void How_far_the_next_piece_is_counts_its_parts_and_the_purse()
    {
        var rig = new Rig();
        rig.Step();
        void Purse(int gold)
        {
            typeof(Unit).GetProperty(nameof(Unit.Gold))!.SetValue(rig.Me, gold);
            rig.Show();
        }
        RegaliaDefinition goal = rig.Hud.Advice.Build[0], part = goal.Components[0];
        Purse(100);
        NextPiece next = rig.Hud.Next;
        Assert.That((next.Definition, next.Cost, next.InParts, next.InGold, next.Left, next.IsReady), Is.EqualTo((goal, goal.Cost, 0, 100, goal.Cost - 100, false)));
        Assert.That(next.Words(), Is.EqualTo($"It costs {goal.Cost} gold, 100 is in your purse: {goal.Cost - 100} more."));
        Purse(part.Cost + 50);
        Assert.That(rig.Buy(part.Id), Is.True);
        rig.Show();
        next = rig.Hud.Next;
        Assert.That((next.InParts, next.InGold, next.Left), Is.EqualTo((part.Cost, 50, goal.Cost - part.Cost - 50)));
        Assert.That((next.PartsShare, next.Share), Is.EqualTo((part.Cost / (float)goal.Cost, (part.Cost + 50) / (float)goal.Cost)));
        Assert.That(next.Words(), Is.EqualTo($"{part.Cost} of its {goal.Cost} gold is paid in what you hold, 50 is in your purse: {next.Left} more."));
        Purse(goal.Cost - part.Cost - 1);
        Assert.That((rig.Hud.Next.IsReady, rig.Hud.Next.Left), Is.EqualTo((false, 1)));
        Purse(goal.Cost * 3);
        next = rig.Hud.Next;
        Assert.That((next.IsReady, next.Left, next.Share, next.InGold), Is.EqualTo((true, 0, 1f, goal.Cost - part.Cost)), "no more than it takes");
        Assert.That(next.Words(), Does.EndWith("and the rest is in your purse: go and buy it."));

        Assert.That(rig.Hud.Update(new Snapshot(), rig.Me.Id), Is.False);
        Assert.That((rig.Hud.Next.Definition, rig.Hud.Next.Share, rig.Hud.Next.IsReady, rig.Hud.Next.Words()), Is.EqualTo(((RegaliaDefinition?)null, 0f, false, "")));
    }

    [Test]
    public void What_no_gold_buys_yet_is_nothing_to_save_up_for()
    {
        var rig = new Rig();
        rig.Step();
        BuildAdvice build = rig.Hud.Advice.Build;
        string[] own = build.Take(Inventory.Slots).Select(p => p.Id).ToArray();
        foreach (string id in own)
        {
            typeof(Unit).GetProperty(nameof(Unit.Gold))!.SetValue(rig.Me, 5000);
            Assert.That(rig.Buy(id), Is.True, id);
        }
        rig.Show();
        Assert.That((build[rig.Hud.Advice.Goal].Kind, rig.Hud.Shop[build[rig.Hud.Advice.Goal].Index].Refusal), Is.EqualTo((RegaliaKind.Draught, ShopRefusal.LevelTooLow)));
        Assert.That(rig.Hud.Next.Definition, Is.Null);
    }

    [Test]
    public void The_seconds_until_a_piece_heals_again_are_told()
    {
        var rig = new Rig();
        rig.Step();
        Assert.That(rig.Hud.RallySeconds, Is.Zero);
        typeof(Inventory).GetMethod("Rally", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(rig.Me.Regalia, new object[] { 0.3f, rig.World.Tick });
        rig.Step(30);
        Assert.That(rig.Hud.RallySeconds, Is.EqualTo(74f).Within(0.01f));
        rig.Hud.Update(new Snapshot(), rig.Me.Id);
        Assert.That(rig.Hud.RallySeconds, Is.Zero);
    }

    [Test]
    public void The_shop_says_what_a_piece_is_made_of_goes_into_whom_it_suits_and_why_not()
    {
        var rig = new Rig();
        rig.Step(100 * 30);
        string About(string id, int slot = -1) => ShopText.About(rig.Hud, Rich.Regalia.Get("regalia." + id), slot);
        Assert.That(About("mended_band"), Is.EqualTo("Healing\nGoes into Dungeon Plate, Royal Shroud, Hollow Heart, Abbey Chalice and Traveller's Cloak."));
        Assert.That(About("kingsbane"), Is.EqualTo("Attack, Attack speed\nGoes into Regicide."));
        RegaliaDefinition second = rig.Hud.Advice.Build[1];
        Assert.That(ShopText.About(rig.Hud, second), Does.Not.Contain("Best for you"), "one piece is the best now, not a list of them");
        Assert.That(ShopText.About(rig.Hud, rig.Hud.Advice.Build[0]), Does.Contain("Best for you now. " + AdviceText.Why(rig.Hud, 0)));
        Assert.That(ShopText.PlaceInBuild(rig.Hud, second), Is.EqualTo(1));
        Assert.That(ShopText.PlaceInBuild(rig.Hud, Rich.Regalia.Get("regalia.iron_band")), Is.EqualTo(-1));

        Assert.That(rig.Buy("regalia.pilgrim_boots") && rig.Buy("regalia.kingsbane") && rig.Buy("regalia.lasting_taper"), Is.True);
        rig.Show();
        Assert.That(About("kingsbane"), Does.EndWith("You have it already: one of each finished piece."));
        Assert.That(About("kingsbane", 1), Does.EndWith("Goes into Regicide."), "the one it holds");
        Assert.That(About("pilgrim_boots"), Does.EndWith("You wear boots already."));
        Assert.That(About("pilgrim_boots", 0), Does.Not.Contain("already"), "the pair it wears");
        Assert.That(About("lasting_taper", 2), Does.Contain("So far 0 times."));
        Assert.That(About("vigil_boots"), Does.Not.Contain("already"), "made of the pair it wears");
        foreach (string part in new[] { "iron_band", "iron_band", "iron_band" }) Assert.That(rig.Buy("regalia." + part), Is.True);
        rig.Show();
        Assert.That(About("ruby_heart"), Does.EndWith("No slot is free, and you hold nothing cheaper to hand in."));
        Assert.That(About("dungeon_plate"), Does.EndWith("Your Iron Band is handed in for 280 gold."));
        Assert.That(About("wrath_cordial"), Does.EndWith("Works for 3 minutes, even if you fall. One at a time.\nSold from level 9."));
        foreach (RegaliaKind kind in Enum.GetValues<RegaliaKind>()) Assert.That(ShopText.Shelf(kind), Does.Contain(": "));
    }

    [Test]
    public void It_says_what_a_press_buys_of_a_piece_out_of_reach()
    {
        var rig = new Rig();
        for (int t = 0; t < 60 * 30 && rig.Me.Gold < 740; t++) rig.Step();
        RegaliaDefinition regicide = Rich.Regalia.Get("regalia.regicide");
        ShopOffer offer = rig.Shop[regicide.Index];
        Assert.That((offer.CanBuy, offer.Sells, offer.PartsPrice), Is.EqualTo((false, true, 700)));
        Assert.That(ShopText.About(rig.Hud, regicide), Does.EndWith($"You are {2900 - rig.Me.Gold} gold short. Press to begin it: Iron Band and Quick Gauntlet for 700."));
        Assert.That(ShopText.About(rig.Hud, Rich.Regalia.Get("regalia.iron_band")), Does.Not.Contain("Press"), "one that can be had whole");
    }

    [Test]
    public void The_panel_knows_how_far_a_piece_has_grown_and_what_suits_its_Claimant()
    {
        var rig = new Rig();
        rig.Step(45 * 30);
        Assert.That(rig.Buy("regalia.lasting_taper"), Is.True);
        rig.Step(2 * 60 * 30 + 5);
        Assert.That((rig.Hud.Grown(0), rig.Hud.Grown(1)), Is.EqualTo((2, 0)));
        Assert.That(rig.Hud.Advice.Build, Has.Count.EqualTo(BuildAdvice.Most));
        Assert.That(rig.Hud.Update(new Snapshot(), rig.Me.Id), Is.False);
        Assert.That(rig.Hud.Grown(0), Is.Zero);
    }

    [Test]
    public void An_update_allocates_nothing()
    {
        var rig = new Rig();
        rig.Step(10);
        var snapshot = new Snapshot();
        snapshot.Capture(rig.World, rig.Me.Team, Wire);
        UnitId me = rig.Me.Id;
        for (int i = 0; i < 100; i++) rig.Hud.Update(snapshot, me);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1_000; i++) rig.Hud.Update(snapshot, me);
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }
}
