using HollowCrown.Sim.Units;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// Joins a match server when the scene starts, runs the client every frame and draws its units (M6) as pooled
    /// objects under this one, in the scene's <see cref="MapView"/> materials (the greybox defaults without one).
    /// </summary>
    public sealed class ClientRunner : MonoBehaviour
    {
        [SerializeField] private string _host = "127.0.0.1";
        [SerializeField] private int _port = 7770;
        [SerializeField] private TeamId _team = TeamId.Team1;
        [SerializeField] private int _pick;

        public ClientConnection? Connection { get; private set; }
        public UnitViews? Views { get; private set; }

        private void Start()
        {
            Connection = new ClientConnection(ContentSource.Load(), _host, _port, _team, _pick);
            MapView? map = FindAnyObjectByType<MapView>();
            GreyboxMaterials materials = map != null && map.Materials.Team1 != null ? map.Materials : GreyboxMaterials.CreateDefault();
            Views = new UnitViews(transform, materials);
        }

        private void Update()
        {
            if (Connection == null || Views == null) return;
            Connection.Frame(Time.realtimeSinceStartupAsDouble);
            Views.Apply(Connection.Scene);
        }

        private void OnDestroy()
        {
            Views?.Dispose();
            Views = null;
            Connection?.Dispose();
            Connection = null;
        }
    }
}
