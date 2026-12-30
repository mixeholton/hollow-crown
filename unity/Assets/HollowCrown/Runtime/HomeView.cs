using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using UnityEngine;
using UnityEngine.UIElements;
using static HollowCrown.View.PageParts;

namespace HollowCrown.View
{
    /// <summary>
    /// The page the game starts with where private matches are played, drawn from <see cref="HomePage"/>: a match of one's
    /// own on the left, a friend's on the right, and under them the way back to the one the game was closed in, if there
    /// is one. Clicks go by the layout last drawn, as the HUD's.
    /// </summary>
    public sealed class HomeView
    {
        private const float PlateWidth = 540f, PlateHeight = 380f, Inside = 36f;

        private readonly HomePage _page;
        private readonly VisualElement[] _bots = new VisualElement[3], _letters = new VisualElement[RoomCode.Length], _pressed;
        private readonly Label[] _botWords = new Label[3], _letterWords = new Label[RoomCode.Length];
        private readonly Label _openWords, _practiceWords, _learnWords, _joinWords;
        private int _version = -1;
        private VisualElement? _over, _drawnOver;

        /// <param name="root">The document's root.</param>
        public HomeView(VisualElement root, HomePage page)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            _page = page ?? throw new ArgumentNullException(nameof(page));
            Screen = Page(root, "home");
            Screen.Add(Across(Line("Hollow Crown", 116, OwnHudView.Gold, bold: true), 110));
            Screen.Add(Across(Line("The king is dead, and it is the household that goes to war for his throne.", 24, Quiet), 256));

            Screen.Add(Called = At(PageParts.Button(420, 46), 750, 304));
            Called.Add(CalledWords = Line("", 21, OwnHudView.Text));

            VisualElement mine = Plate(400f, "A match of your own", page.HasFriends
                ? "Against bots, or with friends: a code lets them in, and bots take the seats left over. Practice is you alone, against dummies."
                : "With bots, on this computer: four on your side and five against you. Practice is you alone, against dummies.");
            Said = mine.Q<Label>("words");
            mine.Add(At(Line("The bots", 17, Quiet), Inside, 178));
            string[] names = { "Easy", "Medium", "Hard" };
            for (int i = 0; i < _bots.Length; i++)
            {
                mine.Add(_bots[i] = At(PageParts.Button(148, 46), Inside + i * 158f, 206));
                _bots[i].Add(_botWords[i] = Line(names[i], 19, OwnHudView.Text));
            }
            mine.Add(Open = At(PageParts.Button(304, 66), Inside, 282));
            Open.Add(_openWords = Line("Open a match", 25, OwnHudView.Gold, bold: true));

            mine.Add(Practice = At(PageParts.Button(150, 66), Inside + 314f, 282));
            Practice.Add(_practiceWords = Line("Practice", 25, OwnHudView.Gold, bold: true));

            VisualElement friends = Plate(980f, "A friend's match", page.HasFriends
                ? "Type or paste the five letters your friend sees while choosing."
                : $"To play with friends you all need the address of one server. It goes into {ServerFile.Name}, beside the game; then start the game again.");
            Asked = friends.Q<Label>("words");
            for (int i = 0; i < _letters.Length; i++)
            {
                friends.Add(_letters[i] = At(PageParts.Button(80, 84), Inside + i * 96f, 172));
                _letters[i].Add(_letterWords[i] = Line("", 46, OwnHudView.Text, bold: true));
            }
            friends.Add(Join = At(PageParts.Button(464, 66), Inside, 282));
            Join.Add(_joinWords = Line("Join", 25, OwnHudView.Gold, bold: true));

            Screen.Add(Return = At(PageParts.Button(620, 66), 650, 798));
            Return.Add(ReturnWords = Line("", 25, OwnHudView.Gold, bold: true));
            Screen.Add(Message = Across(Line("", 24, Glow), 900));
            Screen.Add(Stop = Across(Line("Escape: stop trying", 19, Quiet), 938));
            Screen.Add(Quit = At(PageParts.Button(220, 54), 1656, 990));
            Quit.Add(Line("Leave the game", 19, OwnHudView.Text));
            Screen.Add(Matches = At(PageParts.Button(220, 54), 44, 990));
            Matches.Add(Line("Your matches", 19, OwnHudView.Text));
            Screen.Add(Settings = At(PageParts.Button(220, 54), 280, 990));
            Settings.Add(Line("Settings", 19, OwnHudView.Text));
            Screen.Add(Credits = At(PageParts.Button(220, 54), 516, 990));
            Credits.Add(Line("Credits", 19, OwnHudView.Text));
            Screen.Add(Learn = At(PageParts.Button(400, 54), 760, 990));
            Learn.Add(_learnWords = Line("First time here? Play the tutorial", 21, OwnHudView.Gold, bold: true));
            Screen.Add(Report = At(PageParts.Button(460, 54), 1178, 990));
            Report.Add(Line("Show the report", 19, OwnHudView.Text));
            _pressed = new[] { Called, Open, Practice, Learn, Join, Quit, Matches, Settings, Credits, _bots[0], _bots[1], _bots[2] };
        }

        public VisualElement Screen { get; }
        /// <summary>What the others call the player: a click, and it is typed.</summary>
        public VisualElement Called { get; }
        public Label CalledWords { get; }
        /// <summary>What a match of one's own is.</summary>
        public Label Said { get; }
        /// <summary>What it takes to join a friend's.</summary>
        public Label Asked { get; }
        public VisualElement Open { get; }
        public VisualElement Practice { get; }
        /// <summary>To the tutorial.</summary>
        public VisualElement Learn { get; }
        public VisualElement Join { get; }
        public VisualElement Return { get; }
        public Label ReturnWords { get; }
        public Label Message { get; }
        /// <summary>How to end the waiting; there only while the page waits.</summary>
        public Label Stop { get; }
        public VisualElement Quit { get; }
        /// <summary>To the matches one has played (<see cref="MatchesView"/>), which the page's owner opens.</summary>
        public VisualElement Matches { get; }
        /// <summary>To how the game is set, which the page's owner opens too.</summary>
        public VisualElement Settings { get; }
        /// <summary>To what others made (<see cref="CreditsView"/>), which the page's owner opens as well.</summary>
        public VisualElement Credits { get; }
        /// <summary>To what the game wrote down when it went wrong; there only when there is something new.</summary>
        public VisualElement Report { get; }
        public VisualElement Bots(BotTier tier) => _bots[(int)tier];
        public VisualElement LetterBox(int index) => _letters[index];
        public Label Letter(int index) => _letterWords[index];

        /// <summary>The pointer rests here: what can be pressed there lights up.</summary>
        public void Point(Vector2? at) => _over = at is Vector2 place ? At(place) : null;

        /// <summary>What a click here asks for; <paramref name="quit"/> when it is to leave the game.</summary>
        public MatchWish? Click(Vector2 at, out bool quit)
        {
            VisualElement? on = At(at);
            quit = on == Quit;
            if (on == Called) _page.Rename();
            else _page.Named();
            if (on == Open) return _page.Open();
            if (on == Practice) return _page.Practise();
            if (on == Learn) return _page.Learn();
            if (on == Join) return _page.Join();
            if (on == Return) return _page.Return();
            int tier = on == null ? -1 : Array.IndexOf(_bots, on);
            if (tier >= 0) _page.Ask((BotTier)tier);
            return null;
        }

        private VisualElement? At(Vector2 place)
        {
            foreach (VisualElement box in _pressed) if (box.worldBound.Contains(place)) return box;
            if (_page.HasReport && Report.worldBound.Contains(place)) return Report;
            return _page.Left.Length > 0 && Return.worldBound.Contains(place) ? Return : null;
        }

        /// <summary>Draws the page as it stands; nothing when nothing has changed.</summary>
        public void Apply()
        {
            if (_version == _page.Version && _drawnOver == _over) return;
            (_version, _drawnOver) = (_page.Version, _over);
            CalledWords.text = _page.IsNaming ? _page.Name + "_" : _page.Name.Length > 0 ? "Your name: " + _page.Name : "Click to type your name";
            CalledWords.style.color = _page.IsNaming || _page.Name.Length == 0 ? OwnHudView.Gold : OwnHudView.Text;
            OwnHudView.Border(Called, _page.IsNaming || Called == _over ? Glow : OwnHudView.Trim);
            for (int i = 0; i < _bots.Length; i++)
            {
                bool chosen = i == (int)_page.Bots;
                OwnHudView.Border(_bots[i], chosen ? OwnHudView.Gold : _bots[i] == _over ? Glow : OwnHudView.Trim);
                _botWords[i].style.color = chosen ? OwnHudView.Gold : OwnHudView.Text;
            }
            for (int i = 0; i < _letters.Length; i++)
            {
                _letterWords[i].text = i < _page.Code.Length ? _page.Code.Substring(i, 1) : "";
                OwnHudView.Border(_letters[i], i == _page.Code.Length && _page.HasFriends && !_page.Waits && !_page.IsNaming ? Glow : OwnHudView.Trim); // the next one goes there
            }
            Show(Open, _openWords, !_page.Waits);
            Show(Practice, _practiceWords, !_page.Waits);
            Show(Learn, _learnWords, !_page.Waits);
            Show(Join, _joinWords, _page.MayJoin);
            Show(Return, ReturnWords, _page.MayReturn);
            Return.style.display = _page.Left.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            ReturnWords.text = "Back to your match " + _page.Left;
            OwnHudView.Border(Quit, Quit == _over ? Glow : OwnHudView.Trim);
            OwnHudView.Border(Matches, Matches == _over ? Glow : OwnHudView.Trim);
            OwnHudView.Border(Settings, Settings == _over ? Glow : OwnHudView.Trim);
            OwnHudView.Border(Credits, Credits == _over ? Glow : OwnHudView.Trim);
            OwnHudView.Border(Report, Report == _over ? Glow : OwnHudView.Gold);
            Report.style.display = _page.HasReport ? DisplayStyle.Flex : DisplayStyle.None;
            Message.text = _page.Message;
            Stop.style.display = _page.Waits ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private void Show(VisualElement button, Label words, bool may)
        {
            OwnHudView.Border(button, !may ? OwnHudView.Trim : button == _over ? Glow : OwnHudView.Gold);
            words.style.color = may ? OwnHudView.Gold : Quiet;
        }

        private VisualElement Plate(float left, string head, string words)
        {
            VisualElement plate = Sized(PageParts.At(HudOrnaments.Plate(new VisualElement(), OwnHudView.Trim), left, 366), PlateWidth, PlateHeight);
            plate.Add(PageParts.At(Line(head, 32, OwnHudView.Gold, bold: true), Inside, 34));
            Label said = PageParts.At(Words(words, 19, OwnHudView.Text), Inside, 84);
            said.name = "words";
            said.style.width = PlateWidth - 2f * Inside;
            plate.Add(said);
            Screen.Add(plate);
            return plate;
        }

        private static T At<T>(T element, float left, float top) where T : VisualElement => PageParts.At(element, left, top);

        /// <summary>In the middle of the page's width.</summary>
        private static Label Across(Label label, float top)
        {
            label.style.position = Position.Absolute;
            label.style.left = label.style.right = 44;
            label.style.top = top;
            label.style.unityTextAlign = TextAnchor.UpperCenter;
            return label;
        }
    }
}
