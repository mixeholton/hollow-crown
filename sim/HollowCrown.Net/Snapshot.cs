using System;
using HollowCrown.Sim;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>What one team is shown of one unit: everything a client draws, nothing it may not know.</summary>
    public struct UnitView
    {
        public UnitId Id;
        public int Archetype;
        public TeamId Team;
        public UnitRole Role;
        public Vec2 Position;
        /// <summary>One of 256 directions (<see cref="Quantize.ToAngle"/>).</summary>
        public int Facing;
        public bool IsDead;
        public int Health, MaxHealth, Shield;
        /// <summary>Claimants only; 0 for everything else.</summary>
        public int Resource, MaxResource, Level;
        /// <summary>One bit per entry of <see cref="Snapshot.ShownStatuses"/>.</summary>
        public int Statuses;
        /// <summary>The ability slot being cast, or −1.</summary>
        public int CastSlot;
        /// <summary>In brush. An enemy in brush is sent only while this team can see it anyway, so the flag gives nothing away.</summary>
        public bool Hidden;
    }

    /// <summary>What only a Claimant's own team is shown: purse, experience, cooldowns, Regalia.</summary>
    public sealed class ClaimantPrivate
    {
        /// <summary>Where this Claimant is in the snapshot's unit list.</summary>
        public int View;
        public int Gold, Experience, SkillPoints;
        /// <summary>Ticks until respawn; 0 while alive.</summary>
        public int RespawnTicks;
        public readonly int[] Ranks = new int[AbilitySlots.Count];
        /// <summary>Ticks until each ability is ready; 0 when it is.</summary>
        public readonly int[] CooldownTicks = new int[AbilitySlots.Count];
        /// <summary>Each inventory slot's Regalia as catalogue index + 1; 0 for empty.</summary>
        public readonly int[] Regalia = new int[Inventory.Slots];
    }

    /// <summary>
    /// The world as one team may see it on one tick (docs/BLUEPRINT.md §3): its own units always, others only while
    /// <see cref="World.CanSee"/> says so; gold, cooldowns and Regalia for its own Claimants only. Encoded in full here;
    /// deltas against an acknowledged snapshot come later. One instance is reused: capturing, writing and reading
    /// never allocate.
    /// </summary>
    public sealed class Snapshot
    {
        public const int MaxUnits = CommandCodec.UnitIndexLimit;
        public const int MaxClaimants = 5;
        public const int MaxRank = 7;

        /// <summary>The statuses a client draws, in bit order. Damage over time and stat changes show in numbers instead.</summary>
        public static readonly StatusKind[] ShownStatuses =
        {
            StatusKind.Stun, StatusKind.Root, StatusKind.Slow, StatusKind.Silence, StatusKind.KnockUp, StatusKind.Nearsight,
        };

        private readonly UnitView[] _units = new UnitView[MaxUnits];
        private readonly ClaimantPrivate[] _private = new ClaimantPrivate[MaxClaimants];

        public Snapshot()
        {
            for (int i = 0; i < _private.Length; i++) _private[i] = new ClaimantPrivate();
        }

        public uint Tick { get; private set; }
        public TeamId Team { get; private set; }
        public MatchResult Result { get; private set; }
        public CrownStatus CrownStatus { get; private set; }
        /// <summary>False while the Crown is worn by someone this team cannot see.</summary>
        public bool CrownSeen { get; private set; }
        public Vec2 CrownPosition { get; private set; }
        /// <summary>The wearer, if this team can see them; otherwise none.</summary>
        public UnitId CrownCarrier { get; private set; }

        public int Count { get; private set; }
        public ref readonly UnitView this[int index]
        {
            get
            {
                if ((uint)index >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(index));
                return ref _units[index];
            }
        }

        public int PrivateCount { get; private set; }
        public ClaimantPrivate Private(int index)
        {
            if ((uint)index >= (uint)PrivateCount) throw new ArgumentOutOfRangeException(nameof(index));
            return _private[index];
        }

        /// <summary>Takes <paramref name="team"/>'s view of <paramref name="world"/> as it stands.</summary>
        public void Capture(World world, TeamId team, WireContent content)
        {
            if (team != TeamId.Team1 && team != TeamId.Team2) throw new ArgumentOutOfRangeException(nameof(team));
            long tick = world.Tick;
            Tick = (uint)tick;
            Team = team;
            Result = world.Result;
            Count = 0;
            PrivateCount = 0;
            foreach (Unit u in world.Units)
            {
                if (u.Team != team && !world.CanSee(team, u)) continue;
                ref UnitView v = ref _units[Count];
                v.Id = u.Id;
                v.Archetype = content.ArchetypeIndex(u.Archetype);
                v.Team = u.Team;
                v.Role = u.Role;
                v.Position = Quantize.Point(u.Position);
                v.Facing = Quantize.ToAngle(u.Facing);
                v.IsDead = u.IsDead;
                v.Health = u.IsDead ? 0 : Quantize.ToWhole(u.Health);
                v.MaxHealth = Quantize.ToWhole(u.Stats.Get(StatId.MaxHealth));
                v.Shield = Quantize.ToWhole(u.Shields.Total);
                bool claimant = u.Role == UnitRole.Claimant;
                v.Resource = claimant ? Quantize.ToWhole(u.Resource) : 0;
                v.MaxResource = claimant ? Quantize.ToWhole(u.Stats.Get(StatId.MaxResource)) : 0;
                v.Level = claimant ? u.Stats.Level : 0;
                v.Statuses = 0;
                for (int s = 0; s < ShownStatuses.Length; s++)
                    if (u.Statuses.Has(ShownStatuses[s], tick)) v.Statuses |= 1 << s;
                v.CastSlot = u.Casting.IsActive ? u.Casting.Slot : -1;
                v.Hidden = u.Hidden.IsActive;

                if (claimant && u.Team == team && PrivateCount < MaxClaimants)
                {
                    ClaimantPrivate p = _private[PrivateCount++];
                    p.View = Count;
                    p.Gold = Math.Max(0, u.Gold);
                    p.Experience = Quantize.ToWhole(u.Experience);
                    p.SkillPoints = Math.Max(0, u.SkillPoints);
                    p.RespawnTicks = u.IsDead ? (int)Math.Min(int.MaxValue, Math.Max(0, u.RespawnAtTick - tick)) : 0;
                    for (int a = 0; a < AbilitySlots.Count; a++)
                    {
                        AbilitySlot slot = u.Abilities[a];
                        p.Ranks[a] = Math.Min(MaxRank, slot.Rank);
                        p.CooldownTicks[a] = (int)Math.Min(int.MaxValue, Math.Max(0, slot.ReadyAtTick - tick));
                    }
                    for (int r = 0; r < Inventory.Slots; r++)
                    {
                        RegaliaDefinition? item = u.Regalia[r];
                        p.Regalia[r] = item == null ? 0 : item.Index + 1;
                    }
                }
                Count++;
            }

            CrownState? crown = world.Crown;
            CrownStatus = crown?.Status ?? CrownStatus.Absent;
            CrownSeen = true;
            CrownPosition = Vec2.Zero;
            CrownCarrier = UnitId.None;
            if (crown != null && crown.Status == CrownStatus.OnGround)
            {
                CrownPosition = Quantize.Point(crown.Position); // a crown on the ground is public: it lights the map
            }
            else if (crown != null && crown.Status == CrownStatus.Carried)
            {
                bool seen = world.Units.TryGet(crown.Carrier, out Unit? wearer) && world.CanSee(team, wearer);
                CrownSeen = seen;
                if (seen)
                {
                    CrownCarrier = crown.Carrier;
                    CrownPosition = Quantize.Point(crown.Position);
                }
            }
        }

        /// <summary>Encodes the whole snapshot; false if it did not fit the writer's buffer.</summary>
        public bool Write(BitWriter w)
        {
            w.WriteBits((uint)MessageType.Snapshot, 8);
            w.WriteVarUInt(Tick);
            w.WriteRanged((int)Team, 1, 2);
            w.WriteRanged((int)Result, 0, 3);
            w.WriteRanged((int)CrownStatus, 0, 2);
            w.WriteBool(CrownSeen);
            if (CrownStatus != CrownStatus.Absent && CrownSeen) WritePoint(w, CrownPosition);
            w.WriteBool(!CrownCarrier.IsNone);
            if (!CrownCarrier.IsNone) WriteId(w, CrownCarrier);

            w.WriteRanged(Count, 0, MaxUnits);
            for (int i = 0; i < Count; i++)
            {
                ref readonly UnitView v = ref _units[i];
                WriteId(w, v.Id);
                w.WriteVarUInt((uint)v.Archetype);
                w.WriteRanged((int)v.Team, 0, 2);
                w.WriteRanged((int)v.Role, 0, 2);
                WritePoint(w, v.Position);
                w.WriteBits((uint)v.Facing, Quantize.AngleBits);
                w.WriteBool(v.IsDead);
                if (!v.IsDead) w.WriteVarUInt((uint)v.Health);
                w.WriteVarUInt((uint)v.MaxHealth);
                w.WriteVarUInt((uint)v.Shield);
                if (v.Role == UnitRole.Claimant)
                {
                    w.WriteVarUInt((uint)v.Resource);
                    w.WriteVarUInt((uint)v.MaxResource);
                    w.WriteVarUInt((uint)v.Level);
                }
                w.WriteBits((uint)v.Statuses, ShownStatuses.Length);
                w.WriteRanged(v.CastSlot, -1, CommandCodec.MaxCastSlot);
                w.WriteBool(v.Hidden);
            }

            w.WriteRanged(PrivateCount, 0, MaxClaimants);
            for (int i = 0; i < PrivateCount; i++)
            {
                ClaimantPrivate p = _private[i];
                w.WriteRanged(p.View, 0, MaxUnits - 1);
                w.WriteVarUInt((uint)p.Gold);
                w.WriteVarUInt((uint)p.Experience);
                w.WriteVarUInt((uint)p.SkillPoints);
                w.WriteVarUInt((uint)p.RespawnTicks);
                for (int a = 0; a < AbilitySlots.Count; a++)
                {
                    w.WriteRanged(p.Ranks[a], 0, MaxRank);
                    w.WriteVarUInt((uint)p.CooldownTicks[a]);
                }
                for (int r = 0; r < Inventory.Slots; r++) w.WriteVarUInt((uint)p.Regalia[r]);
            }
            return !w.Overflowed;
        }

        /// <summary>
        /// Decodes a snapshot. False, with nothing kept, on anything malformed: an archetype or Regalia this content
        /// does not have, units out of slot order, a private block that points at no Claimant of the viewing team, a
        /// number too big for an int, or bytes left over. Never throws on bad input.
        /// </summary>
        public bool TryRead(BitReader r, WireContent content)
        {
            Count = 0;
            PrivateCount = 0;
            if (r.ReadBits(8) != (uint)MessageType.Snapshot) return false;
            uint tick = r.ReadVarUInt();
            var team = (TeamId)r.ReadRanged(1, 2);
            int result = r.ReadRanged(0, 3);
            var crownStatus = (CrownStatus)r.ReadRanged(0, 2);
            bool crownSeen = r.ReadBool();
            Vec2 crownPosition = crownStatus != CrownStatus.Absent && crownSeen ? ReadPoint(r) : Vec2.Zero;
            UnitId carrier = r.ReadBool() ? ReadId(r) : UnitId.None;
            int count = r.ReadRanged(0, MaxUnits);
            if (r.IsBad) return false;

            int lastIndex = -1;
            for (int i = 0; i < count; i++)
            {
                ref UnitView v = ref _units[i];
                v.Id = ReadId(r);
                if (v.Id.Index <= lastIndex) return false;
                lastIndex = v.Id.Index;
                if (!ReadInt(r, out v.Archetype) || v.Archetype >= content.ArchetypeCount) return false;
                v.Team = (TeamId)r.ReadRanged(0, 2);
                v.Role = (UnitRole)r.ReadRanged(0, 2);
                v.Position = ReadPoint(r);
                v.Facing = (int)r.ReadBits(Quantize.AngleBits);
                v.IsDead = r.ReadBool();
                v.Health = 0;
                if (!v.IsDead && !ReadInt(r, out v.Health)) return false;
                if (!ReadInt(r, out v.MaxHealth) || !ReadInt(r, out v.Shield)) return false;
                v.Resource = v.MaxResource = v.Level = 0;
                if (v.Role == UnitRole.Claimant &&
                    (!ReadInt(r, out v.Resource) || !ReadInt(r, out v.MaxResource) || !ReadInt(r, out v.Level))) return false;
                v.Statuses = (int)r.ReadBits(ShownStatuses.Length);
                v.CastSlot = r.ReadRanged(-1, CommandCodec.MaxCastSlot);
                v.Hidden = r.ReadBool();
            }

            int privateCount = r.ReadRanged(0, MaxClaimants);
            for (int i = 0; i < privateCount; i++)
            {
                ClaimantPrivate p = _private[i];
                p.View = r.ReadRanged(0, MaxUnits - 1);
                if (r.IsBad || p.View >= count || _units[p.View].Role != UnitRole.Claimant || _units[p.View].Team != team) return false;
                for (int j = 0; j < i; j++)
                    if (_private[j].View == p.View) return false;
                if (!ReadInt(r, out p.Gold) || !ReadInt(r, out p.Experience) || !ReadInt(r, out p.SkillPoints) ||
                    !ReadInt(r, out p.RespawnTicks)) return false;
                for (int a = 0; a < AbilitySlots.Count; a++)
                {
                    p.Ranks[a] = r.ReadRanged(0, MaxRank);
                    if (!ReadInt(r, out p.CooldownTicks[a])) return false;
                }
                for (int s = 0; s < Inventory.Slots; s++)
                    if (!ReadInt(r, out p.Regalia[s]) || p.Regalia[s] > content.RegaliaCount) return false;
            }
            // Only the last byte's zero padding may remain.
            if (r.IsBad || r.BitsLeft >= 8 || r.ReadBits(r.BitsLeft) != 0) return false;

            Tick = tick;
            Team = team;
            Result = (MatchResult)result;
            CrownStatus = crownStatus;
            CrownSeen = crownSeen;
            CrownPosition = crownPosition;
            CrownCarrier = carrier;
            Count = count;
            PrivateCount = privateCount;
            return true;
        }

        private static bool ReadInt(BitReader r, out int value)
        {
            uint raw = r.ReadVarUInt();
            value = raw > int.MaxValue ? 0 : (int)raw;
            return raw <= int.MaxValue && !r.IsBad;
        }

        private static void WritePoint(BitWriter w, Vec2 p)
        {
            w.WriteQuantized(p.X, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
            w.WriteQuantized(p.Y, Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);
        }

        private static Vec2 ReadPoint(BitReader r) => new Vec2(
            r.ReadQuantized(Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale),
            r.ReadQuantized(Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale));

        private static void WriteId(BitWriter w, UnitId id)
        {
            w.WriteRanged(id.Index, 0, MaxUnits - 1);
            w.WriteVarUInt((uint)id.Generation);
        }

        private static UnitId ReadId(BitReader r)
        {
            int index = r.ReadRanged(0, MaxUnits - 1);
            uint generation = r.ReadVarUInt();
            return new UnitId(index, generation > int.MaxValue ? 0 : (int)generation);
        }
    }
}
