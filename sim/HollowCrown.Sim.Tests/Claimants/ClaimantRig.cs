using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Movement;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Terrain;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Sim.Tests.Claimants;

/// <summary>One Claimant of level 6 at (20.5, 20.5), who knows every ability, on open ground with fog.</summary>
internal sealed class ClaimantRig
{
    private const string Open = """
    {
      "schema": 1, "id": "test_open", "size": [60, 60], "symmetry": "Point",
      "boundary": [[0, 0], [60, 0], [60, 60], [0, 60]], "walls": [], "brush": [],
      "lanes": [ { "id": "mid", "waypoints": [[3, 30], [57, 30]] } ],
      "spawns": [ { "team": "Team1", "position": [1, 30], "radius": 1 }, { "team": "Team2", "position": [59, 30], "radius": 1 } ],
      "structures": [
        { "kind": "Throne", "team": "Team1", "position": [2, 30] }, { "kind": "Throne", "team": "Team2", "position": [58, 30] },
        { "kind": "Bulwark", "team": "Team1", "lane": "mid", "tier": 1, "position": [12, 30] },
        { "kind": "Bulwark", "team": "Team2", "lane": "mid", "tier": 1, "position": [48, 30] }
      ],
      "camps": [], "objectives": []
    }
    """;

    public const System.Reflection.BindingFlags Any = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;

    public readonly World World;
    public readonly Match Match;
    public readonly Unit Me;

    public ClaimantRig(string id) : this(ClaimantCatalogueTests.Roster().Get(id)) { }

    public ClaimantRig(ClaimantDefinition who)
    {
        MapDefinition map = MapLoader.Load(Open);
        World = new World(64, seed: 7) { Navigation = NavGrid.Build(map), Vision = VisionGrid.Build(map) };
        Match = new Match(World, new ISimSystem[]
        {
            new StatusSystem(), new CommandSystem(), new global::HollowCrown.Sim.Summons.SummonSystem(), new BodySystem(), new CastingSystem(), new EchoSystem(), new MovementSystem(), new AttackSystem(), new ProjectileSystem(),
            new AreaSystem(), new HourSystem(), new WoundSystem(), new TradeSystem(), new ThreadSystem(), new SwarmSystem(), new global::HollowCrown.Sim.Summons.GraveSystem(), new global::HollowCrown.Sim.Summons.LoafSystem(), new CaskSystem(), new VisionSystem(), new TerrainSystem(), new ChainSystem(), new global::HollowCrown.Sim.Summons.DollSystem(), new DebtSystem(), new global::HollowCrown.Sim.Summons.PeltSystem(), new RollSystem(), new PostSystem(), new TideSystem(), new LoadSystem(), new BurdenSystem(), new TaperSystem(), new global::HollowCrown.Sim.Summons.SnareSystem(), new DeathSystem(),
        });
        Me = ClaimantSetup.Spawn(World, who, TeamId.Team1, V(0));
        EconomySystem.GrantExperience(Me, Progression.TotalExperienceFor(6));
        for (int slot = 0; slot < 4; slot++) Me.Abilities.Learn(slot);
        Me.RestoreFullResource();
        Me.RestoreFullHealth();
    }

    /// <summary>So far east and north of the Claimant's first place.</summary>
    public static Vec2 V(float east, float north = 0f) => new Vec2(20.5f + east, 20.5f + north);

    public Unit Foe(float east, float north = 0f, float sight = 0f) => Spawn(TeamId.Team2, V(east, north), sight);
    public Unit Friend(float east, float north = 0f, float sight = 0f) => Spawn(TeamId.Team1, V(east, north), sight);

    private Unit Spawn(TeamId team, Vec2 at, float sight)
    {
        Unit u = World.Units.Spawn(team, at, 0.5f);
        u.Stats.SetBase(StatId.MaxHealth, 5000);
        u.Stats.SetBase(StatId.MoveSpeed, 3);
        u.SightRange = sight;
        u.RestoreFullHealth();
        return u;
    }

    public void Run(int ticks)
    {
        for (int i = 0; i < ticks; i++) Match.Step();
    }

    public void Cast(int slot, Vec2 at) => World.Commands.Enqueue(Command.Cast(Me.Id, slot, at, UnitId.None));

    /// <summary>The same at a unit, once the fog has had time to show it.</summary>
    public void Cast(int slot, Unit at)
    {
        Run(VisionSystem.UpdateTicks);
        World.Commands.Enqueue(Command.Cast(Me.Id, slot, at.Position, at.Id));
    }

    public void Order(Command command) => World.Commands.Enqueue(command);

    public void Strike(Unit at)
    {
        Run(VisionSystem.UpdateTicks);
        World.Commands.Enqueue(Command.Attack(Me.Id, at.Id));
    }

    /// <summary>An effect of some ability, from <paramref name="by"/> on <paramref name="on"/>, as if it had just reached it.</summary>
    public void Land(string ability, Unit by, Unit on, int rank = 1, bool isBlow = false)
    {
        foreach (IEffect effect in ClaimantCatalogueTests.Abilities().Get(ability).Effects) effect.Apply(new EffectContext(World, by, rank, on.Position, on, isBlow));
    }

    public bool Has(Unit u, StatusKind kind) => u.Statuses.Has(kind, World.Tick);
    public bool Seen(Unit u) => World.CanSee(u.Team == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1, u);
}
