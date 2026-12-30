using System;
using HollowCrown.Sim.Stats;

namespace HollowCrown.Net
{
    /// <summary>
    /// A Claimant's stats on the wire (protocol 14), for its own side's eyes: what the panel shows and what the
    /// abilities' texts reckon with, everything that raises or lowers them included. Hundredths. Its most health, most
    /// resource and speed travel elsewhere already (<see cref="UnitView"/>, <see cref="ClaimantPrivate.MoveSpeedMm"/>).
    /// </summary>
    public static class OwnStats
    {
        public const int Count = 15, Scale = 100, Min = -1_000 * Scale, Max = 100_000 * Scale;
        private const int GroupBits = 6;

        private static readonly StatId[] Carried =
        {
            StatId.AttackDamage, StatId.AbilityPower, StatId.AttackSpeed, StatId.AttackRange, StatId.Armor,
            StatId.Resist, StatId.AbilityHaste, StatId.HealthRegen, StatId.ResourceRegen,
            StatId.ArmorPierce, StatId.ResistPierce, StatId.MonsterDamage, StatId.MonsterMending,
            StatId.AttackSteal, StatId.AbilitySteal,
        };

        public static StatId Id(int index) => Carried[index];

        internal static void Capture(UnitStats stats, int[] into)
        {
            for (int i = 0; i < Count; i++) into[i] = Hundredths(stats.Get(Carried[i]));
        }

        /// <summary>A value as the wire carries it: to the nearest hundredth, within its limits (a bad number is 0).</summary>
        public static int Hundredths(float value)
        {
            if (float.IsNaN(value)) return 0;
            if (value <= Min / Scale) return Min;
            return value >= Max / Scale ? Max : (int)MathF.Round(value * Scale);
        }

        internal static bool Same(int[] a, int[] b)
        {
            for (int i = 0; i < Count; i++) if (a[i] != b[i]) return false;
            return true;
        }

        internal static void Write(BitWriter w, int[] stats)
        {
            for (int i = 0; i < Count; i++) w.WriteSigned(stats[i], GroupBits);
        }

        internal static bool Read(BitReader r, int[] into)
        {
            for (int i = 0; i < Count; i++)
            {
                into[i] = r.ReadSigned(GroupBits);
                if (r.IsBad || into[i] < Min || into[i] > Max) return false;
            }
            return true;
        }

        /// <summary>Which ones changed, a bit each, and those alone.</summary>
        internal static void WriteChanges(BitWriter w, int[] now, int[] was)
        {
            for (int i = 0; i < Count; i++)
            {
                w.WriteBool(now[i] != was[i]);
                if (now[i] != was[i]) w.WriteSigned(now[i], GroupBits);
            }
        }

        internal static bool ReadChanges(BitReader r, int[] was, int[] into)
        {
            for (int i = 0; i < Count; i++)
            {
                into[i] = r.ReadBool() ? r.ReadSigned(GroupBits) : was[i];
                if (r.IsBad || into[i] < Min || into[i] > Max) return false;
            }
            return true;
        }
    }
}
