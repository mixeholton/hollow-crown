using System;
using HollowCrown.Net;
using HollowCrown.Sim;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Scoring;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>The part of what is heard that is of no place: the player's own state, and what everybody is told.</summary>
    public sealed partial class SoundScene
    {
        /// <summary>Below this share of its health the player hears its heart, and below the second one faster.</summary>
        public const float HeartShare = 0.25f, RacingShare = 0.12f;

        private readonly RegaliaDefinition?[] _held = new RegaliaDefinition?[Inventory.Slots];
        private readonly int[] _ranks = new int[AbilitySlots.Count];
        private UnitId _me;
        private int _level, _gold, _falls;
        private bool _wasDead, _wasReady, _wasAimedAt, _wasDraught;
        private HudChannel _channel;
        private string? _said;
        private double _beatAt = double.NegativeInfinity;

        private void News(Snapshot newest, OwnHud hud, EventsHud events, bool quiet)
        {
            bool known = !quiet && hud.IsShown && hud.Id == _me;
            if (known)
            {
                Own(hud);
                Purse(hud);
            }
            if (!quiet) Kills(newest, hud.Id);
            string? said = events.Now.IsNone ? null : events.Now.Title;
            if (!quiet && said != null && !ReferenceEquals(said, _said))
                Flat(events.Now.Side == BarSide.Ally || events.Now.Side == BarSide.Own ? Cue.EventOurs : events.Now.Side == BarSide.Enemy ? Cue.EventTheirs : Cue.Event, SoundRank.EnemyUltimate);
            _said = said;
            _falls = newest.Score.FallCount;
            Remember(hud);
        }

        private void Own(OwnHud hud)
        {
            if (hud.Level > _level)
            {
                Flat(Cue.Level, SoundRank.Mine);
                Pleases(hud.Id);
            }
            if (!hud.IsDead && _wasDead) Flat(Cue.Return, SoundRank.Mine);
            if (IsReady(hud) && !_wasReady) Flat(Cue.Ready, SoundRank.Mine);
            if (!hud.AimedAtBy.IsNone && !_wasAimedAt) Flat(Cue.DangerAimed, SoundRank.Danger);
            if (hud.Channel != _channel)
            {
                if (hud.Channel == HudChannel.Recall) Flat(Cue.Recall, SoundRank.Mine);
                else if (hud.Channel == HudChannel.Claim) Flat(Cue.Claim, SoundRank.Mine);
                else if ((_channel == HudChannel.Recall || _channel == HudChannel.Passage) && _lastShare > 0.95f) Flat(Cue.Home, SoundRank.Mine);
            }
            if (hud.IsDead || hud.HealthShare > HeartShare || hud.HealthShare <= 0f) return;
            if ((_now - _beatAt) * SimInfo.SecondsPerTick < (hud.HealthShare > RacingShare ? 1.0 : 0.7)) return;
            _beatAt = _now;
            Flat(Cue.DangerHeart, SoundRank.Danger, hud.HealthShare > RacingShare ? 0.75f : 1f);
        }

        /// <summary>The ultimate is not on cooldown.</summary>
        private static bool IsReady(OwnHud hud) => hud.Ability(Ultimate).State != AbilityState.Cooling;
        private const int Ultimate = 3;
        private float _lastShare;

        private void Purse(OwnHud hud)
        {
            bool learned = false, bought = false, gone = false;
            for (int i = 0; i < _ranks.Length; i++)
            {
                if (hud.Ability(i).Rank <= _ranks[i]) continue;
                if (hud.Ability(i).Definition is { IsCarried: true }) bought = true;
                else learned = true;
            }
            for (int i = 0; i < _held.Length; i++)
            {
                if (hud.Regalia(i) == _held[i]) continue;
                if (hud.Regalia(i) != null) bought = true;
                else gone = true;
            }
            if (learned) Flat(Cue.Learn, SoundRank.Mine);
            if (hud.Draught != null && !_wasDraught) Flat(Cue.Drink, SoundRank.Mine);
            else if (bought && hud.Gold < _gold) Flat(Cue.Buy, SoundRank.Mine);
            else if (gone && hud.Gold > _gold) Flat(Cue.Sell, SoundRank.Mine);
        }

        private void Kills(Snapshot newest, UnitId own)
        {
            PublicScore score = newest.Score;
            int fresh = Math.Min(score.FallCount - _falls, score.RecentFalls);
            for (int i = score.RecentFalls - Math.Max(0, fresh); i < score.RecentFalls; i++)
            {
                ref readonly Fall f = ref score.Recent(i);
                ref readonly SeatView victim = ref score.Seat(f.Victim);
                if (f.Killer != MatchScore.NoSeat) Pleases(score.Seat(f.Killer).Unit);
                if (victim.Unit == own) continue; // it hears its own death
                bool mine = f.Killer != MatchScore.NoSeat && score.Seat(f.Killer).Unit == own;
                Flat(mine ? Cue.KillMine : victim.Team == newest.Team ? Cue.KillTheirs : Cue.KillOurs, mine ? SoundRank.Mine : SoundRank.EnemyUltimate, mine ? 1f : 0.8f);
            }
        }

        private int _beats;

        /// <summary>He taps the beat while there is somebody to dance with: all match long it would drive anybody mad.</summary>
        private void Beat(BeatPulse beat, bool heard)
        {
            if (heard && beat.IsShown && beat.Fallen != _beats) Flat(Cue.Beat, SoundRank.Mine, beat.HasMusic ? 1f : 0.7f);
            _beats = beat.Fallen;
        }

        /// <summary>The newest ping heard.</summary>
        private uint _pinged;

        /// <summary>A ping of the team's, the player's own too: it has gone out. Of several at once a warning.</summary>
        private void Pointed(PingsHud pings, bool quiet)
        {
            uint newest = quiet ? 0 : _pinged;
            bool here = false, danger = false;
            for (int i = 0; i < pings.Count; i++)
            {
                ref readonly PingMark p = ref pings[i];
                newest = Math.Max(newest, p.Tick);
                if (quiet || p.Tick <= _pinged) continue;
                if (p.Kind == PingKind.Danger) danger = true;
                else here = true;
            }
            _pinged = newest;
            if (danger) Flat(Cue.PingDanger, SoundRank.Danger);
            else if (here) Flat(Cue.Ping, SoundRank.EnemyUltimate);
        }

        private void Remember(OwnHud hud)
        {
            _me = hud.IsShown ? hud.Id : UnitId.None;
            _level = hud.Level;
            _gold = hud.Gold;
            _wasDead = hud.IsDead;
            _wasReady = IsReady(hud);
            _wasAimedAt = !hud.AimedAtBy.IsNone;
            _wasDraught = hud.Draught != null;
            _channel = hud.Channel;
            _lastShare = hud.ChannelShare;
            for (int i = 0; i < _ranks.Length; i++) _ranks[i] = hud.Ability(i).Rank;
            for (int i = 0; i < _held.Length; i++) _held[i] = hud.Regalia(i);
        }
    }
}
