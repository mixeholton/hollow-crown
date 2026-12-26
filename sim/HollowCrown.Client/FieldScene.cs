using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One missile in the air as the view draws it this frame.</summary>
    public struct SceneShot
    {
        /// <summary>Its place in the server's list, by which it is known from frame to frame; they come in this order.</summary>
        public int Slot;
        public ProjectileKind Kind;
        public TeamId Team;
        public EffectLook Look;
        public Vec2 Position;
        /// <summary>The way it flies: a unit vector.</summary>
        public Vec2 Way;
        /// <summary>Half as wide as it hits for a line shot; of one that follows its target, only how large it is drawn.</summary>
        public float Radius;
    }

    /// <summary>One circle on the ground as the view draws it this frame.</summary>
    public struct SceneArea
    {
        public TeamId Team;
        public EffectLook Look;
        public Vec2 Centre;
        /// <summary>Metres, as it hits: a body is inside if any part of it is.</summary>
        public float Radius;
        /// <summary>Seconds it still lies there; a lantern does not say.</summary>
        public float Left;
        /// <summary>0 as it is placed, 1 once it does what it does (a seed ripens first; most do at once).</summary>
        public float Ripe;
        public bool IsLantern;
        /// <summary>Darkness: nobody outside sees into it.</summary>
        public bool IsDark;
    }

    /// <summary>One wall raised during the match as the view draws it this frame.</summary>
    public struct SceneWall
    {
        public TeamId Team;
        /// <summary>The ends of its middle line, and how thick it is: the stone itself, which stops skillshots.</summary>
        public Vec2 From, To;
        public float Thickness;
        /// <summary>A curtain, not a wall.</summary>
        public bool Cloth;
        /// <summary>Seconds it still stands, and seconds it has been drawn.</summary>
        public float Left, Age;
    }

    /// <summary>
    /// What flies and what lies on the ground this frame, beside the <see cref="UnitScene"/>: missiles between the two
    /// snapshots the units are drawn from, ground areas, and the team's own lanterns. A missile gone from the newer
    /// snapshot struck or ran out in between, so it flies its last tick on, into its target or straight ahead, instead of
    /// stopping up to a metre short. One that follows its target is bent, over the last metres, to where the target is
    /// drawn: the player's own Claimant is drawn ahead of the snapshots, and arrows would land behind its back.
    /// Raised walls are those of the newest snapshot, not of the moment drawn: the player's own Claimant walks by that one,
    /// and would stop at a wall not there yet.
    /// No allocation after construction.
    /// </summary>
    public sealed class FieldScene
    {
        /// <summary>Drawn radius of an auto-attack's missile, and of a structure's.</summary>
        public const float MissileRadius = 0.14f, StructureMissileRadius = 0.3f;
        /// <summary>A missile that follows its target starts to make for the drawn one this far from it (metres).</summary>
        public const float BendMetres = 3f;
        /// <summary>The fastest a missile that follows its target is taken to fly, in metres a tick (45 m/s; content has 25 at most).</summary>
        private const float FastestStep = 1.5f;
        private const float RoundingMetres = 0.05f;
        /// <summary>The circle where a marked hour throws somebody back to.</summary>
        public const float HourRadius = 0.7f;

        private readonly EffectLooks _looks;
        private readonly SceneShot[] _shots = new SceneShot[Snapshot.MaxProjectiles];
        private readonly SceneWall[] _walls = new SceneWall[Snapshot.MaxWalls];
        /// <summary>The walls of the last frame, and when each was first drawn: the wire does not say when it rose.</summary>
        private (Vec2 From, Vec2 To, uint Until, double Since)[] _stood = new (Vec2, Vec2, uint, double)[Snapshot.MaxWalls], _stands = new (Vec2, Vec2, uint, double)[Snapshot.MaxWalls];
        private int _stoodCount;
        private readonly SceneArea[] _areas = new SceneArea[Snapshot.MaxAreas + Snapshot.MaxLanterns + Snapshot.MaxMarks];

        public FieldScene(EffectLooks looks)
        {
            _looks = looks ?? throw new ArgumentNullException(nameof(looks));
        }

        public EffectLooks Looks => _looks;
        public int ShotCount { get; private set; }
        public int AreaCount { get; private set; }
        public int WallCount { get; private set; }

        public ref readonly SceneShot Shot(int index)
        {
            if ((uint)index >= (uint)ShotCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _shots[index];
        }

        public ref readonly SceneArea Area(int index)
        {
            if ((uint)index >= (uint)AreaCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _areas[index];
        }

        public ref readonly SceneWall Wall(int index)
        {
            if ((uint)index >= (uint)WallCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _walls[index];
        }

        /// <param name="interpolator">The moment drawn, and the units where the snapshots have them.</param>
        /// <param name="units">The units where they are drawn, updated for the same frame.</param>
        /// <param name="newest">The newest snapshot there is, for the walls.</param>
        public void Update(SnapshotInterpolator interpolator, UnitScene units, Snapshot? newest)
        {
            if (interpolator == null) throw new ArgumentNullException(nameof(interpolator));
            if (units == null) throw new ArgumentNullException(nameof(units));
            ShotCount = AreaCount = WallCount = 0;
            if (newest != null)
            {
                Walls(newest, interpolator.RenderTick);
                Hours(newest, interpolator.RenderTick);
            }
            Snapshot? from = interpolator.From;
            if (from == null) return;
            Shots(from, interpolator, units);
            Areas(from, interpolator.RenderTick);
        }

        private void Shots(Snapshot from, SnapshotInterpolator interpolator, UnitScene units)
        {
            Snapshot? to = interpolator.To;
            float ticks = to == null ? 0f : to.Tick - from.Tick;
            int j = 0;
            for (int i = 0; i < from.ProjectileCount; i++)
            {
                ref readonly ProjectileView a = ref from.Projectile(i);
                EffectLook look = _looks[a.Ability];
                bool line = a.Kind == ProjectileKind.Line;
                ref SceneShot s = ref _shots[ShotCount++];
                s.Slot = a.Slot;
                s.Kind = a.Kind;
                s.Team = a.Team;
                s.Look = look;
                s.Position = a.Position;
                s.Way = line ? Quantize.FromAngle(a.Heading) : Vec2.Zero;
                s.Radius = line ? look.WidthAt(a.Rank) * 0.5f : FromStructure(units, a.Source) ? StructureMissileRadius : MissileRadius;

                bool aimed = Find(interpolator, units, a.Target, out Vec2 target, out Vec2 drawn, out float body); // a line shot has no target
                float step = line ? look.SpeedAt(a.Rank) * (float)SimInfo.SecondsPerTick : FastestStep;
                if (to != null)
                {
                    // Both lists go by slot, so one walk finds every pair.
                    while (j < to.ProjectileCount && to.Projectile(j).Slot < a.Slot) j++;
                    if (j < to.ProjectileCount && Same(in a, in to.Projectile(j), s.Way, step * ticks + RoundingMetres))
                    {
                        Vec2 moved = to.Projectile(j).Position - a.Position;
                        s.Position = a.Position + moved * interpolator.Alpha;
                        if (!line && moved.LengthSquared > 0f) s.Way = moved.Normalized;
                    }
                    else
                    {
                        // It ended on the first tick after this snapshot, or as good as: on for that one tick.
                        float gone = Math.Min(1f, interpolator.Alpha * ticks);
                        if (line) s.Position = a.Position + s.Way * (step * gone);
                        else if (aimed)
                        {
                            Vec2 way = target - a.Position;
                            float far = way.Length - body;
                            if (far > 0f && far <= step) s.Position = a.Position + way * (far / way.Length * gone);
                        }
                    }
                }
                if (!aimed) continue;
                Vec2 left = target - s.Position;
                float near = 1f - (left.Length - body) / BendMetres;
                s.Position += (drawn - target) * Math.Max(0f, Math.Min(1f, near));
                if (s.Way.LengthSquared == 0f && left.LengthSquared > 0f) s.Way = left.Normalized;
            }
        }

        /// <summary>
        /// The same missile a little later, not another that took over its slot. The pool hands its slots out in turn, so
        /// that takes a long gap; two arrows of one archer at one target could still pass for one, and would do no harm.
        /// </summary>
        private static bool Same(in ProjectileView a, in ProjectileView b, Vec2 way, float reach)
        {
            if (a.Slot != b.Slot || a.Kind != b.Kind || a.Team != b.Team || a.Ability != b.Ability || a.Rank != b.Rank) return false;
            Vec2 moved = b.Position - a.Position;
            if (moved.LengthSquared > reach * reach) return false;
            if (a.Kind == ProjectileKind.Line)
                return a.Heading == b.Heading && moved.X * way.X + moved.Y * way.Y >= -RoundingMetres;
            // Either may be out of this team's sight in one of the two.
            return (a.Target == b.Target || a.Target.IsNone || b.Target.IsNone) && (a.Source == b.Source || a.Source.IsNone || b.Source.IsNone);
        }

        private static bool FromStructure(UnitScene units, UnitId source)
        {
            int i = source.IsNone ? -1 : units.Find(source);
            return i >= 0 && units[i].Kind == UnitKind.Structure;
        }

        /// <summary>Where the snapshots have a unit at this moment and where it is drawn; false if it is not.</summary>
        private static bool Find(SnapshotInterpolator interpolator, UnitScene units, UnitId id, out Vec2 told, out Vec2 drawn, out float body)
        {
            told = drawn = Vec2.Zero;
            body = 0f;
            int i = id.IsNone ? -1 : units.Find(id);
            if (i < 0) return false;
            // The scene's list is the interpolator's, in its order.
            told = interpolator[i].Position;
            drawn = units[i].Position;
            body = units[i].Radius;
            return true;
        }

        private void Walls(Snapshot newest, double renderTick)
        {
            for (int i = 0; i < newest.WallCount; i++)
            {
                ref readonly WallView v = ref newest.Wall(i);
                ref SceneWall w = ref _walls[WallCount++];
                w.Team = v.Team;
                w.From = v.From;
                w.To = v.To;
                w.Thickness = v.ThicknessCm / (float)Quantize.CoordinateScale;
                w.Cloth = v.Cloth;
                w.Left = (float)((v.Until - newest.Tick) * SimInfo.SecondsPerTick);
                double since = renderTick;
                for (int k = 0; k < _stoodCount; k++)
                    if (_stood[k].Until == v.Until && _stood[k].From == v.From && _stood[k].To == v.To) since = Math.Min(since, _stood[k].Since); // earlier in a film: it rises again
                _stands[i] = (v.From, v.To, v.Until, since);
                w.Age = (float)((renderTick - since) * SimInfo.SecondsPerTick);
            }
            (_stood, _stands, _stoodCount) = (_stands, _stood, newest.WallCount);
        }

        /// <summary>Where a marked hour will throw somebody back to: a small circle that fills as the time runs out.</summary>
        private void Hours(Snapshot newest, double renderTick)
        {
            for (int i = 0; i < newest.MarkCount; i++)
            {
                ref readonly MarkView v = ref newest.Mark(i);
                if (v.Kind != MarkKind.Hour) continue;
                ref SceneArea a = ref _areas[AreaCount++];
                a = default;
                a.Team = TeamOf(newest, v.Unit) == TeamId.Team1 ? TeamId.Team2 : TeamId.Team1; // whose clock it is
                a.Look = _looks.Hour;
                a.Centre = v.Place;
                a.Radius = HourRadius;
                a.Left = (float)(Math.Max(0, v.Until - renderTick) * SimInfo.SecondsPerTick);
                a.Ripe = Math.Max(0f, Math.Min(1f, 1f - a.Left / Math.Max(0.1f, (float)(v.Of * SimInfo.SecondsPerTick))));
            }
        }

        private static TeamId TeamOf(Snapshot s, UnitId id)
        {
            for (int i = 0; i < s.Count; i++) if (s[i].Id == id) return s[i].Team;
            return s.Team;
        }

        private void Areas(Snapshot from, double renderTick)
        {
            // The snapshot drawn from may be newer than the moment drawn, before the second one has come.
            float since = (float)(Math.Max(0, renderTick - from.Tick) * SimInfo.SecondsPerTick);
            for (int i = 0; i < from.AreaCount; i++)
            {
                ref readonly AreaView v = ref from.Area(i);
                EffectLook look = _looks[v.Ability];
                ref SceneArea a = ref _areas[AreaCount++];
                a.Team = v.Team;
                a.Look = look;
                a.Centre = v.Center;
                a.Radius = v.RadiusCm / (float)Quantize.CoordinateScale;
                a.Left = Math.Max(0f, (float)(v.TicksLeft * SimInfo.SecondsPerTick) - since);
                float delay = look.DelayAt(v.Rank);
                a.Ripe = delay <= 0f ? 1f : Math.Max(0f, Math.Min(1f, (look.DurationAt(v.Rank) - a.Left) / delay));
                a.IsLantern = false;
                a.IsDark = v.Dark;
            }
            for (int i = 0; i < from.LanternCount; i++)
            {
                ref readonly LanternView v = ref from.Lantern(i);
                ref SceneArea a = ref _areas[AreaCount++];
                a.Team = from.Team;
                a.Look = _looks.Lantern;
                a.Centre = v.Center;
                a.Radius = v.RadiusCm / (float)Quantize.CoordinateScale;
                a.Left = 0f;
                a.Ripe = 1f;
                a.IsLantern = true;
                a.IsDark = false;
            }
        }
    }
}
