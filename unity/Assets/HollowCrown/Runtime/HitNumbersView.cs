using System;
using System.Globalization;
using HollowCrown.Client;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>
    /// The numbers of a <see cref="HitScene"/> (M7): what the player hit for, beside the body it hit, rising and fading;
    /// a big one larger; under a kill's, the gold it paid. Labels made once, over the bars and under the rest of the HUD.
    /// Call <see cref="Apply"/> after the camera has moved. A number's text is made when it is first shown and kept.
    /// </summary>
    public sealed class HitNumbersView
    {
        public static readonly Color Colour = new Color32(244, 240, 230, 255), BigColour = new Color32(255, 214, 140, 255), GoldColour = new Color32(255, 180, 84, 255);
        public const int Size = 20, BigSize = 32, GoldSize = 17;
        /// <summary>HUD units it rises while it is shown.</summary>
        public const float Rise = 44f;
        /// <summary>When it begins to fade, as a share of its time.</summary>
        public const float FadeFrom = 0.55f;
        /// <summary>Where on a body it starts, in metres over the ground.</summary>
        public const float Chest = 1.2f;
        public const float Width = 120f, Line = 38f;

        private sealed class Number
        {
            public readonly Label Amount = Make(Size), Gold = Make(GoldSize);
            public int Shown = -1, Paid = -1;
            public bool Big;
            public bool On, GoldOn;
        }

        private readonly Number[] _numbers = new Number[HitScene.MaxPops];
        private readonly string?[] _texts = new string?[4096], _gold = new string?[512];

        /// <param name="screen">The HUD's screen (<see cref="OwnHudView.Screen"/>), with the bars on it already.</param>
        public HitNumbersView(VisualElement screen)
        {
            if (screen == null) throw new ArgumentNullException(nameof(screen));
            Layer = new VisualElement { name = "hits", pickingMode = PickingMode.Ignore };
            Layer.style.position = Position.Absolute;
            Layer.style.left = Layer.style.right = Layer.style.top = Layer.style.bottom = 0;
            screen.Insert(screen.IndexOf(screen.Q("bars")) + 1, Layer);
            for (int i = 0; i < _numbers.Length; i++)
            {
                _numbers[i] = new Number();
                _numbers[i].Gold.style.color = GoldColour;
                Layer.Add(_numbers[i].Amount);
                Layer.Add(_numbers[i].Gold);
            }
        }

        public VisualElement Layer { get; }
        /// <summary>How many numbers are on screen.</summary>
        public int Count { get; private set; }
        public Label Amount(int index) => _numbers[index].Amount;
        public Label Gold(int index) => _numbers[index].Gold;

        public void Apply(HitScene hits, Camera camera)
        {
            if (hits == null) throw new ArgumentNullException(nameof(hits));
            if (camera == null) throw new ArgumentNullException(nameof(camera));
            Count = 0;
            Rect whole = Layer.contentRect;
            Matrix4x4 toClip = camera.projectionMatrix * camera.worldToCameraMatrix;
            bool laid = whole.width > 0f && whole.height > 0f; // not before the first layout
            for (int i = 0; i < _numbers.Length; i++)
            {
                bool on = laid && i < hits.PopCount && Show(_numbers[i], in hits.Pop(i), toClip, whole);
                if (on) Count++;
                Turn(_numbers[i], on, on && hits.Pop(i).Gold > 0);
            }
        }

        private bool Show(Number n, in ScenePop pop, in Matrix4x4 toClip, Rect whole)
        {
            Vector3 beside = MapSpace.ToWorld(pop.Position, Chest);
            Vector4 clip = toClip * new Vector4(beside.x + pop.Radius, beside.y, beside.z, 1f);
            if (!(clip.w > 0f)) return false; // behind the camera
            float x = (clip.x / clip.w * 0.5f + 0.5f) * whole.width, y = (0.5f - clip.y / clip.w * 0.5f) * whole.height;
            if (x < 0f || x > whole.width || y < 0f || y > whole.height) return false;

            if (n.Shown != pop.Amount) n.Amount.text = Text(_texts, n.Shown = pop.Amount, "");
            if (n.Big != pop.Big)
            {
                n.Big = pop.Big;
                n.Amount.style.fontSize = pop.Big ? BigSize : Size;
                n.Amount.style.color = pop.Big ? BigColour : Colour;
            }
            float share = Mathf.Clamp01(pop.Age / HitScene.PopSeconds);
            float up = Rise * (1f - (1f - share) * (1f - share)); // fast at first
            float opacity = share < FadeFrom ? 1f : (1f - share) / (1f - FadeFrom);
            n.Amount.style.translate = new Translate(x + 6f, y - Line * 0.5f - up);
            n.Amount.style.opacity = opacity;
            if (pop.Gold <= 0) return true;
            if (n.Paid != pop.Gold) n.Gold.text = Text(_gold, n.Paid = pop.Gold, "+");
            n.Gold.style.translate = new Translate(x + 6f, y - Line * 0.5f - up + Line * 0.62f);
            n.Gold.style.opacity = opacity;
            return true;
        }

        private static void Turn(Number n, bool on, bool gold)
        {
            if (n.On != on) n.Amount.style.display = (n.On = on) ? DisplayStyle.Flex : DisplayStyle.None;
            if (n.GoldOn != gold) n.Gold.style.display = (n.GoldOn = gold) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        private static string Text(string?[] made, int number, string before)
        {
            if ((uint)number >= (uint)made.Length) return before + number.ToString(CultureInfo.InvariantCulture);
            return made[number] ??= before + number.ToString(CultureInfo.InvariantCulture);
        }

        private static Label Make(int size)
        {
            var label = new Label { usageHints = UsageHints.DynamicTransform, pickingMode = PickingMode.Ignore };
            label.style.position = Position.Absolute;
            label.style.left = label.style.top = 0;
            label.style.width = Width;
            label.style.height = Line;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
            label.style.fontSize = size;
            label.style.color = Colour;
            label.style.unityTextAlign = TextAnchor.MiddleLeft;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.textShadow = new TextShadow { offset = new Vector2(1.5f, 2f), blurRadius = 2f, color = new Color(0.04f, 0.035f, 0.055f, 1f) };
            label.style.display = DisplayStyle.None;
            return label;
        }
    }
}
