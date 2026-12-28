using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// Pictures of the Claimants as they stand in the match, for the page they are chosen on: a small one of each, taken once,
    /// a few a frame, and a large one of whoever is looked at, who turns slowly. They stand far under the map, where
    /// nothing else is, before a camera of their own that draws only when told.
    /// </summary>
    public sealed class ClaimantPortraits : IDisposable
    {
        public const int SmallWidth = 176, SmallHeight = 224, LargeWidth = 720, LargeHeight = 900;
        /// <summary>Small ones taken in a frame: all fifty stand there within a third of a second.</summary>
        public const int EachFrame = 3;
        private const float Under = -400f;
        public static readonly Color Ground = new Color(0.105f, 0.09f, 0.125f);

        private readonly GameObject _root, _body;
        private readonly MeshFilter _mesh;
        private readonly MeshRenderer _drawn;
        private readonly Camera _camera;
        private readonly UnitViews _views;
        private readonly Material _side;
        private readonly TeamId _team;
        private readonly UnitModels _models = new UnitModels();
        private readonly RenderTexture _cell;
        private readonly Dictionary<string, RenderTexture> _small = new Dictionary<string, RenderTexture>(StringComparer.Ordinal);
        private UnitModel? _model;
        private string? _shown;

        /// <param name="views">Whose bodies are drawn: those painted here are not painted again in the match.</param>
        /// <param name="side">What a model wears of its side.</param>
        public ClaimantPortraits(Transform parent, UnitViews views, Material side, TeamId team)
        {
            _views = views ?? throw new ArgumentNullException(nameof(views));
            _side = side != null ? side : throw new ArgumentNullException(nameof(side));
            _team = team;
            _root = new GameObject("Portraits");
            _root.transform.SetParent(parent, false);
            _root.transform.position = new Vector3(0f, Under, 0f);
            _body = new GameObject("Body");
            _body.transform.SetParent(_root.transform, false);
            _mesh = _body.AddComponent<MeshFilter>();
            _drawn = _body.AddComponent<MeshRenderer>();
            _drawn.sharedMaterial = views.Painted;
            var holder = new GameObject("Camera");
            holder.transform.SetParent(_root.transform, false);
            _camera = holder.AddComponent<Camera>();
            _camera.enabled = false; // it draws when told
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Ground;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 20f;
            _cell = new RenderTexture(SmallWidth, SmallHeight, 24) { name = "Portrait", antiAliasing = 4 };
            Large = new RenderTexture(LargeWidth, LargeHeight, 24) { name = "Portrait large", antiAliasing = 4 };
        }

        public RenderTexture Large { get; }
        /// <summary>Small ones taken so far.</summary>
        public int Taken => _small.Count;

        /// <summary>The small picture of one, or null until it is taken.</summary>
        public Texture? Small(string id) => _small.TryGetValue(id, out RenderTexture picture) ? picture : null;

        /// <summary>Takes one's small picture: from the hat to the belt, half turned.</summary>
        /// <param name="height">How tall they are, in metres.</param>
        public void Take(string id, float height)
        {
            if (_small.ContainsKey(id)) return;
            Stand(id, height, 152f, 0f);
            Aim(0.80f * height, 0.76f * height);
            Shoot(_cell);
            var picture = new RenderTexture(SmallWidth, SmallHeight, 0) { name = "Portrait " + id };
            RenderTexture before = RenderTexture.active;
            Graphics.Blit(_cell, picture);
            RenderTexture.active = before; // it leaves its own there, and Unity warns when that goes
            _small[id] = picture;
        }

        /// <summary>Draws the large one of <paramref name="id"/>, whole, as it stands at this time: a small one is small in it, a big one fills it.</summary>
        public void Draw(string id, float height, double now)
        {
            Stand(id, height, 160f + 28f * Mathf.Sin((float)(now * 0.6 % (2 * Math.PI))), now);
            float room = Mathf.Max(height, UnitLooks.ClaimantHeight);
            Aim(0.61f * room, 1.36f * room);
            Shoot(Large);
        }

        private void Shoot(RenderTexture into)
        {
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return; // a test without a graphics card
            _camera.targetTexture = into;
            _camera.Render();
        }

        private void Stand(string id, float height, float turned, double now)
        {
            _body.transform.localScale = Vector3.one * (height / UnitLooks.HeightOf(id));
            if (_shown != id)
            {
                _shown = id;
                if (_model != null) _models.PutAway(_model);
                _model = ClipSet.ByUnit.ContainsKey(id) ? _models.Take(id, _body.transform) : null;
                _drawn.enabled = _model == null;
                if (_model == null) _mesh.sharedMesh = _views.Body(id, _team);
            }
            _body.transform.localRotation = Quaternion.Euler(0f, turned, 0f);
            if (_model == null) return;
            float length = ClipSet.ByUnit[id][Clip.Idle].Length;
            _model.Apply(new ClipPose { Clip = Clip.Idle, From = Clip.Idle, Weight = 1f, Shown = true, Time = (float)(now % length) }, _side);
        }

        /// <summary>From a little above, at this height of it, with so many metres from the picture's top to its foot.</summary>
        private void Aim(float height, float tall)
        {
            const float away = 7f;
            _camera.fieldOfView = 2f * Mathf.Rad2Deg * Mathf.Atan(0.5f * tall / away);
            _camera.transform.localPosition = new Vector3(0f, height + away * 0.16f, -away);
            _camera.transform.LookAt(_root.transform.position + new Vector3(0f, height, 0f));
        }

        public void Dispose()
        {
            _camera.targetTexture = null;
            _models.Dispose();
            foreach (RenderTexture picture in _small.Values) Destroy(picture);
            _small.Clear();
            Destroy(_cell);
            Destroy(Large);
            Destroy(_root);
        }

        private static void Destroy(Object thing)
        {
            if (Application.isPlaying) Object.Destroy(thing);
            else Object.DestroyImmediate(thing);
        }
    }
}
