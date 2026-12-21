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
        /// <summary>When this information was true.</summary>
        public readonly long SeenAtTick;

        internal Sighting(Unit u, bool visible, long seenAtTick, Vec2 position, float health)
        {
            Id = u.Id;
            Team = u.Team;
            Role = u.Role;
            Brain = u.Brain.Kind;
            Lane = u.Brain.Lane;
            Position = position;
            Radius = u.Radius;
            Health = health;
            MaxHealth = u.Stats.Get(StatId.MaxHealth);
            AttackRange = u.Stats.Get(StatId.AttackRange);
            IsInvulnerable = u.IsInvulnerable;
            Level = u.Stats.Level;
            Visible = visible;
            SeenAtTick = seenAtTick;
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
        private readonly bool[] _memoryFallen;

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
            _memoryFallen = new bool[m];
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
            foreach (Unit u in world.Units)
            {
                int slot = u.Id.Index;
                bool own = u.Team == Team;
                if (own)
                {
                    if (!u.IsDead) Add(new Sighting(u, true, tick, u.Position, u.Health));
                    continue;
                }

                bool seen = world.CanSee(Team, u); // the vision system never shows a unit hidden in a Levy
                bool remembered = _memoryGeneration[slot] == u.Id.Generation;
                if (seen)
                {
                    if (u.IsDead)
                    {
                        // Seen to fall: a Claimant is forgotten; a structure is known to be rubble.
                        _memoryGeneration[slot] = u.Role == UnitRole.Structure ? u.Id.Generation : 0;
                        _memoryFallen[slot] = u.Role == UnitRole.Structure;
                        continue;
                    }
                    Add(new Sighting(u, true, tick, u.Position, u.Health));
                    if (u.Role == UnitRole.Claimant || u.Role == UnitRole.Structure)
                    {
                        _memoryGeneration[slot] = u.Id.Generation;
                        _memoryFallen[slot] = false;
                        _memoryPosition[slot] = u.Position;
                        _memoryTick[slot] = tick;
                        _memoryHealth[slot] = u.Health;
                    }
                    continue;
                }

                if (u.Role == UnitRole.Structure)
                {
                    // On the map, so always there until seen to fall; its health only as last seen (full if never).
                    if (remembered && _memoryFallen[slot]) continue;
                    Add(new Sighting(u, false, remembered ? _memoryTick[slot] : 0, u.Position,
                        remembered ? _memoryHealth[slot] : u.Stats.Get(StatId.MaxHealth)));
                }
                else if (u.Role == UnitRole.Claimant && remembered)
                {
                    Add(new Sighting(u, false, _memoryTick[slot], _memoryPosition[slot], _memoryHealth[slot]));
                }
            }
        }

        private void Add(in Sighting s) => _now[Count++] = s;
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
    }
}
