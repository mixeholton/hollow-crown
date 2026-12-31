using HollowCrown.Net;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;

namespace HollowCrown.Client
{
    /// <summary>The part of what is heard of those who are about to be elsewhere (<see cref="JourneyScene"/>).</summary>
    public sealed partial class SoundScene
    {
        private SceneJourneyEnd[] _ends = new SceneJourneyEnd[JourneyScene.MaxEnds], _endsNow = new SceneJourneyEnd[JourneyScene.MaxEnds];
        private int _endCount;

        /// <summary>
        /// One is heard as it begins or comes into sight, and as it is made. Where somebody is about to come out there is a
        /// knocking; not at home, where all of a side come and go.
        /// </summary>
        private void Journeys(JourneyScene journeys, Snapshot newest, bool quiet)
        {
            int count = journeys.Count;
            for (int i = 0; i < count; i++)
            {
                SceneJourneyEnd e = _endsNow[i] = journeys[i];
                if (quiet || !IsNews(in e)) continue;
                bool foe = e.Team != newest.Team, made = e.Age >= 0f;
                if (e.Mine)
                {
                    // Of the rest the player's own state tells (News), and the door's own sound.
                    if (!made && e.Leaving && e.Way != JourneyWay.Home) Flat(Cue.Recall, SoundRank.Mine);
                    continue;
                }
                SoundRank rank = foe ? SoundRank.EnemyUltimate : SoundRank.Ally;
                float gain = foe ? 1f : 0.7f;
                if (made) At(Cue.Home, rank, e.Place, gain);
                else if (e.Leaving) At(Cue.Recall, rank, e.Place, gain);
                else if (e.Way != JourneyWay.Home) At(Cue.Knock, rank, e.Place, gain);
            }
            (_ends, _endsNow, _endCount) = (_endsNow, _ends, count);
        }

        /// <summary>It was not there in the frame before, or not made yet. Of several at one place one is enough.</summary>
        private bool IsNews(in SceneJourneyEnd e)
        {
            for (int i = 0; i < _endCount; i++)
            {
                ref readonly SceneJourneyEnd was = ref _ends[i];
                if (was.Team == e.Team && was.Way == e.Way && was.Mine == e.Mine && (was.Age >= 0f) == (e.Age >= 0f) &&
                    Vec2.DistanceSquared(was.Place, e.Place) < 0.01f) return false;
            }
            return true;
        }
    }
}
