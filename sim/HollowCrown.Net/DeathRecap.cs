using System;
using HollowCrown.Sim;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>All that one ability of one kind of unit did, of one type of damage; or its attacks.</summary>
    public struct RecapLine
    {
        /// <summary>What did it (<see cref="WireContent.Archetype"/>); 0: gone by the time its shot arrived.</summary>
        public int Source;
        /// <summary>With what (<see cref="WireContent.Ability"/>); 0: attacks.</summary>
        public int Ability;
        public DamageType Type;
        /// <summary>What shields and health lost by it.</summary>
        public int Amount;
        public int Hits;
        /// <summary>The last of it was the killing blow.</summary>
        public bool Killed;
    }

    /// <summary>
    /// Server to client, reliable, to the player who fell and nobody else: what its Claimant was hurt by in its last
    /// <see cref="Seconds"/>, the latest first. Only of the life that ended, and only by those of the other side and the
    /// Hollows. It names who did it even if the player never saw them: by then they know.
    /// </summary>
    public sealed class DeathRecap
    {
        public const int Seconds = 15;
        /// <summary>What does not fit is the oldest of it, and is left out.</summary>
        public const int MaxLines = 32;
        /// <summary>More hits of a kind than this count as so many.</summary>
        public const int MaxHits = 255;

        private readonly RecapLine[] _lines = new RecapLine[MaxLines];

        /// <summary>The tick of the death.</summary>
        public uint Tick { get; private set; }
        /// <summary>Ticks from the first of the harm told here to the death.</summary>
        public int Lasted { get; private set; }
        /// <summary>The Claimant who has the kill, as the kill feed says (<see cref="WireContent.Archetype"/>); 0 for none.</summary>
        public int Killer { get; private set; }
        public int Count { get; private set; }

        public ref readonly RecapLine this[int line]
        {
            get
            {
                if ((uint)line >= (uint)Count) throw new ArgumentOutOfRangeException(nameof(line));
                return ref _lines[line];
            }
        }

        /// <summary>Takes from the log what led to <paramref name="fall"/>, which must be of this tick.</summary>
        public void Capture(World world, in Fall fall, WireContent content)
        {
            if (world == null) throw new ArgumentNullException(nameof(world));
            if (content == null) throw new ArgumentNullException(nameof(content));
            MatchScore score = world.Score;
            UnitId victim = score.UnitAt(fall.Victim);
            Tick = (uint)fall.Tick;
            Killer = fall.Killer != MatchScore.NoSeat && world.Units.TryGet(score.UnitAt(fall.Killer), out Unit? killer) ? content.ArchetypeIndex(killer.Archetype) : 0;
            Lasted = Count = 0;
            HurtLog hurts = world.Combat.Hurts;
            Span<float> amounts = stackalloc float[MaxLines];
            bool dead = false;
            for (int i = hurts.Count - 1; i >= 0; i--)
            {
                ref readonly LoggedHurt h = ref hurts[i];
                if (h.Tick <= fall.Tick - Seconds * SimInfo.TicksPerSecond) break;
                if (h.Target != victim) continue;
                if (h.Killed && dead) break; // that was the life before
                dead |= h.Killed;
                int line = Line(content.ArchetypeIndex(h.Source), content.AbilityIndex(h.Ability), h.Type);
                if (line < 0) continue;
                amounts[line] += h.Amount;
                ref RecapLine l = ref _lines[line];
                l.Hits = Math.Min(MaxHits, l.Hits + 1);
                l.Killed |= h.Killed;
                Lasted = (int)(fall.Tick - h.Tick);
            }
            for (int i = 0; i < Count; i++) _lines[i].Amount = Quantize.ToWhole(amounts[i]);
        }

        /// <summary>The line of these three, a new one if need be; −1 if there is no room for it.</summary>
        private int Line(int source, int ability, DamageType type)
        {
            for (int i = 0; i < Count; i++)
                if (_lines[i].Source == source && _lines[i].Ability == ability && _lines[i].Type == type) return i;
            if (Count == MaxLines) return -1;
            _lines[Count] = new RecapLine { Source = source, Ability = ability, Type = type };
            return Count++;
        }

        public bool Write(BitWriter w)
        {
            w.WriteBits((uint)MessageType.DeathRecap, 8);
            w.WriteVarUInt(Tick);
            w.WriteRanged(Lasted, 0, Seconds * SimInfo.TicksPerSecond);
            w.WriteVarUInt((uint)Killer);
            w.WriteRanged(Count, 0, MaxLines);
            for (int i = 0; i < Count; i++)
            {
                ref readonly RecapLine l = ref _lines[i];
                w.WriteVarUInt((uint)l.Source);
                w.WriteVarUInt((uint)l.Ability);
                w.WriteRanged((int)l.Type, 0, (int)DamageType.True);
                w.WriteVarUInt((uint)l.Amount);
                w.WriteRanged(l.Hits, 0, MaxHits);
                w.WriteBool(l.Killed);
            }
            return !w.Overflowed;
        }

        /// <summary>The recap in a message; null for anything malformed or that names what this content does not have.</summary>
        public static DeathRecap? TryRead(BitReader r, WireContent content)
        {
            if (r.ReadBits(8) != (uint)MessageType.DeathRecap) return null;
            var recap = new DeathRecap { Tick = r.ReadVarUInt(), Lasted = r.ReadRanged(0, Seconds * SimInfo.TicksPerSecond) };
            uint killer = r.ReadVarUInt();
            recap.Count = r.ReadRanged(0, MaxLines);
            bool known = killer < (uint)content.ArchetypeCount;
            for (int i = 0; i < recap.Count; i++)
            {
                uint source = r.ReadVarUInt(), ability = r.ReadVarUInt();
                var type = (DamageType)r.ReadRanged(0, (int)DamageType.True);
                uint amount = r.ReadVarUInt();
                known &= source < (uint)content.ArchetypeCount && ability < (uint)content.AbilityCount && amount <= Quantize.MaxWhole;
                recap._lines[i] = new RecapLine
                {
                    Source = (int)source, Ability = (int)ability, Type = type, Amount = (int)amount, Hits = r.ReadRanged(0, MaxHits), Killed = r.ReadBool(),
                };
            }
            recap.Killer = (int)killer;
            return known && Handshake.Ends(r) ? recap : null;
        }
    }
}
