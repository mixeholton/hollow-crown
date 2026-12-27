using System;
using System.Collections.Generic;
using System.Globalization;
using HollowCrown.Client;
using HollowCrown.Sim.Items;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>One piece of Regalia on offer: its picture, name and price, and its place in what is best for the Claimant.</summary>
    public sealed class ShopCard
    {
        public readonly VisualElement Root = new VisualElement();
        public readonly PictureElement Picture = new PictureElement();
        public readonly Label Name = new Label(), Price = new Label(), Place = new Label();
        internal int ShownPrice = int.MinValue, ShownParts;
        internal int ShownState = -1;
    }

    /// <summary>
    /// The shop's window (M6 HUD c), drawn from <see cref="OwnShop"/>: every piece of Regalia on the shelf of its kind
    /// with its price now (parts owned taken off), gold-edged when it can be bought this moment, in candlelight with what can
    /// be paid of it when a press only begins it, and numbered when it is advised, and a row of the pieces held with what each sells for, above it the button that undoes the last trade. Beside it, on the right, the
    /// <see cref="AdviceView"/>, and between them the <see cref="SpellsView"/>. It may be opened anywhere, to plan; it sells only where the server does. Built once
    /// in code on the <see cref="OwnHudView"/>'s screen; <see cref="Apply"/> writes only what changed. Clicks are
    /// <see cref="HudInput"/>'s.
    /// </summary>
    public sealed class ShopView
    {
        public const int Columns = 5;
        private const float CardWidth = 154f, CardHeight = 46f, SlotWidth = 126f, Gap = 6f, CardPicture = 40f, HeldPicture = 36f;

        public static readonly Color TooDear = new Color(0.86f, 0.36f, 0.32f);
        private static readonly Color Quiet = new Color(0.68f, 0.65f, 0.60f);
        /// <summary>A press begins it: some of its parts can be paid.</summary>
        public static readonly Color Begins = new Color(1f, 0.71f, 0.33f);

        private readonly ShopCard[] _cards;
        private readonly List<Label> _shelves = new List<Label>();
        private readonly Label[] _held = new Label[Inventory.Slots];
        private readonly PictureElement[] _heldPictures = new PictureElement[Inventory.Slots];
        private readonly RegaliaDefinition?[] _shownHeld = new RegaliaDefinition?[Inventory.Slots];
        private int _shownAdvice = -1, _shownOpen = -1, _handedIn = -1, _shownUndo = -1;

        public ShopView(VisualElement screen, OwnHud hud, InputActionMap keys)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            if (keys == null) throw new ArgumentNullException(nameof(keys));
            OwnShop shop = hud.Shop;
            Window = HudOrnaments.Plate(new VisualElement { name = "shop" }, OwnHudView.Trim);
            Window.style.position = Position.Absolute;
            Window.style.left = 24;
            Window.style.top = 92;
            Window.style.width = Columns * (CardWidth + Gap) + 32f;
            Window.style.paddingLeft = Window.style.paddingTop = Window.style.paddingBottom = 12;
            Window.style.display = DisplayStyle.None;
            screen.Add(Window);

            var title = new Label("Regalia (" + KeyPress.NameOf(keys.FindAction(ControlBindings.Shop, true)) + ")");
            title.style.fontSize = 20;
            title.style.color = OwnHudView.Gold;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            Window.Add(title);
            Note = new Label();
            Note.style.fontSize = 14;
            Note.style.marginBottom = 2;
            Window.Add(Note);

            Spells = new SpellsView(screen, hud.Spells, keys, 24f + Columns * (CardWidth + Gap) + 32f + 12f);
            _cards = new ShopCard[shop.Count];
            VisualElement line = Window;
            foreach (RegaliaKind kind in (RegaliaKind[])Enum.GetValues(typeof(RegaliaKind)))
            {
                if (kind == RegaliaKind.Hunt) line = Spells.Hunt; // under the roles, for it is sold to one of them
                else if (kind != RegaliaKind.Device) Window.Add(line = Row()); // what is set down shares the draughts' line: the window has no height to spare
                var block = new VisualElement();
                line.Add(block);
                var name = new Label(ShopText.Shelf(kind));
                name.style.fontSize = 13;
                name.style.color = Quiet;
                name.style.marginTop = name.style.marginBottom = name.style.paddingTop = name.style.paddingBottom = 1;
                block.Add(name);
                _shelves.Add(name);
                VisualElement shelf = Row();
                block.Add(shelf);
                for (int i = 0; i < _cards.Length; i++)
                    if (shop[i].Definition.Kind == kind) shelf.Add((_cards[i] = NewCard(shop[i].Definition)).Root);
            }
            var mine = new Label("What you hold: click to sell");
            mine.style.fontSize = 14;
            mine.style.marginTop = 2;
            mine.style.marginBottom = 4;
            VisualElement above = Row();
            above.style.justifyContent = Justify.SpaceBetween;
            above.style.marginRight = 24f + Gap;
            Window.Add(above);
            above.Add(mine);
            Undo = OwnHudView.Box(new Label(), OwnHudView.Slot, OwnHudView.Gold);
            Undo.style.fontSize = 13;
            Undo.style.color = OwnHudView.Gold;
            Undo.style.marginTop = Undo.style.marginBottom = Undo.style.paddingTop = Undo.style.paddingBottom = 0;
            Undo.style.paddingLeft = Undo.style.paddingRight = 10;
            Undo.style.unityTextAlign = TextAnchor.MiddleCenter;
            Undo.style.visibility = Visibility.Hidden; // its place is kept: the slots below do not move
            above.Add(Undo);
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
            Advice = new AdviceView(screen);
        }

        public VisualElement Window { get; }
        /// <summary>Whether one may buy here, and if not, where.</summary>
        public Label Note { get; }
        /// <summary>The button that undoes the last trade; seen only when there is one.</summary>
        public Label Undo { get; }
        public ShopCard Card(int regalia) => _cards[regalia];
        public IReadOnlyList<Label> Shelves => _shelves;
        /// <summary>What is best to buy, and all about the piece the pointer rests on.</summary>
        public AdviceView Advice { get; }
        /// <summary>The roles, the hunt's shelf and the spells of one's choice.</summary>
        public SpellsView Spells { get; }
        public Label Held(int slot) => _held[slot];
        public PictureElement PictureHeld(int slot) => _heldPictures[slot];
        public bool Shown { get; private set; }

        public void Show(bool shown)
        {
            if (shown == Shown) return;
            Shown = shown;
            Window.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            Advice.Show(shown);
            Spells.Show(shown);
        }

        /// <summary>Whether this place of the panel is on one of its three windows.</summary>
        public bool Covers(Vector2 place) => Shown && (Window.worldBound.Contains(place) || Advice.Window.worldBound.Contains(place) || Spells.Window.worldBound.Contains(place));

        /// <summary>The piece on offer at this place of the panel, in either window, or −1.</summary>
        public int PieceAt(Vector2 place)
        {
            for (int i = 0; Shown && i < _cards.Length; i++) if (_cards[i].Root.worldBound.Contains(place)) return i;
            return Shown ? Advice.PieceAt(place) : -1;
        }

        /// <summary>The inventory slot at this place of the panel, or −1.</summary>
        public int HeldAt(Vector2 place)
        {
            for (int s = 0; Shown && s < _held.Length; s++) if (_held[s].worldBound.Contains(place)) return s;
            return -1;
        }

        /// <summary>Whether this place of the panel is on the undo button, seen or not.</summary>
        public bool UndoAt(Vector2 place) => Shown && Undo.worldBound.Contains(place);

        /// <summary>Says all there is to say about the piece the pointer rests on, on offer or held; it stays until the next.</summary>
        public void Point(Vector2? place, OwnHud hud)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            if (!Shown || !hud.IsShown || !(place is Vector2 at)) return;
            Spells.Point(at, hud);
            int piece = PieceAt(at), slot = piece >= 0 ? -1 : HeldAt(at);
            RegaliaDefinition? subject = piece >= 0 ? hud.Shop[piece].Definition : slot >= 0 ? hud.Regalia(slot) : null;
            HandIn(piece < 0 ? -1 : hud.Shop[piece].HandedIn);
            if (subject != null) Advice.Point(hud, subject, slot, at);
        }

        /// <summary>Marks the piece held that would be handed in for the one the pointer rests on.</summary>
        private void HandIn(int slot)
        {
            if (slot == _handedIn) return;
            if (_handedIn >= 0) OwnHudView.Border(_held[_handedIn], OwnHudView.Trim);
            if (slot >= 0) OwnHudView.Border(_held[slot], TooDear);
            _handedIn = slot;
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
                Note.text = shop.IsOpen ? "Click a piece to buy it, or as much of it as you can pay. The numbers: what is best for you, in that order." : "You can buy and sell at your fountain, or while fallen.";
            }
            int undo = shop.Undoes == null ? 0 : (shop.Undoes.Index + 1) * 4 + (shop.UndoesSale ? 1 : 0) + (shop.UndoesParts ? 2 : 0);
            if (undo != _shownUndo)
            {
                _shownUndo = undo;
                Undo.text = ShopText.Undo(shop);
                Undo.style.visibility = undo == 0 ? Visibility.Hidden : Visibility.Visible;
            }
            for (int i = 0; i < _cards.Length; i++) Write(_cards[i], in shop[i]);
            if (hud.Advice.Version != _shownAdvice)
            {
                _shownAdvice = hud.Advice.Version;
                for (int i = 0; i < _cards.Length; i++)
                {
                    int at = ShopText.PlaceInBuild(hud, shop[i].Definition);
                    _cards[i].Place.text = at < 0 ? "" : (at + 1).ToString(CultureInfo.InvariantCulture);
                }
            }
            Advice.Apply(hud);
            Spells.Apply(hud);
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
            int price = offer.HandedIn < 0 ? offer.Price : ~offer.Price;
            if (price != card.ShownPrice || offer.PartsPrice != card.ShownParts)
            {
                card.ShownPrice = price;
                card.ShownParts = offer.PartsPrice;
                card.Price.text = (offer.PartsPrice > 0 ? offer.PartsPrice.ToString(CultureInfo.InvariantCulture) + " of " : "") + offer.Price.ToString(CultureInfo.InvariantCulture) + (offer.HandedIn < 0 ? "" : " swap");
            }
            bool had = offer.Refusal == ShopRefusal.None;
            int state = (offer.CanBuy ? 1 : 0) | (offer.Affordable ? 2 : 0) | (had ? 4 : 0) | (offer.PartsPrice > 0 ? 8 : 0);
            if (state == card.ShownState) return;
            card.ShownState = state;
            OwnHudView.Border(card.Root, offer.CanBuy ? OwnHudView.Gold : offer.Sells ? Begins : OwnHudView.Trim);
            card.Price.style.color = offer.Affordable ? OwnHudView.Gold : offer.Sells ? Begins : TooDear;
            card.Root.style.opacity = had ? 1f : 0.45f;
        }

        private static ShopCard NewCard(RegaliaDefinition piece)
        {
            var card = new ShopCard();
            OwnHudView.Box(card.Root, OwnHudView.Slot, OwnHudView.Trim);
            card.Root.style.width = CardWidth;
            card.Root.style.height = CardHeight;
            card.Root.style.marginRight = Gap;
            card.Root.style.marginBottom = 4;
            card.Picture.Picture = Picture.Of(piece.Id);
            card.Picture.style.position = Position.Absolute;
            card.Picture.style.left = card.Picture.style.top = 1;
            card.Picture.style.width = card.Picture.style.height = CardPicture;
            card.Root.Add(card.Picture);
            card.Name.text = HudText.Name(piece.Id);
            Place(card.Name, 13, CardPicture + 5f, 2f);
            Place(card.Price, 14, CardPicture + 5f, 21f);
            card.Price.style.unityFontStyleAndWeight = FontStyle.Bold;
            Place(card.Place, 14, CardWidth - 22f, 21f);
            card.Place.style.color = Begins;
            card.Place.style.unityFontStyleAndWeight = FontStyle.Bold;
            card.Root.Add(card.Name);
            card.Root.Add(card.Price);
            card.Root.Add(card.Place);
            return card;
        }

        private static void Place(Label label, int size, float left, float top)
        {
            label.style.position = Position.Absolute;
            label.style.left = left;
            label.style.top = top;
            label.style.fontSize = size;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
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
