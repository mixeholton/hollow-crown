using System;
using System.Collections.Generic;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// One drawn model (docs/THEME.md §5). It never plays by itself: each frame it is put into the pose
    /// <see cref="UnitClips"/> says, a clip at a time in it, mixed with the clip before while one goes over into the next, and
    /// its legs in the run where it strikes or casts on the way.
    /// </summary>
    public sealed class UnitModel : IDisposable
    {
        public readonly string Id;
        public readonly GameObject Root;
        public readonly SkinnedMeshRenderer Renderer;

        private readonly Material[] _materials;
        private readonly int _teamSlot, _bodySlot;
        private readonly AnimationClipPlayable[] _clips = new AnimationClipPlayable[ClipSet.Count];
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimationLayerMixerPlayable _layers;
        private AnimationClipPlayable _run;
        private readonly AvatarMask _legs;
        private int _shown = -1, _from = -1;

        internal UnitModel(string id, GameObject root, GameObject figure, SkinnedMeshRenderer renderer, Material[] materials, int teamSlot, int bodySlot, AnimationClip[] clips)
        {
            Id = id;
            Root = root;
            Renderer = renderer;
            _materials = materials;
            _teamSlot = teamSlot;
            _bodySlot = bodySlot;
            Animator animator = figure.GetComponent<Animator>();
            if (animator == null) animator = figure.AddComponent<Animator>(); // a file without an avatar has none
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _graph = PlayableGraph.Create(id);
            _graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            _mixer = AnimationMixerPlayable.Create(_graph, clips.Length);
            for (int i = 0; i < clips.Length; i++)
            {
                _clips[i] = AnimationClipPlayable.Create(_graph, clips[i]);
                _clips[i].SetApplyFootIK(false);
                _graph.Connect(_clips[i], 0, _mixer, i);
            }
            _run = AnimationClipPlayable.Create(_graph, clips[(int)Clip.Run]);
            _run.SetApplyFootIK(false);
            _layers = AnimationLayerMixerPlayable.Create(_graph, 2);
            _graph.Connect(_mixer, 0, _layers, 0);
            _graph.Connect(_run, 0, _layers, 1);
            _layers.SetInputWeight(0, 1f);
            _layers.SetLayerMaskFromAvatarMask(1, _legs = LegsOf(figure.transform));
            AnimationPlayableOutput.Create(_graph, "pose", animator).SetSourcePlayable(_layers);
            _graph.Play();
        }

        /// <summary>The bones of art/blender/hc.py's skeleton from the thighs down, and nothing else.</summary>
        private static AvatarMask LegsOf(Transform figure)
        {
            // Not AddTransformPath: its paths begin at the scene's root, and the clips' at the figure.
            Transform[] parts = figure.GetComponentsInChildren<Transform>(true);
            var mask = new AvatarMask { hideFlags = HideFlags.HideAndDontSave, transformCount = parts.Length };
            for (int i = 0; i < parts.Length; i++)
            {
                string bone = parts[i].name, path = parts[i] == figure ? "" : bone;
                for (Transform up = parts[i]; up != figure && up.parent != figure; up = up.parent) path = up.parent.name + "/" + path;
                mask.SetTransformPath(i, path);
                mask.SetTransformActive(i, bone.StartsWith("thigh", StringComparison.Ordinal) || bone.StartsWith("shin", StringComparison.Ordinal) || bone.StartsWith("foot", StringComparison.Ordinal));
            }
            return mask;
        }

        /// <summary>The material its <c>Team</c> surfaces are drawn in.</summary>
        public Material? Team => _materials[_teamSlot];

        public void Apply(in ClipPose pose, Material team)
        {
            if (_materials[_teamSlot] != team)
            {
                _materials[_teamSlot] = team;
                Renderer.sharedMaterials = _materials;
            }
            if (Root.activeSelf != pose.Shown) Root.SetActive(pose.Shown);
            if (!pose.Shown) return;
            int clip = (int)pose.Clip, from = (int)pose.From;
            if (_shown >= 0) _mixer.SetInputWeight(_shown, 0f);
            if (_from >= 0) _mixer.SetInputWeight(_from, 0f);
            if (from != clip)
            {
                _clips[from].SetTime(pose.FromTime);
                _mixer.SetInputWeight(from, 1f - pose.Weight);
            }
            _clips[clip].SetTime(pose.Time);
            _mixer.SetInputWeight(clip, from != clip ? pose.Weight : 1f);
            (_shown, _from) = (clip, from);
            _layers.SetInputWeight(1, pose.Legs);
            if (pose.Legs > 0f) _run.SetTime(pose.LegsTime);
            _graph.Evaluate(0f);
        }

        /// <summary>Lit up from within for a moment, its painted and its team's surfaces; as it is with null.</summary>
        public void Flash(MaterialPropertyBlock? painted, MaterialPropertyBlock? team)
        {
            Renderer.SetPropertyBlock(painted, _bodySlot);
            Renderer.SetPropertyBlock(team, _teamSlot);
        }

        public void Dispose()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (Application.isPlaying) Object.Destroy(_legs);
            else Object.DestroyImmediate(_legs);
            if (Root == null) return;
            if (Application.isPlaying) Object.Destroy(Root);
            else Object.DestroyImmediate(Root);
        }
    }

    /// <summary>
    /// The models of the units that have one: Resources/Models/&lt;content id&gt;, made by art/blender. Loaded when first
    /// asked for; one put away is given out again. A unit without a model stays a greybox shape.
    /// </summary>
    public sealed class UnitModels : IDisposable
    {
        public const string Folder = "Models";
        /// <summary>The surfaces a model's file names: painted, in its team's colour, and alight.</summary>
        public const string Body = "Body", TeamSurface = "Team", Glow = "Glow";

        private sealed class Source
        {
            public readonly GameObject Prefab;
            public readonly AnimationClip[] Clips;
            public readonly Stack<UnitModel> Free = new Stack<UnitModel>();

            public Source(GameObject prefab, AnimationClip[] clips)
            {
                Prefab = prefab;
                Clips = clips;
            }
        }

        private readonly Dictionary<string, Source> _sources = new Dictionary<string, Source>(StringComparer.Ordinal);
        private readonly List<UnitModel> _made = new List<UnitModel>();
        private Material? _body, _glow;

        /// <summary>Models made so far, in use or put away.</summary>
        public int Created => _made.Count;

        public static bool Has(string id) => ClipSet.ByUnit.ContainsKey(id);

        /// <summary>A model of <paramref name="id"/>, which <see cref="Has"/> one, as a child of <paramref name="parent"/>.</summary>
        public UnitModel Take(string id, Transform parent)
        {
            if (!_sources.TryGetValue(id, out Source source)) _sources[id] = source = Load(id);
            UnitModel model;
            if (source.Free.Count > 0) model = source.Free.Pop();
            else _made.Add(model = Make(id, source));
            model.Root.transform.SetParent(parent, false);
            model.Root.SetActive(true);
            return model;
        }

        /// <summary>Loads and makes one that will be asked for, unless one is there.</summary>
        public void Prepare(string id, Transform parent)
        {
            if (!_sources.ContainsKey(id)) PutAway(Take(id, parent));
        }

        public void PutAway(UnitModel model)
        {
            model.Root.SetActive(false);
            _sources[model.Id].Free.Push(model);
        }

        private static Source Load(string id)
        {
            string path = Folder + "/" + id;
            var prefab = Resources.Load<GameObject>(path);
            if (prefab == null) throw new InvalidOperationException($"no model at Resources/{path}");
            var clips = new AnimationClip[ClipSet.Count];
            foreach (AnimationClip clip in Resources.LoadAll<AnimationClip>(path))
                if (Enum.TryParse(clip.name.Substring(clip.name.LastIndexOf('|') + 1), ignoreCase: true, out Clip which)) clips[(int)which] = clip;
            for (int i = 0; i < clips.Length; i++)
                if (clips[i] == null) throw new InvalidOperationException($"Resources/{path} has no clip {(Clip)i}");
            return new Source(prefab, clips);
        }

        private UnitModel Make(string id, Source source)
        {
            if (_body == null) _body = Surface(Body);
            if (_glow == null) _glow = Surface(Glow);
            // The file's own top object may be turned (Blender's up is Z), so it goes inside one that is not.
            var root = new GameObject(id);
            GameObject figure = Object.Instantiate(source.Prefab, root.transform, false);
            var renderer = root.GetComponentInChildren<SkinnedMeshRenderer>();
            // It lies down, throws and kneels far outside the box round its rest pose.
            renderer.localBounds = new Bounds(renderer.localBounds.center, Vector3.one * 6f);
            Material[] materials = renderer.sharedMaterials;
            int team = -1, body = -1;
            for (int i = 0; i < materials.Length; i++)
            {
                string name = materials[i].name;
                if (name == Body) materials[body = i] = _body;
                else if (name == Glow) materials[i] = _glow;
                else if (name == TeamSurface) team = i;
                else throw new InvalidOperationException($"{id} has a surface {name}: a model has {Body}, {TeamSurface} and {Glow}");
            }
            if (team < 0) throw new InvalidOperationException($"{id} shows no team: no surface {TeamSurface}");
            if (body < 0) throw new InvalidOperationException($"{id} has nothing painted: no surface {Body}");
            renderer.sharedMaterials = materials;
            return new UnitModel(id, root, figure, renderer, materials, team, body, source.Clips);
        }

        private static Material Surface(string name)
        {
            var material = Resources.Load<Material>(Folder + "/" + name);
            return material != null ? material : throw new InvalidOperationException($"no material Resources/{Folder}/{name} (tools/unity.sh setup makes it)");
        }

        public void Dispose()
        {
            foreach (UnitModel model in _made) model.Dispose();
            _made.Clear();
            _sources.Clear();
        }
    }
}
