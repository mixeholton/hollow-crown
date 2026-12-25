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
    /// Joins a match server when the scene starts, runs the client every frame and draws its units (M6) as pooled
    /// objects under this one, in the scene's <see cref="MapView"/> materials (the greybox defaults without one). Each
    /// frame the player's input goes first, against the scene as last drawn (what the player saw when clicking), so
    /// the commands leave with this frame's input message; then the client runs, the camera moves with the own Claimant
    /// and the units, the Crown, the click marker and the player's panel are drawn; a click on the panel is no order.
    /// While the match gathers the page to choose a Claimant on lies over all of it, and clicks are the page's.
    /// The pointer is kept in the window, so its edges pan. It runs on in the background: a client that stood still while
    /// its player looks at another window would lose its connection within seconds. In a private match the server may
    /// give a seat on the other side than was asked for: then all of it is made anew, as that side sees it.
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
        private string? _seats;
        private MatchWish? _wish;
        private MapView? _grounds;
        /// <summary>The grounds' materials as the scene has them, before a side saw them its way.</summary>
        private GreyboxMaterials? _plain;
        private UIDocument? _document;
        private FirstSights? _sights;

        public ClientConnection? Connection { get; private set; }
        public StructuresView? Structures { get; private set; }
        public UnitViews? Views { get; private set; }
        public FieldView? Field { get; private set; }
        public CastGroundView? Casts { get; private set; }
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
        public ArcsView? Arcs { get; private set; }
        public DangerView? Danger { get; private set; }
        public GreyedWorld? Grey { get; private set; }
        public DarkWorld? Dark { get; private set; }
        public OwnHudView? Hud { get; private set; }
        public ShopView? Shop { get; private set; }
        public UnitBarsView? Bars { get; private set; }
        public MarksView? Marks { get; private set; }
        public MiniMapView? Map { get; private set; }
        public ScoreView? Score { get; private set; }
        public EventsView? Events { get; private set; }
        public NoticeView? Notice { get; private set; }
        public SoundView? Sound { get; private set; }
        private SoundScene? _sounds;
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
        public void Join(string host, int port, TeamId team, int pick, string? seats = null)
        {
            if (Connection != null) throw new System.InvalidOperationException("it has joined already");
            (_host, _port, _team, _pick, _seats) = (host, port, team, pick, seats);
        }

        /// <summary>A private match on a server of those; before the object starts.</summary>
        public void Join(string host, int port, MatchWish wish, string? seats = null)
        {
            Join(host, port, TeamId.Team1, 0, seats);
            _wish = wish;
        }

        private void Start()
        {
            Application.runInBackground = true;
            _content = ContentSource.Load();
            Connection = new ClientConnection(_content, _host, _port, _team, _pick, _seats ?? Application.persistentDataPath, _wish);
            Build(Connection, _content);
        }

        /// <summary>Everything drawn and heard, as the player's side has it.</summary>
        private void Build(ClientConnection connection, GameContent content)
        {
            MapView? map = _grounds = FindAnyObjectByType<MapView>();
            _plain = map != null && map.Materials.Team1 != null ? map.Materials : GreyboxMaterials.CreateDefault();
            GreyboxMaterials materials = _plain.SeenBy(_team);
            if (map != null)
            {
                map.Materials = materials;
                if (map.Built != null) map.Build(content); // it started first, in the teams' own colours
            }
            Views = new UnitViews(transform, materials);
            _sights = new FirstSights(connection.Scene.Looks);
            Structures = new StructuresView(transform, materials, connection.Scene.Looks);
            Field = new FieldView(transform, materials);
            Casts = new CastGroundView(transform, materials, connection.Looks);
            _motes = new MoteScene(connection.Looks);
            Motes = new MoteView(transform);
            _map = ControlBindings.CreateDefault();
            _map.Enable();
            Controls = new ClientControls(connection.Kits, new ControlsDriver(_map));
            Marker = new ClickMarkerView(transform);
            Aim = new AimView(transform);
            Towers = new TowersView(transform, materials, _team);
            Arcs = new ArcsView(transform, materials);
            Meant = new MeantView(transform, materials);
            Grey = new GreyedWorld();
            Dark = new DarkWorld(content.Map, connection.Link.Fog);
            Crown = new CrownView(transform);
            Passages = new PassagesView(transform, materials, content.Map);
            _document = OwnHudView.CreateDocument(transform);
            VisualElement root = _document.rootVisualElement;
            Hud = new OwnHudView(root, _map);
            Shop = new ShopView(Hud.Screen, connection.Link.Hud, _map);
            Bars = new UnitBarsView(Hud.Screen);
            Marks = new MarksView(Bars);
            Numbers = new HitNumbersView(Hud.Screen);
            Map = new MiniMapView(Hud.Screen, content.Map, connection.Link.Map, connection.Link.Fog);
            Danger = new DangerView(Hud.Screen);
            Score = new ScoreView(Hud.Screen);
            Events = new EventsView(Hud.Screen);
            Notice = new NoticeView(root);
            if (_camera == null) _camera = Camera.main;
            if (_camera != null) View = new PlayerCamera(_camera, content.Map);
            _hudInput = new HudInput(Hud, Shop, Map, View?.Rig, Score);
            _sounds = new SoundScene(new SoundBook(content, new WireContent(content)), connection.Looks);
            Sound = new SoundView(transform, _sounds.Book, _map);
            (_materials, _root) = (materials, root);
            Cursor.lockState = CursorLockMode.Confined;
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
            double now = Time.realtimeSinceStartupAsDouble;
            Vec2 ground = Vec2.Zero, lean = Vec2.Zero;
            bool onGround = _camera != null && GroundPick.TryPick(_camera, Controls.Driver.Pointer, out ground, out lean);
            bool clicks = !_hudInput.Frame(Controls.Driver, Controls.Controls, Connection.Link.Hud, Screen.width, Screen.height);
            Controls.Frame(Connection.Session, Connection.Scene, onGround, ground, Connection.Link.CrownOnGround, clicks, lean, Connection.Link.Hud.Stats, Connection.Link.Hud);
            Costs?.Lap(FramePart.Input);
            Connection.Frame(now);
            // The frame goes on with what was made anew: the scenes say once who has come, and it may have been in this one.
            if (Connection.Link.View.Team != _team) Turn(Connection, _content!);
            Costs?.Lap(FramePart.Match);
            if (View != null) View.Shake = Connection.Hits.Shake;
            if (_camera != null) View?.Frame(now, Controls.Driver, Application.isFocused, Connection.Scene, Connection.Session.Claimant);
            // Units and camera have moved since the input was taken: whom it means and the aim are drawn from where they are
            // now. Not with the pointer on the panel or the map, where a click hits and casts nothing.
            bool aimed = clicks && _camera != null && GroundPick.TryPick(_camera, Controls.Driver.Pointer, out ground, out lean);
            int meant = Controls.Controls?.Meant(Connection.Scene, aimed, ground, lean, Connection.Link.Hud.Stats) ?? -1;
            Costs?.Lap(FramePart.Input);
            if (_sights!.Next(Connection.Session.Latest, out string coming, out TeamId side)) Views.Prepare(coming, side); // one a frame
            Views.Apply(Connection.Scene, now, Connection.Hits, meant >= 0 ? Connection.Scene[meant].Id : UnitId.None, Connection.Stops);
            Meant?.Apply(Connection.Scene, meant);
            Costs?.Lap(FramePart.Units);
            Structures?.Apply(Connection.Link.View, now, Connection.Hits);
            Field?.Apply(Connection.Field);
            Casts?.Apply(Connection.Casts);
            Costs?.Lap(FramePart.World);
            _motes?.Update(Connection.Link.Interpolator, Connection.Scene, Connection.Field, Connection.Casts, Connection.Hits, View?.Rig.Focus ?? Vec2.Zero);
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
            Costs?.Lap(FramePart.World);
            Hud.Apply(Connection.Link.Hud, now);
            Danger?.Apply(Connection.Link.Hud);
            if (_camera != null) Bars?.Apply(Connection.Scene, _camera, Connection.Session.Claimant, Connection.Session.Team, Connection.Link.Hud);
            if (_camera != null) Marks?.Apply(Connection.Marks);
            if (_camera != null) Numbers?.Apply(Connection.Hits, _camera);
            Shop.Apply(Connection.Link.Hud);
            Map?.Apply(_camera);
            Score?.Apply(Connection.Link.Score);
            Events?.Apply(Connection.Link.Events, Score?.Shown ?? false);
            Notice?.Apply(Connection.Notice);
            Choosing(now);
            Costs?.Lap(FramePart.Panel);
            Listen();
            Costs?.Lap(FramePart.Sound);
        }

        /// <summary>The seat is on the other side: what was made for this one goes, and the match goes on.</summary>
        private void Turn(ClientConnection connection, GameContent content)
        {
            GameObject panel = _document!.gameObject;
            Clear();
            panel.SetActive(false);
            Destroy(panel);
            _team = connection.Link.View.Team;
            Build(connection, content);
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
            Page = new ChoosePage(_content!, new WireContent(_content!));
            Choose = new ChooseView(_root!, Page, _portraits, Connection!.Scene.Looks, _map!, code => GUIUtility.systemCopyBuffer = code);
        }

        private void ClosePage()
        {
            Choose?.Screen.RemoveFromHierarchy();
            Choose = null;
            Page = null;
            _portraits?.Dispose();
            _portraits = null;
        }

        /// <summary>What is heard: things on the map from where the camera looks.</summary>
        private void Listen()
        {
            if (Connection == null || _sounds == null || Sound == null) return;
            ClientLink link = Connection.Link;
            _sounds.Update(link.Interpolator, Connection.Scene, Connection.Session.Latest, Connection.Hits, link.Hud, link.Events, View?.Rig.Focus ?? Vec2.Zero);
            BarSide crown = Wearer(link);
            float seconds = Mathf.Min(0.1f, Time.unscaledDeltaTime);
            _music.Update(seconds, link.Hud.IsShown, link.Hud.IsDead, link.Hud.MatchSeconds, _sounds.Fight, crown);
            Sound.Apply(_sounds, _music, seconds);
        }

        private static BarSide Wearer(ClientLink link) =>
            link.View.News.CrownStatus != Sim.Objectives.CrownStatus.Carried ? BarSide.Neutral : link.View.News.CrownHolder == link.View.Team ? BarSide.Ally : BarSide.Enemy;

        private void OnDestroy()
        {
            Cursor.lockState = CursorLockMode.None;
            Clear();
            Connection?.Dispose();
            Connection = null;
        }

        /// <summary>Frees what <see cref="Build"/> made; the panel's document is a child of this object and goes with it.</summary>
        private void Clear()
        {
            if (_grounds != null) _grounds.Materials = _plain!; // for whoever plays here next
            _grounds = null;
            View = null;
            _hudInput = null;
            ClosePage();
            Sound?.Dispose();
            Sound = null;
            _sounds = null;
            Bars = null;
            Marks = null;
            Numbers = null;
            Map?.Dispose();
            Map = null;
            Score = null;
            Events = null;
            Danger = null;
            Notice = null;
            Shop = null;
            Hud = null;
            Marker?.Dispose();
            Marker = null;
            Aim?.Dispose();
            Aim = null;
            Meant?.Dispose();
            Meant = null;
            Towers?.Dispose();
            Towers = null;
            Arcs?.Dispose();
            Arcs = null;
            Grey?.Dispose();
            Grey = null;
            Dark?.Dispose();
            Dark = null;
            Crown?.Dispose();
            Crown = null;
            Passages?.Dispose();
            Passages = null;
            _map?.Disable();
            _map?.Dispose();
            _map = null;
            Motes?.Dispose();
            Motes = null;
            _motes = null;
            Casts?.Dispose();
            Casts = null;
            Field?.Dispose();
            Field = null;
            Structures?.Dispose();
            Structures = null;
            Views?.Dispose();
            Views = null;
        }
    }
}
