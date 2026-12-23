using System;
using System.Linq;
using HollowCrown.Net;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Tests.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Items;

/// <summary>Pieces that grow while they are held: by what, how far, and what becomes of it.</summary>
public class RegaliaGrowthTests
{
    private static readonly GameContent Content = MatchFactoryTests.Content();
    private const int Minute = 60 * SimInfo.TicksPerSecond;

    private MatchSession _s = null!;
    private Unit _me = null!;

    [SetUp]
    public void SetUp()
    {
        _s = MatchFactory.Create(Content, MatchConfig.Standard(3, 3));
        _me = _s.Team1[0];
        _s.Match.Step();
    }

    private float Stat(StatId stat) => _me.Stats.Get(stat);

    private void Hold(Unit unit, string id)
    {
        Unit purse = Foe(UnitRole.Expendable, Content.Regalia.Get("regalia." + id).Cost);
        _s.World.Combat.Deal(unit, purse, DamageType.True, 1e5f);
        _s.Match.Step();
        Assert.That(_s.World.Shop!.TryBuy(_s.World, unit, Content.Regalia.Get("regalia." + id).Index), Is.True);
    }

    private Unit Foe(UnitRole role, int bounty, TeamId team = TeamId.Team2)
    {
        Unit u = _s.World.Units.Spawn(team, new Vec2(80f, 55f), 0.4f);
        u.Role = role;
        u.Stats.SetBase(StatId.MaxHealth, 100f);
        u.RestoreFullHealth();
        u.GoldBounty = bounty;
        return u;
    }

    private void Fell(Unit by, Unit victim)
    {
        _s.World.Combat.Deal(by, victim, DamageType.True, 1e6f);
        _s.Match.Step();
    }

    [Test]
    public void The_axe_takes_a_notch_for_every_Levy_and_monster_its_owner_strikes_down_and_no_more_than_sixty()
    {
        Hold(_me, "notched_axe");
        float bare = Stat(StatId.AttackDamage);
        Fell(_me, Foe(UnitRole.Expendable, 20));
        Assert.That((_me.Regalia.Grown(0), Stat(StatId.AttackDamage)), Is.EqualTo((1, bare + 0.5f)));
        Fell(_me, Foe(UnitRole.Expendable, 20, TeamId.Neutral));
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(2), "a monster");

        Fell(_me, Foe(UnitRole.Expendable, 0));
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(2), "worth nothing: a ballista is no Levy");
        Fell(_me, Foe(UnitRole.Structure, 100));
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(2), "a Bulwark");
        Fell(_s.Team1[1], Foe(UnitRole.Expendable, 20));
        Fell(_me, _s.Team2[0]);
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(2), "another's blow, and a Claimant");

        for (int i = 0; i < 70; i++) Fell(_me, Foe(UnitRole.Expendable, 20));
        Assert.That((_me.Regalia.Grown(0), Stat(StatId.AttackDamage)), Is.EqualTo((60, bare + 30f)));
    }

    [Test]
    public void The_ledger_writes_down_every_enemy_Claimant_one_fells_or_helps_to_fell()
    {
        Unit friend = _s.Team1[1];
        Hold(_me, "black_ledger");
        Hold(friend, "black_ledger");
        float power = Stat(StatId.AbilityPower), theirs = friend.Stats.Get(StatId.AbilityPower);
        _s.World.Combat.Deal(friend, _s.Team2[0], DamageType.True, 5f);
        _s.Match.Step();
        Fell(_me, _s.Team2[0]);
        Assert.That((_me.Regalia.Grown(0), Stat(StatId.AbilityPower)), Is.EqualTo((1, power + 6f)));
        Assert.That((friend.Regalia.Grown(0), friend.Stats.Get(StatId.AbilityPower)), Is.EqualTo((1, theirs + 6f)), "the one who helped");
        Fell(_me, Foe(UnitRole.Expendable, 20));
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(1), "a Levy has no name to write down");
        Fell(_s.Team2[1], _me);
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(1), "one's own fall takes nothing away");
    }

    [Test]
    public void The_taper_grows_every_whole_minute_it_is_held_fallen_or_not_and_what_it_gives_is_full()
    {
        Hold(_me, "lasting_taper");
        _me.RestoreFullHealth();
        _me.RestoreFullResource();
        float health = Stat(StatId.MaxHealth), mana = Stat(StatId.MaxResource), power = Stat(StatId.AbilityPower);
        for (int t = 0; t < Minute - 1; t++) _s.Match.Step();
        Assert.That(_me.Regalia.Grown(0), Is.Zero, "not a tick too soon");
        _s.Match.Step();
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(1));
        Assert.That((Stat(StatId.MaxHealth), Stat(StatId.MaxResource), Stat(StatId.AbilityPower)), Is.EqualTo((health + 15f, mana + 20f, power + 4f)));
        Assert.That((_me.Health, _me.Resource), Is.EqualTo((health + 15f, mana + 20f)), "and not empty");

        Fell(_s.Team2[1], _me);
        for (int t = 0; t < Minute - 1; t++)
        {
            if (!_me.IsDead) Fell(_s.Team2[1], _me);
            else _s.Match.Step();
            Assert.That(_me.IsDead ? _me.Health : 1f, _me.IsDead ? Is.Zero : Is.GreaterThan(0f), "growing wakes nobody");
        }
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(2));
        for (int t = 0; t < 10 * Minute; t++) _s.Match.Step();
        Assert.That((_me.Regalia.Grown(0), Stat(StatId.AbilityPower)), Is.EqualTo((10, power + 40f)), "ten times at most");
    }

    [Test]
    public void Two_that_grow_by_the_same_do_so_side_by_side_and_what_is_sold_takes_its_growth_with_it()
    {
        Hold(_me, "notched_axe");
        Fell(_me, Foe(UnitRole.Expendable, 20));
        Hold(_me, "hollow_heart"); // the purse it is paid from is a blow too
        Assert.That((_me.Regalia.Grown(0), _me.Regalia.Grown(1)), Is.EqualTo((2, 0)));
        float health = Stat(StatId.MaxHealth);
        Fell(_me, Foe(UnitRole.Expendable, 20));
        Assert.That((_me.Regalia.Grown(0), _me.Regalia.Grown(1), Stat(StatId.MaxHealth)), Is.EqualTo((3, 1, health + 5f)));

        float damage = Stat(StatId.AttackDamage);
        Assert.That(_s.World.Shop!.TrySell(_me, 0), Is.True);
        Assert.That(Stat(StatId.AttackDamage), Is.EqualTo(damage - 35f - 1.5f).Within(1e-3f));
        Assert.That(_me.Regalia.Grown(0), Is.Zero);
        Hold(_me, "notched_axe");
        Assert.That(_me.Regalia.Grown(0), Is.Zero, "a new one has no notches");
    }

    [Test]
    public void How_far_it_has_grown_is_part_of_the_state_and_goes_over_the_wire()
    {
        Hold(_me, "notched_axe");
        var wire = new WireContent(Content);
        Snapshot before = Snap(wire), after;
        ulong hash = new StateHasher().Hash(_s.World);
        Assert.That(Mine(before).Grown[0], Is.Zero);
        for (int i = 0; i < 3; i++) Fell(_me, Foe(UnitRole.Expendable, 20));
        Assert.That(new StateHasher().Hash(_s.World), Is.Not.EqualTo(hash));
        after = Snap(wire);
        Assert.That(Mine(after).Grown[0], Is.EqualTo(3));

        var bytes = new byte[1 << 16];
        var whole = new BitWriter(bytes);
        after.Write(whole);
        var read = new Snapshot();
        Assert.That(read.TryRead(new BitReader(bytes, whole.ByteCount), wire), Is.True);
        Assert.That(Mine(read).Grown[0], Is.EqualTo(3));
    }

    private Snapshot Snap(WireContent wire)
    {
        var snapshot = new Snapshot();
        snapshot.Capture(_s.World, TeamId.Team1, wire);
        return snapshot;
    }

    private ClaimantPrivate Mine(Snapshot s) => Enumerable.Range(0, s.PrivateCount).Select(s.Private).Single(p => s[p.View].Id == _me.Id);

    [Test]
    public void One_bought_by_command_has_not_grown_in_the_tick_it_is_bought()
    {
        _s.World.Combat.Deal(_me, Foe(UnitRole.Expendable, 2600), DamageType.True, 1e5f);
        _s.Match.Step();
        _s.World.Commands.Enqueue(Command.Buy(_me.Id, Content.Regalia.Get("regalia.lasting_taper").Index));
        _s.Match.Step();
        Assert.That((_me.Regalia.Count, _me.Regalia.Grown(0)), Is.EqualTo((1, 0)));
        for (int t = 0; t < Minute; t++) _s.Match.Step();
        Assert.That(_me.Regalia.Grown(0), Is.EqualTo(1));
    }

    [Test]
    public void Growing_allocates_nothing()
    {
        Hold(_me, "notched_axe");
        Hold(_me, "lasting_taper");
        for (int i = 0; i < 5; i++) Fell(_me, Foe(UnitRole.Expendable, 20));
        long least = long.MaxValue;
        for (int i = 0; i < 5; i++)
        {
            Unit levy = Foe(UnitRole.Expendable, 20);
            long before = GC.GetAllocatedBytesForCurrentThread();
            Fell(_me, levy);
            least = Math.Min(least, GC.GetAllocatedBytesForCurrentThread() - before);
        }
        Assert.That(least, Is.Zero);
    }

    [Test]
    public void Bad_growth_kinds_and_builds_are_told_all_at_once()
    {
        const string json = """
        { "schema": 2, "shop": { "range": 9, "sellRefund": 0.7 },
          "regalia": [
            { "id": "a", "kind": "sword", "cost": 100, "grows": { "with": "luck", "most": 0, "stats": { "armor": -1 }, "hum": 1 } },
            { "id": "b", "kind": "2", "cost": 100, "grows": { "with": "nothing", "most": 3 } },
            { "id": "c", "cost": 100 },
            { "id": "s", "kind": "boots", "cost": 100 },
            { "id": "t", "kind": "boots", "cost": 100 },
            { "id": "k", "kind": "blade", "cost": 100 }
          ],
          "builds": { "baker": ["k"], "tank": ["s", "t"], "mage": ["k", "k", "zz"], "healer": [] } }
        """;
        string all = string.Join("\n", Assert.Throws<ContentException>(() => RegaliaCatalogue.Load(json))!.Errors);
        foreach (string said in new[] { "unknown kind \"sword\"", "unknown kind \"2\"", "kind", "unknown with \"luck\"", "most must be positive", "armor must be positive", "hum",
            "with must say", "stats must say", "\"baker\" is no strength", "tank: 't' cannot be held", "mage: 'k' cannot be held", "no regalia 'zz'", "healer needs from 1 to 6" })
            Assert.That(all, Does.Contain(said));
    }
}
