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
    /// Draws a <see cref="TowerScene"/> on the ground: a faint ring in its side's colour as far as a Bulwark shoots, and
    /// from the one that shoots at the player a beating line to a ring round the player's feet, its own ring bright.
    /// The shapes are <see cref="AimView"/>'s, reused; nothing allocates once as many rings have been shown.
    /// </summary>
    public sealed class TowersView : IDisposable
    {
        /// <summary>Just under what the player aims (<see cref="AimView.Lift"/>).</summary>
        public const float Lift = 0.06f;
        public const float RingEdge = 0.07f, RingFill = 0.02f, LineWidth = 0.18f, FeetRadius = 0.8f;
        /// <summary>How plain a ring is: the enemy's, the own side's, and that of one that shoots at the player.</summary>
        public const float EnemyAlpha = 0.45f, OwnAlpha = 0.18f, AimingAlpha = 0.95f;
        public const float BeatsPerSecond = 1.5f;

        private readonly GreyboxMaterials _colours;
        private readonly TeamId _team;
        private readonly Material _source;
        private readonly Mesh _mesh;
        private readonly List<AimView.Shape> _rings = new List<AimView.Shape>();

        /// <param name="team">The player's side.</param>
        public TowersView(Transform? parent, GreyboxMaterials colours, TeamId team)
        {
            _colours = colours ?? throw new ArgumentNullException(nameof(colours));
            _team = team;
            _source = Resources.Load<Material>(AimView.MaterialName);
            if (_source == null) throw new InvalidOperationException($"no {AimView.MaterialName} in Resources: tools/unity.sh setup makes it");
            Root = new GameObject("Towers");
            if (parent != null) Root.transform.SetParent(parent, false);
            _mesh = AimView.Square("Tower square");
            Line = new AimView.Shape("Line", Root.transform, _mesh, _source, 0.04f, 0.75f);
            Feet = new AimView.Shape("Feet", Root.transform, _mesh, _source, 0.1f, 0.12f);
        }

        public GameObject Root { get; }
        public IReadOnlyList<AimView.Shape> Rings => _rings;
        public AimView.Shape Line { get; }
        public AimView.Shape Feet { get; }

        public void Apply(TowerScene towers, double now)
        {
            if (towers == null) throw new ArgumentNullException(nameof(towers));
            var east = new Vec2(1f, 0f);
            for (int i = 0; i < towers.Count; i++)
            {
                if (i == _rings.Count) _rings.Add(new AimView.Shape("Ring", Root.transform, _mesh, _source, RingEdge, RingFill));
                ref readonly TowerReach t = ref towers[i];
                Color colour = _colours.SideColour(t.Team);
                if (t.Aims) colour = Hot(colour);
                colour.a = t.Aims ? AimingAlpha : t.Shown * (t.Team == _team ? OwnAlpha : EnemyAlpha);
                _rings[i].Show(t.Position, east, t.Reach, t.Reach, t.Reach, colour, Lift);
            }
            for (int i = towers.Count; i < _rings.Count; i++) _rings[i].Hide();

            if (towers.Aiming < 0)
            {
                Line.Hide();
                Feet.Hide();
                return;
            }
            ref readonly TowerReach aiming = ref towers[towers.Aiming];
            Color hot = Hot(_colours.SideColour(aiming.Team));
            hot.a = 0.7f + 0.3f * Mathf.Cos((float)(now * BeatsPerSecond % 1.0) * 2f * Mathf.PI);
            Feet.Show(towers.Own, east, FeetRadius, FeetRadius, FeetRadius, hot, Lift);
            Vec2 way = towers.Own - aiming.Position;
            float length = way.Length - FeetRadius;
            if (!(length > 0.1f))
            {
                Line.Hide();
                return;
            }
            way = way * (1f / way.Length);
            Line.Show(aiming.Position + way * (length * 0.5f), way, length * 0.5f, LineWidth * 0.5f, 0f, hot, Lift);
        }

        private static Color Hot(Color side) => Color.Lerp(side, Color.white, 0.35f);

        public void Dispose()
        {
            Object.DestroyImmediate(Root);
            foreach (AimView.Shape ring in _rings) Object.DestroyImmediate(ring.Material);
            _rings.Clear();
            Object.DestroyImmediate(Line.Material);
            Object.DestroyImmediate(Feet.Material);
            Object.DestroyImmediate(_mesh);
        }
    }
}
