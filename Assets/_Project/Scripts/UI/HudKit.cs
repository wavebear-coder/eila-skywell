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
    }
}
