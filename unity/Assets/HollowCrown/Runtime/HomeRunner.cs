using HollowCrown.Client;
using HollowCrown.Net;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// The game where private matches are played (M9): the page to open or join one (<see cref="HomeView"/>), a
    /// <see cref="ClientRunner"/> for as long as the player is in one, and the page again after it: when it is over or
    /// not begun and Escape is pressed, or when the server will not have the player, and then it says why.
    /// </summary>
    public sealed class HomeRunner : MonoBehaviour
    {
        private string _host = "127.0.0.1", _seats = "";
        private int _port = LaunchOptions.DefaultPort;
        private SeatFolder? _folder;
        private InputActionMap? _map;
        private ControlsDriver? _driver;
        private Keyboard? _keyboard;
        /// <summary>The server has let the player into the match.</summary>
        private bool _inside;
        private int _frames;

        public HomePage? Page { get; private set; }
        public HomeView? View { get; private set; }
        /// <summary>The match the player is in, or asks to be; null on the page.</summary>
        public ClientRunner? Match { get; private set; }

        /// <summary>The server; before the object starts.</summary>
        /// <param name="seats">Where the seat is remembered, for the game started again; the game's own folder when null.</param>
        public void At(string host, int port, string? seats = null) => (_host, _port, _seats) = (host, port, seats ?? "");

        private void Start()
        {
            Application.runInBackground = true;
            _folder = SeatFolder.Take(_seats.Length == 0 ? Application.persistentDataPath : _seats);
            _seats = _folder.Folder;
            // The game's ear is the page's, which outlasts every match: a match finds it and makes none (SoundView).
            if (FindAnyObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
            _map = ControlBindings.CreateDefault();
            _map.Enable();
            _driver = new ControlsDriver(_map);
            Page = new HomePage(Memory());
            UIDocument document = OwnHudView.CreateDocument(transform);
            document.sortingOrder = 1; // over the match, which is made behind it
            View = new HomeView(document.rootVisualElement, Page);
        }

        private SeatMemory Memory() => SeatMemory.OfLobby(_seats, _host, _port);

        private void Update()
        {
            if (Page == null || View == null || _driver == null) return;
            Hear(Keyboard.current);
            if (Match != null) Follow(Match, Page, View);
            else if (Asked(Page, View) is MatchWish wish) Go(wish);
            View.Apply();
        }

        /// <summary>Letters come as the keyboard's layout has them, not as keys.</summary>
        private void Hear(Keyboard? keyboard)
        {
            if (keyboard == _keyboard) return;
            if (_keyboard != null) _keyboard.onTextInput -= Typed;
            _keyboard = keyboard;
            if (_keyboard != null) _keyboard.onTextInput += Typed;
        }

        private void Typed(char letter)
        {
            if (Match == null) Page?.Type(letter);
        }

        private MatchWish? Asked(HomePage page, HomeView view)
        {
            if (_keyboard != null)
            {
                if (_keyboard.backspaceKey.wasPressedThisFrame) page.Erase();
                if (_keyboard.ctrlKey.isPressed && _keyboard.vKey.wasPressedThisFrame) page.Paste(GUIUtility.systemCopyBuffer);
                if (_keyboard.enterKey.wasPressedThisFrame || _keyboard.numpadEnterKey.wasPressedThisFrame) return page.Join();
            }
            Vector2? at = PageParts.Place(view.Screen, _driver!.Pointer, Screen.width, Screen.height);
            view.Point(at);
            if (at == null || !_driver.ConfirmPressed) return null;
            MatchWish? wish = view.Click(at.Value, out bool quit);
            if (quit) Application.Quit();
            return wish;
        }

        /// <summary>Asks the server for a match, as a click on the page does.</summary>
        public void Go(MatchWish wish)
        {
            (_inside, _frames) = (false, 0);
            var holder = new GameObject("Client");
            holder.SetActive(false); // it joins when it starts
            Match = holder.AddComponent<ClientRunner>();
            Match.Join(_host, _port, wish, _seats);
            holder.SetActive(true);
        }

        private void Follow(ClientRunner match, HomePage page, HomeView view)
        {
            if (match.Connection == null) // it starts with the next frame, or cannot
            {
                if (++_frames > 5) Leave(match, "The server cannot be found: is there a network?");
                return;
            }
            ClientSession session = match.Connection.Session;
            if (session.State == ClientState.Refused) Leave(match, match.Connection.Notice.Detail);
            else if (_driver!.CancelPressed && (session.State != ClientState.Joined || session.IsOver)) Leave(match, "");
            else if (!_inside && (session.State == ClientState.Choosing || session.State == ClientState.Joined))
            {
                _inside = true;
                view.Screen.style.display = DisplayStyle.None;
                Debug.Log($"Hollow Crown: in match {RoomCode.ToText(session.Room)}");
            }
            else if (!_inside && session.Unanswered) page.Tell("No answer from the server yet, still trying. Escape: stop trying");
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
            Hear(null);
            _map?.Disable();
            _map?.Dispose();
            _map = null;
            _folder?.Dispose();
            _folder = null;
            (_driver, View, Page) = (null, null, null); // its document is a child of this object and goes with it
        }
    }
}
