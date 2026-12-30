using System;
using System.Collections.Generic;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Levies;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Summons;
using HollowCrown.Sim.Units;
using HollowCrown.Sim.Structures;

namespace HollowCrown.Client
{
    /// <summary>What a unit is drawn as: its catalogue. Unknown only for the wire's archetype 0.</summary>
    public enum UnitKind : byte
    {
        Unknown,
        Claimant,
        Levy,
        Structure,
        Monster,
        /// <summary>A candle or a trap somebody has set down.</summary>
        Device,
    }

    /// <summary>How one archetype is drawn, from its content: the kind and the radius the sim gives it.</summary>
    public readonly struct UnitLook
    {
        public readonly UnitKind Kind;
        /// <summary>Metres, as in the catalogue (the sim's collision radius).</summary>
        public readonly float Radius;
        /// <summary>The content id ("" for unknown).</summary>
        public readonly string Id;

        /// <summary>How far it sees for its team, in metres, in good light; 0 for one that shows it nothing.</summary>
        public readonly float Sight;

        /// <summary>How high it is drawn, in metres.</summary>
        public readonly float Height;
        /// <summary>How big: 1 as it was made. Only a Claimant's is ever another.</summary>
        public readonly float Size;

        /// <summary>A Levy's or a monster's armor, and what a Claimant's basic attack does more to it; 0 for any other.</summary>
        public readonly float Armor, AttackBonus;

        public UnitLook(UnitKind kind, float radius, string id, float sight = 0f, float armor = 0f, float attackBonus = 0f, float size = 1f)
        {
            Armor = armor;
            AttackBonus = attackBonus;
            Height = UnitLooks.HeightOf(id) * size;
            Size = size;
            Kind = kind;
            Radius = radius;
            Id = id;
            Sight = sight;
        }
    }

    /// <summary>
    /// The look of every archetype the wire numbers (<see cref="WireContent.Archetype"/>), read once from the
    /// catalogues: a view picks a model by kind and id, and sizes it by radius, with no lookups per frame.
    /// </summary>
    public sealed class UnitLooks
    {
        /// <summary>The radius of a unit whose archetype the content does not have.</summary>
        public const float UnknownRadius = 0.5f;

        public const float ClaimantHeight = 2f, BulwarkHeight = 4f, ThroneHeight = 6f;

        /// <summary>How high the body of each kind of unit is as it was made, in metres: what is painted and what the pointer can be on.</summary>
        public static float HeightOf(string id) => id switch
        {
            "levy.footman" => 0.95f, "levy.bowman" => 0.95f, "levy.mangonel" => 1.1f,
            "monster.wolf" => 0.95f, "monster.wolf_alpha" => 1.3f, "monster.stone_golem" => 2f, "monster.raven" => 1.35f, "monster.bog_boar" => 1.35f, "monster.hollow_hart" => 1.9f, KnightSystem.Id => 2.7f, "monster.gaoler_of_rams" => 3.3f, "monster.gaoler_of_lashes" => 3.3f, "monster.gaoler_of_keys" => 3.3f,
            "monster.ember_hound" => 2.2f, "monster.barrow_hound" => 2.2f, "monster.thorn_hound" => 2.2f, "monster.gale_hound" => 2.2f, "monster.moor_hound" => 2.2f,
            "device.watch_candle" => 0.8f, "device.rusty_shackle" => 0.3f, SummonKinds.Rat => 0.45f, SummonKinds.Glass => 1.5f, SummonKinds.Rod => 2.4f, SummonKinds.Grave => 0.6f, SummonKinds.Hawk => 2.6f, SummonKinds.Loaf => 0.35f, SummonKinds.Doll => 0.8f, SummonKinds.Snare => 0.35f, SummonKinds.Magpie => 1.3f,
            "throne" => ThroneHeight,
            _ => id.StartsWith("claimant.", StringComparison.Ordinal) || id.StartsWith(Bodies.IdPrefix, StringComparison.Ordinal) ? ClaimantHeight : id.StartsWith("bulwark.", StringComparison.Ordinal) ? BulwarkHeight : 1.4f,
        };

        private readonly UnitLook[] _looks;

        public UnitLooks(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            var claimants = new Dictionary<string, ClaimantDefinition>(StringComparer.Ordinal);
            for (int i = 0; i < content.Claimants.Count; i++) claimants[content.Claimants[i].Id] = content.Claimants[i];
            Wire = wire;
            var levies = new HashSet<string>(content.Levies.Ids, StringComparer.Ordinal);
            var monsters = new HashSet<string>(content.Monsters.MonsterIds, StringComparer.Ordinal);

            _looks = new UnitLook[wire.ArchetypeCount];
            _looks[0] = new UnitLook(UnitKind.Unknown, UnknownRadius, "");
            for (int i = 1; i < _looks.Length; i++)
            {
                string id = wire.Archetype(i);
                ClaimantDefinition? of = claimants.TryGetValue(wire.Archetype(wire.FirstBody(i)), out ClaimantDefinition? whole) ? whole : null;
                if (wire.Body(i) > 0)
                {
                    BodyDefinition body = of!.Bodies!.Others[wire.Body(i) - 1];
                    _looks[i] = new UnitLook(UnitKind.Claimant, body.Radius, of.Bodies.Likeness != null ? of.Id : id, of.Sight, size: body.Size); // a likeness is drawn as she is
                }
                else if (claimants.TryGetValue(id, out ClaimantDefinition? claimant)) _looks[i] = new UnitLook(UnitKind.Claimant, claimant!.Radius, id, claimant.Sight, size: claimant.Size);
                else if (levies.Contains(id)) _looks[i] = LevyLook(content.Levies.Get(id));
                else if (id == KnightSystem.Id) _looks[i] = new UnitLook(UnitKind.Monster, content.Structures.Get(id).Radius, id, content.Structures.Get(id).Sight, content.Structures.Get(id).Armor);
                else if (content.Structures.TryGet(id, out var structure)) _looks[i] = new UnitLook(UnitKind.Structure, structure!.Radius, id, structure.Sight);
                else if (monsters.Contains(id)) _looks[i] = new UnitLook(UnitKind.Monster, content.Monsters.Monster(id).Radius, id, armor: content.Monsters.Monster(id).Armor);
                else if (content.Devices.Find(id) is DeviceDefinition device) _looks[i] = new UnitLook(UnitKind.Device, device.Radius, id, device.Sight);
                else if (SummonKinds.Of(id) is SummonKind summon && summon != SummonKind.None)
                    _looks[i] = new UnitLook(SummonKinds.IsDevice(summon) ? UnitKind.Device : UnitKind.Levy, SummonKinds.Radius(summon), id);
                else _looks[i] = new UnitLook(UnitKind.Unknown, UnknownRadius, id);
            }
        }

        private static UnitLook LevyLook(LevyDefinition d) => new UnitLook(UnitKind.Levy, d.Radius, d.Id, d.Sight, d.Armor, d.ClaimantAttackBonus);

        public int Count => _looks.Length;
        public WireContent Wire { get; }

        /// <summary>The look of a wire archetype number; unknown for one out of range.</summary>
        public ref readonly UnitLook this[int archetype] => ref _looks[(uint)archetype < (uint)_looks.Length ? archetype : 0];
    }

    /// <summary>One unit as the view draws it this frame.</summary>
    public struct SceneUnit
    {
        public UnitId Id;
        /// <summary>Which body of its Claimant it is: 0 the first, as for all that have only one.</summary>
        public int Body;
        /// <summary>The first body of the one this is a body of, itself for all others; none while the first is not in sight.</summary>
        public UnitId Whole;
        /// <summary>It is this Claimant, or another body of it.</summary>
        public readonly bool IsOf(UnitId claimant) => Id == claimant || (Body > 0 && !Whole.IsNone && Whole == claimant);
        public int Archetype;
        public UnitKind Kind;
        public TeamId Team;
        /// <summary>Metres, from <see cref="UnitLooks"/>.</summary>
        public float Radius, Height;
        /// <summary>By how much it is bigger than its look for now, 0 for nearly all: the Duke, with all three in one coat.</summary>
        public float Swollen;
        public Vec2 Position;
        /// <summary>Radians in [0, 2π), counter-clockwise from +X.</summary>
        public float Facing;
        /// <summary>Health over max health, 0 to 1 (0 when it has none).</summary>
        public float Health;
        /// <summary>Health and shield together, as the wire carries them: rounded up.</summary>
        public int Life;
        /// <summary>Shield over max health: more than 1 when it is the larger.</summary>
        public float Shield;
        /// <summary>Resource over max resource, and the level; 0 for every unit but a Claimant.</summary>
        public float Resource;
        public int Level;
        /// <summary>A Claimant waiting to respawn or a fallen structure (ruins); expendables leave when they die.</summary>
        public bool Dead;
        /// <summary>Hidden inside an allied Levy (Kesh): only ever an own unit, drawn see-through at its host.</summary>
        public bool Hidden;
        public bool Invulnerable;
        /// <summary>Stunned or in the air: it can do nothing.</summary>
        public bool Stunned;
        /// <summary>What it last began, for its animation: kept a while after the blow, so an old one may be over.</summary>
        public ActKind Act;
        /// <summary>The ability slot of a cast.</summary>
        public int ActSlot;
        /// <summary>Seconds since it began, at the moment drawn.</summary>
        public float ActAge;
        /// <summary>Seconds from its beginning to its blow; 0 for one that comes at once, and for a channel.</summary>
        public float ActWindup;
        /// <summary>Jumped (recall, respawn) between the two snapshots rather than walked.</summary>
        public bool Snapped;
    }

    /// <summary>
    /// The units to draw this frame (docs/BLUEPRINT.md §2 View), read from the interpolator: place and facing from
    /// it, the rest from its older snapshot, the look from content. It also says what changed since the last update,
    /// so a view can pool: <see cref="Gone"/> units to put away, then <see cref="Appeared"/> ones to take out. A slot
    /// reused by a new unit is the old one gone and the new one come in the same update. No allocation after
    /// construction.
    /// </summary>
    public sealed class UnitScene
    {
        private static readonly int StunnedBits = Snapshot.StatusBit(StatusKind.Stun) | Snapshot.StatusBit(StatusKind.KnockUp);

        private readonly UnitLooks _looks;
        private readonly SceneUnit[] _units = new SceneUnit[Snapshot.MaxUnits];
        /// <summary>By unit index: the unit shown there after the last update, or none.</summary>
        private readonly UnitId[] _shown = new UnitId[Snapshot.MaxUnits];
        /// <summary>By unit index: drawn in this update; cleared at its end.</summary>
        private readonly bool[] _drawn = new bool[Snapshot.MaxUnits];
        private readonly UnitId[] _appeared = new UnitId[Snapshot.MaxUnits];
        private readonly UnitId[] _gone = new UnitId[2 * Snapshot.MaxUnits];
        private readonly bool[] _fell = new bool[2 * Snapshot.MaxUnits];
        private bool _anew;
        private uint _drawnFrom; // the tick of the snapshot the last update drew

        public UnitScene(UnitLooks looks)
        {
            _looks = looks ?? throw new ArgumentNullException(nameof(looks));
        }

        public UnitLooks Looks => _looks;
        public int Count { get; private set; }
        public int AppearedCount { get; private set; }
        public int GoneCount { get; private set; }

        public ref readonly SceneUnit this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _units[index];
            }
        }

        /// <summary>Where <paramref name="id"/> is in this frame's list, or −1.</summary>
        public int Find(UnitId id)
        {
            for (int i = 0; i < Count; i++)
                if (_units[i].Id == id) return i;
            return -1;
        }

        /// <summary>A unit drawn now and not at the last update.</summary>
        public UnitId Appeared(int index)
        {
            if ((uint)index >= (uint)AppearedCount) throw new ArgumentOutOfRangeException(nameof(index));
            return _appeared[index];
        }

        /// <summary>A unit drawn at the last update and not now.</summary>
        public UnitId Gone(int index)
        {
            if ((uint)index >= (uint)GoneCount) throw new ArgumentOutOfRangeException(nameof(index));
            return _gone[index];
        }

        /// <summary>Whether that one was killed; if not it is only out of sight (or its fall was never heard of).</summary>
        public bool GoneFell(int index)
        {
            if ((uint)index >= (uint)GoneCount) throw new ArgumentOutOfRangeException(nameof(index));
            return _fell[index];
        }

        /// <summary>
        /// Whoever draws it starts with nothing: the next update tells everyone drawn as come. Nobody is told as gone for it,
        /// since nobody left.
        /// </summary>
        public void TellAgain() => _anew = true;

        /// <param name="interpolator">Every unit's place and facing this frame.</param>
        /// <param name="own">The player's own Claimant's instead, once it has one.</param>
        public void Update(SnapshotInterpolator interpolator, OwnMotion? own = null)
        {
            if (interpolator == null) throw new ArgumentNullException(nameof(interpolator));
            Count = 0;
            AppearedCount = 0;
            GoneCount = 0;
            Snapshot? from = interpolator.From;
            for (int k = 0; k < interpolator.Count; k++)
            {
                ref readonly InterpolatedUnit i = ref interpolator[k];
                ref readonly UnitView v = ref from![i.Index];
                ref readonly UnitLook look = ref _looks[v.Archetype];
                ref SceneUnit u = ref _units[Count++];
                u.Id = u.Whole = i.Id;
                u.Archetype = v.Archetype;
                u.Body = _looks.Wire.Body(v.Archetype);
                u.Kind = look.Kind;
                u.Team = v.Team;
                u.Radius = look.Radius;
                u.Height = look.Height;
                u.Swollen = 0f;
                u.Position = i.Position;
                u.Facing = i.Facing;
                u.Health = v.MaxHealth > 0 ? (float)v.Health / v.MaxHealth : 0f;
                u.Life = v.Health + v.Shield;
                u.Shield = v.MaxHealth > 0 ? (float)v.Shield / v.MaxHealth : 0f;
                u.Resource = v.MaxResource > 0 ? (float)v.Resource / v.MaxResource : 0f;
                u.Level = v.Level;
                u.Dead = v.IsDead;
                u.Hidden = v.Hidden;
                u.Invulnerable = v.Invulnerable;
                u.Stunned = (v.Statuses & StunnedBits) != 0;
                u.Act = v.Act;
                u.ActSlot = v.ActSlot;
                // The snapshot drawn from may be newer than the moment drawn, before the second one has come.
                u.ActAge = v.Act == ActKind.None ? 0f : (float)Math.Max(0, (interpolator.RenderTick - v.ActTick) * SimInfo.SecondsPerTick);
                u.ActWindup = (float)(v.ActWindup * SimInfo.SecondsPerTick);
                u.Snapped = i.Snapped;
                if (own != null && own.Id == i.Id)
                {
                    u.Position = own.Position;
                    u.Facing = own.Facing;
                    u.Snapped = own.Snapped;
                }

                int slot = i.Id.Index;
                _drawn[slot] = true;
                bool stays = _shown[slot] == i.Id;
                if (stays && !_anew) continue;
                if (!stays && !_shown[slot].IsNone) _gone[GoneCount++] = _shown[slot];
                _shown[slot] = i.Id;
                _appeared[AppearedCount++] = i.Id;
            }
            Join();
            if (from != null) Swell(from, interpolator.RenderTick);
            _anew = false;
            for (int slot = 0; slot < _shown.Length; slot++)
            {
                if (_drawn[slot]) _drawn[slot] = false;
                else if (!_shown[slot].IsNone)
                {
                    _gone[GoneCount++] = _shown[slot];
                    _shown[slot] = UnitId.None;
                }
            }
            for (int i = 0; i < GoneCount; i++) _fell[i] = from != null && from.Fell(_gone[i], _drawnFrom);
            _drawnFrom = from?.Tick ?? 0;
        }

        /// <summary>Three goblins on each other's shoulders are taller than any of them, and it takes a moment to climb up and down.</summary>
        public const float InOneCoat = 0.6f, ClimbTicks = 8f;

        private void Swell(Snapshot from, double tick)
        {
            for (int i = 0; i < from.MarkCount; i++)
            {
                ref readonly MarkView mark = ref from.Mark(i);
                int at = mark.Kind == MarkKind.Coat ? Find(mark.Unit) : -1;
                if (at < 0) continue;
                double left = mark.Until - tick, up = Math.Min(Math.Min(mark.Of - left, left) / ClimbTicks, 1);
                float share = (float)Math.Max(0, up);
                ref SceneUnit u = ref _units[at];
                u.Swollen = InOneCoat * share * share * (3f - 2f * share);
                u.Height *= 1f + u.Swollen;
            }
        }

        /// <summary>Whose the other bodies are: the wire does not say, but the first was set up just before them.</summary>
        private void Join()
        {
            for (int i = 0; i < Count; i++)
            {
                ref SceneUnit u = ref _units[i];
                if (u.Body == 0) continue;
                int first = _looks.Wire.FirstBody(u.Archetype), best = -1;
                for (int k = 0; k < Count; k++)
                    if (_units[k].Archetype == first && _units[k].Team == u.Team && _units[k].Id.Index < u.Id.Index && (best < 0 || _units[k].Id.Index > _units[best].Id.Index)) best = k;
                u.Whole = best < 0 ? UnitId.None : _units[best].Id;
            }
        }
    }
}
