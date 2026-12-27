using System;

namespace HollowCrown.Client
{
    /// <summary>
    /// How large the HUD is drawn, and where the player's panel stands then (M10): in the middle of the screen's foot while
    /// there is room, else as far to the left as the small map in the corner needs. Where the two do not fit beside one another at the
    /// size asked for (a narrow screen), they are as large as does.
    /// </summary>
    public readonly struct HudFit
    {
        /// <summary>Between the panel and the small map, at least.</summary>
        public const float Gap = 12f;

        public readonly float Scale;
        /// <summary>From the middle: 0, or less for to the left.</summary>
        public readonly float Aside;

        private HudFit(float scale, float aside) => (Scale, Aside) = (scale, aside);

        /// <param name="wanted">The size asked for; 1 is as it is laid out.</param>
        /// <param name="screen">The screen's width, and the widths of the panel and the map at size 1; as asked for while one is not known yet.</param>
        /// <param name="margin">Beside the map, and at least beside the panel.</param>
        public static HudFit Of(float wanted, float screen, float panel, float map, float margin)
        {
            if (!(screen > 0f) || !(panel > 0f) || !(map > 0f)) return new HudFit(wanted, 0f);
            float scale = Math.Min(wanted, (screen - 2f * margin - Gap) / (panel + map));
            float right = (screen + panel * scale) / 2f, end = screen - margin - map * scale - Gap;
            return new HudFit(scale, Math.Min(0f, end - right));
        }
    }
}
