using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Sim.Claimants;
using UnityEngine;
using UnityEngine.UIElements;
using static HollowCrown.View.PageParts;

namespace HollowCrown.View
{
    /// <summary>
    /// The pictures on the page to choose on, in the order and under the heads of <see cref="ChooseList"/>, in a window that
    /// the wheel or the bar beside it moves over them. A picture's squares say how hard its Claimant is to play. Who is out
    /// of the window can not be clicked on.
    /// </summary>
    public sealed class ChooseTiles
    {
        public const int Columns = 10;
        private const float TileWidth = 92f, TileHeight = 138f, Gap = 7f, HeadHeight = 22f, Below = 2f;
        private const float Left = ChooseAsk.Left, Top = 178f, Width = Columns * (TileWidth + Gap) - Gap, Height = 848f;
        /// <summary>What a notch of the wheel moves, in pixels of the page, and how soon it is there: the greater the sooner.</summary>
        private const float Notch = 145f, Haste = 16f;

        private readonly ChoosePage _page;
        private readonly VisualElement _all;
        private readonly VisualElement[] _tiles;
        private readonly Image[] _pictures;
        private readonly Label _nobody;
        private readonly List<VisualElement> _heads = new List<VisualElement>();
        private readonly bool[] _shown;
        private readonly float[] _tops;
        private int _version = -1;
        private float _most, _at, _wanted, _drawn;
        private float? _grip;
        private double _last = double.NaN;

        internal ChooseTiles(VisualElement screen, ChoosePage page)
        {
            _page = page;
            Window = Sized(At(new VisualElement { name = "everybody" }, Left, Top), Width, Height);
            Window.style.overflow = Overflow.Hidden;
            screen.Add(Window);
            _all = At(new VisualElement { usageHints = UsageHints.GroupTransform }, 0, 0);
            _all.style.width = Width;
            Window.Add(_all);
            Window.Add(_nobody = At(Line("Nobody is like that. Ask for less, or erase what you typed.", 19, Quiet), 0, 14));
            _tiles = new VisualElement[page.Count];
            _pictures = new Image[page.Count];
            _shown = new bool[page.Count];
            _tops = new float[page.Count];
            for (int i = 0; i < _tiles.Length; i++) _all.Add(_tiles[i] = Tile(page[i], out _pictures[i]));
            Bar = Sized(At(OwnHudView.Box(new VisualElement(), OwnHudView.Slot, OwnHudView.Trim), Left + Width + 8f, Top), 12f, Height);
            Thumb = Sized(At(new VisualElement(), 0, 0), 8f, 40f);
            Thumb.style.backgroundColor = OwnHudView.Gold;
            Bar.Add(Thumb);
            screen.Add(Bar);
        }

        public VisualElement Window { get; }
        /// <summary>Beside the window, when there is more than it shows.</summary>
        public VisualElement Bar { get; }
        public VisualElement Thumb { get; }
        public VisualElement this[int entry] => _tiles[entry];
        public Label Head(int group) => (Label)_heads[group][0];
        /// <summary>How far down it is, and how far it can go.</summary>
        public float Offset => _at;
        public float Most => _most;

        internal void Picture(int entry, Texture? picture) => _pictures[entry].image = picture;

        /// <summary>The one whose picture is at this place of the panel, or −1.</summary>
        public int TileAt(Vector2 at)
        {
            if (!Window.worldBound.Contains(at)) return -1;
            for (int i = 0; i < _tiles.Length; i++) if (_shown[i] && _tiles[i].worldBound.Contains(at)) return i;
            return -1;
        }

        /// <summary>The wheel: towards the hand goes down.</summary>
        public void Roll(float notches)
        {
            if (notches != 0f) _wanted = Mathf.Clamp(_wanted - notches * Notch, 0f, _most);
        }

        /// <summary>The bar: taken where it is, it follows the pointer; pressed beside, it comes there.</summary>
        public void Drag(Vector2 at, bool pressed, bool held)
        {
            Rect bar = Bar.worldBound, thumb = Thumb.worldBound;
            if (!held || _most <= 0f) _grip = null;
            else if (pressed && bar.Contains(at)) _grip = thumb.Contains(at) ? at.y - thumb.yMin : thumb.height / 2f;
            if (_grip is float grip) _at = _wanted = Mathf.Clamp01((at.y - grip - bar.yMin) / Mathf.Max(1f, bar.height - thumb.height)) * _most;
        }

        /// <summary>Moves so far that this one is seen whole, with the head over them.</summary>
        internal void Reveal(int entry)
        {
            if (!_shown[entry]) return;
            _wanted = Mathf.Clamp(_wanted, _tops[entry] + TileHeight - Height, _tops[entry] - HeadHeight);
            _wanted = Mathf.Clamp(_wanted, 0f, _most);
        }

        /// <summary>One frame: everybody in their place when the order is new, and the window where it should be by now.</summary>
        internal void Apply(double now)
        {
            if (_version != _page.List.Version) Lay(_page.List);
            float seconds = double.IsNaN(_last) ? 0f : Mathf.Clamp((float)(now - _last), 0f, 0.1f);
            _last = now;
            _at = Mathf.Abs(_wanted - _at) < 0.5f ? _wanted : Mathf.Lerp(_at, _wanted, 1f - Mathf.Exp(-Haste * seconds));
            if (_at == _drawn) return;
            _drawn = _at;
            _all.style.translate = new Translate(0f, -_at);
            Thumb.style.top = _most > 0f ? _at / _most * Room : 0f;
        }

        /// <summary>What the bar's handle has to move in.</summary>
        private float Room => (Height - 4f) * _most / (_most + Height);

        private void Lay(ChooseList list)
        {
            _version = list.Version;
            System.Array.Clear(_shown, 0, _shown.Length);
            float top = 0f;
            while (_heads.Count < list.Groups.Count) _heads.Add(NewHead());
            for (int g = 0; g < _heads.Count; g++)
            {
                bool has = g < list.Groups.Count && list.Groups[g].Head.Length > 0;
                _heads[g].style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
                if (g >= list.Groups.Count) continue;
                ChooseGroup group = list.Groups[g];
                if (has)
                {
                    _heads[g].style.top = top;
                    (((Label)_heads[g][0]).text, ((Label)_heads[g][1]).text) = (group.Head, group.Words);
                    top += HeadHeight;
                }
                for (int i = 0; i < group.Count; i++) Place(list[group.Start + i], i % Columns, top + i / Columns * (TileHeight + Gap));
                top += ((group.Count - 1) / Columns + 1) * (TileHeight + Gap) + Below;
            }
            for (int i = 0; i < _tiles.Length; i++) _tiles[i].style.display = _shown[i] ? DisplayStyle.Flex : DisplayStyle.None;
            _nobody.style.display = list.Count == 0 ? DisplayStyle.Flex : DisplayStyle.None;
            _most = Mathf.Max(0f, top - Gap - Below - Height);
            Bar.style.display = _most > 0f ? DisplayStyle.Flex : DisplayStyle.None;
            Thumb.style.height = Height - 4f - Room;
            (_wanted, _at, _drawn, _grip) = (0f, 0f, -1f, null); // another order is read from its beginning
        }

        private void Place(int entry, int column, float top)
        {
            _shown[entry] = true;
            _tops[entry] = top;
            _tiles[entry].style.left = column * (TileWidth + Gap);
            _tiles[entry].style.top = top;
        }

        private VisualElement NewHead()
        {
            VisualElement head = At(new VisualElement(), 0, 0);
            head.style.flexDirection = FlexDirection.Row;
            head.style.alignItems = Align.FlexEnd;
            head.style.height = HeadHeight - 2f;
            head.Add(Line("", 17, OwnHudView.Gold, bold: true));
            Label words = Line("", 14, Quiet);
            words.style.marginLeft = 12;
            words.style.marginBottom = 1;
            head.Add(words);
            _all.Add(head);
            return head;
        }

        private static VisualElement Tile(ChooseEntry entry, out Image picture)
        {
            VisualElement tile = OwnHudView.Box(new VisualElement { name = entry.Definition.Id }, OwnHudView.Slot, OwnHudView.Trim);
            tile.style.position = Position.Absolute;
            tile.style.width = TileWidth;
            tile.style.height = TileHeight;
            tile.style.alignItems = Align.Center;
            tile.style.overflow = Overflow.Hidden;
            picture = new Image { scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore };
            picture.style.width = TileWidth - 4f;
            picture.style.height = (TileWidth - 4f) * ClaimantPortraits.SmallHeight / ClaimantPortraits.SmallWidth;
            tile.Add(picture);
            Label name = Line(entry.Name, 14, OwnHudView.Text);
            name.style.marginTop = 1;
            tile.Add(name);
            for (int hard = 0; hard <= (int)entry.Definition.Difficulty; hard++)
            {
                VisualElement square = Sized(new VisualElement { name = "hard" }, 7f, 7f);
                square.style.position = Position.Absolute;
                square.style.right = 5f + 10f * hard;
                square.style.top = 5f;
                square.style.backgroundColor = Glow;
                tile.Add(square);
            }
            return tile;
        }
    }
}
