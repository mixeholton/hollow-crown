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
    /// A drawn unit: the pooled object, its body (a cylinder sized by radius) and its nose (which way it faces), and
    /// its model instead of both if there is one.
    /// </summary>
    public sealed class UnitObject
    {
        public readonly GameObject Root;
        public readonly MeshFilter BodyMesh;
        public readonly MeshRenderer Body;
        public readonly MeshRenderer Nose;

        public UnitObject(GameObject root, MeshFilter bodyMesh, MeshRenderer body, MeshRenderer nose)
        {
            Root = root;
            BodyMesh = bodyMesh;
            Body = body;
            Nose = nose;
        }

        public UnitId Id { get; internal set; }
        public UnitKind Kind { get; internal set; }
        public UnitModel? Model { get; internal set; }
        internal ClipSet? Clips { get; set; }
        /// <summary>Drawn lighter now, because it was just hurt.</summary>
        public bool Flashing { get; internal set; }
    }

    /// <summary>
    /// Every unit of a <see cref="UnitScene"/> as a pooled object (M6 entity views c2; greybox: shapes and team colours,
    /// art comes later). Each <see cref="Apply"/> puts away the scene's gone units, takes out its new ones (reusing put
    /// away objects first) and places every drawn one: on the ground at its place, turned to its facing, sized by its
    /// radius. A Claimant, Levy or monster is a cylinder as tall as <see cref="Height"/> says, with a nose; a structure
    /// is a low band round its greybox body (the map draws the body), rubble once fallen. A dead Claimant waiting to
    /// respawn is not drawn; a hidden one (Kesh in a Levy) is drawn in its team's pale colour. A Claimant with a model
    /// (<see cref="UnitModels"/>) is that instead, in the pose <see cref="UnitClips"/> says, and lies a while where it
    /// fell. A unit just hurt is drawn lighter for a moment (<see cref="HitScene.Flash"/>). Nothing is allocated per frame once the pool is as big as the most units drawn at once.
    /// </summary>
    public sealed class UnitViews : IDisposable
    {
        public const float ClaimantHeight = 1.8f;
        public const float LevyHeight = 1f;
        public const float MonsterHeight = 1.4f;
        public const float BandHeight = 0.3f;
        /// <summary>How far a structure's band stands out from its radius.</summary>
        public const float BandMargin = 0.25f;
        public const float RubbleHeight = 0.6f;
        public const float NoseLength = 0.5f;
        /// <summary>How near to white a unit is as it is hurt, and how much a painted model glows.</summary>
        public const float FlashWhite = 0.75f, FlashGlow = 0.55f;
        private static readonly int BaseColour = Shader.PropertyToID("_BaseColor"), Glow = Shader.PropertyToID("_Glow");

        private readonly Transform _parent;
        private readonly GreyboxMaterials _materials;
        private readonly Material _hidden1, _hidden2, _rubble;
        private readonly Mesh _cylinder, _nose;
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
            var cylinder = new MeshData();
            cylinder.AddCylinder(Vec2.Zero, 1f, 0f, 1f, 16);
            _cylinder = cylinder.ToMesh("Unit body");
            // A unit block in the sim's plane from y 0 to 1: forward (+Z in the world) from the body's edge.
            var nose = new MeshData();
            nose.AddPrism(new[] { new Vec2(-0.5f, 0f), new Vec2(0.5f, 0f), new Vec2(0.5f, 1f), new Vec2(-0.5f, 1f) }, 0f, 1f);
            _nose = nose.ToMesh("Unit nose");
        }

        /// <summary>Objects made so far, in use or put away.</summary>
        public int Created { get; private set; }
        public int Live => _live.Count;
        public int Pooled => _free.Count;

        public bool TryGet(UnitId id, out UnitObject view) => _live.TryGetValue(id, out view);

        /// <summary>How tall a kind is drawn (a structure's band; rubble is <see cref="RubbleHeight"/>).</summary>
        public static float Height(UnitKind kind) => kind switch
        {
            UnitKind.Claimant => ClaimantHeight,
            UnitKind.Levy => LevyHeight,
            UnitKind.Monster => MonsterHeight,
            UnitKind.Structure => BandHeight,
            _ => LevyHeight,
        };

        /// <summary>The material a unit is drawn in now.</summary>
        public Material Material(in SceneUnit u)
        {
            if (u.Kind == UnitKind.Structure && u.Dead) return _rubble;
            if (u.Hidden) return u.Team == TeamId.Team2 ? _hidden2 : _hidden1;
            return _materials.ForTeam(u.Team) ?? _rubble;
        }

        /// <param name="now">The frame's time in seconds, for the clips.</param>
        /// <param name="hits">Who was just hurt; null for nobody.</param>
        public void Apply(UnitScene scene, double now, HitScene? hits = null)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            _clips.Begin(now);
            for (int i = 0; i < scene.GoneCount; i++)
            {
                if (!_live.Remove(scene.Gone(i), out UnitObject view)) continue;
                Flash(view, _rubble, 0f); // its object is somebody else's next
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
                if (view.Kind == UnitKind.Unknown && u.Kind == UnitKind.Claimant) Model(view, scene.Looks[u.Archetype].Id);
                Place(view, u);
                if (hits != null) Flash(view, Material(u), hits.Flash(u.Id));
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
            view.Body.SetPropertyBlock(on ? _whiter : null);
            view.Nose.SetPropertyBlock(on ? _whiter : null);
        }

        /// <summary>Gives a Claimant just come its model, if there is one.</summary>
        private void Model(UnitObject view, string id)
        {
            if (!ClipSet.ByUnit.TryGetValue(id, out ClipSet clips)) return;
            view.Clips = clips;
            view.Model = _models.Take(id, view.Root.transform);
        }

        private void Place(UnitObject view, in SceneUnit u)
        {
            view.Kind = u.Kind;
            Transform t = view.Root.transform;
            t.localPosition = MapSpace.ToWorld(u.Position);
            // Facing is counter-clockwise from +X in the sim's plane; in the world that plane is x, z, so the direction
            // is (cos, 0, sin) and the rotation about +Y that turns +Z there.
            t.localRotation = Quaternion.LookRotation(new Vector3(Mathf.Cos(u.Facing), 0f, Mathf.Sin(u.Facing)), Vector3.up);

            if (view.Model != null)
            {
                view.Body.enabled = view.Nose.enabled = false;
                view.Model.Apply(in _clips.Pose(in u, view.Clips!), Material(u));
                return;
            }
            bool structure = u.Kind == UnitKind.Structure;
            bool drawn = !(u.Dead && !structure);
            view.Body.enabled = drawn;
            view.Nose.enabled = drawn && !structure;
            Transform body = view.Body.transform;
            float radius = structure && !u.Dead ? u.Radius + BandMargin : u.Radius;
            float height = structure && u.Dead ? RubbleHeight : Height(u.Kind);
            body.localScale = new Vector3(radius, height, radius);
            Material material = Material(u);
            if (view.Body.sharedMaterial != material) view.Body.sharedMaterial = material;
            if (view.Nose.sharedMaterial != material) view.Nose.sharedMaterial = material;
            Transform nose = view.Nose.transform;
            nose.localPosition = new Vector3(0f, height * 0.6f, radius);
            nose.localScale = new Vector3(radius * 0.5f, height * 0.25f, NoseLength);
        }

        private UnitObject Make()
        {
            Created++;
            var root = new GameObject("Unit");
            root.transform.SetParent(_parent, false);
            var bodyObject = new GameObject("Body");
            bodyObject.transform.SetParent(root.transform, false);
            MeshFilter bodyMesh = bodyObject.AddComponent<MeshFilter>();
            bodyMesh.sharedMesh = _cylinder;
            MeshRenderer body = bodyObject.AddComponent<MeshRenderer>();
            var noseObject = new GameObject("Nose");
            noseObject.transform.SetParent(root.transform, false);
            noseObject.AddComponent<MeshFilter>().sharedMesh = _nose;
            MeshRenderer nose = noseObject.AddComponent<MeshRenderer>();
            return new UnitObject(root, bodyMesh, body, nose);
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
            Destroy(_cylinder);
            Destroy(_nose);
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
