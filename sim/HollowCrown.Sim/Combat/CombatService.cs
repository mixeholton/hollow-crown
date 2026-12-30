using System;
using System.Collections.Generic;
using HollowCrown.Sim.Abilities;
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
        private readonly MatchTally _tally;

        public CombatService() : this(new long[3], new MatchScore(), new MatchTally()) { }

        internal CombatService(long[] siegeUntilTick, MatchScore score, MatchTally tally)
        {
            _siegeUntilTick = siegeUntilTick;
            _score = score;
            _tally = tally;
        }

        /// <summary>The latest hits by Claimants, for telling their players.</summary>
        public HitLog Hits { get; } = new HitLog();

        /// <summary>The latest harm done to Claimants, for telling the fallen what felled them.</summary>
        public HurtLog Hurts { get; } = new HurtLog();

        /// <summary>Whether a team sees a unit (<see cref="World.CanSee"/>); null: everyone sees everything.</summary>
        internal Func<TeamId, Unit, bool>? Sees { get; set; }

        /// <summary>The tick being simulated, kept in step by <see cref="World"/>; stamps who attacked whom.</summary>
        public long Tick { get; internal set; }

        /// <summary>Adds a hook for the rest of the match. Call during setup, not every tick.</summary>
        public void AddHook(IDamageHook hook) => _hooks.Add(hook ?? throw new ArgumentNullException(nameof(hook)));

        /// <summary>Deals damage. <paramref name="source"/> is null when the attacker has died since launching it.</summary>
        /// <param name="ability">What did it (<see cref="AbilityDefinition.Id"/>), "" for an attack: only told, never asked.</param>
        public DamageResult Deal(Unit? source, Unit target, DamageType type, float amount, string ability = "")
        {
            if (!target.IsAlive || target.Health <= 0f || !(amount > 0f) || float.IsInfinity(amount) || target.IsInvulnerable)
                return DamageResult.None;
            if (target.Summon.Kind == Summons.SummonKind.Doll) return Feel(source, target, type, amount, ability);

            if (source is { IsLikeness: true } && ability.Length > 0) amount *= source.BlowShare; // of its blows the share is off already
            if (source != null) amount += Items.Biting.Of(source, target, ability.Length == 0, Tick);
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
            if (target.Hide.Most > 0f && damage.Type == DamageType.Physical && source != null && source.Team != target.Team)
                mitigated = target.Hide.Through(mitigated, target.Stats.Level);
            if (target.Post.Watches > 0 && source != null && source.Team != target.Team) mitigated *= target.Post.Through;
            Unit? partner = target.Vow.LivingPartner;
            if (partner != null && mitigated > 0f)
            {
                // Mother Wren's vow: the partner takes its share as it is, already mitigated, and passes none on.
                float share = mitigated * target.Vow.Share;
                Land(source, partner, share, damage.Type, ability);
                mitigated -= share;
            }
            Unit? tied = target.Thread.LivingOther;
            if (tied != null && mitigated > 0f && (source == null || source.Team != tied.Team)) Land(source, tied, mitigated * target.Thread.Share, damage.Type, ability); // Isolde's thread; it goes no further
            if (target.Cask.Share > 0f && mitigated > 0f && source != null && source.Team != target.Team) mitigated -= target.Cask.Take(mitigated, source.Id, Tick, damage.Type, ability);
            return Land(source, target, mitigated, damage.Type, ability);
        }

        /// <summary>What strikes Griselda's doll is felt by whom it is made after, through that one's own armor; the doll takes no harm.</summary>
        private DamageResult Feel(Unit? source, Unit doll, DamageType type, float amount, string ability)
        {
            Unit? original = doll.Thread.LivingOther;
            return original == null || source == null || source.Team == original.Team ? DamageResult.None : Deal(source, original, type, amount * doll.Thread.Share, ability);
        }

        /// <summary>What drips from Cuthbert's cask (<see cref="CaskSystem"/>): it was weighed when it ran in, and is lost as it is.</summary>
        internal void Drip(Unit? source, Unit target, float amount) => Land(source, target, amount, target.Cask.Type, target.Cask.Ability);

        /// <summary>Mitigated damage reaching a unit: the attacker is remembered, then shields, health and the kill.</summary>
        private DamageResult Land(Unit? source, Unit target, float mitigated, DamageType type, string ability)
        {
            if (!target.IsAlive || target.Health <= 0f || target.IsInvulnerable) return DamageResult.None;
            mitigated *= target.Frailty;
            if (source != null && source.Team != target.Team && mitigated > 0f)
            {
                // Remembered even if a shield took it all: brains react to being attacked, not to health lost.
                target.LastAttacker = source.Id;
                source.Regalia.Trades?.Forget(); // what was bought has served
                target.Regalia.Trades?.Forget();
                target.LastAttackedAtTick = Tick;
                if (target.Brain.Kind == BrainKind.Monster) target.Brain.Struck.Note(source.Id, Tick);
                _score.Acted(source, target, Tick);
                source.Debt.PayBack(target.Id, mitigated);
                if (target.Peal.Ratio > 0f) target.Peal.Ring(mitigated, target.MaxHealth, Tick);
                if (source.Role == UnitRole.Claimant && target.Role == UnitRole.Claimant)
                {
                    Items.Festering.Harm(source, target, ability.Length == 0, Tick);
                    Items.RegaliaGrowth.Duel(source, Tick);
                    Items.RegaliaGrowth.Duel(target, Tick);
                }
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

            if (source != null && source.Team != target.Team && target.Role != UnitRole.Structure) Heal(source, source, healthLost * Stolen(source, ability.Length == 0));

            bool killed = healthLost > 0f && target.Health <= 0f;
            if (killed)
            {
                target.Fall(source?.Whole.Id ?? UnitId.None);
            }
            if (source != null && source.Role == UnitRole.Claimant && absorbed + healthLost > 0f &&
                (source.Team != target.Team || target.Brain.Kind == BrainKind.Levy) && // one of its own it may deny
                (Sees == null || Sees(source.Team, target)))
                Hits.Add(source.Whole, target, Tick, absorbed + healthLost, killed);
            if (target.IsLikeness) return new DamageResult(mitigated, absorbed, healthLost, false); // nobody has harmed her by it
            if (source?.Team != target.Team) _tally.Harmed(source, target, absorbed + healthLost);
            if (target.Role == UnitRole.Claimant && source?.Team != target.Team && absorbed + healthLost > 0f)
                Hurts.Add(source?.Whole, target.Whole, Tick, absorbed + healthLost, type, ability, killed);
            return new DamageResult(mitigated, absorbed, healthLost, killed);
        }

        /// <summary>The share of the health it takes that comes back to it: by what it is, and by what it holds. A likeness's stays away.</summary>
        private static float Stolen(Unit source, bool attack) =>
            source.IsLikeness ? 0f : source.Leech + Math.Max(0f, source.Stats.Get(attack ? StatId.AttackSteal : StatId.AbilitySteal)) / 100f;

        private bool IsSieging(TeamId team)
        {
            int t = (int)team;
            return t < _siegeUntilTick.Length && _siegeUntilTick[t] > 0 && Tick <= _siegeUntilTick[t];
        }

        /// <summary>Restores health up to the most it can have, less of it while its wounds fester. Dead units cannot be healed. Returns the amount restored.</summary>
        public float Heal(Unit? source, Unit target, float amount)
        {
            if (!target.IsAlive || target.Health <= 0f || !(amount > 0f) || float.IsInfinity(amount)) return 0f;
            float healed = Math.Min(amount * target.Fester.Left, Math.Max(0f, target.MaxHealth - target.Health));
            target.Health += healed;
            if (healed > 0f) _score.Acted(source, target, Tick);
            _tally.Healed(source, healed);
            return healed;
        }

        /// <summary>
        /// 100 / (100 + defence) for positive defence (100 armor halves damage);
        /// 2 − 100 / (100 − defence) for negative defence, so shredding armor raises damage smoothly. What the source
        /// pierces, and what acid has eaten, comes off a positive defence first.
        /// </summary>
        public static float MitigationMultiplier(Unit target, DamageType type, Unit? source = null)
        {
            if (type == DamageType.True) return 1f;

            bool physical = type == DamageType.Physical;
            float defence = target.Stats.Get(physical ? StatId.Armor : StatId.Resist);
            if (defence > 0f) defence *= target.Corrosion.Left;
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
