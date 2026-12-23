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
    /// <summary>One piece of Regalia on offer: its picture, name and price, and its place in what suits the Claimant.</summary>
    public sealed class ShopCard
    {
        public readonly VisualElement Root = new VisualElement();
        public readonly PictureElement Picture = new PictureElement();
        public readonly Label Name = new Label(), Price = new Label(), Place = new Label();
        internal int ShownPrice = -1;
        internal int ShownState = -1;
    }

    /// <summary>
    /// The shop's window (M6 HUD c), drawn from <see cref="OwnShop"/>: every piece of Regalia on the shelf of its kind
    /// with its price now (parts owned taken off), gold-edged when it can be bought this moment and numbered when it
    /// suits the Claimant; under them all there is to say about the one the pointer rests on; and a row of the pieces
    /// held with what each sells for. It may be opened anywhere, to plan; it sells only where the server does. Built once
    /// in code on the <see cref="OwnHudView"/>'s screen; <see cref="Apply"/> writes only what changed. Clicks are
    /// <see cref="HudInput"/>'s.
    /// </summary>
    public sealed class ShopView
    {
        public const int Columns = 5;
        private const float CardWidth = 154f, CardHeight = 46f, SlotWidth = 126f, Gap = 6f, CardPicture = 40f, HeldPicture = 36f, AboutHeight = 132f;
        private const string Hover = "Rest the pointer on a piece to read what it does.";

        public static readonly Color TooDear = new Color(0.86f, 0.36f, 0.32f);
        private static readonly Color Quiet = new Color(0.68f, 0.65f, 0.60f), CandleLight = new Color(1f, 0.71f, 0.33f);

        private readonly ShopCard[] _cards;
        private readonly List<Label> _shelves = new List<Label>();
        private readonly Label[] _held = new Label[Inventory.Slots];
        private readonly PictureElement[] _heldPictures = new PictureElement[Inventory.Slots];
        private readonly RegaliaDefinition?[] _shownHeld = new RegaliaDefinition?[Inventory.Slots];
        private object? _shownBuild;
        private int _shownOpen = -1;
        private RegaliaDefinition? _subject;
        private int _subjectVersion;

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
            Note.style.marginBottom = 2;
            Window.Add(Note);

            _cards = new ShopCard[shop.Count];
            foreach (RegaliaKind kind in (RegaliaKind[])Enum.GetValues(typeof(RegaliaKind)))
            {
                var name = new Label(ShopText.Shelf(kind));
                name.style.fontSize = 13;
                name.style.color = Quiet;
                name.style.marginTop = name.style.marginBottom = name.style.paddingTop = name.style.paddingBottom = 1;
                Window.Add(name);
                _shelves.Add(name);
                VisualElement shelf = Row();
                Window.Add(shelf);
                for (int i = 0; i < _cards.Length; i++)
                    if (shop[i].Definition.Kind == kind) shelf.Add((_cards[i] = NewCard(shop[i].Definition)).Root);
            }
            Window.Add(NewAbout());

            var mine = new Label("What you hold: click to sell");
            mine.style.fontSize = 14;
            mine.style.marginTop = 2;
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
        public IReadOnlyList<Label> Shelves => _shelves;
        /// <summary>What the pointer rests on, in words: its name, what it gives, and the rest there is to say.</summary>
        public VisualElement About { get; } = new VisualElement();
        public Label AboutTitle { get; } = new Label();
        public Label AboutGives { get; } = new Label();
        public Label AboutMore { get; } = new Label();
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

        /// <summary>Says all there is to say about the piece the pointer rests on, on offer or held; it stays until the next.</summary>
        public void Point(Vector2? place, OwnHud hud)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            if (!Shown || !hud.IsShown || !(place is Vector2 at)) return;
            int piece = PieceAt(at), slot = piece >= 0 ? -1 : HeldAt(at);
            RegaliaDefinition? subject = piece >= 0 ? hud.Shop[piece].Definition : slot >= 0 ? hud.Regalia(slot) : null;
            if (subject == null) return;
            int version = slot >= 0 ? 8 + slot + 16 * hud.Grown(slot) : (hud.Shop[piece].MayHold ? 1 : 0) | (hud.Shop[piece].HasRoom ? 2 : 0);
            if (ReferenceEquals(subject, _subject) && version == _subjectVersion) return;
            _subject = subject;
            _subjectVersion = version;
            AboutTitle.text = HudText.Name(subject.Id);
            AboutGives.text = HudText.Stats(subject);
            AboutMore.text = ShopText.About(hud, subject, slot);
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
                Note.text = shop.IsOpen ? "Click a piece to buy it. The numbers: what suits you, in the order to buy it." : "You can buy and sell at your fountain, or while fallen.";
            }
            for (int i = 0; i < _cards.Length; i++) Write(_cards[i], in shop[i]);
            if (!ReferenceEquals(hud.Build, _shownBuild))
            {
                _shownBuild = hud.Build;
                for (int i = 0; i < _cards.Length; i++)
                {
                    int at = ShopText.PlaceInBuild(hud, shop[i].Definition);
                    _cards[i].Place.text = at < 0 ? "" : (at + 1).ToString(CultureInfo.InvariantCulture);
                }
            }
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
            int state = (offer.CanBuy ? 1 : 0) | (offer.Affordable ? 2 : 0) | (offer.HasRoom && offer.MayHold ? 4 : 0);
            if (state == card.ShownState) return;
            card.ShownState = state;
            OwnHudView.Border(card.Root, offer.CanBuy ? OwnHudView.Gold : OwnHudView.Trim);
            card.Price.style.color = offer.Affordable ? OwnHudView.Gold : TooDear;
            card.Root.style.opacity = offer.HasRoom && offer.MayHold ? 1f : 0.45f;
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
            card.Place.style.color = CandleLight;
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

        private VisualElement NewAbout()
        {
            OwnHudView.Box(About, OwnHudView.Slot, OwnHudView.Trim);
            About.style.width = Columns * (CardWidth + Gap) - Gap;
            About.style.height = AboutHeight;
            About.style.marginTop = 4;
            const float Left = 232f;
            Place(AboutTitle, 18, 10f, 5f);
            AboutTitle.style.color = OwnHudView.Gold;
            AboutTitle.style.unityFontStyleAndWeight = FontStyle.Bold;
            Place(AboutGives, 15, 10f, 29f);
            Place(AboutMore, 14, Left, 7f);
            AboutMore.style.width = Columns * (CardWidth + Gap) - Gap - Left - 14f;
            AboutMore.style.whiteSpace = WhiteSpace.Normal;
            AboutMore.text = Hover;
            About.Add(AboutTitle);
            About.Add(AboutGives);
            About.Add(AboutMore);
            return About;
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
