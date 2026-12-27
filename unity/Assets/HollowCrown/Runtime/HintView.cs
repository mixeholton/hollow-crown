using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// What the pointer rests on in the player's panel, in words over it: what an ability does and takes, what a piece of
    /// Regalia gives, what the stats mean, what the Claimant can by nature. The panel itself shows pictures and numbers.
    /// The scoreboard has one of its own, under it.
    /// </summary>
    public sealed class HintView
    {
        public const float Width = 410f;
        private object? _subject;
        private int _version;

        /// <param name="panel">It stands over this one, never beyond its sides, and moves and grows with it.</param>
        /// <param name="under">Under it instead.</param>
        internal HintView(VisualElement panel, bool under = false)
        {
            Root = OwnHudView.Box(new VisualElement { name = "hint", pickingMode = PickingMode.Ignore }, new Color(0.07f, 0.06f, 0.09f, 0.96f), OwnHudView.Trim);
            Root.style.position = Position.Absolute;
            if (under) Root.style.top = Length.Percent(100);
            else Root.style.bottom = Length.Percent(100);
            Root.style.marginTop = Root.style.marginBottom = under ? 8 : 16;
            Root.style.width = Width;
            Root.style.paddingLeft = Root.style.paddingRight = 12;
            Root.style.paddingTop = Root.style.paddingBottom = 8;
            Root.style.display = DisplayStyle.None;
            Title.style.fontSize = 19;
            Title.style.color = OwnHudView.Gold;
            Title.style.unityFontStyleAndWeight = FontStyle.Bold;
            Root.Add(Title);
            Body.style.fontSize = 16;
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

        /// <summary>It says this already: ask first, so that no text is made while the pointer rests.</summary>
        /// <param name="version">Another number when the words about the same thing would be others.</param>
        internal bool Says(object subject, int version) => ReferenceEquals(subject, _subject) && version == _version;

        internal void Say(object subject, int version, string title, string body, VisualElement over)
        {
            _subject = subject;
            _version = version;
            Title.text = title;
            Body.text = body;
            float edge = Root.parent.resolvedStyle.borderLeftWidth, middle = Root.parent.WorldToLocal(over.worldBound.center).x - edge;
            Root.style.left = Mathf.Clamp(middle - Width / 2f, 0f, Mathf.Max(0f, Root.parent.layout.width - 2f * edge - Width));
            Root.style.display = DisplayStyle.Flex;
        }
    }
}
