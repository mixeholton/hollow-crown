using System.Collections.Generic;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Pathing;
using HollowCrown.Sim.Spatial;
using HollowCrown.Sim.Vision;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim
{
    /// <summary>All state of one match: units, randomness and time. Systems read and change it each tick.</summary>
    public sealed class World
    {
        /// <summary>Random stream used by every system, so a seed reproduces a whole match.</summary>
        private const ulong RngStream = 1;

        /// <summary>Default per-tick command buffer: ten players plus bots, with generous headroom.</summary>
        public const int DefaultCommandCapacity = 1024;

        /// <summary>Default number of projectiles in flight at once; a 5v5 team fight uses well under 100.</summary>
        public const int DefaultProjectileCapacity = 512;

        /// <summary>Default number of ground areas at once; ten Claimants rarely keep more than a dozen.</summary>
        public const int DefaultAreaCapacity = 128;

        public World(int unitCapacity, ulong seed, int commandCapacity = DefaultCommandCapacity,
            int projectileCapacity = DefaultProjectileCapacity, int areaCapacity = DefaultAreaCapacity)
        {
            Projectiles = new ProjectilePool(projectileCapacity);
            Areas = new AreaPool(areaCapacity);
            Units = new UnitPool(unitCapacity);
            Spatial = new SpatialIndex(Units);
            TargetBuffer = new List<Unit>(unitCapacity);
            ArcBuffer = new List<Unit>(unitCapacity);
            StruckBuffer = new List<Unit>(unitCapacity);
            Rng = Projectiles.Rng = Areas.Rng = new Pcg32(seed, RngStream);
            Commands = new CommandQueue(commandCapacity);
            Combat = new CombatService(_siegeUntilTick, Score, Tally) { Sees = CanSee };
        }

        /// <summary>Per team (indexed by <see cref="TeamId"/>): the tick its siege ends. 0 = never besieged.</summary>
        private readonly long[] _siegeUntilTick = new long[3];

        /// <summary>
        /// The last tick of <paramref name="team"/>'s siege (docs/BLUEPRINT.md §13, the Gaoler): until then its Levies
        /// deal <see cref="CombatService.SiegeStructureMultiplier"/> times damage to structures. 0 if it never had one.
        /// </summary>
        public long SiegeUntilTick(TeamId team) => (int)team < _siegeUntilTick.Length ? _siegeUntilTick[(int)team] : 0;

        public bool IsSieging(TeamId team) => Tick <= SiegeUntilTick(team) && SiegeUntilTick(team) > 0;

        /// <summary>Gives <paramref name="team"/> a siege lasting <paramref name="ticks"/> from now; never shortens one.</summary>
        internal void GrantSiege(TeamId team, long ticks)
        {
            if (team != TeamId.Team1 && team != TeamId.Team2 || ticks <= 0) return;
            long until = Tick + ticks;
            if (until > _siegeUntilTick[(int)team]) _siegeUntilTick[(int)team] = until;
        }

        /// <summary>What both teams have of the great monsters; null without a jungle. Set by <see cref="Jungle.CampSystem.Setup"/>.</summary>
        public Jungle.Boons? Boons { get; internal set; }

        public UnitPool Units { get; }

        /// <summary>Kills, deaths and assists of the Claimants <see cref="Claimants.ClaimantSetup"/> put into the match.</summary>
        public Scoring.MatchScore Score { get; } = new Scoring.MatchScore();

        /// <summary>What each of them did in the whole match, for telling when it is over.</summary>
        public Scoring.MatchTally Tally { get; } = new Scoring.MatchTally();

        /// <summary>The map's jungle camps, in map order (empty without a jungle). Filled by <see cref="Jungle.CampSystem.Setup"/>.</summary>
        public List<Jungle.CampState> Camps { get; } = new List<Jungle.CampState>();

        /// <summary>The knights before the Thrones, set up at match start (<see cref="Structures.KnightSystem.Setup"/>); empty without them.</summary>
        public List<Structures.KnightState> Knights { get; } = new List<Structures.KnightState>();

        /// <summary>The ways out of the bases, as the map has them; none in a small world.</summary>
        public IReadOnlyList<Maps.Passage> Passages { get; set; } = System.Array.Empty<Maps.Passage>();

        /// <summary>Lanterns and other sight that belongs to no unit.</summary>
        public VisionSources Lanterns { get; } = new VisionSources();

        /// <summary>Walls raised during the match (real terrain until they expire).</summary>
        public Terrain.TerrainWalls Terrain { get; } = new Terrain.TerrainWalls();

        /// <summary>The map's own walls, exact, for line projectiles (<see cref="Terrain.MapWalls.Build"/>); null: none.</summary>
        public Terrain.MapWalls? MapWalls { get; set; }

        /// <summary>Where and what Claimants can buy; null when the match has no shop.</summary>
        public Items.Shop? Shop { get; set; }

        /// <summary>What makes this a practice match; null in every other.</summary>
        public Setup.PracticeGround? Practice { get; internal set; }

        /// <summary>The Hollow Crown, set by <see cref="Objectives.CrownSystem.Setup"/>; null on maps without one.</summary>
        public Objectives.CrownState? Crown { get; internal set; }

        /// <summary>Fog of war, built from the map (<see cref="VisionGrid.Build"/>). Null means everyone sees everything.</summary>
        public VisionGrid? Vision { get; set; }

        /// <summary>
        /// True if <paramref name="team"/> can see <paramref name="unit"/>: always for its own units, for neutral
        /// observers and without fog; otherwise as of the last vision update.
        /// </summary>
        public bool CanSee(TeamId team, Unit unit) => !unit.IsAway && SawLast(team, unit);

        /// <summary>The same of one that may just have come apart (a likeness): whether the team saw it then.</summary>
        internal bool SawLast(TeamId team, Unit unit)
        {
            if (Vision == null || unit.Team == team) return true;
            if (team == TeamId.Team1) return (unit.VisibleMask & Unit.VisibleToTeam1) != 0;
            if (team == TeamId.Team2) return (unit.VisibleMask & Unit.VisibleToTeam2) != 0;
            return true;
        }

        /// <summary>Range queries over <see cref="Units"/>; always current (it rebuilds after any unit moves).</summary>
        public SpatialIndex Spatial { get; }

        /// <summary>
        /// Where units can walk, built from the map (<see cref="NavGrid.Build(Maps.MapDefinition, float, float)"/>).
        /// Null means an open field with no walls, as in unit tests. Set before the first tick.
        /// </summary>
        public NavGrid? Navigation { get; set; }

        /// <summary>Everything in flight.</summary>
        public ProjectilePool Projectiles { get; }

        /// <summary>Lingering ground areas.</summary>
        public AreaPool Areas { get; }

        /// <summary>The single path for damage; see <see cref="CombatService"/>.</summary>
        public CombatService Combat { get; }

        /// <summary>The latest Levies and monsters to be killed, for showing them fall.</summary>
        public FallenLog Fallen { get; } = new FallenLog();

        /// <summary>The latest casts, for showing them.</summary>
        public Abilities.CastLog Casts { get; } = new Abilities.CastLog();

        /// <summary>The latest journeys, home and out again, for showing them.</summary>
        public Economy.JourneyLog Journeys { get; } = new Economy.JourneyLog();

        /// <summary>What the players have pointed out to their teams.</summary>
        public TeamPings Pings { get; } = new TeamPings();

        /// <summary>Commands waiting to be applied at the start of the next tick.</summary>
        public CommandQueue Commands { get; }
        public Pcg32 Rng { get; }

        /// <summary>
        /// Scratch list for effects to collect their targets without allocating. Filled and used within one effect;
        /// never keep it or use it across calls.
        /// </summary>
        public List<Unit> TargetBuffer { get; }
        /// <summary>For an effect that gathers its own targets and lands others on them, which use <see cref="TargetBuffer"/>.</summary>
        internal List<Unit> ArcBuffer { get; }
        internal List<Unit> StruckBuffer { get; }

        /// <summary>Last modifier source handed out; part of the state so ids repeat exactly in replays.</summary>
        public int LastModifierSource { get; private set; }

        /// <summary>A fresh id for a shield, buff or aura instance.</summary>
        public ModifierSource NewModifierSource() => new ModifierSource(++LastModifierSource);

        /// <summary>Ongoing until a Throne falls; then final.</summary>
        public MatchResult Result { get; private set; }

        /// <summary>The tick on which the match ended; 0 while it goes on.</summary>
        public long EndTick { get; private set; }

        public bool IsOver => Result != MatchResult.Ongoing;

        /// <summary>Ends the match. Ignored once it is over, so the first result stands.</summary>
        internal void End(MatchResult result)
        {
            if (IsOver || result == MatchResult.Ongoing) return;
            Result = result;
            EndTick = Tick;
        }

        /// <summary>Number of ticks simulated so far. Tick 1 is the first one.</summary>
        public long Tick { get; private set; }

        /// <summary>Match time in seconds, derived from the tick so it never drifts.</summary>
        public double TimeSeconds => Tick * SimInfo.SecondsPerTick;

        internal void AdvanceTick()
        {
            Tick++;
            Combat.Tick = Tick;
        }
    }
}
