using System;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static HollowCrown.View.PageParts;

namespace HollowCrown.View
{
    /// <summary>
    /// The buttons under a match that is looked at again (<see cref="FilmDeck"/>), over the match's own panel, where they
    /// hide neither what is announced nor the scoreboard: whose shoulder one looks over, how fast it goes, and a line to click for any moment. The same
    /// goes by keys: Enter stops it and lets it go on, the arrows go ten seconds and change the pace, the numbers choose
    /// whom to look at.
    /// </summary>
    public sealed class FilmView
    {
        public const float Width = 860f, Height = 92f, Top = 790f, Gap = 14f;
        private const float NoteOver = 36f;
        private const float LineLeft = 20f, LineWidth = Width - 2f * LineLeft;
        private static readonly (FilmKey Key, string Word, float Left, float Wide)[] Buttons =
        {
            (FilmKey.Before, "<", 20f, 34f), (FilmKey.Next, ">", 262f, 34f), (FilmKey.Back, "-10 s", 314f, 62f), (FilmKey.Pause, "Stop", 382f, 80f),
            (FilmKey.Forward, "+10 s", 468f, 62f), (FilmKey.Slower, "-", 548f, 34f), (FilmKey.Faster, "+", 660f, 34f),
        };
        private static readonly (Key Key, FilmKey Does)[] Keys =
        {
            (Key.Enter, FilmKey.Pause), (Key.NumpadEnter, FilmKey.Pause), (Key.LeftArrow, FilmKey.Back), (Key.RightArrow, FilmKey.Forward),
            (Key.DownArrow, FilmKey.Slower), (Key.UpArrow, FilmKey.Faster),
        };

        private readonly FilmDeck _deck;
        private readonly VisualElement[] _buttons = new VisualElement[Buttons.Length];
        private readonly VisualElement _ready, _done;
        private readonly Label _stop;
        private float _top = Top;
        private int _over = -1, _drawnOver = -2;
        private bool _overSettings, _drawnSettings;

        /// <param name="root">The root of a document of its own, over the match's.</param>
        public FilmView(VisualElement root, FilmDeck deck)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            _deck = deck ?? throw new ArgumentNullException(nameof(deck));
            Screen = new VisualElement { name = "film", pickingMode = PickingMode.Ignore };
            Screen.style.position = Position.Absolute;
            Screen.style.left = Screen.style.right = Screen.style.top = Screen.style.bottom = 0;
            root.Add(Screen);
            Bar = Sized(At(OwnHudView.Box(new VisualElement(), OwnHudView.Slot, OwnHudView.Trim), 530f, Top), Width, Height);
            Screen.Add(Bar);
            for (int i = 0; i < Buttons.Length; i++)
            {
                Bar.Add(_buttons[i] = At(PageParts.Button(Buttons[i].Wide, 32), Buttons[i].Left, 10));
                _buttons[i].Add(Line(Buttons[i].Word, 16, OwnHudView.Text));
            }
            _stop = _buttons[3].Q<Label>();
            Bar.Add(Settings = At(PageParts.Button(100f, 32), 740f, 10));
            Settings.Add(Line("Settings", 16, OwnHudView.Text));
            Bar.Add(Who = Middle(Line("", 17, OwnHudView.Gold, bold: true), 56f, 204f, 15f));
            Bar.Add(Rate = Middle(Line("", 16, OwnHudView.Text), 584f, 74f, 16f));
            Track = Sized(At(new VisualElement(), LineLeft, 54f), LineWidth, 12f);
            Track.style.backgroundColor = Back;
            Bar.Add(Track);
            Track.Add(_ready = Part(new Color(0.36f, 0.33f, 0.38f)));
            Track.Add(_done = Part(Glow));
            Bar.Add(Time = At(Line("", 15, OwnHudView.Text), LineLeft, 68f));
            Bar.Add(Hint = At(Line("Arrows, Enter, 1 to 0: whom to follow. Escape: back", 14, Quiet), 472f, 69f));
            Screen.Add(Note = Middle(Line("", 20, Glow), 410f, 1100f, Top - NoteOver));
        }

        public VisualElement Screen { get; }
        public VisualElement Bar { get; }
        /// <summary>From the match's begin to its end.</summary>
        public VisualElement Track { get; }
        public Label Who { get; }
        public Label Rate { get; }
        public Label Time { get; }
        public Label Hint { get; }
        public Label Note { get; }
        public VisualElement Settings { get; }
        /// <summary>The last click was for the settings.</summary>
        public bool AsksSettings { get; private set; }
        public VisualElement Button(FilmKey key) => _buttons[Array.FindIndex(Buttons, b => b.Key == key)];

        /// <summary>Before the match's own input: whether the pointer is on the bar, and what is pressed there or by a key.</summary>
        public bool Frame(ControlsDriver driver, Keyboard? keyboard, float screenWidth, float screenHeight)
        {
            if (driver == null) throw new ArgumentNullException(nameof(driver));
            if (keyboard != null) Hear(keyboard);
            Vector2? at = Place(Screen, driver.Pointer, screenWidth, screenHeight);
            _over = at is Vector2 place ? Array.FindIndex(_buttons, b => b.worldBound.Contains(place)) : -1;
            _overSettings = at is Vector2 there && Settings.worldBound.Contains(there);
            AsksSettings = false;
            if (at == null || !Bar.worldBound.Contains(at.Value)) return false;
            if (driver.ConfirmPressed) Click(at.Value);
            return true;
        }

        private void Hear(Keyboard keyboard)
        {
            foreach ((Key key, FilmKey does) in Keys) if (keyboard[key].wasPressedThisFrame) _deck.Press(does);
            int seats = 2 * _deck.Film.TeamSize;
            for (int i = 0; i < seats; i++) if (keyboard[Key.Digit1 + i].wasPressedThisFrame) _deck.Sit(i); // Digit0 comes after Digit9
        }

        public void Click(Vector2 at)
        {
            int button = Array.FindIndex(_buttons, b => b.worldBound.Contains(at));
            if (button >= 0) _deck.Press(Buttons[button].Key);
            else if (Settings.worldBound.Contains(at)) AsksSettings = true;
            else if (at.y >= Track.worldBound.yMin - 6f && at.y <= Track.worldBound.yMax + 4f) _deck.Go((at.x - Track.worldBound.xMin) / Track.worldBound.width);
        }

        /// <summary>Its usual place, or higher where the player's panel, whose top is there, is larger.</summary>
        public void StandOver(float panel)
        {
            float top = Mathf.Min(Top, panel - Gap - Height);
            if (Mathf.Approximately(top, _top)) return;
            Bar.style.top = _top = top;
            Note.style.top = top - NoteOver;
        }

        public void Apply()
        {
            Set(Who, _deck.Who);
            Set(Rate, _deck.Rate);
            Set(Time, _deck.Time);
            Set(Note, _deck.Note);
            Set(_stop, _deck.Film.IsPaused ? "Go on" : "Stop");
            _done.style.width = LineWidth * _deck.Share;
            _ready.style.width = LineWidth * _deck.Ready;
            if (_over == _drawnOver && _overSettings == _drawnSettings) return;
            (_drawnOver, _drawnSettings) = (_over, _overSettings);
            OwnHudView.Border(Settings, _overSettings ? Glow : OwnHudView.Trim);
            for (int i = 0; i < _buttons.Length; i++) OwnHudView.Border(_buttons[i], i == _over ? Glow : OwnHudView.Trim);
        }

        private static void Set(Label label, string text)
        {
            if (!ReferenceEquals(label.text, text) && label.text != text) label.text = text;
        }

        private static VisualElement Part(Color colour)
        {
            VisualElement part = Sized(At(new VisualElement { pickingMode = PickingMode.Ignore }, 0, 0), 0, 12);
            part.style.backgroundColor = colour;
            return part;
        }

        private static Label Middle(Label label, float left, float width, float top)
        {
            At(label, left, top).style.width = width;
            label.style.unityTextAlign = TextAnchor.UpperCenter;
            return label;
        }
    }
}
