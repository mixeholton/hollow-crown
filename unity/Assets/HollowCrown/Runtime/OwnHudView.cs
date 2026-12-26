using System;
using System.Globalization;
using HollowCrown.Client;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Claimants;
using HollowCrown.Sim.Devices;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Spells;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// The player's panel on screen (M6 HUD b), drawn with UI Toolkit from <see cref="OwnHud"/>: at the foot of the
    /// screen the stats, the level in its ring, the abilities over the health and resource bars, the Regalia and the gold; over them
    /// a bar while channelling and what the pointer rests on; the match clock at the top. Built once in code; <see cref="Apply"/> writes only what changed,
    /// so a frame in which nothing did costs a few comparisons and allocates nothing. Laid out for 1920 × 1080 and
    /// scaled with the screen's height (<see cref="PanelSettings"/>, made by the project setup).
    /// </summary>
    public sealed class OwnHudView
    {
        /// <summary>In Resources.</summary>
        public const string PanelName = "HudPanel";
        public const float ButtonSize = 70f, CarriedSize = 52f, BarWidth = 536f;

        public static readonly Color Back = new Color(0.07f, 0.06f, 0.09f, 0.88f), Slot = new Color(0.14f, 0.12f, 0.17f),
            Gold = new Color(0.93f, 0.78f, 0.36f), Trim = new Color(0.42f, 0.35f, 0.21f), Text = new Color(0.93f, 0.91f, 0.86f),
            NoRank = new Color(0.30f, 0.27f, 0.34f), HealthColour = new Color(0.27f, 0.62f, 0.30f), ResourceColour = new Color(0.22f, 0.44f, 0.82f),
            ShieldColour = new Color(0.86f, 0.87f, 0.92f);

        private readonly AbilityButton[] _abilities = new AbilityButton[AbilitySlots.Count];
        private readonly PictureElement[] _regalia = new PictureElement[Inventory.Slots];
        private readonly RegaliaDefinition?[] _shownRegalia = new RegaliaDefinition?[Inventory.Slots];
        private readonly Label[] _grown = new Label[Inventory.Slots];
        private readonly int[] _shownGrown = { -1, -1, -1, -1, -1, -1 };
        private int _health = -1, _maxHealth = -1, _resource = -1, _maxResource = -1, _level = -1, _gold = -1, _clock = -1, _respawn = -1, _points = -1, _whys;
        private float _shieldShare = -1f, _channelShare = -1f;
        private HudChannel _channel;
        private bool _dead;

        /// <param name="root">The panel's root element.</param>
        /// <param name="keys">The player's actions, for each ability's key as the player has it.</param>
        public OwnHudView(VisualElement root, InputActionMap keys)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (keys == null) throw new ArgumentNullException(nameof(keys));
            Screen = new VisualElement { name = "hud", pickingMode = PickingMode.Ignore };
            Screen.style.position = Position.Absolute;
            Screen.style.left = Screen.style.right = Screen.style.top = Screen.style.bottom = 0;
            Screen.style.alignItems = Align.Center;
            Screen.style.justifyContent = Justify.SpaceBetween;
            Screen.style.color = Text;
            root.Add(Screen);

            Clock = Box(new Label(), Back, Trim);
            Clock.style.fontSize = 22;
            Clock.style.marginLeft = Clock.style.marginRight = Clock.style.marginTop = Clock.style.marginBottom = 0; // in the middle
            Clock.style.paddingLeft = Clock.style.paddingRight = 18;
            Clock.style.paddingTop = Clock.style.paddingBottom = 3;
            Screen.Add(Clock);

            var foot = new VisualElement { pickingMode = PickingMode.Ignore };
            foot.style.alignItems = Align.Center;
            Screen.Add(foot);
            Why = new WhyNotView(foot);

            Channel = Box(new VisualElement(), Back, Trim);
            Channel.style.width = 320;
            Channel.style.height = 24;
            Channel.style.marginBottom = 34;
            ChannelFill = Fill(Channel, Gold);
            ChannelText = Over(Channel);
            Channel.style.display = DisplayStyle.None;
            foot.Add(Channel);

            Panel = HudOrnaments.Plate(new VisualElement { name = "panel" }, Trim, open: true);
            Panel.style.flexDirection = FlexDirection.Row;
            Panel.style.alignItems = Align.Center;
            Panel.style.paddingLeft = Panel.style.paddingRight = 14;
            Panel.style.paddingTop = Panel.style.paddingBottom = 10;
            Panel.style.borderBottomWidth = 0;
            foot.Add(Panel);

            Stats = new StatsView(Panel);
            LevelRing.style.width = LevelRing.style.height = 92;
            LevelRing.style.marginRight = 14;
            LevelText = Over(LevelRing);
            LevelText.style.fontSize = 32;
            LevelText.style.unityFontStyleAndWeight = FontStyle.Bold;
            Panel.Add(LevelRing);
            Points.style.position = Position.Absolute;
            Points.style.left = Points.style.right = -20;
            Points.style.top = Length.Percent(100);
            Points.style.marginTop = Points.style.marginBottom = Points.style.marginLeft = Points.style.marginRight = 0;
            Points.style.paddingTop = Points.style.paddingBottom = 0;
            Points.style.fontSize = 17;
            Points.style.color = Gold;
            Points.style.unityFontStyleAndWeight = FontStyle.Bold;
            Points.style.unityTextAlign = TextAnchor.UpperCenter;
            LevelRing.Add(Points);

            var middle = new VisualElement();
            middle.style.width = BarWidth;
            Panel.Add(middle);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            row.style.marginBottom = 14;
            middle.Add(row);
            row.style.alignItems = Align.FlexEnd;
            for (int s = 0; s < _abilities.Length; s++)
                row.Add((_abilities[s] = new AbilityButton(keys.FindAction(ControlBindings.Ability(s), true), s < DeviceCatalogue.FirstSlot ? ButtonSize : CarriedSize, s >= SpellCatalogue.FirstSlot)).Root);

            VisualElement health = Bar(24, 5);
            HealthFill = Fill(health, HealthColour);
            ShieldFill = Fill(health, ShieldColour);
            ShieldFill.style.top = new StyleLength(StyleKeyword.Auto);
            ShieldFill.style.height = 5;
            HealthText = Over(health);
            middle.Add(health);
            VisualElement resource = Bar(18, 0);
            ResourceFill = Fill(resource, ResourceColour);
            ResourceText = Over(resource);
            ResourceText.style.fontSize = 13;
            middle.Add(resource);

            var right = new VisualElement();
            right.style.width = 200; // three pieces a row, with a little to spare for rounding to whole pixels
            right.style.marginLeft = 14;
            Panel.Add(right);
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            right.Add(grid);
            for (int i = 0; i < _regalia.Length; i++)
            {
                PictureElement item = Box(new PictureElement(), Slot, Trim);
                item.style.width = item.style.height = 58;
                item.style.marginRight = item.style.marginBottom = 6;
                Label grown = _grown[i] = Over(item);
                grown.style.unityTextAlign = TextAnchor.LowerRight;
                grown.style.paddingRight = 3;
                grid.Add(_regalia[i] = item);
            }
            GoldText = new Label();
            GoldText.style.color = Gold;
            GoldText.style.fontSize = 20;
            GoldText.style.unityFontStyleAndWeight = FontStyle.Bold;
            right.Add(GoldText);
            Draught = new DraughtView(right);
            Hint = new HintView(Panel);

            Screen.style.display = DisplayStyle.None;
        }

        public VisualElement Screen { get; }
        /// <summary>The part a click on which is no order.</summary>
        public VisualElement Panel { get; }
        public Label Clock { get; }
        public VisualElement Channel { get; }
        public VisualElement ChannelFill { get; }
        public Label ChannelText { get; }
        public StatsView Stats { get; }
        public RingElement LevelRing { get; } = new RingElement();
        public Label LevelText { get; }
        /// <summary>Under the ring: how many points there are to spend.</summary>
        public Label Points { get; } = new Label();
        public VisualElement HealthFill { get; }
        public VisualElement ShieldFill { get; }
        public Label HealthText { get; }
        public VisualElement ResourceFill { get; }
        public Label ResourceText { get; }
        public Label GoldText { get; }
        public DraughtView Draught { get; }
        public AbilityButton Ability(int slot) => _abilities[slot];
        public PictureElement Regalia(int slot) => _regalia[slot];
        /// <summary>On a piece that grows: how often it has.</summary>
        public Label Grown(int slot) => _grown[slot];
        public HintView Hint { get; }
        public WhyNotView Why { get; }
        public bool Shown { get; private set; }

        /// <summary>The panel as the <see cref="PanelSettings"/> in Resources lays it out, under <paramref name="parent"/>.</summary>
        public static UIDocument CreateDocument(Transform? parent)
        {
            PanelSettings settings = Resources.Load<PanelSettings>(PanelName);
            if (settings == null) throw new InvalidOperationException($"no {PanelName} in Resources: tools/unity.sh setup makes it");
            var holder = new GameObject("HUD");
            if (parent != null) holder.transform.SetParent(parent, false);
            UIDocument document = holder.AddComponent<UIDocument>();
            document.panelSettings = settings;
            return document;
        }

        /// <summary>Where on the HUD a place on the screen is, in pixels from the bottom left as the pointer gives it.</summary>
        public bool TryPlace(Vector2 pointer, float screenWidth, float screenHeight, out Vector2 place)
        {
            place = default;
            if (!(screenWidth > 0f) || !(screenHeight > 0f)) return false;
            Rect whole = Screen.worldBound;
            place = new Vector2(whole.x + pointer.x / screenWidth * whole.width, whole.y + (1f - pointer.y / screenHeight) * whole.height);
            return true;
        }

        /// <summary>The ability whose + is shown at this place of the HUD, or −1.</summary>
        public int LevelAt(Vector2 place)
        {
            for (int s = 0; s < _abilities.Length; s++)
                if (_abilities[s].Shown.CanLevel && _abilities[s].Level.worldBound.Contains(place)) return s;
            return -1;
        }

        /// <summary>Says what the pointer rests on; nowhere on the panel, nothing.</summary>
        public void Point(Vector2? place, OwnHud hud)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            if (place is Vector2 at && Shown)
            {
                for (int s = 0; s < _abilities.Length; s++)
                {
                    if (!_abilities[s].Root.worldBound.Contains(at)) continue;
                    if (!(hud.Ability(s).Definition is AbilityDefinition ability))
                    {
                        if (s < SpellCatalogue.FirstSlot) continue;
                        if (!Hint.Says(_abilities[s], 0)) Hint.Say(_abilities[s], 0, "No spell yet", "Choose one in the shop, at your fountain. It is free.", _abilities[s].Root);
                        return;
                    }
                    int rank = hud.Ability(s).Rank, version = hud.StatsVersion * 16 + rank;
                    if (!Hint.Says(ability, version)) Hint.Say(ability, version, HudText.Name(ability.Id), AbilityText.Of(ability, rank, hud.Stats), _abilities[s].Root);
                    return;
                }
                for (int i = 0; i < _regalia.Length; i++)
                {
                    if (!(hud.Regalia(i) is RegaliaDefinition piece) || !_regalia[i].worldBound.Contains(at)) continue;
                    int version = i + Inventory.Slots * hud.Grown(i);
                    if (!Hint.Says(piece, version)) Hint.Say(piece, version, HudText.Name(piece.Id), Words(piece, hud.Grown(i)), _regalia[i]);
                    return;
                }
                if (hud.Draught is RegaliaDefinition draught && Draught.Icon.worldBound.Contains(at))
                {
                    if (!Hint.Says(draught, 0)) Hint.Say(draught, 0, HudText.Name(draught.Id), HudText.Stats(draught), Draught.Icon);
                    return;
                }
                if (Stats.Root.worldBound.Contains(at))
                {
                    if (!Hint.Says(Stats, hud.StatsVersion)) Hint.Say(Stats, hud.StatsVersion, "Your stats", StatsText.Meaning(hud.Stats), Stats.Root);
                    return;
                }
                if (hud.Claimant is ClaimantDefinition claimant && LevelRing.worldBound.Contains(at))
                {
                    if (!Hint.Says(claimant, 0)) Hint.Say(claimant, 0, claimant.Name, StatsText.Nature(claimant), LevelRing);
                    return;
                }
            }
            Hint.Hide();
        }

        /// <param name="now">Seconds on any clock that runs evenly, for what lights up and fades.</param>
        public void Apply(OwnHud hud, double now = 0d)
        {
            if (hud == null) throw new ArgumentNullException(nameof(hud));
            if (hud.IsShown != Shown)
            {
                Shown = hud.IsShown;
                Screen.style.display = Shown ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (!Shown) return;

            int clock = (int)hud.MatchSeconds;
            if (clock != _clock) Clock.text = HudText.Clock(_clock = clock);
            if (hud.Level != _level) LevelText.text = Number(_level = hud.Level);
            LevelRing.Share = hud.LevelShare;
            if (hud.SkillPoints != _points) Points.text = (_points = hud.SkillPoints) == 0 ? "" : _points == 1 ? "1 point" : Number(_points) + " points";
            if (hud.Gold != _gold) GoldText.text = string.Format(CultureInfo.InvariantCulture, "{0} gold", _gold = hud.Gold);
            Stats.Apply(hud);
            Bars(hud);
            Draught.Apply(hud);
            ShowChannel(hud);
            Why.Apply(hud.Why);
            if (hud.Why.Count != _whys && hud.Why.Slot >= 0) _abilities[hud.Why.Slot].Shake(now);
            _whys = hud.Why.Count;
            for (int s = 0; s < _abilities.Length; s++) _abilities[s].Show(in hud.Ability(s), now);
            for (int i = 0; i < _regalia.Length; i++)
            {
                RegaliaDefinition? piece = hud.Regalia(i);
                int grown = piece == null || piece.Grows == GrowsWith.Nothing ? -1 : hud.Grown(i);
                if (grown != _shownGrown[i]) _grown[i].text = (_shownGrown[i] = grown) < 0 ? "" : Number(grown);
                if (ReferenceEquals(piece, _shownRegalia[i])) continue;
                _shownRegalia[i] = piece;
                _regalia[i].Picture = piece == null ? null : Picture.Of(piece.Id);
                Border(_regalia[i], piece == null ? Trim : Gold);
            }
        }

        private static string Words(RegaliaDefinition piece, int grown) =>
            piece.Grows == GrowsWith.Nothing ? HudText.Stats(piece) : HudText.Stats(piece) + "\n" + HudText.Growth(piece, grown);

        private void Bars(OwnHud hud)
        {
            int respawn = hud.IsDead ? HudText.CooldownTenths(hud.RespawnSeconds) : 0;
            if (hud.Health != _health || hud.MaxHealth != _maxHealth || hud.IsDead != _dead || respawn != _respawn)
            {
                _health = hud.Health;
                _maxHealth = hud.MaxHealth;
                _dead = hud.IsDead;
                _respawn = respawn;
                Scale(HealthFill, hud.HealthShare);
                HealthText.text = _dead ? "Fallen: back in " + HudText.Cooldown(hud.RespawnSeconds) : Of(_health, _maxHealth);
            }
            // A thin line along the bar's foot, against the most health one can have.
            float shield = hud.MaxHealth > 0 ? Mathf.Min(1f, hud.Shield / (float)hud.MaxHealth) : 0f;
            if (shield != _shieldShare) Scale(ShieldFill, _shieldShare = shield);
            if (hud.Resource != _resource || hud.MaxResource != _maxResource)
            {
                _resource = hud.Resource;
                _maxResource = hud.MaxResource;
                Scale(ResourceFill, hud.ResourceShare);
                ResourceText.text = _maxResource > 0 ? Of(_resource, _maxResource) : ""; // Lenore pays with her health
            }
        }

        private void ShowChannel(OwnHud hud)
        {
            if (hud.Channel != _channel)
            {
                _channel = hud.Channel;
                Channel.style.display = _channel == HudChannel.None ? DisplayStyle.None : DisplayStyle.Flex;
                ChannelText.text = _channel == HudChannel.Claim ? "Taking the Crown" : _channel == HudChannel.Recall ? "Recalling" : _channel == HudChannel.Passage ? "Down the servants' stair" : "";
            }
            if (hud.ChannelShare != _channelShare) Scale(ChannelFill, _channelShare = hud.ChannelShare);
        }

        // ---------------------------------------------------------------- building

        internal static T Box<T>(T element, Color back, Color border) where T : VisualElement
        {
            element.style.backgroundColor = back;
            element.style.borderLeftWidth = element.style.borderRightWidth = element.style.borderTopWidth = element.style.borderBottomWidth = 2;
            Border(element, border);
            return element;
        }

        internal static void Border(VisualElement element, Color colour) =>
            element.style.borderLeftColor = element.style.borderRightColor = element.style.borderTopColor = element.style.borderBottomColor = colour;

        private static VisualElement Bar(float height, float below)
        {
            VisualElement bar = Box(new VisualElement(), Slot, Trim);
            bar.style.height = height;
            bar.style.marginBottom = below;
            return bar;
        }

        /// <summary>A bar's filling, scaled from its left end: no new layout as it changes.</summary>
        private static VisualElement Fill(VisualElement bar, Color colour)
        {
            var fill = new VisualElement { usageHints = UsageHints.DynamicTransform };
            fill.style.position = Position.Absolute;
            fill.style.left = fill.style.right = fill.style.top = fill.style.bottom = 0;
            fill.style.backgroundColor = colour;
            fill.style.transformOrigin = new TransformOrigin(Length.Percent(0), Length.Percent(50), 0);
            bar.Add(fill);
            return fill;
        }

        private static Label Over(VisualElement bar)
        {
            var label = new Label();
            Cover(label);
            label.style.fontSize = 15;
            Shadowed(label);
            bar.Add(label);
            return label;
        }

        internal static void Cover(VisualElement element)
        {
            element.style.position = Position.Absolute;
            element.style.left = element.style.right = element.style.top = element.style.bottom = 0;
            element.style.paddingLeft = element.style.paddingRight = element.style.paddingTop = element.style.paddingBottom = 0;
            element.style.unityTextAlign = TextAnchor.MiddleCenter;
        }

        /// <summary>For letters that stand on a picture.</summary>
        internal static void Shadowed(Label label) =>
            label.style.textShadow = new TextShadow { offset = new Vector2(0f, 2f), blurRadius = 3f, color = Color.black };

        private static void Scale(VisualElement fill, float share) => fill.style.scale = new Scale(new Vector3(share, 1f, 1f));

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static string Of(int part, int whole) => string.Format(CultureInfo.InvariantCulture, "{0} / {1}", part, whole);
    }
}
