using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Bots;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Jungle;
using HollowCrown.Sim.Objectives;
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
        private readonly WireContent _wire;
        private readonly Sim.Items.RegaliaCatalogue _catalogue;
        private readonly UnitView[] _structures;
        // Per structure: its Bulwark's place in the news, ThroneStructure, or NoProtection.
        private readonly int[] _protection;
        private const int NoProtection = -1, ThroneStructure = -2;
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

        /// <param name="content">The match's content: its map gives the structures, camps and Crown, laid out as the server lays them out.</param>
        public ClientMatchView(GameContent content, WireContent wire, TeamId team)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            if (team != TeamId.Team1 && team != TeamId.Team2) throw new ArgumentOutOfRangeException(nameof(team));
            Team = team;
            _wire = wire;
            _catalogue = content.Regalia;
            World layout = Layout(content);
            _structures = Structures(layout, wire);
            News.Update(layout); // the layout: pits, camps, Bulwarks and the Crown where the map puts them
            _protection = Protection(layout, _structures, News);
        }

        /// <summary>
        /// The public news as the bots read it (docs/BLUEPRINT.md §6.1), from the map and the snapshots' news: the
        /// same as the server's <see cref="MatchNews"/> for this team. The enemy half of the jungle is never on the
        /// wire: those camps keep the layout's values, and a bot reads only its own side's.
        /// </summary>
        public MatchNews News { get; } = new MatchNews();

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
        /// True once structure <paramref name="index"/> (of <see cref="Structure"/>) is known to have fallen: seen as
        /// rubble, or for a Bulwark, announced in the news, which tells of a fall in the fog too.
        /// </summary>
        public bool HasFallen(int index)
        {
            ref readonly UnitView s = ref _structures[index];
            ref readonly UnitView seen = ref _memory[s.Id.Index];
            if (seen.Id.Equals(s.Id) && seen.IsDead) return true;
            int bulwark = _protection[index];
            return bulwark >= 0 && !News.Bulwark(bulwark).Standing;
        }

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

            Forget(snapshot);
            for (int i = 0; i < _claimantCount; i++)
            {
                int slot = _claimantSlots[i];
                if (_shownAt[slot] != _update && !_memory[slot].Id.IsNone) Add(in _memory[slot], false, _memoryTick[slot]);
            }
            TakeNews(snapshot);
            for (int i = 0; i < _structures.Length; i++)
            {
                ref readonly UnitView s = ref _structures[i];
                int slot = s.Id.Index;
                if (_shownAt[slot] == _update) continue; // our own are always in the snapshot
                if (_memory[slot].Id.Equals(s.Id)) Add(in _memory[slot], false, _memoryTick[slot]);
                else Add(in s, false, 0);
                // Out of sight, its protection is still known: it follows from which Bulwarks stand (the news).
                int p = _protection[i];
                if (p != NoProtection) _now[Count - 1].View.Invulnerable = p == ThroneStructure ? News.ThroneProtected(s.Team) : News.BulwarkProtected(p);
            }
            return true;
        }

        /// <summary>The same content as the server's (the handshake checks its fingerprint), so the news fits the layout.</summary>
        private void TakeNews(Snapshot snapshot)
        {
            MusterReader.Read(snapshot.Score, _wire, _catalogue, News.Muster);
            PublicNews n = snapshot.News;
            for (int i = 0; i < n.PitCount; i++)
            {
                ref readonly TimerView p = ref n.Pit(i);
                News.SetPit(i, p.Up, p.NextSpawnTick, p.Monster, p.Which, p.IsElder);
            }
            int own = 0;
            for (int i = 0; i < News.CampCount; i++)
            {
                if (News.Camp(i).Side != Team) continue;
                ref readonly TimerView c = ref n.Camp(own++);
                News.SetCamp(i, c.Up, c.NextSpawnTick);
            }
            for (int i = 0; i < n.BulwarkCount; i++) News.SetBulwark(i, n.Standing(i));
            News.EndBulwarks();
            News.SetTeam(TeamId.Team1, n.Alive(TeamId.Team1), n.Boons(TeamId.Team1));
            News.SetTeam(TeamId.Team2, n.Alive(TeamId.Team2), n.Boons(TeamId.Team2));
            for (int t = 1; t <= 2; t++) News.SetKnight((TeamId)t, n.KnightStands((TeamId)t), n.KnightBackAt((TeamId)t));
            CrownStatus status = snapshot.CrownStatus;
            // Not yet up, the Crown is at its dais (the snapshot sends no place for it then); worn, it moves with the
            // Crowned one, whom both teams see.
            News.SetCrown(status, status == CrownStatus.Absent ? _dais : snapshot.CrownPosition, n.CrownHolder, snapshot.CrownCarrier);
        }

        /// <summary>
        /// A likeness is forgotten when it was seen to come apart, and when it is long out of sight and one that looks the same
        /// has been seen since, as the bots on the server do it (<see cref="TeamPerception"/>).
        /// </summary>
        private void Forget(Snapshot snapshot)
        {
            foreach (bool fell in stackalloc[] { true, false }) // whoever fell is not one seen since
                for (int i = 0; i < _claimantCount; i++)
                {
                    int slot = _claimantSlots[i];
                    ref UnitView v = ref _memory[slot];
                    if (v.Id.IsNone || _shownAt[slot] == _update || !_wire.HasLikenesses(v.Archetype)) continue;
                    if (fell ? v.Team == Team || snapshot.Fell(v.Id, (uint)_memoryTick[slot]) : Tick - _memoryTick[slot] > TeamPerception.LikenessMemoryTicks && SeenSince(slot)) v.Id = UnitId.None;
                }
        }

        private bool SeenSince(int slot)
        {
            for (int i = 0; i < _claimantCount; i++)
            {
                int other = _claimantSlots[i];
                ref readonly UnitView v = ref _memory[other];
                if (other == slot || v.Id.IsNone || v.Team == Team || v.Archetype != _memory[slot].Archetype) continue;
                if (_memoryTick[other] > _memoryTick[slot] || (_memoryTick[other] == _memoryTick[slot] && other < slot)) return true;
            }
            return false;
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
        /// The map laid out as the server lays it out (<see cref="MatchFactory.Create"/>): structures first into an
        /// empty unit pool of the same capacity, in map order, so they get the same ids; then the camps and the Crown,
        /// in the same order. Nothing is spawned for the camps until they are due, so no id depends on the jungle.
        /// </summary>
        private World Layout(GameContent content)
        {
            var world = new World(MatchFactory.UnitCapacity, 1) { Passages = content.Map.Passages };
            StructureSetup.SpawnAll(world, content.Map, content.Structures);
            CampSystem.Setup(world, content.Map, content.Monsters);
            CrownSystem.Setup(world, content.Map, content.Crown);
            _dais = world.Crown == null ? Vec2.Zero : Quantize.Point(world.Crown.Dais);
            return world;
        }

        private Vec2 _dais;

        private static int[] Protection(World layout, UnitView[] structures, MatchNews news)
        {
            var protection = new int[structures.Length];
            for (int i = 0; i < structures.Length; i++)
            {
                protection[i] = NoProtection;
                if (!layout.Units.TryGet(structures[i].Id, out Unit? u)) continue;
                if (u!.Brain.Kind == BrainKind.Throne) protection[i] = ThroneStructure;
                for (int b = 0; b < news.BulwarkCount; b++) if (news.Bulwark(b).Id == u.Id) protection[i] = b;
            }
            return protection;
        }

        private static UnitView[] Structures(World world, WireContent wire)
        {
            int count = 0;
            foreach (Unit _ in world.Units) count++; // nothing else is spawned yet
            var structures = new UnitView[count];
            int i = 0;
            foreach (Unit u in world.Units)
            {
                if (u.Id.Index >= Snapshot.MaxUnits) throw new InvalidOperationException("a structure past the wire's unit limit");
                int health = Quantize.ToWhole(u.Stats.Get(StatId.MaxHealth));
                structures[i++] = new UnitView
                {
                    Id = u.Id, Archetype = wire.ArchetypeIndex(u.Archetype), Team = u.Team, Role = UnitRole.Structure,
                    Position = Quantize.Point(u.Position) /* as the wire would carry it */, Health = health, MaxHealth = health,
                    Lane = wire.LaneIndex(u.Brain.Lane), Invulnerable = u.IsInvulnerable,
                };
            }
            return structures;
        }
    }
}
