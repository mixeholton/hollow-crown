using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One cast as the view draws it this frame: a warning on the ground while it winds up, a burst as it goes off.</summary>
    public struct SceneCast
    {
        public TeamId Team;
        /// <summary>For <see cref="EffectLooks"/>.</summary>
        public int Ability;
        public int Rank;
        public Vec2 Centre;
        /// <summary>
        /// Metres. The circle the ability touches: a body is hit if any part of it is inside. Or, when it touches only one
        /// unit (<see cref="OnBody"/>), that unit's own radius, or the caster's for one cast on itself.
        /// </summary>
        public float Radius;
        public bool OnBody;
        /// <summary>0 as it begins to 1 as it goes off, and 1 from then on.</summary>
        public float Windup;
        /// <summary>Seconds since it went off, up to <see cref="CastScene.BurstSeconds"/>; below 0 while it winds up.</summary>
        public float Age;
    }

    /// <summary>
    /// Where casts land (docs/BLUEPRINT.md §8: a telegraph equal to what is really hit), from the newest snapshot at the
    /// moment drawn, so the burst comes as the caster's arm falls. It keeps nothing between frames: one called off is
    /// gone with the next snapshot. What a cast launches or leaves there is <see cref="FieldScene"/>'s. No allocation
    /// after construction.
    /// </summary>
    public sealed class CastScene
    {
        /// <summary>Shorter than a cast is told after it went off, less what the moment drawn lies behind.</summary>
        public const float BurstSeconds = 0.4f;

        private readonly EffectLooks _looks;
        private readonly SceneCast[] _casts = new SceneCast[Snapshot.MaxCasts];

        public CastScene(EffectLooks looks) => _looks = looks ?? throw new ArgumentNullException(nameof(looks));

        public int Count { get; private set; }

        public ref readonly SceneCast this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _casts[index];
            }
        }

        /// <param name="interpolator">The moment drawn.</param>
        /// <param name="units">The units of the same frame: a cast on one lands where it is drawn.</param>
        /// <param name="newest">The newest snapshot; null before there is one.</param>
        public void Update(SnapshotInterpolator interpolator, UnitScene units, Snapshot? newest)
        {
            if (interpolator == null) throw new ArgumentNullException(nameof(interpolator));
            if (units == null) throw new ArgumentNullException(nameof(units));
            Count = 0;
            if (interpolator.From == null || newest == null) return;
            double now = interpolator.RenderTick;
            for (int i = 0; i < newest.CastCount; i++)
            {
                ref readonly CastView v = ref newest.Cast(i);
                double begun = now - v.Tick;
                float age = (float)((begun - v.Windup) * SimInfo.SecondsPerTick);
                EffectLook look = _looks[v.Ability];
                if (begun < 0 || age >= BurstSeconds || look.IsJourney) continue;
                ref SceneCast c = ref _casts[Count++];
                c.Team = v.Team;
                c.Ability = v.Ability;
                c.Rank = v.Rank;
                c.Age = age;
                c.Windup = age >= 0f ? 1f : (float)(begun / v.Windup);
                c.Centre = v.At;
                c.Radius = look.RadiusAt(v.Rank);
                c.OnBody = c.Radius <= 0f;
                if (c.OnBody) c.Radius = UnitLooks.UnknownRadius;
                int on = units.Find(look.OnUnit ? v.Target : v.Source);
                if (on < 0) continue;
                if (c.OnBody) c.Radius = units[on].Radius;
                if ((c.OnBody && (look.OnUnit || look.OnSelf)) || (look.WithCaster && age < 0f)) c.Centre = units[on].Position; // a circle stays where it landed
            }
        }
    }
}
