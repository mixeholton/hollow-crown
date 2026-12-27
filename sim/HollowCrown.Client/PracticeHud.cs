using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// The panel of a practice match, before it is drawn: how the match is set, as the server has it, and what the player's
    /// own blows have done, from the first until nothing has been hit for a while. What was done stays to be read until
    /// the next blow, which begins anew. No allocation.
    /// </summary>
    public sealed class PracticeHud
    {
        /// <summary>So long without a hit, and the next is the first of another bout.</summary>
        public const float PauseSeconds = 3f;
        /// <summary>A bout shorter than this has no rate worth telling.</summary>
        public const float LeastSeconds = 1f;

        private uint _tick, _first, _last;

        public bool IsShown { get; private set; }
        public bool NoCooldowns { get; private set; }
        public bool HasLevies { get; private set; }
        /// <summary>What everything hit has lost in this bout, shields and all.</summary>
        public int Damage { get; private set; }
        public int Largest { get; private set; }
        /// <summary>From the first hit to the last.</summary>
        public float Seconds => (_last - _first) / (float)SimInfo.TicksPerSecond;
        /// <summary>0 for a bout too short to say.</summary>
        public float PerSecond => Seconds < LeastSeconds ? 0f : Damage / Seconds;
        /// <summary>Another number whenever anything here is another.</summary>
        public int Version { get; private set; }

        public void Update(Snapshot snapshot, UnitId own)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            PublicNews news = snapshot.News;
            if ((news.IsPractice, news.NoCooldowns, news.HasLevies) != (IsShown, NoCooldowns, HasLevies)) Version++;
            (IsShown, NoCooldowns, HasLevies) = (news.IsPractice, news.NoCooldowns, news.HasLevies);
            if (!IsShown) return;
            for (int i = 0; i < snapshot.StrikeCount; i++)
            {
                ref readonly StrikeView s = ref snapshot.Strike(i);
                if (s.Source == own && s.Tick > _tick) Hit(s.Tick, s.Amount);
            }
            _tick = snapshot.Tick;
        }

        private void Hit(uint tick, int amount)
        {
            if (Damage == 0 || tick - _last > PauseSeconds * SimInfo.TicksPerSecond) (_first, Damage, Largest) = (tick, 0, 0);
            _last = tick;
            Damage += amount;
            Largest = Math.Max(Largest, amount);
            Version++;
        }
    }
}
