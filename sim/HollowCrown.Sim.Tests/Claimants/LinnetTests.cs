using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>Linnet, the Whisperer: what comes out of the dark cuts deepest (docs/BLUEPRINT.md §13).</summary>
public class LinnetTests
{
    private const int Stiletto = 0, Wick = 2;
    private const string Field = """
        { "schema": 1, "id": "field", "size": [80, 30], "symmetry": "Point",
          "boundary": [[0, 0], [80, 0], [80, 30], [0, 30]], "walls": [], "brush": [],
          "lanes": [ { "id": "road", "waypoints": [[5, 15], [75, 15]] } ],
          "spawns": [ { "team": "Team1", "position": [1, 15], "radius": 1 }, { "team": "Team2", "position": [79, 15], "radius": 1 } ],
          "structures": [ { "kind": "Throne", "team": "Team1", "position": [2, 15] }, { "kind": "Throne", "team": "Team2", "position": [78, 15] } ],
          "camps": [], "objectives": [] }
        """;

    private World _world = null!;
    private Match _match = null!;
    private Unit _linnet = null!, _foe = null!;

    private void Begin(bool fog = true, float sight = 11f)
    {
        _world = new World(16, seed: 11) { Vision = fog ? VisionGrid.Build(MapLoader.Load(Field)) : null };
        _match = new Match(_world, new ISimSystem[] { new StatusSystem(), new CommandSystem(), new CastingSystem(), new MovementSystem(), new VisionSystem() });
        _linnet = ClaimantSetup.Spawn(_world, ClaimantCatalogueTests.Roster().Get("claimant.linnet"), TeamId.Team1, new Vec2(20, 15));
        for (int s = 0; s < 3; s++) _linnet.Abilities.Learn(s);
        _foe = _world.Units.Spawn(TeamId.Team2, new Vec2(22, 15), 0.5f);
        _foe.Stats.SetBase(StatId.MaxHealth, 1000);
        _foe.RestoreFullHealth();
        _foe.SightRange = sight;
    }

    private void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) _match.Step();
    }

    private float Stab()
    {
        float before = _foe.Health;
        _world.Commands.Enqueue(Command.Cast(_linnet.Id, Stiletto, _foe.Position, _foe.Id));
        Run(2);
        Assert.That(_foe.Health, Is.LessThan(before));
        return before - _foe.Health;
    }

    private float Dark => 85 + 1.1f * _linnet.Stats.Get(StatId.AttackDamage);
    private float Light => 50 + 0.8f * _linnet.Stats.Get(StatId.AttackDamage);

    [Test]
    public void A_foe_who_never_saw_her_is_cut_deep_and_silenced()
    {
        Begin(sight: 0f);
        Run(120);
        Assert.That(_linnet.SeenSinceTick, Is.Zero);
        Assert.That(Stab(), Is.EqualTo(Dark).Within(0.1f));
        Assert.That(_foe.Statuses.Has(StatusKind.Silence, _world.Tick), Is.True);
    }

    [Test]
    public void One_who_has_watched_her_for_a_second_and_a_half_is_not()
    {
        Begin();
        Run(1);
        long seen = _linnet.SeenSinceTick;
        Assert.That(seen, Is.EqualTo(_world.Tick), "from the first look on");
        Run(30);
        Assert.That(_linnet.SeenSinceTick, Is.EqualTo(seen), "the first look, not the last");
        Assert.That(UnseenEffect.IsUnseen(_world, _linnet, 1.5f), Is.True, "one second: no time to turn");
        Run(14);
        Assert.That((_world.Tick, UnseenEffect.IsUnseen(_world, _linnet, 1.5f)), Is.EqualTo((seen + 44, true)));
        Run(1);
        Assert.That(UnseenEffect.IsUnseen(_world, _linnet, 1.5f), Is.False);
        Assert.That(Stab(), Is.EqualTo(Light).Within(0.1f));
        Assert.That(_foe.Statuses.Has(StatusKind.Silence, _world.Tick), Is.False);
    }

    [Test]
    public void Out_of_sight_for_a_moment_and_she_is_a_stranger_again()
    {
        Begin();
        Run(90);
        _foe.SightRange = 1f;
        Run(VisionSystem.UpdateTicks);
        Assert.That(_linnet.SeenSinceTick, Is.Zero);
        _foe.SightRange = 11f;
        Run(VisionSystem.UpdateTicks);
        Assert.That(Stab(), Is.EqualTo(Dark).Within(0.1f));
    }

    [Test]
    public void Pinching_the_wick_takes_a_foe_s_sight_so_she_can_step_out_of_it()
    {
        Begin();
        _linnet.Position = new Vec2(17, 15);
        Run(90);
        Assert.That(_world.CanSee(TeamId.Team2, _linnet), Is.True);
        _world.Commands.Enqueue(Command.Cast(_linnet.Id, Wick, _foe.Position, _foe.Id));
        Run(2 + VisionSystem.UpdateTicks);
        Assert.That(_world.CanSee(TeamId.Team2, _linnet), Is.False, "5 m away; 15% of 11 m is left");
        Assert.That(_world.CanSee(TeamId.Team1, _foe), Is.True, "she still sees");
        Assert.That(_linnet.SeenSinceTick, Is.Zero);
    }

    [Test]
    public void Without_fog_everybody_is_seen()
    {
        Begin(fog: false);
        Assert.That(Stab(), Is.EqualTo(Light).Within(0.1f));
    }

    [Test]
    public void Only_Claimants_are_watched()
    {
        Begin();
        Unit levy = _world.Units.Spawn(TeamId.Team1, new Vec2(21, 14), 0.4f);
        levy.Stats.SetBase(StatId.MaxHealth, 100);
        levy.RestoreFullHealth();
        Run(10);
        Assert.That((_world.CanSee(TeamId.Team2, levy), levy.SeenSinceTick), Is.EqualTo((true, 0L)));
    }
}
