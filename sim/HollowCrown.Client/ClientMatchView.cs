using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Structures;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>One unit as a client knows it: seen in the latest snapshot, or remembered.</summary>
    public struct KnownUnit
    {
        /// <summary>
        /// As the latest snapshot shows it when <see cref="Visible"/>; otherwise as last seen (its statuses and cast
        /// too, stale), or for a structure never seen, where the map puts it at full health.
        /// </summary>
        public UnitView View;
        /// <summary>In the latest snapshot.</summary>
        public bool Visible;
        /// <summary>The tick this was true; 0 for a structure never seen.</summary>
        public long SeenAtTick;
    }

    /// <summary>
    /// One team's view of the match built from its snapshots alone, for the HUD and for a bot that plays as a
    /// client (docs/BLUEPRINT.md §3, Client match view row). It knows what <c>TeamPerception</c> knows on the
    /// server: every unit in the latest snapshot; each enemy Claimant it has lost sight of, as last seen, until it
    /// is seen again or seen to fall; and every enemy structure, since the map places them (as last seen, at full
    /// health if never seen). Unlike the perception it keeps the fallen the snapshot shows (a dead Claimant
    /// waiting to respawn, rubble), flagged <see cref="UnitView.IsDead"/>, and a structure once seen to fall stays
    /// listed as rubble. Fixed arrays: updating allocates nothing.
    /// </summary>
    public sealed class ClientMatchView
    {
        private readonly UnitView[] _structures;
        private readonly KnownUnit[] _now = new KnownUnit[Snapshot.MaxUnits];
        // Per unit slot: what was last seen of an enemy Claimant or structure (Id none if nothing).
        private readonly UnitView[] _memory = new UnitView[Snapshot.MaxUnits];
        private readonly long[] _memoryTick = new long[Snapshot.MaxUnits];
        // Per unit slot: the update that last showed it, so a remembered unit is never listed twice.
        private readonly int[] _shownAt = new int[Snapshot.MaxUnits];
        // The slots of enemy Claimants ever seen: few, so the remembered ones are found without a walk of every slot.
        private readonly int[] _claimantSlots = new int[Snapshot.MaxUnits];
        private readonly bool[] _isClaimantSlot = new bool[Snapshot.MaxUnits];
        private int _claimantCount;
        private int _update;

        /// <param name="content">The match's content: its map gives the structures, spawned as the server spawns them.</param>
        public ClientMatchView(GameContent content, WireContent wire, TeamId team)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            if (team != TeamId.Team1 && team != TeamId.Team2) throw new ArgumentOutOfRangeException(nameof(team));
            Team = team;
            _structures = Structures(content, wire);
        }

        public TeamId Team { get; }
        /// <summary>The latest snapshot's tick; 0 before the first.</summary>
        public long Tick { get; private set; }
        public int Count { get; private set; }
        public ref readonly KnownUnit this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _now[index];
            }
        }

        /// <summary>Both teams' structures as the match starts, in the server's spawn order.</summary>
        public int StructureCount => _structures.Length;
        public ref readonly UnitView Structure(int index) => ref _structures[index];

        /// <summary>
        /// Takes a newer snapshot of this team. False, changing nothing, for one no newer than the last (a late or
        /// repeated one: the view only moves forward).
        /// </summary>
        public bool Update(Snapshot snapshot)
        {
            if (snapshot == null) throw new ArgumentNullException(nameof(snapshot));
            if (snapshot.Team != Team) throw new ArgumentException($"a snapshot of {snapshot.Team}, not {Team}", nameof(snapshot));
            if (_update > 0 && snapshot.Tick <= Tick) return false;
            long tick = snapshot.Tick;
            Tick = tick;
            _update++;
            Count = 0;
            for (int i = 0; i < snapshot.Count; i++)
            {
                ref readonly UnitView v = ref snapshot[i];
                int slot = v.Id.Index;
                _shownAt[slot] = _update;
                Add(in v, true, tick);
                // Our own units are remembered too, harmlessly: they are in every snapshot, so never listed from memory.
                if (v.Role == UnitRole.Claimant)
                {
                    if (v.IsDead)
                    {
                        _memory[slot].Id = UnitId.None; // seen to fall: where it respawns is not seen
                        continue;
                    }
                    if (!_isClaimantSlot[slot])
                    {
                        _isClaimantSlot[slot] = true; // once, though it may be forgotten and seen again
                        _claimantSlots[_claimantCount++] = slot;
                    }
                    Remember(slot, in v, tick);
                }
                else if (v.Role == UnitRole.Structure) Remember(slot, in v, tick); // rubble included
            }

            for (int i = 0; i < _claimantCount; i++)
            {
                int slot = _claimantSlots[i];
                if (_shownAt[slot] != _update && !_memory[slot].Id.IsNone) Add(in _memory[slot], false, _memoryTick[slot]);
            }
            for (int i = 0; i < _structures.Length; i++)
            {
                ref readonly UnitView s = ref _structures[i];
                int slot = s.Id.Index;
                if (_shownAt[slot] == _update) continue; // our own are always in the snapshot
                if (_memory[slot].Id.Equals(s.Id)) Add(in _memory[slot], false, _memoryTick[slot]);
                else Add(in s, false, 0);
            }
            return true;
        }

        private void Remember(int slot, in UnitView v, long tick)
        {
            _memory[slot] = v;
            _memoryTick[slot] = tick;
        }

        private void Add(in UnitView v, bool visible, long seenAt)
        {
            ref KnownUnit k = ref _now[Count++];
            k.View = v;
            k.Visible = visible;
            k.SeenAtTick = seenAt;
        }

        /// <summary>
        /// The structures as the server spawns them: first into an empty unit pool, in map order, so they get the
        /// same ids. Spawned here the same way, in a world of the same capacity, which is all their ids depend on.
        /// </summary>
        private static UnitView[] Structures(GameContent content, WireContent wire)
        {
            var world = new World(MatchFactory.UnitCapacity, 1);
            StructureSetup.SpawnAll(world, content.Map, content.Structures);
            int count = 0;
            foreach (Unit _ in world.Units) count++;
            var structures = new UnitView[count];
            int i = 0;
            foreach (Unit u in world.Units)
            {
                if (u.Id.Index >= Snapshot.MaxUnits) throw new InvalidOperationException("a structure past the wire's unit limit");
                int health = Quantize.ToWhole(u.Stats.Get(StatId.MaxHealth));
                structures[i++] = new UnitView
                {
                    Id = u.Id, Archetype = wire.ArchetypeIndex(u.Archetype), Team = u.Team, Role = UnitRole.Structure,
                    Position = Quantize.Point(u.Position) /* as the wire would carry it */, Health = health, MaxHealth = health, CastSlot = -1,
                };
            }
            return structures;
        }
    }
}
