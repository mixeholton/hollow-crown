using System;
using HollowCrown.Net;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Objectives;
using HollowCrown.Sim.Setup;

namespace HollowCrown.Client
{
    /// <summary>
    /// A player's client, frame by frame, whatever draws it (the Unity client, M6; a test): its session, the match as
    /// its team knows it (<see cref="ClientMatchView"/>), and what to draw this frame (<see cref="InterpolationClock"/>
    /// and <see cref="SnapshotInterpolator"/>). The caller polls the transport, then calls <see cref="Frame"/> with
    /// its frame time. A message goes to the server at the tick rate however fast the frames come, and an order in the
    /// very frame it is given, unless the last message carried one too (then it waits for the next, a tick at most: no
    /// more frames with orders than ticks, however fast someone clicks). The <see cref="Prediction"/> clock
    /// learns from the frames it sends when the server applies what is sent now, and <see cref="Own"/> draws the
    /// player's own Claimant there. No allocation per frame.
    /// </summary>
    public sealed class ClientLink
    {
        private readonly GameContent _content;
        private readonly bool _watches;
        private double _nextInput = double.NegativeInfinity;
        /// <summary>The last message carried a new order, or could not: the next one waits for its tick.</summary>
        private bool _ordered;
        private int _reconnects;
        private double _heardAt;

        /// <param name="watches">The match is a <see cref="Film"/>: nothing is sent and nothing predicted; the Claimant looked at is drawn as everybody else.</param>
        public ClientLink(GameContent content, ClientSession session, double delaySeconds = InterpolationClock.DefaultDelaySeconds, bool watches = false)
        {
            _watches = watches;
            Session = session ?? throw new ArgumentNullException(nameof(session));
            _content = content;
            View = new ClientMatchView(content, session.Wire, session.Team);
            Clock = new InterpolationClock(delaySeconds);
            Prediction = new PredictionClock(Clock);
            Own = new OwnMotion(content, session.Wire, Prediction);
            Hud = new OwnHud(content, session.Wire);
            var looks = new UnitLooks(content, session.Wire);
            Map = new MiniMap(content.Map, looks);
            Fog = new TeamFog(content.Map, looks);
            Returns = new ReturnsClock(content);
            Score = new ScoreHud(content, session.Wire);
            Events = new EventsHud(content, session.Wire);
            Recap = new RecapHud(content, session.Wire);
            Report = new ReportHud(content, session.Wire);
            Practice = new PracticeHud();
        }

        public ClientSession Session { get; }
        /// <summary>The match as the player's side knows it: another one if the server gave a seat on the other side than was asked for.</summary>
        public ClientMatchView View { get; private set; }
        public InterpolationClock Clock { get; }
        /// <summary>When a frame sent now applies on the server, and the tick the own Claimant is predicted for.</summary>
        public PredictionClock Prediction { get; }
        /// <summary>For whoever plays Florian; nobody dances in a film.</summary>
        public BeatPulse Beat { get; } = new BeatPulse();
        /// <summary>Where the player's own Claimant is drawn: predicted, not interpolated.</summary>
        public OwnMotion Own { get; }
        /// <summary>The player's own panel, as of the newest snapshot.</summary>
        public OwnHud Hud { get; }
        /// <summary>The minimap, as of the newest snapshot.</summary>
        public MiniMap Map { get; }
        /// <summary>What the team sees of the ground, as of the newest snapshot.</summary>
        public TeamFog Fog { get; }
        /// <summary>When the camps, the great monsters, the Crown and the knights come back, by their places.</summary>
        public ReturnsClock Returns { get; }
        /// <summary>The scoreboard and the kill feed, as of the newest snapshot.</summary>
        public ScoreHud Score { get; }
        /// <summary>What the team points out to the player, as of the newest snapshot.</summary>
        public PingsHud Pings { get; } = new PingsHud();
        /// <summary>The great monsters and the Crown: when, whose, and what has just happened.</summary>
        public EventsHud Events { get; }
        /// <summary>What felled the player, while it lies dead.</summary>
        public RecapHud Recap { get; }
        /// <summary>What everybody did, a moment after the match is over.</summary>
        public ReportHud Report { get; }
        /// <summary>A practice match: how it is set, and what the player's own blows do.</summary>
        public PracticeHud Practice { get; }
        /// <summary>The tutorial, if this is one.</summary>
        public Lessons? Lessons { get; set; }
        /// <summary>Where the Crown lies, for the player to claim it: null unless it is on the ground.</summary>
        public Vec2? CrownOnGround => View.News.CrownStatus == CrownStatus.OnGround ? View.News.CrownPosition : (Vec2?)null;
        public SnapshotInterpolator Interpolator { get; } = new SnapshotInterpolator();

        /// <summary>The newest snapshot's tick the link has taken in (0 before the first).</summary>
        public uint LatestTick { get; private set; }
        /// <summary>Newer snapshots taken in: one per frame at most, the newest of those that arrived since the last.</summary>
        public int Snapshots { get; private set; }
        public int InputsSent { get; private set; }
        /// <summary>The tick this frame draws (0 before the first snapshot).</summary>
        public double RenderTick { get; private set; }
        /// <summary>Something to draw this frame: <see cref="Interpolator"/> holds it.</summary>
        public bool Drawn { get; private set; }

        /// <summary>Seconds from the last new snapshot, or from coming back to the seat, to <paramref name="now"/>.</summary>
        public double SilentFor(double now) => now - _heardAt;

        /// <summary>One frame at local time <paramref name="now"/> (seconds): true when there is something to draw.</summary>
        public bool Frame(double now)
        {
            Drawn = false;
            Report.Update(Session.Report, Session.Claimant, Session.Team, now, Session.Names); // the server closes soon after the end
            if (Session.State != ClientState.Joined) return false;
            if (View.Team != Session.Team) View = new ClientMatchView(_content, Session.Wire, Session.Team);
            if (Session.Stats.Reconnects != _reconnects)
            {
                // Back after a drop: which of the old frames the server has, and how far off it is, start over.
                _reconnects = Session.Stats.Reconnects;
                Prediction.Reset();
                Own.Reset();
                _heardAt = now;
            }
            Snapshot? latest = Session.Latest;
            bool newer = latest != null && (Snapshots == 0 || latest.Tick > LatestTick);
            if (!_watches && (newer || Session.Queued > 0)) Own.Mark(now);
            if (newer)
            {
                _heardAt = now;
                Clock.OnSnapshot(latest!.Tick, now);
                Prediction.OnSnapshot(latest.Tick, latest.InputAck);
                View.Update(latest);
                if (!_watches) Own.OnSnapshot(latest, View, Session.Claimant);
                Hud.Update(latest, Session.Claimant);
                Hud.Player = Session.Names[Session.Team, Session.Pick];
                Practice.Update(latest, Session.Claimant);
                Lessons?.Update(latest, Hud);
                if (Lessons?.TakeAsk(Practice) is PracticeAsk ask) Session.Queue(Command.Practise(Session.Claimant, ask));
                Map.Update(View, Session.Claimant);
                Fog.Update(latest);
                Returns.Update(latest, View);
                Score.Update(latest, Session.Claimant, Session.Names);
                Pings.Update(latest, Score);
                Events.Update(View);
                Recap.Update(Session.Recap, latest.Tick, Hud.IsShown && Hud.IsDead);
                LatestTick = latest.Tick;
                Snapshots++;
            }
            bool due = now >= _nextInput;
            if (!_watches && (due || Session.Queued > 0 && !_ordered))
            {
                ushort made = Session.Sequence;
                if (Session.SendInput()) InputsSent++;
                if (Session.Sequence != made)
                {
                    Prediction.OnSent(Session.Sequence, now);
                    Own.OnSent(Session.Sequence, now, Session.LastFrame);
                }
                _ordered = Session.Sequence != made || Session.Queued > 0;
                // On the tick grid while frames keep up; after an order or a hitch, from now (no burst to catch up).
                _nextInput = !due || now - _nextInput > InterpolationClock.TickSeconds ? now + InterpolationClock.TickSeconds : _nextInput + InterpolationClock.TickSeconds;
            }
            if (Snapshots == 0) return false;
            Own.Draw(now);
            if (!_watches) Beat.Update(Hud.IsShown && !Hud.IsDead ? Hud.Claimant?.Measure : null, Hud.HasMusic, Prediction.PredictTick(now), Prediction.ApplyTick(now));
            RenderTick = Clock.RenderTick(now);
            Drawn = Interpolator.Update(Session.History, LatestTick, RenderTick);
            return Drawn;
        }
    }
}
