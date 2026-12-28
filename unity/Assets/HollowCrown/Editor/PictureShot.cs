using System;
using System.Collections.Generic;
using System.Linq;
using HollowCrown.Client;
using HollowCrown.Sim.Setup;
using HollowCrown.View;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HollowCrown.Editor
{
    /// <summary>
    /// Every picture of the HUD on one sheet (tools/unity.sh shot), a Claimant's four side by side, what they can by nature, and then the Regalia.
    /// Nothing is ever drawn in a picture's corners: where something is, Unity drew a line that is not in the book.
    /// </summary>
    public static class PictureShot
    {
        private const float Side = 104f, Gap = 6f;

        /// <summary>How high a sheet of this width must be to hold them all.</summary>
        public static int Height(GameContent content, int width) =>
            Mathf.CeilToInt(Ids(content).Length / Mathf.Floor(width / (Side + Gap))) * (int)(Side + Gap);

        private static string[] Ids(GameContent content)
        {
            IEnumerable<string> abilities = Enumerable.Range(0, content.Claimants.Count).SelectMany(c => content.Claimants[c].Abilities.Concat(content.Claimants[c].Pairs)).Where(a => a != null).Select(a => a!.Id);
            IEnumerable<string> traits = Enumerable.Range(0, content.Claimants.Count).Select(c => TraitText.PictureOf(content.Claimants[c])).Where(t => t.Length > 0);
            return abilities.Concat(traits).Concat(Enumerable.Range(0, content.Regalia.Count).Select(i => content.Regalia[i].Id)).ToArray();
        }

        public static void Draw(GameContent content, RenderTexture target)
        {
            UIDocument document = OwnHudView.CreateDocument(null);
            PanelSettings settings = Object.Instantiate(document.panelSettings);
            settings.targetTexture = target;
            settings.scaleMode = PanelScaleMode.ConstantPixelSize;
            document.panelSettings = settings;
            var sheet = new VisualElement();
            sheet.style.position = Position.Absolute;
            sheet.style.left = sheet.style.right = sheet.style.top = sheet.style.bottom = 0;
            sheet.style.backgroundColor = Color.black;
            sheet.style.flexDirection = FlexDirection.Row;
            sheet.style.flexWrap = Wrap.Wrap;
            sheet.style.alignContent = Align.FlexStart;
            document.rootVisualElement.Add(sheet);
            var pictures = new List<PictureElement>();
            foreach (string id in Ids(content))
            {
                var element = new PictureElement { Picture = Picture.Of(id) };
                element.style.width = element.style.height = Side;
                element.style.marginRight = element.style.marginBottom = Gap;
                sheet.Add(element);
                pictures.Add(element);
            }
            RuntimePanels.Draw();
            RuntimePanels.Draw();
            string spoiled = string.Join(", ", pictures.Where(p => !CornersClear(target, p)).Select(p => p.Picture!.Id));
            Object.DestroyImmediate(document.gameObject);
            Object.DestroyImmediate(settings);
            if (spoiled != "") throw new InvalidOperationException("something is drawn in the corner of " + spoiled);
        }

        private static bool CornersClear(RenderTexture target, PictureElement element)
        {
            const int Size = 3;
            Rect r = element.worldBound;
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            var part = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGB24, false);
            part.ReadPixels(new Rect((int)r.x, target.height - (int)r.yMax, part.width, part.height), 0, 0);
            RenderTexture.active = previous;
            bool clear = true;
            // A pixel in from the edge, whose own is softened. All four corners alike, and none of them black: it was drawn.
            Color32 ground = part.GetPixel(part.width - 1 - Size, part.height - 1 - Size);
            for (int x = 1; x <= Size; x++)
                for (int y = 1; y <= Size; y++)
                    foreach (Vector2Int at in new[] { new Vector2Int(x, y), new Vector2Int(part.width - 1 - x, y), new Vector2Int(x, part.height - 1 - y), new Vector2Int(part.width - 1 - x, part.height - 1 - y) })
                    {
                        Color32 pixel = part.GetPixel(at.x, at.y);
                        clear &= Mathf.Abs(pixel.r - ground.r) + Mathf.Abs(pixel.g - ground.g) + Mathf.Abs(pixel.b - ground.b) < 12 && pixel.r + pixel.g + pixel.b > 15;
                    }
            Object.DestroyImmediate(part);
            return clear;
        }
    }
}
