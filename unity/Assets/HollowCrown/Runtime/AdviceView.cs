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
        internal int Piece = -1;
    }

    /// <summary>
    /// The shop's right-hand window, drawn from <see cref="OwnAdvice"/>: what is best for the player to buy now and why,
    /// with a line to click that buys it; the whole of the advice as a row of pictures, those held marked; and, for the
    /// piece the pointer rested on last (the advised one until then), what it gives, all there is to say about it and
    /// the tree of what it is made of, with what is held and what is left to pay. Every picture here buys its piece.
    /// Part of <see cref="ShopView"/>, which shows it and hands it the pointer.
    /// </summary>
    public sealed class AdviceView
    {
        /// <summary>Under the kill feed, over the minimap.</summary>
        public const float Width = 540f, Top = 176f;
        private const float Inner = Width - 28f, GoalSize = 64f, PlannedSize = 62f, WordsHeight = 126f, GivesWidth = 196f;
        private const float CardWidth = 98f, CardHeight = 48f, RowStep = 64f, TreePicture = 34f;

        private static readonly Color Quiet = new Color(0.68f, 0.65f, 0.60f), CandleLight = new Color(1f, 0.71f, 0.33f);

        private readonly PictureElement[] _planned = new PictureElement[BuildAdvice.Most];
        private readonly Label[] _marks = new Label[BuildAdvice.Most];
        private readonly int[] _plannedPiece = new int[BuildAdvice.Most];
        private readonly List<TreeCard> _cards = new List<TreeCard>();
        private readonly List<TreeNode> _nodes = new List<TreeNode>();
        private readonly VisualElement _tree = new VisualElement();
        private float _shift;
        private int _next = -1, _goal = -1, _shownVersion = -1;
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

            var title = new Label("Best for you now");
            Plain(title, 20, OwnHudView.Gold, bold: true);
            Window.Add(title);
            var goal = new VisualElement();
            goal.style.height = 116;
            goal.style.marginTop = 6;
            Window.Add(goal);
            OwnHudView.Box(Goal, OwnHudView.Slot, OwnHudView.Gold);
            Goal.style.position = Position.Absolute;
            Goal.style.width = Goal.style.height = GoalSize;
            goal.Add(Goal);
            const float left = GoalSize + 12f;
            Put(goal, GoalName, 18, left, 0f, Inner - left, CandleLight, bold: true);
            Put(goal, Why, 14, left, 24f, Inner - left, OwnHudView.Text);
            Put(goal, Step, 15, left, 62f, Inner - left, OwnHudView.Text, bold: true);
            OwnHudView.Box(Step, OwnHudView.Slot, OwnHudView.Trim);
            Step.style.paddingLeft = 8;
            Step.style.paddingTop = Step.style.paddingBottom = 2;
            Progress = OwnHudView.Box(new VisualElement(), OwnHudView.Slot, OwnHudView.Trim);
            Progress.style.position = Position.Absolute;
            Progress.style.top = 94;
            Progress.style.width = Inner;
            Progress.style.height = 20;
            ProgressGold = OwnHudView.Fill(Progress, new Color(0.62f, 0.44f, 0.18f));
            ProgressParts = OwnHudView.Fill(Progress, new Color(0.36f, 0.27f, 0.11f));
            ProgressText = OwnHudView.Over(Progress);
            ProgressText.style.fontSize = 13;
            goal.Add(Progress);

            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.marginTop = 6;
            Window.Add(row);
            for (int i = 0; i < _planned.Length; i++)
            {
                PictureElement picture = _planned[i] = OwnHudView.Box(new PictureElement(), OwnHudView.Slot, OwnHudView.Trim);
                picture.style.width = picture.style.height = PlannedSize;
                picture.style.marginRight = 8;
                Label mark = _marks[i] = new Label();
                OwnHudView.Cover(mark);
                OwnHudView.Shadowed(mark);
                mark.style.fontSize = 13;
                mark.style.unityFontStyleAndWeight = FontStyle.Bold;
                mark.style.unityTextAlign = TextAnchor.LowerCenter;
                picture.Add(mark);
                row.Add(picture);
                _plannedPiece[i] = -1;
            }

            var words = new VisualElement();
            words.style.height = WordsHeight + 26f;
            words.style.marginTop = 10;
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
        public PictureElement Goal { get; } = new PictureElement();
        public Label GoalName { get; } = new Label();
        public Label Why { get; } = new Label();
        /// <summary>What to do now: a click on it buys what it names.</summary>
        public Label Step { get; } = new Label();
        /// <summary>How much of the piece is paid: in parts, and with the purse.</summary>
        public VisualElement Progress { get; }
        public VisualElement ProgressParts { get; }
        public VisualElement ProgressGold { get; }
        public Label ProgressText { get; }
        public PictureElement Planned(int place) => _planned[place];
        public Label Mark(int place) => _marks[place];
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
            if (Step.worldBound.Contains(place)) return _next;
            if (Goal.worldBound.Contains(place)) return _goal;
            int node = NodeAt(place);
            if (node >= 0) return _cards[node].Piece;
            for (int i = 0; i < _planned.Length; i++) if (_planned[i].worldBound.Contains(place)) return _plannedPiece[i];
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
                Plan(hud, advice);
            }
            Tell(hud);
        }

        private void Plan(OwnHud hud, OwnAdvice advice)
        {
            RegaliaDefinition? goal = advice.Goal < 0 ? null : advice.Build[advice.Goal];
            _goal = goal == null ? -1 : goal.Index;
            _next = advice.Next;
            Goal.Picture = goal == null ? null : Picture.Of(goal.Id);
            GoalName.text = goal == null ? "" : HudText.Name(goal.Id);
            Why.text = AdviceText.Why(hud, advice.Goal);
            Step.text = AdviceText.Step(hud);
            OwnHudView.Border(Step, _next >= 0 ? OwnHudView.Gold : OwnHudView.Trim);
            Step.style.color = _next >= 0 ? OwnHudView.Gold : Quiet;
            NextPiece next = hud.Next;
            Progress.style.visibility = next.Definition == null ? Visibility.Hidden : Visibility.Visible;
            OwnHudView.Scale(ProgressParts, next.PartsShare);
            OwnHudView.Scale(ProgressGold, next.Share);
            ProgressText.text = next.Definition == null ? "" : next.IsReady ? "You can pay all of it" : string.Format(CultureInfo.InvariantCulture, "{0} of {1}: {2} more", next.InParts + next.InGold, next.Cost, next.Left);
            for (int i = 0; i < _planned.Length; i++)
            {
                RegaliaDefinition? piece = i < advice.Build.Count ? advice.Build[i] : null;
                bool held = piece != null && Holds(hud, piece);
                _plannedPiece[i] = piece == null ? -1 : piece.Index;
                _planned[i].Picture = piece == null ? null : Picture.Of(piece.Id);
                _planned[i].style.opacity = held || i == advice.Goal ? 1f : 0.55f;
                _planned[i].style.backgroundColor = held ? ShopView.Yours : i == advice.Goal ? ShopView.NextUp : OwnHudView.Slot;
                OwnHudView.Border(_planned[i], held ? OwnHudView.Gold : i == advice.Goal ? CandleLight : OwnHudView.Trim);
                _marks[i].text = held ? "yours" : i == advice.Goal ? "next" : "";
            }
        }

        private static bool Holds(OwnHud hud, RegaliaDefinition piece)
        {
            for (int s = 0; s < Inventory.Slots; s++) if (hud.Regalia(s) == piece) return true;
            return false;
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
                card.Left.text = held ? "yours" : done ? "" : node.Left.ToString(CultureInfo.InvariantCulture);
                bool buys = !held && !done && hud.Shop[node.Piece.Index].CanBuy, begins = !held && !done && !buys && hud.Shop[node.Piece.Index].Sells;
                card.Left.style.color = held || buys ? OwnHudView.Gold : begins ? ShopView.Begins : hud.Gold >= node.Left ? OwnHudView.Text : ShopView.TooDear;
                OwnHudView.Border(card.Root, held || buys ? OwnHudView.Gold : begins ? ShopView.Begins : OwnHudView.Trim);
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
                painter.strokeColor = node.Held ? OwnHudView.Gold : OwnHudView.Trim;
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
            _cards.Add(card);
            return card;
        }

        private static void Put(VisualElement parent, Label label, int size, float left, float top, float width, Color colour, bool bold = false)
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
