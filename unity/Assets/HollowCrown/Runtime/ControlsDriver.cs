using System;
using HollowCrown.Client;
using HollowCrown.Sim.Commands;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HollowCrown.View
{
    /// <summary>
    /// Reads the <see cref="ControlBindings"/> actions once a frame and tells <see cref="PlayerControls"/> what was
    /// pressed and let go, in a fixed order: whom it leads, abilities (down, then up), attack-move, stop, recall, cancel, then the clicks, so a
    /// key and a click in the same frame act as key first. Plain C# over an action map: EditMode tests press keys
    /// through the Input System's test devices. Call <see cref="PlayerControls.Frame(UnitScene, bool, HollowCrown.Sim.Core.Vec2)"/>
    /// with the pointer's ground point before <see cref="Apply"/>.
    /// </summary>
    public sealed class ControlsDriver
    {
        private readonly InputAction _point, _order, _confirm, _attackMove, _stop, _cancel, _selfCast, _levelUp, _recall, _shop, _score, _cameraCentre, _cameraLock, _ping, _pingDanger, _leadOther, _leadAll;
        private readonly InputAction[] _abilities = new InputAction[KeyTable.Abilities];

        public ControlsDriver(InputActionMap map)
        {
            Map = map ?? throw new ArgumentNullException(nameof(map));
            _point = map.FindAction(ControlBindings.Point, true);
            _order = map.FindAction(ControlBindings.Order, true);
            _confirm = map.FindAction(ControlBindings.Confirm, true);
            _attackMove = map.FindAction(ControlBindings.AttackMove, true);
            _stop = map.FindAction(ControlBindings.Stop, true);
            _cancel = map.FindAction(ControlBindings.Cancel, true);
            _selfCast = map.FindAction(ControlBindings.SelfCast, true);
            _levelUp = map.FindAction(ControlBindings.LevelUp, true);
            _recall = map.FindAction(ControlBindings.Recall, true);
            _shop = map.FindAction(ControlBindings.Shop, true);
            _score = map.FindAction(ControlBindings.Score, true);
            _cameraCentre = map.FindAction(ControlBindings.CameraCentre, true);
            _cameraLock = map.FindAction(ControlBindings.CameraLock, true);
            _ping = map.FindAction(ControlBindings.Ping, true);
            _pingDanger = map.FindAction(ControlBindings.PingDanger, true);
            _leadOther = map.FindAction(ControlBindings.LeadOther, true);
            _leadAll = map.FindAction(ControlBindings.LeadAll, true);
            for (int slot = 0; slot < _abilities.Length; slot++) _abilities[slot] = map.FindAction(ControlBindings.Ability(slot), true);
        }

        public InputActionMap Map { get; }

        /// <summary>Something is being typed: no key but Escape is an order, and the mouse works on.</summary>
        public bool Hushed { get; private set; }

        public void Hush(bool hushed)
        {
            if (hushed == Hushed) return;
            Hushed = hushed;
            if (!Map.enabled) return; // the settings lie over it, and they give all keys back as they go
            if (!hushed) Map.Enable();
            else
                foreach (InputAction action in Map)
                    if (action != _point && action != _order && action != _confirm && action != _cancel) action.Disable();
        }

        /// <summary>Where the pointer is on the screen, in pixels.</summary>
        public Vector2 Pointer => _point.ReadValue<Vector2>();

        /// <summary>The camera's keys (<see cref="PlayerCamera"/>): centre while held, lock on each press.</summary>
        public bool CameraCentreHeld => _cameraCentre.IsPressed();
        public bool CameraLockPressed => _cameraLock.WasPressedThisFrame();

        /// <summary>What the HUD goes by (<see cref="HudInput"/>): its shop key, its scoreboard key while held, Escape, and a click with either button.</summary>
        public bool ShopPressed => _shop.WasPressedThisFrame();
        public bool ScoreHeld => _score.IsPressed();
        public bool CancelPressed => _cancel.WasPressedThisFrame();
        public bool ClickPressed => ConfirmPressed || OrderPressed;
        /// <summary>The left and the right button by themselves, for the minimap; the left also while held.</summary>
        public bool ConfirmPressed => _confirm.WasPressedThisFrame();
        public bool ConfirmHeld => _confirm.IsPressed();
        public bool OrderPressed => _order.WasPressedThisFrame();
        /// <summary>What the player points out to the team this frame; a warning if both keys go down at once.</summary>
        public PingKind? Pinged => _pingDanger.WasPressedThisFrame() ? PingKind.Danger : _ping.WasPressedThisFrame() ? PingKind.Here : (PingKind?)null;

        /// <param name="clicks">False while the pointer is on the HUD: its clicks are no orders, and nothing on the ground is pointed out; the other keys still work.</param>
        public void Apply(PlayerControls controls, bool clicks = true)
        {
            if (controls == null) throw new ArgumentNullException(nameof(controls));
            if (_leadOther.WasPressedThisFrame()) controls.LeadOther();
            if (_leadAll.WasPressedThisFrame()) controls.LeadAll();
            bool self = _selfCast.IsPressed(), level = _levelUp.IsPressed();
            for (int slot = 0; slot < _abilities.Length; slot++)
            {
                if (!_abilities[slot].WasPressedThisFrame()) continue;
                if (level) controls.LevelUp(slot);
                else controls.AbilityDown(slot, self);
            }
            for (int slot = 0; slot < _abilities.Length; slot++)
                if (_abilities[slot].WasReleasedThisFrame()) controls.AbilityUp(slot);
            if (_attackMove.WasPressedThisFrame()) controls.AttackMoveKey();
            if (_stop.WasPressedThisFrame()) controls.Stop();
            if (_recall.WasPressedThisFrame()) controls.Recall();
            if (_cancel.WasPressedThisFrame()) controls.Cancel();
            if (!clicks) return;
            if (Pinged is PingKind kind) controls.Ping(kind);
            if (_confirm.WasPressedThisFrame()) controls.Primary();
            if (_order.WasPressedThisFrame()) controls.Secondary();
        }
    }
}
