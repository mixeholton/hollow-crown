using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Maps;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One mark on the minimap.</summary>
    public struct MapDot
    {
        public UnitId Id;
        public UnitKind Kind;
        /// <summary>Own, ally, enemy or neutral; never protected: whose it is matters here.</summary>
        public BarSide Side;
        /// <summary>On the ground, in metres.</summary>
        public Vec2 Position;
        /// <summary>The unit's own, in metres.</summary>
        public float Radius;
        /// <summary>An enemy Claimant out of sight, where it was last seen.</summary>
        public bool Remembered;
        /// <summary>The Gaoler or the King's Hound: everybody knows when one is up, seen or not.</summary>
        public GreatMonster Great;
    }

    /// <summary>
    /// What the minimap shows (M6 HUD e), from the match as the player's team knows it: every living unit in sight, both
    /// sides' standing structures (one that fell in the fog is told by the news), an enemy Claimant for
    /// <see cref="RememberTicks"/> after it was last seen, and the Crown while it lies or is worn. In drawing order, so
    /// the ones that matter lie on top: structures, great monsters, monsters, Levies and devices, the remembered, Claimants, the player's own. It
    /// also turns ground into places on the map and back. Fixed arrays: updating allocates nothing.
    /// </summary>
    public sealed class MiniMap
    {
        public const int RememberTicks = 6 * SimInfo.TicksPerSecond;
        private const int Orders = 6;
        /// <summary>What a great monster counts as, in metres.</summary>
        public const float GreatRadius = 1.5f;

        private readonly UnitLooks _looks;
        private readonly float _width, _height;
        private readonly Vec2[] _doors;
        // A structure out of sight is no unit of the snapshot, so both together can pass the wire's unit limit.
        private int _mine; // the own archetype, 0 while it is not known
        private readonly MapDot[] _dots = new MapDot[2 * Snapshot.MaxUnits];

        public MiniMap(MapDefinition map, UnitLooks looks)
        {
            if (map == null) throw new ArgumentNullException(nameof(map));
            _looks = looks ?? throw new ArgumentNullException(nameof(looks));
            _width = map.Width;
            _height = map.Height;
            _doors = new Vec2[2 * map.Passages.Count];
        }

        public int Count { get; private set; }
        public ref readonly MapDot this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _dots[index];
            }
        }

        /// <summary>Where the Crown is, on the ground or worn; null while it is neither.</summary>
        public Vec2? Crown { get; private set; }

        /// <summary>Both ends of the servants' passages that are open to the player's team: door, exit, door, exit.</summary>
        public ReadOnlySpan<Vec2> Doors => new ReadOnlySpan<Vec2>(_doors, 0, _doorCount);
        private int _doorCount;

        /// <summary>A ground point as shares of the map from its top left corner, as a screen counts.</summary>
        public Vec2 ToMap(Vec2 ground) => new Vec2(ground.X / _width, 1f - ground.Y / _height);

        /// <summary>The ground at such a place; off the map, the nearest on it.</summary>
        public Vec2 ToGround(Vec2 share) => new Vec2(Math.Clamp(share.X, 0f, 1f) * _width, (1f - Math.Clamp(share.Y, 0f, 1f)) * _height);

        /// <param name="view">The match as of the newest snapshot.</param>
        /// <param name="me">The player's Claimant, or none before it is known.</param>
        public void Update(ClientMatchView view, UnitId me)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            Count = 0;
            _mine = 0;
            for (int i = 0; i < view.Count; i++) if (!me.IsNone && view[i].View.Id == me) _mine = view[i].View.Archetype;
            for (int i = 0; i < view.StructureCount; i++)
            {
                if (view.HasFallen(i)) continue;
                ref readonly UnitView s = ref view.Structure(i);
                Add(in s, UnitKind.Structure, view.Team, me, false);
            }
            for (int p = 0; p < view.News.PitCount; p++) AddGreat(view, view.News.Pit(p));
            for (int order = 1; order < Orders; order++)
                for (int i = 0; i < view.Count; i++)
                {
                    ref readonly KnownUnit k = ref view[i];
                    UnitKind kind = _looks[k.View.Archetype].Kind;
                    if (kind == UnitKind.Structure || k.View.IsDead || IsGreat(view.News, k.View.Id) || Order(in k, kind, view.Team, me) != order) continue;
                    if (!k.Visible && view.Tick - k.SeenAtTick > RememberTicks) continue;
                    Add(in k.View, kind, view.Team, me, !k.Visible);
                }
            _doorCount = 0;
            for (int i = 0; i < view.News.Passages.Count; i++)
            {
                Passage p = view.News.Passages[i];
                if (p.Team != view.Team || !view.News.IsOpen(p)) continue;
                _doors[_doorCount++] = p.Door;
                _doors[_doorCount++] = p.Exit;
            }
            CrownStatus crown = view.News.CrownStatus;
            Crown = crown == CrownStatus.OnGround || (crown == CrownStatus.Carried && !view.News.CrownCarrier.IsNone) ? view.News.CrownPosition : (Vec2?)null;
        }

        /// <summary>Where it is seen, or else in its pit.</summary>
        private void AddGreat(ClientMatchView view, in MonsterPit pit)
        {
            if (!pit.Up) return;
            ref MapDot d = ref _dots[Count++];
            d = new MapDot { Id = pit.Monster, Kind = UnitKind.Monster, Side = BarSide.Neutral, Position = pit.Position, Radius = GreatRadius, Great = pit.Kind };
            for (int i = 0; i < view.Count; i++)
                if (view[i].View.Id == pit.Monster && view[i].Visible) d.Position = view[i].View.Position;
        }

        private static bool IsGreat(MatchNews news, UnitId unit)
        {
            for (int p = 0; p < news.PitCount; p++)
                if (news.Pit(p).Up && news.Pit(p).Monster == unit) return true;
            return false;
        }

        /// <summary>The own Claimant, or another body of it: of its side, and of what only its bodies are.</summary>
        private bool IsMine(in UnitView v, TeamId team, UnitId me) =>
            v.Id == me || (_mine != 0 && v.Team == team && _looks.Wire.Body(v.Archetype) > 0 && _looks.Wire.FirstBody(v.Archetype) == _mine);

        private int Order(in KnownUnit k, UnitKind kind, TeamId team, UnitId me) => kind switch
        {
            UnitKind.Monster => 1,
            UnitKind.Claimant => IsMine(in k.View, team, me) ? 5 : k.Visible ? 4 : 3,
            _ => 2,
        };

        private void Add(in UnitView v, UnitKind kind, TeamId team, UnitId me, bool remembered)
        {
            ref MapDot d = ref _dots[Count++];
            d.Id = v.Id;
            d.Kind = kind;
            d.Side = IsMine(in v, team, me) ? BarSide.Own : v.Team == team ? BarSide.Ally : v.Team == TeamId.Neutral ? BarSide.Neutral : BarSide.Enemy;
            d.Position = v.Position;
            d.Radius = _looks[v.Archetype].Radius;
            d.Remembered = remembered;
            d.Great = GreatMonster.None;
        }
    }
}
