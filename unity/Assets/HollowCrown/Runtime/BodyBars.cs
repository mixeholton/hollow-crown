using HollowCrown.Client;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// The health bar of the panel, and beside it one for each further body with a health of its own (<see cref="OwnHud.Healths"/>),
    /// as long as its share is of theirs together, with the names on them: whichever runs out first, all fall.
    /// </summary>
    public sealed class BodyBars
    {
        private const float Gap = 4f;

        private readonly HealthBar[] _bars = new HealthBar[Sim.Units.Unit.MaxBodies];
        private Sim.Claimants.ClaimantDefinition? _who;
        private int _shown = 1;

        internal BodyBars(VisualElement parent)
        {
            Root = new VisualElement { name = "healths", pickingMode = PickingMode.Ignore };
            Root.style.flexDirection = FlexDirection.Row;
            for (int b = 0; b < _bars.Length; b++)
            {
                HealthBar bar = _bars[b] = new HealthBar();
                bar.Root.style.flexGrow = 1f;
                bar.Root.style.flexBasis = 0f;
                if (b > 0)
                {
                    bar.Root.style.marginLeft = Gap;
                    bar.Root.style.display = DisplayStyle.None;
                }
                Root.Add(bar.Root);
            }
            parent.Add(Root);
        }

        public VisualElement Root { get; }
        public HealthBar this[int body] => _bars[body];

        internal void Apply(OwnHud hud)
        {
            if (!ReferenceEquals(hud.Claimant, _who) || hud.Healths != _shown) Divide(hud);
            for (int b = 0; b < _shown; b++) _bars[b].Say(in hud.Body(b), hud.IsDead, b == 0 ? hud.RespawnSeconds : 0f);
        }

        private void Divide(OwnHud hud)
        {
            (_who, _shown) = (hud.Claimant, hud.Healths);
            Sim.Claimants.Bodies? bodies = _shown > 1 ? _who?.Bodies : null;
            for (int b = 0; b < _bars.Length; b++)
            {
                _bars[b].Root.style.display = b < _shown ? DisplayStyle.Flex : DisplayStyle.None;
                if (b >= _shown) continue;
                _bars[b].Root.style.flexGrow = bodies == null ? 1f : b == 0 ? bodies.Health : bodies.Others[b - 1].Health;
                _bars[b].Name(bodies == null ? "" : b == 0 ? bodies.First : bodies.Others[b - 1].Name);
            }
        }
    }

    /// <summary>One health: how much of it is left, and along its foot what shields it.</summary>
    public sealed class HealthBar
    {
        private int _health = -1, _most = -1, _shield = -1, _waits = -1;
        private bool _dead;
        private string _name = "";

        internal HealthBar()
        {
            Root = OwnHudView.Bar(24, 5);
            Fill = OwnHudView.Fill(Root, OwnHudView.HealthColour);
            Shield = OwnHudView.Fill(Root, OwnHudView.ShieldColour);
            Shield.style.top = new StyleLength(StyleKeyword.Auto);
            Shield.style.height = 5;
            Text = OwnHudView.Over(Root);
        }

        public VisualElement Root { get; }
        public VisualElement Fill { get; }
        public VisualElement Shield { get; }
        public Label Text { get; }

        internal void Name(string name) => (_name, _health) = (name.Length == 0 ? "" : name + "  ", -1);

        /// <param name="respawn">In how many seconds it is back, for the one bar that says so while dead; 0 for the others.</param>
        internal void Say(in HudBody body, bool dead, float respawn)
        {
            int waits = dead ? HudText.CooldownTenths(respawn) : -1;
            if (body.Health != _health || body.MaxHealth != _most || dead != _dead || waits != _waits)
            {
                (_health, _most, _dead, _waits) = (body.Health, body.MaxHealth, dead, waits);
                OwnHudView.Scale(Fill, body.HealthShare);
                Text.text = dead ? waits > 0 ? "Fallen: back in " + HudText.Cooldown(respawn) : "" : _name + OwnHudView.Of(_health, _most);
            }
            if (body.Shield == _shield) return;
            _shield = body.Shield; // a thin line along the bar's foot, against the most health one can have
            OwnHudView.Scale(Shield, body.MaxHealth > 0 ? UnityEngine.Mathf.Min(1f, _shield / (float)body.MaxHealth) : 0f);
        }
    }
}
