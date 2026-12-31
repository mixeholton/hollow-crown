using System;
using HollowCrown.Client;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using static HollowCrown.View.PageParts;

namespace HollowCrown.View
{
    /// <summary>
    /// The page a Claimant is chosen on, over the whole screen, drawn from <see cref="ChoosePage"/>: everybody on the left,
    /// each with a picture (<see cref="ChooseTiles"/>), under what they are sorted, asked for and searched by
    /// (<see cref="ChooseAsk"/>; typing searches wherever the pointer is); on the right whoever is looked at, large and turning, with what is theirs alone, what
    /// an enemy does about it and what their four abilities do; and at its foot the great button. Gold edges one's own
    /// choice, blue a friend's and red an enemy's, and those are pale. A private match's code and seats stand at its head
    /// (<see cref="SeatsStrip"/>). Clicks go by the layout last drawn, as the HUD's.
    /// </summary>
    public sealed class ChooseView : IDisposable
    {
        /// <summary>The most abilities anybody has of their own, and how many most have.</summary>
        private const int Kit = AbilitySlots.Ultimate + 1 + AbilitySlots.Pairs, Usual = AbilitySlots.Ultimate + 1;
        private const float RightWidth = 800f;
        /// <summary>What the page is laid out for; on a narrower screen all of it is drawn smaller.</summary>
        private const float Wide = 1920f, High = 1080f;

        private readonly ChoosePage _page;
        private readonly ClaimantPortraits _portraits;
        private readonly UnitLooks _looks;
        private readonly VisualElement _sheet;
        private readonly LetterEar _ear;
        private Vector2 _fits;
        /// <summary>What is typed is meant for this page: nothing lies over it.</summary>
        private bool _hears;
        private readonly PictureElement[] _abilities = new PictureElement[Kit];
        private readonly Label[] _abilityNames = new Label[Kit], _abilityWords = new Label[Kit];
        private readonly VisualElement[] _boxes = new VisualElement[Kit];
        /// <summary>What to press for each: one key, or for whoever makes more of two in turn, two.</summary>
        private readonly string[] _keys = new string[Usual], _twoKeys = new string[Kit];
        private int _version = -1, _told = -1, _hovered = -1, _hoveredSeat = -1, _taken, _drawn = -1;

        /// <param name="root">The document's root.</param>
        /// <param name="keys">The player's actions, for each ability's key as the player has it.</param>
        /// <param name="looks">How tall each of them is.</param>
        /// <param name="copy">Takes a private match's code when it is clicked, for the player to send on.</param>
        public ChooseView(VisualElement root, ChoosePage page, ClaimantPortraits portraits, UnitLooks looks, InputActionMap keys, Action<string>? copy = null)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (keys == null) throw new ArgumentNullException(nameof(keys));
            _page = page ?? throw new ArgumentNullException(nameof(page));
            _portraits = portraits ?? throw new ArgumentNullException(nameof(portraits));
            _looks = looks ?? throw new ArgumentNullException(nameof(looks));
            for (int s = 0; s < _keys.Length; s++) _keys[s] = KeyPress.NameOf(keys.FindAction(ControlBindings.Ability(s), true));
            for (int s = 0; s < Kit; s++) _twoKeys[s] = s == AbilitySlots.Ultimate ? _keys[s] : PairButtons.Keys(keys, s < Usual ? s : AbilitySlots.FirstPair + s - Usual);
            Screen = PageParts.Page(root, "choose");
            Screen.Add(_sheet = At(new VisualElement { name = "sheet" }, 0, 0));
            _sheet.style.transformOrigin = new TransformOrigin(0, 0);
            Fit(Wide, High);
            _sheet.Add(Head = At(Line("Choose your Claimant", 34, OwnHudView.Gold, bold: true), ChooseAsk.Left, 22));
            Strip = new SeatsStrip(_sheet, copy);
            Asks = new ChooseAsk(_sheet, page.List);
            Tiles = new ChooseTiles(_sheet, page);
            _ear = new LetterEar(letter =>
            {
                if (_hears) page.List.Type(letter);
            });

            VisualElement right = new VisualElement { name = "looked" };
            right.style.position = Position.Absolute;
            right.style.right = 44;
            right.style.top = 40;
            right.style.bottom = 36;
            right.style.width = RightWidth;
            _sheet.Add(right);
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
            says.Add(Strengths = Below(Line("", 17, Glow), 10));
            says.Add(About = Below(Line("", 15, Quiet), 4));
            says.Add(Craft = Below(Words("", 18, OwnHudView.Text), 14));
            says.Add(Below(Line("Against them", 15, Quiet, bold: true), 18));
            says.Add(Against = Below(Words("", 16, Quiet), 3));
            for (int s = 0; s < _abilities.Length; s++) right.Add(Ability(s));

            Button = PageParts.Button(500f, 74f);
            Button.style.right = Button.style.bottom = 0;
            right.Add(Button);
            Button.Add(ButtonText = Line("", 25, OwnHudView.Gold, bold: true));
            Surprise = PageParts.Button(156f, 74f);
            Surprise.style.left = Surprise.style.bottom = 0;
            Surprise.Add(Line("Surprise me", 20, OwnHudView.Text));
            right.Add(Surprise);
            Settings = PageParts.Button(124f, 74f);
            Settings.style.left = 164f;
            Settings.style.bottom = 0;
            Settings.Add(Line("Settings", 20, OwnHudView.Text));
            right.Add(Settings);
            Note = Line("", 17, OwnHudView.Text);
            Note.style.position = Position.Absolute;
            Note.style.right = 0;
            Note.style.bottom = 84;
            right.Add(Note);
        }

        public VisualElement Screen { get; }
        public Label Head { get; }
        /// <summary>A private match's code and seats.</summary>
        public SeatsStrip Strip { get; }
        /// <summary>What everybody is sorted, asked for and searched by.</summary>
        public ChooseAsk Asks { get; }
        /// <summary>Everybody.</summary>
        public ChooseTiles Tiles { get; }
        public Image Portrait { get; }
        public Label Name { get; }
        public Label Title { get; }
        public Label Strengths { get; }
        /// <summary>Race, size and how hard they are to play.</summary>
        public Label About { get; }
        public Label Craft { get; }
        public Label Against { get; }
        public VisualElement Button { get; }
        public Label ButtonText { get; }
        public VisualElement Surprise { get; }
        public VisualElement Settings { get; }
        /// <summary>The last click was for the settings.</summary>
        public bool AsksSettings { get; private set; }
        public Label Note { get; }
        /// <summary>Everybody's portrait stands there.</summary>
        public bool IsWhole => _taken == _page.Count;
        public Label AbilityName(int slot) => _abilityNames[slot];
        public Label AbilityWords(int slot) => _abilityWords[slot];

        /// <summary>One frame of it: the pointer, then what has changed. Call after the session has heard the server.</summary>
        public void Frame(ControlsDriver driver, ClientSession session, float screenWidth, float screenHeight, double now)
        {
            if (driver == null) throw new ArgumentNullException(nameof(driver));
            _page.Update(session);
            AsksSettings = false;
            _ear.Follow(Keyboard.current);
            _hears = driver.Map.enabled; // it is not under the settings
            if (_hears) Press(Keyboard.current, session);
            int over = -1, seat = -1;
            Vector2? pointer = Place(Screen, driver.Pointer, screenWidth, screenHeight);
            Asks.Point(pointer);
            if (pointer is Vector2 at)
            {
                over = Tiles.TileAt(at);
                seat = Strip.SeatAt(at, _page);
                if (_hears && at.x < Tiles.Bar.worldBound.xMax) Tiles.Roll(Mouse.current?.scroll.ReadValue().y ?? 0f);
                Tiles.Drag(at, driver.ConfirmPressed, driver.ConfirmHeld);
                if (driver.ConfirmPressed) Click(at, session, unchecked((uint)(now * 1000.0) * 2654435761u));
            }
            Apply(now, over, seat);
        }

        /// <summary>Everything into a panel of this size: as wide as that is, and where it is narrower than the page, smaller and in the middle.</summary>
        private void Fit(float width, float height)
        {
            if (!(width > 0f) || !(height > 0f) || _fits == new Vector2(width, height)) return; // no size before the first layout
            _fits = new Vector2(width, height);
            float scale = Mathf.Min(1f, width / Wide);
            Sized(_sheet, width / scale, High);
            _sheet.style.top = (height - High * scale) / 2f;
            _sheet.style.scale = new Scale(new Vector2(scale, scale));
        }

        /// <summary>Backspace takes a letter back, and Enter looks at the first who is shown.</summary>
        private void Press(Keyboard? keyboard, ClientSession session)
        {
            if (keyboard == null) return;
            if (keyboard.backspaceKey.wasPressedThisFrame) _page.List.Erase();
            if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame) _page.LookFirst(session);
        }

        public void Dispose()
        {
            _ear.Dispose();
            Screen.RemoveFromHierarchy();
        }

        /// <summary>What a click here does; <paramref name="random"/> is whom a surprise falls on.</summary>
        public void Click(Vector2 at, ClientSession session, uint random)
        {
            int tile = Tiles.TileAt(at);
            if (tile >= 0) _page.Look(tile, session);
            else if (Asks.Click(at)) return;
            else if (Button.worldBound.Contains(at)) _page.Press(session);
            else if (Surprise.worldBound.Contains(at))
            {
                _page.Surprise(random >> 8, session);
                Tiles.Reveal(_page.Looked);
            }
            else if (Settings.worldBound.Contains(at)) AsksSettings = true;
            else Strip.Click(at, _page, session);
        }

        /// <summary>Draws the page as it stands, and its pictures: some of the small ones that are not taken yet, and the large one.</summary>
        public void Apply(double now, int hovered = -1, int seat = -1)
        {
            Fit(Screen.layout.width, Screen.layout.height);
            for (int n = 0; n < ClaimantPortraits.EachFrame && _taken < _page.Count; n++, _taken++)
            {
                ChooseEntry entry = _page[_taken];
                _portraits.Take(entry.Definition.Id, _looks[entry.Archetype].Height);
                Tiles.Picture(_taken, _portraits.Small(entry.Definition.Id));
            }
            ChooseEntry looked = _page[_page.Looked];
            _portraits.Draw(looked.Definition.Id, _looks[looked.Archetype].Height, now);
            Portrait.MarkDirtyRepaint();
            Asks.Apply();
            Tiles.Apply(now);
            if (_version == _page.Version && _hovered == hovered && _hoveredSeat == seat && _drawn == _taken) return;
            (_version, _hovered, _hoveredSeat, _drawn) = (_page.Version, hovered, seat, _taken);
            Strip.Apply(_page, _portraits, seat);
            for (int i = 0; i < _page.Count; i++) Edge(i);
            if (_told != _page.Looked) Tell(_told = _page.Looked);
            ButtonText.text = _page.Button;
            bool may = _page.MayPress;
            ButtonText.style.color = may ? OwnHudView.Gold : Quiet;
            OwnHudView.Border(Button, may ? OwnHudView.Gold : OwnHudView.Trim);
            Surprise.style.opacity = _page.Ready ? 0.4f : 1f;
            Note.text = _page.Bots.Length > 0 && _page.Note.Length > 0 ? _page.Bots + " " + _page.Note : _page.Bots + _page.Note;
        }

        private void Edge(int i)
        {
            Chooser by = _page.By(i);
            Color colour = by switch
            {
                Chooser.Own => OwnHudView.Gold,
                Chooser.Ally => SideColours.Friend,
                Chooser.Enemy => SideColours.Foe,
                _ => i == _page.Looked || i == _hovered && !_page.Ready ? Glow : OwnHudView.Trim,
            };
            OwnHudView.Border(Tiles[i], colour);
            Tiles[i].style.opacity = by == Chooser.Ally || by == Chooser.Enemy || _page.Ready && by != Chooser.Own ? 0.45f : 1f;
        }

        private void Tell(int index)
        {
            ChooseEntry entry = _page[index];
            (Name.text, About.text) = (entry.Name, entry.About);
            Title.text = entry.Title;
            Title.style.display = entry.Title.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            Strengths.text = entry.Strengths;
            Craft.text = ClaimantText.Craft(entry.Definition.Id) + (ClaimantText.NeedsNoMana(entry.Definition) ? " Needs no mana." : "");
            Against.text = ClaimantText.Against(entry.Definition.Id);
            bool pairs = entry.Definition.HasPairs;
            for (int s = 0; s < _abilities.Length; s++)
            {
                bool has = s < entry.Definition.KitCount;
                _boxes[s].style.display = has ? DisplayStyle.Flex : DisplayStyle.None;
                if (!has) continue;
                PutBox(s, pairs);
                AbilityDefinition ability = entry.Definition.Kit(s);
                _abilities[s].Picture = Picture.Of(ability.Id);
                _abilityNames[s].text = (pairs ? _twoKeys : _keys)[s] + "  " + HudText.Name(ability.Id);
                _abilityWords[s].text = AbilityText.Does(ability, 1);
            }
        }

        /// <summary>Four stand two by two; of more, what each key makes stands on the left and what two make beside it, closer together.</summary>
        private void PutBox(int slot, bool pairs)
        {
            int column = pairs ? slot / Usual : slot % 2, line = pairs ? slot % Usual : slot / 2;
            float high = pairs ? 104f : 208f;
            IStyle box = _boxes[slot].style;
            box.left = column * (RightWidth / 2f + 6f);
            box.top = 452f + line * high;
            box.height = high - 6f;
            _abilityWords[slot].style.fontSize = pairs ? 14 : 15;
        }

        private VisualElement Ability(int slot)
        {
            VisualElement box = _boxes[slot] = new VisualElement();
            box.style.position = Position.Absolute;
            box.style.width = RightWidth / 2f - 6f;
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

        private static Label Below(Label label, float gap)
        {
            label.style.marginTop = gap;
            return label;
        }
    }
}
