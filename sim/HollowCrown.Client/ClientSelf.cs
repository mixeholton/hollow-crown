using System;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// A bot's <see cref="BotSelf"/> filled from its team's snapshot alone, as the server fills it from the live unit
    /// (docs/BLUEPRINT.md §3, Client match view row): the Claimant's view (place, health, resource, level, statuses,
    /// cast) and its private block (gold, skill points, ranks, cooldowns, Regalia, order, last hit). Abilities and
    /// Regalia are looked up in content by their wire numbers. Filling allocates nothing.
    /// </summary>
    public sealed class ClientSelf
    {
        private readonly AbilityDefinition?[][] _kits;
        private readonly RegaliaCatalogue _regalia;
        private readonly int _blocking;

        public ClientSelf(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            _regalia = content.Regalia;
            _kits = new AbilityDefinition?[wire.ArchetypeCount][];
            for (int a = 1; a < wire.ArchetypeCount; a++)
            {
                string id = wire.Archetype(a);
                for (int c = 0; c < content.Claimants.Count; c++)
                {
                    if (content.Claimants[c].Id != id) continue;
                    var kit = new AbilityDefinition?[AbilitySlots.Count];
                    AbilityDefinition[] abilities = content.Claimants[c].Abilities;
                    for (int s = 0; s < kit.Length && s < abilities.Length; s++) kit[s] = abilities[s];
                    _kits[a] = kit;
                }
            }
            // The statuses that stop a cast, as Unit.CanCast reads them, by their bit in the snapshot.
            for (int s = 0; s < Snapshot.ShownStatuses.Length; s++)
            {
                StatusKind kind = Snapshot.ShownStatuses[s];
                if (kind == StatusKind.Stun || kind == StatusKind.Silence || kind == StatusKind.KnockUp) _blocking |= 1 << s;
            }
        }

        /// <summary>
        /// Fills <paramref name="self"/> with Claimant <paramref name="claimant"/> as <paramref name="snapshot"/> shows
        /// it. False, changing nothing, if the snapshot has no private block for it (not of the snapshot's team).
        /// </summary>
        public bool Fill(BotSelf self, Snapshot snapshot, UnitId claimant)
        {
            if (self == null) throw new ArgumentNullException(nameof(self));
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            for (int i = 0; i < snapshot.PrivateCount; i++)
            {
                ClaimantPrivate p = snapshot.Private(i);
                ref readonly UnitView v = ref snapshot[p.View];
                if (v.Id != claimant) continue;
                Fill(self, in v, p, snapshot.Tick);
                return true;
            }
            return false;
        }

        private void Fill(BotSelf self, in UnitView v, ClaimantPrivate p, long tick)
        {
            self.Id = v.Id;
            self.Team = v.Team;
            self.Role = v.Role;
            self.Position = v.Position;
            self.Health = v.Health;
            self.MaxHealth = v.MaxHealth;
            self.Resource = v.Resource;
            self.IsDead = v.IsDead;
            self.Level = v.Level;
            self.SkillPoints = p.SkillPoints;
            self.Gold = p.Gold;
            self.LastAttackedAtTick = p.HitTicksAgo < 0 ? 0 : tick - p.HitTicksAgo;
            self.Order = Order(p);
            self.Casting = v.CastSlot >= 0;
            self.CanCast = (v.Statuses & _blocking) == 0;
            AbilityDefinition?[]? kit = _kits[v.Archetype];
            for (int s = 0; s < AbilitySlots.Count; s++)
                self.Abilities[s] = new BotAbility { Definition = kit?[s], Rank = p.Ranks[s], ReadyAtTick = tick + p.CooldownTicks[s] };
            for (int s = 0; s < Inventory.Slots; s++) self.Regalia[s] = p.Regalia[s] == 0 ? null : _regalia[p.Regalia[s] - 1];
        }

        private static UnitOrder Order(ClaimantPrivate p) => p.Order switch
        {
            OrderType.Move => UnitOrder.MoveTo(p.OrderPoint),
            OrderType.Attack => UnitOrder.AttackUnit(p.OrderTarget),
            OrderType.Cast => UnitOrder.CastAbility(p.OrderSlot, p.OrderPoint, p.OrderTarget),
            OrderType.Claim => UnitOrder.ClaimCrown(),
            OrderType.Recall => UnitOrder.RecallHome(),
            OrderType.AttackMove => UnitOrder.AttackMoveTo(p.OrderPoint, p.OrderTarget),
            _ => UnitOrder.None,
        };
    }
}
