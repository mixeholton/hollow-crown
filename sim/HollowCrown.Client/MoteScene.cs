using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One small thing in the air as the view draws it this frame.</summary>
    public struct SceneMote
    {
        public MoteShape Shape;
        /// <summary>0xRRGGBB.</summary>
        public int Colour;
        public Vec2 Position;
        /// <summary>Metres over the ground.</summary>
        public float Height;
        /// <summary>Metres a second, along the ground and up.</summary>
        public Vec2 Speed;
        public float Climb;
        /// <summary>Metres across.</summary>
        public float Size;
        /// <summary>Radians it has turned.</summary>
        public float Spin;
        /// <summary>Seconds, and how many it has in all.</summary>
        public float Age, Life;
        internal float Fall, Drag;
    }

    /// <summary>
    /// What flies about when things happen: a cast gathers and bursts in its caster's own matter (<see cref="Matter"/>), a
    /// missile leaves a trail and breaks where it ends, a blow knocks something off whoever it hits, a wall falls to rubble,
    /// a Claimant who rises a level is lit up. It is told by what is drawn alone, at the moment drawn, and says nothing
    /// that is not told otherwise too: the circles on the ground stay the truth. Only near where the camera looks. Its clock is
    /// the interpolator's, so nothing moves while the match stands still. No allocation after construction.
    /// </summary>
    public sealed partial class MoteScene
    {
        /// <summary>At once; what comes while the air is full is left out.</summary>
        public const int MaxMotes = 1024;
        /// <summary>Nothing is thrown about farther from where the camera looks, in metres: a little beyond the picture's edge.</summary>
        public const float FarthestMetres = 26f;
        /// <summary>Breast height, where missiles fly.</summary>
        public const float BreastHeight = 1.1f;
        /// <summary>A longer pause than this is not made up for.</summary>
        private const double LongestTicks = 0.5 * SimInfo.TicksPerSecond;

        private readonly EffectLooks _looks;
        private readonly SceneMote[] _motes = new SceneMote[MaxMotes];
        private double _now = double.NegativeInfinity;
        private Vec2 _eye;
        private float _seconds;
        private uint _chance = 1;

        public MoteScene(EffectLooks looks) => _looks = looks ?? throw new ArgumentNullException(nameof(looks));

        public int Count { get; private set; }
        public ref readonly SceneMote this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _motes[index];
            }
        }

        /// <param name="interpolator">The moment drawn.</param>
        /// <param name="units">The units, missiles, circles, casts, hits and, last, journeys of the same frame.</param>
        /// <param name="eye">Where the camera looks.</param>
        public void Update(SnapshotInterpolator interpolator, UnitScene units, FieldScene field, CastScene casts, HitScene hits, Vec2 eye, JourneyScene? journeys = null)
        {
            if (interpolator == null) throw new ArgumentNullException(nameof(interpolator));
            if (units == null) throw new ArgumentNullException(nameof(units));
            if (field == null) throw new ArgumentNullException(nameof(field));
            if (casts == null) throw new ArgumentNullException(nameof(casts));
            if (hits == null) throw new ArgumentNullException(nameof(hits));
            Snapshot? from = interpolator.From;
            if (from == null) return;
            double before = _now;
            _now = interpolator.RenderTick;
            _eye = eye;
            bool quiet = _now < before || _now - before > LongestTicks; // the first frame, another match or a long pause
            _seconds = quiet ? 0f : (float)((_now - before) * SimInfo.SecondsPerTick);
            if (quiet) Count = 0;
            Fly();
            Units(units, interpolator, from, quiet);
            Shots(field, quiet);
            if (_seconds <= 0f) return; // no time has passed: the same again
            Casts(casts);
            Areas(field);
            Hits(hits);
            if (journeys != null) Journeys(journeys);
        }

        /// <summary>What is in the air moves on; what has had its time is gone.</summary>
        private void Fly()
        {
            int kept = 0;
            for (int i = 0; i < Count; i++)
            {
                SceneMote m = _motes[i];
                m.Age += _seconds;
                if (m.Age >= m.Life) continue;
                float slower = Math.Max(0f, 1f - m.Drag * _seconds);
                m.Speed *= slower;
                m.Climb = m.Climb * slower - m.Fall * _seconds;
                m.Position += m.Speed * _seconds;
                m.Height += m.Climb * _seconds;
                m.Spin += (m.Shape == MoteShape.Smoke ? 0.8f : 9f) * ((i & 1) == 0 ? _seconds : -_seconds);
                if (m.Height < 0f)
                {
                    m.Height = 0f; // it bounces once or twice and lies
                    m.Climb *= -0.35f;
                    m.Speed *= 0.4f;
                }
                _motes[kept++] = m;
            }
            Count = kept;
        }

        private bool IsNear(Vec2 at) => (at - _eye).LengthSquared <= FarthestMetres * FarthestMetres;

        /// <summary>How many come this frame of so many a second: over a second as many at any frame rate.</summary>
        private int Of(float perSecond) => (int)(perSecond * _seconds + Chance());

        /// <summary>0 up to 1. Nothing hangs on it but the picture.</summary>
        private float Chance()
        {
            _chance ^= _chance << 13;
            _chance ^= _chance >> 17;
            _chance ^= _chance << 5;
            return (_chance >> 8) / 16777216f;
        }

        private float Between(float least, float most) => least + (most - least) * Chance();

        private Vec2 Way()
        {
            float turn = Chance() * 2f * MathF.PI;
            return new Vec2(MathF.Cos(turn), MathF.Sin(turn));
        }

        private void Add(in SceneMote mote)
        {
            if (Count < MaxMotes) _motes[Count++] = mote;
        }

        /// <summary>One mote of a matter, that leaves a place along a way; <paramref name="force"/> 1 as the matter flies by itself.</summary>
        private void Throw(Matter matter, int colour, Vec2 at, float height, Vec2 way, float force = 1f, float size = 1f, float life = 1f)
        {
            ref readonly MatterLook look = ref MatterLook.Of(matter);
            Add(new SceneMote
            {
                Shape = look.Shape, Colour = colour, Position = at, Height = height,
                Speed = way * (look.Speed * force * Between(0.5f, 1.3f)), Climb = look.Climb * force * Between(0.4f, 1.3f),
                Size = look.Size * size * Between(0.7f, 1.3f), Spin = Chance() * 6.28f, Life = look.Life * life * Between(0.7f, 1.2f), Fall = look.Fall, Drag = look.Drag,
            });
        }

        /// <summary>A light that is brightest at once and gone within a blink.</summary>
        private void Flash(int colour, Vec2 at, float height, float metres) =>
            Add(new SceneMote { Shape = MoteShape.Spark, Colour = colour, Position = at, Height = height, Size = metres, Life = 0.16f });

        private void Cloud(int colour, Vec2 at, float height, float metres, float life) => Add(new SceneMote
        {
            Shape = MoteShape.Smoke, Colour = colour, Position = at, Height = height, Speed = Way() * Between(0.3f, 1.2f), Climb = Between(0.3f, 0.9f),
            Size = metres * Between(0.8f, 1.2f), Spin = Chance() * 6.28f, Life = life * Between(0.8f, 1.2f), Drag = 1.5f,
        });
    }
}
