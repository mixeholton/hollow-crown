using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// A drawn unit: the pooled object with its painted body (<see cref="BodyShapes"/>), or its model instead if there is one.
    /// </summary>
    public sealed class UnitObject
    {
        public readonly GameObject Root;
        public readonly MeshFilter BodyMesh;
        public readonly MeshRenderer Body;
        public readonly BodyMotion Motion = new BodyMotion();

        public UnitObject(GameObject root, MeshFilter bodyMesh, MeshRenderer body)
        {
            Root = root;
            BodyMesh = bodyMesh;
            Body = body;
        }

        public UnitId Id { get; internal set; }
        public UnitKind Kind { get; internal set; }
        public UnitModel? Model { get; internal set; }
        internal ClipSet? Clips { get; set; }
        /// <summary>Drawn lighter now, because it was just hurt.</summary>
        public bool Flashing { get; internal set; }
        /// <summary>What the body's shader was last told (<see cref="BodyMotion.Pack"/>).</summary>
        internal uint Said { get; set; }
    }

    /// <summary>
    /// Every unit of a <see cref="UnitScene"/> as a pooled object. Each <see cref="Apply"/> puts away the scene's gone
    /// units, takes out its new ones (reusing put away objects first) and places every drawn one: on the ground at its
    /// place, turned to its facing. A Levy, a monster and a Claimant without a model is a body painted by
    /// <see cref="BodyShapes"/> in its side's colour; it walks and strikes as <see cref="BodyMotion"/> says, in the shader,
    /// so all bodies share one material. A structure is not drawn here but by <see cref="StructuresView"/>, seen or not. A
    /// dead Claimant waiting to respawn is not drawn; a hidden one (Kesh in a Levy) is pale. A Claimant with a model
    /// (<see cref="UnitModels"/>) is that instead, in the pose <see cref="UnitClips"/> says, and lies a while where it
    /// fell. A unit just hurt is lighter for a moment (<see cref="HitScene.Flash"/>). Nothing is allocated per frame once
    /// every body has been seen and the pool is as big as the most units drawn at once.
    /// </summary>
    public sealed class UnitViews : IDisposable
    {
        public const float ClaimantHeight = 1.8f;
        /// <summary>How near to white a unit is as it is hurt, and how much a painted model glows.</summary>
        public const float FlashWhite = 0.75f, FlashGlow = 0.55f;
        /// <summary>How much of that one is lighter whom a click would hit.</summary>
        public const float MeantFlash = 0.3f;
        private static readonly int BaseColour = Shader.PropertyToID("_BaseColor"), Glow = Shader.PropertyToID("_Glow");

        private readonly Transform _parent;
        private readonly GreyboxMaterials _materials;
        private readonly Material _hidden1, _hidden2, _rubble, _painted;
        private readonly Dictionary<(string, TeamId), Mesh> _bodies = new Dictionary<(string, TeamId), Mesh>();
        private readonly Dictionary<UnitId, UnitObject> _live = new Dictionary<UnitId, UnitObject>();
        private readonly Stack<UnitObject> _free = new Stack<UnitObject>();
        private readonly UnitModels _models = new UnitModels();
        private readonly UnitClips _clips = new UnitClips();
        private readonly MaterialPropertyBlock _whiter = new MaterialPropertyBlock(), _glowing = new MaterialPropertyBlock();

        public UnitViews(Transform parent, GreyboxMaterials materials)
        {
            _parent = parent != null ? parent : throw new ArgumentNullException(nameof(parent));
            _materials = materials ?? throw new ArgumentNullException(nameof(materials));
            _hidden1 = Pale(materials.Team1, "Team1 hidden");
            _hidden2 = Pale(materials.Team2, "Team2 hidden");
            _rubble = materials.Wall ?? throw new ArgumentException("no wall material", nameof(materials));
            _painted = PalaceGrounds.Load(PalaceGrounds.Things);
        }

        /// <summary>Objects made so far, in use or put away.</summary>
        public int Created { get; private set; }
        public int Live => _live.Count;
        public int Pooled => _free.Count;

        public bool TryGet(UnitId id, out UnitObject view) => _live.TryGetValue(id, out view);

        /// <summary>What every body is drawn with.</summary>
        public Material Painted => _painted;

        /// <summary>The body of a kind of unit for a side: painted when it is first asked for.</summary>
        public Mesh Body(string id, TeamId team)
        {
            if (_bodies.TryGetValue((id, team), out Mesh known)) return known;
            var mesh = new PaintedMesh(_ => BodyShapes.Candlelight);
            BodyShapes.Paint(mesh, id, _materials.SideColour(team));
            return _bodies[(id, team)] = mesh.ToMesh($"{id} {team}");
        }

        /// <summary>The material that says a unit's side now: what a model wears of it.</summary>
        public Material Material(in SceneUnit u)
        {
            if (u.Kind == UnitKind.Structure && u.Dead) return _rubble;
            if (u.Hidden) return u.Team == TeamId.Team2 ? _hidden2 : _hidden1;
            return _materials.ForTeam(u.Team) ?? _rubble;
        }

        /// <param name="now">The frame's time in seconds, for the clips.</param>
        /// <param name="hits">Who was just hurt; null for nobody.</param>
        /// <param name="meant">Whom a click would hit now, drawn lighter.</param>
        public void Apply(UnitScene scene, double now, HitScene? hits = null, UnitId meant = default)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            _clips.Begin(now);
            for (int i = 0; i < scene.GoneCount; i++)
            {
                if (!_live.Remove(scene.Gone(i), out UnitObject view)) continue;
                Flash(view, _rubble, 0f); // its object is somebody else's next
                Say(view, 0);
                view.Motion.Reset();
                view.Root.SetActive(false);
                view.Id = UnitId.None;
                if (view.Model != null) _models.PutAway(view.Model);
                view.Model = null;
                view.Clips = null;
                _free.Push(view);
            }
            for (int i = 0; i < scene.AppearedCount; i++)
            {
                UnitId id = scene.Appeared(i);
                UnitObject view = _free.Count > 0 ? _free.Pop() : Make();
                view.Id = id;
                view.Kind = UnitKind.Unknown; // just come
                view.Root.SetActive(true);
                _live[id] = view;
            }
            for (int i = 0; i < scene.Count; i++)
            {
                ref readonly SceneUnit u = ref scene[i];
                if (!_live.TryGetValue(u.Id, out UnitObject view)) continue; // cannot happen: the scene says what came
                if (view.Kind == UnitKind.Unknown) Dress(view, in u, scene.Looks[u.Archetype].Id);
                float flash = hits != null ? hits.Flash(u.Id) : 0f;
                if (!meant.IsNone && u.Id == meant) flash = Mathf.Max(flash, MeantFlash);
                Place(view, in u, now, flash);
                Flash(view, Material(u), flash);
            }
        }

        private void Flash(UnitObject view, Material material, float flash)
        {
            bool on = flash > 0f;
            if (!on && !view.Flashing) return;
            view.Flashing = on;
            if (on)
            {
                _whiter.SetColor(BaseColour, Color.Lerp(material.color, Color.white, FlashWhite * flash));
                float glow = FlashGlow * flash;
                _glowing.SetColor(Glow, new Color(glow, glow, glow, 1f));
            }
            if (view.Model != null) view.Model.Flash(on ? _glowing : null, on ? _whiter : null);
        }

        private static void Say(UnitObject view, uint bits)
        {
            if (view.Said == bits) return;
            view.Said = bits;
            view.Body.SetShaderUserValue(bits);
        }

        /// <summary>Gives a unit just come its model, or else its body.</summary>
        private void Dress(UnitObject view, in SceneUnit u, string id)
        {
            if (u.Kind == UnitKind.Structure) return;
            if (u.Kind == UnitKind.Claimant && ClipSet.ByUnit.TryGetValue(id, out ClipSet clips))
            {
                view.Clips = clips;
                view.Model = _models.Take(id, view.Root.transform);
            }
            else view.BodyMesh.sharedMesh = Body(id, u.Team);
        }

        private void Place(UnitObject view, in SceneUnit u, double now, float flash)
        {
            view.Kind = u.Kind;
            Transform t = view.Root.transform;
            t.localPosition = MapSpace.ToWorld(u.Position);
            // Facing is counter-clockwise from +X in the sim's plane; in the world that plane is x, z, so the direction
            // is (cos, 0, sin) and the rotation about +Y that turns +Z there.
            t.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(u.Facing), 0f, Mathf.Sin(u.Facing)), Vector3.up);

            if (view.Model != null)
            {
                view.Body.enabled = false;
                view.Model.Apply(in _clips.Pose(in u, view.Clips!), Material(u));
                return;
            }
            view.Body.enabled = !u.Dead && u.Kind != UnitKind.Structure;
            view.Motion.Update(in u, now);
            Say(view, view.Motion.Pack(flash, u.Hidden));
        }

        private UnitObject Make()
        {
            Created++;
            var root = new GameObject("Unit");
            root.transform.SetParent(_parent, false);
            var bodyObject = new GameObject("Body");
            bodyObject.transform.SetParent(root.transform, false);
            MeshFilter bodyMesh = bodyObject.AddComponent<MeshFilter>();
            MeshRenderer body = bodyObject.AddComponent<MeshRenderer>();
            body.sharedMaterial = _painted;
            return new UnitObject(root, bodyMesh, body);
        }

        private static Material Pale(Material? team, string name)
        {
            if (team == null) throw new ArgumentException($"no material for {name}");
            var pale = new Material(team) { name = name };
            pale.color = Color.Lerp(team.color, Color.white, 0.6f);
            return pale;
        }

        public void Dispose()
        {
            _models.Dispose();
            foreach (UnitObject view in _live.Values) Destroy(view.Root);
            foreach (UnitObject view in _free) Destroy(view.Root);
            _live.Clear();
            _free.Clear();
            foreach (Mesh mesh in _bodies.Values) Destroy(mesh);
            _bodies.Clear();
            Destroy(_hidden1);
            Destroy(_hidden2);
        }

        private static void Destroy(Object o)
        {
            if (Application.isPlaying) Object.Destroy(o);
            else Object.DestroyImmediate(o);
        }
    }
}
