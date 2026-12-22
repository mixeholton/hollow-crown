using System;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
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
        ? MatchFactoryTests.Read(path).Replace("\"passiveGoldPerSecond\": 2", "\"passiveGoldPerSecond\": 60").Replace("\"passiveGoldFromSeconds\": 90", "\"passiveGoldFromSeconds\": 0")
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
        int bought = 0, sold = 0, away = 0, poor = 0, full = 0, parts = 0, fallen = 0;
        rig.Step();
        for (int round = 0; round < 2_000; round++)
        {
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
            ShopOffer offer = rig.Shop[random.Next(rig.Shop.Count)];
            RegaliaDefinition?[] before = Enumerable.Range(0, Inventory.Slots).Select(s => rig.Me.Regalia[s]).ToArray();
            bool went = rig.World.Shop.TryBuy(rig.World, rig.Me, offer.Definition.Index);
            string at = $"round {round}: {offer.Definition.Id} for {offer.Price} of {gold}";
            Assert.That(went, Is.EqualTo(offer.CanBuy), at);
            Assert.That(offer.CanBuy, Is.EqualTo(rig.Shop.IsOpen && offer.Affordable && offer.HasRoom), at);
            Assert.That(gold - rig.Me.Gold, Is.EqualTo(went ? offer.Price : 0), at);
            if (!offer.Affordable) poor++;
            if (!offer.HasRoom) full++;
            if (!went) continue;
            bought++;
            if (offer.UsedSlots == 0) continue;
            parts++;
            int got = 0;
            for (int s = 0; s < Inventory.Slots; s++)
            {
                bool used = (offer.UsedSlots & (1 << s)) != 0;
                if (rig.Me.Regalia[s] == offer.Definition && before[s] != offer.Definition) got++;
                else Assert.That(rig.Me.Regalia[s], Is.SameAs(used ? null : before[s]), $"{at}, slot {s}");
            }
            Assert.That(got, Is.EqualTo(1), at);
        }
        TestContext.Progress.WriteLine($"bought {bought} ({parts} with parts), sold {sold}; away {away}, fallen {fallen}, too dear {poor}, no room {full}");
        Assert.That(new[] { bought, sold, away, poor, full, parts, fallen }, Has.All.GreaterThan(20));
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
                Assert.That(o.Affordable || o.HasRoom || o.CanBuy, Is.False);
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
    [TestCase("regalia.courier_greaves", "+0.8 move speed\n+10% attack speed")]
    [TestCase("regalia.gaolers_mantle", "+35 armor\n+250 max health")]
    public void What_a_piece_gives(string id, string text) => Assert.That(HudText.Stats(Rich.Regalia.Get(id)), Is.EqualTo(text));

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
