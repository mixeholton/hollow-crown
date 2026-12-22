using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>How an ability key casts (docs/BLUEPRINT.md §6, feel item 4), chosen per key.</summary>
    public enum CastMode : byte
    {
        /// <summary>The key aims; a left click casts; a right click cancels (and moves).</summary>
        Normal,
        /// <summary>The key aims while held; letting go casts at the cursor.</summary>
        QuickWithIndicator,
        /// <summary>The key casts at the cursor at once.</summary>
        Quick,
    }

    public enum MarkerKind : byte
    {
        None,
        Move,
        Attack,
        AttackMove,
        /// <summary>To the Crown lying on the ground, to take it.</summary>
        Claim,
    }

    /// <summary>Where the last order click went, for the view to show at once; a new <see cref="Serial"/> is a new click.</summary>
    public readonly struct ClickMarker
    {
        public readonly Vec2 Point;
        public readonly MarkerKind Kind;
        public readonly UnitId Target;
        public readonly int Serial;

        public ClickMarker(Vec2 point, MarkerKind kind, UnitId target, int serial)
        {
            Point = point;
            Kind = kind;
            Target = target;
            Serial = serial;
        }
    }

    /// <summary>The unit under the cursor (as drawn), or none.</summary>
    public readonly struct Pointed
    {
        public static readonly Pointed None = default;

        public readonly UnitId Id;
        public readonly TeamId Team;
        public readonly Vec2 Position;

        public Pointed(UnitId id, TeamId team, Vec2 position)
        {
            Id = id;
            Team = team;
            Position = position;
        }

        public bool IsUnit => !Id.IsNone;
    }

    /// <summary>
    /// The player's controls (M6 input b): what was pressed and what the cursor points at, as commands for the own
    /// Claimant. Each frame the view calls <see cref="Frame(int, Vec2, bool, Vec2, in Pointed)"/> with where things
    /// are, then the presses, then sends <see cref="Command(int)"/> 0 to <see cref="CommandCount"/> − 1 and clears
    /// them. A right click attacks an enemy or monster under the cursor, claims the Crown
    /// where it lies, and otherwise moves; the attack-move key aims
    /// (or, with <see cref="QuickAttackMove"/>, goes at once) and a left click sends it, attacking a unit under the
    /// cursor instead; each ability key casts as its <see cref="Modes"/> entry says; a self spell goes at once; the
    /// self-cast modifier puts a spell that may target an ally on oneself. Whether a cast can happen (range, rank,
    /// cooldown, resource) is the server's call: the controls send what the player asked. No allocation per frame.
    /// </summary>
    public sealed class PlayerControls
    {
        /// <summary>Commands one frame can hold; more are dropped (and counted).</summary>
        public const int MaxCommands = 8;
        /// <summary>A right click this near the Crown on the ground claims it, in metres.</summary>
        public const float CrownPickRadius = 1f;
        /// <summary>The size of the spot shown where an attack-move being aimed would go, in metres.</summary>
        public const float AttackMoveSpot = 0.4f;

        private readonly ClaimantKits _kits;
        private readonly Command[] _commands = new Command[MaxCommands];
        private AbilityDefinition?[]? _kit;
        private int _archetype;
        private Vec2 _self;
        private bool _onGround;
        private Vec2 _ground;
        private Pointed _pointed;
        private Vec2? _crown;
        private int _serial;

        public PlayerControls(ClaimantKits kits, UnitId me, TeamId team)
        {
            _kits = kits ?? throw new ArgumentNullException(nameof(kits));
            Me = me;
            Team = team;
        }

        public UnitId Me { get; }
        public TeamId Team { get; }

        /// <summary>Each ability slot's cast mode (normal unless set).</summary>
        public CastMode[] Modes { get; } = new CastMode[AbilitySlots.Count];

        /// <summary>The attack-move key sends at once, at the cursor, instead of aiming.</summary>
        public bool QuickAttackMove { get; set; }

        /// <summary>The ability slot being aimed (its indicator shown), or −1.</summary>
        public int Aiming { get; private set; } = -1;

        /// <summary>The attack-move key was pressed and a left click will send it.</summary>
        public bool AimingAttackMove { get; private set; }

        public ClickMarker Marker { get; private set; }

        public int CommandCount { get; private set; }

        /// <summary>Commands asked for while the buffer was full.</summary>
        public int Dropped { get; private set; }

        public Command Command(int index)
        {
            if ((uint)index >= (uint)CommandCount) throw new ArgumentOutOfRangeException(nameof(index));
            return _commands[index];
        }

        public void ClearCommands() => CommandCount = 0;

        /// <summary>
        /// Where things are this frame: the own Claimant's wire archetype and place, whether the cursor is over the
        /// ground and where, the unit under it, and where the Crown lies (null unless it is on the ground).
        /// </summary>
        public void Frame(int archetype, Vec2 self, bool onGround, Vec2 ground, in Pointed pointed, Vec2? crown = null)
        {
            _archetype = archetype;
            _kit = _kits[archetype];
            _self = self;
            _onGround = onGround && ground.IsFinite;
            _ground = ground;
            _pointed = pointed;
            _crown = crown;
        }

        /// <summary>
        /// As the other overload, from the scene: the own Claimant as drawn (kept where it was when it is not in the
        /// scene) and the unit <see cref="UnitScene.Pick"/> finds at the ground point.
        /// </summary>
        public void Frame(UnitScene scene, bool onGround, Vec2 ground, Vec2? crown = null)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            int mine = scene.Find(Me);
            int archetype = mine >= 0 ? scene[mine].Archetype : _archetype;
            Vec2 self = mine >= 0 ? scene[mine].Position : _self;
            int at = onGround && ground.IsFinite ? scene.Pick(ground) : -1;
            Pointed pointed = at >= 0 ? new Pointed(scene[at].Id, scene[at].Team, scene[at].Position) : Pointed.None;
            Frame(archetype, self, onGround, ground, pointed, crown);
        }

        /// <summary>The left click: sends what is aimed; otherwise nothing (selection is not an order).</summary>
        public void Primary()
        {
            if (Aiming >= 0)
            {
                if (TryCast(Aiming)) Aiming = -1;
                return;
            }
            if (!AimingAttackMove) return;
            AimingAttackMove = false;
            SendAttackMove();
        }

        /// <summary>The right click: drops any aim, then attacks the enemy or monster under the cursor, claims the Crown, or moves.</summary>
        public void Secondary()
        {
            Aiming = -1;
            AimingAttackMove = false;
            if (_pointed.IsUnit && _pointed.Team != Team)
            {
                Send(Sim.Commands.Command.Attack(Me, _pointed.Id));
                Mark(_pointed.Position, MarkerKind.Attack, _pointed.Id);
                return;
            }
            if (!_onGround) return;
            if (_crown is Vec2 crown && Vec2.DistanceSquared(crown, _ground) <= CrownPickRadius * CrownPickRadius)
            {
                Send(Sim.Commands.Command.Claim(Me));
                Mark(crown, MarkerKind.Claim, UnitId.None);
                return;
            }
            Send(Sim.Commands.Command.Move(Me, _ground));
            Mark(_ground, MarkerKind.Move, UnitId.None);
        }

        /// <summary>A right click on the minimap: drops any aim and walks there; too small a picture to pick a target on.</summary>
        public void MapOrder(Vec2 ground)
        {
            if (!ground.IsFinite) return;
            Aiming = -1;
            AimingAttackMove = false;
            Send(Sim.Commands.Command.Move(Me, ground));
            Mark(ground, MarkerKind.Move, UnitId.None);
        }

        /// <summary>
        /// A left click on the minimap: sends an attack-move being aimed there. False when none is, and the click is
        /// the camera's; an ability being aimed waits.
        /// </summary>
        public bool MapConfirm(Vec2 ground)
        {
            if (!AimingAttackMove || !ground.IsFinite) return false;
            AimingAttackMove = false;
            Send(Sim.Commands.Command.AttackMove(Me, ground));
            Mark(ground, MarkerKind.AttackMove, UnitId.None);
            return true;
        }

        public void AttackMoveKey()
        {
            Aiming = -1;
            if (QuickAttackMove)
            {
                AimingAttackMove = false;
                SendAttackMove();
                return;
            }
            AimingAttackMove = true;
        }

        public void Stop()
        {
            Aiming = -1;
            AimingAttackMove = false;
            Send(Sim.Commands.Command.Stop(Me));
        }

        /// <summary>Channel the way home; drops any aim, as any order but a level-up.</summary>
        public void Recall()
        {
            Aiming = -1;
            AimingAttackMove = false;
            Send(Sim.Commands.Command.Recall(Me));
        }

        /// <summary>Asks for a skill point on this ability; an aim goes on, and the fallen may too.</summary>
        public void LevelUp(int slot)
        {
            if (Ability(slot) != null) Send(Sim.Commands.Command.LevelUp(Me, slot));
        }

        /// <summary>Asks for this piece of Regalia (its place in the catalogue); an aim goes on, and the fallen may too.</summary>
        public void Buy(int regalia)
        {
            if (regalia >= 0) Send(Sim.Commands.Command.Buy(Me, regalia));
        }

        /// <summary>Asks to sell what this inventory slot holds.</summary>
        public void Sell(int slot)
        {
            if (Sim.Items.Inventory.IsValidSlot(slot)) Send(Sim.Commands.Command.Sell(Me, slot));
        }

        /// <summary>Escape: drops any aim, sends nothing.</summary>
        public void Cancel()
        {
            Aiming = -1;
            AimingAttackMove = false;
        }

        public void AbilityDown(int slot, bool selfCast)
        {
            AbilityDefinition? ability = Ability(slot);
            if (ability == null) return; // an empty or unknown slot changes nothing
            AimingAttackMove = false;
            Targeting targeting = ability.Targeting;
            if (targeting.Type == TargetingType.Self)
            {
                Aiming = -1;
                Send(Sim.Commands.Command.Cast(Me, slot, _self));
                return;
            }
            if (selfCast && targeting.Type == TargetingType.Unit && targeting.Filter != TargetFilter.Enemy)
            {
                Aiming = -1;
                Send(Sim.Commands.Command.Cast(Me, slot, _self, Me));
                return;
            }
            if (Modes[slot] == CastMode.Quick)
            {
                Aiming = -1;
                TryCast(slot);
                return;
            }
            Aiming = slot;
        }

        public void AbilityUp(int slot)
        {
            if (slot != Aiming || Modes[slot] != CastMode.QuickWithIndicator) return;
            TryCast(slot);
            Aiming = -1; // let go without a fitting target: no cast, and no aim left behind
        }

        /// <summary>
        /// What to draw for the aim, if there is one, with things where they are drawn now: the pointer over
        /// <paramref name="ground"/>, and the own panel for the ability's rank and whether it could go off. An
        /// attack-move being aimed shows only where it would go. Nothing without a pointer on the ground, for the fallen
        /// or for a Claimant not in the scene.
        /// </summary>
        public AimPicture Aim(UnitScene scene, OwnHud hud, bool onGround, Vec2 ground)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            int mine = scene.Find(Me);
            if (mine < 0 || scene[mine].Dead || !onGround || !ground.IsFinite) return default;
            Vec2 self = scene[mine].Position;
            if (AimingAttackMove) return new AimPicture { State = AimState.Ready, From = self, Centre = ground, Radius = AttackMoveSpot };
            AbilityDefinition? ability = Ability(Aiming);
            if (ability == null) return default;

            AimPicture picture;
            if (ability.Targeting.Type == TargetingType.Unit)
            {
                int at = scene.Pick(ground);
                bool fits = at >= 0 && Fits(ability.Targeting.Filter, scene[at].Team);
                picture = AimPicture.On(ability.Targeting.Range, self, fits ? scene[at].Position : ground, fits ? scene[at].Radius : 0f);
            }
            else picture = AimPicture.At(ability, hud.Ability(Aiming).Rank, self, scene[mine].Radius, ground);
            if (hud.Ability(Aiming).State != AbilityState.Ready) picture.State = AimState.NotNow;
            return picture;
        }

        private AbilityDefinition? Ability(int slot) => _kit != null && (uint)slot < (uint)_kit.Length ? _kit[slot] : null;

        /// <summary>Casts the slot at what the cursor shows, if that fits the ability's aim.</summary>
        private bool TryCast(int slot)
        {
            AbilityDefinition? ability = Ability(slot);
            if (ability == null) return false;
            Targeting targeting = ability.Targeting;
            if (targeting.Type == TargetingType.Unit)
            {
                if (!_pointed.IsUnit || !Fits(targeting.Filter, _pointed.Team)) return false;
                return Send(Sim.Commands.Command.Cast(Me, slot, _pointed.Position, _pointed.Id));
            }
            if (!_onGround) return false;
            return Send(Sim.Commands.Command.Cast(Me, slot, _ground));
        }

        private bool Fits(TargetFilter filter, TeamId team) => filter switch
        {
            TargetFilter.Enemy => team != Team,
            TargetFilter.Ally => team == Team,
            _ => true,
        };

        private void SendAttackMove()
        {
            if (_pointed.IsUnit && _pointed.Team != Team)
            {
                Send(Sim.Commands.Command.Attack(Me, _pointed.Id));
                Mark(_pointed.Position, MarkerKind.Attack, _pointed.Id);
                return;
            }
            if (!_onGround) return;
            Send(Sim.Commands.Command.AttackMove(Me, _ground));
            Mark(_ground, MarkerKind.AttackMove, UnitId.None);
        }

        private bool Send(in Command command)
        {
            if (CommandCount == MaxCommands)
            {
                Dropped++;
                return false;
            }
            _commands[CommandCount++] = command;
            return true;
        }

        private void Mark(Vec2 point, MarkerKind kind, UnitId target) => Marker = new ClickMarker(point, kind, target, ++_serial);
    }
}
