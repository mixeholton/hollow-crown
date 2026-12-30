using System;
using System.Collections.Generic;
using System.Globalization;
using HollowCrown.Client;
using HollowCrown.Sim.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>One piece in the buying tree: its picture, its name and what is left to pay for it.</summary>
    public sealed class TreeCard
    {
        public readonly VisualElement Root = new VisualElement();
        public readonly PictureElement Picture = new PictureElement();
        public readonly Label Name = new Label(), Left = new Label();
        /// <summary>Seen on what is held.</summary>
        public readonly TickElement Tick = new TickElement(14f);
        internal int Piece = -1;
    }

    /// <summary>
    /// The shop's right-hand window, drawn from <see cref="OwnAdvice"/>: the one thing to buy next and why, bright
    /// (<see cref="NextCard"/>); under it two other ways to go on, quieter, each with what speaks for it against these
    /// enemies (<see cref="ChoiceCard"/>). No list of a whole build (the owner, 2026-12-30: advice, not a recipe). And, for the
    /// piece the pointer rested on last (the advised one until then), what it gives, all there is to say about it and
    /// the tree of what it is made of, with what is held and what is left to pay. Every picture here buys its piece.
    /// Part of <see cref="ShopView"/>, which shows it and hands it the pointer.
    /// </summary>
    public sealed class AdviceView
    {
        /// <summary>Under the kill feed, over the minimap.</summary>
        public const float Width = 540f, Top = 176f;
        private const float Inner = Width - 28f, WordsHeight = 126f, GivesWidth = 196f;
        private const float CardWidth = 98f, CardHeight = 48f, RowStep = 56f, TreePicture = 34f;

        private readonly ChoiceCard[] _choices = new ChoiceCard[ChoiceAdvisor.Most];
        private readonly List<TreeCard> _cards = new List<TreeCard>();
        private readonly List<TreeNode> _nodes = new List<TreeNode>();
        private readonly VisualElement _tree = new VisualElement();
        private float _shift;
        private int _shownVersion = -1;
        private RegaliaDefinition? _subject, _told, _writtenTold, _writtenTree;
        private int _slot = -1, _writtenWords, _writtenNodes;

        internal AdviceView(VisualElement screen)
        {
            Window = HudOrnaments.Plate(new VisualElement { name = "advice" }, OwnHudView.Trim);
            Window.style.position = Position.Absolute;
            Window.style.right = 24;
            Window.style.top = Top;
            Window.style.width = Width;
            Window.style.paddingLeft = Window.style.paddingTop = Window.style.paddingBottom = 12;
            Window.style.display = DisplayStyle.None;
            screen.Add(Window);

            Best = new NextCard(Inner);
            Window.Add(Best.Root);
            Plain(Or, 13, ShopView.Begins, bold: true);
            Or.text = "Or go another way:";
            Or.style.marginTop = 5;
            Or.style.marginBottom = 2;
            Window.Add(Or);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.SpaceBetween;
            row.style.width = Inner;
            Window.Add(row);
            for (int i = 0; i < _choices.Length; i++) row.Add((_choices[i] = new ChoiceCard((Inner - 8f) / 2f)).Root);

            var words = new VisualElement();
            words.style.height = WordsHeight + 26f;
            words.style.marginTop = 8;
            Window.Add(words);
            Put(words, Title, 18, 0f, 0f, Inner, OwnHudView.Gold, bold: true);
            Put(words, Gives, 14, 0f, 26f, GivesWidth, OwnHudView.Text);
            Put(words, More, 13, GivesWidth + 10f, 26f, Inner - GivesWidth - 10f, OwnHudView.Text);
            Words = words;

            _tree.style.width = Inner;
            _tree.style.height = RowStep * (RegaliaTree.MostRows - 1) + CardHeight;
            _tree.generateVisualContent += DrawLines;
            Window.Add(_tree);
        }

        public VisualElement Window { get; }
        /// <summary>What to buy next.</summary>
        public NextCard Best { get; }
        /// <summary>The line over the other ways; seen only when there are any.</summary>
        public Label Or { get; } = new Label();
        public ChoiceCard Choice(int index) => _choices[index];
        /// <summary>About the piece pointed at: its name, what it gives, and the rest there is to say.</summary>
        public Label Title { get; } = new Label();
        public Label Gives { get; } = new Label();
        public Label More { get; } = new Label();
        public VisualElement Words { get; }
        public VisualElement Tree => _tree;
        public int NodeCount { get; private set; }
        public TreeCard Node(int index) => _cards[index];

        internal void Show(bool shown)
        {
            Window.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (!shown) return;
            _subject = _told = null; // it opens on what is best now
            _slot = -1;
        }

        /// <summary>The piece a click at this place buys, or −1.</summary>
        internal int PieceAt(Vector2 place)
        {
            int best = Best.PieceAt(place);
            if (best >= 0) return best;
            int node = NodeAt(place);
            if (node >= 0) return _cards[node].Piece;
            foreach (ChoiceCard choice in _choices) if (choice.Root.worldBound.Contains(place)) return choice.Piece;
            return -1;
        }

        private int NodeAt(Vector2 place)
        {
            for (int i = 0; i < NodeCount; i++) if (_cards[i].Root.worldBound.Contains(place)) return i;
            return -1;
        }

        /// <summary>The pointer rests on this piece: tell of it. Over the tree itself the tree stays as it is.</summary>
        internal void Point(OwnHud hud, RegaliaDefinition piece, int slot, Vector2 place)
        {
            _told = piece;
            _slot = slot;
            if (NodeAt(place) < 0) _subject = piece;
            Tell(hud);
        }

        internal void Apply(OwnHud hud)
        {
            OwnAdvice advice = hud.Advice;
            if (advice.Version != _shownVersion)
            {
                _shownVersion = advice.Version;
                Best.Write(hud);
                Or.style.visibility = advice.Choices.Count > 0 ? Visibility.Visible : Visibility.Hidden;
                for (int i = 0; i < _choices.Length; i++) _choices[i].Write(hud, i < advice.Choices.Count ? advice.Choices[i] : (AdviceChoice?)null);
            }
            Tell(hud);
        }

        // ---------------------------------------------------------------- the piece pointed at

        private void Tell(OwnHud hud)
        {
            RegaliaDefinition? goal = hud.Advice.Goal < 0 ? null : hud.Advice.Build[hud.Advice.Goal];
            RegaliaDefinition? told = _told ?? goal, tree = _subject ?? goal;
            if (told == null || tree == null) return;
            if (_slot >= 0 && hud.Regalia(_slot) != told) _slot = -1; // sold or handed in meanwhile
            ref readonly ShopOffer offer = ref hud.Shop[told.Index];
            int version = hud.Advice.Version * 397 ^ (_slot + 1) ^ (_slot < 0 ? 0 : hud.Grown(_slot) << 3) ^ ((int)offer.Refusal << 20) ^ (offer.HandedIn + 1 << 24) ^ (offer.PartsPrice == 0 ? 0 : offer.Price - hud.Gold << 8);
            if (!ReferenceEquals(told, _writtenTold) || version != _writtenWords)
            {
                _writtenTold = told;
                _writtenWords = version;
                Title.text = HudText.Name(told.Id);
                Gives.text = HudText.Stats(told);
                More.text = ShopText.About(hud, told, _slot);
            }
            int nodes = hud.Advice.Version * 2 + (hud.Shop.IsOpen ? 1 : 0) ^ (hud.Shop[tree.Index].PartsPrice << 12);
            if (ReferenceEquals(tree, _writtenTree) && nodes == _writtenNodes) return;
            _writtenTree = tree;
            _writtenNodes = nodes;
            WriteTree(hud, tree);
        }

        private void WriteTree(OwnHud hud, RegaliaDefinition piece)
        {
            int columns = RegaliaTree.Write(piece, hud.Held, _nodes);
            bool whole = hud.Shop[piece.Index].Refusal == ShopRefusal.HasIt;
            float step = Inner / RegaliaTree.MostColumns;
            _shift = (Inner - columns * step) / 2f + (step - CardWidth) / 2f;
            while (_cards.Count < _nodes.Count) _tree.Add(NewCard().Root);
            for (int i = 0; i < _cards.Count; i++)
            {
                TreeCard card = _cards[i];
                card.Root.style.display = i < _nodes.Count ? DisplayStyle.Flex : DisplayStyle.None;
                if (i >= _nodes.Count) continue;
                TreeNode node = _nodes[i];
                bool held = node.Held || (whole && i == 0), done = node.Done || (whole && i > 0);
                card.Piece = node.Piece.Index;
                card.Picture.Picture = Picture.Of(node.Piece.Id);
                card.Name.text = HudText.Name(node.Piece.Id);
                card.Left.text = held || done ? "" : node.Left.ToString(CultureInfo.InvariantCulture);
                bool buys = !held && !done && hud.Shop[node.Piece.Index].CanBuy, begins = !held && !done && !buys && hud.Shop[node.Piece.Index].Sells;
                card.Tick.Shown = held;
                card.Left.style.color = buys ? OwnHudView.Gold : begins ? ShopView.Begins : hud.Gold >= node.Left ? OwnHudView.Text : ShopView.TooDear;
                OwnHudView.Border(card.Root, held ? TickElement.Ink : buys ? OwnHudView.Gold : begins ? ShopView.Begins : OwnHudView.Trim);
                card.Root.style.opacity = done ? 0.45f : 1f;
                card.Root.style.left = LeftOf(node);
                card.Root.style.top = node.Row * RowStep;
            }
            NodeCount = _nodes.Count;
            _tree.MarkDirtyRepaint();
        }

        private float LeftOf(in TreeNode node) => _shift + node.Column * (Inner / RegaliaTree.MostColumns);

        /// <summary>From each part up to what it goes into.</summary>
        private void DrawLines(MeshGenerationContext context)
        {
            Painter2D painter = context.painter2D;
            painter.lineWidth = 2f;
            for (int i = 0; i < _nodes.Count; i++)
            {
                TreeNode node = _nodes[i];
                if (node.Parent < 0) continue;
                TreeNode parent = _nodes[node.Parent];
                float x = LeftOf(node) + CardWidth / 2f, y = node.Row * RowStep, to = LeftOf(parent) + CardWidth / 2f, from = parent.Row * RowStep + CardHeight, middle = (y + from) / 2f;
                painter.strokeColor = node.Held ? TickElement.Ink : OwnHudView.Trim;
                painter.BeginPath();
                painter.MoveTo(new Vector2(x, y));
                painter.LineTo(new Vector2(x, middle));
                painter.LineTo(new Vector2(to, middle));
                painter.LineTo(new Vector2(to, from));
                painter.Stroke();
            }
        }

        // ---------------------------------------------------------------- building

        private TreeCard NewCard()
        {
            var card = new TreeCard();
            OwnHudView.Box(card.Root, OwnHudView.Slot, OwnHudView.Trim);
            card.Root.style.position = Position.Absolute;
            card.Root.style.width = CardWidth;
            card.Root.style.height = CardHeight;
            card.Picture.style.position = Position.Absolute;
            card.Picture.style.left = 0;
            card.Picture.style.top = 5;
            card.Picture.style.width = card.Picture.style.height = TreePicture;
            card.Root.Add(card.Picture);
            const float left = TreePicture + 3f;
            Put(card.Root, card.Name, 11, left, 0f, CardWidth - 4f - left, OwnHudView.Text);
            Put(card.Root, card.Left, 12, left, 28f, CardWidth - 4f - left, OwnHudView.Text, bold: true);
            card.Tick.style.right = card.Tick.style.bottom = 4;
            card.Root.Add(card.Tick);
            _cards.Add(card);
            return card;
        }

        internal static void Put(VisualElement parent, Label label, int size, float left, float top, float width, Color colour, bool bold = false)
        {
            Plain(label, size, colour, bold);
            label.style.position = Position.Absolute;
            label.style.left = left;
            label.style.top = top;
            label.style.width = width;
            label.style.whiteSpace = WhiteSpace.Normal;
            parent.Add(label);
        }

        private static void Plain(Label label, int size, Color colour, bool bold = false)
        {
            label.style.fontSize = size;
            label.style.color = colour;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
        }
    }
}
