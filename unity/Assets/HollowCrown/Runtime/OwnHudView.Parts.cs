using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>What the panel is put together from: boxes, bars and letters, for other parts of the HUD too.</summary>
    public sealed partial class OwnHudView
    {
        internal static T Box<T>(T element, Color back, Color border) where T : VisualElement
        {
            element.style.backgroundColor = back;
            element.style.borderLeftWidth = element.style.borderRightWidth = element.style.borderTopWidth = element.style.borderBottomWidth = 2;
            Border(element, border);
            return element;
        }

        internal static void Border(VisualElement element, Color colour) =>
            element.style.borderLeftColor = element.style.borderRightColor = element.style.borderTopColor = element.style.borderBottomColor = colour;

        internal static VisualElement Bar(float height, float below)
        {
            VisualElement bar = Box(new VisualElement(), Slot, Trim);
            bar.style.height = height;
            bar.style.marginBottom = below;
            return bar;
        }

        /// <summary>A bar's filling, scaled from its left end: no new layout as it changes.</summary>
        internal static VisualElement Fill(VisualElement bar, Color colour)
        {
            var fill = new VisualElement { usageHints = UsageHints.DynamicTransform };
            fill.style.position = Position.Absolute;
            fill.style.left = fill.style.right = fill.style.top = fill.style.bottom = 0;
            fill.style.backgroundColor = colour;
            fill.style.transformOrigin = new TransformOrigin(Length.Percent(0), Length.Percent(50), 0);
            bar.Add(fill);
            return fill;
        }

        internal static Label Over(VisualElement bar)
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

        internal static void Scale(VisualElement fill, float share) => fill.style.scale = new Scale(new Vector3(share, 1f, 1f));

        internal static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        internal static string Of(int part, int whole) => string.Format(CultureInfo.InvariantCulture, "{0} / {1}", part, whole);
    }
}
