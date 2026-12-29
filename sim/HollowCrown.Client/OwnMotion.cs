using System;
using HollowCrown.Net;
using HollowCrown.Sim.Commands;
using HollowCrown.Sim.Core;
using HollowCrown.Sim.Setup;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// Where to draw the player's own Claimant this frame (docs/BLUEPRINT.md §3): not a hundred milliseconds behind
    /// the server like everything else, but where the server will have it when what is sent now arrives
    /// (<see cref="PredictionClock.PredictTick"/>), so a click moves it at once. The <see cref="MovePredictor"/> gives
    /// its place after whole ticks; between two the place is on the line between them and the facing the later one's.
    /// Where it cannot predict (a chase, a dash) the place is the newest snapshot's. Whatever makes the place jump (a
    /// snapshot that disagrees, a new order, the clock learning) goes to a <see cref="CorrectionBlend"/>. Nothing
    /// allocates per frame.
    /// </summary>
    public sealed class OwnMotion
    {
        /// <summary>No further past the newest snapshot than this (2 s): with the server silent, the walk ends there.</summary>
        public const long MaxAheadTicks = (long)PredictionClock.MaxLeadTicks;

        private readonly PredictionClock _clock;
        private readonly CorrectionBlend _blend = new CorrectionBlend();
        private readonly CastForecast _casts;
        private Vec2 _marked;
        private bool _isMarked;

        public OwnMotion(GameContent content, WireContent wire, PredictionClock clock)
        {
            _casts = new CastForecast(content, wire);
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Navigation = new ClientNavigation(content);
            Predictor = new MovePredictor(Navigation.Grid);
        }

        public ClientNavigation Navigation { get; }
        public MovePredictor Predictor { get; }
        /// <summary>The Claimant drawn; none until a snapshot has shown it.</summary>
        public UnitId Id { get; private set; }
        public Vec2 Position { get; private set; }
        /// <summary>Radians in [0, 2π), counter-clockwise from +X.</summary>
        public float Facing { get; private set; }
        /// <summary>This frame's place jumped too far to blend.</summary>
        public bool Snapped { get; private set; }
        /// <summary>How far from the predicted place it is drawn, a correction being carried off (metres).</summary>
        public float Blending { get; private set; }

        /// <summary>A new session, or one that came back: what was predicted no longer holds.</summary>
        public void Reset()
        {
            Predictor.Reset();
            _blend.Clear();
            _isMarked = false;
            Id = UnitId.None;
        }

        /// <summary>Before anything changes the prediction in a frame: where it stood at <paramref name="now"/>.</summary>
        public void Mark(double now)
        {
            _isMarked = !Id.IsNone;
            if (_isMarked) _marked = Place(now);
        }

        /// <summary>A newer snapshot, which <paramref name="view"/> has taken in already.</summary>
        public void OnSnapshot(Snapshot snapshot, ClientMatchView view, UnitId claimant)
        {
            if (claimant != Id && !Id.IsNone) Reset();
            Navigation.Update(view);
            Navigation.UpdateWalls(snapshot);
            if (!Predictor.Reconcile(snapshot, claimant)) return;
            Id = claimant;
            _casts.OnSnapshot(snapshot, claimant);
        }

        /// <summary>Frame <paramref name="sequence"/> went out at <paramref name="now"/> with these commands.</summary>
        public void OnSent(ushort sequence, double now, ReadOnlySpan<Command> commands)
        {
            long tick = _clock.ApplyTick(now);
            for (int i = 0; i < commands.Length; i++)
            {
                if (commands[i].Body > 1) continue; // for another body than the one that is foreseen
                bool casts = commands[i].Type == CommandType.Cast;
                int stands = casts ? _casts.StandTicks(in commands[i], tick, Predictor.Position) : CastForecast.Unknown;
                Predictor.Issue(sequence, tick, in commands[i], stands, casts && _casts.WalksOn(in commands[i]));
            }
        }

        /// <summary>Sets the place and facing to draw at <paramref name="now"/>, after the frame's changes.</summary>
        public void Draw(double now)
        {
            Snapped = false;
            if (Id.IsNone) return;
            Vec2 place = Place(now);
            if (_isMarked) Snapped = _blend.Add(_marked - place, now);
            _isMarked = false;
            Vec2 offset = _blend.Offset(now);
            Blending = offset.Length;
            Position = place + offset;
            float angle = MathF.Atan2(Predictor.Facing.Y, Predictor.Facing.X);
            Facing = angle < 0f ? angle + 2f * MathF.PI : angle;
        }

        private Vec2 Place(double now)
        {
            double tick = Math.Min(_clock.PredictTick(now), Predictor.BaseTick + MaxAheadTicks);
            double whole = Math.Floor(tick);
            Predictor.Predict((long)whole);
            Vec2 from = Predictor.Position;
            Predictor.Predict((long)whole + 1); // last, so its facing is the one drawn: a turn shows as the step starts
            return from + (Predictor.Position - from) * (float)(tick - whole);
        }
    }
}
