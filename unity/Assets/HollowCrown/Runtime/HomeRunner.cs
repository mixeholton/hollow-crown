using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Server;
using HollowCrown.Sim.Setup;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// The game where private matches are played (M9): the page to open or join one (<see cref="HomeView"/>), a
    /// <see cref="ClientRunner"/> for as long as the player is in one, and the page again after it: when it is over or
    /// not begun and Escape is pressed, or when the server will not have the player, and then it says why. From the page
    /// one also comes to the matches one has played (<see cref="MatchesView"/>), and to look at one again; so does the page at a match's end.
    /// Started by a player it brings a server of its own (<see cref="OwnServer"/>): practice and the tutorial are played on that,
    /// and matches too where there is no server for friends.
    /// </summary>
    public sealed class HomeRunner : MonoBehaviour
    {
        private string _seats = "", _shelf = "", _wrong = "";
        /// <summary>Where friends meet, if anywhere, and where the last match was asked for.</summary>
        private (string Host, int Port)? _friends = ("127.0.0.1", LaunchOptions.DefaultPort);
        private (string Host, int Port) _last = ("127.0.0.1", LaunchOptions.DefaultPort);
        /// <summary>What one plays alone is played on the game's own server.</summary>
        private bool _alone;
        private SeatFolder? _folder;
        private InputActionMap? _map;
        private ControlsDriver? _driver;
        private Keyboard? _keyboard;
        private LetterEar? _ear;
        /// <summary>The server has let the player into the match.</summary>
        private bool _inside;
        private int _frames;
        private GameContent? _content;
        private bool _watches;

        public HomePage? Page { get; private set; }
        public HomeView? View { get; private set; }
        /// <summary>The matches one has played, while one looks at them; null else.</summary>
        public MatchesPage? Played { get; private set; }
        public MatchesView? List { get; private set; }
        /// <summary>What others made, while one looks at it; null else.</summary>
        public CreditsView? Credits { get; private set; }
        /// <summary>The match the player is in, or asks to be; null on the page.</summary>
        public ClientRunner? Match { get; private set; }

        /// <summary>How the player has the game: set before the object starts, or else read from its folder.</summary>
        public GameSettings? Settings { get; set; }
        /// <summary>The settings over the page.</summary>
        public SettingsDoor? Door { get; private set; }

        /// <summary>What went wrong before, for the page to tell of; set before the object starts, or null.</summary>
        public Reports? Reports { get; set; }
        /// <summary>Shows the player a folder.</summary>
        public System.Action<string> ShowFolder { get; set; } = ErrorWatch.ShowFolder;

        /// <summary>The server; before the object starts.</summary>
        /// <param name="seats">Where the seat is remembered, for the game started again; the game's own folder when null.</param>
        public void At(string host, int port, string? seats = null) => (_friends, _last, _seats) = ((host, port), (host, port), seats ?? "");

        /// <summary>The game as a player starts it, with a server of its own; before the object starts.</summary>
        /// <param name="friends">Where friends meet; null for nowhere yet.</param>
        /// <param name="wrong">What is wrong with that, for the player.</param>
        public void Alone((string Host, int Port)? friends, string wrong = "", string? seats = null) =>
            (_alone, _friends, _last, _wrong, _seats) = (true, friends, friends ?? (OwnServer.Host, 0), wrong, seats ?? "");

        /// <summary>The game's own server, from the first match on it; null before.</summary>
        public OwnServer? Own { get; private set; }

        private void Start()
        {
            Application.runInBackground = true;
            string own = _seats.Length == 0 ? Application.persistentDataPath : _seats;
            _shelf = System.IO.Path.Combine(own, MatchShelf.Name); // one for all copies of the game
            Settings ??= GameSettings.Load(own);
            ScreenSettings.Apply(Settings);
            Door = new SettingsDoor(transform, Settings);
            _folder = SeatFolder.Take(own);
            _seats = _folder.Folder;
            // The game's ear is the page's, which outlasts every match: a match finds it and makes none (SoundView).
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            _map = ControlBindings.CreateDefault();
            _map.Enable();
            _driver = new ControlsDriver(_map);
            Page = new HomePage(Memory(), _friends != null, Settings.Name);
            Page.Tell(_wrong);
            if (Reports != null) Tell(Reports, Page);
            UIDocument document = OwnHudView.CreateDocument(transform);
            document.sortingOrder = 1; // over the match, which is made behind it
            View = new HomeView(document.rootVisualElement, Page);
        }

        private void Tell(Reports reports, HomePage page)
        {
            reports.Where = () => ErrorWatch.Tell(Match);
            if (!reports.HasNew) return;
            page.Report();
            Debug.Log("Hollow Crown: there is a report to look at");
        }

        private SeatMemory Memory() => SeatMemory.OfLobby(_seats, _last.Host, _last.Port);

        private void Update()
        {
            if (Page == null || View == null || _driver == null) return;
            _keyboard = (_ear ??= new LetterEar(Typed)).Follow(Keyboard.current);
            if (Match != null) Follow(Match, Page, View);
            else if (Door!.IsOpen)
            {
                if (Door.Frame(_keyboard, Mouse.current, Screen.width, Screen.height)) Page.Tell(Settings!.Unkept ? SettingsPage.Unkept : "");
            }
            else if (List != null) Look(List);
            else if (Credits != null) Read(Credits);
            else if (Asked(Page, View) is MatchWish wish) Go(wish);
            if (!Page.IsNaming && Page.Name != Settings!.Name)
            {
                Settings.Name = Page.Name;
                Settings.Save(); // if it cannot be, it holds until the game is closed
            }
            View.Apply();
        }

        private void Typed(char letter)
        {
            if (Match == null && List == null && Credits == null && Door is { IsOpen: false }) Page?.Type(letter);
        }

        private MatchWish? Asked(HomePage page, HomeView view)
        {
            if (_keyboard != null)
            {
                if (_keyboard.backspaceKey.wasPressedThisFrame) page.Erase();
                if (_keyboard.ctrlKey.isPressed && _keyboard.vKey.wasPressedThisFrame) page.Paste(GUIUtility.systemCopyBuffer);
                if (_keyboard.enterKey.wasPressedThisFrame || _keyboard.numpadEnterKey.wasPressedThisFrame)
                {
                    if (!page.IsNaming) return page.Join();
                    page.Named();
                }
            }
            if (_driver!.CancelPressed) page.Named();
            Vector2? at = PageParts.Place(view.Screen, _driver!.Pointer, Screen.width, Screen.height);
            view.Point(at);
            if (at == null || !_driver.ConfirmPressed) return null;
            MatchWish? wish = view.Click(at.Value, out bool quit);
            if (quit) Application.Quit();
            if (view.Report.worldBound.Contains(at.Value) && page.TakeReport())
            {
                Reports!.Look();
                ShowFolder(Reports.Folder);
            }
            if (view.Matches.worldBound.Contains(at.Value)) OpenList();
            if (view.Settings.worldBound.Contains(at.Value) && !page.Waits) Door!.Open();
            if (view.Credits.worldBound.Contains(at.Value)) OpenCredits();
            return wish;
        }

        /// <summary>Asks the server for a match, as a click on the page does.</summary>
        public void Go(MatchWish wish)
        {
            // A seat to come back to is where it was; else friends meet on their server, and who is alone plays here.
            bool own = _friends == null || _alone && (wish.Token != 0 ? _last != _friends : wish.Practice);
            _last = own ? (OwnServer.Host, Serve().Port) : _friends!.Value;
            Begin(match =>
            {
                match.Join(_last.Host, _last.Port, wish, _seats, _shelf);
                match.Invites = !own;
            });
        }

        /// <summary>The game's own server: begun when it is first needed, and begun again if it broke off.</summary>
        private OwnServer Serve()
        {
            if (Own is { IsRunning: true }) return Own;
            Own?.Dispose();
            string folder = ContentSource.Folder;
            return Own = new OwnServer(() => ContentSource.Load(folder), what => Debug.Log($"Hollow Crown: own server, {what}"), Debug.LogException);
        }

        private void Begin(System.Action<ClientRunner> how)
        {
            (_inside, _frames, _watches) = (false, 0, false);
            var holder = new GameObject("Client");
            holder.SetActive(false); // it joins when it starts
            Match = holder.AddComponent<ClientRunner>();
            Match.Settings = Settings;
            how(Match);
            holder.SetActive(true);
        }

        // ---------------- The matches one has played ----------------

        public void OpenList()
        {
            if (List != null || Page!.Waits) return;
            Played = new MatchesPage(new MatchShelf(_shelf), _content ??= ContentSource.Load());
            List = new MatchesView(View!.Screen, Played);
        }

        private void Look(MatchesView list)
        {
            Vector2? at = PageParts.Place(View!.Screen, _driver!.Pointer, Screen.width, Screen.height);
            list.Point(at);
            bool back = false;
            Film? film = at != null && _driver.ConfirmPressed ? list.Click(at.Value, out back) : null;
            list.Apply();
            if (film != null) Show(film);
            else if (back || _driver.CancelPressed) CloseList();
        }

        private void CloseList()
        {
            List?.Screen.RemoveFromHierarchy();
            (List, Played) = (null, null);
        }

        // ---------------- What others made ----------------

        public void OpenCredits()
        {
            if (Credits == null && !Page!.Waits) Credits = new CreditsView(View!.Screen, new CreditsPage(ContentSource.Licences));
        }

        private void Read(CreditsView credits)
        {
            Vector2? at = PageParts.Place(View!.Screen, _driver!.Pointer, Screen.width, Screen.height);
            credits.Point(at);
            credits.Roll(Mouse.current?.scroll.ReadValue().y ?? 0f);
            bool back = at != null && _driver.ConfirmPressed && credits.Click(at.Value);
            credits.Apply();
            if (!back && !_driver.CancelPressed) return;
            credits.Screen.RemoveFromHierarchy();
            Credits = null;
        }

        /// <summary>A match that was played, over the page until Escape.</summary>
        public void Show(Film film)
        {
            Begin(match => match.Watch(film));
            _watches = true;
            View!.Screen.style.display = DisplayStyle.None;
        }

        /// <summary>From the page at the end of a match straight to looking at it, and after that to the page to start on.</summary>
        private void Again(ClientConnection played)
        {
            var page = new MatchesPage(new MatchShelf(_shelf), _content ??= ContentSource.Load());
            Film? film = page.Open(played.Kept!, played.Session.Team, played.Session.Pick);
            Leave(Match!, page.Message);
            if (film != null) Show(film);
        }

        private void Follow(ClientRunner match, HomePage page, HomeView view)
        {
            if (match.Connection == null) // it starts with the next frame, or cannot
            {
                if (++_frames > 5) Leave(match, $"{ClientNotice.Broken.Title}. {ClientNotice.Broken.Detail}");
                return;
            }
            if (_watches)
            {
                if (_driver!.CancelPressed && match is { Shop: { Shown: false }, Menu: { IsSetting: false } }) Leave(match, "");
                return;
            }
            ClientSession session = match.Connection.Session;
            if (match.Menu is { Leaves: true }) Leave(match, "");
            else if (match.Menu is { Watches: true }) Again(match.Connection);
            else if (session.State == ClientState.Refused) Leave(match, match.Connection.Notice.Detail);
            else if (_driver!.CancelPressed && match.Menu is { IsSetting: false } && (!_inside || session.State == ClientState.Choosing || match.Menu is { Report: { IsOpen: true } })) Leave(match, "");
            else if (!_inside && (session.State == ClientState.Choosing || session.State == ClientState.Joined))
            {
                _inside = true;
                view.Screen.style.display = DisplayStyle.None;
                Debug.Log($"Hollow Crown: in match {RoomCode.ToText(session.Room)}");
            }
            else if (!_inside && session.Unanswered) page.Tell(match.Connection.Notice.Detail);
        }

        private void Leave(ClientRunner match, string message)
        {
            match.gameObject.SetActive(false);
            Destroy(match.gameObject);
            Match = null;
            Page!.Back(Memory(), message);
            View!.Screen.style.display = DisplayStyle.Flex;
        }

        private void OnDestroy()
        {
            _ear?.Dispose();
            _map?.Disable();
            _map?.Dispose();
            _map = null;
            Door?.Dispose();
            _folder?.Dispose();
            _folder = null;
            Own?.Dispose();
            Own = null;
            (_driver, View, Page) = (null, null, null); // its document is a child of this object and goes with it
        }
    }
}
