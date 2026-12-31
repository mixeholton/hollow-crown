using HollowCrown.Sim;
using HollowCrown.Sim.Units;

namespace HollowCrown.Client
{
    /// <summary>
    /// The part of what is heard that comes out of a Claimant's throat (docs/THEME.md §6). Seldom: a voice with every blow
    /// is a tennis match, so one that has just been heard keeps still, except when it falls or does its utmost.
    /// </summary>
    public sealed partial class SoundScene
    {
        /// <summary>A voice is heard again with a blow after so long, and with a hurt after so long.</summary>
        public const float EffortSeconds = 7f, HurtSeconds = 3f;
        /// <summary>A Claimant cries out who loses this share of what health it has at once.</summary>
        public const float HurtShare = 0.15f;
        /// <summary>From a kill or a level until the voice: the news has its own sound first.</summary>
        public const float PleasedSeconds = 0.7f;

        /// <summary>Whoever is no Claimant has no voice in the book.</summary>
        /// <param name="after">Only if it was not heard for so many seconds.</param>
        private void Speak(in SceneUnit u, ref Known k, VoiceKind kind, bool mine, float after)
        {
            if ((_now - k.SpokeAt) * SimInfo.SecondsPerTick < after) return;
            k.SpokeAt = _now;
            At(_book.OfVoice(u.Archetype, kind), mine ? SoundRank.Mine : SoundRank.Ally, u.Position, mine ? 0.9f : 0.75f);
        }

        /// <summary>Somebody brought one down, or came a level further.</summary>
        private void Pleases(UnitId id)
        {
            ref Known k = ref _known[id.Index];
            if (k.Id == id) k.PleasedAt = _now + PleasedSeconds * SimInfo.TicksPerSecond;
        }

        private void Pleased(in SceneUnit u, ref Known k, bool mine)
        {
            if (_now < k.PleasedAt) return;
            k.PleasedAt = double.PositiveInfinity;
            if (!u.Dead) Speak(in u, ref k, VoiceKind.Proud, mine, 0f);
        }
    }
}
