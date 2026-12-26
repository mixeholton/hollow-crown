using System;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// What the client has to say over the game (M7), drawn from <see cref="ClientNotice"/>: a line, a smaller one
    /// under it and where Escape leads, below the middle, where neither the scoreboard nor the player's panel stands. It is the document's own
    /// child and not the HUD screen's, which is hidden until there is a match to show. A click goes through it. A
    /// frame without a change allocates nothing.
    /// </summary>
    public sealed class NoticeView
    {
        /// <param name="root">The document's root.</param>
        public NoticeView(VisualElement root)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            var line = new VisualElement { name = "notice", pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            line.style.left = line.style.right = 0;
            line.style.top = Length.Percent(56);
            line.style.alignItems = Align.Center;
            root.Add(line);
            Box = HudOrnaments.Plate(new VisualElement { pickingMode = PickingMode.Ignore }, OwnHudView.Gold);
            Box.style.alignItems = Align.Center;
            Box.style.paddingLeft = Box.style.paddingRight = 36;
            Box.style.paddingTop = Box.style.paddingBottom = 14;
            Box.style.display = DisplayStyle.None;
            line.Add(Box);
            Title = Line(38, OwnHudView.Gold);
            Title.style.unityFontStyleAndWeight = FontStyle.Bold;
            Detail = Line(20, OwnHudView.Text);
            Escape = Line(17, PageParts.Quiet);
            Detail.style.display = Escape.style.display = DisplayStyle.None; // as long as they are empty
        }

        public VisualElement Box { get; }
        public Label Title { get; }
        public Label Detail { get; }
        public Label Escape { get; }
        public bool Shown { get; private set; }

        public void Apply(ClientNotice notice)
        {
            if (Shown == notice.IsNone)
            {
                Shown = !notice.IsNone;
                Box.style.display = Shown ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!Shown) return;
            if (Title.text != notice.Title) Title.text = notice.Title;
            Say(Detail, notice.Detail);
            Say(Escape, notice.Escape);
        }

        private static void Say(Label label, string text)
        {
            if (label.text == text) return;
            label.text = text;
            label.style.display = text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private Label Line(float size, Color colour)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.color = colour;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            Box.Add(label);
            return label;
        }
    }
}
