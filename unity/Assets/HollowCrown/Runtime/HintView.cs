using HollowCrown.Client;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// What the pointer rests on in the player's panel, in words over it: an ability's name, rank, cost and cooldown, or
    /// what a piece of Regalia gives. The panel itself shows pictures only.
    /// </summary>
    public sealed class HintView
    {
        public const float Width = 230f;
        private object? _subject;
        private int _rank = -1;

        /// <param name="panel">It stands over this one, and moves with it.</param>
        internal HintView(VisualElement panel)
        {
            Root = OwnHudView.Box(new VisualElement { name = "hint", pickingMode = PickingMode.Ignore }, new Color(0.07f, 0.06f, 0.09f, 0.96f), OwnHudView.Trim);
            Root.style.position = Position.Absolute;
            Root.style.bottom = Length.Percent(100);
            Root.style.marginBottom = 16;
            Root.style.width = Width;
            Root.style.paddingLeft = Root.style.paddingRight = 8;
            Root.style.paddingTop = Root.style.paddingBottom = 6;
            Root.style.display = DisplayStyle.None;
            Title.style.fontSize = 17;
            Title.style.color = OwnHudView.Gold;
            Title.style.unityFontStyleAndWeight = FontStyle.Bold;
            Root.Add(Title);
            Body.style.fontSize = 14;
            Body.style.whiteSpace = WhiteSpace.Normal;
            Root.Add(Body);
            panel.Add(Root);
        }

        public VisualElement Root { get; }
        public Label Title { get; } = new Label();
        public Label Body { get; } = new Label();
        public bool Shown => _subject != null;

        internal void Hide()
        {
            if (_subject == null) return;
            _subject = null;
            Root.style.display = DisplayStyle.None;
        }

        internal void Show(AbilityDefinition ability, int rank, VisualElement over)
        {
            if (ReferenceEquals(ability, _subject) && rank == _rank) return;
            _rank = rank;
            Write(ability, HudText.Name(ability.Id), HudText.Casting(ability, rank), over);
        }

        internal void Show(RegaliaDefinition piece, VisualElement over)
        {
            if (!ReferenceEquals(piece, _subject)) Write(piece, HudText.Name(piece.Id), HudText.Stats(piece), over);
        }

        private void Write(object subject, string title, string body, VisualElement over)
        {
            _subject = subject;
            Title.text = title;
            Body.text = body;
            Root.style.left = over.worldBound.center.x - Root.parent.worldBound.x - Root.parent.resolvedStyle.borderLeftWidth - Width / 2f;
            Root.style.display = DisplayStyle.Flex;
        }
    }
}
