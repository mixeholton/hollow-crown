using System;
using System.Globalization;
using HollowCrown.Client;
using HollowCrown.Sim.Setup;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static HollowCrown.View.PageParts;

namespace HollowCrown.View
{
    /// <summary>
    /// The panel of a practice match (M10), at the left: what one may ask the match for, and what one's own blows did
    /// (<see cref="PracticeHud"/>). It makes room for the shop, and for what felled the player. Built once in code on the
    /// <see cref="OwnHudView"/>'s screen; <see cref="Apply"/> writes only what changed. Clicks are <see cref="HudInput"/>'s.
    /// </summary>
    public sealed class PracticeView
    {
        public const float Left = 24f, Top = 92f, Width = 292f, Height = 356f;
        private const float Edge = 16f, Whole = Width - 2f * Edge, Half = (Whole - 8f) / 2f, Tall = 38f, Step = 46f;

        private readonly VisualElement _level, _last, _gold, _health, _cooldowns, _levies, _gather;
        private readonly VisualElement[] _all;
        private readonly Label _cooldownWords, _levyWords;
        private bool _ready, _waves;
        private int _version = -1;
        private VisualElement? _over;

        public PracticeView(VisualElement screen, InputActionMap keys)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            if (keys == null) throw new ArgumentNullException(nameof(keys));
            Window = Sized(At(HudOrnaments.Plate(new VisualElement { name = "practice" }, OwnHudView.Trim), Left, Top), Width, Height);
            Window.style.display = DisplayStyle.None;
            screen.Add(Window);
            Window.Add(At(Line("Practice", 20, OwnHudView.Gold, bold: true), Edge, 10));
            float top = 42f;
            _level = Put("Level up", Edge, top, Half, out _);
            _last = Put("Level 18", Edge + Half + 8f, top, Half, out _);
            _gold = Put("+" + PracticeGround.Gold.ToString(CultureInfo.InvariantCulture) + " gold", Edge, top += Step, Half, out _);
            _health = Put("Full health", Edge + Half + 8f, top, Half, out _);
            _cooldowns = Put("", Edge, top += Step, Whole, out _cooldownWords);
            _levies = Put("", Edge, top += Step, Whole, out _levyWords);
            _gather = Put("Bring the dummies to me", Edge, top += Step, Whole, out _);
            _all = new[] { _level, _last, _gold, _health, _cooldowns, _levies, _gather };
            Window.Add(Damage = At(Line("", 19, OwnHudView.Text, bold: true), Edge, top += Step + 4f));
            Window.Add(Rate = At(Line("", 14, Quiet), Edge, top += 26f));
            Window.Add(Note = At(Line("The shop is open everywhere (" + KeyPress.NameOf(keys.FindAction(ControlBindings.Shop, true)) + ")", 14, Quiet), Edge, top + 24f));
        }

        public VisualElement Window { get; }
        /// <summary>What one's blows did, in how long.</summary>
        public Label Damage { get; }
        /// <summary>How much that is a second, and the largest of them.</summary>
        public Label Rate { get; }
        public Label Note { get; }
        public bool Shown { get; private set; }

        /// <summary>The button that asks for this now: one of the two that change over asks for the other thing next time.</summary>
        public VisualElement? ButtonOf(PracticeAsk ask)
        {
            foreach (VisualElement button in _all) if (AskOf(button) == ask) return button;
            return null;
        }

        public bool Covers(Vector2 at) => Shown && Window.worldBound.Contains(at);

        /// <summary>The pointer rests here: what can be pressed there lights up.</summary>
        public void Point(Vector2? at)
        {
            VisualElement? over = at is Vector2 place ? ButtonAt(place) : null;
            if (over == _over) return;
            _over = over;
            Edges();
        }

        /// <summary>What a click at this place of the HUD asks for.</summary>
        public PracticeAsk? AskAt(Vector2 at) => ButtonAt(at) is VisualElement button ? AskOf(button) : (PracticeAsk?)null;

        private VisualElement? ButtonAt(Vector2 at)
        {
            if (!Shown) return null;
            foreach (VisualElement button in _all) if (button.worldBound.Contains(at)) return button;
            return null;
        }

        private PracticeAsk AskOf(VisualElement button) =>
            button == _level ? PracticeAsk.Level
            : button == _last ? PracticeAsk.LastLevel
            : button == _gold ? PracticeAsk.Gold
            : button == _health ? PracticeAsk.Health
            : button == _cooldowns ? (_ready ? PracticeAsk.CooldownsOn : PracticeAsk.CooldownsOff)
            : button == _levies ? (_waves ? PracticeAsk.LeviesOff : PracticeAsk.LeviesOn)
            : PracticeAsk.Gather;

        /// <param name="away">Something else needs its place: the shop, or what felled the player.</param>
        public void Apply(PracticeHud hud, bool away)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            bool shown = hud.IsShown && !away;
            if (shown != Shown)
            {
                Shown = shown;
                Window.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!shown || hud.Version == _version) return;
            _version = hud.Version;
            (_ready, _waves) = (hud.NoCooldowns, hud.HasLevies);
            _cooldownWords.text = _ready ? "No cooldowns: on" : "No cooldowns: off";
            _levyWords.text = _waves ? "Levies: on" : "Levies: off";
            Edges();
            CultureInfo c = CultureInfo.InvariantCulture;
            Damage.text = hud.Damage == 0 ? "Hit a dummy" : hud.Seconds > 0f
                ? string.Format(c, "{0:#,0} damage in {1:0.0} s", hud.Damage, hud.Seconds) : string.Format(c, "{0:#,0} damage", hud.Damage);
            Rate.text = hud.Damage == 0 ? "and read here what it does" : hud.PerSecond > 0f
                ? string.Format(c, "{0:#,0} a second, the largest hit {1:#,0}", hud.PerSecond, hud.Largest) : string.Format(c, "the largest hit {0:#,0}", hud.Largest);
        }

        private void Edges()
        {
            foreach (VisualElement button in _all)
            {
                bool on = button == _cooldowns && _ready || button == _levies && _waves;
                OwnHudView.Border(button, button == _over ? Glow : on ? OwnHudView.Gold : OwnHudView.Trim);
            }
        }

        private VisualElement Put(string text, float left, float top, float width, out Label words)
        {
            VisualElement button = At(Button(width, Tall), left, top);
            button.Add(words = Line(text, 16, OwnHudView.Text));
            Window.Add(button);
            return button;
        }
    }
}
