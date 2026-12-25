using System;
using HollowCrown.Client;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// The page a Claimant is chosen on, over the whole screen, drawn from <see cref="ChoosePage"/>: everybody by role on
    /// the left, each with a picture; on the right whoever is looked at, large and turning, with what is theirs alone, what
    /// an enemy does about it and what their four abilities do; and at its foot the great button. Gold edges one's own
    /// choice, blue a friend's and red an enemy's, and those are pale. Clicks go by the layout last drawn, as the HUD's.
    /// </summary>
    public sealed class ChooseView
    {
        public const int Columns = 10;
        /// <summary>A Claimant's own abilities, in the first slots.</summary>
        private const int Kit = 4;
        private const float TileWidth = 92f, TileHeight = 138f, Gap = 7f, Left = 44f, RightWidth = 800f;
        private static readonly Color Back = new Color(0.045f, 0.038f, 0.058f), Quiet = new Color(0.66f, 0.62f, 0.56f),
            Light = new Color(1f, 0.71f, 0.33f), Friend = new Color(0.36f, 0.58f, 0.95f), Foe = new Color(0.90f, 0.33f, 0.28f);

        private readonly ChoosePage _page;
        private readonly ClaimantPortraits _portraits;
        private readonly UnitLooks _looks;
        private readonly VisualElement[] _tiles;
        private readonly Image[] _pictures;
        private readonly PictureElement[] _abilities = new PictureElement[Kit];
        private readonly Label[] _abilityNames = new Label[Kit], _abilityWords = new Label[Kit];
        private readonly string[] _keys = new string[Kit];
        private int _version = -1, _told = -1, _hovered = -1, _taken;

        /// <param name="root">The document's root.</param>
        /// <param name="keys">The player's actions, for each ability's key as the player has it.</param>
        /// <param name="looks">How tall each of them is.</param>
        public ChooseView(VisualElement root, ChoosePage page, ClaimantPortraits portraits, UnitLooks looks, InputActionMap keys)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (keys == null) throw new ArgumentNullException(nameof(keys));
            _page = page ?? throw new ArgumentNullException(nameof(page));
            _portraits = portraits ?? throw new ArgumentNullException(nameof(portraits));
            _looks = looks ?? throw new ArgumentNullException(nameof(looks));
            for (int s = 0; s < _keys.Length; s++) _keys[s] = keys.FindAction(ControlBindings.Ability(s), true).GetBindingDisplayString();
            Screen = new VisualElement { name = "choose" };
            Screen.style.position = Position.Absolute;
            Screen.style.left = Screen.style.right = Screen.style.top = Screen.style.bottom = 0;
            Screen.style.backgroundColor = Back;
            root.Add(Screen);

            Label title = At(Line("Choose your Claimant", 34, OwnHudView.Gold, bold: true), Left, 22);
            Screen.Add(title);
            _tiles = new VisualElement[page.Count];
            _pictures = new Image[page.Count];
            float top = 74f;
            for (int r = 0; r < ClaimantCatalogue.Roles; r++)
            {
                var role = (ClaimantRole)r;
                Screen.Add(At(Line(HudText.Role(role), 20, OwnHudView.Gold, bold: true), Left, top));
                Screen.Add(At(Line(HudText.Duty(role), 14, Quiet), Left + 104f, top + 5f));
                top += 28f;
                for (int i = 0; i < page.CountOf(role); i++)
                {
                    int index = page.First(role) + i;
                    VisualElement tile = At(Tile(page[index], out _pictures[index]), Left + i % Columns * (TileWidth + Gap), top + i / Columns * (TileHeight + Gap));
                    Screen.Add(_tiles[index] = tile);
                }
                top += ((page.CountOf(role) - 1) / Columns + 1) * (TileHeight + Gap) + 17f;
            }

            VisualElement right = new VisualElement { name = "looked" };
            right.style.position = Position.Absolute;
            right.style.right = 44;
            right.style.top = 40;
            right.style.bottom = 36;
            right.style.width = RightWidth;
            Screen.Add(right);
            Portrait = new Image { image = portraits.Large, scaleMode = ScaleMode.ScaleAndCrop };
            Portrait.style.position = Position.Absolute;
            Portrait.style.left = Portrait.style.top = 0;
            Portrait.style.width = 344;
            Portrait.style.height = 430;
            OwnHudView.Border(Portrait, OwnHudView.Trim);
            Portrait.style.borderLeftWidth = Portrait.style.borderRightWidth = Portrait.style.borderTopWidth = Portrait.style.borderBottomWidth = 2;
            right.Add(Portrait);
            var says = new VisualElement();
            says.style.position = Position.Absolute;
            says.style.left = 368;
            says.style.right = 0;
            says.style.top = 0;
            right.Add(says);
            says.Add(Name = Line("", 44, OwnHudView.Gold, bold: true));
            says.Add(Title = Line("", 21, OwnHudView.Text));
            says.Add(Strengths = Below(Line("", 17, Light), 10));
            says.Add(Craft = Below(Words("", 18, OwnHudView.Text), 18));
            says.Add(Below(Line("Against them", 15, Quiet, bold: true), 18));
            says.Add(Against = Below(Words("", 16, Quiet), 3));
            for (int s = 0; s < _abilities.Length; s++) right.Add(Ability(s));

            Button = Box(500f, 74f);
            Button.style.right = 0;
            right.Add(Button);
            Button.Add(ButtonText = Line("", 25, OwnHudView.Gold, bold: true));
            Surprise = Box(280f, 74f);
            Surprise.style.left = 0;
            Surprise.Add(Line("Surprise me", 20, OwnHudView.Text));
            right.Add(Surprise);
            Note = Line("", 17, OwnHudView.Text);
            Note.style.position = Position.Absolute;
            Note.style.right = 0;
            Note.style.bottom = 84;
            right.Add(Note);
        }

        public VisualElement Screen { get; }
        public Image Portrait { get; }
        public Label Name { get; }
        public Label Title { get; }
        public Label Strengths { get; }
        public Label Craft { get; }
        public Label Against { get; }
        public VisualElement Button { get; }
        public Label ButtonText { get; }
        public VisualElement Surprise { get; }
        public Label Note { get; }
        /// <summary>Everybody's portrait stands there.</summary>
        public bool IsWhole => _taken == _pictures.Length;
        public VisualElement Tile(int index) => _tiles[index];
        public Label AbilityName(int slot) => _abilityNames[slot];
        public Label AbilityWords(int slot) => _abilityWords[slot];

        /// <summary>One frame of it: the pointer, then what has changed. Call after the session has heard the server.</summary>
        public void Frame(ControlsDriver driver, ClientSession session, float screenWidth, float screenHeight, double now)
        {
            if (driver == null) throw new ArgumentNullException(nameof(driver));
            _page.Update(session);
            Rect whole = Screen.worldBound;
            int over = -1;
            if (whole.width > 0f && screenWidth > 0f && screenHeight > 0f)
            {
                var at = new Vector2(whole.x + driver.Pointer.x / screenWidth * whole.width, whole.y + (1f - driver.Pointer.y / screenHeight) * whole.height);
                over = TileAt(at);
                if (driver.ConfirmPressed) Click(at, session, unchecked((uint)(now * 1000.0) * 2654435761u));
            }
            Apply(now, over);
        }

        /// <summary>What a click here does; <paramref name="random"/> is whom a surprise falls on.</summary>
        public void Click(Vector2 at, ClientSession session, uint random)
        {
            int tile = TileAt(at);
            if (tile >= 0) _page.Look(tile, session);
            else if (Button.worldBound.Contains(at)) _page.Press(session);
            else if (Surprise.worldBound.Contains(at)) _page.Surprise(random >> 8, session);
        }

        /// <summary>The one whose picture is at this place of the panel, or −1.</summary>
        public int TileAt(Vector2 at)
        {
            for (int i = 0; i < _tiles.Length; i++) if (_tiles[i].worldBound.Contains(at)) return i;
            return -1;
        }

        /// <summary>Draws the page as it stands, and its pictures: some of the small ones that are not taken yet, and the large one.</summary>
        public void Apply(double now, int hovered = -1)
        {
            for (int n = 0; n < ClaimantPortraits.EachFrame && _taken < _pictures.Length; n++, _taken++)
            {
                ChooseEntry entry = _page[_taken];
                _portraits.Take(entry.Definition.Id, _looks[entry.Archetype].Height);
                _pictures[_taken].image = _portraits.Small(entry.Definition.Id);
            }
            ChooseEntry looked = _page[_page.Looked];
            _portraits.Draw(looked.Definition.Id, _looks[looked.Archetype].Height, now);
            Portrait.MarkDirtyRepaint();
            if (_version == _page.Version && _hovered == hovered) return;
            (_version, _hovered) = (_page.Version, hovered);
            for (int i = 0; i < _tiles.Length; i++) Edge(i);
            if (_told != _page.Looked) Tell(_told = _page.Looked);
            ButtonText.text = _page.Button;
            bool may = _page.MayPress;
            ButtonText.style.color = may ? OwnHudView.Gold : Quiet;
            OwnHudView.Border(Button, may ? OwnHudView.Gold : OwnHudView.Trim);
            Surprise.style.opacity = _page.Ready ? 0.4f : 1f;
            Note.text = _page.Note;
        }

        private void Edge(int i)
        {
            Chooser by = _page.By(i);
            Color colour = by switch
            {
                Chooser.Own => OwnHudView.Gold,
                Chooser.Ally => Friend,
                Chooser.Enemy => Foe,
                _ => i == _page.Looked || i == _hovered && !_page.Ready ? Light : OwnHudView.Trim,
            };
            OwnHudView.Border(_tiles[i], colour);
            _tiles[i].style.opacity = by == Chooser.Ally || by == Chooser.Enemy || _page.Ready && by != Chooser.Own ? 0.45f : 1f;
        }

        private void Tell(int index)
        {
            ChooseEntry entry = _page[index];
            Name.text = entry.Name;
            Title.text = entry.Title;
            Title.style.display = entry.Title.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            Strengths.text = entry.Strengths;
            Craft.text = ClaimantText.Craft(entry.Definition.Id);
            Against.text = ClaimantText.Against(entry.Definition.Id);
            AbilityDefinition[] kit = entry.Definition.Abilities;
            for (int s = 0; s < _abilities.Length; s++)
            {
                AbilityDefinition ability = kit[s];
                _abilities[s].Picture = Picture.Of(ability.Id);
                _abilityNames[s].text = _keys[s] + "  " + HudText.Name(ability.Id);
                _abilityWords[s].text = AbilityText.Does(ability, 1);
            }
        }

        private VisualElement Ability(int slot)
        {
            var box = new VisualElement();
            box.style.position = Position.Absolute;
            box.style.left = slot % 2 * (RightWidth / 2f + 6f);
            box.style.top = 452 + slot / 2 * 208;
            box.style.width = RightWidth / 2f - 6f;
            box.style.height = 202;
            box.style.overflow = Overflow.Hidden;
            var picture = _abilities[slot] = new PictureElement();
            picture.style.position = Position.Absolute;
            picture.style.left = picture.style.top = 0;
            picture.style.width = picture.style.height = 48;
            box.Add(picture);
            box.Add(At(_abilityNames[slot] = Line("", 18, OwnHudView.Gold, bold: true), 58, 0));
            Label words = _abilityWords[slot] = Words("", 15, OwnHudView.Text);
            words.style.position = Position.Absolute;
            words.style.left = 58;
            words.style.right = 0;
            words.style.top = 24;
            box.Add(words);
            return box;
        }

        private static VisualElement Tile(ChooseEntry entry, out Image picture)
        {
            VisualElement tile = OwnHudView.Box(new VisualElement { name = entry.Definition.Id }, OwnHudView.Slot, OwnHudView.Trim);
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
            return tile;
        }

        private static VisualElement Box(float width, float height)
        {
            VisualElement box = OwnHudView.Box(new VisualElement(), OwnHudView.Slot, OwnHudView.Trim);
            box.style.position = Position.Absolute;
            box.style.bottom = 0;
            box.style.width = width;
            box.style.height = height;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            return box;
        }

        private static T At<T>(T element, float left, float top) where T : VisualElement
        {
            element.style.position = Position.Absolute;
            element.style.left = left;
            element.style.top = top;
            return element;
        }

        private static Label Below(Label label, float gap)
        {
            label.style.marginTop = gap;
            return label;
        }

        private static Label Words(string text, int size, Color colour)
        {
            Label label = Line(text, size, colour);
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }

        private static Label Line(string text, int size, Color colour, bool bold = false)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.color = colour;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            return label;
        }
    }
}
