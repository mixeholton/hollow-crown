using UnityEngine;
using UnityEngine.UIElements;

namespace HollowCrown.View
{
    /// <summary>What the whole-screen pages are put together from: words and boxes at a place of their own.</summary>
    internal static class PageParts
    {
        public static readonly Color Back = new Color(0.045f, 0.038f, 0.058f), Quiet = new Color(0.66f, 0.62f, 0.56f), Glow = new Color(1f, 0.71f, 0.33f);

        /// <summary>Over the whole of the document, and dark.</summary>
        public static VisualElement Page(VisualElement root, string name)
        {
            var page = new VisualElement { name = name };
            page.style.position = Position.Absolute;
            page.style.left = page.style.right = page.style.top = page.style.bottom = 0;
            page.style.backgroundColor = Back;
            root.Add(page);
            return page;
        }

        public static T At<T>(T element, float left, float top) where T : VisualElement
        {
            element.style.position = Position.Absolute;
            element.style.left = left;
            element.style.top = top;
            return element;
        }

        public static T Sized<T>(T element, float width, float height) where T : VisualElement
        {
            element.style.width = width;
            element.style.height = height;
            return element;
        }

        /// <summary>Something to press, its words in the middle.</summary>
        public static VisualElement Button(float width, float height)
        {
            VisualElement box = Sized(OwnHudView.Box(new VisualElement(), OwnHudView.Slot, OwnHudView.Trim), width, height);
            box.style.position = Position.Absolute;
            box.style.alignItems = Align.Center;
            box.style.justifyContent = Justify.Center;
            return box;
        }

        public static Label Words(string text, int size, Color colour)
        {
            Label label = Line(text, size, colour);
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }

        public static Label Line(string text, int size, Color colour, bool bold = false)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.style.fontSize = size;
            label.style.color = colour;
            label.style.marginLeft = label.style.marginRight = label.style.marginTop = label.style.marginBottom = 0;
            label.style.paddingLeft = label.style.paddingRight = label.style.paddingTop = label.style.paddingBottom = 0;
            if (bold) label.style.unityFontStyleAndWeight = FontStyle.Bold;
            return label;
        }

        /// <summary>Where on a page the pointer is, which counts from the bottom left of the screen; null before the page has a size.</summary>
        public static Vector2? Place(VisualElement page, Vector2 pointer, float screenWidth, float screenHeight)
        {
            Rect whole = page.worldBound;
            if (!(whole.width > 0f) || !(screenWidth > 0f) || !(screenHeight > 0f)) return null;
            return new Vector2(whole.x + pointer.x / screenWidth * whole.width, whole.y + (1f - pointer.y / screenHeight) * whole.height);
        }
    }
}
