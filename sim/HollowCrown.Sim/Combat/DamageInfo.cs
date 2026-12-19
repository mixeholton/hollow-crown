using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    /// <summary>A hit on its way through the damage pipeline. Hooks may change Type and Amount.</summary>
    public struct DamageInfo
    {
        /// <summary>Null when the attacker died before its projectile landed.</summary>
        public Unit? Source;
        public Unit Target;
        public DamageType Type;
        public float Amount;
    }

    /// <summary>
    /// Lets passives, items and buffs change damage (for example "+10% damage to low-health targets" or
    /// "take 20 less damage per hit"). Hooks run in the order they were added, for every hit in the match.
    /// </summary>
    public interface IDamageHook
    {
        /// <summary>Runs on the raw amount, before armor or resist.</summary>
        void BeforeMitigation(ref DamageInfo damage);

        /// <summary>Runs after armor or resist, before shields.</summary>
        void AfterMitigation(ref DamageInfo damage);
    }

    /// <summary>What one hit did, for events, death recaps and tests.</summary>
    public readonly struct DamageResult
    {
        public static readonly DamageResult None = default;

        /// <summary>Amount after hooks and mitigation, before shields.</summary>
        public readonly float Mitigated;
        public readonly float Absorbed;
        public readonly float HealthLost;
        /// <summary>True only for the hit that brought health to zero.</summary>
        public readonly bool Killed;

        public DamageResult(float mitigated, float absorbed, float healthLost, bool killed)
        {
            Mitigated = mitigated;
            Absorbed = absorbed;
            HealthLost = healthLost;
            Killed = killed;
        }
    }
}
