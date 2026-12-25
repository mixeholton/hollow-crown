using System;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;
using static HollowCrown.View.PageParts;

namespace HollowCrown.View
{
    /// <summary>
    /// The matches one has played, drawn from <see cref="MatchesPage"/>: a line for each with how it went, whom one
    /// played, how long and when; a click looks at it again. Those of an older version of the game stand there dimmed.
    /// </summary>
    public sealed class MatchesView
    {
        private const float Left = 410f, Top = 270f, Width = 1100f, RowHeight = 60f, RowStep = 68f;

        private readonly MatchesPage _page;
        private readonly VisualElement[] _rows = new VisualElement[MatchesPage.Rows], _pressed;
        private readonly Label[] _results = new Label[MatchesPage.Rows], _who = new Label[MatchesPage.Rows], _lengths = new Label[MatchesPage.Rows], _when = new Label[MatchesPage.Rows];
        private readonly Label _newerWords, _olderWords;
        private int _version = -1;
        private VisualElement? _over, _drawnOver;

        /// <param name="root">The document's root; the page lies over what is there already.</param>
        public MatchesView(VisualElement root, MatchesPage page)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            _page = page ?? throw new ArgumentNullException(nameof(page));
            Screen = Page(root, "matches");
            Screen.Add(At(Line("Your matches", 60, OwnHudView.Gold, bold: true), Left, 96));
            Screen.Add(Summary = At(Line("", 24, OwnHudView.Text), Left, 180));
            Screen.Add(At(Line("Click one to look at it again.", 19, Quiet), Left, 218));
            for (int i = 0; i < _rows.Length; i++)
            {
                VisualElement row = _rows[i] = At(PageParts.Button(Width, RowHeight), Left, Top + i * RowStep);
                Screen.Add(row);
                row.Add(_results[i] = At(Line("", 23, OwnHudView.Text, bold: true), 24, 14));
                row.Add(_who[i] = At(Line("", 23, OwnHudView.Text), 190, 14));
                row.Add(_lengths[i] = At(Line("", 21, OwnHudView.Text), 640, 16));
                row.Add(_when[i] = At(Line("", 21, Quiet), 800, 16));
            }
            Screen.Add(Message = At(Line("", 22, Glow), Left, 830));
            Screen.Add(Back = At(PageParts.Button(240, 58), Left, 890));
            Back.Add(Line("Back", 22, OwnHudView.Gold, bold: true));
            Screen.Add(Newer = At(PageParts.Button(200, 58), Left + Width - 420, 890));
            Newer.Add(_newerWords = Line("Newer", 22, OwnHudView.Gold));
            Screen.Add(Older = At(PageParts.Button(200, 58), Left + Width - 200, 890));
            Older.Add(_olderWords = Line("Older", 22, OwnHudView.Gold));
            _pressed = new[] { Back, Newer, Older };
        }

        public VisualElement Screen { get; }
        public Label Summary { get; }
        public Label Message { get; }
        public VisualElement Back { get; }
        public VisualElement Newer { get; }
        public VisualElement Older { get; }
        public VisualElement Row(int index) => _rows[index];

        public void Point(Vector2? at) => _over = at is Vector2 place ? At(place) : null;

        /// <summary>What a click here opens, or null; <paramref name="back"/> when it is to go back.</summary>
        public Film? Click(Vector2 at, out bool back)
        {
            VisualElement? on = At(at);
            back = on == Back;
            if (on == Newer) _page.Newer();
            else if (on == Older) _page.Older();
            int row = on == null ? -1 : Array.IndexOf(_rows, on);
            return row < 0 ? null : _page.Open(row);
        }

        private VisualElement? At(Vector2 place)
        {
            foreach (VisualElement box in _pressed) if (box.worldBound.Contains(place)) return box;
            for (int i = 0; i < _page.Shown; i++) if (_rows[i].worldBound.Contains(place)) return _rows[i];
            return null;
        }

        /// <summary>Draws the page as it stands; nothing when nothing has changed.</summary>
        public void Apply()
        {
            if (_version == _page.Version && _drawnOver == _over) return;
            (_version, _drawnOver) = (_page.Version, _over);
            Summary.text = _page.Summary;
            Message.text = _page.Message;
            for (int i = 0; i < _rows.Length; i++)
            {
                _rows[i].style.display = i < _page.Shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (i >= _page.Shown) continue;
                MatchRow row = _page[i];
                (_results[i].text, _who[i].text, _lengths[i].text, _when[i].text) = (row.Result, row.Who, row.Length, row.When);
                _results[i].style.color = row.Match.Won ? SideColours.Friend : row.Match.IsDraw ? OwnHudView.Text : SideColours.Foe;
                _rows[i].style.opacity = row.Plays ? 1f : 0.5f;
                OwnHudView.Border(_rows[i], _rows[i] == _over ? Glow : OwnHudView.Trim);
            }
            OwnHudView.Border(Back, Back == _over ? Glow : OwnHudView.Trim);
            Show(Newer, _newerWords, _page.MayNewer);
            Show(Older, _olderWords, _page.MayOlder);
        }

        private void Show(VisualElement button, Label words, bool may)
        {
            OwnHudView.Border(button, may && button == _over ? Glow : OwnHudView.Trim);
            words.style.color = may ? OwnHudView.Gold : Quiet;
        }

        private static T At<T>(T element, float left, float top) where T : VisualElement => PageParts.At(element, left, top);
    }
}
