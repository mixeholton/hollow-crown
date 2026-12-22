using System;
using System.Globalization;
using HollowCrown.Client;
using HollowCrown.Sim.Abilities;
using HollowCrown.Sim.Items;
using HollowCrown.Sim.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>One ability's button: name, key, cost, rank, the sweep and the seconds while it cools, + when it may be levelled.</summary>
    public sealed class AbilityButton
    {
        public readonly VisualElement Root = new VisualElement();
        public readonly SweepElement Sweep = new SweepElement();
        public readonly Label Name = new Label(), Key = new Label(), Cost = new Label(), Seconds = new Label(), Level = new Label("+");
        public readonly VisualElement[] Pips;
        internal HudAbility Shown;
        internal int ShownTenths;

        internal AbilityButton(int pips) => Pips = new VisualElement[pips];
    }

    /// <summary>
    /// The player's panel on screen (M6 HUD b), drawn with UI Toolkit from <see cref="OwnHud"/>: at the foot of the
    /// screen the level, the abilities over the health and resource bars, the Regalia and the gold; over them a bar
    /// while channelling; the match clock at the top. Built once in code; <see cref="Apply"/> writes only what changed,
    /// so a frame in which nothing did costs a few comparisons and allocates nothing. Laid out for 1920 × 1080 and
    /// scaled with the screen's height (<see cref="PanelSettings"/>, made by the project setup).
    /// </summary>
    public sealed class OwnHudView
    {
        /// <summary>In Resources.</summary>
        public const string PanelName = "HudPanel";
        public const float ButtonSize = 76f, BarWidth = 420f;

        public static readonly Color Back = new Color(0.07f, 0.06f, 0.09f, 0.88f), Slot = new Color(0.14f, 0.12f, 0.17f),
            Gold = new Color(0.93f, 0.78f, 0.36f), Trim = new Color(0.42f, 0.35f, 0.21f), Text = new Color(0.93f, 0.91f, 0.86f),
            NoRank = new Color(0.30f, 0.27f, 0.34f), HealthColour = new Color(0.27f, 0.62f, 0.30f), ResourceColour = new Color(0.22f, 0.44f, 0.82f),
            ShieldColour = new Color(0.86f, 0.87f, 0.92f), Lacking = new Color(0.12f, 0.19f, 0.42f), Barred = new Color(0.38f, 0.12f, 0.12f);

        private readonly AbilityButton[] _abilities = new AbilityButton[AbilitySlots.Count];
        private readonly Label[] _regalia = new Label[Inventory.Slots];
        private readonly RegaliaDefinition?[] _shownRegalia = new RegaliaDefinition?[Inventory.Slots];
        private int _health = -1, _maxHealth = -1, _resource = -1, _maxResource = -1, _level = -1, _gold = -1, _clock = -1, _respawn = -1;
        private float _levelShare = -1f, _shieldShare = -1f, _channelShare = -1f;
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

            Channel = Box(new VisualElement(), Back, Trim);
            Channel.style.width = 320;
            Channel.style.height = 24;
            Channel.style.marginBottom = 34;
            ChannelFill = Fill(Channel, Gold);
            ChannelText = Over(Channel);
            Channel.style.display = DisplayStyle.None;
            foot.Add(Channel);

            Panel = Box(new VisualElement { name = "panel" }, Back, Trim);
            Panel.style.flexDirection = FlexDirection.Row;
            Panel.style.alignItems = Align.Center;
            Panel.style.paddingLeft = Panel.style.paddingRight = 14;
            Panel.style.paddingTop = Panel.style.paddingBottom = 10;
            Panel.style.borderBottomWidth = 0;
            foot.Add(Panel);

            VisualElement badge = Box(new VisualElement(), Slot, Gold);
            badge.style.width = badge.style.height = 72;
            badge.style.marginRight = 14;
            LevelFill = Fill(badge, new Color(Gold.r, Gold.g, Gold.b, 0.30f));
            LevelFill.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(100), 0);
            LevelText = Over(badge);
            LevelText.style.fontSize = 32;
            LevelText.style.unityFontStyleAndWeight = FontStyle.Bold;
            Panel.Add(badge);

            var middle = new VisualElement();
            middle.style.width = BarWidth;
            Panel.Add(middle);
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            row.style.marginBottom = 14;
            middle.Add(row);
            for (int s = 0; s < _abilities.Length; s++) row.Add((_abilities[s] = Button(keys.FindAction(ControlBindings.Ability(s), true))).Root);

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
            right.style.width = 290; // three pieces a row, with a little to spare for rounding to whole pixels
            right.style.marginLeft = 14;
            Panel.Add(right);
            var grid = new VisualElement();
            grid.style.flexDirection = FlexDirection.Row;
            grid.style.flexWrap = Wrap.Wrap;
            right.Add(grid);
            for (int i = 0; i < _regalia.Length; i++)
            {
                Label item = Box(new Label(), Slot, Trim);
                item.style.width = 88;
                item.style.height = 44;
                item.style.marginRight = 6;
                item.style.marginBottom = 6;
                item.style.fontSize = 13;
                item.style.whiteSpace = WhiteSpace.Normal;
                item.style.unityTextAlign = TextAnchor.MiddleCenter;
                grid.Add(_regalia[i] = item);
            }
            GoldText = new Label();
            GoldText.style.color = Gold;
            GoldText.style.fontSize = 20;
            GoldText.style.unityFontStyleAndWeight = FontStyle.Bold;
            right.Add(GoldText);

            Screen.style.display = DisplayStyle.None;
        }

        public VisualElement Screen { get; }
        /// <summary>The part a click on which is no order.</summary>
        public VisualElement Panel { get; }
        public Label Clock { get; }
        public VisualElement Channel { get; }
        public VisualElement ChannelFill { get; }
        public Label ChannelText { get; }
        public VisualElement LevelFill { get; }
        public Label LevelText { get; }
        public VisualElement HealthFill { get; }
        public VisualElement ShieldFill { get; }
        public Label HealthText { get; }
        public VisualElement ResourceFill { get; }
        public Label ResourceText { get; }
        public Label GoldText { get; }
        public AbilityButton Ability(int slot) => _abilities[slot];
        public Label Regalia(int slot) => _regalia[slot];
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

        public void Apply(OwnHud hud)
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
            if (hud.LevelShare != _levelShare) LevelFill.style.scale = new Scale(new Vector3(1f, _levelShare = hud.LevelShare, 1f));
            if (hud.Gold != _gold) GoldText.text = string.Format(CultureInfo.InvariantCulture, "{0} gold", _gold = hud.Gold);
            Bars(hud);
            ShowChannel(hud);
            for (int s = 0; s < _abilities.Length; s++) Show(_abilities[s], in hud.Ability(s));
            for (int i = 0; i < _regalia.Length; i++)
            {
                RegaliaDefinition? piece = hud.Regalia(i);
                if (ReferenceEquals(piece, _shownRegalia[i])) continue;
                _shownRegalia[i] = piece;
                _regalia[i].text = piece == null ? "" : HudText.Name(piece.Id);
                Border(_regalia[i], piece == null ? Trim : Gold);
            }
        }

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
                ResourceText.text = Of(_resource, _maxResource);
            }
        }

        private void ShowChannel(OwnHud hud)
        {
            if (hud.Channel != _channel)
            {
                _channel = hud.Channel;
                Channel.style.display = _channel == HudChannel.None ? DisplayStyle.None : DisplayStyle.Flex;
                ChannelText.text = _channel == HudChannel.Claim ? "Taking the Crown" : _channel == HudChannel.Recall ? "Recalling" : "";
            }
            if (hud.ChannelShare != _channelShare) Scale(ChannelFill, _channelShare = hud.ChannelShare);
        }

        private static void Show(AbilityButton b, in HudAbility a)
        {
            ref HudAbility was = ref b.Shown;
            if (!ReferenceEquals(a.Definition, was.Definition))
            {
                b.Root.style.display = a.Definition == null ? DisplayStyle.None : DisplayStyle.Flex;
                b.Name.text = a.Definition == null ? "" : HudText.Name(a.Definition.Id);
                for (int i = 0; i < b.Pips.Length; i++)
                    b.Pips[i].style.display = a.Definition != null && i < a.Definition.MaxRank ? DisplayStyle.Flex : DisplayStyle.None;
            }
            if (a.Cost != was.Cost) b.Cost.text = a.Cost == 0 ? "" : Number(a.Cost);
            if (a.Rank != was.Rank)
                for (int i = 0; i < b.Pips.Length; i++) b.Pips[i].style.backgroundColor = i < a.Rank ? Gold : NoRank;
            if (a.CanLevel != was.CanLevel) b.Level.style.visibility = a.CanLevel ? Visibility.Visible : Visibility.Hidden;
            if (a.State != was.State)
            {
                b.Root.style.backgroundColor = a.State == AbilityState.NoResource ? Lacking : a.State == AbilityState.Blocked ? Barred : Slot;
                b.Name.style.opacity = b.Key.style.opacity = a.State == AbilityState.Unlearned ? 0.4f : 1f;
            }
            if (a.State != was.State || a.Casting != was.Casting)
                Border(b.Root, a.Casting ? Color.white : a.State == AbilityState.Ready ? Gold : Trim);
            b.Sweep.Share = a.CooldownShare;
            int tenths = a.State == AbilityState.Cooling ? HudText.CooldownTenths(a.CooldownSeconds) : 0;
            if (tenths != b.ShownTenths)
            {
                b.ShownTenths = tenths;
                b.Seconds.text = tenths == 0 ? "" : HudText.Cooldown(a.CooldownSeconds);
                b.Name.style.visibility = tenths == 0 ? Visibility.Visible : Visibility.Hidden; // the number stands there
            }
            was = a;
        }

        // ---------------------------------------------------------------- building

        private static AbilityButton Button(InputAction key)
        {
            var b = new AbilityButton(5);
            Box(b.Root, Slot, Trim);
            b.Root.style.width = b.Root.style.height = ButtonSize;
            b.Root.style.marginLeft = b.Root.style.marginRight = 5;
            b.Root.style.marginTop = 24;
            b.Root.style.display = DisplayStyle.None;

            Cover(b.Name);
            b.Name.style.top = b.Name.style.bottom = 15; // clear of the key and the cost
            b.Name.style.marginTop = b.Name.style.marginBottom = 0;
            b.Name.style.fontSize = 12; // three lines fit: Sorrel's Dead Queens Garden
            b.Name.style.whiteSpace = WhiteSpace.Normal;
            b.Root.Add(b.Name);
            Cover(b.Sweep);
            b.Root.Add(b.Sweep);
            Cover(b.Seconds);
            b.Seconds.style.fontSize = 28;
            b.Seconds.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.Root.Add(b.Seconds);

            b.Key.text = key.GetBindingDisplayString();
            Corner(b.Key, top: true);
            b.Key.style.left = 4;
            b.Key.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.Root.Add(b.Key);
            Corner(b.Cost, top: false);
            b.Cost.style.right = 4;
            b.Cost.style.color = new Color(0.62f, 0.76f, 1f);
            b.Root.Add(b.Cost);

            var pips = new VisualElement();
            pips.style.position = Position.Absolute;
            pips.style.left = pips.style.right = 0;
            pips.style.bottom = -11;
            pips.style.flexDirection = FlexDirection.Row;
            pips.style.justifyContent = Justify.Center;
            for (int i = 0; i < b.Pips.Length; i++)
            {
                VisualElement pip = b.Pips[i] = new VisualElement();
                pip.style.width = 9;
                pip.style.height = 5;
                pip.style.marginLeft = pip.style.marginRight = 1;
                pip.style.backgroundColor = NoRank;
                pips.Add(pip);
            }
            b.Root.Add(pips);

            b.Level.style.position = Position.Absolute;
            b.Level.style.top = -32;
            b.Level.style.marginTop = b.Level.style.marginBottom = 0;
            b.Level.style.left = b.Level.style.right = 0;
            b.Level.style.fontSize = 24;
            b.Level.style.color = Gold;
            b.Level.style.unityTextAlign = TextAnchor.MiddleCenter;
            b.Level.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.Level.style.visibility = Visibility.Hidden;
            b.Level.style.paddingTop = b.Level.style.paddingBottom = 0;
            b.Root.Add(b.Level);
            return b;
        }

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
            bar.Add(label);
            return label;
        }

        private static void Cover(VisualElement element)
        {
            element.style.position = Position.Absolute;
            element.style.left = element.style.right = element.style.top = element.style.bottom = 0;
            element.style.paddingLeft = element.style.paddingRight = element.style.paddingTop = element.style.paddingBottom = 0;
            element.style.unityTextAlign = TextAnchor.MiddleCenter;
        }

        private static void Corner(Label label, bool top)
        {
            label.style.position = Position.Absolute;
            if (top) label.style.top = 1;
            else label.style.bottom = 1;
            label.style.fontSize = 13;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
        }

        private static void Scale(VisualElement fill, float share) => fill.style.scale = new Scale(new Vector3(share, 1f, 1f));

        private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        private static string Of(int part, int whole) => string.Format(CultureInfo.InvariantCulture, "{0} / {1}", part, whole);
    }
}
