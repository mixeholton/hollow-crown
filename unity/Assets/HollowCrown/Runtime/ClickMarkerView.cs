using System;
using HollowCrown.Client;
using UnityEngine;

namespace HollowCrown.View
{
    /// <summary>
    /// The click marker (M6 input c2): the moment an order click is made a flat disc shows on the ground where it went,
    /// green for a move, red for an attack, amber for an attack-move, gold for the Crown, and shrinks away over
    /// <see cref="Lifetime"/> seconds. It answers the click at once, before the server has said anything. One object, reused.
    /// </summary>
    public sealed class ClickMarkerView : IDisposable
    {
        public const double Lifetime = 0.6;
        public const float StartSize = 1.2f, EndSize = 0.4f, Thickness = 0.02f, Lift = 0.06f;

        public static readonly Color MoveColour = new Color(0.30f, 0.90f, 0.40f);
        public static readonly Color AttackColour = new Color(0.95f, 0.25f, 0.20f);
        public static readonly Color AttackMoveColour = new Color(1.00f, 0.62f, 0.15f);
        public static readonly Color ClaimColour = new Color(1.00f, 0.90f, 0.35f);

        private readonly Material _move, _attack, _attackMove, _claim;
        private readonly MeshRenderer _renderer;
        private int _serial;
        private double _shownAt;

        public ClickMarkerView(Transform? parent)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            _move = new Material(shader) { name = "Marker Move", color = MoveColour };
            _attack = new Material(shader) { name = "Marker Attack", color = AttackColour };
            _attackMove = new Material(shader) { name = "Marker AttackMove", color = AttackMoveColour };
            _claim = new Material(shader) { name = "Marker Claim", color = ClaimColour };
            Ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Ring.name = "Click marker";
            UnityEngine.Object.DestroyImmediate(Ring.GetComponent<Collider>());
            if (parent != null) Ring.transform.SetParent(parent, false);
            _renderer = Ring.GetComponent<MeshRenderer>();
            _renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Ring.SetActive(false);
        }

        public GameObject Ring { get; }
        public bool Shown => Ring.activeSelf;
        /// <summary>The kind of the click shown last.</summary>
        public MarkerKind Kind { get; private set; }

        public Material MaterialFor(MarkerKind kind) =>
            kind == MarkerKind.Attack ? _attack : kind == MarkerKind.AttackMove ? _attackMove : kind == MarkerKind.Claim ? _claim : _move;

        /// <summary>A new serial shows the marker at its point; then it shrinks and goes once its time is up.</summary>
        public void Apply(in ClickMarker marker, double now)
        {
            if (marker.Kind != MarkerKind.None && marker.Serial != _serial)
            {
                _serial = marker.Serial;
                _shownAt = now;
                Kind = marker.Kind;
                Ring.transform.localPosition = MapSpace.ToWorld(marker.Point, Lift);
                _renderer.sharedMaterial = MaterialFor(marker.Kind);
                Ring.SetActive(true);
            }
            if (!Ring.activeSelf) return;
            double age = now - _shownAt;
            if (age >= Lifetime || age < 0)
            {
                Ring.SetActive(false);
                return;
            }
            float size = Mathf.Lerp(StartSize, EndSize, (float)(age / Lifetime));
            Ring.transform.localScale = new Vector3(size, Thickness, size);
        }

        public void Dispose()
        {
            UnityEngine.Object.DestroyImmediate(Ring);
            UnityEngine.Object.DestroyImmediate(_move);
            UnityEngine.Object.DestroyImmediate(_attack);
            UnityEngine.Object.DestroyImmediate(_attackMove);
            UnityEngine.Object.DestroyImmediate(_claim);
        }
    }
}
