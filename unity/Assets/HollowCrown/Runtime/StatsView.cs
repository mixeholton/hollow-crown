using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// The player's own stats at the left of the panel: two columns of names and numbers, written anew only when one of
    /// them changed. What each does is said over the panel while the pointer rests here (<see cref="StatsText.Meaning"/>).
    /// </summary>
    public sealed class StatsView
    {
        public const float Width = 214f;
        private const int LetterSize = 16;
        private static readonly Color Dim = new Color(0.70f, 0.66f, 0.62f);
        private readonly Label[] _names = new Label[StatsText.Names.Length], _values = new Label[StatsText.Names.Length];
        private int _version = -1;

        internal StatsView(VisualElement panel)
        {
            Root = new VisualElement { name = "stats", pickingMode = PickingMode.Ignore };
            Root.style.flexDirection = FlexDirection.Row;
            Root.style.width = Width;
            Root.style.marginRight = 12;
            for (int c = 0; c < _names.Length; c++)
            {
                Root.Add(_names[c] = Column(StatsText.Names[c], Dim, TextAnchor.UpperLeft));
                Root.Add(_values[c] = Column("", OwnHudView.Text, TextAnchor.UpperRight));
                _values[c].style.flexGrow = 1;
                if (c + 1 < _names.Length) _values[c].style.marginRight = 14;
            }
            panel.Add(Root);
        }

        public VisualElement Root { get; }
        public Label Names(int column) => _names[column];
        public Label Values(int column) => _values[column];

        internal void Apply(OwnHud hud)
        {
            if (hud.StatsVersion == _version) return;
            _version = hud.StatsVersion;
            for (int c = 0; c < _values.Length; c++)
            {
                string text = StatsText.Values(c, hud.Stats);
                if (text != _values[c].text) _values[c].text = text;
            }
        }

        private static Label Column(string text, Color colour, TextAnchor at)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.fontSize = LetterSize;
            label.style.color = colour;
            label.style.unityTextAlign = at;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
            return label;
        }
    }
}
