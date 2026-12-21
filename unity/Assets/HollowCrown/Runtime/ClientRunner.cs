using HollowCrown.Sim.Units;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// Joins a match server when the scene starts and runs the client every frame (M6). The entity views read
    /// <see cref="Connection"/>'s link; this draws nothing itself.
    /// </summary>
    public sealed class ClientRunner : MonoBehaviour
    {
        [SerializeField] private string _host = "127.0.0.1";
        [SerializeField] private int _port = 7770;
        [SerializeField] private TeamId _team = TeamId.Team1;
        [SerializeField] private int _pick;

        public ClientConnection? Connection { get; private set; }

        private void Start() => Connection = new ClientConnection(ContentSource.Load(), _host, _port, _team, _pick);

        private void Update() => Connection?.Frame(Time.realtimeSinceStartupAsDouble);

        private void OnDestroy()
        {
            Connection?.Dispose();
            Connection = null;
        }
    }
}
