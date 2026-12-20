using HollowCrown.Sim.Core;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// A Gaoler pit as the timers show it. **[Guessing]** Whether a Gaoler is up, and its respawn timer, are public
    /// here, as big-objective timers are in most games of the genre; revisit if fog should hide them.
    /// </summary>
    public readonly struct GaolerPit
    {
        public readonly Vec2 Position;
        public readonly bool Up;
        /// <summary>When it next appears; 0 while it is up.</summary>
        public readonly long NextSpawnTick;
        /// <summary>The Gaoler itself while up.</summary>
        public readonly UnitId Gaoler;

        public GaolerPit(Vec2 position, bool up, long nextSpawnTick, UnitId gaoler)
        {
            Position = position;
            Up = up;
            NextSpawnTick = nextSpawnTick;
            Gaoler = gaoler;
        }
    }

    /// <summary>
    /// A jungle camp as its own team knows it. **[Guessing]** A team knows its own half's camps (up or not, the respawn
    /// timer): its jungler cleared them and players track their own jungle. Bots read only their own side's; the
    /// enemy's camps they know only by sight.
    /// </summary>
    public readonly struct JungleCamp
    {
        public readonly Vec2 Position;
        /// <summary>The team whose half it is on.</summary>
        public readonly TeamId Side;
        public readonly bool Up;
        /// <summary>When it next appears; 0 while any member is up.</summary>
        public readonly long NextSpawnTick;

        public JungleCamp(Vec2 position, TeamId side, bool up, long nextSpawnTick)
        {
            Position = position;
            Side = side;
            Up = up;
            NextSpawnTick = nextSpawnTick;
        }
    }

    /// <summary>
    /// What every player knows without seeing it, from the timers and announcements on screen (docs/BLUEPRINT.md
    /// §6.1): when and where the Hollow Crown appears, whether it lies on the ground, and who wears it (the Crowned
    /// one is seen by both teams, so its position is public too); the Gaoler pits' timers; each team's siege; how
    /// many Claimants each team has alive. The same for both teams; copied, never referenced. Allocates nothing.
    /// </summary>
    public sealed class MatchNews
    {
        /// <summary>The most Gaoler pits it tracks.</summary>
        public const int MaxPits = 4;

        /// <summary>The most jungle camps it tracks.</summary>
        public const int MaxCamps = 16;

        private readonly GaolerPit[] _pits = new GaolerPit[MaxPits];
        private readonly JungleCamp[] _camps = new JungleCamp[MaxCamps];
        private readonly int[] _alive = new int[3];
        private readonly long[] _siegeUntil = new long[3];

        public int PitCount { get; private set; }
        public GaolerPit Pit(int index) => _pits[index];
        /// <summary>Jungle camps (not the Gaoler), both halves: a bot reads only its own side's (see <see cref="JungleCamp"/>).</summary>
        public int CampCount { get; private set; }
        public JungleCamp Camp(int index) => _camps[index];
        /// <summary>Living Claimants of <paramref name="team"/>: on every scoreboard.</summary>
        public int Alive(TeamId team) => _alive[(int)team];
        /// <summary>The last tick of <paramref name="team"/>'s siege (0 if it never had one): it is announced.</summary>
        public long SiegeUntilTick(TeamId team) => _siegeUntil[(int)team];

        public bool HasCrown { get; private set; }
        public CrownStatus CrownStatus { get; private set; }
        public long CrownSpawnTick { get; private set; } = long.MaxValue;
        /// <summary>The dais before it appears, where it lies, or the carrier's position while worn.</summary>
        public Vec2 CrownPosition { get; private set; }
        public TeamId CrownHolder { get; private set; } = TeamId.Neutral;
        public UnitId CrownCarrier { get; private set; } = UnitId.None;

        internal void Update(World world)
        {
            PitCount = 0;
            CampCount = 0;
            for (int c = 0; c < world.Camps.Count; c++)
            {
                Jungle.CampState camp = world.Camps[c];
                bool up = Jungle.CampSystem.AnyAlive(world, camp);
                if (camp.Id.StartsWith("gaoler.", System.StringComparison.Ordinal))
                {
                    if (PitCount < MaxPits) _pits[PitCount++] = new GaolerPit(camp.Position, up, camp.NextSpawnTick, up ? camp.Members[0] : UnitId.None);
                }
                else if (CampCount < MaxCamps)
                    _camps[CampCount++] = new JungleCamp(camp.Position, camp.Mirrored ? TeamId.Team2 : TeamId.Team1, up, camp.NextSpawnTick);
            }
            _alive[0] = _alive[1] = _alive[2] = 0;
            foreach (Unit u in world.Units)
                if (u.Role == UnitRole.Claimant && !u.IsDead) _alive[(int)u.Team]++;
            _siegeUntil[(int)TeamId.Team1] = world.SiegeUntilTick(TeamId.Team1);
            _siegeUntil[(int)TeamId.Team2] = world.SiegeUntilTick(TeamId.Team2);

            CrownState? crown = world.Crown;
            HasCrown = crown != null;
            if (crown == null) return;
            CrownStatus = crown.Status;
            CrownSpawnTick = crown.SpawnTick;
            CrownHolder = crown.Holder;
            CrownCarrier = crown.Status == CrownStatus.Carried ? crown.Carrier : UnitId.None;
            CrownPosition = crown.Position;
            if (crown.Status == CrownStatus.Carried && world.Units.TryGet(crown.Carrier, out Unit? carrier))
                CrownPosition = carrier.Position;
        }
    }
}
