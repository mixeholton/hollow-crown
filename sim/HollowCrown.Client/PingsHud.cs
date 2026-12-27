using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One ping as the player is shown it.</summary>
    public struct PingMark
    {
        public UnitId Unit;
        /// <summary>Who pings.</summary>
        public string Name;
        public PingKind Kind;
        public Vec2 At;
        /// <summary>When: another tick is another ping.</summary>
        public uint Tick;
        /// <summary>How old it is.</summary>
        public float Seconds;
    }

    /// <summary>What the player's team points out to it (docs/BLUEPRINT.md §3, Pings), for the ground, the small map and the ear. Updating allocates nothing.</summary>
    public sealed class PingsHud
    {
        /// <summary>How long one is shown.</summary>
        public const float Lasts = (float)Snapshot.PingTicks / SimInfo.TicksPerSecond;

        private readonly PingMark[] _marks = new PingMark[Snapshot.MaxPings];

        public int Count { get; private set; }
        public ref readonly PingMark this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _marks[index];
            }
        }

        /// <param name="score">Of the same snapshot: it knows everybody's name.</param>
        public void Update(Snapshot snapshot, ScoreHud score)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (score == null) throw new ArgumentNullException(nameof(score));
            Count = 0;
            for (int i = 0; i < snapshot.PingCount; i++)
            {
                ref readonly PingView p = ref snapshot.Ping(i);
                _marks[Count++] = new PingMark
                {
                    Unit = p.Unit, Name = NameOf(p.Unit, score), Kind = p.Kind, At = p.At, Tick = p.Tick,
                    Seconds = (snapshot.Tick - p.Tick) / (float)SimInfo.TicksPerSecond,
                };
            }
        }

        /// <summary>"Brakka: come here".</summary>
        public static string Words(in PingMark mark) => mark.Name + (mark.Kind == PingKind.Danger ? ": danger" : ": come here");

        private static string NameOf(UnitId unit, ScoreHud score)
        {
            for (int i = 0; i < score.OwnCount; i++) if (score[i].Unit == unit) return score[i].Name;
            return "";
        }
    }
}
