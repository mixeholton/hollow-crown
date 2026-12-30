using System;
using System.Collections.Generic;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Ai;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>What an ability's button shows; the first that applies, top to bottom.</summary>
    public enum AbilityState : byte
    {
        /// <summary>No ability in this slot.</summary>
        Empty,
        Unlearned,
        /// <summary>Something to set down, and none carried (<see cref="AbilityDefinition.IsCarried"/>).</summary>
        NoneCarried,
        /// <summary>On cooldown: <see cref="HudAbility.CooldownShare"/> of the sweep left.</summary>
        Cooling,
        /// <summary>Dead, stunned, silenced, knocked up or being moved, or rooted and it would move one (<see cref="HudAbility.Barred"/>).</summary>
        Blocked,
        NoResource,
        /// <summary>The server would let the cast start (the aim and the range are another matter).</summary>
        Ready,
    }

    /// <summary>Why a Claimant can cast nothing now, or not this ability; the first that applies, top to bottom.</summary>
    public enum HudBar : byte
    {
        None,
        Dead,
        Stun,
        KnockUp,
        Silence,
        /// <summary>In a dash of its own, or pushed or pulled.</summary>
        Moved,
        /// <summary>Rooted: only what would move it (<see cref="AbilityDefinition.NeedsFeet"/>).</summary>
        Root,
        /// <summary>Behind its ballista, or packing it up: the same.</summary>
        Ballista,
        /// <summary>No grave in reach to come up out of (<see cref="CastNeeds"/>).</summary>
        Grave,
        /// <summary>No likeness of her own to be.</summary>
        Likeness,
    }

    /// <summary>What a Claimant stands still for, with a bar to watch.</summary>
    public enum HudChannel : byte
    {
        None,
        Recall,
        /// <summary>Taking the Crown: from when it is within reach, not while walking there.</summary>
        Claim,
        /// <summary>At the door of a servants' passage (<see cref="Sim.Maps.Passage"/>).</summary>
        Passage,
    }

    public struct HudAbility
    {
        public AbilityDefinition? Definition;
        public AbilityState State;
        /// <summary>What keeps it from being cast now, whatever else does.</summary>
        public HudBar Barred;
        /// <summary>It binds two together, and nobody is near: at itself it cannot be cast.</summary>
        public bool Alone;
        public int Rank;
        /// <summary>At this rank, or at the first before it is learned; rounded up.</summary>
        public int Cost;
        /// <summary>It is paid in health, not mana.</summary>
        public bool CostsHealth;
        /// <summary>A skill point may go here now.</summary>
        public bool CanLevel;
        /// <summary>Winding up.</summary>
        public bool Casting;
        public float CooldownSeconds;
        /// <summary>Of the whole cooldown, the share still to wait: 1 just cast, 0 ready.</summary>
        public float CooldownShare;
    }

    /// <summary>
    /// The player's own panel (M6 HUD a): bars, level, gold, abilities and Regalia of one Claimant, from its team's
    /// snapshots alone, by the server's own rules (<see cref="CastingSystem"/>, <see cref="Progression"/>). The wire
    /// carries only what is left of a cooldown, so its whole length is remembered from when it began; joined midway, it
    /// is taken from the ability (haste not counted). No Unity, no allocation per update.
    /// </summary>
    public sealed partial class OwnHud
    {
        private readonly ClaimantKits _kits;
        private readonly CastNeeds _needs;
        private readonly WireContent _wire;
        private readonly RegaliaCatalogue _catalogue;
        private readonly int _recallTicks, _claimTicks, _passageTicks;
        private readonly Sim.Maps.MapDefinition _map;
        private readonly int[] _keepers;
        private readonly float _claimRange;
        private readonly HudAbility[] _abilities = new HudAbility[AbilitySlots.Count];
        private readonly int[] _left = new int[AbilitySlots.Count], _whole = new int[AbilitySlots.Count];
        private readonly float[] _stats = new float[UnitStats.StatCount];
        private long _channelFrom, _heatedSince;
        private UnitId _heatedBy = UnitId.None;
        private readonly RegaliaDefinition?[] _regalia = new RegaliaDefinition?[Inventory.Slots];
        private readonly int[] _grown = new int[Inventory.Slots];

        public OwnHud(GameContent content, WireContent wire)
        {
            _kits = new ClaimantKits(content, wire);
            _needs = new CastNeeds(wire);
            _wire = wire;
            _catalogue = content.Regalia;
            Shop = new OwnShop(content);
            Spells = new OwnSpells(content.Spells);
            Advice = new OwnAdvice(content, wire);
            Stats = Stat;
            _recallTicks = (int)SimInfo.SecondsToTicks(content.Economy.RecallSeconds);
            _passageTicks = (int)SimInfo.SecondsToTicks(content.Economy.PassageSeconds);
            _map = content.Map;
            _keepers = new int[_map.Passages.Count];
            for (int i = 0; i < _keepers.Length; i++) _keepers[i] = _map.KeeperOf(_map.Passages[i]);
            _claimTicks = (int)SimInfo.SecondsToTicks(content.Crown.ChannelSeconds);
            _claimRange = content.Crown.ClaimRange;
        }

        /// <summary>The last update found its Claimant.</summary>
        public bool IsShown { get; private set; }
        /// <summary>What the player is called; "" for nobody known.</summary>
        public string Player { get; set; } = "";
        public UnitId Id { get; private set; }
        public double MatchSeconds { get; private set; }

        public int Health { get; private set; }
        public int MaxHealth { get; private set; }
        public int Shield { get; private set; }
        public int Resource { get; private set; }
        public int MaxResource { get; private set; }
        public float HealthShare => Share(Health, MaxHealth);
        public float ResourceShare => Share(Resource, MaxResource);

        public int Level { get; private set; }
        /// <summary>Of the way from this level to the next; 1 at the last.</summary>
        public float LevelShare { get; private set; }
        public int SkillPoints { get; private set; }
        public int Gold { get; private set; }

        public bool IsDead { get; private set; }
        public float RespawnSeconds { get; private set; }
        /// <summary>What keeps it from casting anything at all.</summary>
        public HudBar Barred { get; private set; }
        /// <summary>Why the last key did nothing, for a moment.</summary>
        public WhyNot Why { get; } = new WhyNot();
        /// <summary>The enemy Bulwark that shoots at it; None for none.</summary>
        public UnitId AimedAtBy { get; private set; }
        /// <summary>
        /// How many times as hard as its first that Bulwark's blows have become, for it shoots on without a pause; 1 for none.
        /// Worked out from how long it has aimed: the server sends no more than who does.
        /// </summary>
        public float BulwarkHeat { get; private set; } = 1f;

        /// <summary>Who it is.</summary>
        public ClaimantDefinition? Claimant { get; private set; }
        /// <summary>A stat of its now, all that raises or lowers it included; the last known while not shown.</summary>
        public float Stat(StatId stat) => _stats[(int)stat];
        /// <summary><see cref="Stat"/>, to hand to those who write texts (made once).</summary>
        public Func<StatId, float> Stats { get; }
        /// <summary>Another number whenever any stat is another: what was written from them is out of date.</summary>
        public int StatsVersion { get; private set; }

        /// <summary>
        /// The channel going on and how much of it is done, 1 at its end. Timed here from the first snapshot that has
        /// it (the wire tells the order, not when it began), so joined midway it starts late.
        /// </summary>
        public HudChannel Channel { get; private set; }
        public float ChannelShare { get; private set; }

        public ref readonly HudAbility Ability(int slot) => ref _abilities[slot];
        /// <summary>The first key of two, as <see cref="PlayerControls.Begun"/> has it; −1 for none.</summary>
        public int Begun { get; set; } = -1;
        /// <summary>What this ability key would cast now: with one begun, what the two make.</summary>
        public int SlotOf(int key) => Begun >= 0 && key < AbilitySlots.Ultimate && Claimant is { HasPairs: true } ? AbilitySlots.PairOf(Begun, key) : key;
        /// <summary>Whom of its bodies the clicks are for, as <see cref="PlayerControls.Led"/> has it.</summary>
        public int Led { get; set; }
        public RegaliaDefinition? Regalia(int slot) => _regalia[slot];
        /// <summary>How often the piece in this slot has grown.</summary>
        public int Grown(int slot) => _grown[slot];
        /// <summary>The six slots, to hand to those who reckon with them.</summary>
        public ReadOnlySpan<RegaliaDefinition?> Held => _regalia;
        /// <summary>What is best to buy in this match.</summary>
        public OwnAdvice Advice { get; }
        /// <summary>How far it is with the piece it works towards.</summary>
        public NextPiece Next { get; private set; }
        /// <summary>How often it has fallen.</summary>
        public int Deaths { get; private set; }
        /// <summary>The draught it is under; null for none.</summary>
        public RegaliaDefinition? Draught { get; private set; }
        /// <summary>How long that still works.</summary>
        public float DraughtSeconds { get; private set; }
        /// <summary>Seconds until what it holds may heal it again when it is nearly down.</summary>
        public float RallySeconds { get; private set; }
        /// <summary>Florian's, while there is music.</summary>
        public bool HasMusic { get; private set; }
        public OwnShop Shop { get; }
        /// <summary>The two spells of its choice, and the shelf they come from.</summary>
        public OwnSpells Spells { get; }

        /// <summary>How many of a device the Claimant carries.</summary>
        public int Carried(DeviceDefinition device) => _abilities[device.Slot].Rank;

        /// <summary>Takes in a snapshot: false, showing nothing, if this Claimant's private block is not in it.</summary>
        public bool Update(Snapshot snapshot, UnitId claimant)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            for (int i = 0; i < snapshot.PrivateCount; i++)
            {
                ClaimantPrivate p = snapshot.Private(i);
                ref readonly UnitView v = ref snapshot[p.View];
                if (v.Id != claimant) continue;
                bool afresh = Id != claimant;
                IsShown = true;
                Id = claimant;
                MatchSeconds = snapshot.Tick / (double)SimInfo.TicksPerSecond;
                Shop.SellsEverywhere = snapshot.News.IsPractice;
                Show(snapshot, in v, p, afresh);
                Heat(snapshot.Tick);
                Advice.Update(snapshot, Claimant, p.Calling, claimant, Level, _regalia, Gold, p.DraughtTicks);
                Next = NextPiece.Of(Advice, Shop, Gold);
                int seat = Advice.Muster.SeatOf(claimant);
                Deaths = seat < 0 ? 0 : Advice.Muster.Deaths(seat);
                Watch(snapshot, in v, p, afresh);
                return true;
            }
            IsShown = false;
            Id = AimedAtBy = _heatedBy = UnitId.None;
            BulwarkHeat = 1f;
            Barred = HudBar.None;
            Begun = -1;
            Led = 0;
            Why.Clear();
            Channel = HudChannel.None;
            ChannelShare = 0f;
            Array.Clear(_abilities, 0, _abilities.Length);
            Array.Clear(_regalia, 0, _regalia.Length);
            Array.Clear(_grown, 0, _grown.Length);
            Draught = null;
            DraughtSeconds = RallySeconds = 0f;
            Shop.Close();
            Spells.Clear();
            Advice.Clear();
            Next = default;
            return false;
        }

        private void Show(Snapshot snapshot, in UnitView v, ClaimantPrivate p, bool afresh)
        {
            int casting = v.CastingSlot(snapshot.Tick);
            Health = v.Health;
            MaxHealth = v.MaxHealth;
            Shield = v.Shield;
            Resource = v.Resource;
            MaxResource = v.MaxResource;
            Level = v.Level;
            LevelShare = Level >= Progression.MaxLevel ? 1f
                : Math.Clamp((p.Experience - Progression.TotalExperienceFor(Level)) / Progression.ExperienceForNextLevel(Level), 0f, 1f);
            SkillPoints = p.SkillPoints;
            Gold = p.Gold;
            IsDead = v.IsDead;
            AimedAtBy = p.AimedAtBy;
            RespawnSeconds = p.RespawnTicks / (float)SimInfo.TicksPerSecond;
            Barred = Bar(in v, p.Displaced);
            Claimant = _kits.Claimant(v.Archetype);
            HudBar feet = Barred != HudBar.None || p.CanMove ? Barred : (v.Statuses & Snapshot.StatusBit(StatusKind.Root)) != 0 ? HudBar.Root : HudBar.Ballista;
            TakeBodies(snapshot, in v);
            HasMusic = false;
            for (int i = 0; i < snapshot.MarkCount; i++) HasMusic |= snapshot.Mark(i).Kind == MarkKind.Music && snapshot.Mark(i).Unit == v.Id;
            TakeStats(p);
            for (int s = 0; s < _abilities.Length; s++)
            {
                AbilityDefinition? ability = _kits.At(v.Archetype, s, p);
                int by = ability == null || ability.Body == 0 ? -1 : OtherBodies.Find(snapshot, _wire, in v, ability.Body);
                if (by < 0) _abilities[s] = Slot(s, ability, p, afresh, Barred, feet, casting == s);
                else _abilities[s] = Slot(s, ability, p, afresh, Bar(in snapshot[by], false), Bar(in snapshot[by], false), snapshot[by].CastingSlot(snapshot.Tick) == s); // its own arms
            }
            for (int s = 0; s < _abilities.Length; s++) if (_abilities[s].Definition?.Need != null) Lack(ref _abilities[s], snapshot, in v);
            for (int s = 0; s < _regalia.Length; s++) _regalia[s] = p.Regalia[s] == 0 ? null : _catalogue[p.Regalia[s] - 1];
            Array.Copy(p.Grown, _grown, _grown.Length);
            Draught = p.Draught == 0 ? null : _catalogue[p.Draught - 1];
            DraughtSeconds = p.DraughtTicks / (float)SimInfo.TicksPerSecond;
            RallySeconds = p.RallyTicks / (float)SimInfo.TicksPerSecond;
            Shop.Update(in v, _regalia, p);
            Spells.Update(Claimant, p, Shop);
        }

        private static HudBar Bar(in UnitView v, bool displaced) =>
            v.IsDead ? HudBar.Dead
            : (v.Statuses & Snapshot.StatusBit(StatusKind.Stun)) != 0 ? HudBar.Stun
            : (v.Statuses & Snapshot.StatusBit(StatusKind.KnockUp)) != 0 ? HudBar.KnockUp
            : (v.Statuses & Snapshot.StatusBit(StatusKind.Silence)) != 0 ? HudBar.Silence
            : displaced ? HudBar.Moved : HudBar.None;

        private void TakeStats(ClaimantPrivate p)
        {
            bool changed = Take(StatId.MaxHealth, Healths > 1 ? MathF.Round(MaxHealth / Claimant!.Bodies!.Health) : MaxHealth) | Take(StatId.MaxResource, MaxResource) | Take(StatId.MoveSpeed, p.MoveSpeed);
            for (int i = 0; i < OwnStats.Count; i++) changed |= Take(OwnStats.Id(i), p.Stats[i] / (float)OwnStats.Scale);
            if (changed) StatsVersion++;
        }

        private bool Take(StatId stat, float value)
        {
            if (_stats[(int)stat] == value) return false;
            _stats[(int)stat] = value;
            return true;
        }

        private void Heat(long tick)
        {
            if (AimedAtBy != _heatedBy) (_heatedBy, _heatedSince) = (AimedAtBy, tick);
            float seconds = (tick - _heatedSince) / (float)SimInfo.TicksPerSecond;
            BulwarkHeat = AimedAtBy.IsNone ? 1f : Math.Min(BulwarkSystem.MostHeat / BulwarkSystem.ClaimantDamage, 1f + BulwarkSystem.HeatPerSecond / BulwarkSystem.ClaimantDamage * seconds);
        }

        private void Watch(Snapshot snapshot, in UnitView v, ClaimantPrivate p, bool afresh)
        {
            HudChannel channel = p.Order == OrderType.Recall ? HudChannel.Recall
                : p.Order == OrderType.Claim && Vec2.Distance(v.Position, snapshot.CrownPosition) <= _claimRange ? HudChannel.Claim
                : IsAtDoor(snapshot, in v) ? HudChannel.Passage
                : HudChannel.None;
            bool hurt = channel == HudChannel.Passage && p.HitTicksAgo >= 0 && snapshot.Tick - p.HitTicksAgo >= _channelFrom; // from the beginning
            if (afresh || hurt || channel != Channel) _channelFrom = snapshot.Tick;
            Channel = channel;
            ChannelShare = channel == HudChannel.None ? 0f
                : Share((int)(snapshot.Tick - _channelFrom) + 1, channel == HudChannel.Recall ? _recallTicks : channel == HudChannel.Claim ? _claimTicks : _passageTicks);
        }

        /// <summary>As <see cref="PassageSystem"/> sees it: at the door of a passage of its team whose keeper stands.</summary>
        private bool IsAtDoor(Snapshot snapshot, in UnitView v)
        {
            if (Barred != HudBar.None) return false;
            for (int i = 0; i < _keepers.Length; i++)
            {
                Sim.Maps.Passage p = _map.Passages[i];
                if (p.Team == v.Team && p.IsAtDoor(v.Position) && snapshot.News.Standing(_keepers[i])) return true;
            }
            return false;
        }

        private HudAbility Slot(int s, AbilityDefinition? ability, ClaimantPrivate p, bool afresh, HudBar arms, HudBar feet, bool casting)
        {
            if (ability == null) return default;
            int rank = p.Ranks[s], left = p.CooldownTicks[s];
            if (afresh) _whole[s] = Math.Max(left, (int)SimInfo.SecondsToTicks(ability.Cooldown.At(Math.Max(1, rank))));
            else if (left > _left[s]) _whole[s] = left; // it only ever counts down: this one is new
            _left[s] = left;
            var a = new HudAbility
            {
                Definition = ability,
                Barred = ability.NeedsFeet ? feet : arms,
                Rank = rank,
                Cost = (int)MathF.Ceiling(ability.Cost.At(Math.Max(1, rank))),
                CostsHealth = ability.CostsHealth,
                CanLevel = SkillPoints > 0 && rank < ability.MaxRank && rank < Progression.MaxRankAt(s, Level),
                Casting = casting,
                CooldownSeconds = left / (float)SimInfo.TicksPerSecond,
                CooldownShare = Share(left, _whole[s]),
            };
            a.State = rank == 0 ? (ability.IsCarried ? AbilityState.NoneCarried : AbilityState.Unlearned)
                : left > 0 ? AbilityState.Cooling
                : a.Barred != HudBar.None ? AbilityState.Blocked
                : !ability.CanPay(Math.Max(1, rank), Resource, Health) ? AbilityState.NoResource
                : AbilityState.Ready;
            return a;
        }

        /// <summary>What it needs may not be there: then the server drops it.</summary>
        private void Lack(ref HudAbility a, Snapshot snapshot, in UnitView v)
        {
            a.Alone = CastNeeds.LacksCompany(snapshot, in v, a.Definition!, a.Rank);
            if (a.Barred != HudBar.None) return;
            if (a.Definition!.Need is TradeEffect && !HasLikeness) a.Barred = HudBar.Likeness;
            else if (_needs.LacksGrave(snapshot, in v, a.Definition!, a.Rank)) a.Barred = HudBar.Grave;
            else return;
            if (a.State == AbilityState.Ready || a.State == AbilityState.NoResource) a.State = AbilityState.Blocked;
        }

        internal static float Share(int part, int whole) => whole > 0 ? Math.Clamp(part / (float)whole, 0f, 1f) : 0f;
    }
}
