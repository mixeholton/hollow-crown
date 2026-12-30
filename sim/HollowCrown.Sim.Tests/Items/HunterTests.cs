using System.Linq;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Items;

/// <summary>
/// The hunter (docs/BLUEPRINT.md §13): a role any of a team may take at the shop, and Regalia sold to that role alone,
/// which makes the camps of the Hollows quicker to clear and worth more.
/// </summary>
public class HunterTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private static readonly RegaliaDefinition Knife = Content.Regalia.Get("regalia.skinning_knife"), Spear = Content.Regalia.Get("regalia.boar_spear");

    private MatchSession _s = null!;
    private Unit _me = null!, _friend = null!, _foe = null!;

    private World World => _s.World;

    [SetUp]
    public void SetUp()
    {
        _s = MatchFactory.Create(Content, MatchConfig.Standard(3, 7));
        (_me, _friend, _foe) = (_s.Team1[1], _s.Team1[0], _s.Team2[1]);
        Run(1); // the purse is filled on the first
        Set(_me, nameof(Unit.Gold), 9_000);
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _s.Match.Step();
    }

    private bool Asks(Command command)
    {
        long rejected = World.Commands.Rejected;
        World.Commands.Enqueue(command);
        Run(1);
        return World.Commands.Rejected == rejected;
    }

    private bool Serve(ClaimantRole role, Unit? who = null) => Asks(Command.Serve((who ?? _me).Id, role));
    private bool Buy(RegaliaDefinition piece, Unit? who = null) => Asks(Command.Buy((who ?? _me).Id, piece.Index));

    private static void Set(Unit unit, string what, object value) => typeof(Unit).GetProperty(what)!.SetValue(unit, value);

    /// <summary>Home for the role and the piece, and back.</summary>
    private void Give(Unit unit, RegaliaDefinition piece)
    {
        Vec2 at = unit.Position;
        unit.Position = unit.RespawnPoint;
        Set(unit, nameof(Unit.Gold), 9_000);
        Assert.That((Serve(ClaimantRole.Jungle, unit), Buy(piece, unit), unit.Regalia[0]), Is.EqualTo((true, true, piece)));
        unit.Position = at;
    }

    /// <summary>A camp of so many, standing, and the hunter beside it.</summary>
    private Unit[] Camp(int members)
    {
        while (World.Tick < 95 * SimInfo.TicksPerSecond) Run(1);
        CampState camp = World.Camps.First(c => c.Members.Length == members && CampSystem.AnyAlive(World, c));
        Unit[] all = camp.Members.Select(id => { World.Units.TryGet(id, out Unit? u); return u!; }).ToArray();
        _me.Position = all[0].Position + new Vec2(2f, 0f);
        return all;
    }

    // ---------------- The role ----------------

    [Test]
    public void It_begins_with_its_own_role_and_takes_any_other_at_the_shop()
    {
        foreach (Unit u in _s.Team1.Concat(_s.Team2)) Assert.That(u.Calling, Is.EqualTo(Content.Claimants.Get(u.Archetype).Role));
        Assert.That(Serve(ClaimantRole.Jungle), Is.True);
        Assert.That(_me.Calling, Is.EqualTo(ClaimantRole.Jungle));
        Assert.That(Serve(ClaimantRole.Jungle, _friend), Is.True, "two of a team may share one");
        Assert.That(Serve(ClaimantRole.Jungle), Is.False, "it has it");
        Assert.That(Serve(ClaimantRole.Support), Is.True, "the last there is");
        Assert.That(Serve(ClaimantRole.Support + 1), Is.False);
        Assert.That(Serve(unchecked((ClaimantRole)(-1))), Is.False);
        Assert.That(World.Shop!.TryServe(_me, -1), Is.False, "nor whatever an order may carry");
        Assert.That(Serve(ClaimantRole.Solo), Is.True, "the first there is");
        _me.Position = new Vec2(60f, 64f);
        Assert.That(Serve(ClaimantRole.Mid), Is.False, "only at the shop");
        Assert.That(_me.Calling, Is.EqualTo(ClaimantRole.Solo));
    }

    [Test]
    public void Its_role_is_part_of_the_match()
    {
        ulong was = new StateHasher().Hash(World);
        Set(_me, nameof(Unit.Calling), ClaimantRole.Jungle);
        Assert.That(new StateHasher().Hash(World), Is.Not.EqualTo(was));
    }

    [Test]
    public void The_hunt_is_sold_to_the_hunter_alone_one_piece_at_a_time()
    {
        Assert.That(World.Shop!.DealFor(_me, Knife, World.Tick).Refusal, Is.EqualTo(ShopRefusal.NotTheHunter));
        Assert.That(Buy(Knife), Is.False);
        Assert.That(Serve(ClaimantRole.Jungle), Is.True);
        Assert.That(Buy(Knife), Is.True);
        Assert.That(_me.Gold, Is.EqualTo(9_000 - Knife.Cost));
        Assert.That(World.Shop.DealFor(_me, Knife, World.Tick).Refusal, Is.EqualTo(ShopRefusal.HuntsAlready));
        Assert.That(Buy(Knife), Is.False);
        Assert.That(Serve(ClaimantRole.Mid), Is.False, "not with the hunt's own in hand");
        Assert.That(Buy(Spear), Is.True, "the knife goes into it");
        Assert.That((_me.Regalia.Holds(Knife), _me.Regalia.Holds(Spear)), Is.EqualTo((false, true)));
        Assert.That(World.Shop.DealFor(_me, Knife, World.Tick).Refusal, Is.EqualTo(ShopRefusal.HuntsAlready), "nothing lesser beside it");
        Deal other = World.Shop.DealFor(_me, Content.Regalia.Get("regalia.wolf_mantle"), World.Tick);
        Assert.That((other.Refusal, _me.Regalia[other.HandedIn]), Is.EqualTo((ShopRefusal.None, Spear)), "one finished piece for another");
        Assert.That(Asks(Command.Sell(_me.Id, Enumerable.Range(0, Inventory.Slots).Single(s => _me.Regalia[s] == Spear))), Is.True);
        Assert.That(Serve(ClaimantRole.Mid), Is.True, "sold, it is free to go");
        Assert.That(Buy(Spear), Is.False);
    }

    // ---------------- What the Regalia does ----------------

    [Test]
    public void It_strikes_monsters_harder_and_heals_by_it_and_nobody_else()
    {
        Unit beast = Camp(1)[0];
        float Lost(Unit target)
        {
            float was = target.Health;
            World.Combat.Deal(_me, target, DamageType.True, 100f);
            return was - target.Health;
        }
        Assert.That(Lost(beast), Is.EqualTo(100f).Within(0.01f));
        Set(_me, nameof(Unit.Health), 100f);
        Assert.That(Lost(_foe), Is.EqualTo(100f).Within(0.01f));
        Give(_me, Spear); // 35% and 12%
        Set(_me, nameof(Unit.Health), 100f);
        Assert.That(Lost(_foe), Is.EqualTo(100f).Within(0.01f), "a Claimant is no monster");
        Assert.That(_me.Health, Is.EqualTo(100f).Within(0.01f));
        Assert.That(Lost(beast), Is.EqualTo(135f).Within(0.01f));
        Assert.That(_me.Health, Is.EqualTo(100f + 135f * 0.12f).Within(0.01f));
        Set(beast, nameof(Unit.Health), 10f);
        float before = _me.Health;
        World.Combat.Deal(_me, beast, DamageType.True, 500f);
        Assert.That(_me.Health - before, Is.EqualTo(1.2f).Within(0.01f), "by what it lost, not by the blow");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void A_monster_is_worth_half_as_much_again_to_whoever_holds_a_finished_piece(bool holds)
    {
        Unit beast = Camp(1)[0];
        if (holds) Give(_me, Spear);
        int gold = _me.Gold, bounty = beast.GoldBounty;
        float learned = _me.Experience, worth = beast.ExperienceBounty;
        long tick = World.Tick;
        Assert.That(global::HollowCrown.Sim.Economy.EconomySystem.GoldFor(_me, beast), Is.EqualTo(bounty * (holds ? 1.5f : 1f)).Within(0.5f), "what it is told");
        World.Combat.Deal(_me, beast, DamageType.True, 1e6f);
        Run(1);
        Assert.That(tick % SimInfo.TicksPerSecond, Is.Not.EqualTo(SimInfo.TicksPerSecond - 1));
        Assert.That(_me.Gold - gold, Is.EqualTo(holds ? bounty * 1.5f : bounty).Within(3.5f), "and what a moment brings");
        Assert.That(_me.Experience - learned, Is.EqualTo(holds ? worth * 1.5f : worth).Within(0.01f));
        int purse = _me.Gold;
        int levy = 100;
        Unit other = World.Units.Spawn(TeamId.Team2, _me.Position + new Vec2(1f, 0f), 0.3f);
        other.Stats.SetBase(StatId.MaxHealth, 1f);
        other.RestoreFullHealth();
        other.GoldBounty = levy;
        World.Combat.Deal(_me, other, DamageType.True, 10f);
        Run(1);
        Assert.That(_me.Gold - purse, Is.EqualTo(levy).Within(3.5f), "nothing else is");
    }

    [Test]
    public void It_grows_once_for_a_whole_camp_whoever_of_the_team_ends_it_near_by()
    {
        Unit[] beasts = Camp(3);
        Give(_me, Spear);
        _friend.Position = _me.Position;
        foreach (Unit b in beasts.Skip(1)) World.Combat.Deal(_friend, b, DamageType.True, 1e6f);
        Run(1);
        Assert.That(_me.Regalia.Grown(0), Is.Zero, "two of three");
        World.Combat.Deal(_friend, beasts[0], DamageType.True, 1e6f);
        Run(1);
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(1));
    }

    [Test]
    public void All_in_one_tick_are_one_camp_and_far_off_or_for_the_enemy_is_none()
    {
        Unit[] beasts = Camp(3);
        Give(_me, Spear);
        Give(_foe, Spear);
        _foe.Position = _me.Position;
        foreach (Unit b in beasts) World.Combat.Deal(_me, b, DamageType.True, 1e6f);
        Run(1);
        Assert.That((_me.Regalia.Grown(0), _foe.Regalia.Grown(0)), Is.EqualTo((1, 0)));
        Unit[] next = Camp(1);
        _me.Position = next[0].Position + new Vec2(Progression.ExperienceShareRange + 1f, 0f);
        World.Combat.Deal(_friend, next[0], DamageType.True, 1e6f);
        Run(1);
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(1), "too far off to have had a part in it");
    }

    // ---------------- Bots ----------------

    [Test]
    public void The_bots_hunter_buys_the_knife_first_and_a_hunter_without_a_middle_becomes_one()
    {
        ClaimantRole Calling(MatchConfig config, out bool knife)
        {
            MatchSession s = MatchFactory.Create(Content, config);
            var driver = new BotDriver(s.World, BotMatch.Utilities(s, Content, config));
            for (int t = 0; t < 60; t++) { driver.Think(); s.Match.Step(); }
            Unit hunter = s.Team1.Single(u => Content.Claimants.Get(u.Archetype).Role == ClaimantRole.Jungle);
            knife = hunter.Regalia.Holds(Knife);
            return hunter.Calling;
        }
        Assert.That((Calling(MatchConfig.Standard(5, 3), out bool bought), bought), Is.EqualTo((ClaimantRole.Jungle, true)));
        var alone = new MatchConfig { Team1 = new[] { "claimant.kesh" }, Team2 = new[] { "claimant.quill" }, Seed = 3 };
        Assert.That((Calling(alone, out bought), bought), Is.EqualTo((ClaimantRole.Mid, false)));
    }
}
