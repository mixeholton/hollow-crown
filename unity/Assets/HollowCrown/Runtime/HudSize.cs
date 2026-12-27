using System;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// Makes the HUD as large as the player has it set (M10, <see cref="HudFit"/>): the panel at the foot, the small map, and
    /// at the top the clock, the tallies, the feed, the great monsters' times and what is announced, each from its own edge of the
    /// screen. What opens over the map (the shop, the scoreboard, the recap) and what floats over units stays as it is laid out.
    /// </summary>
    public sealed class HudSize
    {
        private readonly VisualElement _screen, _panel, _foot, _map;
        private readonly VisualElement[] _parts;
        private float _wanted = -1f, _width = -1f, _panelWidth = -1f, _mapWidth = -1f;

        public HudSize(OwnHudView hud, MiniMapView map, ScoreView score, EventsView events)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            if (map == null) throw new ArgumentNullException(nameof(map));
            if (score == null) throw new ArgumentNullException(nameof(score));
            if (events == null) throw new ArgumentNullException(nameof(events));
            (_screen, _panel, _foot, _map) = (hud.Screen, hud.Panel, hud.Panel.parent, map.Window);
            Length middle = Length.Percent(50f), whole = Length.Percent(100f);
            _parts = new[]
            {
                From(_foot, middle, whole), From(_map, whole, whole), From(score.FeedList, whole, 0f), From(hud.Clock, middle, 0f),
                From(score.OwnTally, ScoreView.FromClock + ScoreView.TallyWidth, 0f), From(score.EnemyTally, -ScoreView.FromClock, 0f),
                From(events.Strip.parent, middle, -EventsView.StripTop), From(events.Said.parent, middle, -EventsView.SaidTop),
            };
        }

        /// <summary>As it is drawn now.</summary>
        public HudFit Fit { get; private set; } = HudFit.Of(1f, 0f, 0f, 0f, 0f);

        /// <summary>Every frame: does nothing while neither the wish nor the screen has changed.</summary>
        /// <param name="crowded">The shop or the recap is open, and needs the room.</param>
        public void Apply(float wanted, bool crowded)
        {
            if (crowded) wanted = Mathf.Min(wanted, 1f);
            float width = _screen.layout.width, panel = _panel.layout.width, map = _map.layout.width;
            if (wanted == _wanted && width.Equals(_width) && panel.Equals(_panelWidth) && map.Equals(_mapWidth)) return; // Equals: not laid out yet is NaN
            (_wanted, _width, _panelWidth, _mapWidth) = (wanted, width, panel, map);
            Fit = HudFit.Of(wanted, width, panel, map, MiniMapView.Margin);
            foreach (VisualElement part in _parts) part.style.scale = new Scale(new Vector3(Fit.Scale, Fit.Scale, 1f));
            _foot.style.translate = new Translate(Mathf.Round(Fit.Aside), 0f);
        }

        /// <summary>It grows from this place of its own, which stays where it is.</summary>
        private static VisualElement From(VisualElement part, Length x, Length y)
        {
            part.style.transformOrigin = new TransformOrigin(x, y, 0f);
            return part;
        }
    }
}
