using System;
using System.Buffers.Binary;
using HollowCrown.Sim.Areas;
using HollowCrown.Sim.Combat;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Statuses;
using HollowCrown.Sim.Units;

namespace HollowCrown.Sim
{
    /// <summary>
    /// Fingerprints all gameplay state of a <see cref="World"/> as one 64-bit number. Two worlds with the same
    /// hash are, for every practical purpose, identical. Used by determinism tests, golden replays and desync
    /// reports. Every new piece of gameplay state must be added to <see cref="Write(World)"/>.
    /// Keep one hasher per thread and reuse it: its buffer grows once and is then reused.
    /// </summary>
    public sealed partial class StateHasher
    {
        private byte[] _buffer = new byte[4096];
        private int _length;

        public ulong Hash(World world)
        {
            _length = 0;
            Write(world);
            return XxHash64.Hash(new ReadOnlySpan<byte>(_buffer, 0, _length));
        }

        private void WriteBoons(Jungle.Boons? boons)
        {
            for (int t = 1; t <= 2 && boons != null; t++)
            {
                WriteInt(boons.Gaolers((TeamId)t));
                for (int k = 0; k < Jungle.Boons.MostKinds; k++)
                {
                    WriteInt(boons.Hounds((TeamId)t, k));
                    WriteLong(boons.Until((TeamId)t, k));
                }
            }
        }

        private void Write(World world)
        {
            WriteLong(world.Tick);
            WriteULong(world.Rng.State);
            WriteULong(world.Rng.Increment);
            WriteInt(world.LastModifierSource);
            WriteInt((int)world.Result);
            WriteLong(world.EndTick);
            WriteLong(world.SiegeUntilTick(TeamId.Team1));
            WriteLong(world.SiegeUntilTick(TeamId.Team2));
            WriteBoons(world.Boons);
            if (world.Practice != null) WritePractice(world.Practice);
            WriteInt(world.Navigation?.Revision ?? -1);
            WriteInt(world.Units.Count);

            foreach (Unit unit in world.Units)
            {
                WriteInt(unit.Id.Index);
                WriteInt(unit.Id.Generation);
                WriteInt(unit.TeamSerial);
                WriteInt((int)unit.Team);
                WriteInt(unit.IsDead ? 1 : 0);
                WriteInt(unit.Killer.Index);
                WriteInt(unit.Killer.Generation);
                WriteInt((int)unit.Role);
                WriteInt(unit.Body);
                WriteFloat(unit.BodyReach);
                WriteFloat(unit.BlowShare);
                WriteInt((unit.IsLikeness ? 1 : 0) + (unit.IsAway ? 2 : 0));
                WriteLong(unit.FadesAtTick);
                WriteInt(unit.Guise.Index);
                WriteInt(unit.Guise.Generation);
                WriteInt(unit.LastAttacker.Index);
                WriteInt(unit.LastAttacker.Generation);
                WriteLong(unit.LastAttackedAtTick);
                WriteInt((int)unit.Brain.Kind);
                WriteInt(unit.Brain.LaneHash);
                WriteInt(unit.Brain.Reverse ? 1 : 0);
                WriteInt(unit.Brain.Waypoint);
                WriteLong(unit.Brain.NextScanTick);
                WriteInt(unit.Brain.Tier);
                WriteInt(unit.Brain.FootprintBlocked ? 1 : 0);
                WriteVec2(unit.Brain.Home);
                WriteInt(unit.Brain.Group);
                WriteInt((int)unit.Brain.Mode);
                WriteLong(unit.Brain.CalmSinceTick);
                WriteInt(unit.Brain.HeatedBy.Index);
                WriteInt(unit.Brain.HeatedBy.Generation);
                WriteLong(unit.Brain.HeatedSinceTick);
                WriteInt(unit.Brain.Struck.Count);
                for (int k = 0; k < unit.Brain.Struck.Count; k++)
                {
                    WriteInt(unit.Brain.Struck.Who(k).Index);
                    WriteInt(unit.Brain.Struck.Who(k).Generation);
                    WriteLong(unit.Brain.Struck.When(k));
                }
                WriteInt(unit.IsInvulnerable ? 1 : 0);
                WriteFloat(unit.StructureDamageMultiplier);
                WriteFloat(unit.ClaimantAttackBonus);
                WriteFloat(unit.SightRange);
                WriteInt(unit.VisibleMask);
                WriteVec2(unit.RespawnPoint);
                WriteLong(unit.RespawnAtTick);
                WriteLong(unit.ClaimStartTick);
                WriteLong(unit.RecallStartTick);
                WriteLong(unit.DoorSinceTick);
                WriteInt(unit.BallistaDeployed ? 1 : 0);
                WriteLong(unit.BallistaReadyTick);
                WriteInt(unit.BallistaSource.Value);
                WriteInt(unit.TetherLimit);
                WriteLong(unit.TetherTicks);
                WriteInt(unit.Tethers);
                WriteInt(unit.TetheredBy.Index);
                WriteInt(unit.TetheredBy.Generation);
                WriteLong(unit.TetheredUntilTick);
                WriteFloat(unit.SentenceRatio);
                WriteFloat(unit.Sentence);
                WriteInt(unit.SentencedBy.Index);
                WriteInt(unit.SentencedBy.Generation);
                WriteLong(unit.SentencedAtTick);
                WriteInt(unit.Hidden.IsActive ? 1 : 0);
                if (unit.Hidden.IsActive)
                {
                    WriteInt(unit.Hidden.Host.Index);
                    WriteInt(unit.Hidden.Host.Generation);
                    WriteInt(unit.Hidden.Rank);
                    WriteLong(unit.Hidden.ExpiresAt);
                }
                WriteInt(unit.Device.Definition?.Index ?? -1);
                if (unit.Device.Definition != null)
                {
                    WriteInt(unit.Device.Owner.Index);
                    WriteInt(unit.Device.Owner.Generation);
                    WriteLong(unit.Device.SetAtTick);
                }
                WriteInt(unit.Oath.IsActive ? 1 : 0);
                if (unit.Oath.IsActive)
                {
                    WriteInt(unit.Oath.SwornTo.Index);
                    WriteInt(unit.Oath.SwornTo.Generation);
                    WriteInt(unit.Oath.Rank);
                    WriteLong(unit.Oath.ExpiresAt);
                    WriteFloat(unit.Oath.Effect!.Range.At(unit.Oath.Rank));
                    WriteInt((int)unit.Oath.Effect.IfTargetDies);
                }
                WriteInt(unit.Vow.IsActive ? 1 : 0);
                if (unit.Vow.IsActive)
                {
                    WriteInt(unit.Vow.Partner.Index);
                    WriteInt(unit.Vow.Partner.Generation);
                    WriteInt(unit.Vow.Abbess.Index);
                    WriteInt(unit.Vow.Abbess.Generation);
                    WriteInt(unit.Vow.Rank);
                    WriteLong(unit.Vow.ExpiresAt);
                    WriteFloat(unit.Vow.Share);
                    WriteFloat(unit.Vow.Effect!.Range.At(unit.Vow.Rank));
                }
                WriteFloat(unit.Peal.Ratio);
                WriteFloat(unit.Peal.Cap);
                WriteFloat(unit.Peal.Stored);
                WriteLong(unit.Peal.RungAtTick);
                WriteFloat(unit.LongShot.From);
                WriteFloat(unit.LongShot.PerMetre);
                WriteFloat(unit.LongShot.Max);
                WriteFloat(unit.Hide.Flat);
                WriteFloat(unit.Hide.PerLevel);
                WriteFloat(unit.Hide.Most);
                WriteFloat(unit.Leech);
                WriteInt((int)unit.Summon.Kind);
                if (unit.Summon.IsActive)
                {
                    WriteInt(unit.Summon.Owner.Index);
                    WriteInt(unit.Summon.Owner.Generation);
                    WriteInt(unit.Summon.Quarry.Index);
                    WriteInt(unit.Summon.Quarry.Generation);
                    WriteLong(unit.Summon.SinceTick);
                    WriteLong(unit.Summon.EndTick);
                }
                WriteInt(unit.Corrosion.Splashes);
                WriteInt(unit.Corrosion.Most);
                WriteFloat(unit.Corrosion.PerSplash);
                WriteLong(unit.Corrosion.HealsAtTick);
                WriteLong(unit.SeenSinceTick);
                WriteInt(unit.Prophecy.IsActive ? 1 : 0);
                if (unit.Prophecy.IsActive)
                {
                    WriteInt(unit.Prophecy.Seer.Index);
                    WriteInt(unit.Prophecy.Seer.Generation);
                    WriteInt(unit.Prophecy.Rank);
                    WriteLong(unit.Prophecy.ExpiresAt);
                    WriteFloat(unit.Prophecy.Owed);
                    WriteFloat(unit.Prophecy.Lost);
                }
                WriteInt(unit.Hour.IsActive ? 1 : 0);
                if (unit.Hour.IsActive)
                {
                    WriteInt(unit.Hour.Clockmaker.Index);
                    WriteInt(unit.Hour.Clockmaker.Generation);
                    WriteInt(unit.Hour.Rank);
                    WriteLong(unit.Hour.StrikesAt);
                    WriteVec2(unit.Hour.Place);
                }
                WriteInt(unit.Blows.Rota?.Blows.Length ?? 0);
                if (unit.Blows.Rota != null)
                {
                    WriteInt(unit.Blows.Next);
                    WriteInt(unit.Blows.Target.Index);
                    WriteInt(unit.Blows.Target.Generation);
                    WriteLong(unit.Blows.ForgottenAt);
                    WriteLong(unit.Blows.AllUntil);
                }
                WriteTrades(unit);
                WriteGuilds(unit);
                WriteCrafts(unit);
                WriteCallings(unit);
                WriteWays(unit);
                WriteInt(unit.HasCrownAura ? 1 : 0);
                for (int s = 0; s < Items.Inventory.Slots; s++)
                {
                    WriteInt(unit.Regalia[s]?.Index ?? -1);
                    WriteInt(unit.Regalia.SourceAt(s).Value);
                    WriteInt(unit.Regalia.Grown(s));
                    WriteLong(unit.Regalia.HeldSince(s));
                    WriteLong(unit.Regalia.BitesFrom(s));
                }
                WriteInt(unit.Regalia.Draught?.Index ?? -1);
                WriteInt(unit.Regalia.DraughtSource.Value);
                WriteLong(unit.Regalia.DraughtUntil);
                WriteLong(unit.Regalia.RallyReadyAt);
                WriteFloat(unit.Regalia.RallyShare);
                WriteLong(unit.Regalia.DuelReadyAt);
                WriteFloat(unit.Fester.Share);
                WriteLong(unit.Fester.Until);
                if (unit.Regalia.Trades is { Count: > 0 } trades) trades.Tell(_tell ??= WriteLong);
                WriteInt(unit.DeathProcessed ? 1 : 0);
                WriteInt(unit.Gold);
                WriteFloat(unit.Experience);
                WriteInt(unit.SkillPoints);
                WriteInt((int)unit.Calling);
                WriteInt(unit.GoldBounty);
                WriteFloat(unit.ExperienceBounty);
                WriteVec2(unit.Position);
                WriteVec2(unit.Facing);
                WriteFloat(unit.Radius);
                WriteOrder(unit.Order);
                WriteOrder(unit.AfterCast);
                WriteOrder(unit.HeldCast.Order);
                WriteLong(unit.HeldCast.UntilTick);
                WriteInt(unit.HeldCast.IsOvertaken ? 1 : 0);
                WriteFloat(unit.Resource);
                for (int a = 0; a < AbilitySlots.Count; a++)
                {
                    AbilitySlot slot = unit.Abilities[a];
                    WriteInt(slot.IdHash);
                    WriteInt(slot.Rank);
                    WriteLong(slot.ReadyAtTick);
                }
                WriteInt(unit.Casting.IsActive ? 1 : 0);
                WriteInt(unit.Casting.Slot);
                WriteVec2(unit.Casting.From);
                WriteVec2(unit.Casting.Point);
                WriteInt(unit.Casting.Target.Index);
                WriteInt(unit.Casting.Target.Generation);
                WriteLong(unit.Casting.TicksLeft);
                WriteFloat(unit.AutoAttack.WindupFraction);
                WriteFloat(unit.AutoAttack.ProjectileSpeed);
                WriteFloat(unit.AutoAttack.WindupLeft);
                WriteFloat(unit.AutoAttack.CooldownLeft);
                WriteInt((int)unit.Displacement.Kind);
                WriteVec2(unit.Displacement.Direction);
                WriteFloat(unit.Displacement.Speed);
                WriteFloat(unit.Displacement.Remaining);
                WriteInt(unit.Path.IsValid ? 1 : 0);
                WriteInt(unit.Path.IsComplete ? 1 : 0);
                WriteVec2(unit.Path.Goal);
                WriteInt(unit.Path.Count);
                WriteInt(unit.Path.Next);
                WriteLong(unit.Path.RepathAtTick);
                WriteInt(unit.Path.NavRevision);
                for (int i = 0; i < unit.Path.Count; i++) WriteVec2(unit.Path[i]);
                WriteStatuses(unit.Statuses);
                WriteStats(unit.Stats);
                WriteFloat(unit.Health);
                WriteInt(unit.Shields.Count);
                for (int i = 0; i < unit.Shields.Count; i++)
                {
                    WriteInt(unit.Shields.SourceAt(i).Value);
                    WriteFloat(unit.Shields.AmountAt(i));
                    WriteLong(unit.Shields.ExpiresAt(i));
                }
            }

            WriteScore(world.Score);
            WriteInt(world.Knights.Count);
            for (int k = 0; k < world.Knights.Count; k++)
            {
                Structures.KnightState knight = world.Knights[k];
                WriteInt(knight.Unit.Index);
                WriteInt(knight.Unit.Generation);
                WriteLong(knight.NextSpawnTick);
            }
            WriteInt(world.Camps.Count);
            for (int c = 0; c < world.Camps.Count; c++)
            {
                Jungle.CampState camp = world.Camps[c];
                WriteInt(camp.IdHash);
                WriteLong(camp.NextSpawnTick);
                WriteInt(camp.Kind * 2 + (camp.IsElder ? 1 : 0));
                for (int k = 0; k < camp.Kinds; k++) WriteInt(camp.Came(k));
                for (int m = 0; m < camp.Members.Length; m++)
                {
                    WriteInt(camp.Members[m].Index);
                    WriteInt(camp.Members[m].Generation);
                }
            }
            Objectives.CrownState? crown = world.Crown;
            WriteInt(crown == null ? -1 : (int)crown.Status);
            if (crown != null)
            {
                WriteVec2(crown.Position);
                WriteInt(crown.Carrier.Index);
                WriteInt(crown.Carrier.Generation);
                WriteInt((int)crown.Holder);
            }
            Vision.VisionSources lanterns = world.Lanterns;
            for (int l = 0; l < lanterns.Capacity; l++)
            {
                if (!lanterns.IsActive(l)) continue;
                WriteInt(l);
                WriteInt((int)lanterns.TeamAt(l));
                WriteVec2(lanterns.CentreAt(l));
                WriteFloat(lanterns.RadiusAt(l));
                WriteLong(lanterns.ExpiresAt(l));
            }
            Terrain.TerrainWalls walls = world.Terrain;
            for (int w = 0; w < walls.Capacity; w++)
            {
                if (!walls.IsActive(w)) continue;
                WriteInt(w);
                WriteLong(walls.ExpiresAt(w));
                WriteInt(walls.IsCloth(w) ? 1 + (int)walls.TeamAt(w) : 0);
                for (int k = 0; k < 4; k++) WriteVec2(walls.Corner(w, k));
            }
            WriteProjectiles(world.Projectiles);
            WriteAreas(world.Areas);
        }

        private void WriteOrder(in UnitOrder order)
        {
            WriteInt((int)order.Type);
            WriteVec2(order.Point);
            WriteInt(order.Target.Index);
            WriteInt(order.Target.Generation);
            WriteInt(order.Slot);
        }

        private void WriteScore(Scoring.MatchScore score)
        {
            WriteInt(score.SeatCount);
            for (int s = 0; s < score.SeatCount; s++)
            {
                WriteInt(score.UnitAt(s).Index); // its team is the unit's
                WriteInt(score.UnitAt(s).Generation);
                WriteInt(score.Kills(s));
                WriteInt(score.Deaths(s));
                WriteInt(score.Assists(s));
                for (int r = 0; r < Items.Inventory.Slots; r++) WriteInt(score.Shown(s, r)?.Index ?? -1);
                for (int on = 0; on < score.SeatCount; on++) WriteLong(score.ActedAt(s, on));
            }
            WriteInt(score.FallCount);
            for (int f = 0; f < score.RecentFalls; f++)
            {
                Scoring.Fall fall = score.Recent(f);
                WriteLong(fall.Tick);
                WriteInt(fall.Victim);
                WriteInt(fall.Killer);
                WriteInt(fall.Assists);
            }
        }

        // Effect lists are immutable ability data and cannot be hashed by content; their length stands in for them.
        private void WriteProjectiles(ProjectilePool projectiles)
        {
            WriteInt(projectiles.Count);
            foreach (Projectile p in projectiles)
            {
                WriteInt(p.JustSpawned ? 1 : 0);
                WriteInt((int)p.Kind);
                WriteInt(p.Source.Index);
                WriteInt(p.Source.Generation);
                WriteInt((int)p.Team);
                WriteVec2(p.Position);
                WriteFloat(p.Speed);
                WriteInt(p.Target.Index);
                WriteInt(p.Target.Generation);
                WriteInt((int)p.DamageType);
                WriteFloat(p.Amount);
                WriteInt(p.Springs * 4 + (p.Bursts ? 2 : 0) + (p.HasSprung ? 1 : 0));
                WriteVec2(p.Direction);
                WriteFloat(p.RangeLeft);
                WriteFloat(p.Width);
                WriteFloat(p.Leap);
                WriteInt(p.Returns ? 1 : 0);
                WriteInt(p.HitsLeft);
                WriteInt((int)p.Affects);
                WriteInt(p.Rank);
                WriteFloat(p.Strength);
                WriteInt(p.OnHit.Length);
                WriteInt(p.HitCount);
                for (int i = 0; i < p.HitCount; i++)
                {
                    WriteInt(p.HitAt(i).Index);
                    WriteInt(p.HitAt(i).Generation);
                }
            }
        }

        private void WriteAreas(AreaPool areas)
        {
            WriteInt(areas.Count);
            foreach (GroundArea a in areas)
            {
                WriteInt(a.Source.Index);
                WriteInt(a.Source.Generation);
                WriteInt((int)a.Team);
                WriteVec2(a.Center);
                WriteFloat(a.Radius);
                WriteInt((int)a.Affects);
                WriteInt(a.Rank);
                WriteLong(a.NextPulseTick);
                WriteLong(a.IntervalTicks);
                WriteLong(a.EndTick);
                WriteInt(a.OnPulse.Length);
                WriteInt(a.GlyphKind);
                WriteFloat(a.TrampleRadius);
                WriteInt((a.IsContested ? 1 : 0) + (a.IsDark ? 2 : 0));
            }
        }

        private void WriteStatuses(StatusList statuses)
        {
            WriteInt(statuses.Count);
            for (int i = 0; i < statuses.Count; i++)
            {
                StatusInstance s = statuses.At(i);
                WriteInt((int)s.Kind);
                WriteInt(s.Source.Value);
                WriteInt(s.Caster.Index);
                WriteInt(s.Caster.Generation);
                WriteLong(s.ExpiresAt);
                WriteFloat(s.Magnitude);
                WriteInt((int)s.DamageType);
                WriteLong(s.IntervalTicks);
                WriteLong(s.NextPulseTick);
            }
        }

        private void WriteStats(UnitStats stats)
        {
            WriteInt(stats.Level);
            for (int s = 0; s < UnitStats.StatCount; s++)
            {
                WriteFloat(stats.GetBase((StatId)s));
                WriteFloat(stats.GetPerLevel((StatId)s));
            }
            WriteInt(stats.ModifierCount);
            for (int i = 0; i < stats.ModifierCount; i++)
            {
                StatModifier m = stats.GetModifier(i);
                WriteInt((int)m.Stat);
                WriteInt((int)m.Kind);
                WriteFloat(m.Value);
                WriteInt(m.Source.Value);
            }
        }

        private void WriteVec2(Vec2 v)
        {
            WriteFloat(v.X);
            WriteFloat(v.Y);
        }

        // Floats are hashed by their exact bits, so even the smallest drift is caught.
        private void WriteFloat(float value) => WriteInt(BitConverter.SingleToInt32Bits(value));

        private System.Action<long>? _tell;

        private void WriteInt(int value)
        {
            Ensure(4);
            BinaryPrimitives.WriteInt32LittleEndian(new Span<byte>(_buffer, _length, 4), value);
            _length += 4;
        }

        private void WriteLong(long value) => WriteULong(unchecked((ulong)value));

        private void WriteULong(ulong value)
        {
            Ensure(8);
            BinaryPrimitives.WriteUInt64LittleEndian(new Span<byte>(_buffer, _length, 8), value);
            _length += 8;
        }

        private void Ensure(int bytes)
        {
            if (_length + bytes <= _buffer.Length) return;
            Array.Resize(ref _buffer, Math.Max(_buffer.Length * 2, _length + bytes));
        }
    }
}
