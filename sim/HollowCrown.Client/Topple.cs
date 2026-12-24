using System;

namespace HollowCrown.Client
{
    /// <summary>
    /// How somebody killed is shown: it topples, lies there a while and sinks into the ground. Everything by the seconds
    /// since it fell, so nothing is kept but that moment. A Claimant with a model has a clip for the first part
    /// (<see cref="UnitClips"/>); all others tip over as they are.
    /// </summary>
    public static class Topple
    {
        /// <summary>From standing to lying on the ground.</summary>
        public const float TopplesSeconds = 0.45f;
        /// <summary>How long it lies before it sinks, and how long that takes.</summary>
        public const float LiesSeconds = 3f, SinksSeconds = 1.2f;
        /// <summary>How far it bounces back as it strikes the ground, and for how long.</summary>
        private const float Bounce = 0.06f, BounceSeconds = 0.25f;

        /// <summary>0 standing, 1 lying: quicker and quicker, with a small bounce as it lands.</summary>
        public static float Tilt(double since)
        {
            if (!(since > 0)) return 0f;
            float t = (float)since / TopplesSeconds;
            if (t < 1f) return t * t;
            float after = ((float)since - TopplesSeconds) / BounceSeconds;
            return after < 1f ? 1f - Bounce * 4f * after * (1f - after) : 1f;
        }

        /// <summary>How much of it has gone into the ground, 0 to 1.</summary>
        /// <param name="falls">Seconds until it lies.</param>
        public static float Sunk(double since, float falls = TopplesSeconds) => (float)Math.Clamp((since - falls - LiesSeconds) / SinksSeconds, 0, 1);

        /// <summary>Whether anything of it is still to be seen.</summary>
        public static bool Shown(double since, float falls = TopplesSeconds) => since < falls + LiesSeconds + SinksSeconds;
    }
}
