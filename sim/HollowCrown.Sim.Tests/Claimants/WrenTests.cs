using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Data;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Mother Wren, the Abbess: a vow splits damage between two allies and heals both if it holds 4 s (docs/BLUEPRINT.md §13).</summary>
public class WrenTests
{
    private const int Vow = 1;

    private World _world = null!;
    private Match _match = null!;
    private Unit _wren = null!;

    private static Vec2 V(float x, float y) => new Vec2(x, y);

    [SetUp]
    public void SetUp()
    {
        _world = new World(32, seed: 6);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(),
            new VowSystem(), new DeathSystem(),
        });
        _wren = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.wren"), TeamId.Team1, V(10, 10));
        _wren.Abilities.Learn(Vow);
    }

    private Unit Spawn(TeamId team, Vec2 at, UnitRole role = UnitRole.Claimant)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Role = role;
        u.Stats.SetBase(StatId.MaxHealth, 2000);
        u.Stats.SetBase(StatId.MoveSpeed, 4);
        u.RestoreFullHealth();
        u.RespawnPoint = at;
        return u;
    }

    private void Run(long ticks)
    {
        for (long i = 0; i < ticks; i++) _match.Step();
    }

    /// <summary>Wren speaks the vow over <paramref name="ally"/>; returns the tick it bound.</summary>
    private long Bind(Unit ally)
    {
        _world.Commands.Enqueue(Command.Cast(_wren.Id, Vow, ally.Position, ally.Id));
        for (int i = 0; i < 45 && !ally.Vow.IsActive; i++) _match.Step();
        Assert.That(ally.Vow.IsActive, Is.True, "the vow was spoken");
        return _world.Tick;
    }

    [Test]
    public void The_vow_binds_the_aimed_ally_to_the_nearest_other_allied_Claimant()
    {
        Unit knight = Spawn(TeamId.Team1, V(14, 10));
        Unit squire = Spawn(TeamId.Team1, V(15.5f, 10));
        Spawn(TeamId.Team1, V(14.5f, 10), UnitRole.Expendable); // a closer Levy does not count
        Spawn(TeamId.Team2, V(14.2f, 10)); // nor does a closer enemy
        Spawn(TeamId.Team1, V(14, 14)); // a farther ally, later in slot order
        Bind(knight);
        Assert.That(knight.Vow.Partner, Is.EqualTo(squire.Id));
        Assert.That(squire.Vow.Partner, Is.EqualTo(knight.Id));
        Assert.That(_wren.Vow.IsActive, Is.False, "Wren is farther than the squire");
    }

    [Test]
    public void Wren_binds_herself_when_nobody_else_is_near()
    {
        Unit knight = Spawn(TeamId.Team1, V(14, 10));
        Spawn(TeamId.Team1, V(14, 20)); // 10 m off: beyond the 6 m bind range
        Bind(knight);
        Assert.That(knight.Vow.Partner, Is.EqualTo(_wren.Id));
        Assert.That(_wren.Vow.Partner, Is.EqualTo(knight.Id));
    }

    [Test]
    public void Damage_to_either_is_split_half_and_half_and_the_share_is_not_mitigated_again()
    {
        Unit knight = Spawn(TeamId.Team1, V(14, 10));
        Unit squire = Spawn(TeamId.Team1, V(15, 10));
        knight.Stats.SetBase(StatId.Armor, 100); // halves physical damage
        Bind(knight);

        _world.Combat.Deal(null, knight, DamageType.Physical, 400f); // 200 after armour
        Assert.That(knight.Health, Is.EqualTo(1900f));
        Assert.That(squire.Health, Is.EqualTo(1900f), "half of the mitigated 200, without the squire's own mitigation");

        _world.Combat.Deal(null, squire, DamageType.True, 300f);
        Assert.That(squire.Health, Is.EqualTo(1750f));
        Assert.That(knight.Health, Is.EqualTo(1750f), "it works both ways, and the share passes nothing back");
    }

    [Test]
    public void Kept_for_four_seconds_it_heals_both_and_ends()
    {
        Unit knight = Spawn(TeamId.Team1, V(14, 10));
        Unit squire = Spawn(TeamId.Team1, V(15, 10));
        long bound = Bind(knight);
        _world.Combat.Deal(null, knight, DamageType.True, 600f); // both at 1700

        while (_world.Tick < bound + SimInfo.SecondsToTicks(4) - 2) _match.Step();
        Assert.That(knight.Health, Is.EqualTo(1700f), "not a moment early");
        _match.Step();
        Assert.That(knight.Health, Is.EqualTo(1780f), "80 at rank 1");
        Assert.That(squire.Health, Is.EqualTo(1780f));
        Assert.That(knight.Vow.IsActive || squire.Vow.IsActive, Is.False);

        _world.Combat.Deal(null, knight, DamageType.True, 100f);
        Assert.That(squire.Health, Is.EqualTo(1780f), "no more sharing");
    }

    [Test]
    public void Straying_eight_metres_apart_breaks_it_without_a_heal()
    {
        Unit knight = Spawn(TeamId.Team1, V(14, 10));
        Unit squire = Spawn(TeamId.Team1, V(15, 10));
        Bind(knight);
        _world.Combat.Deal(null, knight, DamageType.True, 600f);
        _world.Commands.Enqueue(Command.Move(squire.Id, V(28, 10)));
        Run(SimInfo.SecondsToTicks(5));

        Assert.That(knight.Vow.IsActive || squire.Vow.IsActive, Is.False, "broken");
        Assert.That(knight.Health, Is.EqualTo(1700f), "and nobody is healed");
        Assert.That(squire.Health, Is.EqualTo(1700f));
    }

    [Test]
    public void A_death_breaks_it_for_the_survivor()
    {
        Unit knight = Spawn(TeamId.Team1, V(14, 10));
        Unit squire = Spawn(TeamId.Team1, V(15, 10));
        Bind(knight);
        _world.Combat.Deal(null, knight, DamageType.True, 3000f); // 1500 each... then the knight
        Assert.That(knight.Health, Is.EqualTo(500f));
        Assert.That(squire.Health, Is.EqualTo(500f));
        _world.Combat.Deal(null, squire, DamageType.True, 2000f); // kills both: each takes 1000 of 500
        Assert.That(squire.IsDead && knight.IsDead, Is.True, "a shared blow can fell both");

        Unit monk = Spawn(TeamId.Team1, V(14, 12));
        Unit friar = Spawn(TeamId.Team1, V(15, 12));
        monk.Stats.SetBase(StatId.MaxHealth, 2e6f); // survives his half of the blow that fells the friar
        monk.RestoreFullHealth();
        Run(SimInfo.SecondsToTicks(18)); // the vow's cooldown
        Bind(monk);
        Assert.That(monk.Vow.Partner, Is.EqualTo(friar.Id));
        _world.Combat.Deal(null, friar, DamageType.True, 1e6f);
        Assert.That(friar.IsDead, Is.True);
        Assert.That(monk.Health, Is.EqualTo(1.5e6f), "his half");
        _world.Combat.Deal(null, monk, DamageType.True, 100f); // the same tick, before the death is processed
        Assert.That(monk.Health, Is.EqualTo(1.5e6f - 100f), "nothing is shared with the fallen");
        _match.Step();
        Assert.That(monk.Vow.IsActive, Is.False, "the survivor is free");
        Assert.That(friar.Vow.IsActive, Is.False, "and the fallen holds nothing");
        float health = monk.Health;
        Run(SimInfo.SecondsToTicks(5));
        Assert.That(monk.Health, Is.EqualTo(health), "and is never rewarded for a broken vow");
    }

    [Test]
    public void Bad_vows_are_content_errors()
    {
        const string abilities = """
        { "schema": 1, "abilities": [ { "id": "v", "targeting": { "type": "Unit", "range": 5, "filter": "Ally" }, "cooldown": 1,
          "effects": [ { "type": "Vow", "bindRange": 6, "range": 8, "duration": 4, "share": 1.5, "onKept": [] } ] } ] }
        """;
        var registry = new EffectRegistry();
        StandardEffects.Register(registry);
        string all = string.Join("\n", Assert.Throws<ContentException>(() => AbilityLibrary.Load(abilities, registry))!.Errors);
        Assert.That(all, Does.Contain("share must be between 0 and 1"));
    }

    [Test]
    public void Vows_are_deterministic_and_allocation_free()
    {
        ulong Play()
        {
            SetUp();
            Unit knight = Spawn(TeamId.Team1, V(14, 10));
            Unit squire = Spawn(TeamId.Team1, V(15, 11));
            Unit foe = Spawn(TeamId.Team2, V(16, 10));
            foe.Stats.SetBase(StatId.AttackDamage, 40);
            foe.Stats.SetBase(StatId.AttackSpeed, 1);
            foe.Stats.SetBase(StatId.AttackRange, 3);
            _world.Commands.Enqueue(Command.Attack(foe.Id, knight.Id));
            long allocated = 0;
            for (int i = 0; i < 900; i++)
            {
                if (i == 10 || i == 600) _world.Commands.Enqueue(Command.Cast(_wren.Id, Vow, knight.Position, knight.Id));
                if (i == 650) _world.Commands.Enqueue(Command.Move(squire.Id, V(28, 11)));
                long before = GC.GetAllocatedBytesForCurrentThread();
                _match.Step();
                if (i > 5) allocated += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Assert.That(allocated, Is.EqualTo(0));
            return new StateHasher().Hash(_world);
        }

        ulong first = Play();
        ulong second = Play();
        Assert.That(second, Is.EqualTo(first));
    }
}
