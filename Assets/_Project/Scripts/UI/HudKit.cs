using System;
using ProjectJ.Gameplay;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectJ.UI
{
    /// <summary>Tiny code-built UI toolkit for the prototype HUD (legacy uGUI Text, placeholder sprites).</summary>
    internal static class HudKit
    {
        public static Font Font => GameFonts.Ui;

        public static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static void Anchor(RectTransform rt, Vector2 anchor, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        public static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>
        /// Every UI font size is scaled by this (rich-text &lt;size=&gt; tags in the sources are written pre-scaled).
        /// Slightly smaller than the raw numbers so dense panels breathe.
        /// </summary>
        public const float TextScale = 0.9f;

        public static int ScaledFont(int size) => Mathf.Max(10, Mathf.RoundToInt(size * TextScale));

        public static Text NewText(string name, Transform parent, int size, TextAnchor align)
        {
            var rt = NewRect(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.fontSize = ScaledFont(size);
            t.alignment = align;
            t.color = Color.white;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        public static void AddOutline(Text t)
        {
            var o = t.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.8f);
            o.effectDistance = new Vector2(2f, -2f);
        }

        public static Image NewImage(string name, Transform parent, Color color, Sprite sprite = null)
        {
            var img = NewRect(name, parent).gameObject.AddComponent<Image>();
            img.sprite = sprite != null ? sprite : PlaceholderSprites.White;
            img.color = color;
            return img;
        }

        /// <summary>Rectangular button with a centred label.</summary>
        public static (Button button, Image background, Text label) NewButton(Transform parent, string name, string text,
            int fontSize, Color color, Action onClick)
        {
            var bg = NewImage(name, parent, color);
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            var label = NewText("Label", bg.transform, fontSize, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            label.text = text;
            AddOutline(label);
            return (button, bg, label);
        }

        /// <summary>
        /// Icon tile: <paramref name="icon"/> on top, small caption under it (menu grid, HUD shortcuts).
        /// Background colour is faint so the icon reads; pass <paramref name="caption"/> null for icon only.
        /// </summary>
        public static (Button button, Image background, Text label, Image icon) IconButton(Transform parent, string name, Sprite icon,
            string caption, Vector2 size, Action onClick, Color? background = null, int fontSize = 22)
        {
            var bg = NewImage(name, parent, background ?? new Color(0.1f, 0.12f, 0.16f, 0.72f));
            bg.rectTransform.sizeDelta = size;
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            var img = NewImage("Icon", bg.transform, Color.white, icon);
            img.raycastTarget = false;
            img.preserveAspect = true;
            float iconSize = Mathf.Min(size.x, size.y) * (caption != null ? 0.58f : 0.72f);
            var irt = img.rectTransform;
            irt.anchorMin = irt.anchorMax = new Vector2(0.5f, caption != null ? 0.6f : 0.5f);
            irt.pivot = new Vector2(0.5f, 0.5f);
            irt.anchoredPosition = Vector2.zero;
            irt.sizeDelta = new Vector2(iconSize, iconSize);
            Text label = null;
            if (caption != null)
            {
                label = NewText("Label", bg.transform, fontSize, TextAnchor.LowerCenter);
                var lrt = label.rectTransform;
                lrt.anchorMin = new Vector2(0f, 0f);
                lrt.anchorMax = new Vector2(1f, 0f);
                lrt.pivot = new Vector2(0.5f, 0f);
                lrt.anchoredPosition = new Vector2(0f, 4f);
                lrt.sizeDelta = new Vector2(0f, fontSize + 6f);
                label.text = caption;
                AddOutline(label);
            }
            return (button, bg, label, img);
        }

        /// <summary>Small red notification dot in a tile's top-right corner (hidden by default).</summary>
        public static Image Dot(Transform parent)
        {
            var dot = NewImage("Dot", parent, new Color(1f, 0.25f, 0.2f), PlaceholderSprites.SoftCircle);
            Anchor(dot.rectTransform, new Vector2(1f, 1f), new Vector2(-8f, -8f), new Vector2(24f, 24f));
            dot.raycastTarget = false;
            dot.enabled = false;
            return dot;
        }
    }

    /// <summary>Shared top-of-screen layout: the top-right icon row (가방 · 뽑기 · 과제 · 메뉴) and what sits under it.</summary>
    internal static class HudTop
    {
        /// <summary>Height reserved at the top-right for the icon row; the minimap, side tabs and side panels start below it.</summary>
        public const float IconRowHeight = 92f;
        public const float IconSize = 80f, IconStep = 90f, IconY = -48f;

        /// <summary>Minimap frame (top-right, right edge, under the icon row).</summary>
        public const float MapFrame = 246f, MapTop = IconRowHeight + 8f;
        public static float MapX => -30f - MapFrame * 0.5f;
        public static float MapY => -MapTop - MapFrame * 0.5f;

        /// <summary>Side-tab column (과제 · 탐지) just left of the minimap.</summary>
        public const float SideTabSize = 76f, SideTabStep = 84f;
        public static float SideTabX => -30f - MapFrame - 10f - SideTabSize * 0.5f;
        public static float SideTabY(int index) => -MapTop - SideTabSize * 0.5f - SideTabStep * index;

        /// <summary>The side-tab panel (탐지 목록 / 과제 추적) sits left of the column, top aligned with it.</summary>
        public const float SidePanelRight = 30f + MapFrame + 10f + SideTabSize + 10f, SidePanelTop = MapTop;

        /// <summary>Centre x (anchored top-right) of icon <paramref name="index"/>, 0 = rightmost.</summary>
        public static float IconX(int index) => -30f - IconSize * 0.5f - IconStep * index;
    }
}
