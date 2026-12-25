using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// The held breath as an ultimate hits a Claimant (docs/BLUEPRINT.md §8): caster and struck stand still in their
    /// movement for <see cref="HoldSeconds"/>, then make up for it, and the struck one shivers. Only what is seen of them:
    /// where they are, what they may do and when is the server's, and a wind-up is never held, so nobody is misled about
    /// a blow to come. Its clock is the interpolator's. No allocation after construction.
    /// </summary>
    public sealed class StopScene
    {
        public const float HoldSeconds = 0.09f, CatchUpSeconds = 0.16f;
        public const float ShiverSeconds = 0.18f, ShiverMetres = 0.07f, ShiversASecond = 22f;
        /// <summary>How soon after the ultimate goes off a Claimant must be hurt to be hurt by it.</summary>
        public const int SoonTicks = 2;
        /// <summary>For one that goes off in a direction: this near its caster it can have hit.</summary>
        public const float AheadMetres = 9f;
        private const float EdgeMetres = 0.3f;

        private struct Stopped
        {
            public UnitId Id;
            public double At;
            public bool Struck;
        }

        private readonly EffectLooks _looks;
        private readonly Stopped[] _stopped = new Stopped[Snapshot.MaxUnits];
        private double _now;

        public StopScene(EffectLooks looks) => _looks = looks ?? throw new ArgumentNullException(nameof(looks));

        /// <summary>A new session: nobody of the last one is held.</summary>
        public void Reset() => Array.Clear(_stopped, 0, _stopped.Length);

        /// <param name="interpolator">The moment drawn.</param>
        /// <param name="units">The units of the same frame.</param>
        /// <param name="newest">The newest snapshot, for what was cast; null before there is one.</param>
        /// <param name="hits">Who was just hurt, of the same frame.</param>
        public void Update(SnapshotInterpolator interpolator, UnitScene units, Snapshot? newest, HitScene hits)
        {
            if (interpolator == null) throw new ArgumentNullException(nameof(interpolator));
            if (units == null) throw new ArgumentNullException(nameof(units));
            if (hits == null) throw new ArgumentNullException(nameof(hits));
            if (interpolator.From == null || newest == null) return;
            double before = _now;
            _now = interpolator.RenderTick;
            if (_now < before) Reset(); // another match, or the clock set back
            for (int i = 0; i < newest.CastCount; i++)
            {
                ref readonly CastView c = ref newest.Cast(i);
                double since = _now - c.Tick - c.Windup;
                EffectLook look = _looks[c.Ability];
                if (since < 0 || since > SoonTicks || !look.IsUltimate || !look.HurtsAtOnce) continue;
                int by = units.Find(c.Source);
                bool struck = false;
                for (int u = 0; u < units.Count; u++) struck |= Strikes(in c, look, in units[u], hits);
                if (struck && by >= 0) Stop(units[by].Id, struck: false);
            }
        }

        private bool Strikes(in CastView c, EffectLook look, in SceneUnit u, HitScene hits)
        {
            if (u.Kind != UnitKind.Claimant || u.Team == c.Team || hits.Flash(u.Id) < 1f || !Reaches(in c, look, in u)) return false;
            Stop(u.Id, struck: true);
            return true;
        }

        private static bool Reaches(in CastView c, EffectLook look, in SceneUnit u)
        {
            if (c.Target == u.Id) return true;
            float radius = look.RadiusAt(c.Rank);
            return Vec2.Distance(c.At, u.Position) <= (radius > 0f ? radius + u.Radius + EdgeMetres : look.OnUnit ? 0f : AheadMetres);
        }

        /// <summary>One held already is not held longer: many blows at once are one stop.</summary>
        private void Stop(UnitId id, bool struck)
        {
            ref Stopped s = ref _stopped[id.Index];
            if (s.Id == id && Seconds(s.At) < HoldSeconds + CatchUpSeconds) return;
            s = new Stopped { Id = id, At = _now, Struck = struck };
        }

        private float Seconds(double at) => (float)((_now - at) * SimInfo.SecondsPerTick);

        /// <summary>How many seconds what is seen of a unit's movement is behind the match.</summary>
        public float Behind(UnitId id)
        {
            if (!Find(id, out Stopped s)) return 0f;
            float since = Seconds(s.At);
            return since <= HoldSeconds ? since : Math.Max(0f, HoldSeconds * (1f - (since - HoldSeconds) / CatchUpSeconds));
        }

        /// <summary>Metres to its side the struck one is drawn beside where it is.</summary>
        public float Shiver(UnitId id)
        {
            if (!Find(id, out Stopped s) || !s.Struck) return 0f;
            float since = Seconds(s.At);
            return since >= ShiverSeconds ? 0f : ShiverMetres * (1f - since / ShiverSeconds) * MathF.Sin(2f * MathF.PI * ShiversASecond * since);
        }

        /// <summary>The unit as it is to be posed: what it last did is as far along as it was, never back before its blow.</summary>
        public SceneUnit Held(in SceneUnit u)
        {
            SceneUnit held = u;
            if (u.ActAge > u.ActWindup) held.ActAge = Math.Max(u.ActWindup, u.ActAge - Behind(u.Id));
            return held;
        }

        private bool Find(UnitId id, out Stopped stopped)
        {
            stopped = (uint)id.Index < (uint)_stopped.Length ? _stopped[id.Index] : default;
            return !id.IsNone && stopped.Id == id;
        }
    }
}
