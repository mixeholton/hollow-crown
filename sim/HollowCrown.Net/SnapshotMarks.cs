using System;
using HollowCrown.Sim;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Stats;
using HollowCrown.Sim.Units;

namespace HollowCrown.Net
{
    /// <summary>What an ability or a passive has left on a unit, that somebody must reckon with later.</summary>
    public enum MarkKind : byte
    {
        /// <summary>Ysolt's: the percent of the foretold loss already lost, until it runs out.</summary>
        Prophecy,
        /// <summary>Lambert's: when the hour strikes it is thrown back to <see cref="MarkView.Place"/>.</summary>
        Hour,
        /// <summary>Aldous's: splashes of as many as there can be, until all of it heals.</summary>
        Acid,
        /// <summary>Ilse's threads, until they snap.</summary>
        Threads,
        /// <summary>Wat's blows on it, of the row, until he forgets them.</summary>
        Blows,
        /// <summary>Mordaunt's: percent of the health it has; at 100 he can execute it.</summary>
        Sentence,
        /// <summary>Sir Grael has sworn to stay by this enemy.</summary>
        Advance,
        /// <summary>Sir Grael has sworn to stay by this friend.</summary>
        Guard,
        /// <summary>Mother Wren's: on both who are bound.</summary>
        Vow,
        /// <summary>Tobias's own bell: percent of what it can hold.</summary>
        Bell,
        /// <summary>Linnet's own: the other team has not had its eyes on her. Told to her team only.</summary>
        Unseen,
        /// <summary>Hob's own: plates of clay left of as many as he wears; none is told too, he is bare then.</summary>
        Plates,
        /// <summary>Rolf's cut: with every metre walked it opens, until it closes.</summary>
        Wound,
        /// <summary>Rafe's own, unless it is sharp: tenths of the edge left.</summary>
        Edge,
        /// <summary>Joan's own: ills in the tub, of as many as it holds, until it goes cold.</summary>
        Tub,
        /// <summary>Osric's own: how hot his iron is, of as hot as it gets; not told while it is cold.</summary>
        Heat,
        /// <summary>Isolde's thread, until it is gone: to <see cref="MarkView.Other"/>, if that one is seen too.</summary>
        Tied,
        /// <summary>Agnes's bees are with it, until they leave.</summary>
        Bees,
        /// <summary>Cuthbert's own: what is still to drip out of his cask, in percent of <see cref="CaskFull"/> of his health.</summary>
        Cask,
        /// <summary>Cecily's own: how many of the notes she last played are of each kind, of three.</summary>
        LowNotes,
        MiddleNotes,
        HighNotes,
        /// <summary>Godwin's chain, until it is gone: to <see cref="MarkView.Other"/>, its keeper, if he is seen too.</summary>
        Chained,
        /// <summary>Griselda's doll, until it falls apart: of <see cref="MarkView.Other"/>, if that one is seen too.</summary>
        Likeness,
        /// <summary>Hedda's own: the skin she carries.</summary>
        WolfPelt,
        StonePelt,
        RavenPelt,
        BoarPelt,
        /// <summary>What it owes Ambrose, in percent of the most he lends, until it is written off.</summary>
        Debt,
        /// <summary>Ambrose's own: the same of whoever owes him most.</summary>
        Ledger,
        /// <summary>It is tipsy, until it is sober: to which side its next aim goes wrong.</summary>
        LeansLeft,
        LeansRight,
        /// <summary>Hugh's own: whole metres run straight on, of as many as count; not told below one.</summary>
        Roll,
        /// <summary>Mabel's candle on it, until it has burnt down; a Claimant's blow puts the first kind out.</summary>
        Taper,
        WindproofTaper,
        /// <summary>Ingram's own: watches kept at his post, of as many as count; not told before the first.</summary>
        Post,
        /// <summary>The one Tibb has been to last, until that is forgotten; not while every blow of his counts.</summary>
        Visited,
        /// <summary>Alard's own, until it turns: he reaches further, or he strikes quicker.</summary>
        Flood,
        Ebb,
        /// <summary>Fitch's own: shots left in his tubes, of as many as they hold; the last bursts.</summary>
        Shots,
        /// <summary>Fitch's own, until he has loaded; and until he must count his shots again.</summary>
        Loading,
        Fireworks,
        /// <summary>Florian's own: danced in step in a row, of as many as make a flourish; not told before the first.</summary>
        Steps,
        /// <summary>Florian's own, until the music stops.</summary>
        Music,
        /// <summary>Mags's own, until her magpie talks again.</summary>
        Scared,
        /// <summary>Capel's own: what he bears, of as much as he can, until he drops it.</summary>
        Burden,
        /// <summary>The Duke's own, until all three tumble out of it.</summary>
        Coat,
        /// <summary>What it holds heals it, for it was nearly down (<see cref="Sim.Items.Healing"/>).</summary>
        Rally,
        /// <summary>All healing gives it less, for a harm it has had (<see cref="Sim.Items.Festering"/>).</summary>
        Festering,
    }

    /// <summary>One mark on one unit of the snapshot.</summary>
    public struct MarkView
    {
        public UnitId Unit;
        public MarkKind Kind;
        /// <summary>How much there is, and of how much; for what only runs out, 0 and the ticks it lasts from the start.</summary>
        public int Amount, Of;
        /// <summary>The tick on which it is over; 0 if it does not say.</summary>
        public uint Until;
        /// <summary>An <see cref="MarkKind.Hour"/>'s only: where to.</summary>
        public Vec2 Place;
        /// <summary>Only of a kind that <see cref="Snapshot.Leads"/>: to whom; none if the team does not see that one.</summary>
        public UnitId Other;
    }

    /// <summary>
    /// The marks (protocol 23): on the team's own, and on the others it sees. Sent whole when any has changed: they are
    /// few, and each says when it is over, so one that only waits costs nothing.
    /// </summary>
    public sealed partial class Snapshot
    {
        public const int MaxMarks = 63;
        private const int LastMark = (int)MarkKind.Festering;
        /// <summary>So much of his max health in the cask counts as full.</summary>
        public const float CaskFull = 0.3f;

        /// <summary>Whether marks of this kind say who is at the other end.</summary>
        public static bool Leads(MarkKind kind) => kind == MarkKind.Tied || kind == MarkKind.Chained || kind == MarkKind.Likeness;

        private readonly MarkView[] _marks = new MarkView[MaxMarks];
        private int _readMarkCount;

        public int MarkCount { get; private set; }
        public ref readonly MarkView Mark(int index)
        {
            if ((uint)index >= (uint)MarkCount) throw new ArgumentOutOfRangeException(nameof(index));
            return ref _marks[index];
        }

        private void CaptureMarks(World world, TeamId team)
        {
            MarkCount = 0;
            foreach (Unit slot in world.Units)
            {
                Unit u = slot.AsMeantBy(team); // in the order of the ids it is told
                if (u.IsDead) continue;
                if (Told(world, team, u)) Borne(world, team, u);
                if (u.Oath.IsActive && world.Units.TryGet(u.Oath.SwornTo, out Unit? sworn) && Told(world, team, sworn))
                    Mark(sworn, sworn.Team == u.Team ? MarkKind.Guard : MarkKind.Advance, 0, SimInfo.SecondsToTicks(u.Oath.Effect!.Duration.At(u.Oath.Rank)), u.Oath.ExpiresAt);
                RoundState round = u.Round;
                if (round.ForgottenAt > world.Tick && world.Tick >= round.ExpressUntil && world.Units.TryGet(round.Last, out Unit? visited) && !visited.IsDead && Told(world, team, visited))
                    Mark(visited, MarkKind.Visited, 0, RoundState.ForgetsTicks, round.ForgottenAt);
                BlowState blows = u.Blows;
                if (blows.Rota is { SameTarget: true } && blows.Next > 0 && world.Units.TryGet(blows.Target, out Unit? struck) && !struck.IsDead && Told(world, team, struck))
                    Mark(struck, MarkKind.Blows, blows.Next, blows.Rota.Blows.Length, blows.ForgottenAt);
            }
        }

        private static bool Told(World world, TeamId team, Unit u) => u.Team == team || world.CanSee(team, u);

        /// <summary>What the unit itself bears.</summary>
        private void Borne(World world, TeamId team, Unit u)
        {
            if (u.Prophecy.IsActive) Mark(u, MarkKind.Prophecy, Percent(u.Prophecy.Lost, u.Prophecy.Owed), 100, u.Prophecy.ExpiresAt);
            if (u.Hour.IsActive)
            {
                Mark(u, MarkKind.Hour, 0, SimInfo.SecondsToTicks(u.Hour.Effect!.Seconds.At(u.Hour.Rank)), u.Hour.StrikesAt);
                _marks[MarkCount - 1].Place = Quantize.Point(u.Hour.Place);
            }
            if (u.Corrosion.Splashes > 0) Mark(u, MarkKind.Acid, u.Corrosion.Splashes, u.Corrosion.Most, u.Corrosion.HealsAtTick);
            if (u.Tethers > 0 && world.Units.TryGet(u.TetheredBy, out Unit? huntress)) Mark(u, MarkKind.Threads, u.Tethers, Math.Max(u.Tethers, huntress.TetherLimit), u.TetheredUntilTick);
            if (u.Sentence > 0f) Mark(u, MarkKind.Sentence, Percent(u.Sentence, u.Health), 100, 0);
            if (u.Vow.IsActive) Mark(u, MarkKind.Vow, 0, SimInfo.SecondsToTicks(u.Vow.Effect!.Duration.At(u.Vow.Rank)), u.Vow.ExpiresAt);
            if (u.Peal.Stored > 0f) Mark(u, MarkKind.Bell, Percent(u.Peal.Stored, u.Peal.Cap * u.MaxHealth), 100, 0);
            if (u.Plates.Most > 0) Mark(u, MarkKind.Plates, u.Plates.Count, u.Plates.Most, 0);
            if (u.Wound.IsOpen) Mark(u, MarkKind.Wound, 0, u.Wound.Lasts, u.Wound.ClosesAt);
            if (u.Blade.Edge.Bonus > 0f && u.Blade.Share < 1f) Mark(u, MarkKind.Edge, Math.Min(9, (int)(u.Blade.Share * 10f)), 10, 0);
            if (u.Tub.Count > 0) Mark(u, MarkKind.Tub, u.Tub.Count, TubState.Room, u.Tub.ColdAt);
            if (u.Heat.Count > 0) Mark(u, MarkKind.Heat, u.Heat.Count, u.Heat.Rule.Most, 0);
            if (u.Thread.IsTied) Lead(world, team, u, u.Summon.Kind == Sim.Summons.SummonKind.Doll ? MarkKind.Likeness : MarkKind.Tied, u.Thread.Lasts, u.Thread.Until, u.Thread.LivingOther);
            if (u.Chain.IsOn && world.Units.TryGet(u.Chain.Keeper, out Unit? keeper)) Lead(world, team, u, MarkKind.Chained, u.Chain.Lasts, u.Chain.Until, keeper);
            if (u.Pelts.Rule != null && u.Pelts.Carried != Pelt.Homespun) Mark(u, MarkKind.WolfPelt + (u.Pelts.Carried - Pelt.Wolf), 0, 0, 0);
            if (u.Debt.IsOwed && world.Units.TryGet(u.Debt.Lender, out Unit? lender)) Mark(u, MarkKind.Debt, Percent(u.Debt.Owed, lender.Usury.Limit(lender.Stats.Level)), 100, u.Debt.LapsesAt);
            if (u.LentOut > 0f) Mark(u, MarkKind.Ledger, Percent(u.LentOut, u.Usury.Limit(u.Stats.Level)), 100, 0);
            long sober = SoberAt(u, world.Tick);
            if (sober > 0) Mark(u, u.LeansRight ? MarkKind.LeansRight : MarkKind.LeansLeft, 0, 0, sober);
            if (u.Roll.Metres >= 1f) Mark(u, MarkKind.Roll, (int)u.Roll.Metres, (long)u.Roll.Rule.Most, 0);
            if (u.Post.Watches > 0) Mark(u, MarkKind.Post, u.Post.Watches, u.Post.Rule.Most, 0);
            if (u.Tide.TurnsAt > 0) Mark(u, u.Tide.IsFlood ? MarkKind.Flood : MarkKind.Ebb, 0, u.Tide.Rule.Ticks, u.Tide.TurnsAt);
            BorneOfTheTenth(world, u);
            if (u.Taper.IsLit) Mark(u, u.Taper.Effect!.Windproof ? MarkKind.WindproofTaper : MarkKind.Taper, 0, u.Taper.Until - u.Taper.LitAt, u.Taper.Until);
            if (u.Cask.Pool > 0f) Mark(u, MarkKind.Cask, Percent(u.Cask.Pool, CaskFull * u.MaxHealth), 100, 0);
            for (OrganNote note = OrganNote.Low; note <= OrganNote.High; note++)
                if (u.Chord.Of(note) > 0) Mark(u, MarkKind.LowNotes + (note - OrganNote.Low), u.Chord.Of(note), ChordState.Room, 0);
            if (u.Swarm.IsActive) Mark(u, MarkKind.Bees, 0, u.Swarm.Lasts, u.Swarm.Until);
            if (u.Team == team && u.Role == UnitRole.Claimant && LurksUnseen(world, u)) Mark(u, MarkKind.Unseen, 0, 0, 0);
        }

        private void BorneOfTheTenth(World world, Unit u)
        {
            LoadState load = u.Load;
            if (load.Rule != null)
            {
                if (load.FreeUntil > world.Tick) Mark(u, MarkKind.Fireworks, 0, load.FreeLasts, load.FreeUntil);
                else if (load.IsLoading(world.Tick)) Mark(u, MarkKind.Loading, 0, load.Rule.Ticks, load.LoadedAt);
                else Mark(u, MarkKind.Shots, load.Left, load.Rule.Shots, 0);
            }
            BeatState beat = u.Beat;
            if (beat.Rule != null && beat.Row > 0 && !beat.IsForgotten(world.Tick)) Mark(u, MarkKind.Steps, beat.Row, beat.Rule.Row, beat.ForgottenAt);
            if (beat.MusicUntil > world.Tick) Mark(u, MarkKind.Music, 0, beat.MusicLasts, beat.MusicUntil);
            if (u.Echo.ScaredUntil > world.Tick) Mark(u, MarkKind.Scared, 0, u.Echo.Rule.ScaredTicks, u.Echo.ScaredUntil);
            if (u.Burden.Count > 0) Mark(u, MarkKind.Burden, u.Burden.Count, BurdenState.Room, u.Burden.DroppedAt);
            if (u.CoatUntil > world.Tick) Mark(u, MarkKind.Coat, 0, u.CoatLasts, u.CoatUntil);
            if (u.Regalia.RallyUntil > world.Tick && !u.IsOther) Mark(u, MarkKind.Rally, 0, Sim.Items.Healing.RallyTicks, u.Regalia.RallyUntil);
            if (u.Fester.Until > world.Tick && !u.IsOther) Mark(u, MarkKind.Festering, 0, Sim.Items.Festering.Ticks, Stepped(u.Fester.Until));
        }

        /// <summary>Told in half seconds, the later one: every blow puts it off anew, and all marks are sent again whenever one changes.</summary>
        private static long Stepped(long until) => (until + FesterStep - 1) / FesterStep * FesterStep;
        private const int FesterStep = SimInfo.TicksPerSecond / 2;

        private void Lead(World world, TeamId team, Unit u, MarkKind kind, long lasts, long until, Unit? other)
        {
            int before = MarkCount;
            Mark(u, kind, 0, lasts, until);
            if (MarkCount > before && other != null && Told(world, team, other)) _marks[before].Other = other.IdFor(team);
        }

        /// <summary>The tick from which it aims straight again; 0 if it does already.</summary>
        private static long SoberAt(Unit u, long tick)
        {
            long until = 0;
            for (int i = 0; i < u.Statuses.Count; i++)
                if (u.Statuses.At(i) is { Kind: Sim.Statuses.StatusKind.Tipsy } s && s.ExpiresAt > tick) until = Math.Max(until, s.ExpiresAt);
            return until;
        }

        /// <summary>Some of it is never 0, and all of it, 100, is only what is all of it.</summary>
        private static int Percent(float part, float whole) => part >= whole ? 100 : Math.Max(1, Math.Min(99, (int)(100f * part / whole)));

        private static bool LurksUnseen(World world, Unit u)
        {
            for (int slot = 0; slot < AbilitySlots.Count; slot++)
            {
                if (u.Abilities[slot].Definition is not { } ability || !u.Abilities[slot].IsLearned) continue;
                for (int i = 0; i < ability.Effects.Count; i++)
                    if (ability.Effects[i] is UnseenEffect e) return UnseenEffect.IsUnseen(world, u, e.Seconds.At(u.Abilities[slot].Rank));
            }
            return false;
        }

        private void Mark(Unit u, MarkKind kind, int amount, long of, long until)
        {
            if (MarkCount == MaxMarks || (until != 0 && until <= Tick)) return; // over already, only not cleared yet
            _marks[MarkCount++] = new MarkView { Unit = u.IdFor(Team), Kind = kind, Amount = amount, Of = (int)of, Until = (uint)until };
        }

        private void WriteMarks(BitWriter w)
        {
            w.WriteVarBits((uint)MarkCount, GapBits);
            for (int i = 0; i < MarkCount; i++)
            {
                ref readonly MarkView m = ref _marks[i];
                WriteId(w, m.Unit);
                w.WriteRanged((int)m.Kind, 0, LastMark);
                w.WriteVarBits((uint)m.Amount, GapBits);
                w.WriteVarBits((uint)m.Of, GapBits);
                w.WriteBool(m.Until != 0);
                if (m.Until != 0) w.WriteVarBits(m.Until - Tick, GapBits);
                if (m.Kind == MarkKind.Hour) WritePoint(w, m.Place);
                if (Leads(m.Kind)) WriteOptionalId(w, m.Other);
            }
        }

        private bool ReadMarks(BitReader r, uint tick)
        {
            uint count = r.ReadVarBits(GapBits);
            if (r.IsBad || count > MaxMarks) return false;
            _readMarkCount = (int)count;
            for (int i = 0; i < _readMarkCount; i++)
            {
                var m = new MarkView { Unit = ReadId(r), Kind = (MarkKind)r.ReadRanged(0, LastMark) };
                uint amount = r.ReadVarBits(GapBits), of = r.ReadVarBits(GapBits);
                if (r.IsBad || amount > of || of > int.MaxValue) return false;
                (m.Amount, m.Of) = ((int)amount, (int)of);
                if (r.ReadBool())
                {
                    uint left = r.ReadVarBits(GapBits);
                    if (left == 0 || left > uint.MaxValue - tick) return false;
                    m.Until = tick + left;
                }
                if (m.Kind == MarkKind.Hour) m.Place = ReadPoint(r);
                if (Leads(m.Kind)) m.Other = ReadOptionalId(r);
                _marks[i] = m;
            }
            return !r.IsBad;
        }

        private bool SameMarks(Snapshot other)
        {
            if (MarkCount != other.MarkCount) return false;
            for (int i = 0; i < MarkCount; i++)
            {
                ref readonly MarkView a = ref _marks[i], b = ref other._marks[i];
                if (a.Unit != b.Unit || a.Kind != b.Kind || a.Amount != b.Amount || a.Of != b.Of || a.Until != b.Until || a.Place != b.Place || a.Other != b.Other) return false;
            }
            return true;
        }
    }
}
