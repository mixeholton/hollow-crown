using System;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.View
{
    /// <summary>
    /// The player's input in a running client (M6 input c2): each frame the pointer's ground point and the unit drawn
    /// there go to <see cref="PlayerControls"/>, the keys pressed go through the <see cref="ControlsDriver"/>, and the
    /// commands that come out are queued on the <see cref="ClientSession"/> for its next input message. Nothing
    /// happens until the session has joined and knows its Claimant. Plain C#: EditMode tests drive it against the real
    /// server.
    /// </summary>
    public sealed class ClientControls
    {
        private readonly ClaimantKits _kits;
        private readonly GameSettings _settings;
        private int _serialBase;

        /// <param name="settings">How the player casts; as at first when null.</param>
        public ClientControls(ClaimantKits kits, ControlsDriver driver, GameSettings? settings = null)
        {
            _settings = settings ?? new GameSettings();
            _kits = kits ?? throw new ArgumentNullException(nameof(kits));
            Driver = driver ?? throw new ArgumentNullException(nameof(driver));
        }

        public ControlsDriver Driver { get; }

        /// <summary>The controls of the Claimant the session plays; none before it has joined.</summary>
        public PlayerControls? Controls { get; private set; }

        /// <summary>Commands queued on the session, and refused by it (its frame was full).</summary>
        public int Sent { get; private set; }
        public int Refused { get; private set; }

        /// <summary>The last order click, with a serial that only grows, even when the controls are made anew.</summary>
        public ClickMarker Marker
        {
            get
            {
                if (Controls == null) return default;
                ClickMarker m = Controls.Marker;
                return m.Kind == MarkerKind.None ? default : new ClickMarker(m.Point, m.Kind, m.Target, _serialBase + m.Serial);
            }
        }

        /// <summary>
        /// The controls for this Claimant: the same ones while it is the same, new ones when
        /// it changes. Null for no Claimant.
        /// </summary>
        public PlayerControls? Ready(UnitId me, TeamId team)
        {
            if (me.IsNone) return null;
            if (Controls != null && Controls.Me == me && Controls.Team == team) return Heed(Controls);
            var made = new PlayerControls(_kits, me, team);
            if (Controls != null) _serialBase += Controls.Marker.Serial;
            Controls = made;
            return Heed(made);
        }

        /// <summary>Casts as the player has it set now.</summary>
        private PlayerControls Heed(PlayerControls controls)
        {
            for (int slot = 0; slot < KeyTable.Abilities; slot++) controls.Modes[slot] = _settings.Cast(slot);
            controls.QuickAttackMove = _settings.QuickAttackMove;
            return controls;
        }

        /// <summary>
        /// One frame: the scene is what the player sees on screen (the last one drawn), the ground point where the
        /// pointer meets the ground, if it does, and the Crown where it lies (<see cref="ClientLink.CrownOnGround"/>).
        /// Without <paramref name="clicks"/> (the pointer is on the HUD) only the keys count. Nothing counts before the
        /// first snapshot: while the match waits for its players there is nothing to order. With <paramref name="mine"/>, the
        /// own Claimant's stats, a right click denies an own Levy that the next blow kills; with <paramref name="own"/>, its
        /// panel, its keys cast the two spells it holds, and it says why a key did nothing (<see cref="WhyNot"/>).
        /// </summary>
        public void Frame(ClientSession session, UnitScene scene, bool onGround, Vec2 ground, Vec2? crown = null, bool clicks = true, Vec2 lean = default, Func<StatId, float>? mine = null, OwnHud? own = null)
        {
            if (session == null) throw new ArgumentNullException(nameof(session));
            if (session.State != ClientState.Joined || session.Latest == null) return;
            PlayerControls? controls = Ready(session.Claimant, session.Team);
            if (controls == null) return;
            for (int p = 0; own != null && p < SpellCatalogue.Places; p++) controls.Hold(p, own.Ability(SpellCatalogue.FirstSlot + p).Definition);
            for (int s = 0; own != null && s < AbilitySlots.Ultimate; s++) controls.Learned(s, own.Ability(s).Rank > 0);
            controls.Frame(scene, onGround, ground, crown, lean, mine);
            Driver.Apply(controls, clicks);
            own?.Why.Hear(controls, own);
            if (own != null) (own.Begun, own.Led) = (controls.Begun, controls.Led);
            for (int i = 0; i < controls.CommandCount; i++)
            {
                if (session.Queue(controls.Command(i))) Sent++;
                else Refused++;
            }
            controls.ClearCommands();
        }
    }
}
