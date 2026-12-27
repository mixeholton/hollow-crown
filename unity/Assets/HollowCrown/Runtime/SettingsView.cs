using System;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;
using static HollowCrown.View.PageParts;

namespace HollowCrown.View
{
    /// <summary>Where a click on the page leads.</summary>
    public enum SettingsWay { Stay, Back, Leave }

    /// <summary>
    /// The settings, drawn from <see cref="SettingsPage"/>: on one side a line for each with its choice between two arrows and,
    /// at the foot, what the one under the pointer does; on the other every key, and beside an ability's how it is cast.
    /// </summary>
    public sealed class SettingsView
    {
        private const float Left = 250f, Right = 1010f, Top = 236f, Step = 54f, RowWidth = 660f, RowHeight = 46f;
        /// <summary>How many keys there is room for on the right.</summary>
        private const int KeyRows = 12;

        private static readonly (string Head, Setting[] Settings)[] LeftSide =
        {
            ("Sound", new[] { Setting.Loudness, Setting.Sounds, Setting.Music }), ("Picture", new[] { Setting.Colours, Setting.Frames, Setting.Sharpness, Setting.Window, Setting.HudSize }),
        }, RightSide =
        {
            ("Camera", new[] { Setting.CameraLocked, Setting.EdgePan, Setting.PanSpeed, Setting.Shake }), ("Orders", new[] { Setting.QuickAttackMove }),
        };

        private readonly SettingsPage _page;
        private readonly VisualElement _choices, _keys;
        private readonly VisualElement[] _rows = new VisualElement[GameSettings.Count], _less = new VisualElement[GameSettings.Count], _more = new VisualElement[GameSettings.Count];
        private readonly Label[] _values = new Label[GameSettings.Count];
        private readonly VisualElement[] _keyBoxes = new VisualElement[KeyTable.All.Count], _castBoxes = new VisualElement[KeyTable.Abilities], _colours = new VisualElement[4];
        private readonly Label[] _keyWords = new Label[KeyTable.All.Count], _castWords = new Label[KeyTable.Abilities];
        private int _version = -1, _told = -1, _drawnTold = -1;
        private VisualElement? _over, _drawnOver;

        /// <param name="root">The document's root; the page lies over what is there already.</param>
        /// <param name="leave">What the button out of the match says; null for none.</param>
        public SettingsView(VisualElement root, SettingsPage page, string? leave = null)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            _page = page ?? throw new ArgumentNullException(nameof(page));
            Screen = Page(root, "settings");
            Screen.Add(At(Line("Settings", 56, OwnHudView.Gold, bold: true), Left, 56));
            Screen.Add(Choices = Titled(Left, 150, 240, "The game"));
            Screen.Add(Keys = Titled(Left + 256, 150, 240, "Keys"));
            Screen.Add(_choices = Side());
            Column(LeftSide, Left);
            Column(RightSide, Right);
            Samples();
            Screen.Add(_keys = Side());
            for (int i = 0; i < _keyBoxes.Length; i++) KeyRow(i);
            Screen.Add(Message = At(Words("", 21, Glow), Left, 892));
            Message.style.width = Right + RowWidth - Left;
            Screen.Add(Back = Titled(Left, 972, 240, "Back"));
            Screen.Add(Reset = Titled(Left + 256, 972, 240, "Back to defaults"));
            Screen.Add(Leave = Titled(Right + RowWidth - 300, 972, 300, leave ?? ""));
            Leave.style.display = leave == null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        public VisualElement Screen { get; }
        public VisualElement Choices { get; }
        public VisualElement Keys { get; }
        /// <summary>What was just done, or what the setting under the pointer does.</summary>
        public Label Message { get; }
        public VisualElement Back { get; }
        public VisualElement Reset { get; }
        public VisualElement Leave { get; }
        public VisualElement Row(Setting setting) => _rows[(int)setting];
        public VisualElement Less(Setting setting) => _less[(int)setting];
        public VisualElement More(Setting setting) => _more[(int)setting];
        public Label Value(Setting setting) => _values[(int)setting];
        public VisualElement KeyBox(int entry) => _keyBoxes[entry];
        public Label KeyWords(int entry) => _keyWords[entry];
        public VisualElement CastBox(int slot) => _castBoxes[slot];
        public Label CastWords(int slot) => _castWords[slot];

        // ---------------- Put together ----------------

        private static VisualElement Side()
        {
            var side = new VisualElement();
            side.style.position = Position.Absolute;
            side.style.left = side.style.right = side.style.top = side.style.bottom = 0;
            return side;
        }

        private static VisualElement Titled(float left, float top, float width, string words)
        {
            VisualElement box = At(PageParts.Button(width, 54), left, top);
            box.Add(Line(words, 21, OwnHudView.Text));
            return box;
        }

        private void Column((string Head, Setting[] Settings)[] groups, float left)
        {
            float top = Top;
            foreach ((string head, Setting[] settings) in groups)
            {
                _choices.Add(At(Line(head, 24, OwnHudView.Gold, bold: true), left, top + 8));
                top += Step;
                foreach (Setting setting in settings)
                {
                    ChoiceRow(setting, left, top);
                    top += Step;
                }
            }
        }

        private void ChoiceRow(Setting setting, float left, float top)
        {
            int i = (int)setting;
            VisualElement row = _rows[i] = Sized(At(new VisualElement(), left, top), RowWidth, RowHeight);
            row.Add(At(Line(GameSettings.WordsOf(setting), 21, OwnHudView.Text), 0, 12));
            row.Add(_less[i] = At(PageParts.Button(46, RowHeight), 310, 0));
            _less[i].Add(Line("<", 22, OwnHudView.Gold, bold: true));
            row.Add(_values[i] = At(Line("", 21, OwnHudView.Gold), 360, 12));
            _values[i].style.width = 250;
            _values[i].style.unityTextAlign = TextAnchor.UpperCenter;
            row.Add(_more[i] = At(PageParts.Button(46, RowHeight), 614, 0));
            _more[i].Add(Line(">", 22, OwnHudView.Gold, bold: true));
            _choices.Add(row);
        }

        /// <summary>The four colours chosen, as they are over the units.</summary>
        private void Samples()
        {
            string[] whose = { "You", "Your side", "The other", "Monsters" };
            for (int i = 0; i < _colours.Length; i++)
            {
                float left = Left + i * 165f;
                _choices.Add(_colours[i] = Sized(At(new VisualElement(), left, 800), 150, 18));
                _choices.Add(At(Line(whose[i], 16, Quiet), left, 824));
            }
        }

        private void KeyRow(int entry)
        {
            bool ability = entry < KeyTable.Abilities;
            int row = ability ? entry : entry - KeyTable.Abilities;
            bool full = !ability && row >= KeyRows; // the right side is: on under the abilities
            float left = ability || full ? Left : Right, top = Top + (full ? KeyTable.Abilities + row - KeyRows : row) * Step;
            _keys.Add(At(Line(KeyTable.All[entry].Words, 21, OwnHudView.Text), left, top + 12));
            _keys.Add(_keyBoxes[entry] = At(PageParts.Button(170, RowHeight), left + 290, top));
            _keyBoxes[entry].Add(_keyWords[entry] = Line("", 21, OwnHudView.Gold, bold: true));
            if (!ability) return;
            _keys.Add(_castBoxes[entry] = At(PageParts.Button(190, RowHeight), left + 470, top));
            _castBoxes[entry].Add(_castWords[entry] = Line("", 18, OwnHudView.Text));
        }

        // ---------------- Pointed at and clicked ----------------

        /// <summary>The pointer rests here: what can be pressed there lights up, and a setting says what it does.</summary>
        public void Point(Vector2? at)
        {
            _over = at is Vector2 place ? At(place) : null;
            _told = -1;
            for (int i = 0; at is Vector2 here && !_page.OnKeys && i < _rows.Length; i++) if (_rows[i].worldBound.Contains(here)) _told = i;
        }

        public SettingsWay Click(Vector2 at)
        {
            VisualElement? on = At(at);
            if (_page.Asking >= 0) _page.Forget(); // a click elsewhere is no key
            if (on == null) return SettingsWay.Stay;
            if (on == Back) return SettingsWay.Back;
            if (on == Leave) return SettingsWay.Leave;
            if (on == Choices) _page.Turn(keys: false);
            else if (on == Keys) _page.Turn(keys: true);
            else if (on == Reset) _page.Reset();
            else if (_page.OnKeys)
            {
                int key = Array.IndexOf(_keyBoxes, on), cast = Array.IndexOf(_castBoxes, on);
                if (key >= 0) _page.Ask(key);
                else if (cast >= 0) _page.TurnCast(cast);
            }
            else
            {
                int less = Array.IndexOf(_less, on), more = Array.IndexOf(_more, on);
                if (less >= 0) _page.Step((Setting)less, -1);
                else if (more >= 0) _page.Step((Setting)more, 1);
            }
            return SettingsWay.Stay;
        }

        private VisualElement? At(Vector2 place)
        {
            VisualElement? Among(VisualElement[] boxes)
            {
                foreach (VisualElement box in boxes) if (box.worldBound.Contains(place)) return box;
                return null;
            }
            foreach (VisualElement box in new[] { Choices, Keys, Back, Reset }) if (box.worldBound.Contains(place)) return box;
            if (Leave.style.display == DisplayStyle.Flex && Leave.worldBound.Contains(place)) return Leave;
            return _page.OnKeys ? Among(_keyBoxes) ?? Among(_castBoxes) : Among(_less) ?? Among(_more);
        }

        // ---------------- Drawn ----------------

        /// <summary>Draws the page as it stands; nothing when nothing has changed.</summary>
        public void Apply()
        {
            if (_version == _page.Version && _drawnOver == _over && _drawnTold == _told) return;
            (_version, _drawnOver, _drawnTold) = (_page.Version, _over, _told);
            _choices.style.display = _page.OnKeys ? DisplayStyle.None : DisplayStyle.Flex;
            _keys.style.display = _page.OnKeys ? DisplayStyle.Flex : DisplayStyle.None;
            Edge(Choices, !_page.OnKeys);
            Edge(Keys, _page.OnKeys);
            Edge(Back, false);
            Edge(Reset, false);
            Edge(Leave, false);
            if (_page.OnKeys) DrawKeys();
            else DrawChoices();
            Message.text = _page.Message.Length > 0 || _told < 0 ? _page.Message : GameSettings.Explain((Setting)_told);
        }

        private void DrawChoices()
        {
            for (int i = 0; i < _rows.Length; i++)
            {
                _values[i].text = _page.Settings.ChoiceOf((Setting)i);
                Arrow(_less[i], _page.MayStep((Setting)i, -1));
                Arrow(_more[i], _page.MayStep((Setting)i, 1));
            }
            for (int i = 0; i < _colours.Length; i++) _colours[i].style.backgroundColor = (Color)SideColours.Bar((BarSide)i, _page.Settings.ClearColours);
        }

        private void DrawKeys()
        {
            for (int i = 0; i < _keyBoxes.Length; i++)
            {
                _keyWords[i].text = _page.Asking == i ? "..." : _page.KeyName(i);
                Edge(_keyBoxes[i], _page.Asking == i);
            }
            for (int i = 0; i < _castBoxes.Length; i++)
            {
                _castWords[i].text = _page.Settings.CastWords(i);
                Edge(_castBoxes[i], false);
            }
        }

        private void Arrow(VisualElement box, bool may)
        {
            OwnHudView.Border(box, may && box == _over ? Glow : OwnHudView.Trim);
            box.style.opacity = may ? 1f : 0.3f;
        }

        private void Edge(VisualElement box, bool chosen) => OwnHudView.Border(box, chosen ? OwnHudView.Gold : box == _over ? Glow : OwnHudView.Trim);

        private static T At<T>(T element, float left, float top) where T : VisualElement => PageParts.At(element, left, top);
    }
}
