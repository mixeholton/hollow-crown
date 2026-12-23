using System;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Items;

/// <summary>Draughts: drunk where they are bought, at work for a time, no slot needed.</summary>
public class DraughtTests
{
    private const int Second = SimInfo.TicksPerSecond;
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly RegaliaDefinition Stout = Content.Regalia.Get("regalia.gaolers_stout"), Wrath = Content.Regalia.Get("regalia.wrath_cordial");

    private MatchSession _s = null!;
    private Unit _me = null!;

    [SetUp]
    public void SetUp()
    {
        _s = MatchFactory.Create(Content, MatchConfig.Standard(1, 3));
        _me = _s.Team1[0];
        EconomySystem.GrantExperience(_me, Progression.TotalExperienceFor(9));
        Unit purse = _s.World.Units.Spawn(TeamId.Team2, _me.Position + new Vec2(1f, 0f), 0.3f);
        purse.Stats.SetBase(StatId.MaxHealth, 10f);
        purse.RestoreFullHealth();
        purse.GoldBounty = 20000;
        _s.World.Combat.Deal(_me, purse, DamageType.True, 1e5f);
        Step();
    }

    private void Step(int ticks = 1)
    {
        for (int t = 0; t < ticks; t++) _s.Match.Step();
    }

    private bool Drink(RegaliaDefinition draught) => _s.World.Shop!.TryBuy(_s.World, _me, draught.Index);
    private float Stat(StatId stat) => _me.Stats.Get(stat);

    [Test]
    public void It_works_for_its_time_to_the_tick_and_leaves_nothing_behind()
    {
        float health = Stat(StatId.MaxHealth), armor = Stat(StatId.Armor);
        _me.RestoreFullHealth();
        int gold = _me.Gold;
        Assert.That(Drink(Stout), Is.True);
        Assert.That((gold - _me.Gold, _me.Regalia.Count, _me.Regalia.Draught), Is.EqualTo((Stout.Cost, 0, Stout)));
        Assert.That((Stat(StatId.MaxHealth), Stat(StatId.Armor)), Is.EqualTo((health + 300f, armor + 20f)));
        _me.RestoreFullHealth();
        Step(Stout.LastsTicks - 1);
        Assert.That(_me.Regalia.DraughtTicks(_s.World.Tick), Is.EqualTo(1));
        Assert.That(Stat(StatId.MaxHealth), Is.EqualTo(health + 300f));
        Step(2);
        Assert.That((Stat(StatId.MaxHealth), Stat(StatId.Armor), _me.Regalia.Draught), Is.EqualTo((health, armor, (RegaliaDefinition?)null)));
        Assert.That(_me.Health, Is.LessThanOrEqualTo(health), "health comes down with it");
    }

    [Test]
    public void One_at_a_time_and_the_next_only_in_the_last_minute()
    {
        float damage = Stat(StatId.AttackDamage), health = Stat(StatId.MaxHealth);
        Assert.That(Drink(Stout), Is.True);
        int gold = _me.Gold;
        Assert.That(Drink(Stout) || Drink(Wrath), Is.False);
        Step(Stout.LastsTicks - Deal.DrinkAgainTicks - 1);
        Assert.That(Drink(Wrath), Is.False, "a tick too soon");
        Step();
        Assert.That(_me.Gold, Is.GreaterThanOrEqualTo(gold), "nothing was paid for nothing");
        Assert.That(Drink(Wrath), Is.True);
        Assert.That((Stat(StatId.AttackDamage), Stat(StatId.MaxHealth)), Is.EqualTo((damage + 30f, health)), "in the place of the last");
        Assert.That(_me.Regalia.DraughtTicks(_s.World.Tick), Is.EqualTo(Wrath.LastsTicks), "from now, not on top");
    }

    [Test]
    public void It_needs_the_level_and_the_shop_but_no_slot_and_outlasts_a_fall()
    {
        Unit young = _s.Team2[0];
        Deal early = _s.World.Shop!.DealFor(young, Stout, _s.World.Tick);
        Assert.That(early.Refusal, Is.EqualTo(ShopRefusal.LevelTooLow));
        EconomySystem.GrantExperience(young, Progression.TotalExperienceFor(Stout.FromLevel));
        Assert.That(_s.World.Shop.DealFor(young, Stout, _s.World.Tick).Refusal, Is.EqualTo(ShopRefusal.None), "at just that level");

        for (int s = 0; s < Inventory.Slots; s++) Assert.That(_s.World.Shop.TryBuy(_s.World, _me, Content.Regalia.Get("regalia.ruby_heart").Index), Is.True);
        Vec2 home = _me.Position;
        _me.Position = new Vec2(80f, 55f);
        Assert.That(Drink(Stout), Is.False, "far from the fountain");
        _me.Position = home;
        Assert.That(Drink(Stout), Is.True, "all six slots full");
        Assert.That(_me.Regalia.Count, Is.EqualTo(6));
        float health = Stat(StatId.MaxHealth);
        _s.World.Combat.Deal(null, _me, DamageType.True, 1e6f);
        for (int t = 0; t < 90 * Second && (t < 5 || _me.IsDead); t++) Step();
        Assert.That((_me.IsDead, _me.Regalia.Draught, Stat(StatId.MaxHealth)), Is.EqualTo((false, Stout, health)));
    }

    [Test]
    public void It_is_part_of_the_state_and_its_owner_is_told_whole_and_by_changes()
    {
        var wire = new WireContent(Content);
        ulong hash = new StateHasher().Hash(_s.World);
        Snapshot before = Snap(wire);
        Assert.That((Mine(before).Draught, Mine(before).DraughtTicks), Is.EqualTo((0, 0)));
        Assert.That(Drink(Wrath), Is.True);
        Assert.That(new StateHasher().Hash(_s.World), Is.Not.EqualTo(hash));
        Step(3);
        Snapshot under = Snap(wire);
        Assert.That((Mine(under).Draught, Mine(under).DraughtTicks), Is.EqualTo((Wrath.Index + 1, Wrath.LastsTicks - 3)));
        Assert.That(Whole(under, wire).ContentEquals(under), Is.True);
        Assert.That(Changes(under, before, wire).ContentEquals(under), Is.True);
        Step(30);
        Snapshot later = Snap(wire);
        Assert.That(Mine(Changes(later, under, wire)).DraughtTicks, Is.EqualTo(Wrath.LastsTicks - 33), "counted down without a word");
        Step(Wrath.LastsTicks - 33);
        Snapshot over = Snap(wire);
        Assert.That((Mine(over).Draught, Mine(over).DraughtTicks), Is.EqualTo((0, 0)), "at its last tick there is none to tell of");
        Assert.That(Changes(over, later, wire).ContentEquals(over), Is.True);
    }

    [Test]
    public void Under_a_draught_a_tick_allocates_nothing()
    {
        Assert.That(Drink(Wrath), Is.True);
        Step(100);
        long least = long.MaxValue;
        for (int i = 0; i < 20; i++)
        {
            long before = GC.GetAllocatedBytesForCurrentThread();
            Step();
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.That(least, Is.Zero);
    }

    [Test]
    public void Bad_draughts_are_told_all_at_once()
    {
        const string json = """
        { "schema": 2, "shop": { "range": 9, "sellRefund": 0.7 },
          "regalia": [
            { "id": "k", "kind": "blade", "cost": 100, "lastsSeconds": 5, "fromLevel": 99 },
            { "id": "a", "kind": "draught", "cost": 100 },
            { "id": "b", "kind": "draught", "cost": 100, "lastsSeconds": 9, "buildsFrom": ["k"] },
            { "id": "c", "kind": "draught", "cost": 100, "lastsSeconds": 9 }
          ],
          "builds": { "mage": ["k", "c"], "tank": ["c", "k"] } }
        """;
        string all = string.Join("\n", Assert.Throws<ContentException>(() => RegaliaCatalogue.Load(json))!.Errors);
        foreach (string said in new[] { "only a draught", "fromLevel must be from 0 to", "a draught needs lastsSeconds", "has no parts", "tank: 'k' cannot be held" }) Assert.That(all, Does.Contain(said));
        Assert.That(all, Does.Not.Contain("mage"), "a draught may close a build");
    }

    private Snapshot Snap(WireContent wire)
    {
        var snapshot = new Snapshot();
        snapshot.Capture(_s.World, TeamId.Team1, wire);
        return snapshot;
    }

    private static Snapshot Whole(Snapshot s, WireContent wire)
    {
        var bytes = new byte[1 << 16];
        var w = new BitWriter(bytes);
        s.Write(w);
        var read = new Snapshot();
        Assert.That(read.TryRead(new BitReader(bytes, w.ByteCount), wire), Is.True);
        return read;
    }

    private static Snapshot Changes(Snapshot s, Snapshot since, WireContent wire)
    {
        var bytes = new byte[1 << 16];
        var w = new BitWriter(bytes);
        s.WriteDelta(w, since);
        var read = new Snapshot();
        Assert.That(read.TryReadDelta(new BitReader(bytes, w.ByteCount), since, wire), Is.True);
        return read;
    }

    private ClaimantPrivate Mine(Snapshot s) => Enumerable.Range(0, s.PrivateCount).Select(s.Private).Single(p => s[p.View].Id == _me.Id);
}
