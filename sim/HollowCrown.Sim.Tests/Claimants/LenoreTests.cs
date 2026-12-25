using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Lenore, the Bloodletter: she pays in her own health and wins it back from what she strikes (docs/BLUEPRINT.md §13).</summary>
public class LenoreTests
{
    private const int Lancet = 0, Vein = 1, Glass = 2, White = 3;
    private World _world = null!;
    private Match _match = null!;
    private Unit _lenore = null!, _foe = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(32, seed: 7);
        _match = new Match(_world, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AttackSystem(), new ProjectileSystem(), new AreaSystem(), new DeathSystem(),
        });
        _lenore = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.lenore"), TeamId.Team1, new Vec2(10, 10));
        EconomySystem.GrantExperience(_lenore, Progression.TotalExperienceFor(6));
        for (int slot = 0; slot < 4; slot++) _lenore.Abilities.Learn(slot);
        _lenore.RestoreFullHealth();
        _foe = Spawn(TeamId.Team2, new Vec2(14, 10));
    }

    private Unit Spawn(TeamId team, Vec2 at)
    {
        Unit u = _world.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 5000);
        u.RestoreFullHealth();
        return u;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private void Cast(int slot, Vec2 at, UnitId target = default) => _world.Commands.Enqueue(Command.Cast(_lenore.Id, slot, at, target));

    /// <summary>Leaves her with just so much health.</summary>
    private void Left(float health)
    {
        _lenore.RestoreFullHealth();
        _world.Combat.Deal(null, _lenore, DamageType.True, _lenore.Health - health);
    }

    private float Cost(int slot) => _lenore.Abilities[slot].Definition!.Cost.At(1);

    [Test]
    public void She_has_no_mana_and_every_cut_costs_her_health_past_any_shield()
    {
        Assert.That(_lenore.Stats.Get(StatId.MaxResource), Is.Zero);
        for (int slot = 0; slot < 4; slot++) Assert.That(_lenore.Abilities[slot].Definition!.CostsHealth, Is.True);
        _lenore.Shields.Add(_world.NewModifierSource(), 1000, 10_000);
        float health = _lenore.Health;
        Cast(Vein, _lenore.Position);
        Run(1);
        Assert.That(_lenore.Health, Is.EqualTo(health - Cost(Vein)).Within(1e-3f));
        Assert.That(_lenore.Shields.Total, Is.EqualTo(1000f));
        Assert.That(_lenore.LastAttackedAtTick, Is.Zero, "nobody struck her");
    }

    [Test]
    public void She_cannot_cut_herself_to_death()
    {
        Left(Cost(Vein) - 1f);
        Cast(Vein, _lenore.Position);
        float health = _lenore.Health;
        Run(20);
        Assert.That((_lenore.Health, _lenore.Abilities[Vein].IsReady(_world.Tick)), Is.EqualTo((health, true)), "the last of it buys nothing");
        Left(Cost(Vein));
        Assert.That(_lenore.Abilities[Vein].Definition!.CanPay(1, 0f, _lenore.Health), Is.False, "nor the very last");
        Left(Cost(Vein) + 1f);
        Cast(Vein, _lenore.Position);
        Run(1);
        Assert.That(_lenore.Health, Is.EqualTo(1f).Within(1e-2f));
    }

    [Test]
    public void What_she_takes_from_enemies_mends_her_by_its_share_but_not_from_stone_friends_or_shields()
    {
        void Hurt() => Left(100f);
        Hurt();
        _world.Combat.Deal(_lenore, _foe, DamageType.True, 200);
        Assert.That(_lenore.Health, Is.EqualTo(100f + 200f * _lenore.Leech).Within(1e-2f));

        Hurt();
        _foe.Shields.Add(_world.NewModifierSource(), 150, 10_000);
        _world.Combat.Deal(_lenore, _foe, DamageType.True, 200);
        Assert.That(_lenore.Health, Is.EqualTo(100f + 50f * _lenore.Leech).Within(1e-2f), "a shield has no blood");

        Hurt();
        Unit tower = Spawn(TeamId.Team2, new Vec2(20, 10)), friend = Spawn(TeamId.Team1, new Vec2(20, 12));
        tower.Role = UnitRole.Structure;
        float left = _lenore.Health;
        _world.Combat.Deal(_lenore, tower, DamageType.True, 200);
        _world.Combat.Deal(_lenore, friend, DamageType.True, 200);
        _world.Combat.Deal(_foe, friend, DamageType.True, 200);
        Assert.That((_lenore.Health, _foe.Leech), Is.EqualTo((left, 0f)));
    }

    [Test]
    public void The_lancet_goes_through_all_in_its_way_and_they_bleed()
    {
        Unit behind = Spawn(TeamId.Team2, new Vec2(17, 10)), aside = Spawn(TeamId.Team2, new Vec2(14, 13));
        Cast(Lancet, new Vec2(19, 10));
        Run(20);
        Assert.That((_foe.Health < 5000f, behind.Health < 5000f, aside.Health), Is.EqualTo((true, true, 5000f)));
        float wound = _foe.Health;
        Run(30);
        Assert.That(_foe.Health, Is.LessThan(wound), "it bleeds on");
        Run(60);
        wound = _foe.Health;
        Run(60);
        Assert.That(_foe.Health, Is.EqualTo(wound), "and dries");
    }

    [Test]
    public void The_vein_quickens_her_hand_and_the_glass_holds_who_it_cups()
    {
        float speed = _lenore.Stats.Get(StatId.AttackSpeed);
        Cast(Vein, _lenore.Position);
        Run(1);
        Assert.That(_lenore.Stats.Get(StatId.AttackSpeed), Is.GreaterThan(1.2f * speed));
        Cast(Glass, _foe.Position, _foe.Id);
        Run(2);
        Assert.That((_foe.Health < 5000f, _foe.Statuses.Has(StatusKind.Slow, _world.Tick)), Is.EqualTo((true, true)));
    }

    [Test]
    public void To_bleed_a_crowd_white_is_worth_more_than_it_costs()
    {
        for (int i = 0; i < 4; i++) Spawn(TeamId.Team2, new Vec2(14, 9 + i));
        Left(400f);
        Cast(White, _foe.Position);
        Run(14);
        Assert.That(_lenore.Health, Is.LessThan(320f), "she has paid");
        Run(5 * 30);
        Assert.That(_lenore.Health, Is.GreaterThan(400f), "and won it back from five of them");
    }
}
