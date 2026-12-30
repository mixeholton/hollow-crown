using System;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Maps;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// The minimap (M6 HUD e) in the bottom right corner: the map's walls, brush and lanes, drawn once; the fog
    /// over what the team does not see now (<see cref="TeamFog"/>), a pixel to a cell; a mark for each <see cref="MapDot"/> of the <see cref="MiniMap"/> in the colours of the bars; the Crown in gold; and the ground
    /// the camera shows, outlined. Call <see cref="Apply"/> after the camera has moved. The clicks on it are
    /// <see cref="HudInput"/>'s. Nothing is allocated per frame.
    /// </summary>
    public sealed class MiniMapView : IDisposable
    {
        /// <summary>HUD units (1080 to the screen's height) to a metre of map.</summary>
        public const float Scale = 1.6f;
        public const float Margin = 12f;
        public const float ClaimantRadius = 7f, LevyRadius = 2.2f, MonsterRadius = 3.6f, GreatRadius = 6f, DeviceRadius = 3f, StructureRadius = 3.6f, CrownRadius = 4.5f, DoorRadius = 3f, Outline = 1.6f;
        /// <summary>How much of its colour the mark of an enemy last seen keeps.</summary>
        public const float RememberedAlpha = 0.45f;

        public static readonly Color32
            GroundColour = new Color32(74, 88, 76, 255), LaneColour = new Color32(140, 128, 98, 255), BrushColour = new Color32(44, 122, 56, 255),
            WallColour = new Color32(20, 19, 25, 255), OutlineColour = new Color32(8, 8, 12, 255), OwnOutline = new Color32(245, 245, 250, 255),
            CrownColour = new Color32(244, 206, 84, 255), GreatColour = PalaceProps.Candlelight, DoorColour = new Color32(236, 214, 178, 255), EyeColour = new Color32(240, 240, 245, 220),
            FogColour = new Color32(6, 6, 12, 165), ClearColour = new Color32(6, 6, 12, 0);

        private static readonly Vector2[] Square = Polygon(4, Mathf.PI / 4f, Mathf.Sqrt(2f)), Diamond = Polygon(4, 0f, 1.25f), Disc = Polygon(14, 0f, 1f);

        private readonly MiniMap _map;
        private readonly MeshData _ground = new MeshData();
        private readonly Color32[] _groundColours;
        private readonly VisualElement _marks, _eye, _veil;
        private readonly TeamFog _fog;
        private readonly Color32[] _cells;
        private int _fogUpdate = -1;
        // Two squares a unit, two discs a Claimant, the Crown; twelve ends of passages at two diamonds each.
        private readonly Vector2[] _points = new Vector2[2 * Snapshot.MaxUnits * 8 + 4 * Snapshot.MaxClaimants * 2 * 14 + 8 + 96];
        private readonly Color32[] _colours = new Color32[2 * Snapshot.MaxUnits * 8 + 4 * Snapshot.MaxClaimants * 2 * 14 + 8 + 96];
        private readonly int[] _sides = new int[4 * Snapshot.MaxUnits + 8 * Snapshot.MaxClaimants + 2 + 24];
        private int _pointCount, _shapeCount;
        private readonly Vec2[] _corners = new Vec2[4];

        /// <param name="screen">The HUD's screen (<see cref="OwnHudView.Screen"/>).</param>
        public MiniMapView(VisualElement screen, MapDefinition map, MiniMap model, TeamFog fog)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            if (map == null) throw new ArgumentNullException(nameof(map));
            _map = model ?? throw new ArgumentNullException(nameof(model));
            _fog = fog ?? throw new ArgumentNullException(nameof(fog));

            Window = HudOrnaments.Plate(new VisualElement { name = "minimap" }, OwnHudView.Trim);
            Window.style.paddingLeft = Window.style.paddingRight = Window.style.paddingTop = Window.style.paddingBottom = 8;
            Window.style.position = Position.Absolute;
            Window.style.right = Window.style.bottom = Margin;
            screen.Add(Window);
            Map = new VisualElement { pickingMode = PickingMode.Ignore };
            Map.style.width = map.Width * Scale;
            Map.style.height = map.Height * Scale;
            Map.style.backgroundColor = (Color)GroundColour;
            Map.style.overflow = Overflow.Hidden; // the camera sees past the map's edge
            Window.Add(Map);

            foreach (Lane lane in map.Lanes) _ground.AddStrip(lane.Waypoints, MapGreybox.LaneWidth, 0f);
            int lanes = _ground.Vertices.Count;
            foreach (Vec2[] patch in map.Brush) _ground.AddFlat(patch, 0f);
            int brush = _ground.Vertices.Count;
            foreach (Vec2[] wall in map.Walls) _ground.AddFlat(wall, 0f);
            _groundColours = new Color32[_ground.Vertices.Count];
            for (int i = 0; i < _groundColours.Length; i++) _groundColours[i] = i < lanes ? LaneColour : i < brush ? BrushColour : WallColour;

            Layer(DrawGround);
            // Bigger than UI Toolkit takes into its atlas, so a change to the texture is a change on screen.
            Fog = new Texture2D(fog.Columns, fog.Rows, TextureFormat.RGBA32, false)
            {
                name = "Fog", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave,
            };
            _cells = new Color32[fog.Columns * fog.Rows];
            _veil = new VisualElement { pickingMode = PickingMode.Ignore };
            _veil.style.position = Position.Absolute;
            _veil.style.left = _veil.style.bottom = 0; // cells count from the south west; the last ones may hang over
            _veil.style.width = fog.Columns * fog.CellSize * Scale;
            _veil.style.height = fog.Rows * fog.CellSize * Scale;
            _veil.style.backgroundImage = new StyleBackground(Fog);
            _veil.style.backgroundSize = new BackgroundSize(Length.Percent(100f), Length.Percent(100f));
            Map.Add(_veil);
            Under = Layer(null);
            _marks = Layer(DrawMarks);
            Over = Layer(null);
            _eye = Layer(DrawEye);
        }

        /// <summary>The whole of it, border and all: a click here is no order on the ground behind it.</summary>
        public VisualElement Window { get; }
        /// <summary>The map itself.</summary>
        public VisualElement Map { get; }

        /// <summary>For what others put on the map (at <see cref="At"/>): under everybody's marks, and over them.</summary>
        public VisualElement Under { get; }
        public VisualElement Over { get; }

        /// <summary>The fog as drawn: a pixel to a cell of <see cref="TeamFog"/>, from the south west.</summary>
        public Texture2D Fog { get; }

        /// <summary>The camera's view is outlined; not before the first <see cref="Apply"/> with one.</summary>
        public bool HasEye { get; private set; }
        /// <summary>The ground at the corners of the camera's view, from its bottom left, clockwise.</summary>
        public Vec2 Corner(int index) => _corners[index];

        /// <summary>The ground at a place of the HUD; for one off the map, the nearest on it.</summary>
        public Vec2 GroundAt(Vector2 place)
        {
            Rect r = Map.worldBound;
            return r.width > 0f && r.height > 0f ? _map.ToGround(new Vec2((place.x - r.x) / r.width, (place.y - r.y) / r.height)) : _map.ToGround(new Vec2(0.5f, 0.5f));
        }

        /// <summary>Where on the HUD a ground point is.</summary>
        public Vector2 PlaceOf(Vec2 ground)
        {
            Rect r = Map.worldBound;
            Vec2 share = _map.ToMap(ground);
            return new Vector2(r.x + share.X * r.width, r.y + share.Y * r.height);
        }

        public void Apply(Camera? camera)
        {
            ApplyFog();
            _pointCount = 0;
            _shapeCount = 0;
            foreach (Vec2 door in _map.Doors) // under everybody
            {
                Vector2 at = At(door);
                Shape(Diamond, at, DoorRadius + Outline, OutlineColour);
                Shape(Diamond, at, DoorRadius, DoorColour);
            }
            for (int i = 0; i < _map.Count; i++) Mark(in _map[i]);
            if (_map.Crown is Vec2 crown)
            {
                Vector2 at = At(crown);
                Shape(Diamond, at, CrownRadius + Outline, OutlineColour);
                Shape(Diamond, at, CrownRadius, CrownColour);
            }
            _marks.MarkDirtyRepaint();
            if (camera == null) return;
            bool seen = true;
            for (int i = 0; i < 4; i++) // bottom left, top left, top right, bottom right
                seen &= GroundPick.TryPick(camera.ViewportPointToRay(new Vector3(i < 2 ? 0f : 1f, i == 0 || i == 3 ? 0f : 1f)), out _corners[i]);
            HasEye = seen;
            _eye.MarkDirtyRepaint();
        }

        public void Dispose() => Object.DestroyImmediate(Fog);

        /// <summary>Ten times a second, when the fog has been worked out anew.</summary>
        private void ApplyFog()
        {
            if (_fogUpdate == _fog.Updates) return;
            _fogUpdate = _fog.Updates;
            int cell = 0;
            for (int row = 0; row < _fog.Rows; row++)
                for (int column = 0; column < _fog.Columns; column++)
                    _cells[cell++] = _fog.Sees(column, row) ? ClearColour : FogColour;
            Fog.SetPixels32(_cells);
            Fog.Apply(false);
            _veil.MarkDirtyRepaint();
        }

        private void Mark(in MapDot dot)
        {
            Vector2 at = At(dot.Position);
            Color32 colour = UnitBarsView.Colour(dot.Side);
            switch (dot.Kind)
            {
                case UnitKind.Claimant:
                    if (dot.Remembered)
                    {
                        colour.a = (byte)(255f * RememberedAlpha);
                        Shape(Disc, at, ClaimantRadius, colour);
                        break;
                    }
                    Shape(Disc, at, ClaimantRadius + Outline, dot.Side == BarSide.Own ? OwnOutline : OutlineColour);
                    Shape(Disc, at, ClaimantRadius, colour);
                    break;
                case UnitKind.Structure:
                    float radius = Mathf.Max(StructureRadius, dot.Radius * Scale);
                    Shape(Square, at, radius + Outline, OutlineColour);
                    Shape(Square, at, radius, colour);
                    break;
                case UnitKind.Monster when dot.Great != GreatMonster.None:
                    Shape(Diamond, at, GreatRadius + Outline, OutlineColour);
                    Shape(Diamond, at, GreatRadius, GreatColour);
                    break;
                case UnitKind.Monster:
                    Shape(Diamond, at, MonsterRadius, colour);
                    break;
                case UnitKind.Device:
                    Shape(Diamond, at, DeviceRadius + 1f, OutlineColour);
                    Shape(Diamond, at, DeviceRadius, colour);
                    break;
                default:
                    Shape(Square, at, LevyRadius, colour);
                    break;
            }
        }

        /// <summary>Where on <see cref="Map"/> a ground point is, for what others put on it.</summary>
        public Vector2 At(Vec2 ground)
        {
            Rect r = _marks.contentRect;
            Vec2 share = _map.ToMap(ground);
            return new Vector2(share.X * r.width, share.Y * r.height);
        }

        private void Shape(Vector2[] shape, Vector2 at, float radius, Color32 colour)
        {
            if (_pointCount + shape.Length > _points.Length || _shapeCount == _sides.Length) return; // cannot happen: room for every unit
            foreach (Vector2 p in shape)
            {
                _points[_pointCount] = at + p * radius;
                _colours[_pointCount++] = colour;
            }
            _sides[_shapeCount++] = shape.Length;
        }

        private void DrawMarks(MeshGenerationContext context)
        {
            if (_shapeCount == 0) return;
            MeshWriteData mesh = context.Allocate(_pointCount, (_pointCount - 2 * _shapeCount) * 3);
            for (int i = 0; i < _pointCount; i++) Corner(mesh, _points[i], _colours[i]);
            int first = 0;
            for (int s = 0; s < _shapeCount; first += _sides[s++])
                for (int i = 1; i + 1 < _sides[s]; i++)
                    Triangle(mesh, first, first + i, first + i + 1);
        }

        private void DrawGround(MeshGenerationContext context)
        {
            Rect r = context.visualElement.contentRect;
            MeshWriteData mesh = context.Allocate(_ground.Vertices.Count, _ground.Triangles.Count);
            for (int i = 0; i < _groundColours.Length; i++)
            {
                Vec2 share = _map.ToMap(MapSpace.ToSim(_ground.Vertices[i]));
                Corner(mesh, new Vector2(share.X * r.width, share.Y * r.height), _groundColours[i]);
            }
            foreach (int index in _ground.Triangles) mesh.SetNextIndex((ushort)index);
        }

        private void DrawEye(MeshGenerationContext context)
        {
            if (!HasEye) return;
            const float half = 0.8f;
            MeshWriteData mesh = context.Allocate(16, 24);
            for (int i = 0; i < 4; i++)
            {
                Vector2 a = At(_corners[i]), b = At(_corners[(i + 1) % 4]);
                Vector2 along = (b - a).normalized * half, side = new Vector2(-along.y, along.x);
                Corner(mesh, a - along - side, EyeColour);
                Corner(mesh, b + along - side, EyeColour);
                Corner(mesh, b + along + side, EyeColour);
                Corner(mesh, a - along + side, EyeColour);
            }
            for (int i = 0; i < 4; i++)
            {
                Triangle(mesh, i * 4, i * 4 + 1, i * 4 + 2);
                Triangle(mesh, i * 4, i * 4 + 2, i * 4 + 3);
            }
        }

        private static void Corner(MeshWriteData mesh, Vector2 at, Color32 colour) =>
            mesh.SetNextVertex(new Vertex { position = new Vector3(at.x, at.y, Vertex.nearZ), tint = colour });

        private static void Triangle(MeshWriteData mesh, int a, int b, int c)
        {
            mesh.SetNextIndex((ushort)a);
            mesh.SetNextIndex((ushort)b);
            mesh.SetNextIndex((ushort)c);
        }

        private VisualElement Layer(Action<MeshGenerationContext>? draw)
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.left = layer.style.right = layer.style.top = layer.style.bottom = 0;
            if (draw != null) layer.generateVisualContent += draw;
            Map.Add(layer);
            return layer;
        }

        /// <summary>A regular polygon round the middle, clockwise as the screen shows it.</summary>
        private static Vector2[] Polygon(int sides, float turn, float radius)
        {
            var points = new Vector2[sides];
            for (int i = 0; i < sides; i++)
            {
                float angle = turn + 2f * Mathf.PI * i / sides;
                points[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            }
            return points;
        }
    }
}
