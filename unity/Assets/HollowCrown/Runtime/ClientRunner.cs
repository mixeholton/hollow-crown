using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace HollowCrown.View
{
    /// <summary>
    /// Joins a match server when the scene starts, runs the client every frame and draws it all. The player's input goes
    /// first, against the scene as last drawn (what the player saw when clicking), so it leaves with this frame's message.
    /// The pointer is kept in the window, so its edges pan. It runs on in the background: a client that stood still would
    /// lose its connection within seconds. In a private match the server may give a seat on the other side than was asked
    /// for: then all of it is made anew, as that side sees it. A match that was played can be looked at again (<see cref="Watch"/>):
    /// then nothing is ordered, and each jump makes anew what shows the match, but not the place it is played in.
    /// </summary>
    public sealed class ClientRunner : MonoBehaviour
    {
        [SerializeField] private string _host = "127.0.0.1";
        [SerializeField] private int _port = 7770;
        [SerializeField] private TeamId _team = TeamId.Team1;
        [SerializeField] private int _pick;
        /// <summary>The camera the pointer looks through; the main camera when unset.</summary>
        [SerializeField] private Camera? _camera;

        private InputActionMap? _map;
        private string? _seats, _shelf;
        private Film? _film;
        private FilmView? _filmView;
        private MatchWish? _wish;
        private MapView? _grounds;
        /// <summary>The grounds' materials as the scene has them, before a side saw them its way.</summary>
        private GreyboxMaterials? _plain;
        private UIDocument? _document;
        private FirstSights? _sights;
        private bool _lock;

        public ClientConnection? Connection { get; private set; }
        public StructuresView? Structures { get; private set; }
        public UnitViews? Views { get; private set; }
        public FieldView? Field { get; private set; }
        public CastGroundView? Casts { get; private set; }
        public JourneysView? Journeys { get; private set; }
        public HitNumbersView? Numbers { get; private set; }
        public MoteView? Motes { get; private set; }
        private MoteScene? _motes;
        public ClientControls? Controls { get; private set; }
        public ClickMarkerView? Marker { get; private set; }
        public AimView? Aim { get; private set; }
        public MeantView? Meant { get; private set; }
        public CrownView? Crown { get; private set; }
        public PassagesView? Passages { get; private set; }
        public TowersView? Towers { get; private set; }
        public BeatView? Beat { get; private set; }
        public ArcsView? Arcs { get; private set; }
        public DangerView? Danger { get; private set; }
        public GreyedWorld? Grey { get; private set; }
        public DarkWorld? Dark { get; private set; }
        public OwnHudView? Hud { get; private set; }
        public HudSize? Size { get; private set; }
        public ShopView? Shop { get; private set; }
        public PracticeView? Practice { get; private set; }
        public LessonsView? Lessons { get; private set; }
        public UnitBarsView? Bars { get; private set; }
        public MarksView? Marks { get; private set; }
        public MiniMapView? Map { get; private set; }
        public PingsView? Pings { get; private set; }
        public TimersView? Timers { get; private set; }
        public ScoreView? Score { get; private set; }
        public EventsView? Events { get; private set; }
        public RecapView? Recap { get; private set; }
        public NoticeView? Notice { get; private set; }
        private MatchSound? _heard;
        public SoundView? Sound => _heard?.View;
        private readonly MusicScene _music = new MusicScene();
        private HudInput? _hudInput;
        private GameContent? _content;
        private GreyboxMaterials? _materials;
        private VisualElement? _root;
        private ClaimantPortraits? _portraits;
        /// <summary>The page a Claimant is chosen on, and what stands on it: there while the match gathers, null without.</summary>
        public ChooseView? Choose { get; private set; }
        public ChoosePage? Page { get; private set; }
        /// <summary>Null without a camera in the scene.</summary>
        public PlayerCamera? View { get; private set; }

        /// <summary>Told what each frame's time goes to while somebody measures it (<see cref="FrameMeasure"/>); null in play.</summary>
        public FrameCosts? Costs { get; set; }

        /// <summary>Another server or seat than the scene's; before the object starts.</summary>
        /// <param name="seats">Where the seat is remembered, for the game started again; the game's own folder when null.</param>
        /// <param name="shelf">Where the match is kept once it is over; with the seats when null.</param>
        public void Join(string host, int port, TeamId team, int pick, string? seats = null, string? shelf = null)
        {
            if (Connection != null) throw new System.InvalidOperationException("it has joined already");
            (_host, _port, _team, _pick, _seats, _shelf) = (host, port, team, pick, seats, shelf);
        }

        /// <summary>No match, but one that was played; before the object starts. Its tape ends with this object.</summary>
        public void Watch(Film film)
        {
            if (Connection != null) throw new System.InvalidOperationException("it has joined already");
            (_film, _team) = (film, film.Session.Team);
        }

        /// <summary>How the player has the game: set before the object starts, or else read from beside the seats.</summary>
        public GameSettings? Settings { get; set; }
        /// <summary>The settings over the match, which Escape opens, and the page at its end.</summary>
        public MatchMenu? Menu { get; private set; }

        /// <summary>The buttons under a film; null in a match.</summary>
        public FilmDeck? Deck { get; private set; }

        /// <summary>The match has a code that lets friends in.</summary>
        public bool Invites { get; set; } = true;

        /// <summary>A private match on a server of those; before the object starts.</summary>
        public void Join(string host, int port, MatchWish wish, string? seats = null, string? shelf = null)
        {
            Join(host, port, TeamId.Team1, 0, seats, shelf);
            _wish = wish;
        }

        private void Start()
        {
            Application.runInBackground = true;
            _content = ContentSource.Load();
            string seats = _seats ?? Application.persistentDataPath;
            Settings ??= GameSettings.Load(seats);
            Connection = _film != null ? new ClientConnection(_content, _film)
                : new ClientConnection(_content, _host, _port, _team, _pick, seats, _wish, _shelf ?? System.IO.Path.Combine(seats, MatchShelf.Name), Settings.Called);
            ScreenSettings.Apply(Settings);
            Build(Connection, _content);
            Menu = new MatchMenu(transform, Settings, home: _wish != null, film: _film != null);
            if (_film == null) return;
            Deck = new FilmDeck(_content, _film);
            UIDocument bar = OwnHudView.CreateDocument(transform);
            bar.sortingOrder = 1; // over the match's, which is made anew at each jump
            _filmView = new FilmView(bar.rootVisualElement, Deck);
        }

        /// <summary>Everything drawn and heard, as the player's side has it.</summary>
        private void Build(ClientConnection connection, GameContent content)
        {
            if (Views == null) Stage(content, connection.Scene.Looks);
            GreyboxMaterials materials = _materials!;
            Field = new FieldView(transform, materials);
            Casts = new CastGroundView(transform, materials, connection.Looks);
            _motes = new MoteScene(connection.Looks);
            Motes = new MoteView(transform);
            _map = ControlBindings.CreateDefault(Settings);
            _map.Enable();
            Controls = new ClientControls(connection.Kits, new ControlsDriver(_map), Settings);
            Marker = new ClickMarkerView(transform);
            Aim = new AimView(transform);
            Beat = new BeatView(transform);
            Towers = new TowersView(transform, materials, _team);
            Arcs = new ArcsView(transform, materials);
            Meant = new MeantView(transform, materials);
            Grey = new GreyedWorld();
            Dark = new DarkWorld(content.Map, connection.Link.Fog);
            Crown = new CrownView(transform);
            _document = OwnHudView.CreateDocument(transform);
            VisualElement root = _root = _document.rootVisualElement;
            Hud = new OwnHudView(root, _map);
            Shop = new ShopView(Hud.Screen, connection.Link.Hud, _map);
            Practice = new PracticeView(Hud.Screen, _map);
            Bars = new UnitBarsView(Hud.Screen);
            Marks = new MarksView(Bars);
            Numbers = new HitNumbersView(Hud.Screen);
            Map = new MiniMapView(Hud.Screen, content.Map, connection.Link.Map, connection.Link.Fog);
            Journeys = new JourneysView(transform, materials, Map);
            Timers = new TimersView(Hud.Screen, Map);
            Pings = new PingsView(Hud.Screen, Map);
            Danger = new DangerView(Hud.Screen);
            Score = new ScoreView(Hud.Screen);
            Events = new EventsView(Hud.Screen);
            Size = new HudSize(Hud, Map, Score, Events);
            Recap = new RecapView(Hud.Screen);
            Lessons = new LessonsView(Hud.Screen, _map, Score.FeedList);
            Notice = new NoticeView(root);
            if (_camera == null) _camera = Camera.main;
            if (_camera != null) View = new PlayerCamera(_camera, content.Map);
            _hudInput = new HudInput(Hud, Shop, Map, View?.Rig, Score, Practice, Lessons);
            _heard = new MatchSound(transform, content, connection.Looks, _music, _map, Settings!);
            Cursor.lockState = CursorLockMode.Confined;
        }

        /// <summary>What a match is played in and by whom, as the player's side has it: dear to make, and the same at every moment.</summary>
        private void Stage(GameContent content, UnitLooks looks)
        {
            MapView? map = _grounds = FindAnyObjectByType<MapView>();
            _plain = map != null && map.Materials.Team1 != null ? map.Materials : GreyboxMaterials.CreateDefault();
            GreyboxMaterials materials = _materials = SideColours.Seen(_plain, _team);
            if (map != null)
            {
                map.Materials = materials;
                if (map.Built != null) map.Build(content); // it started first, in the teams' own colours
            }
            Views = new UnitViews(transform, materials);
            _sights = new FirstSights(looks);
            Structures = new StructuresView(transform, materials, looks);
            Passages = new PassagesView(transform, materials, content.Map);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused) Cursor.lockState = CursorLockMode.Confined;
            if (Sound != null) Sound.Focused = focused;
        }

        private void Update()
        {
            if (Connection == null || Views == null || Controls == null || Marker == null || Crown == null || Hud == null || Shop == null || _hudInput == null) return;
            Costs?.Begin();
            bool asked = Choose is { AsksSettings: true } || _filmView is { AsksSettings: true };
            bool set = Menu != null && Menu.Frame(Connection, Controls.Driver, Shop.Shown || Controls.Controls is { IsAiming: true }, asked);
            if (Menu is { Renews: true }) Connection.Scene.TellAgain();
            if (Menu is { Renews: true }) Turn(Connection, _content!, repaint: Menu.Door.ColoursChanged);
            if (Menu is { Leaves: true } && _wish == null) Application.Quit();
            double real = Time.realtimeSinceStartupAsDouble, now = _film == null ? real : Wind(_film, set);
            Vec2 ground = Vec2.Zero, lean = Vec2.Zero;
            bool onGround = _camera != null && GroundPick.TryPick(_camera, Controls.Driver.Pointer, out ground, out lean);
            bool clicks = !_hudInput!.Frame(Controls!.Driver, _film == null ? Controls.Controls : null, Connection!.Link.Hud, Screen.width, Screen.height) && !set;
            if (_film == null) Controls.Frame(Connection.Session, Connection.Scene, onGround, ground, Connection.Link.CrownOnGround, clicks, lean, Connection.Link.Hud.Stats, Connection.Link.Hud);
            Costs?.Lap(FramePart.Input);
            Connection.Frame(now);
            // The frame goes on with what was made anew: the scenes say once who has come, and it may have been in this one.
            if (Connection.Link.View.Team != _team) Turn(Connection, _content!);
            Costs?.Lap(FramePart.Match);
            if (View != null) Heed(View, Settings!);
            if (_camera != null && Choose == null) View?.Frame(real, Controls.Driver, Application.isFocused && !set, Connection.Scene, Connection.Session.Claimant, Controls.Controls?.Followed(Connection.Scene));
            // Units and camera have moved since the input was taken: whom it means and the aim are drawn from where they are
            // now. Not with the pointer on the panel or the map, where a click hits and casts nothing.
            bool aimed = clicks && _camera != null && GroundPick.TryPick(_camera, Controls.Driver.Pointer, out ground, out lean);
            int meant = Controls.Controls?.Meant(Connection.Scene, aimed, ground, lean, Connection.Link.Hud.Stats) ?? -1;
            Costs?.Lap(FramePart.Input);
            if (_sights!.Next(Connection.Session.Latest, out string coming, out TeamId side)) Views.Prepare(coming, side); // one a frame
            Views.Apply(Connection.Scene, now, Connection.Hits, meant >= 0 ? Connection.Scene[meant].Id : UnitId.None, Connection.Stops);
            Meant?.Apply(Connection.Scene, meant, _film == null ? Controls.Controls : null);
            Costs?.Lap(FramePart.Units);
            Structures?.Apply(Connection.Link.View, now, Connection.Hits);
            Field?.Apply(Connection.Field);
            Casts?.Apply(Connection.Casts);
            Journeys?.Apply(Connection.Journeys);
            Costs?.Lap(FramePart.World);
            _motes?.Update(Connection.Link.Interpolator, Connection.Scene, Connection.Field, Connection.Casts, Connection.Hits, View?.Rig.Focus ?? Vec2.Zero, Connection.Journeys);
            if (_motes != null) Motes?.Apply(_motes);
            Costs?.Lap(FramePart.Motes);
            Towers?.Apply(Connection.Towers, now);
            Arcs?.Apply(Connection.Arcs);
            Grey?.Apply(Connection.Link.Hud.IsShown && Connection.Link.Hud.IsDead, now);
            Dark?.Apply(now);
            Crown.Apply(Connection.Link.View.News, Connection.Scene, now);
            Passages?.Apply(Connection.Link.View.News);
            Marker.Apply(Controls.Marker, now);
            Aim?.Apply(Controls.Controls?.Aim(Connection.Scene, Connection.Link.Hud, aimed, ground, lean) ?? default);
            int own = Connection.Scene.Find(Connection.Session.Claimant);
            Beat?.Apply(Connection.Link.Beat, own < 0 ? Vec2.Zero : Connection.Scene[own].Position, own >= 0);
            Costs?.Lap(FramePart.World);
            Hud.Apply(Connection.Link.Hud, now);
            Size?.Apply(Settings!.HudScale, crowded: Shop.Shown || Recap is { Shown: true });
            Danger?.Apply(Connection.Link.Hud);
            if (_camera != null) Bars?.Apply(Connection.Scene, _camera, Connection.Session.Claimant, Connection.Session.Team, Connection.Link.Hud, Connection.Link.Score);
            if (_camera != null) Marks?.Apply(Connection.Marks);
            if (_camera != null) Numbers?.Apply(Connection.Hits, _camera);
            Shop.Apply(Connection.Link.Hud);
            Practice?.Apply(Connection.Link.Practice, Shop.Shown || Connection.Link.Hud.IsDead);
            Lessons?.Apply(Connection.Link.Hud.IsShown ? Connection.Link.Lessons : null);
            Map?.Apply(_camera);
            Timers?.Apply(Connection.Link.Returns, _camera);
            if (_camera != null) Pings?.Apply(Connection.Link.Pings, _camera);
            Score?.Apply(Connection.Link.Score);
            Events?.Apply(Connection.Link.Events, Score?.Shown ?? false);
            Recap?.Apply(Connection.Link.Recap, Shop.Shown);
            Notice?.Apply(Connection.Notice);
            _filmView?.Apply();
            Choosing(now);
            Costs?.Lap(FramePart.Panel);
            _heard?.Frame(Connection, View?.Rig.Focus ?? Vec2.Zero);
            Costs?.Lap(FramePart.Sound);
        }

        /// <summary>A frame of a film: its buttons, its time, and everything made anew when it has jumped. The seconds it has shown so far.</summary>
        private double Wind(Film film, bool set)
        {
            _filmView!.Frame(Controls!.Driver, set ? null : Keyboard.current, Screen.width, Screen.height);
            if (Hud!.Shown) _filmView.StandOver(Hud.Panel.worldBound.yMin);
            film.Advance(Time.unscaledDeltaTime);
            Time.timeScale = film.IsPaused ? 0f : film.Rate; // smoke and flames go as it goes
            if (film.Session == Connection!.Session) return film.Now;
            Connection = new ClientConnection(_content!, film);
            Turn(Connection, _content!);
            return film.Now;
        }

        /// <summary>The camera as the player has it set.</summary>
        private void Heed(PlayerCamera view, GameSettings settings)
        {
            view.Shake = settings.Shakes ? Connection!.Hits.Shake : 0f;
            view.Rig.PanSpeed = settings.PanSpeed;
            if (settings.CameraLocked != _lock) view.Rig.Locked = _lock = settings.CameraLocked; // just set; its key goes on working
        }

        /// <summary>The seat is on the other side, or the player has other keys or colours: what was made goes, the match goes on, and the camera stays.</summary>
        private void Turn(ClientConnection connection, GameContent content, bool repaint = false)
        {
            bool locked = View?.Rig.Locked ?? true;
            Vec2? stood = View != null && View.Rig.IsPlaced ? View.Rig.Focus : (Vec2?)null;
            (GameObject panel, ChoosePage? page) = (_document!.gameObject, Page);
            Clear();
            panel.SetActive(false);
            Destroy(panel);
            if (connection.Link.View.Team == _team && !repaint) Views!.Empty();
            else Strike();
            _team = connection.Link.View.Team;
            Build(connection, content);
            Page = page; // whom the player looked at
            if (View == null) return;
            View.Rig.Locked = locked;
            if (!locked && stood is Vec2 there) View.Rig.Look(there);
        }

        /// <summary>The page comes with the server's first word that it gathers, and goes once the match has let the player in.</summary>
        private void Choosing(double now)
        {
            ClientState state = Connection!.Session.State;
            if (state == ClientState.Choosing)
            {
                if (Choose == null) OpenPage();
                Choose!.Screen.style.display = DisplayStyle.Flex;
                Choose.Frame(Controls!.Driver, Connection.Session, Screen.width, Screen.height, now);
            }
            else if (state == ClientState.Joined) ClosePage();
            else if (Choose != null) Choose.Screen.style.display = DisplayStyle.None; // the notice says what is wrong
        }

        private void OpenPage()
        {
            Material side = _materials!.ForTeam(_team)!;
            _portraits = new ClaimantPortraits(transform, Views!, side, _team);
            Page ??= new ChoosePage(_content!, new WireContent(_content!)) { Invites = Invites };
            Choose = new ChooseView(_root!, Page, _portraits, Connection!.Scene.Looks, _map!, code => GUIUtility.systemCopyBuffer = code);
        }

        private void ClosePage()
        {
            Choose?.Dispose();
            (Choose, Page) = (null, null);
            _portraits?.Dispose();
            _portraits = null;
        }

        private void OnDestroy()
        {
            Cursor.lockState = CursorLockMode.None;
            Menu?.Dispose();
            Clear();
            Strike();
            Connection?.Dispose();
            Connection = null;
            if (_film == null) return;
            Time.timeScale = 1f;
            _film.Tape.Dispose();
        }

        /// <summary>Frees what <see cref="Stage"/> made.</summary>
        private void Strike()
        {
            if (_grounds != null) _grounds.Materials = _plain!; // for whoever plays here next
            _grounds = null;
            Passages?.Dispose();
            Passages = null;
            Structures?.Dispose();
            Structures = null;
            Views?.Dispose();
            Views = null;
        }

        /// <summary>Frees the rest of what <see cref="Build"/> made; the panel's document is a child of this object and goes with it.</summary>
        private void Clear()
        {
            _hudInput?.Dispose();
            (View, _hudInput) = (null, null);
            ClosePage();
            (Hud, Size, Shop, Bars, Marks, Numbers, Pings, Timers) = (null, null, null, null, null, null, null, null);
            (Score, Events, Danger, Notice, Recap, Practice, Lessons) = (null, null, null, null, null, null, null);
            foreach (System.IDisposable? made in new System.IDisposable?[] { _heard, Journeys, Map, Marker, Aim, Beat, Meant, Towers, Arcs, Grey, Dark, Crown, Motes, Casts, Field }) made?.Dispose();
            (Marker, Aim, Beat, Meant, Towers, Arcs, Grey, Dark, Crown) = (null, null, null, null, null, null, null, null, null);
            _map?.Disable();
            _map?.Dispose();
            _map = null;
            (Motes, _motes, Casts, Field, _heard, Journeys, Map) = (null, null, null, null, null, null, null);
        }
    }
}
