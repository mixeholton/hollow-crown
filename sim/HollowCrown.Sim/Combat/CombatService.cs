using System;
using System.Collections.Generic;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim.Combat
{
    /// <summary>
    /// The one path all damage takes (docs/BLUEPRINT.md §2.2):
    /// raw amount → before-mitigation hooks → armor/resist → after-mitigation hooks → shields → health.
    /// The killing blow marks the target dead and records the killer; the death system does the rest.
    /// </summary>
    public sealed class CombatService
    {
        /// <summary>Structure damage factor for a besieging team's Levies (docs/BLUEPRINT.md §13, the Gaoler).</summary>
        public const float SiegeStructureMultiplier = 2f;

        private readonly List<IDamageHook> _hooks = new List<IDamageHook>();
        private readonly long[] _siegeUntilTick;
        private readonly MatchScore _score;

        public CombatService() : this(new long[3], new MatchScore()) { }

        internal CombatService(long[] siegeUntilTick, MatchScore score)
        {
            _siegeUntilTick = siegeUntilTick;
            _score = score;
        }

        /// <summary>The latest hits by Claimants, for telling their players.</summary>
        public HitLog Hits { get; } = new HitLog();

        /// <summary>Whether a team sees a unit (<see cref="World.CanSee"/>); null: everyone sees everything.</summary>
        internal Func<TeamId, Unit, bool>? Sees { get; set; }

        /// <summary>The tick being simulated, kept in step by <see cref="World"/>; stamps who attacked whom.</summary>
        public long Tick { get; internal set; }

        /// <summary>Adds a hook for the rest of the match. Call during setup, not every tick.</summary>
        public void AddHook(IDamageHook hook) => _hooks.Add(hook ?? throw new ArgumentNullException(nameof(hook)));

        /// <summary>Deals damage. <paramref name="source"/> is null when the attacker has died since launching it.</summary>
        public DamageResult Deal(Unit? source, Unit target, DamageType type, float amount)
        {
            if (!target.IsAlive || target.Health <= 0f || !(amount > 0f) || float.IsInfinity(amount) || target.IsInvulnerable)
                return DamageResult.None;

            var damage = new DamageInfo { Source = source, Target = target, Type = type, Amount = amount };

            for (int i = 0; i < _hooks.Count; i++) _hooks[i].BeforeMitigation(ref damage);
            if (source != null && target.Role == UnitRole.Structure)
            {
                damage.Amount *= source.StructureDamageMultiplier;
                if (source.Brain.Kind == BrainKind.Levy && IsSieging(source.Team)) damage.Amount *= SiegeStructureMultiplier;
            }
            if (source != null && target.Brain.Kind == BrainKind.Monster) damage.Amount *= 1f + source.Stats.Get(StatId.MonsterDamage) / 100f;
            damage.Amount *= MitigationMultiplier(target, damage.Type, source);
            for (int i = 0; i < _hooks.Count; i++) _hooks[i].AfterMitigation(ref damage);

            float mitigated = float.IsNaN(damage.Amount) ? 0f : Math.Max(0f, damage.Amount);
            Unit? partner = target.Vow.LivingPartner;
            if (partner != null && mitigated > 0f)
            {
                // Mother Wren's vow: the partner takes its share as it is, already mitigated, and passes none on.
                float share = mitigated * target.Vow.Share;
                Land(source, partner, share);
                mitigated -= share;
            }
            return Land(source, target, mitigated);
        }

        /// <summary>Mitigated damage reaching a unit: the attacker is remembered, then shields, health and the kill.</summary>
        private DamageResult Land(Unit? source, Unit target, float mitigated)
        {
            if (!target.IsAlive || target.Health <= 0f || target.IsInvulnerable) return DamageResult.None;
            if (source != null && source.Team != target.Team && mitigated > 0f)
            {
                // Remembered even if a shield took it all: brains react to being attacked, not to health lost.
                target.LastAttacker = source.Id;
                target.LastAttackedAtTick = Tick;
                if (target.Brain.Kind == BrainKind.Monster) target.Brain.Struck.Note(source.Id, Tick);
                _score.Acted(source, target, Tick);
                if (target.Peal.Ratio > 0f) target.Peal.Ring(mitigated, target.Stats.Get(StatId.MaxHealth), Tick);
            }
            float absorbed = target.Shields.Absorb(mitigated);
            float healthLost = Math.Min(target.Health, mitigated - absorbed);
            target.Health -= healthLost;
            if (target.Prophecy.IsActive) target.Prophecy.Lost += healthLost;
            if (source != null && source.SentenceRatio > 0f && healthLost > 0f && source.Team != target.Team)
            {
                // Mordaunt's Sentence: one Headsman per victim; a new one starts the count again.
                if (target.SentencedBy != source.Id) target.Sentence = 0f;
                target.SentencedBy = source.Id;
                target.Sentence += healthLost * source.SentenceRatio;
                target.SentencedAtTick = Tick;
            }

            if (source != null && target.Brain.Kind == BrainKind.Monster) Heal(source, source, healthLost * source.Stats.Get(StatId.MonsterMending) / 100f);

            bool killed = healthLost > 0f && target.Health <= 0f;
            if (killed)
            {
                target.IsDead = true;
                target.Killer = source?.Id ?? UnitId.None;
            }
            if (source != null && source.Role == UnitRole.Claimant && source.Team != target.Team && absorbed + healthLost > 0f &&
                (Sees == null || Sees(source.Team, target)))
                Hits.Add(source, target, Tick, absorbed + healthLost, killed);
            return new DamageResult(mitigated, absorbed, healthLost, killed);
        }

        private bool IsSieging(TeamId team)
        {
            int t = (int)team;
            return t < _siegeUntilTick.Length && _siegeUntilTick[t] > 0 && Tick <= _siegeUntilTick[t];
        }

        /// <summary>Restores health up to the MaxHealth stat. Dead units cannot be healed. Returns the amount restored.</summary>
        public float Heal(Unit? source, Unit target, float amount)
        {
            if (!target.IsAlive || target.Health <= 0f || !(amount > 0f) || float.IsInfinity(amount)) return 0f;
            float healed = Math.Min(amount, Math.Max(0f, target.Stats.Get(StatId.MaxHealth) - target.Health));
            target.Health += healed;
            if (healed > 0f) _score.Acted(source, target, Tick);
            return healed;
        }

        /// <summary>
        /// 100 / (100 + defence) for positive defence (100 armor halves damage);
        /// 2 − 100 / (100 − defence) for negative defence, so shredding armor raises damage smoothly. What the source
        /// pierces comes off a positive defence first.
        /// </summary>
        public static float MitigationMultiplier(Unit target, DamageType type, Unit? source = null)
        {
            if (type == DamageType.True) return 1f;

            bool physical = type == DamageType.Physical;
            float defence = target.Stats.Get(physical ? StatId.Armor : StatId.Resist);
            if (source != null && defence > 0f) defence *= 1f - Math.Clamp(source.Stats.Get(physical ? StatId.ArmorPierce : StatId.ResistPierce) / 100f, 0f, MostPierced);
            return Mitigation(defence);
        }

        /// <summary>No one ignores more than this share of armor or resist.</summary>
        public const float MostPierced = 0.6f;

        /// <summary>The share of a blow that armor or resist lets through, as above.</summary>
        public static float Mitigation(float defence)
        {
            return defence >= 0f ? 100f / (100f + defence) : 2f - 100f / (100f - defence);
        }
    }
}
