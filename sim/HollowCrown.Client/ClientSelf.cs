using System;
using HollowCrown.Net;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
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
        private readonly ClaimantKits _kits;
        private readonly RegaliaCatalogue _regalia;
        private readonly WireContent _wire;
        private readonly int _blocking;
        private readonly int _reach;
        private readonly int _magpie;

        public ClientSelf(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            _regalia = content.Regalia;
            _wire = wire;
            _magpie = wire.ArchetypeIndex(Sim.Summons.SummonKinds.Magpie);
            _kits = new ClaimantKits(content, wire);
            // The statuses that stop a cast, as Unit.CanCast reads them, by their bit in the snapshot.
            _blocking = Snapshot.StatusBit(StatusKind.Stun) | Snapshot.StatusBit(StatusKind.Silence) | Snapshot.StatusBit(StatusKind.KnockUp);
            while (OwnStats.Id(_reach) != Sim.Stats.StatId.AttackRange) _reach++;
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
                ClaimantDefinition? of = _kits.Claimant(v.Archetype);
                self.Beat = of?.Measure;
                Marks(self, snapshot, of?.RoundTicks > 0);
                if (self.Shots < 0) self.Shots = of?.Loading?.Shots ?? 0;
                Bird(self, snapshot, of != null && of.Echo.IsAny);
                Others(self, snapshot, in v);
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
            self.Calling = p.Calling;
            self.Gold = p.Gold;
            self.LastAttackedAtTick = p.HitTicksAgo < 0 ? 0 : tick - p.HitTicksAgo;
            self.Order = Order(p);
            self.Casting = v.CastingSlot(tick) >= 0;
            self.CanCast = (v.Statuses & _blocking) == 0;
            self.CanMove = p.CanMove;
            self.DraughtTicks = p.DraughtTicks;
            self.Reach = p.Stats[_reach] / (float)OwnStats.Scale;
            for (int s = 0; s < AbilitySlots.Count; s++)
                self.Abilities[s] = new BotAbility { Definition = _kits.At(v.Archetype, s, p), Rank = p.Ranks[s], ReadyAtTick = tick + p.CooldownTicks[s] };
            for (int s = 0; s < Inventory.Slots; s++) self.Regalia[s] = p.Regalia[s] == 0 ? null : _regalia[p.Regalia[s] - 1];
        }

        private void Others(BotSelf self, Snapshot snapshot, in UnitView first)
        {
            self.OtherCount = 0;
            self.HasLikeness = false;
            bool likenesses = _kits.Claimant(first.Archetype)?.Bodies?.Likeness != null;
            for (int b = 1; b < _wire.BodyCount(first.Archetype); b++)
            {
                int at = OtherBodies.Find(snapshot, _wire, in first, b);
                if (at < 0 && !likenesses) return;
                if (at < 0) continue;
                ref readonly UnitView v = ref snapshot[at];
                if (likenesses)
                {
                    self.Knows(v.Position, v.Health, v.MaxHealth);
                    continue;
                }
                self.Feel(v.Health, v.MaxHealth);
                self.Others[b - 1].Id = v.Id;
                self.Others[b - 1].Position = v.Position;
                self.Others[b - 1].HasHands = v.CastingSlot(snapshot.Tick) < 0 && (v.Statuses & _blocking) == 0;
                self.OtherCount = b;
            }
        }

        /// <summary>What it has in its cask and its organ is told as marks, to everyone who sees it; whom Tibb has been to, on that one.</summary>
        private static void Marks(BotSelf self, Snapshot snapshot, bool visits)
        {
            (self.Cask, self.Notes, self.LentOut, self.Visited, self.IsFlood) = (0f, 0, 0f, UnitId.None, false);
            (self.HasMusic, self.Shots) = (false, 0);
            for (int i = 0; i < snapshot.MarkCount; i++)
            {
                ref readonly MarkView m = ref snapshot.Mark(i);
                if (m.Kind == MarkKind.Visited && visits && !IsOf(self.Team, snapshot, m.Unit)) self.Visited = m.Unit; // the other side's Tibb visits ours
                if (m.Unit != self.Id) continue;
                if (m.Kind == MarkKind.Cask) self.Cask = m.Amount * 0.01f * Snapshot.CaskFull * self.MaxHealth;
                else if (m.Kind == MarkKind.Flood) self.IsFlood = true;
                else if (m.Kind == MarkKind.Music) self.HasMusic = true;
                else if (m.Kind == MarkKind.Shots) self.Shots = m.Amount;
                else if (m.Kind == MarkKind.Fireworks) self.Shots = -1; // as many as he likes
                else if (m.Kind == MarkKind.Ledger) self.LentOut = m.Amount * 0.01f;
                else if (m.Kind >= MarkKind.LowNotes && m.Kind <= MarkKind.HighNotes) self.Notes += m.Amount;
            }
        }

        /// <summary>Her side has one Mags, so a magpie of that side is hers.</summary>
        private void Bird(BotSelf self, Snapshot snapshot, bool has)
        {
            self.HasBird = false;
            for (int i = 0; has && i < snapshot.Count; i++)
            {
                ref readonly UnitView v = ref snapshot[i];
                if (v.Archetype != _magpie || v.Team != self.Team || v.IsDead) continue;
                (self.HasBird, self.BirdAt) = (true, v.Position);
            }
        }

        private static bool IsOf(TeamId team, Snapshot snapshot, UnitId unit)
        {
            for (int i = 0; i < snapshot.Count; i++) if (snapshot[i].Id == unit) return snapshot[i].Team == team;
            return false;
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
