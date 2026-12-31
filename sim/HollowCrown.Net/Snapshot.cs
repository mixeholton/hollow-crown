using System;
using HollowCrown.Sim;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Terrain;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Vision;

namespace HollowCrown.Net
{
    /// <summary>What a unit is seen to be doing (protocol 11).</summary>
    public enum ActKind : byte
    {
        None,
        Attack,
        Cast,
        Recall,
        /// <summary>Channelling the Hollow Crown.</summary>
        Claim,
    }

    /// <summary>What one team is shown of one unit: everything a client draws, nothing it may not know.</summary>
    public struct UnitView
    {
        public UnitId Id;
        public int Archetype;
        public TeamId Team;
        public UnitRole Role;
        public Vec2 Position;
        /// <summary>One of 256 directions (<see cref="Quantize.ToAngle"/>).</summary>
        public int Facing;
        public bool IsDead;
        public int Health, MaxHealth, Shield;
        /// <summary>Claimants only; 0 for everything else.</summary>
        public int Resource, MaxResource, Level;
        /// <summary>One bit per entry of <see cref="Snapshot.ShownStatuses"/>.</summary>
        public int Statuses;
        /// <summary>How much of its sight a Nearsight takes, in percent (protocol 9); 0 without one.</summary>
        public int Dim;
        /// <summary>
        /// Hidden inside an allied Levy (Kesh's Turncloak, <see cref="HiddenState"/>). The enemy cannot see a hidden unit,
        /// so only its own team is ever sent one with this set. Brush is not on the wire: the map says where it is.
        /// </summary>
        public bool Hidden;
        /// <summary>A Levy's or Bulwark's lane as <see cref="WireContent.LaneIndex"/> numbers it; 0 for none. Fixed for a unit's life.</summary>
        public int Lane;
        /// <summary>Takes no damage now (a monster walking home to reset, say): on screen, so on the wire.</summary>
        public bool Invulnerable;
        /// <summary>
        /// What it last began, kept <see cref="Snapshot.ActTicksAfterBlow"/> after the blow for what follows it; None if
        /// it was called off. The rest is 0 without one.
        /// </summary>
        public ActKind Act;
        /// <summary>The ability slot of a cast; 0 for anything else.</summary>
        public int ActSlot;
        /// <summary>The first snapshot tick that shows it.</summary>
        public uint ActTick;
        /// <summary>Ticks from <see cref="ActTick"/> to the blow of an attack or a cast; 0 for a channel.</summary>
        public int ActWindup;

        /// <summary>The ability slot being wound up on <paramref name="tick"/> (the snapshot's), or −1.</summary>
        public readonly int CastingSlot(long tick) => Act == ActKind.Cast && tick < (long)ActTick + ActWindup ? ActSlot : -1;
    }

    /// <summary>One projectile as a team is shown it.</summary>
    public struct ProjectileView
    {
        /// <summary>Its pool slot: the same shot keeps it while it flies.</summary>
        public int Slot;
        public ProjectileKind Kind;
        public TeamId Team;
        /// <summary>The ability that launched it (a <see cref="WireContent"/> number), 0 for an auto-attack.</summary>
        public int Ability;
        public int Rank;
        /// <summary>Who fired it, or none if this team cannot see them: a shot out of the fog does not name its caster.</summary>
        public UnitId Source;
        public Vec2 Position;
        /// <summary>A line shot's heading, one of 256 directions; 0 for homing shots.</summary>
        public int Heading;
        /// <summary>A homing shot's target, or none if this team cannot see it.</summary>
        public UnitId Target;
    }

    /// <summary>One ground area as a team is shown it.</summary>
    public struct AreaView
    {
        public int Slot;
        public TeamId Team;
        public int Ability;
        public int Rank;
        /// <summary>Who placed it, or none if this team cannot see them.</summary>
        public UnitId Source;
        public Vec2 Center;
        /// <summary>Radius in centimetres.</summary>
        public int RadiusCm;
        public int TicksLeft;
        /// <summary>Nobody outside sees into it.</summary>
        public bool Dark;
    }

    /// <summary>One of the team's own lanterns (<see cref="VisionSources"/>): a circle it sees whoever stands there.</summary>
    public struct LanternView
    {
        public Vec2 Center;
        /// <summary>Radius in centimetres.</summary>
        public int RadiusCm;
    }

    /// <summary>A wall raised during the match (<see cref="Sim.Terrain.TerrainWalls"/>) as a team is shown it: its middle line and how thick it is.</summary>
    public struct WallView
    {
        public TeamId Team;
        public Vec2 From, To;
        /// <summary>Thickness in centimetres.</summary>
        public int ThicknessCm;
        /// <summary>A curtain: one walks through it.</summary>
        public bool Cloth;
        /// <summary>The first tick it no longer stands on.</summary>
        public uint Until;
    }

    /// <summary>What one of the team's own Claimants did to one unit in one tick (<see cref="Sim.Combat.HitLog"/>).</summary>
    public struct StrikeView
    {
        public uint Tick;
        public UnitId Source, Target;
        /// <summary>What shields and health lost by it, 1 at least.</summary>
        public int Amount;
        public bool Killed;
        /// <summary>The bounty a kill paid; 0 for a Claimant, whose worth the kill feed settles.</summary>
        public int Gold;
    }

    /// <summary>One cast as a team is shown it (<see cref="CastLog"/>): winding up, or gone off a moment ago.</summary>
    public struct CastView
    {
        /// <summary>When it began, and the ticks from there until it goes off.</summary>
        public uint Tick;
        public int Windup;
        public TeamId Team;
        /// <summary>The ability, as <see cref="WireContent.Ability"/> numbers it; never 0.</summary>
        public int Ability;
        public int Rank;
        /// <summary>Who casts and on whom; none if this team cannot see them, or it is cast on nobody.</summary>
        public UnitId Source, Target;
        /// <summary>Where it lands; the caster's own place for one cast on itself or in a direction.</summary>
        public Vec2 At;
    }

    /// <summary>What only a Claimant's own team is shown: purse, experience, cooldowns, Regalia.</summary>
    public sealed class ClaimantPrivate
    {
        /// <summary>Where this Claimant is in the snapshot's unit list.</summary>
        public int View;
        public int Gold, Experience, SkillPoints;
        /// <summary>Ticks until respawn; 0 while alive.</summary>
        public int RespawnTicks;
        public readonly int[] Ranks = new int[AbilitySlots.Count];
        /// <summary>The role it plays.</summary>
        public ClaimantRole Calling;
        /// <summary>The spells it has chosen, by <see cref="WireContent.SpellIndex"/>; 0 for none.</summary>
        public readonly int[] Spells = new int[SpellCatalogue.Places];
        /// <summary>Ticks until each ability is ready; 0 when it is.</summary>
        public readonly int[] CooldownTicks = new int[AbilitySlots.Count];
        /// <summary>Each inventory slot's Regalia as catalogue index + 1; 0 for empty.</summary>
        public readonly int[] Regalia = new int[Inventory.Slots];
        /// <summary>How often each of them has grown.</summary>
        public readonly int[] Grown = new int[Inventory.Slots];
        /// <summary>The piece its last trade in this visit to the shop was about, as catalogue index + 1, which it may undo; 0 for none.</summary>
        public int Undoes;
        /// <summary>That trade was a sale.</summary>
        public bool UndoesSale;
        /// <summary>The draught it is under as catalogue index + 1, 0 for none, and the ticks it still works.</summary>
        public int Draught, DraughtTicks;
        /// <summary>Ticks until what it holds may heal it again when it is nearly down (<see cref="Healing"/>).</summary>
        public int RallyTicks;
        /// <summary>The order it is carrying out: what its player last told it, until done. The point quantised.</summary>
        public OrderType Order;
        public int OrderSlot;
        public UnitId OrderTarget;
        public Vec2 OrderPoint;
        /// <summary>Ticks since something last hit it; −1 if nothing has since it last spawned.</summary>
        public int HitTicksAgo = -1;
        /// <summary>
        /// What its own client needs to predict its steps (protocol 8): the speed it walks at now (slows taken off), in
        /// millimetres a second; whether it may walk (not stunned, rooted, knocked up or setting up a ballista); and
        /// whether a dash or knockback is moving it instead of its own feet.
        /// </summary>
        public int MoveSpeedMm;
        public bool CanMove;
        public bool Displaced;
        /// <summary>The enemy Bulwark that has it for its target; one of them, when several do; None for none.</summary>
        public UnitId AimedAtBy;
        /// <summary>Its stats now, in hundredths, in <see cref="OwnStats"/>' order.</summary>
        public readonly int[] Stats = new int[OwnStats.Count];

        /// <summary>The move speed in metres a second, as the wire carries it.</summary>
        public float MoveSpeed => MoveSpeedMm / 1000f;
    }

    /// <summary>
    /// The world as one team may see it on one tick (docs/BLUEPRINT.md §3): its own units always, others only while
    /// <see cref="World.CanSee"/> says so; gold, cooldowns and Regalia for its own Claimants only. Encoded in full here;
    /// deltas against an acknowledged snapshot come later. One instance is reused: capturing, writing and reading
    /// never allocate.
    /// </summary>
    public sealed partial class Snapshot
    {
        public const int MaxUnits = CommandCodec.UnitIndexLimit;
        public const int MaxClaimants = 5;
        public const int MaxRank = 7;
        public const int MaxProjectiles = World.DefaultProjectileCapacity;
        public const int MaxAreas = World.DefaultAreaCapacity;
        public const int MaxLanterns = VisionSources.DefaultCapacity;
        public const int MaxWalls = TerrainWalls.DefaultCapacity;
        /// <summary>Strikes told at once; with more in <see cref="StrikeTicks"/>, the latest.</summary>
        public const int MaxStrikes = 127;
        /// <summary>
        /// A strike is told in every snapshot of this many ticks (0.4 s), its own the first: so a client that missed
        /// eleven in a row still hears of it.
        /// </summary>
        public const int StrikeTicks = 12;
        /// <summary>Casts told at once; with more, the latest.</summary>
        public const int MaxCasts = 63;
        /// <summary>A cast is told while it winds up and in this many snapshots from the one it goes off in (0.67 s).</summary>
        public const int CastTicks = 20;
        public const int MaxAbilityRank = Sim.Abilities.AbilityLibrary.MaxAllowedRank;
        /// <summary>The fastest walk the wire carries, 30 m/s, in millimetres a second: far past any Claimant's.</summary>
        public const int MaxMoveSpeedMm = 30_000;

        /// <summary>The statuses a client draws, in bit order. Damage over time and stat changes show in numbers instead.</summary>
        public static readonly StatusKind[] ShownStatuses =
        {
            StatusKind.Stun, StatusKind.Root, StatusKind.Slow, StatusKind.Silence, StatusKind.KnockUp, StatusKind.Nearsight, StatusKind.Blind, StatusKind.Tipsy,
        };

        /// <summary>A status's bit in <see cref="UnitView.Statuses"/>; 0 for one that is not shown.</summary>
        public static int StatusBit(StatusKind kind)
        {
            int index = Array.IndexOf(ShownStatuses, kind);
            return index < 0 ? 0 : 1 << index;
        }

        private readonly UnitView[] _units = new UnitView[MaxUnits];
        private readonly ClaimantPrivate[] _private = new ClaimantPrivate[MaxClaimants];
        private readonly ProjectileView[] _projectiles = new ProjectileView[MaxProjectiles];
        private readonly AreaView[] _areas = new AreaView[MaxAreas];
        private readonly LanternView[] _lanterns = new LanternView[MaxLanterns];
        private readonly WallView[] _walls = new WallView[MaxWalls];
        private readonly StrikeView[] _strikes = new StrikeView[MaxStrikes];
        private readonly CastView[] _casts = new CastView[MaxCasts];
        private PublicNews _news = new PublicNews(), _readNews = new PublicNews();
        private PublicScore _score = new PublicScore(), _readScore = new PublicScore();
        [ThreadStatic] private static MatchNews? t_source; // one per capturing thread, made at its first capture

        public Snapshot()
        {
            for (int i = 0; i < _private.Length; i++) _private[i] = new ClaimantPrivate();
        }

        public uint Tick { get; private set; }
        public TeamId Team { get; private set; }
        public MatchResult Result { get; private set; }
        public CrownStatus CrownStatus { get; private set; }
        /// <summary>False while the Crown is worn by someone this team cannot see.</summary>
        public bool CrownSeen { get; private set; }
        public Vec2 CrownPosition { get; private set; }
        /// <summary>The wearer, if this team can see them; otherwise none.</summary>
        public UnitId CrownCarrier { get; private set; }

        /// <summary>
        /// Not part of the view: the last input frame the server took from the client this copy is sent to (its
        /// resends can stop there). Set by the server just before writing; read with the message; never compared.
        /// </summary>
        public ushort InputAck { get; set; }

        /// <summary>The public news as this team is told it: timers, sieges, Bulwarks, the scoreboard.</summary>
        public PublicNews News => _news;

        /// <summary>The scoreboard and the last deaths, the same for both teams.</summary>
        public PublicScore Score => _score;
        public int Count { get; private set; }
        public ref readonly UnitView this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _units[index];
            }
        }

        public int ProjectileCount { get; private set; }
        public ref readonly ProjectileView Projectile(int index)
        {
            if ((uint)index >= (uint)ProjectileCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _projectiles[index];
        }

        public int AreaCount { get; private set; }
        public ref readonly AreaView Area(int index)
        {
            if ((uint)index >= (uint)AreaCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _areas[index];
        }

        /// <summary>This team's burning lanterns. The enemy's are never sent: nobody is told they are being watched.</summary>
        public int LanternCount { get; private set; }
        public ref readonly LanternView Lantern(int index)
        {
            if ((uint)index >= (uint)LanternCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _lanterns[index];
        }

        /// <summary>The raised walls that stand: this team's own, and the others of which it sees any part.</summary>
        public int WallCount { get; private set; }
        public ref readonly WallView Wall(int index)
        {
            if ((uint)index >= (uint)WallCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _walls[index];
        }

        /// <summary>What the team's own Claimants hit in the last <see cref="StrikeTicks"/>, oldest first.</summary>
        public int StrikeCount { get; private set; }
        public ref readonly StrikeView Strike(int index)
        {
            if ((uint)index >= (uint)StrikeCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _strikes[index];
        }

        /// <summary>The casts winding up and just gone off, in the order they began: this team's, and of the other what it sees.</summary>
        public int CastCount { get; private set; }
        public ref readonly CastView Cast(int index)
        {
            if ((uint)index >= (uint)CastCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _casts[index];
        }

        public int PrivateCount { get; private set; }
        public ClaimantPrivate Private(int index)
        {
            if ((uint)index >= (uint)PrivateCount) throw new ArgumentOutOfRangeException(nameof(index));
            return _private[index];
        }

        /// <summary>Takes <paramref name="team"/>'s view of <paramref name="world"/> as it stands.</summary>
        public void Capture(World world, TeamId team, WireContent content)
        {
            if (team != TeamId.Team1 && team != TeamId.Team2) throw new ArgumentOutOfRangeException(nameof(team));
            IsValid = true;
            long tick = world.Tick;
            Tick = (uint)tick;
            Team = team;
            Result = world.Result;
            Count = 0;
            PrivateCount = 0;
            foreach (Unit slot in world.Units)
            {
                Unit u = slot.AsMeantBy(team); // in the order of the ids it is told
                if (!world.CanSee(team, u)) continue;
                ref UnitView v = ref _units[Count];
                v.Id = slot.Id;
                v.Archetype = content.ArchetypeIndex(u.LooksLike(team));
                v.Team = u.Team;
                v.Role = u.Role;
                v.Position = Quantize.Point(u.Position);
                v.Facing = Quantize.ToAngle(u.Facing);
                v.IsDead = u.IsDead;
                v.Health = u.IsDead ? 0 : Quantize.ToWhole(u.Health);
                v.MaxHealth = Quantize.ToWhole(u.MaxHealth);
                v.Shield = Quantize.ToWhole(u.Shields.Total);
                bool claimant = u.Role == UnitRole.Claimant;
                v.Resource = claimant ? Quantize.ToWhole(u.Resource) : 0;
                v.MaxResource = claimant ? Quantize.ToWhole(u.Stats.Get(StatId.MaxResource)) : 0;
                v.Level = claimant ? u.Stats.Level : 0;
                v.Statuses = 0;
                for (int s = 0; s < ShownStatuses.Length; s++)
                    if (u.Statuses.Has(ShownStatuses[s], tick)) v.Statuses |= 1 << s;
                v.Dim = (int)MathF.Round(100f * u.Statuses.Strongest(StatusKind.Nearsight, tick)); // 0 to 1, as the list keeps it
                v.Hidden = u.Hidden.IsActive;
                v.Lane = content.LaneIndex(u.Brain.Lane);
                v.Invulnerable = u.IsInvulnerable;
                CaptureAct(u, ref v, tick);

                if (claimant && !u.IsOther && u.Team == team && PrivateCount < MaxClaimants)
                {
                    ClaimantPrivate p = _private[PrivateCount++];
                    p.View = Count;
                    p.Gold = Math.Max(0, u.Gold);
                    p.Experience = Quantize.ToWhole(u.Experience);
                    p.SkillPoints = Math.Max(0, u.SkillPoints);
                    p.RespawnTicks = u.IsDead ? (int)Math.Min(int.MaxValue, Math.Max(0, u.RespawnAtTick - tick)) : 0;
                    for (int a = 0; a < AbilitySlots.Count; a++)
                    {
                        AbilitySlot ability = u.Abilities[a];
                        p.Ranks[a] = Math.Min(MaxRank, ability.Rank);
                        p.CooldownTicks[a] = (int)Math.Min(int.MaxValue, Math.Max(0, ability.ReadyAtTick - tick));
                    }
                    p.Calling = u.Calling;
                    for (int s = 0; s < p.Spells.Length; s++) p.Spells[s] = content.SpellIndex(u.Abilities[SpellCatalogue.FirstSlot + s].Definition);
                    for (int r = 0; r < Inventory.Slots; r++)
                    {
                        RegaliaDefinition? item = u.Regalia[r];
                        p.Regalia[r] = item == null ? 0 : item.Index + 1;
                        p.Grown[r] = u.Regalia.Grown(r);
                    }
                    p.Undoes = u.Regalia.Trades?.Last is RegaliaDefinition last ? last.Index + 1 : 0;
                    p.UndoesSale = u.Regalia.Trades?.WasSale ?? false;
                    p.DraughtTicks = (int)u.Regalia.DraughtTicks(tick);
                    p.Draught = p.DraughtTicks == 0 ? 0 : u.Regalia.Draught!.Index + 1;
                    p.RallyTicks = (int)Math.Max(0, u.Regalia.RallyReadyAt - tick);
                    p.Order = u.Order.Type;
                    p.OrderSlot = u.Order.Slot; // 0 for any order but a cast
                    p.OrderTarget = u.OrderAsTold.Target;
                    p.OrderPoint = Quantize.Point(u.Order.Point);
                    p.HitTicksAgo = u.LastAttackedAtTick > 0 ? (int)Math.Min(int.MaxValue, Math.Max(0, tick - u.LastAttackedAtTick)) : -1;
                    p.MoveSpeedMm = SpeedMm(u.MoveSpeed(tick));
                    p.CanMove = u.CanMove(tick);
                    p.Displaced = u.Displacement.IsActive;
                    OwnStats.Capture(u.Stats, p.Stats);
                }
                Count++;
            }

            CaptureAims(world, team);
            CaptureProjectiles(world, team, content);
            CaptureAreas(world, team, content);
            CaptureLanterns(world.Lanterns, team);
            CaptureWalls(world, team);
            CaptureMarks(world, team);
            CaptureStrikes(world.Combat.Hits, team, tick);
            CaptureCasts(world, team, content, tick);
            CaptureFallen(world.Fallen, team, tick);
            CapturePings(world.Pings, team, tick);
            CaptureJourneys(world, team, tick);
            _score.Capture(world, team, content);
            MatchNews source = t_source ??= new MatchNews();
            source.Update(world);
            _news.Capture(source, team);
            _news.Capture(world.Practice);

            CrownState? crown = world.Crown;
            CrownStatus = crown?.Status ?? CrownStatus.Absent;
            CrownSeen = true;
            CrownPosition = Vec2.Zero;
            CrownCarrier = UnitId.None;
            if (crown != null && crown.Status == CrownStatus.OnGround)
            {
                CrownPosition = Quantize.Point(crown.Position); // a crown on the ground is public: it lights the map
            }
            else if (crown != null && crown.Status == CrownStatus.Carried)
            {
                bool seen = world.Units.TryGet(crown.Carrier, out Unit? wearer) && world.CanSee(team, wearer);
                CrownSeen = seen;
                if (seen)
                {
                    CrownCarrier = wearer!.IdFor(team);
                    CrownPosition = Quantize.Point(crown.Position);
                }
            }
        }

        /// <summary>Told though the Bulwark be out of sight: whom it shoots at will feel it.</summary>
        private void CaptureAims(World world, TeamId team)
        {
            for (int i = 0; i < PrivateCount; i++) _private[i].AimedAtBy = UnitId.None;
            foreach (Unit u in world.Units)
            {
                if (u.Brain.Kind != BrainKind.Bulwark || u.IsDead || u.Team == team || u.Order.Type != OrderType.Attack || !world.Units.TryGet(u.Order.Target, out Unit? aimed) || aimed.IsLikeness) continue;
                for (int i = 0; i < PrivateCount; i++)
                {
                    ClaimantPrivate p = _private[i];
                    if (p.AimedAtBy.IsNone && _units[p.View].Id == aimed!.Whole.Id && !_units[p.View].IsDead) p.AimedAtBy = u.Id;
                }
            }
        }

        /// <summary>Line shots are sent while their position is in this team's sight; homing shots likewise.</summary>
        private void CaptureProjectiles(World world, TeamId team, WireContent content)
        {
            ProjectileCount = 0;
            foreach (Projectile p in world.Projectiles)
            {
                if (p.Slot >= MaxProjectiles) continue; // a pool bigger than the wire carries: not in a real match
                if (p.Team != team && !SeesPoint(world, team, p.Position)) continue;
                ref ProjectileView v = ref _projectiles[ProjectileCount++];
                v.Slot = p.Slot;
                v.Kind = p.Kind;
                v.Team = p.Team;
                v.Ability = content.AbilityIndex(p.Ability);
                v.Rank = Math.Max(0, Math.Min(MaxAbilityRank, p.Rank));
                v.Source = Shown(world, team, p.Team, p.Source, p.Guise);
                v.Position = Quantize.Point(p.Position);
                v.Heading = p.Kind == ProjectileKind.Line ? Quantize.ToAngle(p.Direction) : 0;
                v.Target = p.Kind == ProjectileKind.Homing ? Shown(world, team, p.Target) : UnitId.None;
            }
        }

        /// <summary>True if the team sees any of eight points just outside the circle: how it knows of soot it cannot see into.</summary>
        private static bool SeesRim(World world, TeamId team, Vec2 center, float radius)
        {
            float far = radius + 1.5f, slant = far * 0.7071f;
            for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
            {
                if (i == 0 && j == 0) continue;
                float reach = i == 0 || j == 0 ? far : slant;
                if (SeesPoint(world, team, center + new Vec2(i * reach, j * reach))) return true;
            }
            return false;
        }

        /// <summary>Areas are sent while their centre is in this team's sight, dark ones while their rim is.</summary>
        private void CaptureAreas(World world, TeamId team, WireContent content)
        {
            AreaCount = 0;
            long tick = world.Tick;
            foreach (GroundArea a in world.Areas)
            {
                if (a.Slot >= MaxAreas) continue;
                if (a.Team != team && !SeesPoint(world, team, a.Center) && !(a.IsDark && SeesRim(world, team, a.Center, a.Radius))) continue;
                ref AreaView v = ref _areas[AreaCount++];
                v.Slot = a.Slot;
                v.Team = a.Team;
                v.Ability = content.AbilityIndex(a.Ability);
                v.Rank = Math.Max(0, Math.Min(MaxAbilityRank, a.Rank));
                v.Source = Shown(world, team, a.Team, a.Source, a.Guise);
                v.Center = Quantize.Point(a.Center);
                v.RadiusCm = (int)Math.Min(int.MaxValue, Math.Ceiling(a.Radius * Quantize.CoordinateScale));
                v.TicksLeft = (int)Math.Min(int.MaxValue, Math.Max(0, a.EndTick - tick));
                v.Dark = a.IsDark;
            }
        }

        private void CaptureLanterns(VisionSources lanterns, TeamId team)
        {
            LanternCount = 0;
            for (int i = 0; i < lanterns.Capacity && LanternCount < MaxLanterns; i++)
            {
                if (!lanterns.IsActive(i) || lanterns.TeamAt(i) != team) continue;
                ref LanternView v = ref _lanterns[LanternCount++];
                v.Center = Quantize.Point(lanterns.CentreAt(i));
                v.RadiusCm = (int)MathF.Round(lanterns.RadiusAt(i) * Quantize.CoordinateScale);
            }
        }

        private void CaptureWalls(World world, TeamId team)
        {
            WallCount = 0;
            TerrainWalls walls = world.Terrain;
            for (int i = 0; i < walls.Capacity && WallCount < MaxWalls; i++)
            {
                if (!walls.IsActive(i) || walls.ExpiresAt(i) <= world.Tick) continue;
                Vec2 from = walls.End(i, false), to = walls.End(i, true);
                if (walls.TeamAt(i) != team && !SeesAny(world, team, from, to)) continue;
                ref WallView v = ref _walls[WallCount++];
                v.Team = walls.TeamAt(i);
                v.From = Quantize.Point(from);
                v.To = Quantize.Point(to);
                v.ThicknessCm = (int)MathF.Round(walls.Thickness(i) * Quantize.CoordinateScale);
                v.Cloth = walls.IsCloth(i);
                v.Until = (uint)Math.Min(uint.MaxValue, walls.ExpiresAt(i));
            }
        }

        private void CaptureStrikes(HitLog hits, TeamId team, long tick)
        {
            int first = hits.Count, count = 0;
            while (first > 0 && count < MaxStrikes && hits[first - 1].Tick > tick - StrikeTicks)
                if (hits[--first].Team == team) count++;
            StrikeCount = 0;
            for (int i = first; i < hits.Count; i++)
            {
                ref readonly LoggedHit h = ref hits[i];
                if (h.Team != team) continue;
                ref StrikeView v = ref _strikes[StrikeCount++];
                v.Tick = (uint)h.Tick;
                v.Source = h.Source;
                v.Target = h.Target;
                v.Amount = Quantize.ToWhole(h.Amount); // rounded up: never a hit for nothing
                v.Killed = h.Killed;
                v.Gold = h.Gold;
                for (int k = StrikeCount - 1; k > 0 && Before(in _strikes[k], in _strikes[k - 1]); k--) (_strikes[k], _strikes[k - 1]) = (_strikes[k - 1], _strikes[k]);
            }
        }

        private void CaptureCasts(World world, TeamId team, WireContent content, long tick)
        {
            CastLog casts = world.Casts;
            int first = casts.Count, count = 0;
            while (first > 0 && count < MaxCasts)
                if (Told(world, team, in casts[--first], tick)) count++;
            CastCount = 0;
            for (int i = first; i < casts.Count; i++)
            {
                ref readonly LoggedCast c = ref casts[i];
                if (!Told(world, team, in c, tick)) continue;
                int ability = content.AbilityIndex(c.Ability.Id);
                if (ability == 0) continue;
                ref CastView v = ref _casts[CastCount++];
                v.Tick = (uint)c.BeganAtTick;
                v.Windup = Math.Min(MaxActWindup, c.WindupTicks);
                v.Team = c.Team;
                v.Ability = ability;
                v.Rank = c.Rank;
                v.Source = Shown(world, team, c.Team, c.Caster, c.CasterGuise);
                v.Target = world.Units.TryGet(c.Target, out Unit? target) ? Shown(world, team, target.Team, c.Target, c.TargetGuise) : UnitId.None;
                v.At = Quantize.Point(c.At);
                for (int k = CastCount - 1; k > 0 && Before(in _casts[k], in _casts[k - 1]); k--) (_casts[k], _casts[k - 1]) = (_casts[k - 1], _casts[k]);
            }
        }

        /// <summary>
        /// What one with likenesses does or suffers in one tick with all of them stands in the logs in the order of her bodies, she
        /// before them. It is told in the order of the ids it is told by.
        /// </summary>
        private static bool Before(in StrikeView a, in StrikeView b) => a.Tick == b.Tick && a.Source == b.Source && a.Target.Index < b.Target.Index;
        private static bool Before(in CastView a, in CastView b) => a.Tick == b.Tick && a.Team == b.Team && a.Ability == b.Ability && a.Source.Index < b.Source.Index;

        /// <summary>
        /// Whether a cast is told to <paramref name="team"/>. Its own always. The enemy's: on ground this team sees, whoever
        /// casts it and from wherever, for it is about to land there; on one of its own units; and otherwise if it sees
        /// both the caster and whom it is cast on. So Kesh gone into a Levy does not give himself away by it.
        /// </summary>
        private static bool Told(World world, TeamId team, in LoggedCast c, long tick)
        {
            long since = tick - c.BeganAtTick - Math.Min(MaxActWindup, c.WindupTicks);
            if (since >= CastTicks) return false;
            if (c.Team != team && c.Ability.Secret) return false;
            bool known = world.Units.TryGet(c.Team == team ? c.Caster : c.CasterGuise, out Unit? caster);
            caster = caster?.AsMeantBy(team);
            // Called off: it has not gone off, and nobody is casting it.
            if (!c.WentOff && (c.Dropped || !known || caster!.IsDead || !caster.Casting.IsActive)) return false;
            if (c.Team == team) return true;
            if (c.Ability.Targeting.Type == TargetingType.Point && SeesPoint(world, team, c.At)) return true;
            if (c.Target.IsNone) return known && world.CanSee(team, caster!);
            return world.Units.TryGet(c.TargetGuise, out Unit? target) && ((target = target.AsMeantBy(team)).Team == team || known && world.CanSee(team, caster!) && world.CanSee(team, target));
        }

        /// <summary>Whether a team sees the line anywhere: looked at every quarter of it, two metres at most.</summary>
        private static bool SeesAny(World world, TeamId team, Vec2 from, Vec2 to)
        {
            for (int k = 0; k <= 4; k++)
                if (SeesPoint(world, team, from + (to - from) * (k * 0.25f))) return true;
            return false;
        }

        private static bool SeesPoint(World world, TeamId team, Vec2 point) => world.Vision == null || world.Vision.Sees(team, point);

        /// <summary><paramref name="id"/> if that unit is alive and <paramref name="team"/> can see it, else none.</summary>
        private static UnitId Shown(World world, TeamId team, UnitId id) =>
            world.Units.TryGet(id, out Unit? u) && world.CanSee(team, u) ? u.IdFor(team) : UnitId.None;

        /// <summary>
        /// The same of what is over already: an enemy is still called what this team knew it by then, for told by its new name
        /// it would show who had worn the old one (<see cref="Unit.Guise"/>).
        /// </summary>
        private static UnitId Shown(World world, TeamId team, TeamId its, UnitId id, UnitId guise)
        {
            if (its == team) return Shown(world, team, id);
            return world.Units.TryGet(guise, out Unit? u) && world.CanSee(team, u.AsMeantBy(team)) ? guise : UnitId.None;
        }

        /// <summary>Encodes the whole snapshot; false if it did not fit the writer's buffer.</summary>
        public bool Write(BitWriter w)
        {
            w.WriteBits((uint)MessageType.Snapshot, 8);
            w.WriteVarUInt(Tick);
            WriteState(w);
            _news.Write(w);
            _score.Write(w);
            WritePings(w);
            WriteJourneys(w);
            WriteFallen(w, 0);
            WriteLanterns(w);
            WriteWalls(w);
            WriteMarks(w);
            WriteStrikes(w, 0);
            WriteCasts(w, 0);
            w.WriteRanged(Count, 0, MaxUnits);
            for (int i = 0; i < Count; i++) WriteUnit(w, in _units[i], Tick);
            w.WriteRanged(ProjectileCount, 0, MaxProjectiles);
            for (int i = 0; i < ProjectileCount; i++) WriteShot(w, in _projectiles[i]);
            w.WriteRanged(AreaCount, 0, MaxAreas);
            for (int i = 0; i < AreaCount; i++) WriteArea(w, in _areas[i]);
            w.WriteRanged(PrivateCount, 0, MaxClaimants);
            for (int i = 0; i < PrivateCount; i++)
            {
                w.WriteRanged(_private[i].View, 0, MaxUnits - 1);
                WritePrivate(w, _private[i]);
            }
            return !w.Overflowed;
        }

        /// <summary>
        /// Decodes a snapshot. False, with nothing kept, on anything malformed: an archetype or Regalia this content
        /// does not have, units out of slot order, a private block that points at no Claimant of the viewing team, a
        /// number too big for an int, or bytes left over. Never throws on bad input.
        /// </summary>
        public bool TryRead(BitReader r, WireContent content)
        {
            Invalidate();
            if (r.ReadBits(8) != (uint)MessageType.Snapshot) return false;
            uint tick = r.ReadVarUInt();
            if (!ReadState(r, tick)) return false;
            _readNews.Read(r); // a bad read shows in the reader, checked as the message ends
            if (!_readScore.Read(r, content) || !ReadPings(r, tick) || !ReadJourneys(r, tick)) return false;
            _readFallenCount = 0;
            if (!ReadFallen(r, tick)) return false;
            if (!ReadLanterns(r) || !ReadWalls(r, tick) || !ReadMarks(r, tick)) return false;
            _readStrikeCount = 0;
            _readCastCount = 0;
            if (!ReadStrikes(r, tick) || !ReadCasts(r, content, tick)) return false;

            int count = r.ReadRanged(0, MaxUnits);
            int last = -1;
            for (int i = 0; i < count; i++)
            {
                if (!ReadUnit(r, content, ref _units[i], tick) || _units[i].Id.Index <= last) return false;
                last = _units[i].Id.Index;
            }
            int projectileCount = r.ReadRanged(0, MaxProjectiles);
            last = -1;
            for (int i = 0; i < projectileCount; i++)
            {
                if (!ReadShot(r, content, ref _projectiles[i]) || _projectiles[i].Slot <= last) return false;
                last = _projectiles[i].Slot;
            }
            int areaCount = r.ReadRanged(0, MaxAreas);
            last = -1;
            for (int i = 0; i < areaCount; i++)
            {
                if (!ReadArea(r, content, ref _areas[i]) || _areas[i].Slot <= last) return false;
                last = _areas[i].Slot;
            }
            int privateCount = r.ReadRanged(0, MaxClaimants);
            for (int i = 0; i < privateCount; i++)
            {
                ClaimantPrivate p = _private[i];
                p.View = r.ReadRanged(0, MaxUnits - 1);
                if (r.IsBad || !PrivateFits(p.View, i, count) || !ReadPrivate(r, content, p)) return false;
            }
            return Finish(r, count, projectileCount, areaCount, privateCount);
        }

        /// <summary>Whether this holds a whole snapshot: false after a refused read, until the next good capture or read.</summary>
        public bool IsValid { get; private set; }

        private void Invalidate()
        {
            IsValid = false;
            Count = ProjectileCount = AreaCount = PrivateCount = LanternCount = WallCount = StrikeCount = CastCount = FallenCount = MarkCount = PingCount = JourneyCount = 0;
        }

        // The fields read before the lists are kept here until the whole message has been read and checked.
        private uint _readTick;
        private TeamId _readTeam;
        private MatchResult _readResult;
        private CrownStatus _readCrownStatus;
        private bool _readCrownSeen;
        private Vec2 _readCrownPosition;
        private UnitId _readCarrier;
        private ushort _readInputAck;
        private int _readLanternCount, _readWallCount, _readStrikeCount, _readCastCount;

        /// <summary>The input acknowledgement, team, result and the Crown: sent whole in full snapshots and deltas alike (a few bytes).</summary>
        private void WriteState(BitWriter w)
        {
            w.WriteBits(InputAck, 16);
            w.WriteRanged((int)Team, 1, 2);
            w.WriteRanged((int)Result, 0, 3);
            w.WriteRanged((int)CrownStatus, 0, 2);
            w.WriteBool(CrownSeen);
            if (CrownStatus != CrownStatus.Absent && CrownSeen) WritePoint(w, CrownPosition);
            WriteOptionalId(w, CrownCarrier);
        }

        private bool ReadState(BitReader r, uint tick)
        {
            _readTick = tick;
            _readInputAck = (ushort)r.ReadBits(16);
            _readTeam = (TeamId)r.ReadRanged(1, 2);
            _readResult = (MatchResult)r.ReadRanged(0, 3);
            _readCrownStatus = (CrownStatus)r.ReadRanged(0, 2);
            _readCrownSeen = r.ReadBool();
            _readCrownPosition = _readCrownStatus != CrownStatus.Absent && _readCrownSeen ? ReadPoint(r) : Vec2.Zero;
            _readCarrier = ReadOptionalId(r);
            return !r.IsBad;
        }

        /// <summary>A private block must point at a Claimant of the viewing team, and at a different one each time.</summary>
        private bool PrivateFits(int view, int i, int count)
        {
            if (view >= count || _units[view].Role != UnitRole.Claimant || _units[view].Team != _readTeam) return false;
            for (int j = 0; j < i; j++)
                if (_private[j].View == view) return false;
            return true;
        }

        /// <summary>Checks the padding and, only then, makes what was read the snapshot.</summary>
        private bool Finish(BitReader r, int count, int projectileCount, int areaCount, int privateCount)
        {
            // Only the last byte's zero padding may remain.
            if (r.IsBad || r.BitsLeft >= 8 || r.ReadBits(r.BitsLeft) != 0) return false;
            Tick = _readTick;
            Team = _readTeam;
            Result = _readResult;
            CrownStatus = _readCrownStatus;
            CrownSeen = _readCrownSeen;
            CrownPosition = _readCrownPosition;
            CrownCarrier = _readCarrier;
            InputAck = _readInputAck;
            (_news, _readNews) = (_readNews, _news);
            (_score, _readScore) = (_readScore, _score);
            Count = count;
            ProjectileCount = projectileCount;
            AreaCount = areaCount;
            PrivateCount = privateCount;
            LanternCount = _readLanternCount;
            WallCount = _readWallCount;
            MarkCount = _readMarkCount;
            StrikeCount = _readStrikeCount;
            CastCount = _readCastCount;
            FallenCount = _readFallenCount;
            PingCount = _readPingCount;
            JourneyCount = _readJourneyCount;
            IsValid = true;
            return true;
        }

        /// <summary>The longest wind-up told; a longer one is shown as this long (8.5 s, where no ability has over 2).</summary>
        public const int MaxActWindup = 255;
        /// <summary>
        /// Ticks an attack or a cast is told after its blow (2 s, longer than any clip follows one). No longer: who comes
        /// out of the fog must not say what it cast there a while ago.
        /// </summary>
        public const int ActTicksAfterBlow = 60;

        private static void CaptureAct(Unit u, ref UnitView v, long tick)
        {
            v.ActSlot = v.ActWindup = 0;
            long since = u.RecallStartTick;
            if (since != 0) v.Act = ActKind.Recall;
            else if ((since = u.ClaimStartTick) != 0) v.Act = ActKind.Claim;
            else if (u.Act.Kind == UnitActKind.None || tick - u.Act.BeganAtTick - u.Act.WindupTicks > ActTicksAfterBlow) v.Act = ActKind.None;
            else
            {
                v.Act = u.Act.Kind == UnitActKind.Attack ? ActKind.Attack : ActKind.Cast;
                v.ActSlot = u.Act.Slot;
                v.ActWindup = Math.Min(MaxActWindup, u.Act.WindupTicks);
                since = u.Act.BeganAtTick;
            }
            v.ActTick = (uint)since;
        }

        /// <summary>An act is told by its age: small when it changes, which is when a delta carries it.</summary>
        private static void WriteAct(BitWriter w, in UnitView v, uint tick)
        {
            w.WriteRanged((int)v.Act, 0, (int)ActKind.Claim);
            if (v.Act == ActKind.None) return;
            w.WriteVarBits(tick - v.ActTick, GapBits);
            if (v.Act == ActKind.Cast) w.WriteRanged(v.ActSlot, 0, CommandCodec.MaxCastSlot);
            if (v.Act == ActKind.Attack || v.Act == ActKind.Cast) w.WriteVarBits((uint)v.ActWindup, GapBits);
        }

        private static bool ReadAct(BitReader r, ref UnitView v, uint tick)
        {
            v.Act = (ActKind)r.ReadRanged(0, (int)ActKind.Claim);
            v.ActSlot = v.ActWindup = 0;
            v.ActTick = 0;
            if (v.Act == ActKind.None) return true;
            uint age = r.ReadVarBits(GapBits);
            if (age > tick) return false; // before the match began
            v.ActTick = tick - age;
            if (v.Act == ActKind.Cast) v.ActSlot = r.ReadRanged(0, CommandCodec.MaxCastSlot);
            if (v.Act != ActKind.Attack && v.Act != ActKind.Cast) return true;
            uint windup = r.ReadVarBits(GapBits);
            v.ActWindup = (int)Math.Min(windup, MaxActWindup);
            return windup <= MaxActWindup;
        }

        private static void WriteUnit(BitWriter w, in UnitView v, uint tick)
        {
            WriteId(w, v.Id);
            w.WriteVarUInt((uint)v.Archetype);
            w.WriteRanged((int)v.Team, 0, 2);
            w.WriteRanged((int)v.Role, 0, (int)UnitRole.Device);
            WritePoint(w, v.Position);
            w.WriteBits((uint)v.Facing, Quantize.AngleBits);
            w.WriteBool(v.IsDead);
            if (!v.IsDead) w.WriteVarUInt((uint)v.Health);
            w.WriteVarUInt((uint)v.MaxHealth);
            w.WriteVarUInt((uint)v.Shield);
            if (v.Role == UnitRole.Claimant)
            {
                w.WriteVarUInt((uint)v.Resource);
                w.WriteVarUInt((uint)v.MaxResource);
                w.WriteVarUInt((uint)v.Level);
            }
            WriteStatuses(w, in v);
            w.WriteBool(v.Hidden);
            w.WriteVarUInt((uint)v.Lane);
            w.WriteBool(v.Invulnerable);
            WriteAct(w, in v, tick);
        }

        private static bool ReadUnit(BitReader r, WireContent content, ref UnitView v, uint tick)
        {
            v.Id = ReadId(r);
            if (!ReadInt(r, out v.Archetype) || v.Archetype >= content.ArchetypeCount) return false;
            v.Team = (TeamId)r.ReadRanged(0, 2);
            v.Role = (UnitRole)r.ReadRanged(0, (int)UnitRole.Device);
            v.Position = ReadPoint(r);
            v.Facing = (int)r.ReadBits(Quantize.AngleBits);
            v.IsDead = r.ReadBool();
            v.Health = 0;
            if (!v.IsDead && !ReadInt(r, out v.Health)) return false;
            if (!ReadInt(r, out v.MaxHealth) || !ReadInt(r, out v.Shield)) return false;
            v.Resource = v.MaxResource = v.Level = 0;
            if (v.Role == UnitRole.Claimant &&
                (!ReadInt(r, out v.Resource) || !ReadInt(r, out v.MaxResource) || !ReadInt(r, out v.Level))) return false;
            ReadStatuses(r, ref v);
            v.Hidden = r.ReadBool();
            if (!ReadInt(r, out v.Lane) || v.Lane > content.LaneCount) return false;
            v.Invulnerable = r.ReadBool();
            return ReadAct(r, ref v, tick) && !r.IsBad;
        }

        private static readonly int NearsightBit = StatusBit(StatusKind.Nearsight);

        /// <summary>The status bits, and under a Nearsight how dark it is.</summary>
        private static void WriteStatuses(BitWriter w, in UnitView v)
        {
            w.WriteBits((uint)v.Statuses, ShownStatuses.Length);
            if ((v.Statuses & NearsightBit) != 0) w.WriteRanged(v.Dim, 0, 100);
        }

        private static void ReadStatuses(BitReader r, ref UnitView v)
        {
            v.Statuses = (int)r.ReadBits(ShownStatuses.Length);
            v.Dim = (v.Statuses & NearsightBit) != 0 ? r.ReadRanged(0, 100) : 0;
        }

        private void WriteLanterns(BitWriter w)
        {
            w.WriteRanged(LanternCount, 0, MaxLanterns);
            for (int i = 0; i < LanternCount; i++)
            {
                WritePoint(w, _lanterns[i].Center);
                w.WriteVarUInt((uint)_lanterns[i].RadiusCm);
            }
        }

        private bool ReadLanterns(BitReader r)
        {
            _readLanternCount = r.ReadRanged(0, MaxLanterns);
            for (int i = 0; i < _readLanternCount; i++)
            {
                _lanterns[i].Center = ReadPoint(r);
                if (!ReadInt(r, out _lanterns[i].RadiusCm)) return false;
            }
            return !r.IsBad;
        }

        private void WriteWalls(BitWriter w)
        {
            w.WriteRanged(WallCount, 0, MaxWalls);
            for (int i = 0; i < WallCount; i++)
            {
                w.WriteRanged((int)_walls[i].Team, 0, 2);
                WritePoint(w, _walls[i].From);
                WritePoint(w, _walls[i].To);
                w.WriteVarUInt((uint)_walls[i].ThicknessCm);
                w.WriteBool(_walls[i].Cloth);
                w.WriteVarUInt(_walls[i].Until - Tick);
            }
        }

        /// <summary>A wall without length or thickness, or whose time is up, is none.</summary>
        private bool ReadWalls(BitReader r, uint tick)
        {
            _readWallCount = r.ReadRanged(0, MaxWalls);
            for (int i = 0; i < _readWallCount; i++)
            {
                ref WallView v = ref _walls[i];
                v.Team = (TeamId)r.ReadRanged(0, 2);
                v.From = ReadPoint(r);
                v.To = ReadPoint(r);
                if (!ReadInt(r, out v.ThicknessCm) || v.ThicknessCm == 0 || v.From == v.To) return false;
                v.Cloth = r.ReadBool();
                uint left = r.ReadVarUInt();
                if (left == 0 || left > uint.MaxValue - tick) return false;
                v.Until = tick + left;
            }
            return !r.IsBad;
        }

        /// <summary>The strikes from <paramref name="first"/> on.</summary>
        private void WriteStrikes(BitWriter w, int first)
        {
            w.WriteVarBits((uint)(StrikeCount - first), GapBits);
            for (int i = first; i < StrikeCount; i++)
            {
                ref readonly StrikeView v = ref _strikes[i];
                w.WriteRanged((int)(Tick - v.Tick), 0, StrikeTicks - 1);
                WriteId(w, v.Source);
                WriteId(w, v.Target);
                w.WriteVarBits((uint)v.Amount, StepBits);
                w.WriteBool(v.Killed);
                if (v.Killed) w.WriteVarBits((uint)v.Gold, StepBits);
            }
        }

        /// <summary>Reads strikes after the <see cref="_readStrikeCount"/> there are: each no older than the one before it.</summary>
        private bool ReadStrikes(BitReader r, uint tick)
        {
            uint count = r.ReadVarBits(GapBits);
            if (r.IsBad || count > MaxStrikes - _readStrikeCount) return false;
            for (uint i = 0; i < count; i++)
            {
                uint age = (uint)r.ReadRanged(0, StrikeTicks - 1);
                if (age > tick) return false;
                StrikeView v = default;
                v.Tick = tick - age;
                v.Source = ReadId(r);
                v.Target = ReadId(r);
                uint amount = r.ReadVarBits(StepBits);
                v.Killed = r.ReadBool();
                uint gold = v.Killed ? r.ReadVarBits(StepBits) : 0;
                if (r.IsBad || amount == 0 || amount > int.MaxValue || gold > int.MaxValue) return false;
                if (_readStrikeCount > 0 && _strikes[_readStrikeCount - 1].Tick > v.Tick) return false;
                v.Amount = (int)amount;
                v.Gold = (int)gold;
                _strikes[_readStrikeCount++] = v;
            }
            return true;
        }

        /// <summary>The casts from <paramref name="first"/> on.</summary>
        private void WriteCasts(BitWriter w, int first)
        {
            w.WriteVarBits((uint)(CastCount - first), GapBits);
            for (int i = first; i < CastCount; i++)
            {
                ref readonly CastView v = ref _casts[i];
                w.WriteVarBits(Tick - v.Tick, GapBits);
                w.WriteVarBits((uint)v.Windup, GapBits);
                w.WriteRanged((int)v.Team, 0, 2);
                w.WriteVarUInt((uint)v.Ability);
                w.WriteRanged(v.Rank, 0, MaxAbilityRank);
                WriteOptionalId(w, v.Source);
                WriteOptionalId(w, v.Target);
                WritePoint(w, v.At);
            }
        }

        /// <summary>Reads casts after the <see cref="_readCastCount"/> there are: each begun no earlier than the one before it.</summary>
        private bool ReadCasts(BitReader r, WireContent content, uint tick)
        {
            uint count = r.ReadVarBits(GapBits);
            if (r.IsBad || count > MaxCasts - _readCastCount) return false;
            for (uint i = 0; i < count; i++)
            {
                CastView v = default;
                uint age = r.ReadVarBits(GapBits), windup = r.ReadVarBits(GapBits);
                if (r.IsBad || age > tick || windup > MaxActWindup || age >= windup + CastTicks) return false;
                v.Tick = tick - age;
                v.Windup = (int)windup;
                v.Team = (TeamId)r.ReadRanged(0, 2);
                if (!ReadInt(r, out v.Ability) || v.Ability == 0 || v.Ability >= content.AbilityCount) return false;
                v.Rank = r.ReadRanged(0, MaxAbilityRank);
                v.Source = ReadOptionalId(r);
                v.Target = ReadOptionalId(r);
                v.At = ReadPoint(r);
                if (r.IsBad || _readCastCount > 0 && _casts[_readCastCount - 1].Tick > v.Tick) return false;
                _casts[_readCastCount++] = v;
            }
            return true;
        }

        private static void WriteShot(BitWriter w, in ProjectileView v)
        {
            w.WriteRanged(v.Slot, 0, MaxProjectiles - 1);
            w.WriteRanged((int)v.Kind, 0, 1);
            w.WriteRanged((int)v.Team, 0, 2);
            w.WriteVarUInt((uint)v.Ability);
            w.WriteRanged(v.Rank, 0, MaxAbilityRank);
            WriteOptionalId(w, v.Source);
            WritePoint(w, v.Position);
            if (v.Kind == ProjectileKind.Line) w.WriteBits((uint)v.Heading, Quantize.AngleBits);
            else WriteOptionalId(w, v.Target);
        }

        private static bool ReadShot(BitReader r, WireContent content, ref ProjectileView v)
        {
            v.Slot = r.ReadRanged(0, MaxProjectiles - 1);
            v.Kind = (ProjectileKind)r.ReadRanged(0, 1);
            v.Team = (TeamId)r.ReadRanged(0, 2);
            if (!ReadInt(r, out v.Ability) || v.Ability >= content.AbilityCount) return false;
            v.Rank = r.ReadRanged(0, MaxAbilityRank);
            v.Source = ReadOptionalId(r);
            v.Position = ReadPoint(r);
            v.Heading = 0;
            v.Target = UnitId.None;
            if (v.Kind == ProjectileKind.Line) v.Heading = (int)r.ReadBits(Quantize.AngleBits);
            else v.Target = ReadOptionalId(r);
            return !r.IsBad;
        }

        private static void WriteArea(BitWriter w, in AreaView v)
        {
            w.WriteRanged(v.Slot, 0, MaxAreas - 1);
            w.WriteRanged((int)v.Team, 0, 2);
            w.WriteVarUInt((uint)v.Ability);
            w.WriteRanged(v.Rank, 0, MaxAbilityRank);
            WriteOptionalId(w, v.Source);
            WritePoint(w, v.Center);
            w.WriteVarUInt((uint)v.RadiusCm);
            w.WriteVarUInt((uint)v.TicksLeft);
            w.WriteBool(v.Dark);
        }

        private static bool ReadArea(BitReader r, WireContent content, ref AreaView v)
        {
            v.Slot = r.ReadRanged(0, MaxAreas - 1);
            v.Team = (TeamId)r.ReadRanged(0, 2);
            if (!ReadInt(r, out v.Ability) || v.Ability >= content.AbilityCount) return false;
            v.Rank = r.ReadRanged(0, MaxAbilityRank);
            v.Source = ReadOptionalId(r);
            v.Center = ReadPoint(r);
            if (!ReadInt(r, out v.RadiusCm) || !ReadInt(r, out v.TicksLeft)) return false;
            v.Dark = r.ReadBool();
            return true;
        }

        /// <summary>A speed to the nearest millimetre a second, within what the wire carries (a bad number is 0).</summary>
        public static int SpeedMm(float metresPerSecond)
        {
            if (!(metresPerSecond > 0f)) return 0;
            return metresPerSecond >= MaxMoveSpeedMm / 1000f ? MaxMoveSpeedMm : (int)MathF.Round(metresPerSecond * 1000f);
        }

        private static void WriteMotion(BitWriter w, ClaimantPrivate p)
        {
            w.WriteVarUInt((uint)p.MoveSpeedMm);
            w.WriteBool(p.CanMove);
            w.WriteBool(p.Displaced);
        }

        private static bool ReadMotion(BitReader r, ClaimantPrivate p)
        {
            if (!ReadInt(r, out p.MoveSpeedMm) || p.MoveSpeedMm > MaxMoveSpeedMm) return false;
            p.CanMove = r.ReadBool();
            p.Displaced = r.ReadBool();
            return !r.IsBad;
        }

        private static void WritePrivate(BitWriter w, ClaimantPrivate p)
        {
            w.WriteVarUInt((uint)p.Gold);
            w.WriteVarUInt((uint)p.Experience);
            w.WriteVarUInt((uint)p.SkillPoints);
            w.WriteVarUInt((uint)p.RespawnTicks);
            for (int a = 0; a < AbilitySlots.Count; a++)
            {
                w.WriteRanged(p.Ranks[a], 0, MaxRank);
                w.WriteVarUInt((uint)p.CooldownTicks[a]);
            }
            WriteChosen(w, p);
            WriteRegalia(w, p);
            WriteDraught(w, p);
            w.WriteVarUInt((uint)p.RallyTicks);
            WriteOrder(w, p);
            w.WriteVarUInt((uint)(p.HitTicksAgo + 1));
            WriteMotion(w, p);
            WriteOptionalId(w, p.AimedAtBy);
            OwnStats.Write(w, p.Stats);
        }

        /// <summary>The highest order value on the wire (protocol 7 added attack-move).</summary>
        public const OrderType LastOrder = OrderType.AttackMove;

        private static void WriteOrder(BitWriter w, ClaimantPrivate p)
        {
            w.WriteRanged((int)p.Order, 0, (int)LastOrder);
            if (p.Order == OrderType.Cast) w.WriteRanged(p.OrderSlot, 0, CommandCodec.MaxCastSlot);
            WriteOptionalId(w, p.OrderTarget);
            WritePoint(w, p.OrderPoint);
        }

        private static bool ReadOrder(BitReader r, ClaimantPrivate p)
        {
            p.Order = (OrderType)r.ReadRanged(0, (int)LastOrder);
            p.OrderSlot = p.Order == OrderType.Cast ? r.ReadRanged(0, CommandCodec.MaxCastSlot) : 0;
            p.OrderTarget = ReadOptionalId(r);
            p.OrderPoint = ReadPoint(r);
            return !r.IsBad;
        }

        private static bool ReadHit(BitReader r, out int ticksAgo)
        {
            bool ok = ReadInt(r, out int raw);
            ticksAgo = raw - 1;
            return ok;
        }

        /// <summary>What it has chosen at the shop for nothing: its role and its spells.</summary>
        private static void WriteChosen(BitWriter w, ClaimantPrivate p)
        {
            w.WriteRanged((int)p.Calling, 0, ClaimantCatalogue.Roles - 1);
            for (int s = 0; s < p.Spells.Length; s++) w.WriteRanged(p.Spells[s], 0, SpellCatalogue.MostSpells);
        }

        private static bool ReadChosen(BitReader r, WireContent content, ClaimantPrivate p)
        {
            p.Calling = (ClaimantRole)r.ReadRanged(0, ClaimantCatalogue.Roles - 1);
            for (int s = 0; s < p.Spells.Length; s++)
            {
                p.Spells[s] = r.ReadRanged(0, SpellCatalogue.MostSpells);
                if (p.Spells[s] > content.SpellCount) return false;
            }
            return !r.IsBad;
        }

        /// <summary>Each slot's piece, doubled, and one more if it has grown: then how often follows. Last what may be undone, doubled, and one more for a sale.</summary>
        private static void WriteRegalia(BitWriter w, ClaimantPrivate p)
        {
            for (int s = 0; s < Inventory.Slots; s++)
            {
                w.WriteVarUInt((uint)p.Regalia[s] << 1 | (p.Grown[s] > 0 ? 1u : 0u));
                if (p.Grown[s] > 0) w.WriteVarUInt((uint)p.Grown[s]);
            }
            w.WriteVarUInt((uint)p.Undoes << 1 | (p.UndoesSale ? 1u : 0u));
        }

        private static bool ReadRegalia(BitReader r, WireContent content, ClaimantPrivate p)
        {
            for (int s = 0; s < Inventory.Slots; s++)
            {
                if (!ReadInt(r, out int raw)) return false;
                p.Regalia[s] = raw >> 1;
                p.Grown[s] = 0;
                if (p.Regalia[s] > content.RegaliaCount) return false;
                if ((raw & 1) != 0 && (!ReadInt(r, out p.Grown[s]) || p.Grown[s] < 1 || p.Grown[s] > content.GrowsMost(p.Regalia[s]))) return false;
            }
            if (!ReadInt(r, out int undo)) return false;
            p.Undoes = undo >> 1;
            p.UndoesSale = (undo & 1) != 0;
            return p.Undoes <= content.RegaliaCount && (p.Undoes > 0 || !p.UndoesSale);
        }

        private static void WriteDraught(BitWriter w, ClaimantPrivate p)
        {
            w.WriteBool(p.Draught != 0);
            if (p.Draught == 0) return;
            w.WriteVarUInt((uint)p.Draught);
            w.WriteVarUInt((uint)p.DraughtTicks);
        }

        private static bool ReadDraught(BitReader r, WireContent content, ClaimantPrivate p)
        {
            p.Draught = p.DraughtTicks = 0;
            if (!r.ReadBool()) return !r.IsBad;
            return ReadInt(r, out p.Draught) && p.Draught <= content.RegaliaCount && ReadInt(r, out p.DraughtTicks)
                && p.DraughtTicks >= 1 && p.DraughtTicks <= content.Lasts(p.Draught);
        }

        private static bool ReadRally(BitReader r, ClaimantPrivate p) => ReadInt(r, out p.RallyTicks) && p.RallyTicks <= Healing.RallyEveryTicks;

        private static bool ReadPrivate(BitReader r, WireContent content, ClaimantPrivate p)
        {
            if (!ReadInt(r, out p.Gold) || !ReadInt(r, out p.Experience) || !ReadInt(r, out p.SkillPoints) ||
                !ReadInt(r, out p.RespawnTicks)) return false;
            for (int a = 0; a < AbilitySlots.Count; a++)
            {
                p.Ranks[a] = r.ReadRanged(0, MaxRank);
                if (!ReadInt(r, out p.CooldownTicks[a])) return false;
            }
            if (!ReadChosen(r, content, p) || !ReadRegalia(r, content, p) || !ReadDraught(r, content, p) || !ReadRally(r, p)) return false;
            if (!ReadOrder(r, p) || !ReadHit(r, out p.HitTicksAgo) || !ReadMotion(r, p)) return false;
            p.AimedAtBy = ReadOptionalId(r);
            return OwnStats.Read(r, p.Stats);
        }

        private static bool ReadInt(BitReader r, out int value)
        {
            uint raw = r.ReadVarUInt();
            value = raw > int.MaxValue ? 0 : (int)raw;
            return raw <= int.MaxValue && !r.IsBad;
        }

        private static void WritePoint(BitWriter w, Vec2 p)
        {
            w.WriteQuantized(p.X, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
            w.WriteQuantized(p.Y, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
        }

        private static Vec2 ReadPoint(BitReader r) => new Vec2(
            r.ReadQuantized(Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale),
            r.ReadQuantized(Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale));

        private static void WriteId(BitWriter w, UnitId id)
        {
            w.WriteRanged(id.Index, 0, MaxUnits - 1);
            w.WriteVarUInt((uint)id.Generation);
        }

        internal static void WriteOptionalId(BitWriter w, UnitId id)
        {
            w.WriteBool(!id.IsNone);
            if (!id.IsNone) WriteId(w, id);
        }

        internal static UnitId ReadOptionalId(BitReader r) => r.ReadBool() ? ReadId(r) : UnitId.None;

        private static UnitId ReadId(BitReader r)
        {
            int index = r.ReadRanged(0, MaxUnits - 1);
            uint generation = r.ReadVarUInt();
            return new UnitId(index, generation > int.MaxValue ? 0 : (int)generation);
        }
    }
}
