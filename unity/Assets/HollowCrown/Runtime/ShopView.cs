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
        /// <summary>Seen on what is held.</summary>
        public readonly TickElement Tick = new TickElement(15f);
        internal int ShownPrice = int.MinValue, ShownParts;
        internal int ShownState = -1;
        /// <summary>What it is to the player.</summary>
        public CardRank Rank { get; internal set; }
        /// <summary>Whether it is of the use sorted by, or none is.</summary>
        internal bool Sorted = true;
    }

    /// <summary>Whether a piece on the shelf is to stand out.</summary>
    public enum CardRank : byte { Any, Yours, Now, Next }

    /// <summary>
    /// The shop's window (M6 HUD c), drawn from <see cref="OwnShop"/>: every piece of Regalia on the shelf of its kind
    /// with its price now (parts owned taken off), edged when a press buys it or begins it (then with what can be paid of it),
    /// One alone is bright: the piece to work towards, "next". The part to buy for it now has its edge and says "buy now";
    /// what is held is quiet and has a tick. Over the shelves the <see cref="UsesView"/>. On top the pieces held with what
    /// each sells for, and the button that undoes the last trade. Beside it, on the right, the
    /// <see cref="AdviceView"/>, and between them the <see cref="SpellsView"/>. It may be opened anywhere, to plan; it sells only where the server does. Built once
    /// in code on the <see cref="OwnHudView"/>'s screen; <see cref="Apply"/> writes only what changed. Clicks are
    /// <see cref="HudInput"/>'s.
    /// </summary>
    public sealed class ShopView
    {
        public const int Columns = 5;
        private const float SearchWidth = 270f, SearchHeight = 25f;
        private const float CardWidth = 154f, CardHeight = 37f, SlotWidth = 126f, Gap = 6f, CardPicture = 32f, HeldPicture = 38f;

        public static readonly Color TooDear = new Color(0.86f, 0.36f, 0.32f);
        private static readonly Color Quiet = new Color(0.68f, 0.65f, 0.60f);
        /// <summary>A press begins it: some of its parts can be paid.</summary>
        public static readonly Color Begins = new Color(1f, 0.71f, 0.33f);
        /// <summary>The edges of what a press buys, or begins: there are many of them, so they are quieter than what is held or next.</summary>
        public static readonly Color Buys = new Color(0.66f, 0.55f, 0.27f), BeginsEdge = new Color(0.62f, 0.44f, 0.22f);
        /// <summary>The ground and the edge of the one piece that is next, and what is written on it.</summary>
        public static readonly Color Bright = new Color(1f, 0.74f, 0.36f), BrightEdge = new Color(1f, 0.93f, 0.76f), Ink = new Color(0.11f, 0.07f, 0.04f);
        /// <summary>The ground under the part to buy for it now.</summary>
        public static readonly Color NextUp = new Color(0.42f, 0.24f, 0.07f);

        private readonly ShopCard[] _cards;
        private readonly List<Label> _shelves = new List<Label>();
        private readonly Label[] _held = new Label[Inventory.Slots];
        private readonly PictureElement[] _heldPictures = new PictureElement[Inventory.Slots];
        private readonly RegaliaDefinition?[] _shownHeld = new RegaliaDefinition?[Inventory.Slots];
        private int _shownAdvice = -1, _shownOpen = -1, _shownOnly, _handedIn = -1, _shownUndo = -1, _shownFind = -1;
        private readonly SearchBar _bar;
        private Vector2? _pointer;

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

            VisualElement above = Row();
            above.style.flexWrap = Wrap.NoWrap;
            above.style.alignItems = Align.Center;
            above.style.marginRight = 24f + Gap;
            Window.Add(above);
            var title = new Label("Regalia (" + KeyPress.NameOf(keys.FindAction(ControlBindings.Shop, true)) + ")");
            title.style.fontSize = 20;
            title.style.color = OwnHudView.Gold;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.marginTop = title.style.marginBottom = title.style.paddingTop = title.style.paddingBottom = 0;
            above.Add(title);
            Find = new ShopSearch(shop);
            _bar = new SearchBar(SearchWidth, SearchHeight, 13, "Search: a name, or what it does");
            _bar.Root.style.marginLeft = 18;
            above.Add(_bar.Root);
            Undo = OwnHudView.Box(new Label(), OwnHudView.Slot, OwnHudView.Gold);
            Undo.style.fontSize = 13;
            Undo.style.color = OwnHudView.Gold;
            Undo.style.marginTop = Undo.style.marginBottom = Undo.style.paddingTop = Undo.style.paddingBottom = 0;
            Undo.style.paddingLeft = Undo.style.paddingRight = 10;
            Undo.style.marginLeft = StyleKeyword.Auto;
            Undo.style.unityTextAlign = TextAnchor.MiddleCenter;
            Undo.style.visibility = Visibility.Hidden; // its place is kept: what is below does not move
            above.Add(Undo);
            Hold();
            Note = new Label();
            Note.style.fontSize = 13;
            Note.style.marginTop = Note.style.marginBottom = 3;
            Note.style.paddingTop = Note.style.paddingBottom = 0;
            Window.Add(Note);
            Uses = new UsesView(Window);

            Spells = new SpellsView(screen, hud.Spells, keys, 24f + Columns * (CardWidth + Gap) + 32f + 12f);
            _cards = new ShopCard[shop.Count];
            VisualElement line = Window;
            foreach (RegaliaKind kind in (RegaliaKind[])Enum.GetValues(typeof(RegaliaKind)))
            {
                if (kind == RegaliaKind.Hunt) line = Spells.Hunt; // under the roles, for it is sold to one of them
                else if (kind != RegaliaKind.Device) Window.Add(line = Row()); // what is set down shares the draughts' line: the window has no height to spare
                Shelve(shop, line, ShopText.Shelf(kind), piece => piece.Kind == kind && !ShopText.IsOnHealthShelf(piece));
                if (kind != RegaliaKind.Guard) continue;
                Window.Add(line = Row());
                Shelve(shop, line, ShopText.HealthShelf, ShopText.IsOnHealthShelf);
            }
            Advice = new AdviceView(screen);
        }

        private void Shelve(OwnShop shop, VisualElement line, string title, Predicate<RegaliaDefinition> belongs)
        {
            var block = new VisualElement();
            line.Add(block);
            var name = new Label(title);
            name.style.fontSize = 13;
            name.style.color = Quiet;
            name.style.marginTop = name.style.marginBottom = name.style.paddingTop = name.style.paddingBottom = 0;
            block.Add(name);
            _shelves.Add(name);
            VisualElement shelf = Row();
            block.Add(shelf);
            for (int i = 0; i < _cards.Length; i++)
                if (belongs(shop[i].Definition)) shelf.Add((_cards[i] = NewCard(shop[i].Definition)).Root);
        }

        /// <summary>The row of what the player holds, at the top: it is what one looks for first.</summary>
        private void Hold()
        {
            VisualElement held = Row();
            held.style.marginTop = 5;
            Window.Add(held);
            for (int s = 0; s < _held.Length; s++)
            {
                Label slot = OwnHudView.Box(new Label(), OwnHudView.Slot, OwnHudView.Trim);
                slot.style.width = SlotWidth;
                slot.style.height = 44;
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
        /// <summary>The button that undoes the last trade; seen only when there is one.</summary>
        public Label Undo { get; }
        /// <summary>What the pieces are for, to sort by.</summary>
        public UsesView Uses { get; }
        /// <summary>What is searched for, and the bar that shows it.</summary>
        public ShopSearch Find { get; }
        public VisualElement Search => _bar.Root;
        public Label SearchText => _bar.Text;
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

        public bool SearchAt(Vector2 place) => Shown && Search.worldBound.Contains(place);

        /// <summary>Sorts the shelves by the use at this place, or not any more; false where there is none.</summary>
        public bool SortAt(Vector2 place) => Shown && Uses.Click(place);

        /// <summary>Says all there is to say about the piece the pointer rests on, on offer or held; it stays until the next.</summary>
        public void Point(Vector2? place, OwnHud hud)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            _pointer = place;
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
            _bar.Apply(Find.Line.Text, Find.IsOpen, _pointer is Vector2 over && SearchAt(over));
            bool sought = Find.Version != _shownFind;
            if (open != _shownOpen || sought)
            {
                (_shownOpen, _shownFind) = (open, Find.Version);
                Note.text = Find.Says.Length > 0 ? Find.Says + ". Click the search again to begin anew." : shop.IsOpen ? "Click a piece to buy it, or as much of it as you can pay; one of yours, above, to sell it." : "You can buy and sell at your fountain, or while fallen.";
            }
            int undo = shop.Undoes == null ? 0 : (shop.Undoes.Index + 1) * 4 + (shop.UndoesSale ? 1 : 0) + (shop.UndoesParts ? 2 : 0);
            if (undo != _shownUndo)
            {
                _shownUndo = undo;
                Undo.text = ShopText.Undo(shop);
                Undo.style.visibility = undo == 0 ? Visibility.Hidden : Visibility.Visible;
            }
            if (hud.Advice.Version != _shownAdvice || sought || (int)Uses.Only != _shownOnly)
            {
                _shownAdvice = hud.Advice.Version;
                _shownOnly = (int)Uses.Only;
                for (int i = 0; i < _cards.Length; i++) Mark(_cards[i], hud, shop[i].Definition, Uses.Shows(shop[i].Definition) && Find.Shows(i));
            }
            for (int i = 0; i < _cards.Length; i++) Write(_cards[i], in shop[i]);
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

        /// <summary>What the piece is to the player: the next, the part to buy for it now, its own, or none of these.</summary>
        private static void Mark(ShopCard card, OwnHud hud, RegaliaDefinition piece, bool sorted)
        {
            card.Place.text = ShopText.Badge(hud, piece);
            bool now = piece.Index == hud.Advice.Next, goal = hud.Advice.Goal >= 0 && hud.Advice.Build[hud.Advice.Goal] == piece;
            bool held = ShopText.Held(hud, piece) > 0;
            card.Rank = goal ? CardRank.Next : now ? CardRank.Now : held ? CardRank.Yours : CardRank.Any;
            card.Root.style.backgroundColor = goal ? Bright : now ? NextUp : OwnHudView.Slot;
            card.Name.style.color = goal ? Ink : OwnHudView.Text;
            card.Place.style.color = goal ? Ink : card.Rank == CardRank.Yours ? TickElement.Ink : Begins;
            card.Tick.Shown = held;
            card.Sorted = sorted;
            card.ShownState = -1;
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
            OwnHudView.Border(card.Root, card.Rank == CardRank.Next ? BrightEdge : card.Rank == CardRank.Now ? Begins : offer.CanBuy ? Buys : offer.Sells ? BeginsEdge : OwnHudView.Trim);
            card.Price.style.color = card.Rank == CardRank.Next ? Ink : offer.Affordable ? OwnHudView.Gold : offer.Sells ? Begins : TooDear;
            card.Root.style.opacity = !card.Sorted ? 0.12f : had || card.Rank != CardRank.Any ? 1f : 0.45f;
            card.Price.style.display = !had && card.Rank == CardRank.Yours && offer.Definition.Kind != RegaliaKind.Part ? DisplayStyle.None : DisplayStyle.Flex; // one of each: it is paid
        }

        private static ShopCard NewCard(RegaliaDefinition piece)
        {
            var card = new ShopCard();
            OwnHudView.Box(card.Root, OwnHudView.Slot, OwnHudView.Trim);
            card.Root.style.width = CardWidth;
            card.Root.style.height = CardHeight;
            card.Root.style.marginRight = Gap;
            card.Root.style.marginBottom = 3;
            card.Picture.Picture = Picture.Of(piece.Id);
            card.Picture.style.position = Position.Absolute;
            card.Picture.style.left = card.Picture.style.top = 1;
            card.Picture.style.width = card.Picture.style.height = CardPicture;
            card.Root.Add(card.Picture);
            card.Name.text = HudText.Name(piece.Id);
            Place(card.Name, 13, CardPicture + 5f, 0f);
            Place(card.Price, 14, CardPicture + 5f, 16f);
            card.Price.style.unityFontStyleAndWeight = FontStyle.Bold;
            Place(card.Place, 13, 0f, 17f);
            card.Place.style.left = StyleKeyword.Auto;
            card.Place.style.right = 6;
            card.Place.style.color = Begins;
            card.Place.style.unityFontStyleAndWeight = FontStyle.Bold;
            card.Root.Add(card.Name);
            card.Root.Add(card.Price);
            card.Root.Add(card.Place);
            card.Tick.style.right = 4;
            card.Tick.style.top = 2;
            card.Root.Add(card.Tick);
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
