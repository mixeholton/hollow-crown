using HollowCrown.Client;
using HollowCrown.Sim.Claimants;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// What the player's Claimant can by nature: a small picture on the edge of its level's ring, for those who have such a
    /// thing. The pointer on it has it said in words; on the ring itself, what the Claimant is good at as well.
    /// </summary>
    public sealed class TraitView
    {
        public const float Size = 38f;

        private readonly VisualElement _ring;
        private ClaimantDefinition? _shown;

        internal TraitView(VisualElement ring)
        {
            _ring = ring;
            OwnHudView.Box(Icon, OwnHudView.Slot, OwnHudView.Trim);
            Icon.style.position = Position.Absolute;
            Icon.style.width = Icon.style.height = Size;
            Icon.style.right = -11;
            Icon.style.top = -13;
            Icon.style.display = DisplayStyle.None;
            ring.Add(Icon);
        }

        public PictureElement Icon { get; } = new PictureElement { name = "trait" };

        internal void Apply(ClaimantDefinition? claimant)
        {
            if (ReferenceEquals(claimant, _shown)) return;
            _shown = claimant;
            string picture = claimant == null ? "" : TraitText.PictureOf(claimant);
            Icon.Picture = picture.Length == 0 ? null : Picture.Of(picture);
            Icon.style.display = Icon.Picture == null ? DisplayStyle.None : DisplayStyle.Flex;
        }

        /// <summary>Says what is under this place, if it is the picture or the ring.</summary>
        internal bool Point(Vector2 at, HintView hint)
        {
            if (_shown == null) return false;
            if (Icon.Picture is Picture trait && Icon.worldBound.Contains(at))
            {
                if (!hint.Says(trait, 0)) hint.Say(trait, 0, TraitText.Name(_shown), TraitText.Words(_shown), Icon);
                return true;
            }
            if (!_ring.worldBound.Contains(at)) return false;
            if (!hint.Says(_shown, 0)) hint.Say(_shown, 0, _shown.Name, StatsText.Nature(_shown), _ring);
            return true;
        }
    }
}
