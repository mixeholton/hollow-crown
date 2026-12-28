using System;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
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
    public sealed partial class PlayerControls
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
        private readonly AbilityDefinition?[] _spells = new AbilityDefinition?[SpellCatalogue.Places];
        private int _archetype;
        private Vec2 _self;
        private bool _onGround;
        private Vec2 _ground;
        /// <summary>Whom an attack would hit, whom a kindness, and whom a spell for Claimants or for beasts alone.</summary>
        private Pointed _foe, _friend, _rival, _beast, _levy, _companion;
        private Vec2? _crown;
        private Pointed _deny; // an own Levy that may be denied
        private bool _dies; // and the next blow kills it
        private int _serial;

        public PlayerControls(ClaimantKits kits, UnitId me, TeamId team)
        {
            _kits = kits ?? throw new ArgumentNullException(nameof(kits));
            Me = me;
            Team = team;
        }

        public UnitId Me { get; }
        public TeamId Team { get; }

        /// <summary>Each ability key's cast mode (normal unless set); a pair is cast as its second key.</summary>
        public CastMode[] Modes { get; } = new CastMode[AbilitySlots.Count];

        /// <summary>The attack-move key sends at once, at the cursor, instead of aiming.</summary>
        public bool QuickAttackMove { get; set; }

        /// <summary>The ability slot being aimed (its indicator shown), or −1.</summary>
        public int Aiming { get; private set; } = -1;

        /// <summary>The attack-move key was pressed and a left click will send it.</summary>
        public bool AimingAttackMove { get; private set; }

        /// <summary>Something waits for a click, for its key to be let go, or for the second key of a pair.</summary>
        public bool IsAiming => Aiming >= 0 || AimingAttackMove || Begun >= 0;

        public ClickMarker Marker { get; private set; }

        /// <summary>The last thing asked for with a key, for <see cref="WhyNot"/> to say why nothing came of it.</summary>
        public Asked Asked { get; private set; }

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
            _foe = pointed.Team != Team ? pointed : Pointed.None;
            _friend = pointed.Team == Team ? pointed : Pointed.None;
            _rival = _beast = _foe;
            _levy = _friend;
            _companion = pointed.Id == Me ? Pointed.None : _friend;
            _deny = Pointed.None;
            _dies = false;
            _archetype = archetype;
            _kit = _kits[archetype];
            if (!HasPairs) Begun = -1;
            _self = self;
            _onGround = onGround && ground.IsFinite;
            _ground = ground;
            _crown = crown;
        }

        /// <summary>
        /// As the other overload, from the scene: the own Claimant as drawn (kept where it was when it is not in the
        /// scene) and the units <see cref="Pointing"/> finds under the pointer: an enemy behind a friend is still attacked.
        /// </summary>
        /// <param name="lean">How the pointer's ray leans (<see cref="Pointing.At"/>).</param>
        /// <param name="mine">The own Claimant's stats, for whom the next blow kills; without them nobody is denied by a right click.</param>
        public void Frame(UnitScene scene, bool onGround, Vec2 ground, Vec2? crown = null, Vec2 lean = default, Func<StatId, float>? mine = null)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            int me = scene.Find(Me);
            int archetype = me >= 0 ? scene[me].Archetype : _archetype;
            Vec2 self = me >= 0 ? scene[me].Position : _self;
            Frame(archetype, self, onGround, ground, Pointed.None, crown);
            if (!_onGround) return;
            _foe = Under(TargetFilter.Enemy);
            _friend = Under(TargetFilter.Ally);
            _rival = Under(TargetFilter.Rival);
            _beast = Under(TargetFilter.Beast);
            _levy = Under(TargetFilter.OwnLevy);
            _companion = Under(TargetFilter.Companion);
            int denied = _foe.IsUnit ? -1 : Deniable(scene, ground, lean);
            if (denied >= 0)
            {
                _deny = new Pointed(scene[denied].Id, scene[denied].Team, scene[denied].Position);
                _dies = Dies(scene, denied, mine);
            }

            Pointed Under(TargetFilter filter)
            {
                int at = Pointing.At(scene, ground, lean, Team, filter, Me);
                return at >= 0 ? new Pointed(scene[at].Id, scene[at].Team, scene[at].Position) : Pointed.None;
            }
        }

        /// <summary>The own Levy under the pointer that may be denied (<see cref="Denying"/>), by its place in the scene; −1 for none.</summary>
        private int Deniable(UnitScene scene, Vec2 ground, Vec2 lean)
        {
            int at = Pointing.At(scene, ground, lean, Team, TargetFilter.Ally, Me);
            return at >= 0 && scene[at].Kind == UnitKind.Levy && scene[at].Health <= Denying.Below ? at : -1;
        }

        private static bool Dies(UnitScene scene, int at, Func<StatId, float>? mine) =>
            mine != null && LastHit.Kills(in scene[at], in scene.Looks[scene[at].Archetype], mine);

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

        /// <summary>
        /// The right click: drops any aim, then attacks the enemy or monster under the cursor, claims the Crown, or moves.
        /// An own Levy it denies only if the next blow kills it, or whoever flees through a wave would stop to strike one.
        /// </summary>
        public void Secondary()
        {
            DropAim();
            if (AttackPointed(deny: _dies) || !_onGround) return;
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
            DropAim();
            Send(Sim.Commands.Command.Move(Me, ground));
            Mark(ground, MarkerKind.Move, UnitId.None);
        }

        /// <summary>
        /// A left click on the minimap: sends an attack-move being aimed there, or a cast that reaches across the map.
        /// False when neither is, and the click is the camera's; any other ability being aimed waits.
        /// </summary>
        public bool MapConfirm(Vec2 ground)
        {
            if (!ground.IsFinite) return false;
            if (Ability(Aiming)?.Targeting is Targeting far && far.Type == TargetingType.Point && far.Range >= HudText.AcrossTheMap)
            {
                Ask(AskedFor.Cast, Aiming);
                if (Send(Sim.Commands.Command.Cast(Me, Aiming, ground))) Aiming = -1;
                return true;
            }
            if (!AimingAttackMove) return false;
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
            DropAim();
            Send(Sim.Commands.Command.Stop(Me));
        }

        /// <summary>Channel the way home; drops any aim, as any order but a level-up.</summary>
        public void Recall()
        {
            DropAim();
            Ask(AskedFor.Recall, -1);
            Send(Sim.Commands.Command.Recall(Me));
        }

        /// <summary>Asks for a skill point on this ability; an aim goes on, and the fallen may too.</summary>
        public void LevelUp(int slot)
        {
            Ask(AskedFor.Rank, slot);
            if (Ability(slot) is AbilityDefinition ability && !ability.IsCarried && !ability.IsSpell) Send(Sim.Commands.Command.LevelUp(Me, slot));
        }

        /// <summary>Asks for this piece of Regalia (its place in the catalogue); an aim goes on, and the fallen may too.</summary>
        public void Buy(int regalia) { if (regalia >= 0) Send(Sim.Commands.Command.Buy(Me, regalia)); }

        /// <summary>Asks for this spell (its place in the catalogue) in the first or second of the slots for them.</summary>
        public void Choose(int spell, int place)
        {
            if (spell >= 0 && (uint)place < SpellCatalogue.Places) Send(Sim.Commands.Command.Choose(Me, spell, place));
        }

        /// <summary>Asks to play this role from now on.</summary>
        public void Serve(ClaimantRole role) => Send(Sim.Commands.Command.Serve(Me, role));

        /// <summary>Asks for this in a practice match; an aim goes on, and the fallen may too.</summary>
        public void Practise(Sim.Setup.PracticeAsk ask) => Send(Sim.Commands.Command.Practise(Me, ask));

        /// <summary>Points out the ground under the cursor to the team; an aim goes on, and the fallen may too.</summary>
        public void Ping(PingKind kind)
        {
            if (_onGround) Send(Sim.Commands.Command.Ping(Me, _ground, kind));
        }

        /// <summary>The same on the minimap.</summary>
        public void MapPing(Vec2 ground, PingKind kind)
        {
            if (ground.IsFinite) Send(Sim.Commands.Command.Ping(Me, ground, kind));
        }

        /// <summary>Which spell is in this place now, as the own panel has it; one that changes while it is aimed is aimed no more.</summary>
        public void Hold(int place, AbilityDefinition? spell)
        {
            if (_spells[place] == spell) return;
            _spells[place] = spell;
            if (Aiming == SpellCatalogue.FirstSlot + place) Aiming = -1;
        }

        /// <summary>Asks to sell what this inventory slot holds.</summary>
        public void Sell(int slot)
        {
            if (Sim.Items.Inventory.IsValidSlot(slot)) Send(Sim.Commands.Command.Sell(Me, slot));
        }

        /// <summary>Asks to undo what was bought or sold last.</summary>
        public void Undo() => Send(Sim.Commands.Command.Undo(Me));

        /// <summary>Escape: drops any aim and the first key of a pair, sends nothing.</summary>
        public void Cancel()
        {
            DropAim();
            Begun = -1;
        }

        private void DropAim() => (Aiming, AimingAttackMove) = (-1, false);

        /// <summary>One of the ability keys goes down. For who has pairs the first three only begin or end one (<see cref="Begun"/>).</summary>
        public void AbilityDown(int key, bool selfCast)
        {
            int slot = Pair(key);
            if (slot < 0) return;
            _aimKey = key;
            AbilityDefinition? ability = Ability(slot);
            if (ability == null || ability.Targeting.Type == TargetingType.Self || selfCast) Ask(AskedFor.Cast, slot);
            if (ability == null) return; // an empty or unknown slot changes nothing
            AimingAttackMove = false;
            Targeting targeting = ability.Targeting;
            if (targeting.Type == TargetingType.Self)
            {
                Aiming = -1;
                Send(Sim.Commands.Command.Cast(Me, slot, _self));
                return;
            }
            if (selfCast && targeting.Type == TargetingType.Unit && (targeting.Filter == TargetFilter.Ally || targeting.Filter == TargetFilter.Any))
            {
                Aiming = -1;
                Ask(AskedFor.CastAtSelf, slot);
                Send(Sim.Commands.Command.Cast(Me, slot, _self, Me));
                return;
            }
            if (Modes[key] == CastMode.Quick)
            {
                Aiming = -1;
                TryCast(slot);
                return;
            }
            if (Modes[key] == CastMode.Normal) Ask(AskedFor.Aim, slot); // the other is let go, and asks then
            Aiming = slot;
        }

        public void AbilityUp(int key)
        {
            if (Aiming < 0 || key != _aimKey || Modes[key] != CastMode.QuickWithIndicator) return;
            TryCast(Aiming);
            Aiming = -1; // let go without a fitting target: no cast, and no aim left behind
        }

        private AbilityDefinition? Ability(int slot) =>
            SpellCatalogue.IsSlot(slot) ? _spells[slot - SpellCatalogue.FirstSlot]
            : _kit != null && (uint)slot < (uint)_kit.Length ? _kit[slot] : null;

        /// <summary>Casts the slot at what the cursor shows, if that fits the ability's aim.</summary>
        private bool TryCast(int slot)
        {
            AbilityDefinition? ability = Ability(slot);
            if (ability == null) return false;
            Ask(AskedFor.Cast, slot);
            Targeting targeting = ability.Targeting;
            if (targeting.Type == TargetingType.Unit)
            {
                Pointed at = targeting.Filter switch
                {
                    TargetFilter.Rival => _rival,
                    TargetFilter.Beast => _beast,
                    TargetFilter.OwnLevy => _levy,
                    TargetFilter.Companion => _companion,
                    TargetFilter.Enemy => _foe,
                    _ => targeting.Filter == TargetFilter.Any && _foe.IsUnit ? _foe : _friend,
                };
                if (at.IsUnit && at.Id == Me) Ask(AskedFor.CastAtSelf, slot);
                if (at.IsUnit) return Send(Sim.Commands.Command.Cast(Me, slot, at.Position, at.Id));
            }
            else if (_onGround) return Send(Sim.Commands.Command.Cast(Me, slot, _ground));
            Ask(AskedFor.CastAtNothing, slot);
            return false;
        }

        private void Ask(AskedFor what, int slot) => Asked = new Asked(what, slot, Asked.Serial + 1);

        private bool AttackPointed(bool deny)
        {
            Pointed at = !_foe.IsUnit && deny ? _deny : _foe;
            if (!at.IsUnit) return false;
            Send(Sim.Commands.Command.Attack(Me, at.Id));
            Mark(at.Position, MarkerKind.Attack, at.Id);
            return true;
        }

        private void SendAttackMove()
        {
            if (AttackPointed(deny: true) || !_onGround) return;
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
