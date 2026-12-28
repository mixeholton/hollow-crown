using System;
using System.Collections.Generic;
using HollowCrown.Client;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace HollowCrown.View
{
    /// <summary>
    /// Draws a <see cref="FieldScene"/> (M7): each missile as a drop of light with its tail behind it, in its ability's
    /// colour with its side's round it, and each circle on the ground as large as it hits. A skillshot flies at breast
    /// height, and under it lies a mark of its side as wide as it hits, for where on the ground it really is. A wall raised
    /// during the match is of stones (<see cref="RaisedWallShapes"/>) that come up out of the ground where it really stands,
    /// with its side's colour as a strip along the top and an edge round its foot: little enough to see the fight. The objects
    /// are used again from frame to frame, the first for the first missile and so on, and nothing is allocated once there
    /// are as many as were ever shown at once.
    /// </summary>
    public sealed class FieldView : IDisposable
    {
        public const string MissileMaterial = "Missile", AreaMaterial = "Area";
        /// <summary>How high a missile flies.</summary>
        public const float FlightHeight = 1.1f;
        /// <summary>Over the lanes and places, under the aim: that is what the player is doing now.</summary>
        public const float AreaLift = 0.055f, MarkLift = 0.06f;
        /// <summary>A missile's tail, in radii of its head.</summary>
        public const float Tail = 6f;
        /// <summary>A circle fades out over its last moments.</summary>
        public const float FadeSeconds = 0.25f;
        /// <summary>A raised wall's height to the top of its battlements: low enough to see who stands behind it.</summary>
        public const float RaisedHeight = 1.25f, StripWidth = 0.24f, FootMargin = 0.09f, FootHeight = 0.06f;
        /// <summary>A wall thinner than this is a heap of stones thrown down, not masonry.</summary>
        public const float LooseBelow = 0.9f;
        /// <summary>And thinner than this a felled trunk, so high.</summary>
        public const float TrunkBelow = 0.75f, TrunkHeight = 0.85f;
        public const float CurtainHeight = 1.6f, RodHeight = 0.14f, RodMargin = 0.08f;
        /// <summary>A raised wall comes up at once and goes down over its last moments, but is never wholly gone: it stops everybody from the first moment to the last.</summary>
        public const float RiseSeconds = 0.22f, SinkSeconds = 0.25f, SunkShare = 0.25f;
        public const float Harms = 0f, Helps = 1f, IsLantern = 2f, IsDark = 3f, IsFurrow = 4f;
        /// <summary>Edith's curtain: dark plum, darker than anything it could be taken for.</summary>
        public const int CurtainColour = 0x5E4560;
        private const int Around = 10;

        private static readonly int Side = Shader.PropertyToID("_Side"), TailOf = Shader.PropertyToID("_Tail"), Colour = Shader.PropertyToID("_BaseColor"),
            Inside = Shader.PropertyToID("_Inside"), Radius = Shader.PropertyToID("_Radius"), Ripe = Shader.PropertyToID("_Ripe"),
            Fade = Shader.PropertyToID("_Fade"), Kind = Shader.PropertyToID("_Kind");

        /// <summary>A missile's object, and the mark on the ground under it.</summary>
        public sealed class Missile
        {
            public readonly GameObject Object;
            public readonly MeshRenderer Renderer;
            public readonly AimView.Shape Mark;

            internal Missile(GameObject o, MeshRenderer renderer, AimView.Shape mark) => (Object, Renderer, Mark) = (o, renderer, mark);
            public bool Shown => Object.activeSelf;
        }

        /// <summary>A circle's object, with its own material.</summary>
        public sealed class Circle
        {
            public readonly GameObject Object;
            public readonly Material Material;

            internal Circle(GameObject o, Material material) => (Object, Material) = (o, material);
            public bool Shown => Object.activeSelf;
        }

        /// <summary>A raised wall's object: its stones, a trunk, or a curtain's folds, the band along its top, and the edge round its foot.</summary>
        public sealed class Block
        {
            public readonly GameObject Object;
            public readonly MeshRenderer Stone, Cap, Foot;
            public readonly MeshFilter Shape;

            internal Block(GameObject o, MeshRenderer stone, MeshRenderer cap, MeshRenderer foot) => (Object, Stone, Cap, Foot, Shape) = (o, stone, cap, foot, stone.GetComponent<MeshFilter>());
            public bool Shown => Object.activeSelf;
        }

        private readonly GreyboxMaterials _materials;
        private readonly Material _missile, _area, _mark, _cloth, _stones;
        private readonly Mesh _drop, _square, _box, _folds, _heap, _trunk;
        private readonly Mesh?[] _masonry = new Mesh?[RaisedWallShapes.Most + 1]; // by how many stones long
        private readonly List<Missile> _missiles = new List<Missile>();
        private readonly List<Circle> _circles = new List<Circle>();
        private readonly List<Block> _blocks = new List<Block>();
        /// <summary>By the ability's colour and the side: missiles of a kind share one.</summary>
        private readonly Dictionary<int, Material> _colours = new Dictionary<int, Material>();

        /// <param name="materials">As the player sees them (<see cref="GreyboxMaterials.SeenBy"/>): the own side blue.</param>
        public FieldView(Transform? parent, GreyboxMaterials materials)
        {
            _materials = materials ?? throw new ArgumentNullException(nameof(materials));
            _missile = Load(MissileMaterial);
            _area = Load(AreaMaterial);
            _mark = Load(AimView.MaterialName);
            Root = new GameObject("Field");
            if (parent != null) Root.transform.SetParent(parent, false);
            _drop = Drop();
            _square = AimView.Square("Field square");
            var box = new MeshData();
            box.AddPrism(new[] { new Vec2(-0.5f, -0.5f), new Vec2(0.5f, -0.5f), new Vec2(0.5f, 0.5f), new Vec2(-0.5f, 0.5f) }, 0f, 1f);
            _box = box.ToMesh("Box");
            _folds = Folds();
            _stones = PalaceGrounds.Load(PalaceGrounds.Things);
            _heap = RaisedWallShapes.Heap();
            _trunk = RaisedWallShapes.Trunk();
            for (int n = RaisedWallShapes.Fewest; n <= RaisedWallShapes.Most; n += 2) _masonry[n] = RaisedWallShapes.Masonry(n);
            Material wall = materials.Wall ?? throw new ArgumentException("no material for walls", nameof(materials));
            _cloth = new Material(wall) { name = "Curtain", color = Rgb(CurtainColour) };
        }

        public GameObject Root { get; }
        /// <summary>How many are shown, and how many objects there are.</summary>
        public int Missiles { get; private set; }
        public int Circles { get; private set; }
        public int Blocks { get; private set; }
        public Block BlockAt(int index) => _blocks[index];
        public int MissilesMade => _missiles.Count;
        public int CirclesMade => _circles.Count;
        public Missile MissileAt(int index) => _missiles[index];
        public Circle CircleAt(int index) => _circles[index];

        public static Color Rgb(int colour) => new Color((colour >> 16 & 255) / 255f, (colour >> 8 & 255) / 255f, (colour & 255) / 255f);

        /// <summary>A side's colour as this player sees it.</summary>
        public Color SideColour(TeamId team) => _materials.SideColour(team);

        public void Apply(FieldScene scene)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            for (int i = 0; i < scene.ShotCount; i++)
            {
                if (i == _missiles.Count) _missiles.Add(MakeMissile());
                Show(_missiles[i], in scene.Shot(i));
            }
            for (int i = scene.ShotCount; i < Missiles; i++)
            {
                _missiles[i].Object.SetActive(false);
                _missiles[i].Mark.Hide();
            }
            Missiles = scene.ShotCount;

            for (int i = 0; i < scene.AreaCount; i++)
            {
                if (i == _circles.Count) _circles.Add(MakeCircle());
                Show(_circles[i], in scene.Area(i));
            }
            for (int i = scene.AreaCount; i < Circles; i++) _circles[i].Object.SetActive(false);
            Circles = scene.AreaCount;

            for (int i = 0; i < scene.WallCount; i++)
            {
                if (i == _blocks.Count) _blocks.Add(MakeBlock());
                Show(_blocks[i], in scene.Wall(i));
            }
            for (int i = scene.WallCount; i < Blocks; i++) _blocks[i].Object.SetActive(false);
            Blocks = scene.WallCount;
        }

        private void Show(Block b, in SceneWall wall)
        {
            Vec2 along = wall.To - wall.From;
            Transform t = b.Object.transform;
            t.localPosition = MapSpace.ToWorld((wall.From + wall.To) * 0.5f);
            t.localRotation = Quaternion.LookRotation(MapSpace.ToWorld(along), Vector3.up);
            float length = along.Length, rest = 1f - Mathf.Clamp01(wall.Age / RiseSeconds), there = Mathf.Min(1f - rest * rest, wall.Left / SinkSeconds);
            float share = Mathf.Lerp(SunkShare, 1f, there);
            bool loose = wall.Thickness < LooseBelow;
            Mesh shape = wall.Cloth ? _folds : wall.Thickness < TrunkBelow ? _trunk : loose ? _heap : _masonry[RaisedWallShapes.StonesFor(length)]!;
            if (b.Shape.sharedMesh != shape) b.Shape.sharedMesh = shape;
            Material stuff = wall.Cloth ? _cloth : _stones;
            if (b.Stone.sharedMaterial != stuff) b.Stone.sharedMaterial = stuff;
            Transform stone = b.Stone.transform, cap = b.Cap.transform;
            if (wall.Cloth) // let down from its rod
            {
                float height = CurtainHeight * share;
                stone.localPosition = Vector3.zero;
                stone.localScale = new Vector3(wall.Thickness, height, length);
                cap.localPosition = new Vector3(0f, height, 0f);
                cap.localScale = new Vector3(wall.Thickness + 2f * RodMargin, RodHeight, length + 2f * RodMargin);
            }
            else // out of the ground
            {
                float high = wall.Thickness < TrunkBelow ? TrunkHeight : RaisedHeight, below = (share - 1f) * high;
                stone.localPosition = new Vector3(0f, below, 0f);
                stone.localScale = new Vector3(wall.Thickness, high, length);
                cap.localPosition = new Vector3(0f, below + RaisedWallShapes.WalkAt * RaisedHeight - 0.035f, 0f);
                cap.localScale = new Vector3(StripWidth, 0.05f, length - 0.1f);
                b.Foot.transform.localScale = new Vector3(wall.Thickness + 2f * FootMargin, FootHeight, length + 2f * FootMargin);
            }
            bool top = wall.Cloth || !loose;
            if (b.Cap.enabled != top) b.Cap.enabled = top;
            if (b.Foot.enabled == wall.Cloth) b.Foot.enabled = !wall.Cloth;
            Material? side = _materials.ForTeam(wall.Team);
            if (b.Cap.sharedMaterial != side) b.Cap.sharedMaterial = b.Foot.sharedMaterial = side;
            if (!b.Object.activeSelf) b.Object.SetActive(true);
        }

        private void Show(Missile m, in SceneShot shot)
        {
            Transform t = m.Object.transform;
            t.localPosition = MapSpace.ToWorld(shot.Position, FlightHeight);
            if (shot.Way.LengthSquared > 0f) t.localRotation = Quaternion.LookRotation(MapSpace.ToWorld(shot.Way), Vector3.up);
            t.localScale = new Vector3(shot.Radius, shot.Radius, shot.Radius);
            Material material = MaterialOf(shot.Look.Colour, shot.Team);
            if (m.Renderer.sharedMaterial != material) m.Renderer.sharedMaterial = material;
            if (!m.Object.activeSelf) m.Object.SetActive(true);
            if (shot.Kind != ProjectileKind.Line)
            {
                m.Mark.Hide(); // it hits its target, wherever that goes
                return;
            }
            Color side = SideColour(shot.Team);
            side.a = 0.8f;
            m.Mark.Show(shot.Position, new Vec2(1f, 0f), shot.Radius, shot.Radius, shot.Radius, side, MarkLift);
        }

        private void Show(Circle c, in SceneArea area)
        {
            Transform t = c.Object.transform;
            t.localPosition = MapSpace.ToWorld(area.Centre, AreaLift);
            t.localScale = new Vector3(area.Radius, 1f, area.Radius);
            c.Material.SetColor(Colour, SideColour(area.Team));
            c.Material.SetColor(Inside, Rgb(area.Look.Colour));
            c.Material.SetFloat(Radius, area.Radius);
            c.Material.SetFloat(Ripe, area.Ripe);
            c.Material.SetFloat(Fade, area.IsLantern ? 1f : Mathf.Clamp01(area.Left / FadeSeconds));
            c.Material.SetFloat(Kind, area.IsLantern ? IsLantern : area.IsDark ? IsDark : area.Look.IsFurrow ? IsFurrow : area.Look.Helps ? Helps : Harms);
            if (!c.Object.activeSelf) c.Object.SetActive(true);
        }

        private Material MaterialOf(int colour, TeamId team)
        {
            int key = colour << 2 | (int)team & 3;
            if (_colours.TryGetValue(key, out Material material)) return material;
            material = new Material(_missile) { name = $"Missile {colour:X6} {team}" };
            material.SetColor(Colour, Rgb(colour));
            material.SetColor(Side, SideColour(team));
            material.SetFloat(TailOf, Tail);
            _colours[key] = material;
            return material;
        }

        private Missile MakeMissile()
        {
            MeshRenderer renderer = Make("Missile", _drop, _missile);
            var mark = new AimView.Shape("Missile mark", Root.transform, _square, _mark, 0.05f, 0.35f);
            return new Missile(renderer.gameObject, renderer, mark);
        }

        private Block MakeBlock()
        {
            var o = new GameObject("Raised wall");
            o.transform.SetParent(Root.transform, false);
            MeshRenderer Part(string name, Material? material)
            {
                var part = new GameObject(name);
                part.transform.SetParent(o.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = _box;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                return renderer;
            }
            var block = new Block(o, Part("Stone", _stones), Part("Cap", null), Part("Foot", null));
            block.Foot.shadowCastingMode = ShadowCastingMode.Off;
            return block;
        }

        /// <summary>A curtain a metre long, thick and high, along +Z, in folds that open toward its foot; seen from both sides.</summary>
        private static Mesh Folds()
        {
            var data = new MeshData();
            const int folds = 24;
            for (int face = -1; face <= 1; face += 2)
            {
                int first = data.Vertices.Count;
                for (int i = 0; i <= folds; i++)
                {
                    float z = i / (float)folds - 0.5f, bend = i % 2 == 0 ? 1f : -1f;
                    for (int up = 0; up <= 1; up++)
                    {
                        data.Vertices.Add(new Vector3(bend * (up == 0 ? 0.5f : 0.22f) + face * 0.02f, up, z));
                        data.Normals.Add(new Vector3(face, 0f, i % 2 == 0 ? 0.6f : -0.6f).normalized);
                    }
                    if (i == 0) continue;
                    int b = first + 2 * i, a = b - 2;
                    data.Triangles.AddRange(face > 0 ? new[] { a, a + 1, b, b, a + 1, b + 1 } : new[] { a, b, a + 1, b, b + 1, a + 1 });
                }
            }
            return data.ToMesh("Curtain");
        }

        private Circle MakeCircle()
        {
            var material = new Material(_area) { name = "Circle" };
            return new Circle(Make("Circle", _square, material).gameObject, material);
        }

        private MeshRenderer Make(string name, Mesh mesh, Material material)
        {
            var o = new GameObject(name);
            o.transform.SetParent(Root.transform, false);
            o.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = o.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            o.SetActive(false);
            return renderer;
        }

        private static Material Load(string name)
        {
            var material = Resources.Load<Material>(name);
            if (material == null) throw new InvalidOperationException($"no {name} in Resources: tools/unity.sh setup makes it");
            return material;
        }

        /// <summary>A drop flying along +Z: a round head of radius 1 at the origin, drawn out to a point <see cref="Tail"/> behind it.</summary>
        private static Mesh Drop()
        {
            var data = new MeshData();
            const int head = 4, tail = 5;
            for (int ring = 0; ring <= head + tail; ring++)
            {
                float z, r, slope; // slope: how much its outside faces forward
                if (ring <= head)
                {
                    float angle = (1f - ring / (float)head) * Mathf.PI * 0.5f;
                    (z, r, slope) = (Mathf.Sin(angle), Mathf.Cos(angle), Mathf.Sin(angle));
                }
                else
                {
                    float back = (ring - head) / (float)tail;
                    (z, r, slope) = (-Tail * back, 1f - back, -1f / Tail);
                }
                for (int i = 0; i < Around; i++)
                {
                    float angle = 2f * Mathf.PI * i / Around;
                    var outward = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                    data.Vertices.Add(outward * r + new Vector3(0f, 0f, z));
                    data.Normals.Add((outward * Mathf.Sqrt(Mathf.Max(0f, 1f - slope * slope)) + new Vector3(0f, 0f, slope)).normalized);
                    if (ring == 0) continue;
                    int b = ring * Around + i, a = b - Around, bn = ring * Around + (i + 1) % Around, an = bn - Around;
                    data.Triangles.AddRange(new[] { a, b, an, an, b, bn });
                }
            }
            return data.ToMesh("Missile");
        }

        public void Dispose()
        {
            Object.DestroyImmediate(Root);
            foreach (Missile m in _missiles) Object.DestroyImmediate(m.Mark.Material);
            foreach (Circle c in _circles) Object.DestroyImmediate(c.Material);
            foreach (Material material in _colours.Values) Object.DestroyImmediate(material);
            Object.DestroyImmediate(_drop);
            Object.DestroyImmediate(_square);
            Object.DestroyImmediate(_box);
            Object.DestroyImmediate(_folds);
            Object.DestroyImmediate(_heap);
            Object.DestroyImmediate(_trunk);
            foreach (Mesh? wall in _masonry) if (wall != null) Object.DestroyImmediate(wall);
            Object.DestroyImmediate(_cloth);
        }
    }
}
