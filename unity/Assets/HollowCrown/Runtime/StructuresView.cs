using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// Every Bulwark and Throne of the map (M7), seen or not: one stands until the client knows that it has fallen
    /// (<see cref="ClientMatchView.HasFallen"/>, which hears of a fall in the fog too), then goes down in
    /// <see cref="FallSeconds"/> and leaves its ruin. One that is hurt is lighter for a moment. Its fire and cloth move
    /// in the shader. Nothing is allocated per frame.
    /// </summary>
    public sealed class StructuresView : IDisposable
    {
        public const float FallSeconds = 1.6f;
        private static readonly int FlashId = Shader.PropertyToID("_Flash");

        /// <summary>One structure as drawn.</summary>
        public sealed class Piece
        {
            public UnitId Id;
            public GameObject Standing = null!, Ruin = null!;
            public MeshRenderer Body = null!;
            public float Height;
            public Quaternion Facing;
            public Vector3 Place;
            /// <summary>When it began to fall; infinity while it stands.</summary>
            public double FellAt = double.PositiveInfinity;
            public bool Flashing;
        }

        private readonly Transform _parent;
        private readonly GreyboxMaterials _colours;
        private readonly UnitLooks _looks;
        private readonly Material _material;
        private readonly Dictionary<(string, TeamId), Mesh> _meshes = new Dictionary<(string, TeamId), Mesh>();
        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly MaterialPropertyBlock _lighter = new MaterialPropertyBlock();
        private ClientMatchView? _view;

        public StructuresView(Transform parent, GreyboxMaterials colours, UnitLooks looks)
        {
            _parent = parent != null ? parent : throw new ArgumentNullException(nameof(parent));
            _colours = colours ?? throw new ArgumentNullException(nameof(colours));
            _looks = looks ?? throw new ArgumentNullException(nameof(looks));
            _material = PalaceGrounds.Load(PalaceGrounds.Things);
        }

        public IReadOnlyList<Piece> Pieces => _pieces;

        /// <param name="hits">Who was just hurt; null for nobody.</param>
        public void Apply(ClientMatchView view, double now, HitScene? hits = null)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            bool first = !ReferenceEquals(view, _view); // another match, or the first: what has fallen fell before we came
            if (first) Raise(view);
            for (int i = 0; i < _pieces.Count; i++)
            {
                Piece piece = _pieces[i];
                if (double.IsPositiveInfinity(piece.FellAt) && view.HasFallen(i)) piece.FellAt = first ? double.NegativeInfinity : now;
                Stand(piece, now);
                Flash(piece, hits != null ? hits.Flash(piece.Id) : 0f);
            }
        }

        private static void Stand(Piece piece, double now)
        {
            if (double.IsPositiveInfinity(piece.FellAt) || !piece.Standing.activeSelf) return;
            float t = Mathf.Clamp01((float)((now - piece.FellAt) / FallSeconds));
            piece.Ruin.SetActive(t > 0.35f);
            piece.Standing.SetActive(t < 1f);
            // It shakes, then goes down faster and faster, leaning.
            float shake = 0.06f * (1f - t) * Mathf.Sin((float)(now * 70.0 % (2.0 * Math.PI)));
            piece.Standing.transform.localPosition = piece.Place + new Vector3(shake, -piece.Height * t * t, 0f);
            piece.Standing.transform.localRotation = Quaternion.Euler(0f, 0f, 14f * t * t) * piece.Facing;
        }

        private void Flash(Piece piece, float flash)
        {
            bool on = flash > 0f;
            if (!on && !piece.Flashing) return;
            piece.Flashing = on;
            if (on) _lighter.SetFloat(FlashId, 0.3f * flash);
            piece.Body.SetPropertyBlock(on ? _lighter : null);
        }

        private void Raise(ClientMatchView view)
        {
            Clear();
            _view = view;
            for (int i = 0; i < view.StructureCount; i++)
            {
                ref readonly UnitView s = ref view.Structure(i);
                UnitLook look = _looks[s.Archetype];
                bool throne = look.Id == "throne";
                // A Throne looks half at the enemy and half at the player's eye, so that its seat is seen to be empty.
                Vector3 facing = throne ? new Vector3(s.Team == TeamId.Team2 ? -0.6f : 0.6f, 0f, -0.8f) : Vector3.forward;
                var piece = new Piece
                {
                    Id = s.Id, Place = MapSpace.ToWorld(s.Position), Facing = Quaternion.LookRotation(facing, Vector3.up),
                    Height = throne ? MapGreybox.ThroneHeight : MapGreybox.BulwarkHeight,
                };
                piece.Standing = Put(look.Id, Standing(look.Id, throne, s.Team), piece, out piece.Body);
                piece.Ruin = Put("Ruin", Ruin(look, s.Team), piece, out _);
                piece.Ruin.SetActive(false);
                _pieces.Add(piece);
            }
        }

        private GameObject Put(string name, Mesh mesh, Piece piece, out MeshRenderer renderer)
        {
            var thing = new GameObject(name);
            thing.transform.SetParent(_parent, false);
            thing.transform.localPosition = piece.Place;
            thing.transform.localRotation = piece.Facing;
            thing.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = thing.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            return thing;
        }

        private Mesh Standing(string id, bool throne, TeamId team)
        {
            if (_meshes.TryGetValue((id, team), out Mesh known)) return known;
            Color side = _colours.SideColour(team);
            var mesh = new PaintedMesh(throne ? (Func<Vector3, float>)StructureShapes.ThroneLight : StructureShapes.BulwarkLight);
            if (throne) StructureShapes.Throne(mesh, side);
            else StructureShapes.Bulwark(mesh, id[id.Length - 1] - '0', side);
            return _meshes[(id, team)] = mesh.ToMesh($"{id} {team}");
        }

        private Mesh Ruin(in UnitLook look, TeamId team)
        {
            string id = $"ruin {look.Radius}";
            if (_meshes.TryGetValue((id, team), out Mesh known)) return known;
            var mesh = new PaintedMesh(_ => 0.15f);
            StructureShapes.Ruin(mesh, look.Radius, _colours.SideColour(team));
            return _meshes[(id, team)] = mesh.ToMesh($"{id} {team}");
        }

        private void Clear()
        {
            foreach (Piece piece in _pieces)
            {
                PalaceGrounds.DestroyNow(piece.Standing);
                PalaceGrounds.DestroyNow(piece.Ruin);
            }
            _pieces.Clear();
        }

        public void Dispose()
        {
            Clear();
            foreach (Mesh mesh in _meshes.Values) PalaceGrounds.DestroyNow(mesh);
            _meshes.Clear();
            _view = null;
        }
    }
}
