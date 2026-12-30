using System;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;
using static HollowCrown.View.PageParts;

namespace HollowCrown.View
{
    /// <summary>
    /// A private match's head on the page to choose on: the code friends join by, copied by a click, and the seats of both
    /// sides, the own side first, each with whom its player has chosen. A click on a free one moves there. It is not
    /// there where matches have no code.
    /// </summary>
    public sealed class SeatsStrip
    {
        private const float Width = 34f, Height = 40f, Step = 38f;
        private const string Ask = "For friends (click: copy)", End = "Click a free seat to sit there.  Escape: leave the match";
        private const string Friends = "It begins once everyone here has chosen. Friends can still join then, in place of a bot. " + End;
        private const string Alone = "It begins once you have chosen. " + End;

        private readonly VisualElement[] _seats = new VisualElement[2 * Sim.Setup.MatchFactory.MaxTeamSize];
        private readonly Image[] _pictures = new Image[2 * Sim.Setup.MatchFactory.MaxTeamSize];
        private readonly Label[] _words = new Label[2 * Sim.Setup.MatchFactory.MaxTeamSize];
        private readonly Label _own, _enemy;
        private readonly Action<string>? _copy;

        internal SeatsStrip(VisualElement page, Action<string>? copy)
        {
            _copy = copy;
            Root = At(new VisualElement { name = "seats" }, 0, 0);
            page.Add(Root);
            Code = Sized(At(new VisualElement(), 452, 8), 170, 58);
            Root.Add(Code);
            Code.Add(Over = Line(Ask, 14, Quiet));
            Code.Add(CodeText = Line("", 30, OwnHudView.Gold, bold: true));
            CodeText.style.letterSpacing = 6;
            Root.Add(_own = At(Line("Your side", 14, Quiet), 640, 8));
            Root.Add(_enemy = At(Line("Their side", 14, Quiet), 844, 8));
            for (int i = 0; i < _seats.Length; i++)
            {
                VisualElement seat = _seats[i] = Sized(OwnHudView.Box(new VisualElement(), OwnHudView.Slot, OwnHudView.Trim), Width, Height);
                seat.style.position = Position.Absolute;
                seat.style.top = 27;
                seat.style.alignItems = Align.Center;
                seat.style.justifyContent = Justify.Center;
                seat.style.overflow = Overflow.Hidden;
                _pictures[i] = Sized(At(new Image { scaleMode = ScaleMode.ScaleAndCrop, pickingMode = PickingMode.Ignore }, 0, 0), Width - 4f, Height - 4f);
                seat.Add(_pictures[i]);
                seat.Add(_words[i] = Line("", 13, Quiet));
                Root.Add(seat);
            }
            Root.Add(Hint = At(Line("", 15, Quiet), 44, 1030));
        }

        public VisualElement Root { get; }
        public VisualElement Code { get; }
        public Label Over { get; }
        public Label CodeText { get; }
        public Label Hint { get; }
        public VisualElement Seat(int index) => _seats[index];
        public Label Words(int index) => _words[index];
        public Image Picture(int index) => _pictures[index];

        /// <summary>The seat at this place of the panel, or −1.</summary>
        public int SeatAt(Vector2 at, ChoosePage page)
        {
            if (page.Code.Length == 0) return -1;
            for (int i = 0; i < page.Seats; i++) if (_seats[i].worldBound.Contains(at)) return i;
            return -1;
        }

        internal bool Click(Vector2 at, ChoosePage page, ClientSession session)
        {
            int seat = SeatAt(at, page);
            if (seat >= 0) page.Sit(seat, session);
            else if (page.Code.Length > 0 && page.Invites && Code.worldBound.Contains(at))
            {
                _copy?.Invoke(page.Code);
                Over.text = "Copied";
            }
            else return false;
            return true;
        }

        internal void Apply(ChoosePage page, ClaimantPortraits portraits, int hovered)
        {
            Root.style.display = page.Code.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            Code.style.display = page.Invites ? DisplayStyle.Flex : DisplayStyle.None;
            if (page.Code.Length == 0) return;
            string over = hovered >= 0 && hovered < page.Seats ? page.Seat(hovered).Player : "";
            Hint.text = over.Length > 0 ? over + (hovered < page.Seats / 2 ? ", on your side" : ", on their side") : page.Invites ? Friends : Alone;
            if (CodeText.text != page.Code) (CodeText.text, Over.text) = (page.Code, Ask);
            int size = page.Seats / 2;
            for (int i = 0; i < _seats.Length; i++)
            {
                _seats[i].style.display = i < page.Seats ? DisplayStyle.Flex : DisplayStyle.None;
                if (i >= page.Seats) continue;
                _seats[i].style.left = (i < size ? 640f : 844f) + i % size * Step;
                ref readonly ChooseSeat seat = ref page.Seat(i);
                Texture? picture = seat.Entry < 0 ? null : portraits.Small(page[seat.Entry].Definition.Id);
                _pictures[i].image = picture;
                _pictures[i].style.display = picture != null ? DisplayStyle.Flex : DisplayStyle.None;
                _pictures[i].style.opacity = seat.Ready ? 1f : 0.55f;
                _words[i].text = picture != null ? "" : seat.Who == Chooser.Own ? "you" : seat.Who == Chooser.Nobody ? "bot" : "...";
                OwnHudView.Border(_seats[i], seat.Who switch
                {
                    Chooser.Own => OwnHudView.Gold,
                    Chooser.Ally => SideColours.Friend,
                    Chooser.Enemy => SideColours.Foe,
                    _ => i == hovered ? Glow : OwnHudView.Trim,
                });
            }
        }
    }
}
