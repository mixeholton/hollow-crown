using System;
using System.Globalization;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static HollowCrown.View.PageParts;

namespace HollowCrown.View
{
    /// <summary>
    /// The tutorial's panel (M10), at the top right: which lesson it is, what to do with the player's own keys, and how far
    /// one has come (<see cref="Lessons"/>). It stands where the shop and its advice leave room, so that it can be read while
    /// one buys; the kill feed, whose place that is, waits until it is gone. Built once in code on the
    /// <see cref="OwnHudView"/>'s screen; <see cref="Apply"/> writes only what changed. Clicks are <see cref="HudInput"/>'s.
    /// </summary>
    public sealed class LessonsView
    {
        public const float Right = 24f, Top = 20f, Width = 540f, Height = 148f;
        private const float Edge = 16f, ButtonWidth = 76f;

        private readonly InputActionMap _keys;
        private readonly VisualElement? _instead;
        private readonly Label _skipWords;
        private Lessons? _lessons, _closed;
        private int _version = -1;
        private bool _over;

        /// <param name="instead">What stands in its place while there are no lessons.</param>
        public LessonsView(VisualElement screen, InputActionMap keys, VisualElement? instead = null)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            _keys = keys ?? throw new ArgumentNullException(nameof(keys));
            _instead = instead;
            Window = Sized(HudOrnaments.Plate(new VisualElement { name = "lessons" }, OwnHudView.Gold), Width, Height);
            Window.style.position = Position.Absolute;
            Window.style.right = Right;
            Window.style.top = Top;
            Window.style.display = DisplayStyle.None;
            screen.Add(Window);
            Window.Add(Count = At(Line("", 16, Quiet), Edge, 15));
            Window.Add(Title = At(Line("", 22, OwnHudView.Gold, bold: true), Edge + 62f, 10));
            Window.Add(Progress = At(Line("", 18, OwnHudView.Text, bold: true), Width - Edge - ButtonWidth - 84f, 13));
            Progress.style.width = 72f;
            Progress.style.unityTextAlign = TextAnchor.UpperRight;
            Window.Add(Skip = At(Button(ButtonWidth, 28f), Width - Edge - ButtonWidth, 10));
            Skip.Add(_skipWords = Line("", 15, OwnHudView.Text));
            Window.Add(Text = At(Words("", 17, OwnHudView.Text), Edge, 46));
            Text.style.width = Width - 2f * Edge;
        }

        public VisualElement Window { get; }
        public Label Count { get; }
        public Label Title { get; }
        public Label Text { get; }
        /// <summary>How many of those it takes, where it takes more than one; "Done" for a moment after the last.</summary>
        public Label Progress { get; }
        /// <summary>On to the next lesson; after the last, it closes the panel.</summary>
        public VisualElement Skip { get; }
        public bool Shown { get; private set; }

        public bool Covers(Vector2 at) => Shown && Window.worldBound.Contains(at);

        /// <summary>The pointer rests here: the button lights up under it.</summary>
        public void Point(Vector2? at)
        {
            bool over = at is Vector2 place && OnSkip(place);
            if (over == _over) return;
            _over = over;
            OwnHudView.Border(Skip, over ? Glow : OwnHudView.Trim);
        }

        /// <summary>A click at this place of the HUD: true if it was for the button.</summary>
        public bool Click(Vector2 at)
        {
            if (!OnSkip(at)) return false;
            if (_lessons!.Now == Lesson.Over) _closed = _lessons;
            else _lessons.Skip();
            return true;
        }

        private bool OnSkip(Vector2 at) => Shown && Skip.worldBound.Contains(at);

        /// <param name="lessons">Null in a match that is no tutorial.</param>
        public void Apply(Lessons? lessons)
        {
            bool shown = lessons != null && lessons != _closed;
            if (shown != Shown)
            {
                Shown = shown;
                Window.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (_instead != null) _instead.style.display = shown ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (!shown || lessons == _lessons && lessons!.Version == _version) return;
            (_lessons, _version) = (lessons, lessons!.Version);
            bool over = lessons.Now == Lesson.Over;
            CultureInfo c = CultureInfo.InvariantCulture;
            Count.text = over ? "Over" : string.Format(c, "{0} of {1}", lessons.Number, Lessons.Count);
            Title.text = lessons.Title;
            Text.text = Lessons.Say(lessons.Text, action => KeyPress.NameOf(_keys.FindAction(action, true)));
            Progress.text = lessons.IsDone ? "Done" : lessons.Goal > 1 ? string.Format(c, lessons.Now == Lesson.Walk ? "{0} / {1} m" : "{0} / {1}", lessons.Progress, lessons.Goal) : "";
            Progress.style.color = lessons.IsDone ? Glow : OwnHudView.Text;
            _skipWords.text = over ? "Close" : "Skip";
        }
    }
}
