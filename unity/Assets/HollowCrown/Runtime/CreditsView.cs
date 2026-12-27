using System;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;
using static HollowCrown.View.PageParts;

namespace HollowCrown.View
{
    /// <summary>What others made and the licence of each, drawn from <see cref="CreditsPage"/>: a click on a name shows its licence, the wheel or a button turns it over.</summary>
    public sealed class CreditsView
    {
        private const float Left = 130f, Top = 210f, RowWidth = 500f, RowHeight = 43f, RowStep = 49f, Right = 690f, Foot = 975f;

        private readonly CreditsPage _page;
        private readonly VisualElement[] _rows = new VisualElement[CreditsPage.Rows], _pressed;
        private readonly Label[] _names = new Label[CreditsPage.Rows];
        private readonly Label _onWords, _beforeWords;
        private int _version = -1;
        private VisualElement? _over, _drawnOver;

        /// <param name="root">The document's root; the page lies over what is there already.</param>
        public CreditsView(VisualElement root, CreditsPage page)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            _page = page ?? throw new ArgumentNullException(nameof(page));
            Screen = Page(root, "credits");
            Screen.Add(At(Line("Credits", 60, OwnHudView.Gold, bold: true), Left, 52));
            Screen.Add(At(Line("The figures, the palace, the music and the sounds were made for this game. These parts of it are the work of others.", 21, OwnHudView.Text), Left, 136));
            for (int i = 0; i < _rows.Length; i++)
            {
                Screen.Add(_rows[i] = At(PageParts.Button(RowWidth, RowHeight), Left, Top + i * RowStep));
                _rows[i].Add(_names[i] = Line(i < _page.Count ? _page[i].Name : "", 21, OwnHudView.Text));
                if (i >= _page.Count) _rows[i].style.display = DisplayStyle.None;
            }
            Screen.Add(Name = At(Line("", 32, OwnHudView.Gold, bold: true), Right, Top - 4));
            Screen.Add(Does = At(Line("", 21, OwnHudView.Text), Right, Top + 40));
            Screen.Add(Text = At(Line("", 17, Quiet), Right, Top + 84));
            Text.enableRichText = false; // it has addresses in angle brackets
            Text.style.whiteSpace = WhiteSpace.Pre; // and lists set in
            Screen.Add(Message = At(Line(_page.Message, 24, Glow), Left, Top));
            Screen.Add(Back = At(PageParts.Button(240, 58), Left, Foot));
            Back.Add(Line("Back", 22, OwnHudView.Gold, bold: true));
            Screen.Add(Before = At(PageParts.Button(200, 58), Right, Foot));
            Before.Add(_beforeWords = Line("Before", 22, OwnHudView.Gold));
            Screen.Add(On = At(PageParts.Button(200, 58), Right + 220, Foot));
            On.Add(_onWords = Line("Read on", 22, OwnHudView.Gold));
            Screen.Add(Sheet = At(Line("", 21, Quiet), Right + 450, Foot + 17));
            _pressed = new[] { Back, Before, On };
        }

        public VisualElement Screen { get; }
        public Label Name { get; }
        /// <summary>What it does in the game, and what its licence is called.</summary>
        public Label Does { get; }
        public Label Text { get; }
        public Label Message { get; }
        public Label Sheet { get; }
        public VisualElement Back { get; }
        public VisualElement Before { get; }
        public VisualElement On { get; }
        public VisualElement Row(int index) => _rows[index];

        public void Point(Vector2? at) => _over = at is Vector2 place ? At(place) : null;

        /// <summary>The mouse's wheel: towards the hand reads on.</summary>
        public void Roll(float by)
        {
            if (by < 0f) _page.On();
            else if (by > 0f) _page.Back();
        }

        /// <summary>True when the click is to go back.</summary>
        public bool Click(Vector2 at)
        {
            VisualElement? on = At(at);
            if (on == Before) _page.Back();
            else if (on == On) _page.On();
            else if (on != null && on != Back) _page.Choose(Array.IndexOf(_rows, on));
            return on == Back;
        }

        private VisualElement? At(Vector2 place)
        {
            foreach (VisualElement box in _pressed) if (box.worldBound.Contains(place)) return box;
            for (int i = 0; i < _page.Count; i++) if (_rows[i].worldBound.Contains(place)) return _rows[i];
            return null;
        }

        /// <summary>Draws the page as it stands; nothing when nothing has changed.</summary>
        public void Apply()
        {
            if (_version == _page.Version && _drawnOver == _over) return;
            (_version, _drawnOver) = (_page.Version, _over);
            for (int i = 0; i < _page.Count; i++)
            {
                bool chosen = i == _page.Chosen;
                OwnHudView.Border(_rows[i], chosen ? OwnHudView.Gold : _rows[i] == _over ? Glow : OwnHudView.Trim);
                _names[i].style.color = chosen ? OwnHudView.Gold : OwnHudView.Text;
            }
            OwnHudView.Border(Back, Back == _over ? Glow : OwnHudView.Trim);
            Show(Before, _beforeWords, _page.MayBack);
            Show(On, _onWords, _page.MayOn);
            Text.text = _page.Text;
            if (_page.Count == 0) return;
            Credit credit = _page[_page.Chosen];
            Name.text = credit.Name;
            Does.text = $"{credit.Does}. {credit.Licence}.";
            Sheet.text = $"{_page.Sheet + 1} of {_page.Sheets}";
        }

        private void Show(VisualElement button, Label words, bool may)
        {
            button.style.display = _page.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            OwnHudView.Border(button, may && button == _over ? Glow : OwnHudView.Trim);
            words.style.color = may ? OwnHudView.Gold : Quiet;
        }

        private static T At<T>(T element, float left, float top) where T : VisualElement => PageParts.At(element, left, top);
    }
}
