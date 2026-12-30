using System;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Bots
{
    /// <summary>What a team knows of one unit: a copy, never the unit itself.</summary>
    public readonly struct Sighting
    {
        public readonly UnitId Id;
        public readonly TeamId Team;
        public readonly UnitRole Role;
        public readonly BrainKind Brain;
        /// <summary>The lane of a Levy or Bulwark; null otherwise.</summary>
        public readonly Lane? Lane;
        public readonly Vec2 Position;
        public readonly float Radius;
        public readonly float Health;
        public readonly float MaxHealth;
        public readonly float AttackRange;
        public readonly bool IsInvulnerable;
        /// <summary>Its level: on every scoreboard, so known even for an enemy (as last seen while in the fog).</summary>
        public readonly int Level;
        /// <summary>
        /// False for a remembered enemy Claimant and for a fogged structure: position and health are then as last
        /// seen (a structure never seen reports full health), never live.
        /// </summary>
        public readonly bool Visible;
        /// <summary>What it is if somebody set it down; null for all else.</summary>
        public readonly Devices.DeviceDefinition? Device;
        /// <summary>What it is if an ability brought it.</summary>
        public readonly Summons.SummonKind Summon;
        /// <summary>When this information was true.</summary>
        public readonly long SeenAtTick;
        /// <summary>Metres a tick it was seen to walk; none for one that is thrown or dashes, or has only just come to sight.</summary>
        public readonly Vec2 Moved;
        /// <summary>
        /// Which body of a Claimant it is, 0 the first, and how many there are. An enemy who has likenesses is as many as are in
        /// sight, the first of them by number counted for the person: which of them she is, nobody on this side knows.
        /// </summary>
        public readonly int Body, Bodies;

        /// <summary>One of its own side that only looks like a Claimant.</summary>
        public readonly bool IsLikeness;

        /// <summary>One of its own side with something on it that Capel could take upon himself.</summary>
        public readonly bool IsBurdened;

        /// <summary>A Claimant, counted once however many bodies it has.</summary>
        public bool IsPerson => Role == UnitRole.Claimant && Body == 0;

        /// <summary>The same one, walking.</summary>
        public Sighting(in Sighting seen, Vec2 moved)
        {
            this = seen;
            Moved = moved;
        }

        /// <summary>The same one of several that look alike, by the id it is shown under.</summary>
        internal Sighting(in Sighting seen, UnitId id, int body, int bodies)
        {
            this = seen;
            Id = id;
            Body = body;
            Bodies = bodies;
            IsLikeness = false;
        }

        /// <summary>A sighting from what a client was shown (<c>ClientPerception</c>), field by field.</summary>
        public Sighting(UnitId id, TeamId team, UnitRole role, BrainKind brain, Lane? lane, Vec2 position, float radius,
            float health, float maxHealth, float attackRange, bool isInvulnerable, int level, bool visible, long seenAtTick, Devices.DeviceDefinition? device = null,
            Summons.SummonKind summon = Summons.SummonKind.None, int body = 0, int bodies = 1, bool likeness = false, bool burdened = false)
        {
            IsBurdened = burdened;
            IsLikeness = likeness;
            Body = body;
            Bodies = bodies;
            Summon = summon;
            Device = device;
            Id = id;
            Team = team;
            Role = role;
            Brain = brain;
            Lane = lane;
            Position = position;
            Radius = radius;
            Health = health;
            MaxHealth = maxHealth;
            AttackRange = attackRange;
            IsInvulnerable = isInvulnerable;
            Level = level;
            Visible = visible;
            SeenAtTick = seenAtTick;
            Moved = Vec2.Zero;
        }

        internal Sighting(Unit u, bool visible, long seenAtTick, Vec2 position, float health)
            : this(u, visible, seenAtTick, position, health, u.MaxHealth, u.Stats.Level, u.IsInvulnerable)
        {
        }

        /// <summary>As last seen: the place, health, maximum health and level of then, and whether it could be hurt.</summary>
        internal Sighting(Unit u, bool visible, long seenAtTick, Vec2 position, float health, float maxHealth, int level, bool isInvulnerable)
        {
            Body = u.Body;
            Bodies = u.HasLikenesses && !u.IsLikeness ? 1 : u.BodyCount;
            IsLikeness = u.IsLikeness;
            IsBurdened = Bears(u, seenAtTick);
            Summon = u.Summon.Kind;
            Id = u.Id;
            Team = u.Team;
            Role = u.Role;
            Brain = u.Brain.Kind;
            Device = u.Device.Definition;
            Lane = u.Brain.Lane;
            Position = position;
            Radius = u.Radius;
            Health = health;
            MaxHealth = maxHealth;
            AttackRange = u.Stats.Get(StatId.AttackRange);
            IsInvulnerable = isInvulnerable;
            Level = level;
            Visible = visible;
            SeenAtTick = seenAtTick;
            Moved = Vec2.Zero;
        }

        private static bool Bears(Unit u, long tick)
        {
            if (u.Role != UnitRole.Claimant) return false;
            for (int i = 0; i < u.Statuses.Count; i++)
            {
                Statuses.StatusInstance s = u.Statuses.At(i);
                if (s.ExpiresAt > tick && Abilities.TakeOnEffect.Goes(s.Kind) && !u.BodyWith(s.Caster)) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// One team's view of the match, the only window bots have on other units (docs/BLUEPRINT.md §6.1): its own
    /// living units; enemies and monsters its fog of war shows; enemy structures always (they are on the map);
    /// and every enemy Claimant it has lost sight of, at the place and tick it was last seen, until it is seen
    /// again or seen to die. Fallen allies are left out. Fixed arrays: updating allocates nothing.
    /// </summary>
    public sealed class TeamPerception
    {
        private readonly Sighting[] _now;
        private readonly int[] _memoryGeneration; // per unit slot: the generation remembered, 0 if none
        private readonly Vec2[] _memoryPosition;
        private readonly long[] _memoryTick;
        private readonly float[] _memoryHealth;
        private readonly float[] _memoryMaxHealth;
        private readonly int[] _memoryLevel;
        private readonly bool[] _memoryFallen, _memoryInvulnerable;
        private UnitId[] _lastId; // per unit slot: who was last in sight there, where and when; grows for a client, whose slots are the server's
        private Vec2[] _lastPosition;
        private long[] _lastTick;

        public TeamId Team { get; }
        public int Count { get; private set; }
        public long Tick { get; private set; }
        public Sighting this[int index] => _now[index];

        public TeamPerception(TeamId team, int unitCapacity) : this(team, unitCapacity, memory: true)
        {
        }

        /// <summary>A frame that only ever holds copies (<see cref="CopyFrom"/>) needs no memory of its own.</summary>
        private TeamPerception(TeamId team, int unitCapacity, bool memory)
        {
            Team = team;
            _now = new Sighting[unitCapacity];
            int m = memory ? unitCapacity : 0;
            _memoryGeneration = new int[m];
            _memoryPosition = new Vec2[m];
            _memoryTick = new long[m];
            _memoryHealth = new float[m];
            _memoryMaxHealth = new float[m];
            _memoryLevel = new int[m];
            _memoryFallen = new bool[m];
            _memoryInvulnerable = new bool[m];
            _lastId = new UnitId[m];
            _lastPosition = new Vec2[m];
            _lastTick = new long[m];
        }

        internal static TeamPerception Frame(TeamId team, int unitCapacity) => new TeamPerception(team, unitCapacity, memory: false);

        /// <summary>Becomes a copy of what <paramref name="other"/> holds now (not its memory).</summary>
        internal void CopyFrom(TeamPerception other)
        {
            Array.Copy(other._now, _now, other.Count);
            Count = other.Count;
            Tick = other.Tick;
        }

        public void Update(World world)
        {
            long tick = world.Tick;
            Tick = tick;
            Count = 0;
            foreach (Unit under in world.Units)
            {
                Unit u = under.AsMeantBy(Team); // whom this side knows by that id
                int slot = under.Id.Index;
                bool own = u.Team == Team;
                if (own)
                {
                    if (!u.IsDead) Add(new Sighting(u, true, tick, u.Position, u.Health));
                    continue;
                }

                bool seen = world.CanSee(Team, u); // the vision system never shows a unit hidden in a Levy
                bool remembered = _memoryGeneration[slot] == under.Id.Generation;
                if (u.HasLikenesses)
                {
                    if (!seen && remembered && IsOver(world, u, slot, tick)) (_memoryGeneration[slot], remembered) = (0, false);
                    if (!seen && !remembered) continue;
                }
                if (seen)
                {
                    if (u.IsDead)
                    {
                        // Seen to fall: a Claimant is forgotten; a structure is known to be rubble.
                        _memoryGeneration[slot] = u.Role == UnitRole.Structure ? under.Id.Generation : 0;
                        _memoryFallen[slot] = u.Role == UnitRole.Structure;
                        continue;
                    }
                    Sighting now = new Sighting(u, true, tick, u.Position, u.Health);
                    Add(u.HasLikenesses ? AsOneOf(now, under, world) : now);
                    if (u.Role == UnitRole.Claimant || u.Role == UnitRole.Structure)
                    {
                        _memoryGeneration[slot] = under.Id.Generation;
                        _memoryFallen[slot] = false;
                        _memoryPosition[slot] = u.Position;
                        _memoryTick[slot] = tick;
                        _memoryHealth[slot] = u.Health;
                        _memoryMaxHealth[slot] = u.MaxHealth;
                        _memoryLevel[slot] = u.Stats.Level;
                        _memoryInvulnerable[slot] = u.IsInvulnerable;
                    }
                    continue;
                }

                if (u.Role == UnitRole.Structure)
                {
                    // On the map, so always there until seen to fall; its health only as last seen (full if never).
                    if (remembered && _memoryFallen[slot]) continue;
                    Add(new Sighting(u, false, remembered ? _memoryTick[slot] : 0, u.Position,
                        remembered ? _memoryHealth[slot] : u.MaxHealth));
                }
                else if (u.Role == UnitRole.Claimant && remembered)
                {
                    Sighting then = new Sighting(u, false, _memoryTick[slot], _memoryPosition[slot], _memoryHealth[slot], _memoryMaxHealth[slot], _memoryLevel[slot], _memoryInvulnerable[slot]);
                    Add(u.HasLikenesses ? AsOneOf(then, under, world) : then);
                }
            }
        }

        /// <summary>After this long one that looked like somebody seen again since is taken to have been a likeness.</summary>
        public const long LikenessMemoryTicks = 12 * SimInfo.TicksPerSecond;

        /// <summary>One of several that look alike is forgotten when it was seen to come apart, or when it is long ago and another was seen since.</summary>
        private bool IsOver(World world, Unit u, int slot, long tick)
        {
            if (CameApart(world, u, slot, tick)) return true;
            if (tick - _memoryTick[slot] <= LikenessMemoryTicks) return false;
            for (int b = 0; b < Unit.MaxBodies; b++)
                if (u.Whole.BodyAt(b) is Unit other && other.Id.Index != slot && LastSeen(world, other, tick) is long then &&
                    (then > _memoryTick[slot] || (then == _memoryTick[slot] && other.Id.Index < slot))) return true;
            return false;
        }

        /// <summary>It broke where this side saw it: not one that went out of its sight in that very tick, as a player is told (<see cref="FallenLog"/>).</summary>
        private bool CameApart(World world, Unit u, int slot, long tick) => u.IsAway && _memoryTick[slot] >= tick - 1 && world.SawLast(Team, u);

        /// <summary>When the one that goes by this unit's id was last seen, now included, whether its turn has come yet or not; -1 if there is none.</summary>
        private long LastSeen(World world, Unit under, long tick)
        {
            Unit u = under.AsMeantBy(Team);
            int slot = under.Id.Index;
            if (world.CanSee(Team, u)) return u.IsDead ? -1 : tick;
            return _memoryGeneration[slot] != under.Id.Generation || CameApart(world, u, slot, tick) ? -1 : _memoryTick[slot];
        }

        /// <summary>An enemy who has likenesses, by the id shown: the how-manieth it is of how many in sight, and nothing of who is she.</summary>
        private Sighting AsOneOf(in Sighting seen, Unit under, World world)
        {
            int before = 0, all = 0;
            for (int i = 0; i < Count; i++) if (_now[i].Role == UnitRole.Claimant && under.Whole.BodyWith(_now[i].Id)) before++;
            for (int b = 0; b < Unit.MaxBodies; b++) if (under.Whole.BodyAt(b) is Unit other && world.CanSee(Team, other)) all++;
            return new Sighting(in seen, under.Id, before, Math.Max(1, all));
        }

        /// <summary>Nobody walks farther in a tick: who does is thrown, dashes or comes out of a passage.</summary>
        private const float FastestWalk = 0.35f;
        /// <summary>Longer out of sight than this, and nothing is known of how it walks.</summary>
        private const int WalkMemoryTicks = 3;

        private void Add(in Sighting s)
        {
            ref Sighting now = ref _now[Count++];
            now = s;
            if (!s.Visible) return;
            int slot = s.Id.Index;
            if (slot >= _lastId.Length)
            {
                int room = Math.Max(slot + 1, 2 * _lastId.Length);
                Array.Resize(ref _lastId, room);
                Array.Resize(ref _lastPosition, room);
                Array.Resize(ref _lastTick, room);
            }
            long since = Tick - _lastTick[slot];
            if (_lastId[slot] == s.Id && since > 0 && since <= WalkMemoryTicks)
            {
                Vec2 moved = (s.Position - _lastPosition[slot]) * (1f / since);
                if (moved.LengthSquared <= FastestWalk * FastestWalk) now = new Sighting(in s, moved);
            }
            _lastId[slot] = s.Id;
            _lastPosition[slot] = s.Position;
            _lastTick[slot] = Tick;
        }

        /// <summary>
        /// Starts filling it from outside a world, as a client does from its snapshots: <see cref="Append"/> each
        /// sighting next, in unit slot order as <see cref="Update"/> lists them.
        /// </summary>
        public void Begin(long tick)
        {
            Tick = tick;
            Count = 0;
        }

        public void Append(in Sighting s)
        {
            if (Count >= _now.Length) throw new InvalidOperationException("more sightings than unit slots");
            if (Count > 0 && s.Id.Index <= _now[Count - 1].Id.Index) throw new ArgumentException("sightings go in slot order", nameof(s));
            Add(in s);
        }
    }

    /// <summary>
    /// A team's perception as it was over the last <c>depth</c> ticks, so a bot can think with an older picture:
    /// reaction time as a delay on perception (docs/BLUEPRINT.md §6.2). Frames are fixed arrays reused in a ring;
    /// updating allocates nothing.
    /// </summary>
    public sealed class PerceptionHistory
    {
        private readonly TeamPerception[] _frames;
        private int _next;
        private int _filled;

        public TeamPerception Live { get; }
        /// <summary>The oldest delay it can serve, in ticks.</summary>
        public int Depth { get; }

        public PerceptionHistory(TeamId team, int unitCapacity, int depth)
        {
            if (depth < 0) throw new ArgumentOutOfRangeException(nameof(depth), depth, "0 or more");
            Depth = depth;
            Live = new TeamPerception(team, unitCapacity);
            _frames = new TeamPerception[depth + 1];
            for (int i = 0; i < _frames.Length; i++) _frames[i] = TeamPerception.Frame(team, unitCapacity);
        }

        /// <summary>Refreshes the live perception and keeps a copy of it. Call once a tick.</summary>
        public void Update(World world)
        {
            Live.Update(world);
            Record();
        }

        /// <summary>
        /// Keeps a copy of <see cref="Live"/> as it is: for a perception filled from outside a world (a client's,
        /// through <see cref="TeamPerception.Begin"/>), once each time it is filled. <see cref="Update"/> calls it.
        /// </summary>
        public void Record()
        {
            if (Depth == 0) return;
            _frames[_next].CopyFrom(Live);
            _next = (_next + 1) % _frames.Length;
            if (_filled < _frames.Length) _filled++;
        }

        /// <summary>
        /// The newest frame at least <paramref name="ticks"/> old; early in a match, before there is one, the
        /// oldest it has. 0 is the live perception.
        /// </summary>
        public TeamPerception Ago(int ticks)
        {
            if (ticks < 0 || ticks > Depth) throw new ArgumentOutOfRangeException(nameof(ticks), ticks, $"0..{Depth}");
            if (ticks == 0 || _filled == 0) return Live;
            long wanted = Live.Tick - ticks;
            TeamPerception oldest = _frames[(_next - _filled + _frames.Length) % _frames.Length];
            for (int back = 1; back <= _filled; back++) // newest first
            {
                TeamPerception frame = _frames[(_next - back + _frames.Length) % _frames.Length];
                if (frame.Tick <= wanted) return frame;
            }
            return oldest;
        }
    }

    /// <summary>
    /// Everything a bot may use on its turn to think: its own Claimant (full detail: it is the player's own
    /// character), its team's perception, the shop, and the command queue. Deliberately no <see cref="World"/>.
    /// </summary>
    public sealed class BotContext
    {
        public long Tick { get; internal set; }
        /// <summary>Its own Claimant, as a copy: never the live unit, so a bot in a client can be given one too.</summary>
        public BotSelf Me { get; internal set; } = null!;
        public TeamPerception Perception { get; internal set; } = null!;
        public Items.Shop? Shop { get; internal set; }
        public Commands.CommandQueue Commands { get; internal set; } = null!;
        /// <summary>What every player knows from the screen: objective timers and who wears the crown.</summary>
        public MatchNews News { get; internal set; } = null!;
        /// <summary>Its team brain's plan: <see cref="TeamBrain.DutyOf"/> its own Claimant.</summary>
        public TeamBrain Team { get; internal set; } = null!;

        /// <summary>Sets everything at once, for bots fed from outside a world: a client's, from its snapshots.</summary>
        public void Set(long tick, BotSelf me, TeamPerception perception, Items.Shop? shop, Commands.CommandQueue commands,
            MatchNews news, TeamBrain team)
        {
            Tick = tick;
            Me = me ?? throw new ArgumentNullException(nameof(me));
            Perception = perception ?? throw new ArgumentNullException(nameof(perception));
            Shop = shop;
            Commands = commands ?? throw new ArgumentNullException(nameof(commands));
            News = news ?? throw new ArgumentNullException(nameof(news));
            Team = team ?? throw new ArgumentNullException(nameof(team));
        }
    }
}
