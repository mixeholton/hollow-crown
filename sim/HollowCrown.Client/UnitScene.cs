using System;
using System.Collections.Generic;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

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

        public UnitLook(UnitKind kind, float radius, string id, float sight = 0f)
        {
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

        private readonly UnitLook[] _looks;

        public UnitLooks(GameContent content, WireContent wire)
        {
            if (content == null) throw new ArgumentNullException(nameof(content));
            if (wire == null) throw new ArgumentNullException(nameof(wire));
            var claimants = new Dictionary<string, float>(StringComparer.Ordinal);
            var sights = new Dictionary<string, float>(StringComparer.Ordinal);
            for (int i = 0; i < content.Claimants.Count; i++)
            {
                claimants[content.Claimants[i].Id] = content.Claimants[i].Radius;
                sights[content.Claimants[i].Id] = content.Claimants[i].Sight;
            }
            var levies = new HashSet<string>(content.Levies.Ids, StringComparer.Ordinal);
            var monsters = new HashSet<string>(content.Monsters.MonsterIds, StringComparer.Ordinal);

            _looks = new UnitLook[wire.ArchetypeCount];
            _looks[0] = new UnitLook(UnitKind.Unknown, UnknownRadius, "");
            for (int i = 1; i < _looks.Length; i++)
            {
                string id = wire.Archetype(i);
                if (claimants.TryGetValue(id, out float radius)) _looks[i] = new UnitLook(UnitKind.Claimant, radius, id, sights[id]);
                else if (levies.Contains(id)) _looks[i] = new UnitLook(UnitKind.Levy, content.Levies.Get(id).Radius, id, content.Levies.Get(id).Sight);
                else if (content.Structures.TryGet(id, out var structure)) _looks[i] = new UnitLook(UnitKind.Structure, structure!.Radius, id, structure.Sight);
                else if (monsters.Contains(id)) _looks[i] = new UnitLook(UnitKind.Monster, content.Monsters.Monster(id).Radius, id);
                else _looks[i] = new UnitLook(UnitKind.Unknown, UnknownRadius, id);
            }
        }

        public int Count => _looks.Length;

        /// <summary>The look of a wire archetype number; unknown for one out of range.</summary>
        public ref readonly UnitLook this[int archetype] => ref _looks[(uint)archetype < (uint)_looks.Length ? archetype : 0];
    }

    /// <summary>One unit as the view draws it this frame.</summary>
    public struct SceneUnit
    {
        public UnitId Id;
        public int Archetype;
        public UnitKind Kind;
        public TeamId Team;
        /// <summary>Metres, from <see cref="UnitLooks"/>.</summary>
        public float Radius;
        public Vec2 Position;
        /// <summary>Radians in [0, 2π), counter-clockwise from +X.</summary>
        public float Facing;
        /// <summary>Health over max health, 0 to 1 (0 when it has none).</summary>
        public float Health;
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

        /// <summary>How far outside a body the cursor still points at it (metres): bodies are small at default zoom.</summary>
        public const float PickMargin = 0.3f;

        /// <summary>Where <paramref name="id"/> is in this frame's list, or −1.</summary>
        public int Find(UnitId id)
        {
            for (int i = 0; i < Count; i++)
                if (_units[i].Id == id) return i;
            return -1;
        }

        /// <summary>
        /// The unit a point on the ground points at: of the living units drawn (not the fallen, not rubble), the one
        /// whose body edge is nearest, if within <see cref="PickMargin"/>; a point inside a body is inside its edge, so
        /// a small unit in front of a large one wins where they overlap. −1 for none.
        /// </summary>
        public int Pick(Vec2 point)
        {
            int best = -1;
            float bestEdge = 0f;
            for (int i = 0; i < Count; i++)
            {
                ref readonly SceneUnit u = ref _units[i];
                if (u.Dead) continue;
                float edge = Vec2.Distance(u.Position, point) - u.Radius;
                if (edge <= PickMargin && (best < 0 || edge < bestEdge))
                {
                    best = i;
                    bestEdge = edge;
                }
            }
            return best;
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
                u.Id = i.Id;
                u.Archetype = v.Archetype;
                u.Kind = look.Kind;
                u.Team = v.Team;
                u.Radius = look.Radius;
                u.Position = i.Position;
                u.Facing = i.Facing;
                u.Health = v.MaxHealth > 0 ? (float)v.Health / v.MaxHealth : 0f;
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
                if (_shown[slot] == i.Id) continue;
                if (!_shown[slot].IsNone) _gone[GoneCount++] = _shown[slot];
                _shown[slot] = i.Id;
                _appeared[AppearedCount++] = i.Id;
            }
            for (int slot = 0; slot < _shown.Length; slot++)
            {
                if (_drawn[slot]) _drawn[slot] = false;
                else if (!_shown[slot].IsNone)
                {
                    _gone[GoneCount++] = _shown[slot];
                    _shown[slot] = UnitId.None;
                }
            }
        }
    }
}
