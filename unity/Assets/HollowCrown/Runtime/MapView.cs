using HollowCrown.Sim.Setup;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>Draws the palace grounds from the content when the scene starts; frees them when destroyed.</summary>
    public sealed class MapView : MonoBehaviour
    {
        [SerializeField] private GreyboxMaterials _materials = new GreyboxMaterials();

        public GreyboxMaterials Materials
        {
            get => _materials;
            set => _materials = value;
        }

        /// <summary>The grounds as built, or null before <see cref="Build"/>.</summary>
        public GameObject? Built { get; private set; }

        private void Start()
        {
            if (Built == null) Build(ContentSource.Load());
        }

        public void Build(GameContent content)
        {
            Clear();
            Built = PalaceGrounds.Build(content, transform, _materials);
        }

        public void Clear()
        {
            if (Built == null) return;
            PalaceGrounds.Destroy(Built);
            Built = null;
        }

        private void OnDestroy() => Clear();
    }
}
