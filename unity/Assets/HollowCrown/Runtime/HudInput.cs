using System;
using HollowCrown.Client;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HollowCrown.View
{
    /// <summary>
    /// The pointer on the HUD (M6 HUD c). Each frame, before the orders: the shop key opens and closes the shop, Escape
    /// closes it (or first the search in it, which hears what is typed after a click on it), and a click on the HUD, with either button, buys the piece under it, sells the piece held, chooses a spell, or spends a
    /// skill point on the ability whose + it hits. It asks only for what the HUD shows as possible; the server decides.
    /// The scoreboard is up while its key is held; orders go through it to the ground, but no click reaches the shop
    /// behind it (M6 HUD f), and where it rests on a piece somebody carries the board says what that is. On the minimap the left button looks there while held, the right one walks there (M6 HUD e), and the ping keys point it out to the team.
    /// In a practice match a click on its panel asks the match for something. Where it rests on an ability or a piece of Regalia the panel, or the shop, says what that is.
    /// It goes by the layout last drawn, what the player saw when clicking, and through the same input actions as every
    /// key, so a rebound button works here too.
    /// </summary>
    public sealed class HudInput : IDisposable
    {
        private readonly OwnHudView _hud;
        private readonly ShopView _shop;
        private readonly MiniMapView? _map;
        private readonly CameraRig? _rig;
        private readonly ScoreView? _score;
        private readonly PracticeView? _practice;
        private readonly LessonsView? _lessons;
        /// <summary>The left button went down on the minimap to look, and has not come up.</summary>
        private bool _looking;
        private readonly LetterEar _ear;

        /// <param name="rig">The camera a click on the minimap moves; call <see cref="Frame"/> before its own frame.</param>
        public HudInput(OwnHudView hud, ShopView shop, MiniMapView? map = null, CameraRig? rig = null, ScoreView? score = null, PracticeView? practice = null, LessonsView? lessons = null)
        {
            _hud = hud ?? throw new ArgumentNullException(nameof(hud));
            _shop = shop ?? throw new ArgumentNullException(nameof(shop));
            _map = map;
            _rig = rig;
            _score = score;
            _practice = practice;
            _lessons = lessons;
            _ear = new LetterEar(shop.Find.Type);
        }

        public void Dispose() => _ear.Dispose();

        /// <summary>
        /// Whether the pointer is on the HUD: then its clicks are no orders to the Claimant. What a click asks for goes
        /// into <paramref name="controls"/> and leaves with this frame's orders.
        /// </summary>
        public bool Frame(ControlsDriver driver, PlayerControls? controls, OwnHud model, float screenWidth, float screenHeight)
        {
            if (driver == null) throw new ArgumentNullException(nameof(driver));
            if (model == null) throw new ArgumentNullException(nameof(model));
            if (!driver.ConfirmHeld) _looking = false;
            _score?.Show(driver.ScoreHeld);
            bool typing = Typed(driver);
            if (!_hud.Shown || !_hud.TryPlace(driver.Pointer, screenWidth, screenHeight, out Vector2 at))
            {
                _hud.Point(null, model);
                _score?.Point(null);
                _practice?.Point(null);
                _lessons?.Point(null);
                return false;
            }
            bool onMap = _map != null && _map.Window.worldBound.Contains(at);
            if (_map != null) OnMap(_map, driver, controls, at);
            bool on = _hud.Panel.worldBound.Contains(at) || _hud.LevelAt(at) >= 0 || _shop.Covers(at) || _practice != null && _practice.Covers(at) || _lessons != null && _lessons.Covers(at);
            bool covered = _score != null && _score.Shown && _score.Board.worldBound.Contains(at);
            _score?.Point(covered ? at : (Vector2?)null);
            _hud.Point(covered ? (Vector2?)null : at, model);
            _shop.Point(covered ? (Vector2?)null : at, model);
            _practice?.Point(covered ? (Vector2?)null : at);
            _lessons?.Point(covered ? (Vector2?)null : at);
            if (driver.ClickPressed) Search(driver, !covered && _shop.SearchAt(at));
            if (on && !covered && controls != null && driver.ClickPressed) Click(controls, model, at);
            if (typing) return on || onMap; // Escape was meant for the search
            if (driver.ShopPressed) _shop.Show(!_shop.Shown);
            else if (driver.CancelPressed) _shop.Show(false);
            return on || onMap;
        }

        /// <summary>The search hears, or no more: a click on it begins it anew, one beside it leaves it as it stands.</summary>
        private void Search(ControlsDriver driver, bool on)
        {
            if (on) _shop.Find.Open();
            else if (_shop.Find.IsOpen) _shop.Find.Close(clear: false);
            driver.Hush(on);
            _ear.Follow(on ? Keyboard.current : null);
        }

        /// <summary>The keys that are no letters while the search hears; whether it did as the frame began.</summary>
        private bool Typed(ControlsDriver driver)
        {
            if (!_shop.Find.IsOpen) return false;
            if (_ear.Follow(Keyboard.current) is Keyboard keyboard)
            {
                if (keyboard.backspaceKey.wasPressedThisFrame) _shop.Find.Erase();
                if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) Search(driver, false);
            }
            if (driver.CancelPressed) _shop.Find.Close(clear: true);
            if (driver.CancelPressed || !_hud.Shown || !_shop.Shown || !driver.Map.enabled) Search(driver, false);
            return true;
        }

        private void OnMap(MiniMapView map, ControlsDriver driver, PlayerControls? controls, Vector2 at)
        {
            Vec2 ground = map.GroundAt(at);
            if (map.Map.worldBound.Contains(at))
            {
                if (driver.ConfirmPressed && (controls == null || !controls.MapConfirm(ground))) _looking = true;
                if (driver.OrderPressed) controls?.MapOrder(ground);
                if (driver.Pinged is PingKind kind) controls?.MapPing(ground, kind);
            }
            if (_looking) _rig?.Look(ground);
        }

        private void Click(PlayerControls controls, OwnHud model, Vector2 at)
        {
            if (_lessons != null && _lessons.Click(at)) return;
            if (_practice?.AskAt(at) is PracticeAsk ask)
            {
                controls.Practise(ask);
                return;
            }
            int piece = _shop.PieceAt(at);
            if (piece >= 0)
            {
                if (model.Shop[piece].Sells) controls.Buy(piece); // the whole, or what can be paid of it
                return;
            }
            int held = _shop.HeldAt(at);
            if (held >= 0)
            {
                if (model.Shop.IsOpen && model.Shop.SellPrice(held) > 0) controls.Sell(held);
                return;
            }
            if (_shop.SortAt(at)) return;
            if (_shop.UndoAt(at))
            {
                if (model.Shop.Undoes != null) controls.Undo();
                return;
            }
            if (_shop.Shown && ClickSpell(controls, model, at)) return;
            int slot = _hud.LevelAt(at);
            if (slot >= 0) controls.LevelUp(slot);
        }

        private bool ClickSpell(PlayerControls controls, OwnHud model, Vector2 at)
        {
            int place = _shop.Spells.PlaceAt(at), spell = _shop.Spells.SpellAt(at), role = _shop.Spells.RoleAt(at);
            if (role >= 0 && model.Spells.MayServe && model.Spells.Role != (ClaimantRole)role) controls.Serve((ClaimantRole)role);
            if (place >= 0) model.Spells.Pick(place);
            else if (spell >= 0 && model.Shop.IsOpen && model.Spells.Held(model.Spells.Place) != spell) controls.Choose(spell, model.Spells.Place);
            return place >= 0 || spell >= 0 || role >= 0;
        }
    }
}
