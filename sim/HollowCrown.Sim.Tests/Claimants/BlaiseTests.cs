using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Blaise, the Herald: his standard serves whoever holds the ground around it (docs/BLUEPRINT.md §13).</summary>
public class BlaiseTests
{
    private const int Standard = 1;
    private static readonly Vec2 Ground = new Vec2(15, 10);
    private World _world = null!;
    private Match _match = null!;
    private Unit _blaise = null!;

    [SetUp]
    public void SetUp()
    {
        _world = new World(32, seed: 4);
        _match = new Match(_world, new ISimSystem[] { new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new AreaSystem(), new DeathSystem() });
        _blaise = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.blaise"), TeamId.Team1, new Vec2(10, 10));
        _blaise.Abilities.Learn(Standard);
    }

    private Unit Spawn(TeamId team, float x, UnitRole role = UnitRole.Claimant)
    {
        Unit u = _world.Units.Spawn(team, new Vec2(x, 10), 0.5f);
        u.Role = role;
        u.Stats.SetBase(StatId.MaxHealth, 1000);
        u.Stats.SetBase(StatId.AttackDamage, 100);
        u.RestoreFullHealth();
        return u;
    }

    private void Raise()
    {
        _world.Commands.Enqueue(Command.Cast(_blaise.Id, Standard, Ground, UnitId.None));
        for (int i = 0; i < 10 && _world.Areas.Count == 0; i++) _match.Step();
        Assert.That(_world.Areas.Count, Is.EqualTo(1));
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private static float Damage(Unit u) => u.Stats.Get(StatId.AttackDamage);

    [Test]
    public void Allies_under_it_hit_harder_the_same_from_pulse_to_pulse_and_not_once_they_leave()
    {
        Unit friend = Spawn(TeamId.Team1, 15), far = Spawn(TeamId.Team1, 25), levy = Spawn(TeamId.Team1, 16, UnitRole.Expendable);
        Raise();
        for (int i = 0; i < 150; i++)
        {
            _match.Step();
            Assert.That(Damage(friend), Is.EqualTo(108f).Within(1e-3f), $"never twice, never a gap (tick {i})");
        }
        Assert.That((Damage(levy), Damage(far)), Is.EqualTo((Damage(friend), 100f)));
        friend.Position = new Vec2(25, 10);
        Run(16);
        Assert.That(Damage(friend), Is.EqualTo(100f));
        Run(60);
        Assert.That(_world.Areas.Count, Is.Zero, "six seconds");
    }

    [Test]
    public void An_even_stand_holds_it_outnumbered_it_is_dumb_until_they_win_the_ground_back()
    {
        Unit friend = Spawn(TeamId.Team1, 15), foe = Spawn(TeamId.Team2, 16);
        Raise();
        Run(16);
        Assert.That(Damage(friend), Is.EqualTo(108f).Within(1e-3f), "one against one");
        Assert.That(Damage(foe), Is.EqualTo(100f));
        Unit second = Spawn(TeamId.Team2, 14);
        Run(31);
        Assert.That(Damage(friend), Is.EqualTo(100f), "one against two");
        Assert.That(_world.Areas.Count, Is.EqualTo(1), "but it stands");
        _world.Combat.Deal(null, second, DamageType.True, 5000);
        Run(16);
        Assert.That(Damage(friend), Is.EqualTo(108f).Within(1e-3f));
    }

    [Test]
    public void Enemies_alone_tear_it_down_but_Levies_do_not_count_on_either_side()
    {
        Unit levy = Spawn(TeamId.Team1, 15, UnitRole.Expendable);
        for (int i = 0; i < 3; i++) Spawn(TeamId.Team2, 14 + i, UnitRole.Expendable);
        Raise();
        Run(31);
        Assert.That(_world.Areas.Count, Is.EqualTo(1), "nobody contests it");
        Assert.That(Damage(levy), Is.EqualTo(108f).Within(1e-3f));
        Spawn(TeamId.Team2, 16);
        Run(15);
        Assert.That(_world.Areas.Count, Is.Zero);
    }

    [Test]
    public void An_ordinary_area_asks_nobody()
    {
        Unit friend = Spawn(TeamId.Team1, 15);
        Spawn(TeamId.Team2, 14);
        Spawn(TeamId.Team2, 16);
        var effects = _blaise.Abilities[Standard].Definition!.Effects;
        var standard = (SpawnAreaEffect)effects[0];
        Assert.That(standard.Contested, Is.True);
        _world.Areas.Spawn(_blaise, Ground, 4, Affects.Allies, 1, _world.Tick, 1, 15, 60, standard.OnPulse);
        Run(5);
        Assert.That(Damage(friend), Is.EqualTo(108f).Within(1e-3f));
    }
}
