using System;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>
    /// Delta encoding (docs/BLUEPRINT.md §3): a snapshot written as its differences from an older one the client has
    /// acknowledged. Unchanged units, shots and areas cost nothing; ones that left are listed; changed units send only
    /// the fields that changed, positions and health as small signed steps; cooldowns, respawn timers and area timers
    /// are taken to have counted down. Decoding gives back exactly the snapshot that was encoded.
    /// </summary>
    public sealed partial class Snapshot
    {
        private const int GapBits = 4, StepBits = 5, AmountBits = 6;

        private static readonly int CoordinateSteps =
            Quantize.Steps(Quantize.CoordinateMin, Quantize.CoordinateMax, Quantize.CoordinateScale);

        // Unit fields, one bit each in a changed unit's mask.
        private const int FPosition = 0, FFacing = 1, FLife = 2, FMaxHealth = 3, FShield = 4, FResource = 5,
            FMaxResource = 6, FLevel = 7, FStatuses = 8, FAct = 9, FHidden = 10, FInvulnerable = 11, UnitFields = 12;

        // Private fields.
        private const int PGold = 0, PExperience = 1, PSkillPoints = 2, PRespawn = 3, PRanks = 4, PCooldowns = 5,
            PRegalia = 6, POrder = 7, PHit = 8, PMotion = 9, PAim = 10, PStats = 11, PDraught = 12, PRally = 13, PrivateFields = 14;

        /// <summary>Slot indexes listed as gone, while decoding (no allocation).</summary>
        private readonly int[] _gone = new int[MaxUnits];

        /// <summary>
        /// Encodes this snapshot as changes from <paramref name="baseline"/>, an older valid snapshot of the same team.
        /// False if it did not fit the writer's buffer.
        /// </summary>
        public bool WriteDelta(BitWriter w, Snapshot baseline)
        {
            if (baseline == null) throw new ArgumentNullException(nameof(baseline));
            if (ReferenceEquals(baseline, this)) throw new ArgumentException("a snapshot cannot be its own baseline", nameof(baseline));
            if (!IsValid || !baseline.IsValid) throw new InvalidOperationException("both snapshots must be whole");
            if (baseline.Team != Team) throw new ArgumentException("the baseline is another team's", nameof(baseline));
            if (baseline.Tick >= Tick) throw new ArgumentException("the baseline must be older", nameof(baseline));
            uint gap = Tick - baseline.Tick;

            w.WriteBits((uint)MessageType.Delta, 8);
            w.WriteVarUInt(Tick);
            w.WriteVarUInt(gap);
            WriteState(w);
            bool news = !_news.ContentEquals(baseline._news); // the news changes seldom: one bit when it did not
            w.WriteBool(news);
            if (news) _news.Write(w);
            bool score = !_score.ContentEquals(baseline._score); // changes when a Claimant dies or returns
            w.WriteBool(score);
            if (score) _score.Write(w);
            bool pings = !SamePings(baseline);
            w.WriteBool(pings);
            if (pings) WritePings(w);
            bool journeys = !SameJourneys(baseline);
            w.WriteBool(journeys);
            if (journeys) WriteJourneys(w);
            WriteFallenChanges(w, baseline);
            bool lanterns = !SameLanterns(baseline); // nor do the lanterns: two or three at most, sent whole
            w.WriteBool(lanterns);
            if (lanterns) WriteLanterns(w);
            bool walls = !SameWalls(baseline); // told by when they fall, so a standing one costs nothing
            w.WriteBool(walls);
            if (walls) WriteWalls(w);
            bool marks = !SameMarks(baseline);
            w.WriteBool(marks);
            if (marks) WriteMarks(w);
            // The baseline's strikes that are still told, then the new ones: so each is sent until it is acknowledged, not
            // for as long as it is told. All of them if that is not what there is (more than fit).
            int kept = KeptStrikes(baseline);
            w.WriteBool(kept != StrikeCount);
            if (kept != StrikeCount)
            {
                w.WriteBool(kept < 0);
                WriteStrikes(w, Math.Max(0, kept));
            }
            kept = KeptCasts(baseline); // the same of the casts; one called off, or come into sight, sends them all
            w.WriteBool(kept != CastCount);
            if (kept != CastCount)
            {
                w.WriteBool(kept < 0);
                WriteCasts(w, Math.Max(0, kept));
            }
            WriteUnitChanges(w, baseline);
            WriteShotChanges(w, baseline);
            WriteAreaChanges(w, baseline, gap);
            WritePrivateChanges(w, baseline, gap);
            return !w.Overflowed;
        }

        /// <summary>
        /// Decodes a delta against <paramref name="baseline"/>, which must be the snapshot it was written against (same
        /// team, the tick the message names). False, with nothing kept, on anything malformed or a wrong baseline:
        /// changes to units the baseline does not have, a unit both gone and changed, steps off the map, negative
        /// amounts. Never throws on bad input.
        /// </summary>
        public bool TryReadDelta(BitReader r, Snapshot baseline, WireContent content)
        {
            if (baseline == null) throw new ArgumentNullException(nameof(baseline));
            if (ReferenceEquals(baseline, this)) throw new ArgumentException("a snapshot cannot be its own baseline", nameof(baseline));
            Invalidate();
            if (r.ReadBits(8) != (uint)MessageType.Delta) return false;
            uint tick = r.ReadVarUInt();
            uint gap = r.ReadVarUInt();
            if (r.IsBad || gap == 0 || gap > tick || !baseline.IsValid || baseline.Tick != tick - gap) return false;
            if (!ReadState(r, tick) || _readTeam != baseline.Team) return false;
            if (r.ReadBool()) _readNews.Read(r);
            else _readNews.CopyFrom(baseline._news);
            if (!r.ReadBool()) _readScore.CopyFrom(baseline._score);
            else if (!_readScore.Read(r, content)) return false;
            if (!r.ReadBool()) KeepPings(baseline);
            else if (!ReadPings(r, tick)) return false;
            if (!r.ReadBool()) KeepJourneys(baseline);
            else if (!ReadJourneys(r, tick)) return false;
            if (!ReadFallenChanges(r, baseline, tick)) return false;
            if (r.ReadBool())
            {
                if (!ReadLanterns(r)) return false;
            }
            else
            {
                _readLanternCount = baseline.LanternCount;
                Array.Copy(baseline._lanterns, _lanterns, _readLanternCount);
            }
            if (r.ReadBool())
            {
                if (!ReadWalls(r, tick)) return false;
            }
            else
            {
                _readWallCount = baseline.WallCount;
                Array.Copy(baseline._walls, _walls, _readWallCount);
            }
            if (r.ReadBool())
            {
                if (!ReadMarks(r, tick)) return false;
            }
            else
            {
                _readMarkCount = baseline.MarkCount;
                Array.Copy(baseline._marks, _marks, _readMarkCount);
            }
            _readStrikeCount = 0;
            bool strikes = r.ReadBool();
            if (!strikes || !r.ReadBool())
                for (int i = 0; i < baseline.StrikeCount; i++)
                    if (tick - baseline._strikes[i].Tick < StrikeTicks) _strikes[_readStrikeCount++] = baseline._strikes[i];
            if (strikes && !ReadStrikes(r, tick)) return false;
            _readCastCount = 0;
            bool casts = r.ReadBool();
            if (!casts || !r.ReadBool())
                for (int i = 0; i < baseline.CastCount; i++)
                    if (StillTold(in baseline._casts[i], tick)) _casts[_readCastCount++] = baseline._casts[i];
            if (casts && !ReadCasts(r, content, tick)) return false;

            if (!ReadUnitChanges(r, baseline, content, out int count)) return false;
            if (!ReadShotChanges(r, baseline, content, out int projectileCount)) return false;
            if (!ReadAreaChanges(r, baseline, content, gap, out int areaCount)) return false;
            if (!ReadPrivateChanges(r, baseline, content, gap, count, out int privateCount)) return false;
            return Finish(r, count, projectileCount, areaCount, privateCount);
        }

        private bool SameLanterns(Snapshot other)
        {
            if (LanternCount != other.LanternCount) return false;
            for (int i = 0; i < LanternCount; i++)
                if (_lanterns[i].Center != other._lanterns[i].Center || _lanterns[i].RadiusCm != other._lanterns[i].RadiusCm) return false;
            return true;
        }

        private bool SameWalls(Snapshot other)
        {
            if (WallCount != other.WallCount) return false;
            for (int i = 0; i < WallCount; i++)
                if (!WallEquals(in _walls[i], in other._walls[i])) return false;
            return true;
        }

        /// <summary>
        /// How many of these strikes, the first ones, are exactly those of <paramref name="baseline"/> not too old to be
        /// told now; −1 if they are not.
        /// </summary>
        private int KeptStrikes(Snapshot baseline)
        {
            int kept = 0;
            for (int i = 0; i < baseline.StrikeCount; i++)
            {
                if (Tick - baseline._strikes[i].Tick >= StrikeTicks) continue;
                if (kept >= StrikeCount || !StrikeEquals(in _strikes[kept], in baseline._strikes[i])) return -1;
                kept++;
            }
            return kept;
        }

        private static bool StillTold(in CastView v, uint tick) => tick - v.Tick < (uint)(v.Windup + CastTicks);

        /// <summary>As <see cref="KeptStrikes"/>, of the casts.</summary>
        private int KeptCasts(Snapshot baseline)
        {
            int kept = 0;
            for (int i = 0; i < baseline.CastCount; i++)
            {
                if (!StillTold(in baseline._casts[i], Tick)) continue;
                if (kept >= CastCount || !CastEquals(in _casts[kept], in baseline._casts[i])) return -1;
                kept++;
            }
            return kept;
        }

        // ---------------- Units ----------------

        /// <summary>The baseline position (in the baseline's list) of the unit at slot <paramref name="index"/>, or −1.</summary>
        private static int Find(Snapshot s, int index, ref int cursor)
        {
            while (cursor < s.Count && s._units[cursor].Id.Index < index) cursor++;
            return cursor < s.Count && s._units[cursor].Id.Index == index ? cursor : -1;
        }

        private static bool SameUnit(in UnitView a, in UnitView b) =>
            a.Id == b.Id && a.Archetype == b.Archetype && a.Team == b.Team && a.Role == b.Role;

        private static bool SameAct(in UnitView a, in UnitView b) =>
            a.Act == b.Act && a.ActSlot == b.ActSlot && a.ActTick == b.ActTick && a.ActWindup == b.ActWindup;

        private static int UnitMask(in UnitView now, in UnitView was)
        {
            int m = 0;
            if (now.Position != was.Position) m |= 1 << FPosition;
            if (now.Facing != was.Facing) m |= 1 << FFacing;
            if (now.IsDead != was.IsDead || now.Health != was.Health) m |= 1 << FLife;
            if (now.MaxHealth != was.MaxHealth) m |= 1 << FMaxHealth;
            if (now.Shield != was.Shield) m |= 1 << FShield;
            if (now.Resource != was.Resource) m |= 1 << FResource;
            if (now.MaxResource != was.MaxResource) m |= 1 << FMaxResource;
            if (now.Level != was.Level) m |= 1 << FLevel;
            if (now.Statuses != was.Statuses || now.Dim != was.Dim) m |= 1 << FStatuses;
            if (!SameAct(in now, in was)) m |= 1 << FAct;
            if (now.Hidden != was.Hidden) m |= 1 << FHidden;
            if (now.Invulnerable != was.Invulnerable) m |= 1 << FInvulnerable;
            return m;
        }

        private void WriteUnitChanges(BitWriter w, Snapshot baseline)
        {
            // Gone: in the baseline, with no unit at all in that slot now. A slot reused by a new unit is a change.
            int gone = 0, cursor = 0;
            for (int b = 0; b < baseline.Count; b++)
                if (Find(this, baseline._units[b].Id.Index, ref cursor) < 0) gone++;
            w.WriteVarBits((uint)gone, GapBits);
            int last = -1;
            cursor = 0;
            for (int b = 0; b < baseline.Count; b++)
            {
                int index = baseline._units[b].Id.Index;
                if (Find(this, index, ref cursor) >= 0) continue;
                w.WriteVarBits((uint)(index - last - 1), GapBits);
                last = index;
            }

            int changed = 0;
            cursor = 0;
            for (int i = 0; i < Count; i++)
            {
                int b = Find(baseline, _units[i].Id.Index, ref cursor);
                if (b < 0 || !SameUnit(in _units[i], in baseline._units[b]) || UnitMask(in _units[i], in baseline._units[b]) != 0) changed++;
            }
            w.WriteVarBits((uint)changed, GapBits);
            last = -1;
            cursor = 0;
            for (int i = 0; i < Count; i++)
            {
                ref readonly UnitView now = ref _units[i];
                int b = Find(baseline, now.Id.Index, ref cursor);
                bool fresh = b < 0 || !SameUnit(in now, in baseline._units[b]);
                int mask = fresh ? 0 : UnitMask(in now, in baseline._units[b]);
                if (!fresh && mask == 0) continue;
                w.WriteVarBits((uint)(now.Id.Index - last - 1), GapBits);
                last = now.Id.Index;
                w.WriteBool(fresh);
                if (fresh) WriteUnit(w, in now, Tick);
                else WriteUnitDelta(w, in now, in baseline._units[b], mask, Tick);
            }
        }

        private static void WriteUnitDelta(BitWriter w, in UnitView now, in UnitView was, int mask, uint tick)
        {
            w.WriteBits((uint)mask, UnitFields);
            if ((mask & 1 << FPosition) != 0)
            {
                w.WriteSigned(Steps(now.Position.X) - Steps(was.Position.X), StepBits);
                w.WriteSigned(Steps(now.Position.Y) - Steps(was.Position.Y), StepBits);
            }
            if ((mask & 1 << FFacing) != 0) w.WriteBits((uint)now.Facing, Quantize.AngleBits);
            if ((mask & 1 << FLife) != 0)
            {
                w.WriteBool(now.IsDead);
                if (!now.IsDead) w.WriteSigned(now.Health - was.Health, AmountBits);
            }
            if ((mask & 1 << FMaxHealth) != 0) w.WriteSigned(now.MaxHealth - was.MaxHealth, AmountBits);
            if ((mask & 1 << FShield) != 0) w.WriteVarUInt((uint)now.Shield);
            if ((mask & 1 << FResource) != 0) w.WriteSigned(now.Resource - was.Resource, AmountBits);
            if ((mask & 1 << FMaxResource) != 0) w.WriteVarUInt((uint)now.MaxResource);
            if ((mask & 1 << FLevel) != 0) w.WriteVarUInt((uint)now.Level);
            if ((mask & 1 << FStatuses) != 0) WriteStatuses(w, in now);
            if ((mask & 1 << FAct) != 0) WriteAct(w, in now, tick);
            // FHidden and FInvulnerable flip their flags: no payload.
        }

        private static bool ReadUnitDelta(BitReader r, ref UnitView v, in UnitView was, uint tick)
        {
            v = was;
            int mask = (int)r.ReadBits(UnitFields);
            if ((mask & 1 << FPosition) != 0)
            {
                if (!Step(r, was.Position.X, out float x) || !Step(r, was.Position.Y, out float y)) return false;
                v.Position = new Vec2(x, y);
            }
            if ((mask & 1 << FFacing) != 0) v.Facing = (int)r.ReadBits(Quantize.AngleBits);
            if ((mask & 1 << FLife) != 0)
            {
                v.IsDead = r.ReadBool();
                v.Health = 0;
                if (!v.IsDead && !Add(r, was.Health, out v.Health)) return false;
            }
            if ((mask & 1 << FMaxHealth) != 0 && !Add(r, was.MaxHealth, out v.MaxHealth)) return false;
            if ((mask & 1 << FShield) != 0 && !ReadInt(r, out v.Shield)) return false;
            if ((mask & 1 << FResource) != 0 && !Add(r, was.Resource, out v.Resource)) return false;
            if ((mask & 1 << FMaxResource) != 0 && !ReadInt(r, out v.MaxResource)) return false;
            if ((mask & 1 << FLevel) != 0 && !ReadInt(r, out v.Level)) return false;
            if ((mask & 1 << FStatuses) != 0) ReadStatuses(r, ref v);
            if ((mask & 1 << FAct) != 0 && !ReadAct(r, ref v, tick)) return false;
            if ((mask & 1 << FHidden) != 0) v.Hidden = !was.Hidden;
            if ((mask & 1 << FInvulnerable) != 0) v.Invulnerable = !was.Invulnerable;
            return mask != 0 && !r.IsBad; // an empty change is never sent
        }

        /// <summary>
        /// Rebuilds the unit list by walking the baseline and the changes in slot order: kept, gone, changed or new.
        /// The gone list is used up only where the walk meets that slot in the baseline as it passes; a slot gone from
        /// where nothing was, or gone and changed at once, is passed without being used up, so the closing
        /// <c>g == gone</c> refuses both. Shots and areas walk the same way.
        /// </summary>
        private bool ReadUnitChanges(BitReader r, Snapshot baseline, WireContent content, out int count)
        {
            count = 0;
            if (!ReadGone(r, MaxUnits, out int gone)) return false;
            if (!ReadCount(r, MaxUnits, out int changed)) return false;
            int b = 0, g = 0, c = 0;
            int nextChanged = changed > 0 ? NextIndex(r, -1) : int.MaxValue;
            while (b < baseline.Count || c < changed)
            {
                if (nextChanged >= MaxUnits && c < changed) return false;
                int baseIndex = b < baseline.Count ? baseline._units[b].Id.Index : int.MaxValue;
                if (count == MaxUnits) return false;
                if (c < changed && nextChanged <= baseIndex)
                {
                    bool hasBase = nextChanged == baseIndex;
                    ref UnitView v = ref _units[count];
                    if (r.ReadBool())
                    {
                        if (!ReadUnit(r, content, ref v, _readTick) || v.Id.Index != nextChanged) return false;
                    }
                    else if (!hasBase || !ReadUnitDelta(r, ref v, in baseline._units[b], _readTick)) return false;
                    if (hasBase) b++;
                    count++;
                    c++;
                    nextChanged = c < changed ? NextIndex(r, nextChanged) : int.MaxValue;
                }
                else if (g < gone && _gone[g] == baseIndex)
                {
                    g++;
                    b++;
                }
                else
                {
                    _units[count++] = baseline._units[b++];
                }
                if (r.IsBad) return false;
            }
            return g == gone;
        }

        // ---------------- Shots ----------------

        private static int FindShot(Snapshot s, int slot, ref int cursor)
        {
            while (cursor < s.ProjectileCount && s._projectiles[cursor].Slot < slot) cursor++;
            return cursor < s.ProjectileCount && s._projectiles[cursor].Slot == slot ? cursor : -1;
        }

        /// <summary>The same shot still flying: everything but its position as it was.</summary>
        private static bool SameShot(in ProjectileView a, in ProjectileView b) =>
            a.Kind == b.Kind && a.Team == b.Team && a.Ability == b.Ability && a.Rank == b.Rank && a.Source == b.Source &&
            a.Heading == b.Heading && a.Target == b.Target;

        private void WriteShotChanges(BitWriter w, Snapshot baseline)
        {
            int gone = 0, cursor = 0;
            for (int b = 0; b < baseline.ProjectileCount; b++)
                if (FindShot(this, baseline._projectiles[b].Slot, ref cursor) < 0) gone++;
            w.WriteVarBits((uint)gone, GapBits);
            int last = -1;
            cursor = 0;
            for (int b = 0; b < baseline.ProjectileCount; b++)
            {
                int slot = baseline._projectiles[b].Slot;
                if (FindShot(this, slot, ref cursor) >= 0) continue;
                w.WriteVarBits((uint)(slot - last - 1), GapBits);
                last = slot;
            }

            int changed = 0;
            cursor = 0;
            for (int i = 0; i < ProjectileCount; i++)
            {
                int b = FindShot(baseline, _projectiles[i].Slot, ref cursor);
                if (b < 0 || !SameShot(in _projectiles[i], in baseline._projectiles[b]) ||
                    _projectiles[i].Position != baseline._projectiles[b].Position) changed++;
            }
            w.WriteVarBits((uint)changed, GapBits);
            last = -1;
            cursor = 0;
            for (int i = 0; i < ProjectileCount; i++)
            {
                ref readonly ProjectileView now = ref _projectiles[i];
                int b = FindShot(baseline, now.Slot, ref cursor);
                bool fresh = b < 0 || !SameShot(in now, in baseline._projectiles[b]);
                if (!fresh && now.Position == baseline._projectiles[b].Position) continue;
                w.WriteVarBits((uint)(now.Slot - last - 1), GapBits);
                last = now.Slot;
                w.WriteBool(fresh);
                if (fresh) WriteShot(w, in now);
                else
                {
                    w.WriteSigned(Steps(now.Position.X) - Steps(baseline._projectiles[b].Position.X), StepBits);
                    w.WriteSigned(Steps(now.Position.Y) - Steps(baseline._projectiles[b].Position.Y), StepBits);
                }
            }
        }

        private bool ReadShotChanges(BitReader r, Snapshot baseline, WireContent content, out int count)
        {
            count = 0;
            if (!ReadGone(r, MaxProjectiles, out int gone)) return false;
            if (!ReadCount(r, MaxProjectiles, out int changed)) return false;
            int b = 0, g = 0, c = 0;
            int nextChanged = changed > 0 ? NextIndex(r, -1) : int.MaxValue;
            while (b < baseline.ProjectileCount || c < changed)
            {
                if (nextChanged >= MaxProjectiles && c < changed) return false;
                int baseSlot = b < baseline.ProjectileCount ? baseline._projectiles[b].Slot : int.MaxValue;
                if (count == MaxProjectiles) return false;
                if (c < changed && nextChanged <= baseSlot)
                {
                    bool hasBase = nextChanged == baseSlot;
                    ref ProjectileView v = ref _projectiles[count];
                    if (r.ReadBool())
                    {
                        if (!ReadShot(r, content, ref v) || v.Slot != nextChanged) return false;
                    }
                    else
                    {
                        if (!hasBase) return false;
                        v = baseline._projectiles[b];
                        if (!Step(r, v.Position.X, out float x) || !Step(r, v.Position.Y, out float y)) return false;
                        v.Position = new Vec2(x, y);
                    }
                    if (hasBase) b++;
                    count++;
                    c++;
                    nextChanged = c < changed ? NextIndex(r, nextChanged) : int.MaxValue;
                }
                else if (g < gone && _gone[g] == baseSlot)
                {
                    g++;
                    b++;
                }
                else
                {
                    _projectiles[count++] = baseline._projectiles[b++];
                }
                if (r.IsBad) return false;
            }
            return g == gone;
        }

        // ---------------- Areas ----------------

        private static int FindArea(Snapshot s, int slot, ref int cursor)
        {
            while (cursor < s.AreaCount && s._areas[cursor].Slot < slot) cursor++;
            return cursor < s.AreaCount && s._areas[cursor].Slot == slot ? cursor : -1;
        }

        private static int CountDown(int ticks, uint gap) => ticks > gap ? ticks - (int)gap : 0;

        /// <summary>A count of ticks since something, <paramref name="gap"/> ticks on; −1 (never) stays −1.</summary>
        private static int CountUp(int ticks, uint gap) => ticks < 0 ? -1 : (int)Math.Min(int.MaxValue, (long)ticks + gap);

        /// <summary>An area that has only counted down since the baseline. Any other change resends it whole.</summary>
        private static bool AreaKept(in AreaView now, in AreaView was, uint gap) =>
            now.Team == was.Team && now.Ability == was.Ability && now.Rank == was.Rank && now.Source == was.Source &&
            now.Center == was.Center && now.RadiusCm == was.RadiusCm && now.TicksLeft == CountDown(was.TicksLeft, gap);

        private void WriteAreaChanges(BitWriter w, Snapshot baseline, uint gap)
        {
            int gone = 0, cursor = 0;
            for (int b = 0; b < baseline.AreaCount; b++)
                if (FindArea(this, baseline._areas[b].Slot, ref cursor) < 0) gone++;
            w.WriteVarBits((uint)gone, GapBits);
            int last = -1;
            cursor = 0;
            for (int b = 0; b < baseline.AreaCount; b++)
            {
                int slot = baseline._areas[b].Slot;
                if (FindArea(this, slot, ref cursor) >= 0) continue;
                w.WriteVarBits((uint)(slot - last - 1), GapBits);
                last = slot;
            }

            int changed = 0;
            cursor = 0;
            for (int i = 0; i < AreaCount; i++)
            {
                int b = FindArea(baseline, _areas[i].Slot, ref cursor);
                if (b < 0 || !AreaKept(in _areas[i], in baseline._areas[b], gap)) changed++;
            }
            w.WriteVarBits((uint)changed, GapBits);
            last = -1;
            cursor = 0;
            for (int i = 0; i < AreaCount; i++)
            {
                int b = FindArea(baseline, _areas[i].Slot, ref cursor);
                if (b >= 0 && AreaKept(in _areas[i], in baseline._areas[b], gap)) continue;
                w.WriteVarBits((uint)(_areas[i].Slot - last - 1), GapBits);
                last = _areas[i].Slot;
                WriteArea(w, in _areas[i]);
            }
        }

        private bool ReadAreaChanges(BitReader r, Snapshot baseline, WireContent content, uint gap, out int count)
        {
            count = 0;
            if (!ReadGone(r, MaxAreas, out int gone)) return false;
            if (!ReadCount(r, MaxAreas, out int changed)) return false;
            int b = 0, g = 0, c = 0;
            int nextChanged = changed > 0 ? NextIndex(r, -1) : int.MaxValue;
            while (b < baseline.AreaCount || c < changed)
            {
                if (nextChanged >= MaxAreas && c < changed) return false;
                int baseSlot = b < baseline.AreaCount ? baseline._areas[b].Slot : int.MaxValue;
                if (count == MaxAreas) return false;
                if (c < changed && nextChanged <= baseSlot)
                {
                    bool hasBase = nextChanged == baseSlot;
                    if (!ReadArea(r, content, ref _areas[count]) || _areas[count].Slot != nextChanged) return false;
                    if (hasBase) b++;
                    count++;
                    c++;
                    nextChanged = c < changed ? NextIndex(r, nextChanged) : int.MaxValue;
                }
                else if (g < gone && _gone[g] == baseSlot)
                {
                    g++;
                    b++;
                }
                else
                {
                    ref AreaView v = ref _areas[count++];
                    v = baseline._areas[b++];
                    v.TicksLeft = CountDown(v.TicksLeft, gap);
                }
                if (r.IsBad) return false;
            }
            return g == gone;
        }

        // ---------------- Private blocks ----------------

        /// <summary>The baseline's private block for the Claimant <paramref name="id"/>, or null.</summary>
        private static ClaimantPrivate? PrivateOf(Snapshot s, UnitId id)
        {
            for (int i = 0; i < s.PrivateCount; i++)
                if (s._units[s._private[i].View].Id == id) return s._private[i];
            return null;
        }

        private static int PrivateMask(ClaimantPrivate now, ClaimantPrivate was, uint gap)
        {
            int m = 0;
            if (now.Gold != was.Gold) m |= 1 << PGold;
            if (now.Experience != was.Experience) m |= 1 << PExperience;
            if (now.SkillPoints != was.SkillPoints) m |= 1 << PSkillPoints;
            if (now.RespawnTicks != CountDown(was.RespawnTicks, gap)) m |= 1 << PRespawn;
            for (int a = 0; a < AbilitySlots.Count; a++)
            {
                if (now.Ranks[a] != was.Ranks[a]) m |= 1 << PRanks;
                if (now.CooldownTicks[a] != CountDown(was.CooldownTicks[a], gap)) m |= 1 << PCooldowns;
            }
            if (now.Calling != was.Calling) m |= 1 << PRanks;
            for (int s = 0; s < now.Spells.Length; s++) if (now.Spells[s] != was.Spells[s]) m |= 1 << PRanks;
            for (int s = 0; s < Inventory.Slots; s++)
                if (now.Regalia[s] != was.Regalia[s] || now.Grown[s] != was.Grown[s]) m |= 1 << PRegalia;
            if (now.Undoes != was.Undoes || now.UndoesSale != was.UndoesSale) m |= 1 << PRegalia;
            if (now.Order != was.Order || now.OrderSlot != was.OrderSlot || now.OrderTarget != was.OrderTarget ||
                now.OrderPoint != was.OrderPoint) m |= 1 << POrder;
            if (now.HitTicksAgo != CountUp(was.HitTicksAgo, gap)) m |= 1 << PHit;
            if (now.MoveSpeedMm != was.MoveSpeedMm || now.CanMove != was.CanMove || now.Displaced != was.Displaced) m |= 1 << PMotion;
            if (now.AimedAtBy != was.AimedAtBy) m |= 1 << PAim;
            if (!OwnStats.Same(now.Stats, was.Stats)) m |= 1 << PStats;
            if (now.Draught != was.Draught || now.DraughtTicks != CountDown(was.DraughtTicks, gap)) m |= 1 << PDraught;
            if (now.RallyTicks != CountDown(was.RallyTicks, gap)) m |= 1 << PRally;
            return m;
        }

        private void WritePrivateChanges(BitWriter w, Snapshot baseline, uint gap)
        {
            w.WriteRanged(PrivateCount, 0, MaxClaimants);
            for (int i = 0; i < PrivateCount; i++)
            {
                ClaimantPrivate p = _private[i];
                w.WriteRanged(p.View, 0, MaxUnits - 1);
                ClaimantPrivate? was = PrivateOf(baseline, _units[p.View].Id);
                w.WriteBool(was != null);
                if (was == null)
                {
                    WritePrivate(w, p);
                    continue;
                }
                int mask = PrivateMask(p, was, gap);
                w.WriteBits((uint)mask, PrivateFields);
                if ((mask & 1 << PGold) != 0) w.WriteSigned(p.Gold - was.Gold, AmountBits);
                if ((mask & 1 << PExperience) != 0) w.WriteSigned(p.Experience - was.Experience, AmountBits);
                if ((mask & 1 << PSkillPoints) != 0) w.WriteVarUInt((uint)p.SkillPoints);
                if ((mask & 1 << PRespawn) != 0) w.WriteVarUInt((uint)p.RespawnTicks);
                if ((mask & 1 << PRanks) != 0)
                {
                    for (int a = 0; a < AbilitySlots.Count; a++) w.WriteRanged(p.Ranks[a], 0, MaxRank);
                    WriteChosen(w, p);
                }
                if ((mask & 1 << PCooldowns) != 0)
                {
                    int which = 0;
                    for (int a = 0; a < AbilitySlots.Count; a++)
                        if (p.CooldownTicks[a] != CountDown(was.CooldownTicks[a], gap)) which |= 1 << a;
                    w.WriteBits((uint)which, AbilitySlots.Count);
                    for (int a = 0; a < AbilitySlots.Count; a++)
                        if ((which & 1 << a) != 0) w.WriteVarUInt((uint)p.CooldownTicks[a]);
                }
                if ((mask & 1 << PRegalia) != 0) WriteRegalia(w, p);
                if ((mask & 1 << POrder) != 0) WriteOrder(w, p);
                if ((mask & 1 << PHit) != 0) w.WriteVarUInt((uint)(p.HitTicksAgo + 1));
                if ((mask & 1 << PMotion) != 0) WriteMotion(w, p);
                if ((mask & 1 << PAim) != 0) WriteOptionalId(w, p.AimedAtBy);
                if ((mask & 1 << PStats) != 0) OwnStats.WriteChanges(w, p.Stats, was.Stats);
                if ((mask & 1 << PDraught) != 0) WriteDraught(w, p);
                if ((mask & 1 << PRally) != 0) w.WriteVarUInt((uint)p.RallyTicks);
            }
        }

        private bool ReadPrivateChanges(BitReader r, Snapshot baseline, WireContent content, uint gap, int count, out int privateCount)
        {
            privateCount = r.ReadRanged(0, MaxClaimants);
            for (int i = 0; i < privateCount; i++)
            {
                ClaimantPrivate p = _private[i];
                p.View = r.ReadRanged(0, MaxUnits - 1);
                if (r.IsBad || !PrivateFits(p.View, i, count)) return false;
                if (!r.ReadBool())
                {
                    if (!ReadPrivate(r, content, p)) return false;
                    continue;
                }
                ClaimantPrivate? was = PrivateOf(baseline, _units[p.View].Id);
                if (was == null) return false;
                int mask = (int)r.ReadBits(PrivateFields);
                if (!((mask & 1 << PGold) != 0 ? Add(r, was.Gold, out p.Gold) : Keep(was.Gold, out p.Gold))) return false;
                if (!((mask & 1 << PExperience) != 0 ? Add(r, was.Experience, out p.Experience) : Keep(was.Experience, out p.Experience))) return false;
                if (!((mask & 1 << PSkillPoints) != 0 ? ReadInt(r, out p.SkillPoints) : Keep(was.SkillPoints, out p.SkillPoints))) return false;
                if (!((mask & 1 << PRespawn) != 0 ? ReadInt(r, out p.RespawnTicks) : Keep(CountDown(was.RespawnTicks, gap), out p.RespawnTicks))) return false;
                for (int a = 0; a < AbilitySlots.Count; a++)
                    p.Ranks[a] = (mask & 1 << PRanks) != 0 ? r.ReadRanged(0, MaxRank) : was.Ranks[a];
                if ((mask & 1 << PRanks) == 0)
                {
                    p.Calling = was.Calling;
                    Array.Copy(was.Spells, p.Spells, p.Spells.Length);
                }
                else if (!ReadChosen(r, content, p)) return false;
                int which = (mask & 1 << PCooldowns) != 0 ? (int)r.ReadBits(AbilitySlots.Count) : 0;
                for (int a = 0; a < AbilitySlots.Count; a++)
                {
                    if ((which & 1 << a) != 0) { if (!ReadInt(r, out p.CooldownTicks[a])) return false; }
                    else p.CooldownTicks[a] = CountDown(was.CooldownTicks[a], gap);
                }
                if ((mask & 1 << PRegalia) != 0) { if (!ReadRegalia(r, content, p)) return false; }
                else
                {
                    Array.Copy(was.Regalia, p.Regalia, Inventory.Slots);
                    Array.Copy(was.Grown, p.Grown, Inventory.Slots);
                    p.Undoes = was.Undoes;
                    p.UndoesSale = was.UndoesSale;
                }
                if ((mask & 1 << POrder) != 0) { if (!ReadOrder(r, p)) return false; }
                else
                {
                    p.Order = was.Order;
                    p.OrderSlot = was.OrderSlot;
                    p.OrderTarget = was.OrderTarget;
                    p.OrderPoint = was.OrderPoint;
                }
                if ((mask & 1 << PHit) != 0) { if (!ReadHit(r, out p.HitTicksAgo)) return false; }
                else p.HitTicksAgo = CountUp(was.HitTicksAgo, gap);
                if ((mask & 1 << PMotion) != 0) { if (!ReadMotion(r, p)) return false; }
                else
                {
                    p.MoveSpeedMm = was.MoveSpeedMm;
                    p.CanMove = was.CanMove;
                    p.Displaced = was.Displaced;
                }
                p.AimedAtBy = (mask & 1 << PAim) != 0 ? ReadOptionalId(r) : was.AimedAtBy;
                if ((mask & 1 << PStats) == 0) Array.Copy(was.Stats, p.Stats, OwnStats.Count);
                else if (!OwnStats.ReadChanges(r, was.Stats, p.Stats)) return false;
                if ((mask & 1 << PDraught) != 0) { if (!ReadDraught(r, content, p)) return false; }
                else
                {
                    p.Draught = was.Draught;
                    p.DraughtTicks = CountDown(was.DraughtTicks, gap);
                }
                if ((mask & 1 << PRally) == 0) p.RallyTicks = CountDown(was.RallyTicks, gap);
                else if (!ReadRally(r, p)) return false;
                if (r.IsBad) return false;
            }
            return !r.IsBad;
        }

        // ---------------- Comparing ----------------

        /// <summary>
        /// True if <paramref name="other"/> shows exactly the same as this: what a decoded delta must be. Compares every
        /// field on its own, sharing nothing with the encoder, so it can catch a field the encoder forgets.
        /// </summary>
        public bool ContentEquals(Snapshot other)
        {
            if (other == null) throw new ArgumentNullException(nameof(other));
            if (IsValid != other.IsValid || Tick != other.Tick || Team != other.Team || Result != other.Result ||
                CrownStatus != other.CrownStatus || CrownSeen != other.CrownSeen || CrownPosition != other.CrownPosition ||
                CrownCarrier != other.CrownCarrier || Count != other.Count || ProjectileCount != other.ProjectileCount ||
                AreaCount != other.AreaCount || PrivateCount != other.PrivateCount || LanternCount != other.LanternCount || WallCount != other.WallCount ||
                StrikeCount != other.StrikeCount || CastCount != other.CastCount ||
                !SameFallen(other) || !SameMarks(other) || !SamePings(other) || !SameJourneys(other) || !_news.ContentEquals(other._news) || !_score.ContentEquals(other._score)) return false;
            for (int i = 0; i < Count; i++)
                if (!UnitEquals(in _units[i], in other._units[i])) return false;
            for (int i = 0; i < ProjectileCount; i++)
                if (!ShotEquals(in _projectiles[i], in other._projectiles[i])) return false;
            for (int i = 0; i < AreaCount; i++)
                if (!AreaEquals(in _areas[i], in other._areas[i])) return false;
            for (int i = 0; i < LanternCount; i++)
                if (!LanternEquals(in _lanterns[i], in other._lanterns[i])) return false;
            for (int i = 0; i < WallCount; i++)
                if (!WallEquals(in _walls[i], in other._walls[i])) return false;
            for (int i = 0; i < StrikeCount; i++)
                if (!StrikeEquals(in _strikes[i], in other._strikes[i])) return false;
            for (int i = 0; i < CastCount; i++)
                if (!CastEquals(in _casts[i], in other._casts[i])) return false;
            for (int i = 0; i < PrivateCount; i++)
                if (!PrivateEquals(_private[i], other._private[i])) return false;
            return true;
        }

        private static bool UnitEquals(in UnitView a, in UnitView b) =>
            a.Id == b.Id && a.Archetype == b.Archetype && a.Team == b.Team && a.Role == b.Role &&
            a.Position == b.Position && a.Facing == b.Facing && a.IsDead == b.IsDead && a.Health == b.Health &&
            a.MaxHealth == b.MaxHealth && a.Shield == b.Shield && a.Resource == b.Resource &&
            a.MaxResource == b.MaxResource && a.Level == b.Level && a.Statuses == b.Statuses && a.Dim == b.Dim &&
            a.Hidden == b.Hidden && a.Lane == b.Lane && a.Invulnerable == b.Invulnerable &&
            SameAct(in a, in b);

        private static bool ShotEquals(in ProjectileView a, in ProjectileView b) =>
            a.Slot == b.Slot && a.Kind == b.Kind && a.Team == b.Team && a.Ability == b.Ability && a.Rank == b.Rank &&
            a.Source == b.Source && a.Position == b.Position && a.Heading == b.Heading && a.Target == b.Target;

        private static bool AreaEquals(in AreaView a, in AreaView b) =>
            a.Slot == b.Slot && a.Team == b.Team && a.Ability == b.Ability && a.Rank == b.Rank && a.Source == b.Source &&
            a.Center == b.Center && a.RadiusCm == b.RadiusCm && a.TicksLeft == b.TicksLeft;

        private static bool CastEquals(in CastView a, in CastView b) =>
            a.Tick == b.Tick && a.Windup == b.Windup && a.Team == b.Team && a.Ability == b.Ability && a.Rank == b.Rank &&
            a.Source == b.Source && a.Target == b.Target && a.At == b.At;

        private static bool StrikeEquals(in StrikeView a, in StrikeView b) =>
            a.Tick == b.Tick && a.Source == b.Source && a.Target == b.Target && a.Amount == b.Amount && a.Killed == b.Killed && a.Gold == b.Gold;

        private static bool WallEquals(in WallView a, in WallView b) =>
            a.Team == b.Team && a.From == b.From && a.To == b.To && a.ThicknessCm == b.ThicknessCm && a.Until == b.Until;

        private static bool LanternEquals(in LanternView a, in LanternView b) => a.Center == b.Center && a.RadiusCm == b.RadiusCm;

        private static bool PrivateEquals(ClaimantPrivate a, ClaimantPrivate b)
        {
            if (a.View != b.View || a.Gold != b.Gold || a.Experience != b.Experience || a.SkillPoints != b.SkillPoints ||
                a.RespawnTicks != b.RespawnTicks || a.Order != b.Order || a.OrderSlot != b.OrderSlot ||
                a.OrderTarget != b.OrderTarget || a.OrderPoint != b.OrderPoint || a.HitTicksAgo != b.HitTicksAgo ||
                a.MoveSpeedMm != b.MoveSpeedMm || a.CanMove != b.CanMove || a.Displaced != b.Displaced || a.AimedAtBy != b.AimedAtBy ||
                a.Draught != b.Draught || a.DraughtTicks != b.DraughtTicks || a.RallyTicks != b.RallyTicks) return false;
            for (int i = 0; i < AbilitySlots.Count; i++)
                if (a.Ranks[i] != b.Ranks[i] || a.CooldownTicks[i] != b.CooldownTicks[i]) return false;
            if (a.Calling != b.Calling || a.Undoes != b.Undoes || a.UndoesSale != b.UndoesSale) return false;
            for (int i = 0; i < a.Spells.Length; i++) if (a.Spells[i] != b.Spells[i]) return false;
            for (int i = 0; i < Inventory.Slots; i++)
                if (a.Regalia[i] != b.Regalia[i] || a.Grown[i] != b.Grown[i]) return false;
            return OwnStats.Same(a.Stats, b.Stats);
        }

        // ---------------- Shared ----------------

        private static int Steps(float coordinate) =>
            Quantize.ToSteps(coordinate, Quantize.CoordinateMin, Quantize.CoordinateScale, CoordinateSteps);

        /// <summary>Reads a signed step change from <paramref name="was"/>; false if it lands off the wire range.</summary>
        private static bool Step(BitReader r, float was, out float now)
        {
            long k = (long)Steps(was) + r.ReadSigned(StepBits);
            now = 0f;
            if (k < 0 || k > CoordinateSteps) return false;
            now = Quantize.FromSteps((int)k, Quantize.CoordinateMin, Quantize.CoordinateScale);
            return !r.IsBad;
        }

        /// <summary>Reads a signed change to a non-negative amount; false if it would go below zero.</summary>
        private static bool Add(BitReader r, int was, out int now)
        {
            long v = (long)was + r.ReadSigned(AmountBits);
            now = v < 0 || v > int.MaxValue ? 0 : (int)v;
            return v >= 0 && v <= int.MaxValue && !r.IsBad;
        }

        private static bool Keep(int value, out int now)
        {
            now = value;
            return true;
        }

        private static bool ReadCount(BitReader r, int max, out int count)
        {
            uint raw = r.ReadVarBits(GapBits);
            count = raw > (uint)max ? 0 : (int)raw;
            return raw <= (uint)max && !r.IsBad;
        }

        /// <summary>Reads the slots listed as gone into <see cref="_gone"/>, in rising order.</summary>
        private bool ReadGone(BitReader r, int limit, out int gone)
        {
            if (!ReadCount(r, limit, out gone)) return false;
            int last = -1;
            for (int i = 0; i < gone; i++)
            {
                last = NextIndex(r, last);
                if (last >= limit) return false;
                _gone[i] = last;
            }
            return !r.IsBad;
        }

        /// <summary>The next slot after <paramref name="last"/>: a gap of 0 is the slot right after it.</summary>
        private static int NextIndex(BitReader r, int last)
        {
            uint gap = r.ReadVarBits(GapBits);
            long next = (long)last + 1 + gap;
            return next > int.MaxValue - 1 ? int.MaxValue - 1 : (int)next;
        }
    }
}
