using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Economy;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One end of a journey as the view draws it this frame: where somebody is about to go from, or to come out.</summary>
    public struct SceneJourneyEnd
    {
        public TeamId Team;
        public JourneyWay Way;
        public Vec2 Place;
        /// <summary>Here one goes from; else here one comes out.</summary>
        public bool Leaving;
        /// <summary>It is the player's own.</summary>
        public bool Mine;
        /// <summary>How much of the wait is over, 0 to 1.</summary>
        public float Share;
        /// <summary>Seconds since it began, by the match's clock.</summary>
        public float Waited;
        /// <summary>Seconds since it was made, up to <see cref="JourneyScene.BurstSeconds"/>; below 0 while it is waited for.</summary>
        public float Age;
    }

    /// <summary>
    /// Who is about to be elsewhere (docs/BLUEPRINT.md §13), from the newest snapshot at the moment drawn, each end by itself:
    /// the team may know but one of them. It keeps nothing between frames: one broken off is gone with the next snapshot.
    /// No allocation after construction.
    /// </summary>
    public sealed class JourneyScene
    {
        public const int MaxEnds = 2 * Snapshot.MaxJourneys;
        /// <summary>Shorter than one made is told of, less what the moment drawn lies behind.</summary>
        public const float BurstSeconds = 0.8f;

        private readonly SceneJourneyEnd[] _ends = new SceneJourneyEnd[MaxEnds];
        /// <summary>By <see cref="JourneyWay"/>: how many ticks after the one it begins with it is made. A recall and a stair count that one too.</summary>
        private readonly int[] _ticks = new int[(int)JourneyWay.Bulwark + 1];

        public JourneyScene(GameContent content)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            _ticks[(int)JourneyWay.Home] = (int)SimInfo.SecondsToTicks(content.Economy.RecallSeconds) - 1;
            _ticks[(int)JourneyWay.Passage] = (int)SimInfo.SecondsToTicks(content.Economy.PassageSeconds) - 1;
            for (int i = 0; i < content.Spells.Count; i++)
                if (content.Spells[i] is { IsJourney: true } spell) _ticks[(int)JourneyWay.Bulwark] = (int)SimInfo.SecondsToTicks(spell.CastTime);
        }

        public int Count { get; private set; }

        public ref readonly SceneJourneyEnd this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _ends[index];
            }
        }

        /// <param name="interpolator">The moment drawn.</param>
        /// <param name="newest">The newest snapshot; null before there is one.</param>
        /// <param name="own">The player's Claimant.</param>
        public void Update(SnapshotInterpolator interpolator, Snapshot? newest, UnitId own)
        {
            if (interpolator == null) throw new ArgumentNullException(nameof(interpolator));
            Count = 0;
            if (interpolator.From == null || newest == null) return;
            for (int i = 0; i < newest.JourneyCount; i++)
            {
                ref readonly JourneyView j = ref newest.Journey(i);
                int lasts = Math.Max(1, _ticks[(int)j.Way]);
                double waited = interpolator.RenderTick - j.Tick + (j.Arrived ? lasts : 0);
                float age = j.Arrived ? (float)((waited - lasts) * SimInfo.SecondsPerTick) : -1f;
                if (waited < 0 || age >= BurstSeconds) continue;
                var end = new SceneJourneyEnd
                {
                    Team = j.Team, Way = j.Way, Mine = !own.IsNone && j.Unit == own, Leaving = true, Place = j.From,
                    Share = (float)Math.Min(1, waited / lasts), Waited = (float)(waited * SimInfo.SecondsPerTick), Age = age < 0f ? -1f : age,
                };
                if (j.KnowsFrom) _ends[Count++] = end;
                (end.Leaving, end.Place) = (false, j.To);
                if (j.KnowsTo) _ends[Count++] = end;
            }
        }
    }
}
