using System;
using System.Collections.Generic;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowCrown.View
{
    /// <summary>
    /// The servants' passages (<see cref="Passage"/>): at home a stair down between two leaves thrown open, lit from
    /// below, in its side's ring; on the lane the grate it comes out by. When its keeper has fallen, both are boarded up
    /// and dark. Both teams' are drawn: where the enemy may come out is worth knowing. Nothing is allocated per frame.
    /// </summary>
    public sealed class PassagesView : IDisposable
    {
        public const float ExitRadius = 1.3f;

        /// <summary>One end of a passage as drawn.</summary>
        public sealed class End
        {
            public Passage Passage = null!;
            public GameObject Open = null!, Shut = null!;
        }

        private readonly Transform? _parent;
        private readonly GreyboxMaterials _colours;
        private readonly Material _material;
        private readonly List<End> _ends = new List<End>();
        private readonly List<Mesh> _meshes = new List<Mesh>();

        public PassagesView(Transform? parent, GreyboxMaterials colours, MapDefinition map)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            _parent = parent;
            _colours = colours ?? throw new ArgumentNullException(nameof(colours));
            _material = PalaceGrounds.Load(PalaceGrounds.Things);
            foreach (Passage p in map.Passages)
            {
                Color side = _colours.SideColour(p.Team);
                _ends.Add(new End { Passage = p, Open = Put("Door", p.Door, 0.8f, m => Door(m, side)), Shut = Put("Door, shut", p.Door, 0.12f, m => Boards(m, Passage.DoorRadius, side)) });
                _ends.Add(new End { Passage = p, Open = Put("Grate", p.Exit, 0.6f, m => Grate(m, side)), Shut = Put("Grate, shut", p.Exit, 0.12f, m => Boards(m, ExitRadius, side)) });
            }
        }

        /// <summary>A door and its grate by turns, as the map has the passages.</summary>
        public IReadOnlyList<End> Ends => _ends;

        public void Apply(MatchNews news)
        {
            if (news == null) throw new ArgumentNullException(nameof(news));
            for (int i = 0; i < _ends.Count; i++)
            {
                bool open = news.IsOpen(_ends[i].Passage);
                if (_ends[i].Open.activeSelf != open) _ends[i].Open.SetActive(open);
                if (_ends[i].Shut.activeSelf == open) _ends[i].Shut.SetActive(!open);
            }
        }

        // ---------------------------------------------------------------- shapes, 0.06 over the ground and up

        private static void Round(PaintedMesh mesh, float radius, Color side, float alight)
        {
            mesh.Place(Vec2.Zero, 0f, new Vec2(0f, -1f), 1f, 0.3f);
            mesh.Colour = PalaceProps.StoneDark * 0.8f;
            mesh.Ring(new Vector3(0f, 0.05f, 0f), 0f, radius, 28);
            mesh.Colour = side;
            mesh.Glow = alight;
            mesh.Ring(new Vector3(0f, 0.062f, 0f), radius - 0.2f, radius - 0.07f, 36);
            mesh.Still();
            mesh.Glow = 0f;
        }

        private static void Kerb(PaintedMesh mesh, float wide, float deep)
        {
            mesh.Colour = PalaceProps.Stone;
            mesh.Box(new Vector3(-wide * 0.5f - 0.1f, 0f, 0f), 0.2f, 0.26f, deep + 0.4f);
            mesh.Box(new Vector3(wide * 0.5f + 0.1f, 0f, 0f), 0.2f, 0.26f, deep + 0.4f);
            mesh.Box(new Vector3(0f, 0f, -deep * 0.5f - 0.1f), wide, 0.26f, 0.2f);
        }

        private static void Flat(PaintedMesh mesh, float left, float right, float near, float far, float height) =>
            mesh.Quad(new Vector3(left, height, near), new Vector3(right, height, near), new Vector3(right, height, far), new Vector3(left, height, far));

        /// <summary>Steps that go down, as they look from above: each darker, and candlelight on the lowest.</summary>
        private static void Door(PaintedMesh mesh, Color side)
        {
            const float wide = 1.5f, deep = 2f;
            const int steps = 6;
            Round(mesh, Passage.DoorRadius, side, 0.6f);
            for (int s = 0; s < steps; s++)
            {
                float t = s / (float)steps, near = deep * 0.5f - deep * t;
                mesh.Colour = Color.Lerp(PalaceProps.Stone * 0.8f, PalaceProps.Hex(0x15121A), t * 1.1f);
                Flat(mesh, -wide * 0.5f, wide * 0.5f, near - deep / steps + 0.06f, near, 0.075f);
                mesh.Colour = PalaceProps.Hex(0x0C0A10);
                Flat(mesh, -wide * 0.5f, wide * 0.5f, near - deep / steps, near - deep / steps + 0.06f, 0.075f);
            }
            mesh.Glow = 0.9f;
            mesh.Colour = PalaceProps.Candlelight * 0.85f;
            Flat(mesh, -wide * 0.36f, wide * 0.36f, -deep * 0.5f + 0.04f, -deep * 0.5f + 0.34f, 0.08f);
            mesh.Still();
            mesh.Glow = 0f;
            Kerb(mesh, wide, deep);
            foreach (float at in new[] { -1f, 1f }) // the leaves, thrown open
            {
                mesh.Colour = PalaceProps.Wood * 1.15f;
                mesh.Bar(new Vector3(at * 1.02f, 0.2f, -0.75f), new Vector3(at * 1.42f, 0.34f, -0.75f), 0.07f, 0.07f, 4);
                mesh.Box(new Vector3(at * 1.24f, 0.12f, 0f), 0.5f, 0.1f, deep * 0.86f);
                mesh.Colour = PalaceProps.Iron;
                mesh.Box(new Vector3(at * 1.24f, 0.2f, -0.5f), 0.52f, 0.05f, 0.12f);
                mesh.Box(new Vector3(at * 1.24f, 0.2f, 0.5f), 0.52f, 0.05f, 0.12f);
                PalaceProps.Candle(mesh, new Vector3(at * 0.98f, 0.26f, -1.05f), 0.09f, 0.3f, 0.5f + at * 0.2f);
            }
            mesh.Glow = 1f;
            mesh.Colour = PalaceProps.Candlelight;
            for (int m = 0; m < 6; m++) mesh.Mote(new Vector3(0.18f * (m % 3 - 1), 0.15f, -0.5f + 0.2f * (m % 2)), 0.03f, -1.8f, m / 6f);
            mesh.Still();
        }

        private static void Grate(PaintedMesh mesh, Color side)
        {
            const float wide = 1.1f;
            Round(mesh, ExitRadius, side, 0.35f);
            mesh.Glow = 0.5f;
            mesh.Colour = PalaceProps.Candlelight * 0.35f;
            Flat(mesh, -wide * 0.5f, wide * 0.5f, -wide * 0.5f, wide * 0.5f, 0.07f);
            mesh.Still();
            mesh.Glow = 0f;
            Kerb(mesh, wide, wide);
            mesh.Colour = PalaceProps.Iron;
            for (int b = 0; b < 5; b++) mesh.Box(new Vector3((b - 2) * 0.22f, 0.12f, 0f), 0.07f, 0.06f, wide);
            mesh.Box(new Vector3(0f, 0.16f, 0f), wide, 0.05f, 0.08f);
            PalaceProps.Candle(mesh, new Vector3(-0.68f, 0.26f, -0.62f), 0.07f, 0.2f, 0.7f);
        }

        private static void Boards(PaintedMesh mesh, float radius, Color side)
        {
            float wide = radius * 0.78f;
            Round(mesh, radius, Color.Lerp(side, PalaceProps.StoneDark, 0.6f), 0f);
            Kerb(mesh, wide, wide * 1.2f);
            for (int b = 0; b < 5; b++)
            {
                mesh.Colour = (b % 2 == 0 ? PalaceProps.Wood : PalaceProps.WoodPale) * 0.75f;
                mesh.Box(new Vector3((b - 2) * wide * 0.2f, 0.2f, 0f), wide * 0.18f, 0.08f, wide * 1.35f, (b * 7 % 5 - 2) * 2f);
            }
            mesh.Colour = PalaceProps.WoodPale * 0.7f;
            mesh.Box(new Vector3(0f, 0.28f, 0f), wide * 1.5f, 0.08f, 0.2f, 24f);
            mesh.Box(new Vector3(0f, 0.3f, 0f), wide * 1.5f, 0.08f, 0.2f, -21f);
        }

        private GameObject Put(string name, Vec2 at, float light, Action<PaintedMesh> paint)
        {
            var painted = new PaintedMesh(_ => light);
            paint(painted);
            Mesh mesh = painted.ToMesh(name);
            _meshes.Add(mesh);
            var thing = new GameObject(name);
            if (_parent != null) thing.transform.SetParent(_parent, false);
            thing.transform.localPosition = MapSpace.ToWorld(at);
            thing.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer renderer = thing.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return thing;
        }

        public void Dispose()
        {
            foreach (End end in _ends)
            {
                PalaceGrounds.DestroyNow(end.Open);
                PalaceGrounds.DestroyNow(end.Shut);
            }
            _ends.Clear();
            foreach (Mesh mesh in _meshes) PalaceGrounds.DestroyNow(mesh);
            _meshes.Clear();
        }
    }
}
