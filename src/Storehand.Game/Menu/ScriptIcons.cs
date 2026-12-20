using System;
using UnityEngine;
using UnityEngine.UI;

namespace Storehand.Menu
{
    public sealed partial class ScriptMenuWindow
    {
        // Keep the native rectangular button frame, hover state and click target.
        private static void AddScriptAction(CustomUIBuilder b, string id, string tooltip, Sprite sprite, Action click)
        {
            b.AddButton("", click, id).WithTooltip(tooltip);
            var button = b.Last;
            var icon = new GameObject("icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            icon.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            icon.rectTransform.SetParent(button.root.transform, false);
            icon.rectTransform.sizeDelta = new Vector2(18f, 18f);
            icon.raycastTarget = false;
            icon.sprite = sprite;
            if (button.text != null) icon.color = button.text.color;
        }
    }

    // Small pixel masks shared across window rebuilds, independent of font glyph coverage.
    internal static class ScriptIcons
    {
        internal static readonly Sprite New = Create("new",
            ".....##.....",
            ".....##.....",
            ".....##.....",
            ".....##.....",
            ".....##.....",
            "############",
            "############",
            ".....##.....",
            ".....##.....",
            ".....##.....",
            ".....##.....",
            ".....##.....");

        internal static readonly Sprite Refresh = Create("refresh",
            "....####..##",
            "..##########",
            ".###....####",
            ".##.....####",
            "##.....#####",
            "##..........",
            "..........##",
            "#####.....##",
            "####.....##.",
            "####....###.",
            "##########..",
            "##..####....");

        internal static readonly Sprite Status = Create("status",
            "............",
            "##..########",
            "##..########",
            "............",
            "............",
            "##..########",
            "##..########",
            "............",
            "............",
            "##..########",
            "##..########",
            "............");

        private static Sprite Create(string name, params string[] rows)
        {
            int size = rows.Length;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { name = "storehand." + name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    texture.SetPixel(x, size - y - 1, rows[y][x] == '#' ? Color.white : Color.clear);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(.5f, .5f),
                100f, 0, SpriteMeshType.FullRect);
        }
    }
}
