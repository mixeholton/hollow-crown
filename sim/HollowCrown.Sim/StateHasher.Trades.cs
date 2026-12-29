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
    /// <summary>The part of the state that single Claimants brought with them.</summary>
    public sealed partial class StateHasher
    {
        /// <summary>Plates, blade, wound and tub.</summary>
        private void WriteTrades(Unit unit)
        {
            WriteInt(unit.Plates.Most);
            if (unit.Plates.Most > 0)
            {
                WriteLong(unit.Plates.Every);
                WriteInt(unit.Plates.Count);
                WriteLong(unit.Plates.NextAt);
                WriteInt(unit.Plates.BrokenBy.Index);
                WriteInt(unit.Plates.BrokenBy.Generation);
                WriteLong(unit.Plates.BrokenUntil);
            }
            WriteFloat(unit.Blade.Edge.Bonus);
            if (unit.Blade.Edge.IsAny)
            {
                WriteInt(unit.Blade.Edge.Blows);
                WriteLong(unit.Blade.Edge.AfterTicks);
                WriteLong(unit.Blade.Edge.GrindTicks);
                WriteFloat(unit.Blade.Share);
                WriteLong(unit.Blade.LastBlowAt);
                WriteLong(unit.Blade.HeldUntil);
            }
            WriteLong(unit.Wound.ClosesAt);
            if (unit.Wound.IsOpen)
            {
                WriteInt(unit.Wound.By.Index);
                WriteInt(unit.Wound.By.Generation);
                WriteFloat(unit.Wound.PerMetre);
                WriteLong(unit.Wound.Lasts);
                WriteFloat(unit.Wound.Walked);
                WriteVec2(unit.Wound.LastPlace);
            }
            WriteInt(unit.Tub.Count);
            if (unit.Tub.Count == 0) return;
            WriteLong(unit.Tub.ColdAt);
            for (int i = 0; i < unit.Tub.Count; i++)
            {
                Dirt d = unit.Tub[i];
                WriteInt((int)d.Kind);
                WriteFloat(d.Magnitude);
                WriteLong(d.Ticks);
                WriteInt((int)d.DamageType);
                WriteLong(d.Interval);
            }
        }

        /// <summary>What Osric, Wilmot, Isolde, Fulk and Agnes brought with them.</summary>
        private void WriteGuilds(Unit unit)
        {
            WriteInt(unit.Heat.Rule.Most);
            if (unit.Heat.Rule.Most > 0)
            {
                WriteLong(unit.Heat.Rule.AfterTicks);
                WriteInt(unit.Heat.Count);
                WriteLong(unit.Heat.LastAt);
            }
            WriteLong(unit.Thread.Until);
            if (unit.Thread.IsTied)
            {
                WriteInt(unit.Thread.Other.Index);
                WriteInt(unit.Thread.Other.Generation);
                WriteInt(unit.Thread.Weaver.Index);
                WriteInt(unit.Thread.Weaver.Generation);
                WriteFloat(unit.Thread.Share);
                WriteFloat(unit.Thread.Snap);
                WriteLong(unit.Thread.Lasts);
            }
            WriteLong(unit.Swarm.Until);
            if (unit.Swarm.IsActive)
            {
                WriteInt(unit.Swarm.Rank);
                WriteInt(unit.Swarm.Beekeeper.Index);
                WriteInt(unit.Swarm.Beekeeper.Generation);
                WriteLong(unit.Swarm.Lasts);
                WriteLong(unit.Swarm.NextAt);
                WriteLong(unit.Swarm.Answered);
            }
            if (unit.Burial.Rule != null) WriteLong(unit.Burial.NextAt);
        }

        /// <summary>What Cuthbert, Dunstan, Cecily and Tamsin brought with them.</summary>
        private void WriteCrafts(Unit unit)
        {
            WriteFloat(unit.Cask.Share);
            if (unit.Cask.Share > 0f)
            {
                WriteLong(unit.Cask.LastsTicks);
                WriteFloat(unit.Cask.WideShare);
                WriteLong(unit.Cask.WideUntil);
                WriteFloat(unit.Cask.Pool);
                WriteFloat(unit.Cask.PerDrip);
                WriteLong(unit.Cask.NextAt);
                WriteInt(unit.Cask.By.Index);
                WriteInt(unit.Cask.By.Generation);
            }
            WriteLong(unit.Furrow.LastAt);
            if (unit.Furrow.LastAt > 0)
            {
                WriteLong(unit.Furrow.NextAt);
                WriteInt(unit.Furrow.By.Index);
                WriteInt(unit.Furrow.By.Generation);
            }
            WriteInt((int)unit.Chord.First + 4 * (int)unit.Chord.Second + 16 * (int)unit.Chord.Third);
            WriteFloat(unit.Spring.Share);
            if (unit.Spring.Share > 0f)
            {
                WriteFloat(unit.Spring.Reach);
                WriteInt(unit.Spring.Most);
                WriteFloat(unit.Spring.MoreShare);
                WriteLong(unit.Spring.MoreUntil);
            }
        }

        /// <summary>What Godwin, Hedda, Ambrose and Gisela brought with them.</summary>
        private void WriteCallings(Unit unit)
        {
            WriteInt(unit.Chain.IsOn ? 1 : 0);
            if (unit.Chain.IsOn)
            {
                WriteInt(unit.Chain.Keeper.Index);
                WriteInt(unit.Chain.Keeper.Generation);
                WriteFloat(unit.Chain.Length);
                WriteFloat(unit.Chain.Slack);
                WriteLong(unit.Chain.Until);
                WriteLong(unit.Chain.NextAt);
                WriteLong(unit.Chain.EveryTicks);
                WriteInt(unit.Chain.Rank);
            }
            WriteInt((int)unit.Pelts.Carried + (unit.Pelts.Rule != null ? 8 : 0) + (unit.LeansRight ? 16 : 0));
            WriteFloat(unit.Usury.Share);
            WriteFloat(unit.LentOut);
            WriteFloat(unit.Debt.Owed);
            if (unit.Debt.IsOwed)
            {
                WriteInt(unit.Debt.Lender.Index);
                WriteInt(unit.Debt.Lender.Generation);
                WriteLong(unit.Debt.LapsesAt);
                WriteLong(unit.Debt.InterestAt);
            }
        }

        private void WritePractice(Setup.PracticeGround practice)
        {
            WriteInt((practice.NoCooldowns ? 1 : 0) + (practice.HasLevies ? 2 : 0));
            for (int seat = 0; seat < 2 * Setup.PracticeGround.TeamSize; seat++)
            {
                practice.Read(seat, out bool plays, out Core.Vec2 spot, out Core.Vec2 at, out float health, out long changedAt);
                WriteInt(plays ? 1 : 0);
                WriteFloat(spot.X);
                WriteFloat(spot.Y);
                WriteFloat(at.X);
                WriteFloat(at.Y);
                WriteFloat(health);
                WriteLong(changedAt);
            }
        }

        /// <summary>What Ingram, Tibb and Alard brought with them.</summary>
        private void WriteHabits(Unit unit)
        {
            WriteInt(unit.Post.Rule.Most);
            if (unit.Post.Rule.IsAny)
            {
                WriteFloat(unit.Post.Place.X);
                WriteFloat(unit.Post.Place.Y);
                WriteInt(unit.Post.Watches);
                WriteLong(unit.Post.Since);
            }
            WriteLong(unit.Round.Sooner);
            if (unit.Round.Sooner > 0)
            {
                WriteInt(unit.Round.Last.Index);
                WriteInt(unit.Round.Last.Generation);
                WriteLong(unit.Round.ForgottenAt);
                WriteLong(unit.Round.ExpressUntil);
            }
            WriteTricks(unit);
            WriteLong(unit.Tide.Rule.Ticks);
            if (!unit.Tide.Rule.IsAny) return;
            WriteInt(unit.Tide.IsFlood ? 1 : 0);
            WriteLong(unit.Tide.TurnsAt);
            WriteInt(unit.Tide.Source.Value);
        }

        /// <summary>What Fitch, Florian, Mags, Capel and the Duke brought with them.</summary>
        private void WriteTricks(Unit unit)
        {
            WriteInt((unit.Load.Rule != null ? 1 : 0) + (unit.Beat.Rule != null ? 2 : 0) + (unit.Echo.Rule.IsAny ? 4 : 0) + (unit.Burden.Rule.IsAny ? 8 : 0) + (unit.Gang.IsAny ? 16 : 0));
            WriteLong(unit.CoatUntil);
            if (unit.Load.Rule != null)
            {
                WriteInt(unit.Load.Left);
                WriteLong(unit.Load.LoadedAt);
                WriteLong(unit.Load.LastShotAt);
                WriteLong(unit.Load.FreeUntil);
            }
            if (unit.Beat.Rule != null)
            {
                WriteInt(unit.Beat.Row * 2 + (unit.Beat.InStep ? 1 : 0));
                WriteLong(unit.Beat.LastAt);
                WriteLong(unit.Beat.MusicUntil);
            }
            if (unit.Echo.Rule.IsAny) WriteEcho(unit.Echo);
            if (!unit.Burden.Rule.IsAny) return;
            WriteInt(unit.Burden.Count);
            WriteLong(unit.Burden.DroppedAt);
            for (int i = 0; i < unit.Burden.Count; i++)
            {
                BurdenState.Load load = unit.Burden.At(i);
                WriteInt((int)load.Kind);
                WriteFloat(load.Magnitude);
                WriteLong(load.Ticks);
                WriteLong(load.Interval);
                WriteInt((int)load.DamageType);
                WriteInt(load.OnHim.Value);
            }
        }

        private void WriteEcho(EchoState echo)
        {
            WriteInt(echo.Bird.Index);
            WriteInt(echo.Bird.Generation);
            WriteLong(echo.BirdUntil);
            WriteLong(echo.ScaredUntil);
            for (int slot = 0; slot < EchoState.Room; slot++)
            {
                EchoState.Heard heard = echo.At(slot);
                WriteLong(heard.At);
                if (heard.At == 0) continue;
                WriteInt(heard.Rank);
                WriteFloat(heard.Point.X);
                WriteFloat(heard.Point.Y);
            }
        }

        /// <summary>What Hugh, Nell, Osmund and Mabel brought with them.</summary>
        private void WriteWays(Unit unit)
        {
            WriteFloat(unit.Roll.Rule.Most);
            if (unit.Roll.Rule.IsAny)
            {
                WriteFloat(unit.Roll.Metres);
                WriteFloat(unit.Roll.Heading.X);
                WriteFloat(unit.Roll.Heading.Y);
                WriteFloat(unit.Roll.LastAt.X);
                WriteFloat(unit.Roll.LastAt.Y);
                WriteLong(unit.Roll.LastMovedAt);
                WriteLong(unit.Roll.GreasedUntil);
                WriteLong(unit.Roll.KeepsUntil);
            }
            WriteHabits(unit);
            WriteFloat(unit.Backs + (unit.Snares?.Held ?? 0f));
            WriteLong(unit.Taper.Until);
            if (!unit.Taper.IsLit) return;
            WriteInt(unit.Taper.Chandler.Index);
            WriteInt(unit.Taper.Chandler.Generation);
            WriteFloat(unit.Taper.Amount);
            WriteFloat(unit.Taper.Effect!.Grow);
            WriteInt(unit.Taper.Effect.Windproof ? 1 : 0);
            WriteLong(unit.Taper.LitAt);
            WriteInt(unit.Taper.Burnt);
        }
    }
}
