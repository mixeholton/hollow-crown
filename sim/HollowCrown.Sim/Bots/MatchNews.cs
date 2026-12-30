using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>
    /// A great monster's pit as the clock shows it. **[Guessing]** Whether it is up, and when it returns, are public
    /// here, as big-objective timers are in most games of the genre; revisit if fog should hide them.
    /// </summary>
    public readonly struct MonsterPit
    {
        public readonly Jungle.GreatMonster Kind;
        public readonly Vec2 Position;
        public readonly bool Up;
        /// <summary>When it next appears; 0 while it is up.</summary>
        public readonly long NextSpawnTick;
        /// <summary>The monster itself while up.</summary>
        public readonly UnitId Monster;
        /// <summary>Which of the pit's kinds is there or comes next: called out long before (<see cref="Jungle.PitRules.Camps"/>).</summary>
        public readonly int Which;
        /// <summary>Whether that one is an elder.</summary>
        public readonly bool IsElder;

        public MonsterPit(Jungle.GreatMonster kind, Vec2 position, bool up, long nextSpawnTick, UnitId monster, int which, bool isElder)
        {
            Which = which;
            IsElder = isElder;
            Kind = kind;
            Position = position;
            Up = up;
            NextSpawnTick = nextSpawnTick;
            Monster = monster;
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

    /// <summary>A Bulwark as the announcements show it: whose, where, which tier, and whether it still stands.</summary>
    public readonly struct BulwarkNews
    {
        public readonly UnitId Id;
        public readonly TeamId Team;
        /// <summary>Null for one that guards the Throne.</summary>
        public readonly Lane? Lane;
        public readonly int Tier;
        public readonly bool Standing;

        public BulwarkNews(UnitId id, TeamId team, Lane? lane, int tier, bool standing)
        {
            Id = id;
            Team = team;
            Lane = lane;
            Tier = tier;
            Standing = standing;
        }
    }

    /// <summary>
    /// What every player knows without seeing it, from the timers and announcements on screen (docs/BLUEPRINT.md
    /// §6.1): when and where the Hollow Crown appears, whether it lies on the ground, and who wears it (the Crowned
    /// one is seen by both teams, so its position is public too); the great monsters' timers; what each team has of them; how
    /// many Claimants each team has alive. The same for both teams; copied, never referenced. Allocates nothing.
    /// </summary>
    public sealed class MatchNews
    {
        /// <summary>The most pits of great monsters it tracks.</summary>
        public const int MaxPits = 4;

        /// <summary>The most jungle camps it tracks.</summary>
        public const int MaxCamps = 16;

        private readonly MonsterPit[] _pits = new MonsterPit[MaxPits];
        private readonly JungleCamp[] _camps = new JungleCamp[MaxCamps];
        /// <summary>The most Bulwarks and lanes it tracks.</summary>
        public const int MaxBulwarks = 48, MaxLanes = 8;
        private readonly BulwarkNews[] _bulwarks = new BulwarkNews[MaxBulwarks];
        private readonly Lane[] _lanes = new Lane[MaxLanes];
        private readonly int[] _fallen = new int[3 * MaxLanes];
        private readonly int[] _alive = new int[3];
        private readonly bool[] _knight = new bool[3];
        private readonly long[] _knightBack = new long[3];
        private readonly Jungle.BoonNews[] _boons = { new Jungle.BoonNews(), new Jungle.BoonNews(), new Jungle.BoonNews() };

        public int PitCount { get; private set; }
        public MonsterPit Pit(int index) => _pits[index];
        /// <summary>Jungle camps (not the great monsters), both halves: a bot reads only its own side's (see <see cref="JungleCamp"/>).</summary>
        public int CampCount { get; private set; }
        public JungleCamp Camp(int index) => _camps[index];
        /// <summary>Every Bulwark of both teams (a fall is announced), in a fixed order.</summary>
        public int BulwarkCount { get; private set; }
        public BulwarkNews Bulwark(int index) => _bulwarks[index];
        /// <summary>The lanes that have Bulwarks, in the order their first Bulwark was met.</summary>
        public int LaneCount { get; private set; }
        public Lane Lane(int index) => _lanes[index];
        /// <summary>How many of <paramref name="team"/>'s Bulwarks on lane <paramref name="lane"/> have fallen.</summary>
        public int Fallen(TeamId team, int lane) => _fallen[(int)team * MaxLanes + lane];

        /// <summary>
        /// Whether the rules protect Bulwark <paramref name="index"/> now: while a Bulwark of a lower tier stands in its
        /// lane, or for a guard of the Throne until a lane is open (<c>StructureRulesSystem.UpdateProtection</c>). Public, since it follows from which Bulwarks stand, so a
        /// client knows it for a Bulwark out of sight.
        /// </summary>
        public bool BulwarkProtected(int index)
        {
            BulwarkNews b = _bulwarks[Check(index, BulwarkCount)];
            if (b.Lane == null) return !HasOpenLane(b.Team);
            for (int i = 0; i < BulwarkCount; i++)
            {
                BulwarkNews other = _bulwarks[i];
                if (other.Standing && other.Team == b.Team && ReferenceEquals(other.Lane, b.Lane) && other.Tier < b.Tier) return true;
            }
            return false;
        }

        /// <summary>Whether the knight before <paramref name="team"/>'s Throne stands: it is announced.</summary>
        public bool KnightStands(TeamId team) => _knight[(int)team];
        /// <summary>When it gets up again; 0 while it stands, and without one.</summary>
        public long KnightBackAt(TeamId team) => _knightBack[(int)team];

        /// <summary>Whether the rules protect <paramref name="team"/>'s Throne now: until one of its lanes has no Bulwark
        /// standing, and then while one of its guards or its knight stands.</summary>
        public bool ThroneProtected(TeamId team)
        {
            if (KnightStands(team)) return true;
            for (int i = 0; i < BulwarkCount; i++)
                if (_bulwarks[i].Standing && _bulwarks[i].Team == team && _bulwarks[i].Lane == null) return true;
            return !HasOpenLane(team);
        }

        /// <summary>Whether <paramref name="team"/> has a lane with no Bulwark of its own standing.</summary>
        public bool HasOpenLane(TeamId team)
        {
            for (int i = 0; i < BulwarkCount; i++)
            {
                BulwarkNews lane = _bulwarks[i];
                if (lane.Team != team) continue;
                bool standing = false;
                for (int j = 0; j < BulwarkCount && !standing; j++)
                {
                    BulwarkNews other = _bulwarks[j];
                    standing = other.Standing && other.Team == team && ReferenceEquals(other.Lane, lane.Lane);
                }
                if (!standing) return true;
            }
            return false;
        }
        /// <summary>The ways out of the bases, both teams'.</summary>
        public System.Collections.Generic.IReadOnlyList<Passage> Passages { get; private set; } = System.Array.Empty<Passage>();

        /// <summary>Whether a passage's keeper stands: it follows from the announcements, so everybody knows.</summary>
        public bool IsOpen(Passage passage)
        {
            for (int i = 0; i < BulwarkCount; i++)
                if (_bulwarks[i].Standing && passage.IsKeptBy(_bulwarks[i].Team, _bulwarks[i].Lane?.Id, _bulwarks[i].Tier)) return true;
            return false;
        }

        /// <summary>Outer (tier 1) Bulwarks fallen, both teams': two or more ends the laning phase.</summary>
        public int OuterFallen { get; private set; }
        /// <summary>Living Claimants of <paramref name="team"/>: on every scoreboard.</summary>
        public int Alive(TeamId team) => _alive[(int)team];
        /// <summary>What <paramref name="team"/> has of the great monsters: it is announced.</summary>
        public Jungle.BoonNews Boons(TeamId team) => _boons[(int)team];

        public bool HasCrown { get; private set; }
        public CrownStatus CrownStatus { get; private set; }
        public long CrownSpawnTick { get; private set; } = long.MaxValue;
        /// <summary>The dais before it appears, where it lies, or the carrier's position while worn.</summary>
        public Vec2 CrownPosition { get; private set; }
        public TeamId CrownHolder { get; private set; } = TeamId.Neutral;
        public UnitId CrownCarrier { get; private set; } = UnitId.None;

        /// <summary>The scoreboard: who plays, how they fare and what they were last seen with.</summary>
        public Items.Muster Muster { get; } = new Items.Muster();

        public void Update(World world)
        {
            Muster.Update(world);
            if (!ReferenceEquals(Passages, world.Passages)) BulwarkCount = LaneCount = 0; // another map: its Bulwarks are others
            Passages = world.Passages;
            PitCount = 0;
            CampCount = 0;
            for (int c = 0; c < world.Camps.Count; c++)
            {
                Jungle.CampState camp = world.Camps[c];
                bool up = Jungle.CampSystem.AnyAlive(world, camp);
                if (camp.Great != Jungle.GreatMonster.None)
                {
                    if (PitCount < MaxPits) _pits[PitCount++] = new MonsterPit(camp.Great, camp.Position, up, camp.NextSpawnTick, up ? camp.Members[0] : UnitId.None, camp.Kind, camp.IsElder);
                }
                else if (CampCount < MaxCamps)
                    _camps[CampCount++] = new JungleCamp(camp.Position, camp.Mirrored ? TeamId.Team2 : TeamId.Team1, up, camp.NextSpawnTick);
            }
            UpdateBulwarks(world);
            for (int k = 0; k < world.Knights.Count; k++)
            {
                Structures.KnightState knight = world.Knights[k];
                SetKnight(knight.Team, Structures.KnightState.IsUp(world, knight), knight.NextSpawnTick);
            }
            _alive[0] = _alive[1] = _alive[2] = 0;
            foreach (Unit u in world.Units)
                if (u.IsPerson && !u.IsDead) _alive[(int)u.Team]++;
            Boons(TeamId.Team1).Read(world.Boons, TeamId.Team1);
            Boons(TeamId.Team2).Read(world.Boons, TeamId.Team2);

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

        private void UpdateBulwarks(World world)
        {
            if (BulwarkCount == 0)
            {
                foreach (Unit u in world.Units)
                {
                    if (u.Brain.Kind != BrainKind.Bulwark || BulwarkCount >= MaxBulwarks) continue;
                    if (u.Brain.Lane != null && LaneIndex(u.Brain.Lane) < 0 && LaneCount < MaxLanes) _lanes[LaneCount++] = u.Brain.Lane;
                    _bulwarks[BulwarkCount++] = new BulwarkNews(u.Id, u.Team, u.Brain.Lane, u.Brain.Tier, true);
                }
            }
            for (int i = 0; i < BulwarkCount; i++)
            {
                BulwarkNews b = _bulwarks[i];
                SetStanding(i, world.Units.TryGet(b.Id, out Unit? u) && !u!.IsDead && u.Health > 0f);
            }
            Recount();
        }

        /// <summary>Counts the fallen per team and lane, and the outer ones, from each Bulwark's standing.</summary>
        private void Recount()
        {
            System.Array.Clear(_fallen, 0, _fallen.Length);
            OuterFallen = 0;
            for (int i = 0; i < BulwarkCount; i++)
            {
                BulwarkNews b = _bulwarks[i];
                if (b.Standing) continue;
                int lane = b.Lane == null ? -1 : LaneIndex(b.Lane);
                if (lane >= 0) _fallen[(int)b.Team * MaxLanes + lane]++;
                if (b.Tier == 1) OuterFallen++;
            }
        }

        private void SetStanding(int index, bool standing)
        {
            BulwarkNews b = _bulwarks[index];
            if (standing != b.Standing) _bulwarks[index] = new BulwarkNews(b.Id, b.Team, b.Lane, b.Tier, standing);
        }

        // ---------------- For a client ----------------
        // A client cannot read the world, so it fills the news in two steps: Update once with a world that holds only
        // the map's layout (structures, camps and the Crown spawned the way the server spawns them, so the same ids
        // and order), then, from each snapshot, everything that changes. Nothing here is called on the server.

        /// <summary>Pit <paramref name="index"/> as the wire tells it.</summary>
        public void SetPit(int index, bool up, long nextSpawnTick, UnitId monster, int which, bool isElder)
        {
            MonsterPit p = _pits[Check(index, PitCount)];
            _pits[index] = new MonsterPit(p.Kind, p.Position, up, nextSpawnTick, monster, which, isElder);
        }

        /// <summary>Camp <paramref name="index"/> (of <see cref="Camp"/>) as the wire tells it: a client hears only its own half.</summary>
        public void SetCamp(int index, bool up, long nextSpawnTick)
        {
            JungleCamp c = _camps[Check(index, CampCount)];
            _camps[index] = new JungleCamp(c.Position, c.Side, up, nextSpawnTick);
        }

        /// <summary>Bulwark <paramref name="index"/> standing or fallen; call <see cref="EndBulwarks"/> after the last.</summary>
        public void SetBulwark(int index, bool standing) => SetStanding(Check(index, BulwarkCount), standing);

        /// <summary>The knight before <paramref name="team"/>'s Throne: whether it stands, and when it is back.</summary>
        public void SetKnight(TeamId team, bool stands, long backAt) => (_knight[(int)team], _knightBack[(int)team]) = (stands, stands ? 0 : backAt);

        /// <summary>Recounts <see cref="Fallen"/> and <see cref="OuterFallen"/> after <see cref="SetBulwark"/>.</summary>
        public void EndBulwarks() => Recount();

        /// <summary>What a team has of the great monsters and how many of it live, as the wire tells it.</summary>
        public void SetTeam(TeamId team, int alive, Jungle.BoonNews boons)
        {
            _boons[(int)team].CopyFrom(boons);
            _alive[(int)team] = alive;
        }

        /// <summary>The Crown as the wire tells it; when it appears is the layout's (the content's).</summary>
        public void SetCrown(CrownStatus status, Vec2 position, TeamId holder, UnitId carrier)
        {
            CrownStatus = status;
            CrownPosition = position;
            CrownHolder = holder;
            CrownCarrier = carrier;
        }

        private static int Check(int index, int count) =>
            (uint)index < (uint)count ? index : throw new System.ArgumentOutOfRangeException(nameof(index));

        /// <summary>The index of <paramref name="lane"/> among <see cref="Lane"/>, or −1.</summary>
        public int LaneIndex(Lane lane)
        {
            for (int i = 0; i < LaneCount; i++)
                if (_lanes[i] == lane) return i;
            return -1;
        }
    }
}
