using System;
using HollowCrown.Net;
using HollowCrown.Sim.Core;

namespace HollowCrown.Client
{
    /// <summary>
    /// How a painted body (one without a model and its clips) moves: legs that go round in time with the ground it covers,
    /// and a blow that lands when the sim says. All of it fits in the 32 bits a renderer hands to its shader
    /// (<see cref="Pack"/>), so bodies share one material. One of these per drawn unit; nothing is allocated.
    /// </summary>
    public sealed class BodyMotion
    {
        /// <summary>From this speed on (m/s) the legs swing all the way.</summary>
        public const float FullSwingSpeed = 1.5f;
        /// <summary>Seconds from standing to a full swing, and back.</summary>
        public const float SwingSeconds = 0.15f;
        /// <summary>The share of the wind-up spent drawing back; the rest is the blow.</summary>
        public const float DrawShare = 0.65f;
        /// <summary>Seconds from the blow to standing as before.</summary>
        public const float RecoverSeconds = 0.3f;

        private Vec2 _at;
        private double _then = double.NaN;

        /// <summary>Where the legs are in their round, 0 to under 1.</summary>
        public float Phase { get; private set; }
        /// <summary>How far they swing: 0 standing, 1 walking.</summary>
        public float Swing { get; private set; }
        /// <summary>-1 drawn back for a blow, 1 as it lands, 0 with none.</summary>
        public float Strike { get; private set; }

        /// <summary>The next unit is another one.</summary>
        public void Reset()
        {
            _then = double.NaN;
            Phase = Swing = Strike = 0f;
        }

        /// <summary>Metres a body of this size covers in one round of its legs: two steps.</summary>
        public static float Stride(float radius) => 0.8f + 1.6f * radius;

        /// <param name="now">The frame's time in seconds.</param>
        public void Update(in SceneUnit u, double now)
        {
            Strike = StrikeOf(in u);
            float seconds = double.IsNaN(_then) ? 0f : (float)(now - _then);
            if (seconds > 0f)
            {
                // Thrown through the air, or somewhere else at once, nobody walks.
                float metres = u.Snapped || u.Stunned ? 0f : Vec2.Distance(_at, u.Position);
                Phase = (Phase + metres / Stride(u.Radius)) % 1f;
                float wanted = Math.Min(1f, metres / seconds / FullSwingSpeed), most = seconds / SwingSeconds;
                Swing += Math.Clamp(wanted - Swing, -most, most);
            }
            _at = u.Position;
            _then = now;
        }

        private static float StrikeOf(in SceneUnit u)
        {
            if (u.Stunned || (u.Act != ActKind.Attack && u.Act != ActKind.Cast)) return 0f;
            float after = u.ActAge - u.ActWindup;
            if (after >= 0f) return Math.Max(0f, 1f - after / RecoverSeconds);
            float t = u.ActAge / u.ActWindup;
            return t < DrawShare ? -Smooth(t / DrawShare) : -1f + 2f * Smooth((t - DrawShare) / (1f - DrawShare));
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>
        /// For the shader (HollowCrown/Palace): phase in bits 0 to 7, swing in 8 to 15, strike in 16 to 23 (two's
        /// complement), flash in 24 to 28, pale in 29. A thing that never set one has 0: still, and as painted.
        /// </summary>
        /// <param name="flash">How much lighter it is, just hurt: 0 to 1.</param>
        /// <param name="pale">Hidden, and drawn only for its own side.</param>
        public uint Pack(float flash, bool pale)
        {
            uint phase = (uint)(Phase * 256f) & 0xFF;
            uint swing = (uint)Math.Round(Swing * 255f);
            uint strike = (uint)(int)Math.Round(Strike * 127f) & 0xFF;
            uint light = (uint)Math.Round(Math.Clamp(flash, 0f, 1f) * 31f);
            return phase | swing << 8 | strike << 16 | light << 24 | (pale ? 1u << 29 : 0u);
        }
    }
}
