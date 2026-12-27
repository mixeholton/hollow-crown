using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Replays;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Items;

/// <summary>What was bought and sold in one visit to the shop can be undone, and nothing is won by it.</summary>
public class TradesTests
{
    /// <summary>Nobody is paid by the second, so that purses can be counted, and all start rich.</summary>
    private static readonly GameContent Content = GameContent.Load(path => path == "economy/economy.json"
        ? MatchFactoryTests.Read(path).Replace("\"passiveGoldPerSecond\": 2", "\"passiveGoldPerSecond\": 0").Replace("\"startingGold\": 500", "\"startingGold\": 9000")
        : MatchFactoryTests.Read(path));
    private const int Minute = 60 * SimInfo.TicksPerSecond;

    private MatchSession _s = null!;
    private Unit _me = null!;

    [SetUp]
    public void SetUp() => Begin(MatchConfig.Standard(3, 3));

    private void Begin(MatchConfig config)
    {
        _s = MatchFactory.Create(Content, config);
        _me = _s.Team1[0];
        _s.Match.Step();
        Assert.That(_me.Gold, Is.EqualTo(9000));
    }

    private bool Do(Command command)
    {
        long refused = _s.World.Commands.Rejected;
        _s.World.Commands.Enqueue(command);
        _s.Match.Step();
        return _s.World.Commands.Rejected == refused;
    }

    private static int Piece(string id) => Content.Regalia.Get("regalia." + id).Index;
    private bool Buy(string id) => Do(Command.Buy(_me.Id, Piece(id)));
    private bool Sell(int slot) => Do(Command.Sell(_me.Id, slot));
    private bool Undo() => Do(Command.Undo(_me.Id));
    private int Undoable => _me.Regalia.Trades?.Count ?? 0;

    /// <summary>All a trade can touch: the purse, each slot and every stat.</summary>
    private string State() => string.Join(" ", new[] { _me.Gold.ToString() }
        .Concat(Enumerable.Range(0, Inventory.Slots).Select(s => $"{_me.Regalia[s]?.Id}/{_me.Regalia.SourceAt(s).Value}/{_me.Regalia.Grown(s)}/{_me.Regalia.HeldSince(s)}"))
        .Concat(Enum.GetValues<StatId>().Select(s => _me.Stats.Get(s).ToString("0.000"))));

    [Test]
    public void A_piece_sold_comes_back_for_what_it_was_sold_for_and_one_bought_is_paid_back_in_full()
    {
        string bare = State();
        Assert.That(Undo(), Is.False, "nothing was traded yet");
        Assert.That(Buy("iron_band"), Is.True);
        string held = State();
        Assert.That((_me.Regalia.Trades!.Last!.Index, _me.Regalia.Trades.WasSale), Is.EqualTo((Piece("iron_band"), false)));
        Assert.That(Sell(0), Is.True);
        Assert.That((_me.Regalia.Trades.Last!.Index, _me.Regalia.Trades.WasSale), Is.EqualTo((Piece("iron_band"), true)));
        Assert.That(Undo(), Is.True);
        Assert.That(State(), Is.EqualTo(held));
        Assert.That(Undo(), Is.True, "then what was before it");
        Assert.That(State(), Is.EqualTo(bare));
        Assert.That((Undo(), _me.Regalia.Trades.Last, _me.Regalia.Trades.WasSale), Is.EqualTo((false, (RegaliaDefinition?)null, false)));
    }

    /// <summary>Purchases of every kind and sales at random, then all of them undone: every step back is where it was.</summary>
    [Test]
    public void Whatever_was_traded_each_step_back_is_exactly_where_it_was([Range(1, 6)] int seed)
    {
        var random = new Random(seed);
        EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(9));
        int swaps = 0, parts = 0, used = 0, undone = 0;
        for (int round = 0; round < 60; round++)
        {
            var before = new List<string>();
            Purse(round % 3 == 0 ? random.Next(300, 1500) : 9000);
            for (int i = 0; i < Trades.Most; i++)
            {
                string was = State();
                RegaliaDefinition piece = Content.Regalia[random.Next(Content.Regalia.Count)];
                int slot = random.Next(Inventory.Slots), count = Undoable;
                if (piece.Kind == RegaliaKind.Draught || piece.Device != null || count == Trades.Most) continue;
                Deal deal = _s.World.Shop!.DealFor(_me, piece, _s.World.Tick);
                if (!(random.Next(4) == 0 ? Sell(slot) : Buy(piece.Id.Substring("regalia.".Length))))
                {
                    Assert.That((State(), Undoable), Is.EqualTo((was, count)), "what is refused is not remembered");
                    continue;
                }
                before.Add(was);
                if (_me.Regalia.Trades!.WasSale) continue;
                if (deal.HandedIn >= 0) swaps++;
                if (deal.UsedSlots != 0) used++;
                if (_me.Regalia.Trades.Last != piece || !_me.Regalia.Holds(piece)) parts++;
            }
            int back = random.Next(before.Count + 1);
            for (int i = 0; i < back; i++, undone++)
            {
                Assert.That(Undo(), Is.True);
                Assert.That(State(), Is.EqualTo(before[^(i + 1)]), $"round {round}, step {i}");
            }
            Scratch();
        }
        TestContext.Out.WriteLine($"{undone} undone; {swaps} swaps, {used} with parts used up, {parts} begun");
        Assert.That(Math.Min(undone, Math.Min(swaps, used)), Is.GreaterThan(5), "every case came up");
    }

    [Test]
    public void Several_parts_bought_with_one_press_go_back_with_one_and_it_names_the_piece_they_are_for()
    {
        Purse(700);
        string before = State();
        int regicide = Piece("regicide");
        Assert.That(Do(Command.Buy(_me.Id, regicide)), Is.True);
        Assert.That((_me.Regalia.Holds(Content.Regalia[regicide]), _me.Regalia.Count, _me.Regalia.Trades!.Last!.Index, Undoable), Is.EqualTo((false, 2, regicide, 1)));
        Assert.That(Undo(), Is.True);
        Assert.That(State(), Is.EqualTo(before));

        Purse(Content.Regalia[Piece("iron_band")].Cost + 10);
        Assert.That(Do(Command.Buy(_me.Id, regicide)), Is.True);
        Assert.That((_me.Regalia.Count, _me.Regalia.Trades.Last!.Index), Is.EqualTo((1, _me.Regalia[0]!.Index)), "of one part alone it names the part");
    }

    private void Purse(int gold) => typeof(Unit).GetProperty(nameof(Unit.Gold))!.SetValue(_me, gold);

    /// <summary>A scratch given to a foe: it takes nothing from oneself.</summary>
    private void Scratch() => _s.World.Combat.Deal(_me, _s.Team2[0], DamageType.True, 0.001f);

    [Test]
    public void A_piece_that_had_grown_comes_back_as_grown_and_goes_on_growing_by_its_own_minutes()
    {
        Assert.That(Buy("lasting_taper"), Is.True);
        for (int t = 0; t < 2 * Minute + 10; t++) _s.Match.Step();
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(2));
        string grown = State();
        Assert.That(Sell(0), Is.True);
        Assert.That(Undo(), Is.True);
        Assert.That(State(), Is.EqualTo(grown));
        for (int t = 0; t < Minute; t++) _s.Match.Step();
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(3));
    }

    [Test]
    public void What_grew_beside_the_trade_keeps_what_it_grew()
    {
        Assert.That(Buy("lasting_taper") && Buy("iron_band"), Is.True);
        for (int t = 0; t < Minute; t++) _s.Match.Step();
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(1));
        Assert.That(Undo(), Is.True);
        Assert.That((_me.Regalia.Grown(0), _me.Regalia[1]), Is.EqualTo((1, (RegaliaDefinition?)null)));
    }

    /// <summary>Each of these has made something of the trade, or its gold is gone: from then on it stands.</summary>
    [TestCase("walked out")]
    [TestCase("cast")]
    [TestCase("struck")]
    [TestCase("was struck")]
    [TestCase("drank")]
    [TestCase("set to carry")]
    [TestCase("changed role")]
    public void It_stands_once_anything_has_come_of_it(string what)
    {
        if (what == "cast") _me = _s.Team1[1]; // Lady Vesper, whose first needs no target
        EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(9));
        Assert.That(Buy("iron_band"), Is.True);
        for (int t = 0; t < 30; t++) _s.Match.Step();
        Assert.That(Undoable, Is.EqualTo(1), "time alone takes nothing away");
        Vec2 home = _me.Position;
        switch (what)
        {
            case "walked out":
                _me.Position = new Vec2(60f, 64f);
                Assert.That(_s.World.Shop!.TryUndo(_me), Is.False, "nor out there before it is forgotten");
                _s.Match.Step();
                _me.Position = home;
                break;
            case "cast":
                Assert.That(Do(Command.LevelUp(_me.Id, 0)), Is.True);
                Assert.That(Undoable, Is.EqualTo(1), "a skill point is no use of it");
                _me.RestoreFullResource();
                Assert.That(Do(Command.Cast(_me.Id, 0, home + new Vec2(3f, 0f))), Is.True);
                for (int t = 0; t < 30 && _me.Abilities[0].IsReady(_s.World.Tick); t++) _s.Match.Step();
                Assert.That(_me.Abilities[0].IsReady(_s.World.Tick), Is.False, "it was cast");
                break;
            case "struck": _s.World.Combat.Deal(_me, _s.Team2[0], DamageType.True, 1f); break;
            case "was struck": _s.World.Combat.Deal(_s.Team2[0], _me, DamageType.True, 1f); break;
            case "drank": Assert.That(Buy("wrath_cordial"), Is.True); break;
            case "set to carry": Assert.That(Do(Command.Buy(_me.Id, Content.Regalia.All().First(p => p.Device != null).Index)), Is.True); break;
            default: Assert.That(Do(Command.Serve(_me.Id, _me.Calling == Sim.Claimants.ClaimantRole.Mid ? Sim.Claimants.ClaimantRole.Solo : Sim.Claimants.ClaimantRole.Mid)), Is.True); break;
        }
        Assert.That(Undoable, Is.Zero);
        int gold = _me.Gold;
        Assert.That((Undo(), _me.Gold, _me.Regalia[0]?.Index), Is.EqualTo((false, gold, Piece("iron_band"))));
    }

    [Test]
    public void The_fallen_may_undo_what_they_trade_but_not_what_they_had_before()
    {
        Assert.That(Buy("iron_band"), Is.True);
        _me.Position = new Vec2(60f, 64f);
        _s.World.Combat.Deal(_s.Team2[0], _me, DamageType.True, 1e6f);
        _s.Match.Step();
        Assert.That((_me.IsDead, Undoable), Is.EqualTo((true, 0)));
        Assert.That(Buy("ward_plate") && Undo(), Is.True);
        Assert.That((_me.Regalia[0]?.Index, _me.Regalia[1]), Is.EqualTo((Piece("iron_band"), (RegaliaDefinition?)null)));
        Assert.That(Undo(), Is.False);
    }

    [Test]
    public void Health_and_mana_never_stand_above_what_is_left_and_the_oldest_of_nine_is_forgotten()
    {
        for (int i = 0; i <= Trades.Most; i++) Assert.That(i % 2 == 0 ? Buy("ward_plate") : Sell(0), Is.True);
        Assert.That(Undoable, Is.EqualTo(Trades.Most));
        for (int i = 0; i < Trades.Most; i++) Assert.That(Undo(), Is.True);
        Assert.That((Undo(), _me.Regalia[0]?.Index, _me.Gold), Is.EqualTo((false, Piece("ward_plate"), 9000 - Content.Regalia[Piece("ward_plate")].Cost)), "the first of all stands");

        RegaliaDefinition stout = Content.Regalia.All().First(p => p.Kind == RegaliaKind.Guard && p.FlatStats.Contains(StatId.MaxHealth));
        float most = _me.Stats.Get(StatId.MaxHealth);
        Assert.That(Do(Command.Buy(_me.Id, stout.Index)), Is.True);
        _me.RestoreFullHealth();
        Assert.That(_me.Health, Is.GreaterThan(most));
        Assert.That(_s.World.Shop!.TryUndo(_me), Is.True);
        Assert.That((_me.Stats.Get(StatId.MaxHealth), _me.Health), Is.EqualTo((most, most)), "at once, not a tick later");
    }

    /// <summary>Gold gone some other way, which no rule does today, is not lent.</summary>
    [Test]
    public void A_sale_is_not_undone_without_the_gold_for_it()
    {
        Assert.That(Buy("iron_band") && Sell(0), Is.True);
        Purse(1);
        Assert.That((Undo(), _me.Gold, _me.Regalia[0], Undoable), Is.EqualTo((false, 1, (RegaliaDefinition?)null, 2)));
    }

    [Test]
    public void What_may_be_undone_is_part_of_the_state_and_costs_no_memory()
    {
        ulong Hash() => new StateHasher().Hash(_s.World);
        ulong none = Hash();
        Unit other = _s.Team1[1];
        void Remember(RegaliaDefinition piece, bool sale) => typeof(Trades).GetMethod("Begin", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(
            typeof(Inventory).GetMethod("KeepTrades", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(other.Regalia, null), new object[] { other.Regalia, piece, sale });
        Remember(Content.Regalia[1], false);
        ulong bought = Hash();
        Assert.That(bought, Is.Not.EqualTo(none));
        typeof(Trades).GetMethod("Forget", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(other.Regalia.Trades, null);
        Assert.That(Hash(), Is.EqualTo(none));
        Remember(Content.Regalia[1], true);
        Assert.That(Hash(), Is.Not.EqualTo(bought), "a sale is not a purchase");

        Shop shop = _s.World.Shop!;
        int band = Piece("iron_band");
        void Round()
        {
            for (int i = 0; i < 20; i++)
            {
                shop.TryBuy(_s.World, _me, band);
                shop.TrySell(_me, 0);
                shop.TryUndo(_me);
                shop.TryUndo(_me);
            }
        }
        Round();
        long before = GC.GetAllocatedBytesForCurrentThread();
        Round();
        Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);
    }
}

internal static class CatalogueLists
{
    public static IEnumerable<RegaliaDefinition> All(this RegaliaCatalogue catalogue)
    {
        for (int i = 0; i < catalogue.Count; i++) yield return catalogue[i];
    }
}
