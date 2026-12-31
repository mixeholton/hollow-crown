using System;
using HollowCrown.Sim.Core;

namespace HollowCrown.Client
{
    /// <summary>Candlelight about those who are about to be elsewhere (<see cref="JourneyScene"/>).</summary>
    public sealed partial class MoteScene
    {
        private void Journeys(JourneyScene journeys)
        {
            for (int i = 0; i < journeys.Count; i++)
            {
                ref readonly SceneJourneyEnd e = ref journeys[i];
                if (!IsNear(e.Place)) continue;
                if (e.Age < 0f) Waits(in e);
                else if (e.Age < _seconds) Goes(in e); // since the last frame
            }
        }

        /// <summary>Light goes up from where one leaves and sinks to where one comes out, more of it the nearer it is.</summary>
        private void Waits(in SceneJourneyEnd e)
        {
            for (int n = Of(14f + 40f * e.Share); n > 0; n--)
            {
                float climb = Between(1.2f, 2.8f), life = Between(0.7f, 1.2f);
                Add(new SceneMote
                {
                    Shape = MoteShape.Spark, Colour = Candle, Position = e.Place + Way() * Between(0.7f, 1.25f), Height = e.Leaving ? Between(0f, 0.3f) : climb * life,
                    Climb = e.Leaving ? climb : -climb, Size = Between(0.16f, 0.32f), Life = life,
                });
            }
        }

        private void Goes(in SceneJourneyEnd e)
        {
            for (int i = 0; i < 26; i++)
            {
                Vec2 way = Way();
                Add(new SceneMote
                {
                    Shape = MoteShape.Spark, Colour = Candle, Position = e.Place + way * Between(0.3f, 1f), Height = Between(0.1f, 1.8f),
                    Speed = way * (e.Leaving ? 0.3f : Between(1.5f, 3.5f)), Climb = e.Leaving ? Between(3f, 6f) : Between(0.2f, 1.2f), Drag = 2f,
                    Size = Between(0.2f, 0.4f), Life = Between(0.4f, 0.8f),
                });
            }
            for (int i = 0; i < 4; i++) Cloud(Smoulder, e.Place + Way() * (0.6f * Chance()), Between(0.2f, 1f), 0.9f, 0.9f);
            Flash(Candle, e.Place, 0.9f, 3.4f);
        }
    }
}
