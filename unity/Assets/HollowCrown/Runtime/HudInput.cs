using System;
using HollowCrown.Client;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// The pointer on the HUD (M6 HUD c). Each frame, before the orders: the shop key opens and closes the shop, Escape
    /// closes it, and a click on the HUD, with either button, buys the piece under it, sells the piece held, or spends a
    /// skill point on the ability whose + it hits. It asks only for what the HUD shows as possible; the server decides.
    /// It goes by the layout last drawn, what the player saw when clicking, and through the same input actions as every
    /// key, so a rebound button works here too.
    /// </summary>
    public sealed class HudInput
    {
        private readonly OwnHudView _hud;
        private readonly ShopView _shop;

        public HudInput(OwnHudView hud, ShopView shop)
        {
            _hud = hud ?? throw new ArgumentNullException(nameof(hud));
            _shop = shop ?? throw new ArgumentNullException(nameof(shop));
        }

        /// <summary>
        /// Whether the pointer is on the HUD: then its clicks are no orders to the Claimant. What a click asks for goes
        /// into <paramref name="controls"/> and leaves with this frame's orders.
        /// </summary>
        public bool Frame(ControlsDriver driver, PlayerControls? controls, OwnHud model, float screenWidth, float screenHeight)
        {
            if (driver == null) throw new ArgumentNullException(nameof(driver));
            if (model == null) throw new ArgumentNullException(nameof(model));
            if (!_hud.Shown || !_hud.TryPlace(driver.Pointer, screenWidth, screenHeight, out Vector2 at)) return false;
            bool on = _hud.Panel.worldBound.Contains(at) || (_shop.Shown && _shop.Window.worldBound.Contains(at));
            if (on && controls != null && driver.ClickPressed) Click(controls, model, at);
            if (driver.ShopPressed) _shop.Show(!_shop.Shown);
            else if (driver.CancelPressed) _shop.Show(false);
            return on;
        }

        private void Click(PlayerControls controls, OwnHud model, Vector2 at)
        {
            int piece = _shop.PieceAt(at);
            if (piece >= 0)
            {
                if (model.Shop[piece].CanBuy) controls.Buy(piece);
                return;
            }
            int held = _shop.HeldAt(at);
            if (held >= 0)
            {
                if (model.Shop.IsOpen && model.Shop.SellPrice(held) > 0) controls.Sell(held);
                return;
            }
            int slot = _hud.LevelAt(at);
            if (slot >= 0) controls.LevelUp(slot);
        }
    }
}
