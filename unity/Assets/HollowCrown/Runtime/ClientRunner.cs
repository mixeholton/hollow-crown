using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HollowCrown.View
{
    /// <summary>
    /// Joins a match server when the scene starts, runs the client every frame and draws its units (M6) as pooled
    /// objects under this one, in the scene's <see cref="MapView"/> materials (the greybox defaults without one). Each
    /// frame the player's input goes first, against the scene as last drawn (what the player saw when clicking), so
    /// the commands leave with this frame's input message; then the client runs and the units and the click marker are
    /// drawn.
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

        public ClientConnection? Connection { get; private set; }
        public UnitViews? Views { get; private set; }
        public ClientControls? Controls { get; private set; }
        public ClickMarkerView? Marker { get; private set; }

        private void Start()
        {
            Connection = new ClientConnection(ContentSource.Load(), _host, _port, _team, _pick);
            MapView? map = FindAnyObjectByType<MapView>();
            GreyboxMaterials materials = map != null && map.Materials.Team1 != null ? map.Materials : GreyboxMaterials.CreateDefault();
            Views = new UnitViews(transform, materials);
            _map = ControlBindings.CreateDefault();
            _map.Enable();
            Controls = new ClientControls(Connection.Kits, new ControlsDriver(_map));
            Marker = new ClickMarkerView(transform);
        }

        private void Update()
        {
            if (Connection == null || Views == null || Controls == null || Marker == null) return;
            double now = Time.realtimeSinceStartupAsDouble;
            Camera? view = _camera != null ? _camera : Camera.main;
            Vec2 ground = Vec2.Zero;
            bool onGround = view != null && GroundPick.TryPick(view, Controls.Driver.Pointer, out ground);
            Controls.Frame(Connection.Session, Connection.Scene, onGround, ground);
            Connection.Frame(now);
            Views.Apply(Connection.Scene);
            Marker.Apply(Controls.Marker, now);
        }

        private void OnDestroy()
        {
            Marker?.Dispose();
            Marker = null;
            _map?.Disable();
            _map?.Dispose();
            _map = null;
            Views?.Dispose();
            Views = null;
            Connection?.Dispose();
            Connection = null;
        }
    }
}
