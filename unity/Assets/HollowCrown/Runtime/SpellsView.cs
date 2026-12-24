using System;
using System.Globalization;
using HollowCrown.Client;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Spells;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// The shop's middle window, drawn from <see cref="OwnSpells"/>: the five roles, the player's own edged in gold, and under
    /// them the shelf of the hunt, which is sold to one of them alone; the two places for spells with their keys, the one the
    /// next goes to in candlelight; every spell there is, those held edged in gold and those that suit the player's role
    /// marked; and at its foot what the one under the pointer does. Roles and spells cost nothing and are changed only where the shop is
    /// open. Part of <see cref="ShopView"/>; clicks are <see cref="HudInput"/>'s.
    /// </summary>
    public sealed class SpellsView
    {
        public const int Columns = 2;
        private const float CardWidth = 158f, CardHeight = 46f, Gap = 6f, PictureSize = 40f, RoleWidth = 61f;
        private const int ToldRole = 1000;

        private readonly VisualElement[] _cards;
        private readonly Label[] _marks;
        private readonly VisualElement[] _places = new VisualElement[SpellCatalogue.Places];
        private readonly PictureElement[] _pictures = new PictureElement[SpellCatalogue.Places];
        private readonly Label[] _names = new Label[SpellCatalogue.Places];
        private readonly VisualElement[] _roles = new VisualElement[ClaimantCatalogue.Roles];
        private int _shown = int.MinValue, _shownOpen = -1, _told = -1, _toldVersion = -1;

        internal SpellsView(VisualElement screen, OwnSpells spells, InputActionMap keys, float left)
        {
            Window = HudOrnaments.Plate(new VisualElement { name = "spells" }, OwnHudView.Trim);
            Window.style.position = Position.Absolute;
            Window.style.left = left;
            Window.style.top = 92;
            Window.style.width = Columns * (CardWidth + Gap) + 32f;
            Window.style.paddingLeft = Window.style.paddingTop = Window.style.paddingBottom = 12;
            Window.style.display = DisplayStyle.None;
            screen.Add(Window);

            Window.Add(Line("Your role", 20, OwnHudView.Gold, bold: true));
            VisualElement roles = Row();
            roles.style.marginTop = 4;
            Window.Add(roles);
            for (int r = 0; r < _roles.Length; r++)
            {
                Label role = OwnHudView.Box(Line(HudText.Role((ClaimantRole)r), 13, OwnHudView.Text), OwnHudView.Slot, OwnHudView.Trim);
                role.style.width = RoleWidth;
                role.style.height = 28;
                role.style.marginRight = 4;
                role.style.unityTextAlign = TextAnchor.MiddleCenter;
                roles.Add(_roles[r] = role);
            }
            Window.Add(Hunt = new VisualElement());
            Hunt.style.marginTop = 4;
            Hunt.style.marginBottom = 4;
            Window.Add(Line("Spells", 20, OwnHudView.Gold, bold: true));
            Window.Add(Note = Line("", 14, OwnHudView.Text));
            VisualElement places = Row();
            places.style.marginTop = 6;
            places.style.marginBottom = 8;
            Window.Add(places);
            for (int p = 0; p < _places.Length; p++)
            {
                (_places[p], _pictures[p], _names[p]) = Card();
                Label key = Line(keys.FindAction(ControlBindings.Ability(SpellCatalogue.FirstSlot + p), true).GetBindingDisplayString(), 15, OwnHudView.Text, bold: true);
                key.style.position = Position.Absolute;
                key.style.right = 6;
                key.style.top = 22;
                _places[p].Add(key);
                places.Add(_places[p]);
            }
            VisualElement shelf = Row();
            Window.Add(shelf);
            _cards = new VisualElement[spells.Count];
            _marks = new Label[spells.Count];
            for (int i = 0; i < _cards.Length; i++)
            {
                (VisualElement card, PictureElement picture, Label name) = Card();
                picture.Picture = Picture.Of(spells[i].Id);
                name.text = HudText.Name(spells[i].Id);
                Label mark = _marks[i] = Line("", 12, ShopView.Begins);
                mark.style.position = Position.Absolute;
                mark.style.left = PictureSize + 6f;
                mark.style.top = 23;
                card.Add(mark);
                shelf.Add(_cards[i] = card);
            }
            Title = Line("", 17, OwnHudView.Gold, bold: true);
            Title.style.marginTop = 6;
            Window.Add(Title);
            Words = Line("", 13, OwnHudView.Text);
            Words.style.whiteSpace = WhiteSpace.Normal;
            Words.style.width = Columns * (CardWidth + Gap);
            Words.style.height = 148;
            Window.Add(Words);
        }

        public VisualElement Window { get; }
        /// <summary>Where the shelf of the hunt stands; <see cref="ShopView"/> fills it.</summary>
        internal VisualElement Hunt { get; }
        public VisualElement Role(ClaimantRole role) => _roles[(int)role];
        public Label Note { get; }
        /// <summary>The spell the pointer rested on last, and what it does.</summary>
        public Label Title { get; }
        public Label Words { get; }
        public VisualElement Card(int spell) => _cards[spell];
        /// <summary>"for you" on those that suit the role, and which key it is on for those held.</summary>
        public Label Mark(int spell) => _marks[spell];
        public VisualElement Place(int place) => _places[place];
        public Label NameAt(int place) => _names[place];

        internal void Show(bool shown) => Window.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>The spell at this place of the panel, or −1.</summary>
        internal int SpellAt(Vector2 at) => Find(_cards, at);

        /// <summary>Which of the two places is at this place of the panel, or −1.</summary>
        internal int PlaceAt(Vector2 at) => Find(_places, at);

        /// <summary>The role at this place of the panel, or −1.</summary>
        internal int RoleAt(Vector2 at) => Find(_roles, at);

        private static int Find(VisualElement[] among, Vector2 at)
        {
            for (int i = 0; i < among.Length; i++) if (among[i].worldBound.Contains(at)) return i;
            return -1;
        }

        internal void Point(Vector2 at, OwnHud hud)
        {
            int spell = SpellAt(at), place = spell >= 0 ? -1 : PlaceAt(at);
            if (place >= 0) spell = hud.Spells.Held(place);
            if (spell >= 0) Tell(spell, hud);
            else if (RoleAt(at) is int role && role >= 0) TellRole((ClaimantRole)role, hud);
        }

        private void TellRole(ClaimantRole role, OwnHud hud)
        {
            int version = hud.Shop.HoldsHunt ? 1 : 0;
            if (_told == ToldRole + (int)role && version == _toldVersion) return;
            (_told, _toldVersion) = (ToldRole + (int)role, version);
            Title.text = HudText.Role(role);
            Words.text = HudText.Duty(role) + "\nAny of a team may take it, two as well as one." + (version == 0 ? "" : "\nTo take another role, sell what you hold of the hunt first.");
        }

        private void Tell(int spell, OwnHud hud)
        {
            int version = hud.StatsVersion * 32 + hud.Level;
            if (spell == _told && version == _toldVersion) return;
            (_told, _toldVersion) = (spell, version);
            AbilityDefinition ability = hud.Spells[spell];
            Title.text = HudText.Name(ability.Id);
            Words.text = AbilityText.Of(ability, Math.Min(ability.MaxRank, SpellCatalogue.RankAt(hud.Level)), hud.Stats);
        }

        internal void Apply(OwnHud hud)
        {
            int open = hud.Shop.IsOpen ? 1 : 0;
            if (open != _shownOpen)
            {
                _shownOpen = open;
                Note.text = open == 1 ? "Click a place, then a spell. They are free." : "Change them at your fountain, or while fallen.";
            }
            OwnSpells spells = hud.Spells;
            if (_told < 0 && hud.IsShown && spells.Count > 0) Tell(Math.Max(0, FirstAdvised(spells)), hud);
            if (spells.Version == _shown) return;
            _shown = spells.Version;
            for (int r = 0; r < _roles.Length; r++)
            {
                bool own = spells.Role == (ClaimantRole)r;
                OwnHudView.Border(_roles[r], own ? OwnHudView.Gold : OwnHudView.Trim);
                _roles[r].style.opacity = own || spells.MayServe ? 1f : 0.45f;
            }
            for (int p = 0; p < _places.Length; p++)
            {
                int held = spells.Held(p);
                _pictures[p].Picture = held < 0 ? null : Picture.Of(spells[held].Id);
                _names[p].text = held < 0 ? "Empty" : HudText.Name(spells[held].Id);
                OwnHudView.Border(_places[p], p == spells.Place ? ShopView.Begins : OwnHudView.Trim);
            }
            for (int i = 0; i < _cards.Length; i++)
            {
                int place = spells.PlaceOf(i);
                OwnHudView.Border(_cards[i], place >= 0 ? OwnHudView.Gold : OwnHudView.Trim);
                _marks[i].text = place >= 0 ? "held, place " + (place + 1).ToString(CultureInfo.InvariantCulture) : spells.IsAdvised(i) ? "for your role" : "";
            }
        }

        private static int FirstAdvised(OwnSpells spells)
        {
            for (int i = 0; i < spells.Count; i++) if (spells.IsAdvised(i)) return i;
            return -1;
        }

        private static (VisualElement, PictureElement, Label) Card()
        {
            VisualElement card = OwnHudView.Box(new VisualElement(), OwnHudView.Slot, OwnHudView.Trim);
            card.style.width = CardWidth;
            card.style.height = CardHeight;
            card.style.marginRight = Gap;
            card.style.marginBottom = 4;
            var picture = new PictureElement();
            picture.style.position = Position.Absolute;
            picture.style.left = picture.style.top = 1;
            picture.style.width = picture.style.height = PictureSize;
            card.Add(picture);
            Label name = Line("", 14, OwnHudView.Text);
            name.style.position = Position.Absolute;
            name.style.left = PictureSize + 6f;
            name.style.top = 3;
            card.Add(name);
            return (card, picture, name);
        }

        private static Label Line(string text, int size, Color colour, bool bold = false)
        {
            var label = new Label(text);
            label.style.fontSize = size;
            label.style.color = colour;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            return label;
        }

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.flexWrap = Wrap.Wrap;
            return row;
        }
    }
}
