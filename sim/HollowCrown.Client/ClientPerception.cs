using System;
using HollowCrown.Net;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Structures;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// The bots' <see cref="TeamPerception"/> filled from a <see cref="ClientMatchView"/> alone, so a bot plays from
    /// its snapshots (docs/BLUEPRINT.md §3, Client match view row). What the wire does not carry comes from content,
    /// by archetype: the brain, the radius, the attack range (a Claimant's at its level, without what Regalia or a
    /// stance add: a player sees neither as a number). Units in slot order, as the server's perception lists them; the
    /// fallen the view keeps are left out, as the perception leaves them out. Fixed arrays: filling allocates nothing.
    /// </summary>
    public sealed class ClientPerception
    {
        /// <summary>What Capel can take upon himself, of what is shown: poison and wounds are not, nor who has laid it on.</summary>
        private static readonly int Burdens = BurdensShown();

        private readonly WireContent _wire;
        private readonly BrainKind[] _brain;
        private readonly float[] _radius;
        private readonly float[] _attackRange;
        private readonly DeviceDefinition?[] _device;
        private readonly SummonKind[] _summon;
        private readonly bool[] _looksAlike; // to its enemies
        private readonly UnitStats?[] _claimantStats;
        private readonly int[] _at = new int[Snapshot.MaxUnits];
        private readonly int[] _stamp = new int[Snapshot.MaxUnits];
        private int _fill;

        public ClientPerception(GameContent content, WireContent wire, TeamId team)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            _wire = wire ?? throw new ArgumentNullException(nameof(wire));
            Perception = new TeamPerception(team, Snapshot.MaxUnits);
            int n = wire.ArchetypeCount;
            _brain = new BrainKind[n];
            _radius = new float[n];
            _attackRange = new float[n];
            _device = new DeviceDefinition?[n];
            _summon = new SummonKind[n];
            _looksAlike = new bool[n];
            _claimantStats = new UnitStats?[n];
            for (int a = 1; a < n; a++) Describe(content, a, wire.Archetype(a));
        }

        public TeamPerception Perception { get; }

        private static int BurdensShown()
        {
            int bits = 0;
            foreach (Sim.Statuses.StatusKind kind in Snapshot.ShownStatuses) if (Sim.Abilities.TakeOnEffect.Goes(kind)) bits |= Snapshot.StatusBit(kind);
            return bits;
        }

        /// <summary>Refills <see cref="Perception"/> from <paramref name="view"/> as it is now.</summary>
        public void Fill(ClientMatchView view) => Fill(view, Perception);

        /// <summary>Refills <paramref name="perception"/> (of the view's team, as many units as the wire) from <paramref name="view"/>.</summary>
        public void Fill(ClientMatchView view, TeamPerception perception)
        {
            if (view == null) throw new ArgumentNullException(nameof(view));
            if (perception == null) throw new ArgumentNullException(nameof(perception));
            if (view.Team != perception.Team) throw new ArgumentException($"a view of {view.Team}, not {perception.Team}", nameof(view));
            _fill++;
            for (int i = 0; i < view.Count; i++)
            {
                int slot = view[i].View.Id.Index;
                _at[slot] = i;
                _stamp[slot] = _fill;
            }
            perception.Begin(view.Tick);
            for (int slot = 0; slot < Snapshot.MaxUnits; slot++)
            {
                if (_stamp[slot] != _fill) continue;
                ref readonly KnownUnit k = ref view[_at[slot]];
                ref readonly UnitView v = ref k.View;
                if (v.IsDead) continue;
                (int body, int bodies, bool likeness) = Body(view, i: _at[slot]);
                perception.Append(new Sighting(v.Id, v.Team, v.Role, _brain[v.Archetype], _wire.LaneAt(v.Lane), v.Position,
                    _radius[v.Archetype], v.Health, v.MaxHealth, AttackRange(v.Archetype, v.Level), v.Invulnerable,
                    v.Role == UnitRole.Claimant ? v.Level : 1, k.Visible, k.SeenAtTick, _device[v.Archetype], _summon[v.Archetype], body, bodies, likeness, v.Role == UnitRole.Claimant && (v.Statuses & Burdens) != 0));
            }
        }

        /// <summary>As <see cref="Sighting.Body"/> has it. A side has one of each Claimant, so all that look like her are the one.</summary>
        private (int Body, int Bodies, bool Likeness) Body(ClientMatchView view, int i)
        {
            ref readonly KnownUnit k = ref view[i];
            int body = _wire.Body(k.View.Archetype);
            if (!_looksAlike[k.View.Archetype]) return (body, _wire.BodyCount(k.View.Archetype), false);
            if (k.View.Team == view.Team) return (body, body == 0 ? 1 : _wire.BodyCount(k.View.Archetype), body > 0);
            int before = 0, all = 0;
            for (int n = 0; n < view.Count; n++)
            {
                ref readonly KnownUnit other = ref view[n];
                if (other.View.Archetype != k.View.Archetype || other.View.Team != k.View.Team || other.View.IsDead) continue;
                if (other.View.Id.Index < k.View.Id.Index) before++;
                if (other.Visible) all++;
            }
            return (before, Math.Max(1, all), false);
        }

        private float AttackRange(int archetype, int level)
        {
            UnitStats? stats = _claimantStats[archetype];
            if (stats == null) return _attackRange[archetype];
            stats.Level = Math.Max(1, level);
            return stats.Get(StatId.AttackRange);
        }

        private void Describe(GameContent content, int archetype, string id)
        {
            for (int c = 0; c < content.Claimants.Count; c++)
            {
                ClaimantDefinition d = content.Claimants[c];
                if (d.Id != _wire.Archetype(_wire.FirstBody(archetype))) continue;
                _brain[archetype] = BrainKind.None;
                _looksAlike[archetype] = d.Bodies?.Likeness != null;
                _radius[archetype] = _wire.Body(archetype) == 0 ? d.Radius : d.Bodies!.Others[_wire.Body(archetype) - 1].Radius;
                var stats = new UnitStats(1);
                for (int i = 0; i < d.Stats.Length; i++) stats.SetBase(d.Stats[i], d.Base[i], d.PerLevel[i]);
                _claimantStats[archetype] = stats;
                return;
            }
            foreach (string levy in content.Levies.Ids)
            {
                if (levy != id) continue;
                var d = content.Levies.Get(id);
                (_brain[archetype], _radius[archetype], _attackRange[archetype]) = (BrainKind.Levy, d.Radius, d.AttackRange);
                return;
            }
            if (content.Structures.TryGet(id, out StructureDefinition? s))
            {
                BrainKind kind = id == "throne" ? BrainKind.Throne : id == KnightSystem.Id ? BrainKind.Knight : s!.Attacks ? BrainKind.Bulwark : BrainKind.None;
                (_brain[archetype], _radius[archetype], _attackRange[archetype]) = (kind, s!.Radius, s.AttackRange);
                return;
            }
            if (content.Devices.Find(id) is DeviceDefinition device)
            {
                (_radius[archetype], _device[archetype]) = (device.Radius, device);
                return;
            }
            if (SummonKinds.Of(id) is SummonKind summon && summon != SummonKind.None)
            {
                (_brain[archetype], _radius[archetype], _attackRange[archetype]) = (BrainKind.None, SummonKinds.Radius(summon), SummonKinds.AttackRange(summon));
                _summon[archetype] = summon;
                return;
            }
            var m = content.Monsters.Monster(id);
            (_brain[archetype], _radius[archetype], _attackRange[archetype]) = (BrainKind.Monster, m.Radius, m.AttackRange);
        }
    }
}
