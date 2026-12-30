using HollowCrown.Sim.Core;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;

namespace HollowCrown.Sim.Units
{
    /// <summary>
    /// One thing on the map: Claimant, Levy, Bulwark, monster or Throne. There is deliberately one class
    /// for all of them; they differ by data and by the parts they carry (docs/BLUEPRINT.md §2.4).
    /// Instances are owned and recycled by <see cref="UnitPool"/>; never create or keep them elsewhere.
    /// </summary>
    public sealed partial class Unit
    {
        private static readonly Vec2 DefaultFacing = new Vec2(0f, 1f);

        /// <summary>Items, buffs and auras on one unit at once; generous for 6 items plus team-fight auras.</summary>
        public const int MaxModifiers = 64;

        public UnitId Id { get; private set; }
        public TeamId Team { get; private set; }
        /// <summary>True while the unit is in the match (its pool slot is in use), dead or not.</summary>
        public bool IsAlive { get; private set; }

        /// <summary>Killed and not yet respawned. Dead units cannot act and cannot be targeted.</summary>
        public bool IsDead { get => _whole._isDead || _isAway; internal set => _whole._isDead = value; }

        /// <summary>Who dealt the killing blow (None for no one); kept until respawn.</summary>
        public UnitId Killer { get => _whole._killer; internal set => _whole._killer = value; }

        /// <summary>The last enemy that damaged this unit (shields count), and when. For call-for-help and aggro rules.</summary>
        public UnitId LastAttacker { get; internal set; }
        public long LastAttackedAtTick { get; internal set; }

        /// <summary>What drives a non-player unit (a Levy walking its lane, later Bulwarks and monsters).</summary>
        public UnitBrain Brain { get; } = new UnitBrain();

        /// <summary>Takes no damage (a Bulwark whose outer tier still stands). Set by the structure rules.</summary>
        public bool IsInvulnerable { get; internal set; }

        /// <summary>Multiplies all damage this unit deals to structures (Levies: below 1; siege Levies: above 1).</summary>
        public float StructureDamageMultiplier { get; set; } = 1f;

        /// <summary>What a Claimant's basic attack does more to this unit, before armor (Levies: easier last hits).</summary>
        public float ClaimantAttackBonus { get; set; }

        /// <summary>How far this unit reveals the fog of war for its team, in metres. 0 reveals nothing.</summary>
        public float SightRange { get; set; }

        public const byte VisibleToTeam1 = 1, VisibleToTeam2 = 2;

        /// <summary>Which teams saw this unit at the last vision update (bit per team). Kept by the vision system.</summary>
        public byte VisibleMask { get; internal set; }

        /// <summary>What happens on death; see <see cref="UnitRole"/>.</summary>
        public UnitRole Role { get; set; }

        /// <summary>A Claimant's seat in <see cref="Scoring.MatchScore"/>, which hands it out; <see cref="Scoring.MatchScore.NoSeat"/> for everyone else.</summary>
        public int Seat { get => _whole._seat; internal set => _whole._seat = value; }

        /// <summary>Where a Claimant returns after death.</summary>
        public Vec2 RespawnPoint { get; set; }

        /// <summary>True once the death system has handled this death (rewards paid, state cleared).</summary>
        public bool DeathProcessed { get; internal set; }

        /// <summary>Gold, spent on Regalia (M3).</summary>
        public int Gold { get => _whole._gold; internal set => _whole._gold = value; }

        /// <summary>Total experience earned; the level follows from it (Claimants only).</summary>
        public float Experience { get => _whole._experience; internal set => _whole._experience = value; }

        /// <summary>The role a Claimant plays now: its own at first, then whichever it takes at the shop.</summary>
        public Claimants.ClaimantRole Calling { get => _whole._calling; internal set => _whole._calling = value; }

        /// <summary>Unspent points for raising ability ranks.</summary>
        public int SkillPoints { get => _whole._skillPoints; set => _whole._skillPoints = value; }

        /// <summary>Gold paid to the Claimant who kills this unit.</summary>
        public int GoldBounty { get; set; }

        /// <summary>Tick the current crown channel began; 0 when not channelling (docs/BLUEPRINT.md §13).</summary>
        public long ClaimStartTick { get; internal set; }

        /// <summary>Tick the current recall began; 0 when not recalling.</summary>
        public long RecallStartTick { get; internal set; }

        /// <summary>Tick since which it stands at the door of a passage of its team; 0 when at none (<see cref="Economy.PassageSystem"/>).</summary>
        public long DoorSinceTick { get; internal set; }

        /// <summary>Sir Grael's oath, if one is sworn.</summary>
        public OathState Oath { get; } = new OathState();
        public VowState Vow { get; } = new VowState();

        /// <summary>Tobias's bell, if this unit carries it.</summary>
        public PealState Peal { get; } = new PealState();

        /// <summary>What Ysolt foretold for this unit, if anything.</summary>
        public ProphecyState Prophecy { get; } = new ProphecyState();

        /// <summary>Lambert's mark on this unit, if any.</summary>
        public HourState Hour { get; } = new HourState();

        /// <summary>What its attacks do besides their damage: Wat's third blow, Piers's arrowheads.</summary>
        public BlowState Blows { get; } = new BlowState();

        /// <summary>Hob's plates; none for everyone else.</summary>
        public PlateState Plates { get; } = new PlateState();

        /// <summary>How sharp Rafe's blade is.</summary>
        public EdgeState Blade { get; } = new EdgeState();

        /// <summary>A cut that opens with every step, if it has one.</summary>
        public WoundState Wound { get; } = new WoundState();

        /// <summary>What Joan has washed off her friends.</summary>
        public TubState Tub { get; } = new TubState();

        /// <summary>How hot Osric's iron is; without his passive never.</summary>
        public HeatState Heat { get; } = new HeatState();

        /// <summary>Isolde's thread from this unit to another.</summary>
        public ThreadState Thread { get; } = new ThreadState();

        /// <summary>Agnes's bees about this unit.</summary>
        public SwarmState Swarm { get; } = new SwarmState();

        /// <summary>Wilmot's graves; no rule for everyone else.</summary>
        public BurialState Burial { get; } = new BurialState();

        /// <summary>Fulk's passive: what his hawk does with each of his attacks on the one it sits on. Null for the others.</summary>
        public Abilities.AbilityDefinition? Talons { get; internal set; }

        /// <summary>Cuthbert's cask; no share for everyone else.</summary>
        public CaskState Cask { get; } = new CaskState();

        /// <summary>Dunstan's furrows, as this unit has trodden them.</summary>
        public FurrowState Furrow { get; } = new FurrowState();

        /// <summary>The notes Cecily has played.</summary>
        public ChordState Chord { get; } = new ChordState();

        /// <summary>Tamsin's nails; no share for everyone else.</summary>
        public SpringState Spring { get; } = new SpringState();

        /// <summary>Beatrice's passive: what a loaf of hers does to the friend who eats it. Null for the others.</summary>
        public Abilities.AbilityDefinition? Bread { get; internal set; }

        /// <summary>Godwin's chain on this unit.</summary>
        public ChainState Chain { get; } = new ChainState();

        /// <summary>The pelt Hedda carries; no rule for everyone else.</summary>
        public PeltState Pelts { get; } = new PeltState();

        /// <summary>Ambrose's terms (the default for everyone else), what this unit owes him, and what the worst of a lender's debtors owes.</summary>
        public Usury Usury { get; internal set; }
        public DebtState Debt { get; } = new DebtState();
        public float LentOut { get; internal set; }
        public bool CanOwe => Role != UnitRole.Structure && Role != UnitRole.Device;

        /// <summary>To which side the next aim goes wrong while it is tipsy (<see cref="Abilities.Drink"/>).</summary>
        public bool LeansRight { get; internal set; }

        /// <summary>The way Hugh has gathered; no rule for everyone else.</summary>
        public RollState Roll { get; } = new RollState();

        /// <summary>Ingram's watch, Tibb's round and Alard's tide; no rule for everyone else.</summary>
        public PostState Post { get; } = new PostState();
        public RoundState Round { get; } = new RoundState();
        public TideState Tide { get; } = new TideState();

        /// <summary>Fitch's tubes, Florian's beat, Mags's magpie and Capel's burden: empty for everyone else.</summary>
        public LoadState Load { get; } = new LoadState();
        public BeatState Beat { get; } = new BeatState();
        public EchoState Echo { get; } = new EchoState();
        public BurdenState Burden { get; } = new BurdenState();

        /// <summary>Mabel's candle on this unit.</summary>
        public TaperState Taper { get; } = new TaperState();

        /// <summary>Nell's passive. Null for the others.</summary>
        public Snaring? Snares { get; internal set; }

        /// <summary>Osmund's passive: his attacks deal so much more, as a share, to one whose back is to him. 0 for the others.</summary>
        public float Backs { get; internal set; }

        /// <summary>Gawen's passive; the default for everyone else.</summary>
        public Combat.LongShot LongShot { get; internal set; }

        /// <summary>Lenore's passive: the share of the health she takes from enemies that becomes hers. 0 for the others.</summary>
        public float Leech { get; internal set; }

        /// <summary>Whose rat or looking-glass it is, if it is one.</summary>
        public Summons.SummonState Summon { get; internal set; }

        /// <summary>What acid has eaten of its armor and resist.</summary>
        public CorrosionState Corrosion { get; } = new CorrosionState();
        private readonly FesterState _fester = new FesterState();
        /// <summary>How much less any healing gives it, in whichever body.</summary>
        public FesterState Fester => _whole._fester;

        /// <summary>Bram's: every physical blow loses a few points in it.</summary>
        public Combat.Hide Hide { get; internal set; }

        /// <summary>
        /// Claimants, with fog: the vision update since which the other team has seen this unit without a break; 0
        /// while it does not (Linnet's <see cref="Abilities.UnseenEffect"/>).
        /// </summary>
        public long SeenSinceTick { get; internal set; }

        /// <summary>Ends this unit's vow, if any, for its partner too.</summary>
        internal void BreakVow()
        {
            Unit? partner = Vow.LivingPartner;
            if (partner != null && partner.Vow.Partner == Id) partner.Vow.Clear();
            Vow.Clear();
        }

        /// <summary>What it is if somebody set it down (<see cref="UnitRole.Device"/>).</summary>
        public Devices.DeviceState Device { get; } = new Devices.DeviceState();

        /// <summary>Kesh's hiding inside an allied Levy, if he is in one.</summary>
        public HiddenState Hidden { get; } = new HiddenState();

        /// <summary>
        /// Fraction of the health this unit takes from enemies that it adds to their Sentence (Mordaunt's passive,
        /// docs/BLUEPRINT.md §13); 0 for everyone else.
        /// </summary>
        public float SentenceRatio { get; set; }

        /// <summary>This unit's Sentence: health owed to <see cref="SentencedBy"/>. Above its health, it can be executed.</summary>
        public float Sentence { get; internal set; }
        public UnitId SentencedBy { get; internal set; }
        /// <summary>When the Sentence last grew; it starts to fade <see cref="Abilities.SentenceSystem.FadeDelaySeconds"/> later.</summary>
        public long SentencedAtTick { get; internal set; }

        /// <summary>
        /// Rook's ballista (<see cref="Abilities.DeployEffect"/>): while deployed she is rooted and carries the
        /// <see cref="BallistaSource"/> bonuses; she cannot attack before <see cref="BallistaReadyTick"/> (setting up)
        /// and, once packed, cannot move before it either (packing up).
        /// </summary>
        public bool BallistaDeployed { get; internal set; }
        public long BallistaReadyTick { get; internal set; }
        public ModifierSource BallistaSource { get; internal set; }

        internal void PackBallista(long readyTick)
        {
            if (BallistaDeployed) Stats.RemoveSource(BallistaSource);
            BallistaDeployed = false;
            BallistaReadyTick = readyTick;
            BallistaSource = default;
        }

        /// <summary>Ilse's passive: the most tethers her attacks hold on one target (0: no passive), and how long they last.</summary>
        public int TetherLimit { get; set; }
        public long TetherTicks { get; set; }

        /// <summary>Tethers threaded to this unit by <see cref="TetheredBy"/>; they all snap at <see cref="TetheredUntilTick"/>.</summary>
        public int Tethers { get; internal set; }
        public UnitId TetheredBy { get; internal set; }
        public long TetheredUntilTick { get; internal set; }

        /// <summary>How many live tethers <paramref name="huntress"/> holds on this unit on <paramref name="tick"/>.</summary>
        public int TethersFrom(Unit huntress, long tick) => TetheredBy == huntress.Id && tick < TetheredUntilTick ? Tethers : 0;

        internal void AddTether(Unit huntress, long tick)
        {
            int current = TethersFrom(huntress, tick);
            Tethers = System.Math.Min(huntress.TetherLimit, current + 1);
            TetheredBy = huntress.Id;
            TetheredUntilTick = tick + huntress.TetherTicks;
        }

        internal void ClearTethers()
        {
            Tethers = 0;
            TetheredBy = UnitId.None;
            TetheredUntilTick = 0;
        }

        /// <summary>The Claimant's Regalia (six slots); empty for everyone else.</summary>
        public Items.Inventory Regalia => _whole._regalia;

        /// <summary>True while this unit carries the Crowned team's aura modifiers.</summary>
        public bool HasCrownAura { get; internal set; }

        /// <summary>Experience shared by the killer's nearby Claimants when this unit dies.</summary>
        public float ExperienceBounty { get; set; }

        /// <summary>Tick on which a dead Claimant comes back; 0 while alive.</summary>
        public long RespawnAtTick { get => _whole._respawnAtTick; internal set => _whole._respawnAtTick = value; }

        /// <summary>Centre on the map plane, in metres.</summary>
        public Vec2 Position
        {
            get => _position;
            set
            {
                _position = value;
                _pool.NoteLayoutChanged();
            }
        }

        /// <summary>Collision and selection radius, in metres.</summary>
        public float Radius { get; private set; }

        /// <summary>Direction the unit faces, length 1. Starts facing +Y.</summary>
        public Vec2 Facing { get; set; }

        /// <summary>Health, damage, speed and every other number; see <see cref="UnitStats"/>.</summary>
        public UnitStats Stats => _whole._stats;

        /// <summary>Current health; between 0 and <see cref="MaxHealth"/>. Changed only by the combat service and healing.</summary>
        public float Health { get => Flesh._health; internal set => Flesh._health = value; }

        /// <summary>Temporary extra health that damage uses up first.</summary>
        public ShieldList Shields => Flesh._shields;

        /// <summary>Auto-attack wind-up and cooldown.</summary>
        public AutoAttack AutoAttack { get; private set; } = new AutoAttack();

        /// <summary>Mana or energy for ability costs; between 0 and the MaxResource stat.</summary>
        public float Resource { get => _whole._resource; internal set => _whole._resource = value; }

        /// <summary>The unit's abilities, ranks and cooldowns.</summary>
        public AbilitySlots Abilities => _whole._abilities;

        /// <summary>Ability wind-up in progress, if any.</summary>
        public CastState Casting { get; private set; } = new CastState();

        /// <summary>Crowd control and timed conditions; see <see cref="StatusKind"/>.</summary>
        public StatusList Statuses { get; } = new StatusList();

        /// <summary>Dash or knockback in progress, if any.</summary>
        public Displacement Displacement { get; private set; } = new Displacement();

        /// <summary>The route being walked when the map has navigation; see <see cref="UnitPath"/>.</summary>
        public UnitPath Path { get; private set; } = new UnitPath();

        /// <summary>What the unit is currently trying to do.</summary>
        public UnitOrder Order { get; set; }

        /// <summary>What the unit goes on with once its cast is over; only set while <see cref="Order"/> is a cast.</summary>
        public UnitOrder AfterCast { get; internal set; }

        /// <summary>A cast asked for that waits for its moment, the order going on meanwhile; see <see cref="HeldCast"/>.</summary>
        public HeldCast HeldCast { get; internal set; }

        /// <summary>
        /// A player's new order (not a cast). One given during a cast's wind-up is what comes after it, and is
        /// begun slowly already (<see cref="Abilities.CastRules.WalksOn"/>): only Stop, crowd control or a lost target ends a wind-up early.
        /// </summary>
        internal void Give(UnitOrder order)
        {
            if (HeldCast.IsActive) HeldCast = HeldCast.Overtaken();
            if (Casting.IsActive) AfterCast = order;
            else SetOrder(order);
        }

        /// <summary>What it was last seen to begin; see <see cref="UnitAct"/>.</summary>
        public UnitAct Act { get; internal set; }

        /// <summary>Drops the order and all that waits behind it, a wind-up too.</summary>
        internal void StopOrders()
        {
            if (Casting.IsActive) Act = default;
            SetOrder(UnitOrder.None);
            HeldCast = default;
            Casting.Clear();
        }

        private void SetOrder(UnitOrder order)
        {
            Order = order;
            AfterCast = UnitOrder.None;
        }

        private readonly UnitPool _pool;
        private Vec2 _position;

        internal Unit(UnitPool pool)
        {
            _pool = pool;
            _whole = this;
        }

        /// <summary>
        /// The how-manieth unit of its team this is (1 for the first spawned). Both teams spawn their Claimants,
        /// structures and Levies in the same order, so a unit and its mirror image share a serial where they need not
        /// share a slot: target ties go to the lower serial, never the lower slot, to keep the two sides even.
        /// </summary>
        public int TeamSerial { get; private set; }

        /// <summary>
        /// The content id this unit was made from ("claimant.vesper", "levy.melee", "throne"), or "" for units made
        /// in code. Only for clients to know what to draw: no rule reads it, so it is not hashed.
        /// </summary>
        public string Archetype { get; set; } = "";

        internal void Activate(UnitId id, TeamId team, Vec2 position, float radius, int teamSerial)
        {
            StandAlone();
            Id = id;
            Team = team;
            TeamSerial = teamSerial;
            Position = position;
            Radius = radius;
            Facing = DefaultFacing;
            Stats.Reset();
            Health = 0f;
            Shields.Clear();
            AutoAttack.Reset();
            Displacement.Clear();
            Path.Clear();
            Statuses.Clear();
            Resource = 0f;
            Abilities.Clear();
            Regalia.Clear();
            StopOrders();
            Archetype = "";
            ResetLife(position);
            IsAlive = true;
        }

        internal void Deactivate()
        {
            StandAlone(); // first: what is cleared below must be its own
            IsAlive = false;
            Team = TeamId.Neutral;
            Position = Vec2.Zero;
            Radius = 0f;
            Facing = DefaultFacing;
            Stats.Reset();
            Health = 0f;
            Shields.Clear();
            AutoAttack.Reset();
            Displacement.Clear();
            Path.Clear();
            Statuses.Clear();
            Resource = 0f;
            Abilities.Clear();
            Regalia.Clear();
            StopOrders();
            Archetype = "";
            ResetLife(Vec2.Zero);
        }

        private void ResetLife(Vec2 respawnPoint)
        {
            IsDead = false;
            DeathProcessed = false;
            Killer = UnitId.None;
            LastAttacker = UnitId.None;
            LastAttackedAtTick = 0;
            Brain.Clear();
            IsInvulnerable = false;
            StructureDamageMultiplier = 1f;
            ClaimantAttackBonus = 0f;
            SightRange = 0f;
            VisibleMask = 0;
            Gold = 0;
            Experience = 0f;
            SkillPoints = 0;
            Calling = default;
            GoldBounty = 0;
            ExperienceBounty = 0f;
            Role = UnitRole.Expendable;
            Seat = Scoring.MatchScore.NoSeat;
            RespawnPoint = respawnPoint;
            RespawnAtTick = 0;
            ClaimStartTick = 0;
            RecallStartTick = 0;
            DoorSinceTick = 0;
            Oath.Clear();
            Vow.Clear();
            Peal.Clear();
            Prophecy.Clear();
            Hour.Clear();
            Blows.Clear();
            Plates.Clear();
            Blade.Clear();
            Wound.Clear();
            Tub.Clear();
            Heat.Clear();
            Thread.Clear();
            Swarm.Clear();
            Burial.Clear();
            Talons = null;
            Cask.Clear();
            Furrow.Clear();
            Chord.Clear();
            Spring.Clear();
            Bread = null;
            Chain.Clear();
            Pelts.Clear();
            Usury = default;
            Debt.Clear();
            LentOut = 0f;
            LeansRight = false;
            Roll.Clear();
            Post.Clear();
            Round.Clear();
            Tide.Clear();
            Load.Clear();
            Beat.Clear();
            Echo.Clear();
            Burden.Clear();
            Gang = default;
            Taper.Clear();
            Snares = null;
            Backs = 0f;
            LongShot = default;
            Hide = default;
            Leech = 0f;
            Summon = default;
            Corrosion.Clear();
            Fester.Clear();
            SeenSinceTick = 0;
            Hidden.Clear();
            Device.Clear();
            SentenceRatio = 0f;
            ClearSentence();
            BallistaDeployed = false;
            BallistaReadyTick = 0;
            BallistaSource = default;
            TetherLimit = 0;
            TetherTicks = 0;
            ClearTethers();
            HasCrownAura = false;
            Act = default;
        }

        /// <summary>
        /// Drops everything a unit was doing or carrying from fights: order, wind-up, dash or knockback, statuses with
        /// their stat changes, shields. Used on death.
        /// </summary>
        internal void ClearSentence()
        {
            Sentence = 0f;
            SentencedBy = UnitId.None;
            SentencedAtTick = 0;
        }

        internal void ClearCombatState()
        {
            BreakVow();
            PackBallista(0);
            ClearSentence();
            Peal.Silence();
            Corrosion.Clear();
            Fester.Clear();
            Prophecy.Clear();
            Hour.Clear();
            Blows.Forget();
            Plates.Refill();
            Blade.Refill();
            Wound.Clear();
            Tub.Clear();
            Heat.Quench();
            Cask.Drain();
            Furrow.Clear();
            Chord.Clear();
            Spring.Calm();
            Chain.Clear();
            Debt.Clear();
            LeansRight = false;
            Roll.Rest();
            Round.Rest();
            Load.Rest();
            Beat.Rest();
            Echo.Rest();
            Burden.Drop();
            Taper.Clear();
            Thread.Clear();
            Swarm.Clear();
            SeenSinceTick = 0;
            ClearTethers();
            StopOrders();
            Displacement.Clear();
            Path.Clear();
            AutoAttack.CancelWindup();
            Act = default;
            for (int i = 0; i < Statuses.Count; i++)
                if (Statuses.At(i).Kind == StatusKind.StatModifier) Stats.RemoveSource(Statuses.At(i).Source);
            Statuses.Clear();
            Shields.Clear();
        }

        /// <summary>
        /// Lowers health and resource to their maximum stats if a debuff or a lost buff left them above. Gaining
        /// max health adds none.
        /// </summary>
        internal void ClampHealth()
        {
            for (int b = 0; NextFlesh(ref b) is Unit body;) if (body.Health > body.MaxHealth) body.Health = body.MaxHealth;
            float maxResource = Stats.Get(StatId.MaxResource);
            if (Resource > maxResource) Resource = maxResource;
        }

        /// <summary>Adds (or with a negative amount, drains) resource, kept between 0 and the MaxResource stat.</summary>
        public void AddResource(float amount)
        {
            if (float.IsNaN(amount)) return;
            float max = Stats.Get(StatId.MaxResource);
            float value = Resource + amount;
            Resource = value < 0f ? 0f : (value > max ? max : value);
        }

        /// <summary>Sets the resource to the MaxResource stat (spawn, respawn, fountain).</summary>
        public void RestoreFullResource() => Resource = Stats.Get(StatId.MaxResource);

        /// <summary>Gives it, all its bodies, full health (spawn, respawn, fountain).</summary>
        public void RestoreFullHealth()
        {
            for (int b = 0; NextFlesh(ref b) is Unit body;) body.Health = body.MaxHealth;
        }

        /// <summary>
        /// Not stunned, rooted or knocked up on <paramref name="tick"/>, nor set up as or packing a ballista: may walk
        /// and dash.
        /// </summary>
        public bool CanMove(long tick) =>
            !BallistaDeployed && tick >= BallistaReadyTick &&
            !Statuses.Has(StatusKind.Stun, tick) && !Statuses.Has(StatusKind.Root, tick) && !Statuses.Has(StatusKind.KnockUp, tick);

        /// <summary>Not stunned or knocked up on <paramref name="tick"/>, nor setting up or packing a ballista: may auto-attack.</summary>
        public bool CanAttack(long tick) => tick >= BallistaReadyTick && !Statuses.Has(StatusKind.Stun, tick) && !Statuses.Has(StatusKind.KnockUp, tick);

        /// <summary>Not stunned, silenced or knocked up on <paramref name="tick"/>: may cast abilities.</summary>
        public bool CanCast(long tick) =>
            !Statuses.Has(StatusKind.Stun, tick) && !Statuses.Has(StatusKind.Silence, tick) && !Statuses.Has(StatusKind.KnockUp, tick);

        /// <summary>The MoveSpeed stat, more for the way Hugh has gathered, reduced by the strongest active slow.</summary>
        public float MoveSpeed(long tick) => Stats.Get(StatId.MoveSpeed) * (1f + Roll.Metres * Roll.Rule.Speed) * (1f - Statuses.StrongestSlow(tick));

        /// <summary>
        /// Applies a status (see <see cref="StatusList.Add"/>). Stun, root and knock-up also end a dash in progress;
        /// a knockback carries on.
        /// </summary>
        public bool ApplyStatus(StatusKind kind, ModifierSource source, UnitId caster, long nowTick, long durationTicks,
            float magnitude = 0f, DamageType damageType = DamageType.True, long intervalTicks = 0, string ability = "")
        {
            if (!Statuses.Add(kind, source, caster, nowTick, durationTicks, magnitude, damageType, intervalTicks, ability)) return false;
            bool stopsDash = kind == StatusKind.Stun || kind == StatusKind.Root || kind == StatusKind.KnockUp;
            if (stopsDash && Displacement.Kind == DisplacementKind.Dash) Displacement.Clear();
            return true;
        }

        /// <summary>
        /// Removes every status from one application (a cleanse), with the stat modifiers it added. Returns how many
        /// statuses went.
        /// </summary>
        public int RemoveStatuses(ModifierSource source)
        {
            int removed = Statuses.RemoveSource(source);
            if (removed > 0 && Stats.RemoveSource(source) > 0) ClampHealth();
            return removed;
        }

        /// <summary>
        /// Adds timed stat modifiers: <paramref name="modifier"/> (its source names the application) until
        /// <paramref name="durationTicks"/> from now. Returns false if either list is full; then nothing is added. Nor is it
        /// to a likeness, whose stats are its original's: nothing would show there that did not happen to her.
        /// </summary>
        public bool AddTimedModifier(in StatModifier modifier, UnitId caster, long nowTick, long durationTicks)
        {
            if (IsLikeness || durationTicks <= 0 || Statuses.Count == StatusList.Capacity) return false;
            if (!Stats.AddModifier(modifier)) return false;
            Statuses.Add(StatusKind.StatModifier, modifier.Source, caster, nowTick, durationTicks);
            ClampHealth(); // a max-health or max-resource debuff takes effect at once
            return true;
        }

        /// <summary>Distance between the two units' edges (0 or less when they overlap).</summary>
        public float EdgeDistanceTo(Unit other) => Vec2.Distance(Position, other.Position) - Radius - other.Radius;

        public override string ToString() => $"{Id} {Team} at {Position}";
    }
}
