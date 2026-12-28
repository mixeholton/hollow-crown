using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;
using static HollowCrown.View.PageParts;

namespace HollowCrown.View
{
    /// <summary>
    /// The three rows over the pictures on the page to choose on, drawn from <see cref="ChooseList"/>: what was typed and
    /// what the page is in order by; then all that can be asked for, by role, difficulty and size; then by race, and how
    /// many are left. What is on is gold.
    /// </summary>
    public sealed class ChooseAsk
    {
        public const float Left = 44f, Top = 72f, Row = 34f, Width = 1002f;
        private const float Height = 28f, Between = 6f, Apart = 20f;
        private const string Hint = "Type a name, a craft, a race";

        private readonly ChooseList _list;
        private readonly VisualElement[] _sorts = new VisualElement[ChooseList.Sorts];
        private readonly VisualElement[] _filters;
        private VisualElement? _over, _drawnOver;
        private int _version = -1;

        internal ChooseAsk(VisualElement page, ChooseList list)
        {
            _list = list;
            VisualElement first = Line(page, 0), second = Line(page, 1), third = Line(page, 2);
            Search = Chip(first, "", 0f);
            Search.style.width = 300;
            Search.style.alignItems = Align.FlexStart;
            SearchText = Search.Q<Label>();
            Label by = PageParts.Line("Sort by", 15, Quiet);
            by.style.marginLeft = Apart;
            by.style.marginRight = 8;
            first.Add(by);
            for (int s = 0; s < _sorts.Length; s++) _sorts[s] = Chip(first, ((ChooseSort)s).ToString(), s == 0 ? 0f : Between);
            _filters = new VisualElement[list.Filters.Count];
            for (int f = 0; f < _filters.Length; f++)
            {
                ChooseTrait trait = list.Filters[f].Trait;
                VisualElement row = trait == ChooseTrait.Race ? third : second;
                _filters[f] = Chip(row, list.Filters[f].Name, row.childCount == 0 ? 0f : trait == list.Filters[f - 1].Trait ? Between : Apart);
            }
            Says = PageParts.Line("", 15, Quiet);
            Says.style.marginLeft = Apart;
            third.Add(Says);
            Clear = Chip(third, "Show everybody", Apart);
        }

        public VisualElement Search { get; }
        public Label SearchText { get; }
        /// <summary>How many are shown.</summary>
        public Label Says { get; }
        /// <summary>There when somebody may be missing.</summary>
        public VisualElement Clear { get; }
        public VisualElement SortBy(ChooseSort sort) => _sorts[(int)sort];
        public VisualElement Filter(int index) => _filters[index];

        internal void Point(Vector2? at) => _over = at is Vector2 place ? At(place) : null;

        internal bool Click(Vector2 at)
        {
            VisualElement? on = At(at);
            if (on == null) return false;
            if (on == Clear) _list.Clear();
            for (int s = 0; s < _sorts.Length; s++) if (on == _sorts[s]) _list.Order((ChooseSort)s);
            for (int f = 0; f < _filters.Length; f++) if (on == _filters[f]) _list.Toggle(f);
            return true;
        }

        private VisualElement? At(Vector2 at)
        {
            foreach (VisualElement chip in _sorts) if (chip.worldBound.Contains(at)) return chip;
            foreach (VisualElement chip in _filters) if (chip.worldBound.Contains(at)) return chip;
            return _list.IsNarrowed && Clear.worldBound.Contains(at) ? Clear : null;
        }

        internal void Apply()
        {
            if (_version == _list.Version && _drawnOver == _over) return;
            (_version, _drawnOver) = (_list.Version, _over);
            bool typed = _list.Search.Length > 0;
            SearchText.text = typed ? _list.Search + "_" : Hint;
            SearchText.style.color = typed ? OwnHudView.Gold : Quiet;
            OwnHudView.Border(Search, typed ? OwnHudView.Gold : OwnHudView.Trim);
            for (int s = 0; s < _sorts.Length; s++) Show(_sorts[s], (int)_list.Sort == s);
            for (int f = 0; f < _filters.Length; f++) Show(_filters[f], _list.Filters[f].On);
            Says.text = _list.Says;
            Show(Clear, false);
            Clear.style.visibility = _list.IsNarrowed ? Visibility.Visible : Visibility.Hidden;
        }

        private void Show(VisualElement chip, bool on)
        {
            OwnHudView.Border(chip, on ? OwnHudView.Gold : chip == _over ? Glow : OwnHudView.Trim);
            chip[0].style.color = on ? OwnHudView.Gold : OwnHudView.Text;
        }

        private static VisualElement Line(VisualElement page, int row)
        {
            VisualElement line = Sized(PageParts.At(new VisualElement(), Left, Top + row * Row), Width, Height);
            line.style.flexDirection = FlexDirection.Row;
            line.style.alignItems = Align.Center;
            page.Add(line);
            return line;
        }

        private static VisualElement Chip(VisualElement row, string words, float gap)
        {
            VisualElement chip = OwnHudView.Box(new VisualElement(), OwnHudView.Slot, OwnHudView.Trim);
            chip.style.height = Height;
            chip.style.flexShrink = 0;
            chip.style.marginLeft = gap;
            chip.style.paddingLeft = chip.style.paddingRight = 10;
            chip.style.justifyContent = Justify.Center;
            chip.Add(PageParts.Line(words, 15, OwnHudView.Text));
            row.Add(chip);
            return chip;
        }
    }
}
