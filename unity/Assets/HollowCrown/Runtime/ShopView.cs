using System;
using System.Globalization;
using System.Text;
using HollowCrown.Client;
using HollowCrown.Sim.Items;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>One piece of Regalia on offer: name, price, what it gives and what it is made of.</summary>
    public sealed class ShopCard
    {
        public readonly VisualElement Root = new VisualElement();
        public readonly PictureElement Picture = new PictureElement();
        public readonly Label Name = new Label(), Price = new Label(), Gives = new Label(), Parts = new Label();
        internal int ShownPrice = -1;
        internal int ShownState = -1;
    }

    /// <summary>
    /// The shop's window (M6 HUD c), drawn from <see cref="OwnShop"/>: every piece of Regalia with its price now (parts
    /// owned taken off), gold-edged when it can be bought this moment, and a row of the pieces held with what each sells
    /// for. It may be opened anywhere, to plan; it sells only where the server does. Built once in code on the
    /// <see cref="OwnHudView"/>'s screen; <see cref="Apply"/> writes only what changed. Clicks are
    /// <see cref="HudInput"/>'s.
    /// </summary>
    public sealed class ShopView
    {
        public const int Columns = 4;
        private const float CardWidth = 190f, CardHeight = 104f, SlotWidth = 126f, Gap = 6f, CardPicture = 46f, HeldPicture = 36f;

        public static readonly Color TooDear = new Color(0.86f, 0.36f, 0.32f);

        private readonly ShopCard[] _cards;
        private readonly Label[] _held = new Label[Inventory.Slots];
        private readonly PictureElement[] _heldPictures = new PictureElement[Inventory.Slots];
        private readonly RegaliaDefinition?[] _shownHeld = new RegaliaDefinition?[Inventory.Slots];
        private int _shownOpen = -1;

        public ShopView(VisualElement screen, OwnShop shop, InputActionMap keys)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            if (shop == null) throw new ArgumentNullException(nameof(shop));
            if (keys == null) throw new ArgumentNullException(nameof(keys));
            Window = HudOrnaments.Plate(new VisualElement { name = "shop" }, OwnHudView.Trim);
            Window.style.position = Position.Absolute;
            Window.style.left = 24;
            Window.style.top = 120;
            Window.style.width = Columns * (CardWidth + Gap) + 32f;
            Window.style.paddingLeft = Window.style.paddingTop = Window.style.paddingBottom = 12;
            Window.style.display = DisplayStyle.None;
            screen.Add(Window);

            var title = new Label("Regalia (" + keys.FindAction(ControlBindings.Shop, true).GetBindingDisplayString() + ")");
            title.style.fontSize = 20;
            title.style.color = OwnHudView.Gold;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            Window.Add(title);
            Note = new Label();
            Note.style.fontSize = 14;
            Note.style.marginBottom = 8;
            Window.Add(Note);

            VisualElement grid = Row();
            Window.Add(grid);
            _cards = new ShopCard[shop.Count];
            for (int i = 0; i < _cards.Length; i++) grid.Add((_cards[i] = Card(shop[i].Definition)).Root);

            var mine = new Label("What you hold: click to sell");
            mine.style.fontSize = 14;
            mine.style.marginTop = 6;
            mine.style.marginBottom = 4;
            Window.Add(mine);
            VisualElement held = Row();
            Window.Add(held);
            for (int s = 0; s < _held.Length; s++)
            {
                Label slot = OwnHudView.Box(new Label(), OwnHudView.Slot, OwnHudView.Trim);
                slot.style.width = SlotWidth;
                slot.style.height = 46;
                slot.style.marginLeft = 0;
                slot.style.marginRight = Gap;
                slot.style.fontSize = 12;
                slot.style.paddingLeft = HeldPicture + 2f;
                slot.style.paddingRight = slot.style.paddingTop = slot.style.paddingBottom = 0;
                slot.style.whiteSpace = WhiteSpace.Normal;
                slot.style.unityTextAlign = TextAnchor.MiddleCenter;
                PictureElement picture = _heldPictures[s] = new PictureElement();
                picture.style.position = Position.Absolute;
                picture.style.left = picture.style.top = picture.style.bottom = 0;
                picture.style.width = HeldPicture;
                slot.Add(picture);
                held.Add(_held[s] = slot);
            }
        }

        public VisualElement Window { get; }
        /// <summary>Whether one may buy here, and if not, where.</summary>
        public Label Note { get; }
        public ShopCard Card(int regalia) => _cards[regalia];
        public Label Held(int slot) => _held[slot];
        public PictureElement PictureHeld(int slot) => _heldPictures[slot];
        public bool Shown { get; private set; }

        public void Show(bool shown)
        {
            if (shown == Shown) return;
            Shown = shown;
            Window.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>The piece on offer at this place of the panel, or −1.</summary>
        public int PieceAt(Vector2 place)
        {
            for (int i = 0; Shown && i < _cards.Length; i++) if (_cards[i].Root.worldBound.Contains(place)) return i;
            return -1;
        }

        /// <summary>The inventory slot at this place of the panel, or −1.</summary>
        public int HeldAt(Vector2 place)
        {
            for (int s = 0; Shown && s < _held.Length; s++) if (_held[s].worldBound.Contains(place)) return s;
            return -1;
        }

        public void Apply(OwnHud hud)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            if (!Shown) return; // whatever changes meanwhile is written when it opens
            OwnShop shop = hud.Shop;
            int open = shop.IsOpen ? 1 : 0;
            if (open != _shownOpen)
            {
                _shownOpen = open;
                Note.text = shop.IsOpen ? "Click a piece to buy it." : "You can buy and sell at your fountain, or while fallen.";
            }
            for (int i = 0; i < _cards.Length; i++) Write(_cards[i], in shop[i]);
            for (int s = 0; s < _held.Length; s++)
            {
                RegaliaDefinition? piece = hud.Regalia(s);
                if (ReferenceEquals(piece, _shownHeld[s])) continue;
                _shownHeld[s] = piece;
                _heldPictures[s].Picture = piece == null ? null : Picture.Of(piece.Id);
                _held[s].text = piece == null ? ""
                    : string.Format(CultureInfo.InvariantCulture, "{0}\nsells for {1}", HudText.Name(piece.Id), shop.SellPrice(s));
            }
        }

        private static void Write(ShopCard card, in ShopOffer offer)
        {
            if (offer.Price != card.ShownPrice) card.Price.text = (card.ShownPrice = offer.Price).ToString(CultureInfo.InvariantCulture);
            int state = (offer.CanBuy ? 1 : 0) | (offer.Affordable ? 2 : 0) | (offer.HasRoom ? 4 : 0);
            if (state == card.ShownState) return;
            card.ShownState = state;
            OwnHudView.Border(card.Root, offer.CanBuy ? OwnHudView.Gold : OwnHudView.Trim);
            card.Price.style.color = offer.Affordable ? OwnHudView.Gold : TooDear;
            card.Root.style.opacity = offer.HasRoom ? 1f : 0.45f;
        }

        private static ShopCard Card(RegaliaDefinition piece)
        {
            var card = new ShopCard();
            OwnHudView.Box(card.Root, OwnHudView.Slot, OwnHudView.Trim);
            card.Root.style.width = CardWidth;
            card.Root.style.height = CardHeight;
            card.Root.style.marginRight = card.Root.style.marginBottom = Gap;
            card.Root.style.paddingLeft = card.Root.style.paddingRight = 4;
            var head = Row();
            head.style.flexWrap = Wrap.NoWrap;
            head.style.justifyContent = Justify.SpaceBetween;
            card.Root.Add(head);
            card.Name.text = HudText.Name(piece.Id);
            card.Name.style.fontSize = 15;
            card.Name.style.unityFontStyleAndWeight = FontStyle.Bold;
            head.Add(card.Name);
            card.Price.style.fontSize = 15;
            card.Price.style.unityFontStyleAndWeight = FontStyle.Bold;
            head.Add(card.Price);
            card.Picture.Picture = Picture.Of(piece.Id);
            card.Picture.style.position = Position.Absolute;
            card.Picture.style.right = 6;
            card.Picture.style.top = 26;
            card.Picture.style.width = card.Picture.style.height = CardPicture;
            card.Root.Add(card.Picture);
            card.Gives.text = HudText.Stats(piece);
            card.Gives.style.fontSize = 13;
            card.Root.Add(card.Gives);
            var parts = new StringBuilder();
            for (int i = 0; i < piece.Components.Length; i++)
                parts.Append(i == 0 ? "from " : " + ").Append(HudText.Name(piece.Components[i].Id));
            card.Parts.text = parts.ToString();
            card.Parts.style.position = Position.Absolute;
            card.Parts.style.left = card.Parts.style.right = 4;
            card.Parts.style.bottom = 2;
            card.Parts.style.fontSize = 11;
            card.Parts.style.whiteSpace = WhiteSpace.Normal;
            card.Parts.style.color = new Color(0.68f, 0.65f, 0.60f);
            card.Root.Add(card.Parts);
            return card;
        }

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            return row;
        }
    }
}
