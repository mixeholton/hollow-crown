using System;

namespace HollowCrown.Client
{
    /// <summary>The layers of the music, all of one length and played together from the start; the night's wind with them.</summary>
    public enum MusicLayer : byte
    {
        Wind,
        /// <summary>Strings bowed so softly that they are hardly there: two breaths a round, all the time.</summary>
        Drone,
        /// <summary>A lute, while nothing happens: three tunes, one in every third round.</summary>
        Plucks, SecondPlucks, ThirdPlucks,
        /// <summary>The household's tools, while the player fights.</summary>
        Fight,
        /// <summary>The bell, from minute 20.</summary>
        Late,
        /// <summary>The third that is missing from every chord: minor while an enemy wears the crown,</summary>
        CrownTheirs,
        /// <summary>major while it is the own side.</summary>
        CrownOurs,
    }

    /// <summary>
    /// How loud each layer of the music is (docs/THEME.md §6), gliding to where the match wants it: what is heard tells
    /// how late it is, whether the player is in a fight, and who wears the Hollow Crown. A match lasts twenty-five rounds and
    /// more ("the background music is a bit annoying", the owner, 2026-12-29), so most of them have no tune at all.
    /// </summary>
    public sealed class MusicScene
    {
        public const int Layers = 9;
        /// <summary>A tune is heard in one round of so many, and there are so many tunes.</summary>
        public const int RoundsToATune = 3, Tunes = 3;
        public const float LateSeconds = 1200f;
        /// <summary>Seconds from silence to full: into a fight soon, out of it and everything else slowly.</summary>
        public const float QuickSeconds = 2.5f, SlowSeconds = 5f;

        private static readonly string[] Names = { "music.wind", "music.drone", "music.plucks.1", "music.plucks.2", "music.plucks.3", "music.fight", "music.late", "music.crown.theirs", "music.crown.ours" };
        private readonly float[] _gains = new float[Layers];

        public static string Name(MusicLayer layer) => Names[(int)layer];
        /// <summary>0 to 1.</summary>
        public float Gain(MusicLayer layer) => _gains[(int)layer];

        /// <summary>Which round of the layers it is, 0 the first.</summary>
        public int Round { get; private set; }
        private float _at;

        /// <summary>Where in their round the layers are, in seconds: once it is before where it was, the next has begun.</summary>
        public void Turn(float at)
        {
            if (at < _at) Round++;
            _at = at;
        }

        /// <param name="seconds">Since the last frame.</param>
        /// <param name="fight"><see cref="SoundScene.Fight"/>.</param>
        /// <param name="crown">Who wears the crown: <see cref="BarSide.Ally"/>, <see cref="BarSide.Enemy"/> or anything else for nobody.</param>
        public void Update(float seconds, bool inMatch, bool dead, double matchSeconds, float fight, BarSide crown)
        {
            bool theirs = inMatch && crown == BarSide.Enemy, ours = inMatch && (crown == BarSide.Ally || crown == BarSide.Own);
            float heat = !inMatch || dead ? 0f : Math.Clamp(1.5f * fight, 0f, 1f);
            float rest = dead ? 0.45f : 1f;
            Glide(MusicLayer.Wind, 1f, seconds);
            Glide(MusicLayer.Drone, rest * (1f - 0.35f * heat), seconds);
            for (int tune = 0; tune < Tunes; tune++)
                Glide((MusicLayer)((int)MusicLayer.Plucks + tune), dead || Round % (RoundsToATune * Tunes) != RoundsToATune * tune ? 0f : 1f - heat, seconds);
            Glide(MusicLayer.Fight, heat, seconds);
            Glide(MusicLayer.Late, inMatch && matchSeconds >= LateSeconds ? rest : 0f, seconds);
            Glide(MusicLayer.CrownTheirs, theirs ? rest : 0f, seconds);
            Glide(MusicLayer.CrownOurs, ours ? rest : 0f, seconds);
        }

        private void Glide(MusicLayer layer, float to, float seconds)
        {
            ref float gain = ref _gains[(int)layer];
            float most = Math.Max(0f, seconds) / (layer == MusicLayer.Fight && to > gain ? QuickSeconds : SlowSeconds);
            gain += Math.Clamp(to - gain, -most, most);
        }
    }

    /// <summary>The lower makes room for the higher: while a sound that matters is heard, those below it are quieter.</summary>
    public sealed class SoundRoom
    {
        public const float HoldSeconds = 0.35f, BackSeconds = 0.6f;
        private const int Ranks = (int)SoundRank.Danger + 1;
        private readonly float[] _left = new float[Ranks];

        public void Heard(SoundRank rank) => _left[(int)rank] = HoldSeconds + BackSeconds;

        public void Update(float seconds)
        {
            for (int i = 0; i < Ranks; i++) _left[i] = Math.Max(0f, _left[i] - Math.Max(0f, seconds));
        }

        /// <summary>1, or less while something that matters more sounds.</summary>
        public float For(SoundRank rank)
        {
            float room = 1f;
            for (int above = Math.Max((int)rank + 1, (int)SoundRank.EnemyUltimate); above < Ranks; above++)
            {
                float give = above == (int)SoundRank.Danger ? 0.5f : 0.3f;
                room = Math.Min(room, 1f - give * Math.Min(1f, _left[above] / BackSeconds));
            }
            return room;
        }
    }
}
