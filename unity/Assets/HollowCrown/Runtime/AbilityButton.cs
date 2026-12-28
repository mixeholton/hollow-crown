using System.Globalization;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// One ability on the player's panel: its picture, key, cost and rank; the sweep and the seconds while it cools, a
    /// flash when it is back; a shake when its key did nothing (<see cref="WhyNot"/>); under what is carried, how many are left in place of its rank; a beating gold + over it when it may be levelled. What bars it lies over the picture as a veil.
    /// </summary>
    public sealed class AbilityButton
    {
        public const float FlashSeconds = 0.4f, BeatSeconds = 1.1f, Beat = 0.09f, ShakeSeconds = 0.3f, ShakePixels = 5f;
        public static readonly Color NoVeil = new Color(0f, 0f, 0f, 0f), Unlearned = new Color(0.05f, 0.04f, 0.07f, 0.72f),
            Lacking = new Color(0.10f, 0.20f, 0.52f, 0.62f), Barred = new Color(0.45f, 0.10f, 0.10f, 0.55f), Cooling = new Color(0.05f, 0.04f, 0.07f, 0.35f);

        public readonly VisualElement Root = new VisualElement(), Veil = new VisualElement(), Flash = new VisualElement();
        public readonly PictureElement Picture = new PictureElement();
        public readonly SweepElement Sweep = new SweepElement();
        public readonly Label Key = new Label(), Cost = new Label(), Seconds = new Label(), Level = new Label("+");
        public readonly VisualElement[] Pips = new VisualElement[5];
        internal HudAbility Shown;
        private int _shownTenths;
        private double _readyAt = double.NegativeInfinity, _shookAt = double.NegativeInfinity;
        private float _flash, _beat = 1f, _aside;

        private readonly bool _always;

        /// <param name="size">Its side: less for what is carried than for an ability.</param>
        /// <param name="always">Its empty frame shows too: something may be chosen for it.</param>
        internal AbilityButton(InputAction key, float size, bool always = false) : this(KeyPress.NameOf(key), size, always) { }

        /// <param name="key">What to press, as it is written on it.</param>
        internal AbilityButton(string key, float size, bool always = false)
        {
            _always = always;
            OwnHudView.Box(Root, OwnHudView.Slot, OwnHudView.Trim);
            Root.style.width = Root.style.height = size;
            Root.style.marginLeft = Root.style.marginRight = 3;
            Root.style.marginTop = 24;
            Root.style.display = always ? DisplayStyle.Flex : DisplayStyle.None;
            foreach (VisualElement layer in new VisualElement[] { Picture, Veil, Sweep, Flash, Seconds })
            {
                OwnHudView.Cover(layer);
                layer.pickingMode = PickingMode.Ignore;
                Root.Add(layer);
            }
            Flash.style.backgroundColor = new Color(1f, 0.95f, 0.8f);
            Flash.style.opacity = 0f;
            Seconds.style.fontSize = Mathf.Round(size * 0.45f);
            Seconds.style.unityFontStyleAndWeight = FontStyle.Bold;
            Seconds.style.color = Color.white;
            OwnHudView.Shadowed(Seconds);

            Key.text = key;
            Corner(Key, top: true);
            if (Key.text.Length > 2) Key.style.fontSize = 11; // no letter: Space, Mouse 4
            Key.style.left = 0;
            Key.style.unityFontStyleAndWeight = FontStyle.Bold;
            Corner(Cost, top: false);
            Cost.style.right = 0;
            Cost.style.color = PaidInMana;
            Cost.style.display = DisplayStyle.None;
            Ranks();
            Plus(size);
        }

        /// <summary>What it is paid in is told by the number's colour, and in words by the text over it.</summary>
        internal static readonly Color PaidInMana = new Color(0.66f, 0.79f, 1f), PaidInHealth = new Color(1f, 0.62f, 0.56f);

        internal void Shake(double now) => _shookAt = now;

        /// <summary>The edge of the key that was pressed first of two: thick, and the button stands out from the others.</summary>
        public static readonly Color Lit = new Color(1f, 0.95f, 0.8f);
        public const float LitWidth = 5f, LitScale = 1.14f;
        private bool _begun;

        /// <param name="begun">It is the first of two keys, and waits for the second.</param>
        internal void Show(in HudAbility a, double now, bool begun = false)
        {
            ref HudAbility was = ref Shown;
            if (!ReferenceEquals(a.Definition, was.Definition))
            {
                Root.style.display = a.Definition == null && !_always ? DisplayStyle.None : DisplayStyle.Flex;
                Picture.Picture = a.Definition == null ? null : Client.Picture.Of(a.Definition.Id);
                for (int i = 0; i < Pips.Length; i++)
                    Pips[i].style.display = a.Definition != null && i < a.Definition.MaxRank ? DisplayStyle.Flex : DisplayStyle.None;
                _readyAt = double.NegativeInfinity;
            }
            else if (was.CooldownSeconds > 0f && !(a.CooldownSeconds > 0f)) _readyAt = now;
            if (a.CostsHealth != was.CostsHealth) Cost.style.color = a.CostsHealth ? PaidInHealth : PaidInMana;
            if (a.Cost != was.Cost)
            {
                Cost.text = a.Cost == 0 ? "" : a.Cost.ToString(CultureInfo.InvariantCulture);
                Cost.style.display = a.Cost == 0 ? DisplayStyle.None : DisplayStyle.Flex;
            }
            if (a.Rank != was.Rank)
                for (int i = 0; i < Pips.Length; i++) Pips[i].style.backgroundColor = i < a.Rank ? OwnHudView.Gold : OwnHudView.NoRank;
            if (a.CanLevel != was.CanLevel) Level.style.visibility = a.CanLevel ? Visibility.Visible : Visibility.Hidden;
            if (a.State != was.State || !ReferenceEquals(a.Definition, was.Definition)) Veil.style.backgroundColor = Over(a.State);
            if (begun != _begun)
            {
                Root.style.borderLeftWidth = Root.style.borderRightWidth = Root.style.borderTopWidth = Root.style.borderBottomWidth = begun ? LitWidth : 2f;
                Root.style.scale = new Scale(begun ? new Vector3(LitScale, LitScale, 1f) : Vector3.one);
            }
            if (a.State != was.State || a.Casting != was.Casting || begun != _begun)
                OwnHudView.Border(Root, (_begun = begun) ? Lit : a.Casting ? Color.white : a.State == AbilityState.Ready ? OwnHudView.Gold : OwnHudView.Trim);
            Sweep.Share = a.CooldownShare;
            int tenths = a.State == AbilityState.Cooling ? HudText.CooldownTenths(a.CooldownSeconds) : 0;
            if (tenths != _shownTenths)
            {
                _shownTenths = tenths;
                Seconds.text = tenths == 0 ? "" : HudText.Cooldown(a.CooldownSeconds);
            }
            float flash = 0.75f * Mathf.Clamp01(1f - (float)((now - _readyAt) / FlashSeconds));
            if (flash != _flash) Flash.style.opacity = _flash = flash;
            float beat = a.CanLevel ? 1f + Beat * (0.5f + 0.5f * Mathf.Sin((float)(now % BeatSeconds / BeatSeconds) * 2f * Mathf.PI)) : 1f;
            if (beat != _beat) Level.style.scale = new Scale(new Vector3(_beat = beat, beat, 1f));
            float shaken = Mathf.Clamp01((float)((now - _shookAt) / ShakeSeconds)), aside = shaken < 1f ? ShakePixels * (1f - shaken) * Mathf.Sin(shaken * 3f * 2f * Mathf.PI) : 0f;
            if (aside != _aside) Root.style.translate = new Translate(_aside = aside, 0f);
            was = a;
        }

        private static Color Over(AbilityState state) => state switch
        {
            AbilityState.Unlearned => Unlearned,
            AbilityState.NoneCarried => Unlearned,
            AbilityState.NoResource => Lacking,
            AbilityState.Blocked => Barred,
            AbilityState.Cooling => Cooling,
            _ => NoVeil,
        };

        private void Ranks()
        {
            var pips = new VisualElement();
            pips.style.position = Position.Absolute;
            pips.style.left = pips.style.right = 0;
            pips.style.bottom = -11;
            pips.style.flexDirection = FlexDirection.Row;
            pips.style.justifyContent = Justify.Center;
            for (int i = 0; i < Pips.Length; i++)
            {
                VisualElement pip = Pips[i] = new VisualElement();
                pip.style.width = 9;
                pip.style.height = 5;
                pip.style.marginLeft = pip.style.marginRight = 1;
                pip.style.backgroundColor = OwnHudView.NoRank;
                pips.Add(pip);
            }
            Root.Add(pips);
        }

        private const float PlusWidth = 54f;

        /// <summary>It stands out over the panel's edge: points to spend are not to be missed.</summary>
        private void Plus(float size)
        {
            OwnHudView.Box(Level, OwnHudView.Gold, new Color(1f, 0.95f, 0.8f));
            Level.usageHints = UsageHints.DynamicTransform;
            Level.style.position = Position.Absolute;
            Level.style.top = -46;
            Level.style.marginTop = Level.style.marginBottom = Level.style.marginLeft = Level.style.marginRight = 0;
            Level.style.left = (size - 4f - PlusWidth) / 2f; // from inside the border
            Level.style.width = PlusWidth;
            Level.style.height = 34;
            Level.style.fontSize = 32;
            Level.style.color = new Color(0.10f, 0.08f, 0.05f);
            Level.style.unityTextAlign = TextAnchor.MiddleCenter;
            Level.style.unityFontStyleAndWeight = FontStyle.Bold;
            Level.style.visibility = Visibility.Hidden;
            Level.style.paddingTop = Level.style.paddingBottom = Level.style.paddingLeft = Level.style.paddingRight = 0;
            Root.Add(Level);
        }

        /// <summary>A small dark tab in a corner, so that its letters are read on any picture.</summary>
        private void Corner(Label label, bool top)
        {
            label.style.position = Position.Absolute;
            if (top) label.style.top = 0;
            else label.style.bottom = 0;
            label.style.fontSize = 13;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = 4;
            label.style.paddingTop = label.style.paddingBottom = 0;
            label.style.backgroundColor = new Color(0.05f, 0.04f, 0.07f, 0.8f);
            Root.Add(label);
        }
    }
}
