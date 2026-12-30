using System.Globalization;
using HollowCrown.Client;
using HollowCrown.Sim.Economy;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// What is written on a Claimant's bar and over it (<see cref="UnitBarsView"/>): the level; beside an enemy's, how far it
    /// is ahead of the player's or behind; over the bar who it is, and over that who plays them, if a person does. One
    /// element that moves, with labels written only when they change.
    /// </summary>
    public sealed class BarWords
    {
        /// <summary>A line of names, and the little box that says how far ahead an enemy is.</summary>
        public const float LineHeight = 17f, AheadWidth = 28f, AheadHeight = 18f;
        private const float NameWidth = 220f;

        private static readonly Color
            Light = new Color(0.97f, 0.95f, 0.90f), Soft = new Color(0.82f, 0.79f, 0.74f), Dim = new Color(0.66f, 0.65f, 0.68f), Dark = new Color(0.09f, 0.07f, 0.05f), Candle = UnitBarsView.AheadColour;
        private static readonly string[] Numbers = Texts(""), Ahead = Texts("+"), Behind = Texts("-");

        private int _level = -1, _lead;
        private string _name = "", _player = "";

        internal BarWords(VisualElement layer)
        {
            Root = new VisualElement { usageHints = UsageHints.DynamicTransform, pickingMode = PickingMode.Ignore };
            Root.style.position = Position.Absolute;
            Root.style.left = Root.style.top = 0;
            Root.style.display = DisplayStyle.None;
            Vector2 bar = UnitBarsView.FrameSize(UnitKind.Claimant);
            Level = Put(0f, 0f, UnitBarsView.LevelWidth + UnitBarsView.Line, bar.y, 18, Light);
            Lead = Put(-AheadWidth, (bar.y - AheadHeight) / 2f, AheadWidth, AheadHeight, 15, Light);
            Name = Put((bar.x - NameWidth) / 2f, -LineHeight, NameWidth, LineHeight, 14, Soft);
            Player = Put((bar.x - NameWidth) / 2f, -2f * LineHeight, NameWidth, LineHeight, 15, Light);
            OwnHudView.Shadowed(Name);
            OwnHudView.Shadowed(Player);
            layer.Add(Root);
        }

        /// <summary>It moves with the bar: its corner is the bar's.</summary>
        public VisualElement Root { get; }
        public Label Level { get; }
        /// <summary>"+2" beside an enemy two levels ahead of the player; empty for one that is level, and for friends.</summary>
        public Label Lead { get; }
        public Label Name { get; }
        /// <summary>Over the name; empty for a bot.</summary>
        public Label Player { get; }

        internal void Say(int level, int lead, string name, string player, Vector2 corner)
        {
            if (level != _level) Level.text = Numbers[Mathf.Clamp(_level = level, 0, Numbers.Length - 1)];
            if (lead != _lead)
            {
                _lead = lead;
                Lead.text = lead == 0 ? "" : (lead > 0 ? Ahead : Behind)[Mathf.Min(Mathf.Abs(lead), Progression.MaxLevel)];
                Lead.style.color = lead > 0 ? Candle : Dim;
                Level.style.color = lead > 0 ? Dark : lead < 0 ? Dim : Light;
            }
            if (!ReferenceEquals(name, _name)) Name.text = _name = name;
            if (!ReferenceEquals(player, _player)) Player.text = _player = player;
            Root.style.translate = new Translate(corner.x, corner.y);
        }

        private Label Put(float left, float top, float width, float height, int size, Color colour)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.style.position = Position.Absolute;
            label.style.left = left;
            label.style.top = top;
            label.style.width = width;
            label.style.height = height;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
            label.style.fontSize = size;
            label.style.color = colour;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.whiteSpace = WhiteSpace.NoWrap;
            Root.Add(label);
            return label;
        }

        /// <summary>The levels as text, and nothing for none.</summary>
        private static string[] Texts(string sign)
        {
            var texts = new string[Progression.MaxLevel + 1];
            texts[0] = "";
            for (int i = 1; i < texts.Length; i++) texts[i] = sign + i.ToString(CultureInfo.InvariantCulture);
            return texts;
        }
    }
}
