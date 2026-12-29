using System;
using System.Globalization;
using HollowCrown.Client;
using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// The bars over the units (M6 HUD d): one <see cref="UnitBar"/> each for every living unit on screen, over its head
    /// as the camera sees it, the same size at every resolution. All of them are one element's one mesh, written anew
    /// each frame, under the rest of the HUD; only a Claimant's level is text, on a pooled label. Drawn in this order,
    /// so the ones that matter lie on top: structures, monsters, Levies, Claimants, the player's own. Call
    /// <see cref="Apply"/> after the camera has moved. Nothing is allocated per frame.
    /// </summary>
    public sealed class UnitBarsView
    {
        public static readonly Color32
            Frame = new Color32(10, 9, 14, 225), ShieldColour = new Color32(222, 224, 236, 255), ResourceColour = new Color32(46, 80, 196, 255),
            ProtectedColour = new Color32(140, 140, 148, 255),
            MarkColour = new Color32(250, 250, 255, 255), MarkedColour = new Color32(255, 116, 96, 255);

        /// <summary>
        /// How far over a unit's head its bar is, as the camera sees it: past the far rim of its top. Over a Claimant's
        /// there is room for the Crown.
        /// </summary>
        public const float Lift = 0.2f, ClaimantLift = 0.75f;
        private static readonly float RimRise = Mathf.Tan(PlayerCamera.Pitch * Mathf.Deg2Rad);
        /// <summary>How wide the bright rim is round the bar of one the player's next blow kills (<see cref="LastHit"/>).</summary>
        public const float Rim = 2f;
        /// <summary>The frame round a bar, and between health and resource.</summary>
        public const float Line = 2f;
        public const float ResourceHeight = 4f, LevelWidth = 22f;
        private const int MostClaimants = 2 * Snapshot.MaxClaimants, RectsPerUnit = 5;

        private static readonly string[] Numbers = Texts();

        private readonly Rect[] _rects = new Rect[RectsPerUnit * Snapshot.MaxUnits];
        private readonly Color32[] _colours = new Color32[RectsPerUnit * Snapshot.MaxUnits];
        private int _rectCount;
        private readonly UnitId[] _ids = new UnitId[Snapshot.MaxUnits];
        private readonly Rect[] _frames = new Rect[Snapshot.MaxUnits];
        private readonly bool[] _marked = new bool[Snapshot.MaxUnits];
        private readonly Label[] _levels = new Label[MostClaimants];
        private readonly int[] _shownLevels = new int[MostClaimants];
        private int _levelCount, _shownCount;
        private OwnHud? _mine;
        private Rect? _own;

        /// <param name="screen">The HUD's screen (<see cref="OwnHudView.Screen"/>); the bars go under what it holds.</param>
        public UnitBarsView(VisualElement screen)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            Layer = new VisualElement { name = "bars", pickingMode = PickingMode.Ignore };
            Layer.style.position = Position.Absolute;
            Layer.style.left = Layer.style.right = Layer.style.top = Layer.style.bottom = 0;
            Layer.generateVisualContent += Draw;
            screen.Insert(0, Layer);
            for (int i = 0; i < _levels.Length; i++)
            {
                var label = new Label { usageHints = UsageHints.DynamicTransform, pickingMode = PickingMode.Ignore };
                label.style.position = Position.Absolute;
                label.style.left = label.style.top = 0;
                label.style.width = LevelWidth;
                label.style.height = FrameSize(UnitKind.Claimant).y;
                label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
                label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
                label.style.fontSize = 14;
                label.style.unityFontStyleAndWeight = FontStyle.Bold;
                label.style.unityTextAlign = TextAnchor.MiddleCenter;
                label.style.display = DisplayStyle.None;
                Layer.Add(_levels[i] = label);
            }
            Held = new HeldBadge(Layer);
        }

        public VisualElement Layer { get; }
        /// <summary>Beside the player's own bar: what the first of two keys took in hand.</summary>
        public HeldBadge Held { get; }

        /// <summary>The bars drawn, in drawing order: whose, and where on the layer.</summary>
        public int Count { get; private set; }
        public UnitId UnitAt(int bar) => _ids[bar];
        public Rect FrameAt(int bar) => _frames[bar];
        /// <summary>Whether it is marked: the player's next blow kills that one.</summary>
        public bool MarkedAt(int bar) => _marked[bar];
        /// <summary>The level shown on the i-th Claimant's bar.</summary>
        public Label Level(int claimant) => _levels[claimant];
        public int LevelCount => _levelCount;

        /// <summary>The size of a kind's bar with its frame, in HUD units (1080 to the screen's height).</summary>
        public static Vector2 FrameSize(UnitKind kind) => kind switch
        {
            UnitKind.Claimant => new Vector2(LevelWidth + 104f, 12f + ResourceHeight + 3 * Line),
            UnitKind.Structure => new Vector2(130f, 10f + 2 * Line),
            UnitKind.Monster => new Vector2(78f, 6f + 2 * Line),
            UnitKind.Device => new Vector2(34f, 4f + 2 * Line),
            _ => new Vector2(52f, 4f + 2 * Line),
        };

        /// <summary>Of a Claimant's other bodies: the same health, and nothing else.</summary>
        public static readonly Vector2 OtherSize = new Vector2(84f, 8f + 2 * Line);

        /// <summary>How high over the ground a unit's bar stands: over what is drawn there.</summary>
        public static float Height(in SceneUnit u, UnitLooks looks)
        {
            if (u.Kind == UnitKind.Claimant) return UnitViews.ClaimantHeight * looks[u.Archetype].Size * (1f + u.Swollen) + ClaimantLift;
            float top = u.Kind != UnitKind.Structure ? BodyShapes.Height(looks[u.Archetype].Id)
                : looks[u.Archetype].Id == "throne" ? MapGreybox.ThroneHeight : MapGreybox.BulwarkHeight;
            return top + u.Radius * RimRise + Lift;
        }

        public static Color32 Colour(BarSide side) => side switch
        {
            BarSide.Own => SideColours.Own,
            BarSide.Ally => SideColours.Ally,
            BarSide.Enemy => SideColours.Enemy,
            BarSide.Neutral => SideColours.Neutral,
            _ => ProtectedColour,
        };

        /// <param name="mine">The player's Claimant, for marking whom its next blow kills; null marks nobody.</param>
        public void Apply(UnitScene scene, Camera camera, UnitId me, TeamId team, OwnHud? mine = null)
        {
            if (scene == null) throw new ArgumentNullException(nameof(scene));
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            Count = 0;
            _mine = mine != null && mine.IsShown && !mine.IsDead ? mine : null;
            _rectCount = 0;
            _levelCount = 0;
            _own = null;
            Rect whole = Layer.contentRect;
            if (whole.width > 0f && whole.height > 0f) // not before the first layout
            {
                Matrix4x4 toClip = camera.projectionMatrix * camera.worldToCameraMatrix;
                for (int pass = 0; pass < 5; pass++)
                    for (int i = 0; i < scene.Count; i++)
                        if (Pass(in scene[i], me) == pass) Add(in scene[i], scene.Looks, toClip, whole, me, team);
            }
            for (int i = _levelCount; i < _shownCount; i++) _levels[i].style.display = DisplayStyle.None;
            for (int i = _shownCount; i < _levelCount; i++) _levels[i].style.display = DisplayStyle.Flex;
            _shownCount = _levelCount;
            Held.Apply(_mine, _own);
            Layer.MarkDirtyRepaint();
        }

        private static int Pass(in SceneUnit u, UnitId me) => u.IsOf(me) ? 4 : u.Kind switch
        {
            UnitKind.Structure => 0,
            UnitKind.Monster => 1,
            UnitKind.Claimant => 3,
            _ => 2,
        };

        private void Add(in SceneUnit u, UnitLooks looks, in Matrix4x4 toClip, Rect whole, UnitId me, TeamId team)
        {
            if (!UnitBar.TryRead(in u, me, team, out UnitBar bar)) return;
            Vector3 head = MapSpace.ToWorld(u.Position, Height(in u, looks));
            Vector4 clip = toClip * new Vector4(head.x, head.y, head.z, 1f);
            if (!(clip.w > 0f)) return; // behind the camera
            bool other = u.Body > 0; // the first says level and mana for all of them
            Vector2 size = other ? OtherSize : FrameSize(u.Kind);
            var frame = new Rect((clip.x / clip.w * 0.5f + 0.5f) * whole.width - size.x / 2f, (0.5f - clip.y / clip.w * 0.5f) * whole.height - size.y, size.x, size.y);
            if (frame.xMax <= 0f || frame.x >= whole.width || frame.yMax <= 0f || frame.y >= whole.height) return;

            _ids[Count] = u.Id;
            bool marked = _marked[Count] = _mine != null && LastHit.Marks(in u, in looks[u.Archetype], team, _mine.Stats, _mine.Claimant?.Bodies?.Share ?? 1f);
            _frames[Count++] = frame;
            if (u.Id == me) _own = frame;
            if (marked) Put(new Rect(frame.x - Rim, frame.y - Rim, frame.width + 2 * Rim, frame.height + 2 * Rim), MarkColour);
            Put(frame, Frame);
            float left = frame.x + Line, width = frame.width - 2 * Line, height = frame.height - 2 * Line;
            if (u.Kind == UnitKind.Claimant && !other)
            {
                left += LevelWidth;
                width -= LevelWidth;
                height -= ResourceHeight + Line;
                if (bar.Resource > 0f) Put(new Rect(left, frame.yMax - Line - ResourceHeight, width * bar.Resource, ResourceHeight), ResourceColour);
                if (_levelCount < _levels.Length)
                {
                    int at = _levelCount++;
                    if (_shownLevels[at] != bar.Level) _levels[at].text = Numbers[Mathf.Clamp(_shownLevels[at] = bar.Level, 0, Numbers.Length - 1)];
                    _levels[at].style.translate = new Translate(frame.x, frame.y);
                }
            }
            Put(new Rect(left, frame.y + Line, width * bar.Health, height), marked ? MarkedColour : Colour(bar.Side));
            Put(new Rect(left + width * bar.Health, frame.y + Line, width * bar.Shield, height), ShieldColour);
        }

        private void Put(Rect rect, Color32 colour)
        {
            if (!(rect.width > 0f)) return;
            _rects[_rectCount] = rect;
            _colours[_rectCount++] = colour;
        }

        private void Draw(MeshGenerationContext context)
        {
            if (_rectCount == 0) return;
            MeshWriteData mesh = context.Allocate(_rectCount * 4, _rectCount * 6);
            for (int i = 0; i < _rectCount; i++)
            {
                Rect r = _rects[i];
                Corner(mesh, r.x, r.y, _colours[i]);
                Corner(mesh, r.xMax, r.y, _colours[i]);
                Corner(mesh, r.xMax, r.yMax, _colours[i]);
                Corner(mesh, r.x, r.yMax, _colours[i]);
            }
            for (int i = 0; i < _rectCount; i++)
            {
                int first = i * 4;
                mesh.SetNextIndex((ushort)first);
                mesh.SetNextIndex((ushort)(first + 1));
                mesh.SetNextIndex((ushort)(first + 2));
                mesh.SetNextIndex((ushort)first);
                mesh.SetNextIndex((ushort)(first + 2));
                mesh.SetNextIndex((ushort)(first + 3));
            }
        }

        private static void Corner(MeshWriteData mesh, float x, float y, Color32 colour) =>
            mesh.SetNextVertex(new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = colour });

        private static string[] Texts()
        {
            var texts = new string[Progression.MaxLevel + 1];
            for (int i = 1; i < texts.Length; i++) texts[i] = i.ToString(CultureInfo.InvariantCulture);
            texts[0] = "";
            return texts;
        }
    }
}
