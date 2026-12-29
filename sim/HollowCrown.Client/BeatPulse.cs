using System;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// The beat of whoever plays Florian (<see cref="Measure"/>), to be seen and heard. It goes by the tick on which a key
    /// pressed now arrives, not by the moment drawn: then he presses as it falls, however long his line is.
    /// </summary>
    public sealed class BeatPulse
    {
        private Measure? _measure;
        private long _last;

        /// <summary>He dances: there is a beat to show.</summary>
        public bool IsShown { get; private set; }
        /// <summary>0 as one beat falls, towards 1 as the next does.</summary>
        public float Share { get; private set; }
        /// <summary>What is begun now is in step.</summary>
        public bool IsOn { get; private set; }
        /// <summary>There is music: everything is.</summary>
        public bool HasMusic { get; private set; }
        /// <summary>How many have fallen since he began: one more is one to be heard.</summary>
        public int Fallen { get; private set; }

        /// <param name="tick">The moment at which a key pressed now arrives (<see cref="PredictionClock.PredictTick"/>).</param>
        /// <param name="applied">The tick it will be taken on (<see cref="PredictionClock.ApplyTick"/>).</param>
        public void Update(Measure? measure, bool music, double tick, long applied)
        {
            IsShown = measure != null;
            if (measure == null || tick < 0)
            {
                (_measure, IsShown, IsOn, HasMusic) = (null, false, false, false);
                return;
            }
            long beat = (long)Math.Floor(tick / measure.Ticks);
            if (_measure == measure && beat == _last + 1) Fallen++; // more at once were missed, not heard
            if (_measure != measure || beat > _last) _last = beat; // the clock may waver: no beat falls twice
            _measure = measure;
            Share = (float)(tick / measure.Ticks - beat);
            HasMusic = music;
            IsOn = music || measure.IsOn(applied);
        }
    }
}
