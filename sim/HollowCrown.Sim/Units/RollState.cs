using HollowCrown.Sim.Core;

namespace HollowCrown.Sim.Units
{
    /// <summary>Hugh's passive: running straight on he gathers way, so many metres at most, and each is worth more speed and a harder next blow.</summary>
    public readonly struct Rolling
    {
        public readonly float Most;
        /// <summary>For each metre: what his next blow deals more, as a share, and how much faster he is.</summary>
        public readonly float PerMetre, Speed;

        public Rolling(float most, float perMetre, float speed) => (Most, PerMetre, Speed) = (most, perMetre, speed);

        public bool IsAny => Most > 0f;
    }

    /// <summary>How far Hugh has run straight on (<see cref="Abilities.RollSystem"/>). Hashed.</summary>
    public sealed class RollState
    {
        /// <summary>So long he may stand and not lose it.</summary>
        public const long StandsTicks = SimInfo.TicksPerSecond * 4 / 5;
        /// <summary>His heading follows where he goes by so much a tick: a wide bend keeps his way, a sharp turn loses it.</summary>
        public const float Bends = 0.1f;
        /// <summary>The cosine of the turn that loses it, 45 degrees.</summary>
        public const float Turn = 0.7071f;
        /// <summary>Metres in one tick: less is standing, more is no running.</summary>
        public const float Least = 0.02f, Leap = 1.5f;

        /// <summary>None for everyone but Hugh.</summary>
        public Rolling Rule { get; internal set; }
        public float Metres { get; private set; }
        public Vec2 Heading { get; private set; }
        public Vec2 LastAt { get; private set; }
        public long LastMovedAt { get; private set; }
        /// <summary>First tick on which a turn or a stand loses it again.</summary>
        public long GreasedUntil { get; private set; }
        /// <summary>First tick on which a blow uses it up again.</summary>
        public long KeepsUntil { get; private set; }

        public bool IsFull => Rule.IsAny && Metres >= Rule.Most;

        /// <summary>Where he is at the end of a tick; <paramref name="thrown"/>: that is not his own doing.</summary>
        internal void Step(Vec2 at, long tick, bool thrown)
        {
            Vec2 way = at - LastAt;
            LastAt = at;
            float length = way.Length;
            if (thrown || length > Leap) Stop();
            else if (length < Least)
            {
                if (tick >= GreasedUntil && tick - LastMovedAt >= StandsTicks) Stop();
            }
            else
            {
                way *= 1f / length;
                LastMovedAt = tick;
                if (Heading == Vec2.Zero || tick < GreasedUntil) Heading = way;
                else if (Heading.X * way.X + Heading.Y * way.Y < Turn)
                {
                    Metres = 0f;
                    Heading = way;
                }
                else Heading = (Heading * (1f - Bends) + way * Bends).Normalized;
                Metres = System.Math.Min(Rule.Most, Metres + length);
            }
        }

        /// <summary>What he has gathered, for a blow; it is used up.</summary>
        internal float Spend(long tick)
        {
            float metres = Metres;
            if (tick >= KeepsUntil) Metres = 0f;
            return metres;
        }

        internal void Grease(long until, bool full)
        {
            if (until > GreasedUntil) GreasedUntil = until;
            if (!full) return;
            Metres = Rule.Most;
            KeepsUntil = until;
        }

        internal void Stop()
        {
            Metres = 0f;
            Heading = Vec2.Zero;
        }

        /// <summary>On death: he starts from nothing.</summary>
        internal void Rest()
        {
            Stop();
            LastMovedAt = GreasedUntil = KeepsUntil = 0;
        }

        internal void Clear()
        {
            Rule = default;
            LastAt = Vec2.Zero;
            Rest();
        }
    }
}
