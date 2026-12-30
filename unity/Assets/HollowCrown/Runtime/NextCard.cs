using System.Globalization;
using HollowCrown.Client;
using HollowCrown.Sim.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// The one thing to buy next, on the only bright ground of the shop: its picture, its name, why it is the best against
    /// these enemies, a button that buys it or the part to begin with, and how much of it is paid.
    /// </summary>
    public sealed class NextCard
    {
        public const float Height = 134f;
        private const float PictureSize = 80f;

        private RegaliaDefinition? _goal;
        private int _next = -1;

        internal NextCard(float width)
        {
            OwnHudView.Box(Root, ShopView.Bright, ShopView.BrightEdge);
            Root.style.width = width;
            Root.style.height = Height;
            Icon.style.position = Position.Absolute;
            Icon.style.left = Icon.style.top = 8;
            Icon.style.width = Icon.style.height = PictureSize;
            OwnHudView.Box(Icon, OwnHudView.Slot, ShopView.Ink);
            Root.Add(Icon);
            const float left = PictureSize + 20f;
            Heading.text = "BUY NEXT";
            AdviceView.Put(Root, Heading, 12, left, 6f, 200f, ShopView.Ink, bold: true);
            AdviceView.Put(Root, Name, 22, left, 19f, width - left - 10f, ShopView.Ink, bold: true);
            AdviceView.Put(Root, Why, 14, left, 48f, width - left - 10f, ShopView.Ink);
            float half = (width - 26f) / 2f;
            AdviceView.Put(Root, Step, 15, 8f, 98f, half, ShopView.Bright, bold: true);
            OwnHudView.Box(Step, ShopView.Ink, ShopView.Ink);
            Step.style.height = 26;
            Step.style.unityTextAlign = TextAnchor.MiddleCenter;
            Step.style.whiteSpace = WhiteSpace.NoWrap;
            Progress = OwnHudView.Box(new VisualElement(), OwnHudView.Slot, ShopView.Ink);
            Progress.style.position = Position.Absolute;
            Progress.style.left = 16f + half;
            Progress.style.top = 98;
            Progress.style.width = half;
            Progress.style.height = 26;
            ProgressGold = OwnHudView.Fill(Progress, new Color(0.62f, 0.44f, 0.18f));
            ProgressParts = OwnHudView.Fill(Progress, new Color(0.36f, 0.27f, 0.11f));
            ProgressText = OwnHudView.Over(Progress);
            ProgressText.style.fontSize = 13;
            Root.Add(Progress);
        }

        public VisualElement Root { get; } = new VisualElement();
        public PictureElement Icon { get; } = new PictureElement();
        public Label Heading { get; } = new Label();
        public Label Name { get; } = new Label();
        public Label Why { get; } = new Label();
        /// <summary>What to do now: a click on it buys what it names.</summary>
        public Label Step { get; } = new Label();
        /// <summary>How much of the piece is paid: in parts, and with the purse.</summary>
        public VisualElement Progress { get; }
        public VisualElement ProgressParts { get; }
        public VisualElement ProgressGold { get; }
        public Label ProgressText { get; }

        /// <summary>The piece a click at this place buys, or −1.</summary>
        internal int PieceAt(Vector2 place) => Step.worldBound.Contains(place) ? _next : _goal != null && Root.worldBound.Contains(place) ? _goal.Index : -1;

        internal void Write(OwnHud hud)
        {
            OwnAdvice advice = hud.Advice;
            _goal = advice.Goal < 0 ? null : advice.Build[advice.Goal];
            _next = advice.Next;
            Icon.Picture = _goal == null ? null : Picture.Of(_goal.Id);
            Name.text = _goal == null ? "" : HudText.Name(_goal.Id);
            Why.text = AdviceText.Why(hud, advice.Goal);
            Step.text = AdviceText.Step(hud);
            Step.style.opacity = _next >= 0 ? 1f : 0.72f;
            NextPiece next = hud.Next;
            Progress.style.visibility = next.Definition == null ? Visibility.Hidden : Visibility.Visible;
            OwnHudView.Scale(ProgressParts, next.PartsShare);
            OwnHudView.Scale(ProgressGold, next.Share);
            ProgressText.text = next.Definition == null ? "" : next.IsReady ? "You can pay all of it" : string.Format(CultureInfo.InvariantCulture, "{0} of {1}: {2} more", next.InParts + next.InGold, next.Cost, next.Left);
        }
    }

    /// <summary>Another way to go on: which, the piece it goes by, and what speaks for it in this match.</summary>
    public sealed class ChoiceCard
    {
        public const float Height = 94f;
        private const float PictureSize = 40f;

        internal int Piece = -1;

        internal ChoiceCard(float width)
        {
            OwnHudView.Box(Root, OwnHudView.Slot, OwnHudView.Trim);
            Root.style.width = width;
            Root.style.height = Height;
            Icon.style.position = Position.Absolute;
            Icon.style.left = Icon.style.top = 4;
            Icon.style.width = Icon.style.height = PictureSize;
            Root.Add(Icon);
            const float left = PictureSize + 12f;
            AdviceView.Put(Root, Way, 13, left, 5f, width - left - 6f, ShopView.Begins, bold: true);
            AdviceView.Put(Root, Name, 14, left, 23f, width - left - 6f, OwnHudView.Text, bold: true);
            AdviceView.Put(Root, Why, 12, 8f, 46f, width - 14f, OwnHudView.Text);
        }

        public VisualElement Root { get; } = new VisualElement();
        public PictureElement Icon { get; } = new PictureElement();
        public Label Way { get; } = new Label();
        public Label Name { get; } = new Label();
        public Label Why { get; } = new Label();

        internal void Write(OwnHud hud, AdviceChoice? choice)
        {
            Root.style.visibility = choice == null ? Visibility.Hidden : Visibility.Visible; // its place is kept
            Piece = choice?.Piece.Index ?? -1;
            if (!(choice is AdviceChoice said)) return;
            Icon.Picture = Picture.Of(said.Piece.Id);
            Way.text = AdviceText.Way(hud, said.Way);
            Name.text = HudText.Name(said.Piece.Id);
            Why.text = AdviceText.Why(hud, said);
        }
    }
}
