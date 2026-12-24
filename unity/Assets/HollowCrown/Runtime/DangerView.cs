using System;
using System.Globalization;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// Under the clock, in large letters, what the player must know now: that a Bulwark shoots at it and how much
    /// harder it hits by now, or that it has fallen and how long it takes to come back. Drawn from <see cref="OwnHud"/>. A click goes through it. A frame
    /// without a change allocates nothing.
    /// </summary>
    public sealed class DangerView
    {
        public const string Aimed = "A Bulwark aims at you", Fallen = "You have fallen";
        public static readonly Color Warning = new Color(1f, 0.71f, 0.33f); // candlelight: blue and red mean a side

        private int _seconds = -1, _heat;

        /// <param name="screen">The HUD's screen, hidden while there is no match.</param>
        public DangerView(VisualElement screen)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            var line = new VisualElement { name = "danger", pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute;
            line.style.left = line.style.right = 0;
            line.style.top = Length.Percent(9);
            line.style.alignItems = Align.Center;
            screen.Add(line);
            Box = HudOrnaments.Plate(new VisualElement { pickingMode = PickingMode.Ignore }, Warning);
            Box.style.alignItems = Align.Center;
            Box.style.paddingLeft = Box.style.paddingRight = 32;
            Box.style.paddingTop = Box.style.paddingBottom = 10;
            Box.style.display = DisplayStyle.None;
            line.Add(Box);
            Title = Line(28);
            Title.style.color = Warning;
            Title.style.unityFontStyleAndWeight = FontStyle.Bold;
            Detail = Line(22);
            Detail.style.display = DisplayStyle.None;
        }

        public VisualElement Box { get; }
        public Label Title { get; }
        public Label Detail { get; }

        public void Apply(OwnHud hud)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            bool dead = hud.IsShown && hud.IsDead;
            string title = dead ? Fallen : hud.IsShown && !hud.AimedAtBy.IsNone ? Aimed : "";
            if (!ReferenceEquals(Title.text, title) && Title.text != title)
            {
                Title.text = title;
                Box.style.display = title.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
            int seconds = dead ? Mathf.CeilToInt(hud.RespawnSeconds) : -1, heat = dead || title.Length == 0 ? 10 : Mathf.FloorToInt(hud.BulwarkHeat * 10f + 0.01f);
            if (seconds == _seconds && heat == _heat) return;
            _seconds = seconds;
            _heat = heat;
            Detail.text = dead ? string.Format(CultureInfo.InvariantCulture, "back in {0}", seconds) : heat > 10 ? string.Format(CultureInfo.InvariantCulture, "its blows: {0:0.0} times as hard", heat / 10f) : "";
            Detail.style.display = dead || heat > 10 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private Label Line(float size)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            Box.Add(label);
            return label;
        }
    }
}
