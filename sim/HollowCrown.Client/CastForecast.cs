using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// What a cast sent now will do to its Claimant's walk, as the server's casting system will judge it
    /// (<see cref="CastingSystem"/>): nothing, for an instant one in range and for one that cannot go off; a halt, or a
    /// slower step, as long as its wind-up; or something the client cannot tell. From content and the newest snapshot's private block,
    /// so a guess: a snapshot corrects it. Nothing allocates.
    /// </summary>
    public sealed class CastForecast
    {
        /// <summary>The cast walks into range, dashes, roots or hides its Claimant: the server's to say.</summary>
        public const int Unknown = -1;
        /// <summary>A target's body is at least this wide, so its edge is that much nearer than its middle.</summary>
        private const float LeastTargetRadius = 0.35f;

        private readonly ClaimantKits _kits;
        private readonly CastNeeds _needs;
        private readonly int _blocking;
        private readonly int[] _ranks = new int[AbilitySlots.Count];
        private readonly long[] _readyAt = new long[AbilitySlots.Count];
        private readonly bool[] _lacking = new bool[AbilitySlots.Count];
        private readonly AbilityDefinition?[] _kit = new AbilityDefinition?[AbilitySlots.Count];
        private int _resource, _health;
        private bool _canCast, _canMove;

        public CastForecast(GameContent content, WireContent wire)
        {
            _kits = new ClaimantKits(content, wire);
            _needs = new CastNeeds(wire);
            _blocking = Snapshot.StatusBit(StatusKind.Stun) | Snapshot.StatusBit(StatusKind.Silence) | Snapshot.StatusBit(StatusKind.KnockUp);
        }

        /// <summary>Takes the Claimant's abilities from <paramref name="snapshot"/>, if it is in it.</summary>
        public void OnSnapshot(Snapshot snapshot, UnitId claimant)
        {
            for (int i = 0; i < snapshot.PrivateCount; i++)
            {
                ClaimantPrivate p = snapshot.Private(i);
                ref readonly UnitView v = ref snapshot[p.View];
                if (v.Id != claimant) continue;
                _resource = v.Resource;
                _health = v.Health;
                _canCast = (v.Statuses & _blocking) == 0 && !p.Displaced;
                _canMove = p.CanMove;
                for (int s = 0; s < AbilitySlots.Count; s++)
                {
                    _kit[s] = _kits.At(v.Archetype, s, p);
                    _ranks[s] = p.Ranks[s];
                    _lacking[s] = _kit[s] is AbilityDefinition a && _needs.LacksGrave(snapshot, in v, a, _ranks[s]);
                    _readyAt[s] = snapshot.Tick + p.CooldownTicks[s];
                }
                return;
            }
        }

        /// <summary>
        /// Ticks the Claimant will stand still, or go slowly (<see cref="WalksOn"/>), for <paramref name="command"/>, a cast that applies on
        /// <paramref name="tick"/> with the Claimant at <paramref name="from"/>: 0 if it walks on, or <see cref="Unknown"/>.
        /// </summary>
        public int StandTicks(in Command command, long tick, Vec2 from)
        {
            AbilityDefinition? ability = AbilitySlots.IsValidSlot(command.Slot) ? _kit[command.Slot] : null;
            if (ability != null && ability.Body > 0) return 0; // another body stands for it
            if (ability == null || !_canCast || ability.NeedsFeet && !_canMove || _lacking[command.Slot]) return 0;
            int rank = _ranks[command.Slot];
            if (rank == 0 || !ability.CanPay(rank, _resource, _health) || _readyAt[command.Slot] > tick + HeldCast.WaitTicks) return 0;

            float gap = Vec2.Distance(from, command.Point) - ability.Targeting.Range;
            if (ability.Targeting.Type == TargetingType.Unit) gap -= LeastTargetRadius;
            bool ranged = ability.Targeting.Type == TargetingType.Unit || ability.Targeting.Type == TargetingType.Point;
            if (ranged && gap > 0f) return Unknown;
            for (int i = 0; i < ability.Effects.Count; i++)
            {
                IEffect effect = ability.Effects[i];
                if (effect is DashEffect || effect is FerryEffect || effect is StepEffect || effect is ToBulwarkEffect || effect is DeployEffect || effect is HideInLevyEffect || effect is ReelEffect || effect is ChangeEndsEffect || effect is LikenessEffect || effect is TradeEffect) return Unknown;
            }
            return (int)SimInfo.SecondsToTicks(ability.CastTime);
        }

        /// <summary>Whether it goes on where it was going while it winds up what <paramref name="command"/> casts.</summary>
        public bool WalksOn(in Command command) =>
            AbilitySlots.IsValidSlot(command.Slot) && _kit[command.Slot] is AbilityDefinition ability && CastRules.WalksOn(command.Slot, ability);
    }
}
