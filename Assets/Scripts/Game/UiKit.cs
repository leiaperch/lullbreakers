using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    /// <summary>Palette de l'interface : fond noir, trait blanc, un accent ambre pour l'action et un rouge pour le danger.</summary>
    public static class Pal
    {
        public static readonly Color Bg = new Color32(0x0C, 0x0C, 0x0E, 255);
        public static readonly Color Panel = new Color32(0x17, 0x17, 0x1B, 255);
        public static readonly Color PanelHi = new Color32(0x26, 0x26, 0x2C, 255);
        public static readonly Color Line = new Color32(0xF2, 0xF2, 0xF2, 255);
        public static readonly Color Text = new Color32(0xF2, 0xF2, 0xF2, 255);
        public static readonly Color Dim = new Color32(0xA4, 0xA4, 0xAC, 255);
        public static readonly Color Accent = new Color32(0xFF, 0xB8, 0x00, 255);
        public static readonly Color OnAccent = new Color32(0x0C, 0x0C, 0x0E, 255);
        public static readonly Color Danger = new Color32(0xFF, 0x52, 0x40, 255);
        public static readonly Color Good = new Color32(0x6F, 0xE0, 0x8A, 255);
        public static readonly Color Shade = new Color(0f, 0f, 0f, 0.82f);
    }

    /// <summary>Petits constructeurs de uGUI en code : mises en page par groupes, boutons rectangulaires, défilement.</summary>
    public static class Ui
    {
        public const int Body = 32;
        public const int Small = 26;
        public const int Title = 64;
        public const int Heading = 44;
        public const float Touch = 120f;
        private const float LineWidth = 3f;
        private const float ScrollSpeed = 40f;

        private static Font _font;
        public static Font Font => _font != null ? _font : (_font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public static LayoutElement Size(Component c, float w = -1f, float h = -1f, float flexW = -1f, float flexH = -1f)
        {
            var el = c.gameObject.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            if (w >= 0) el.preferredWidth = w;
            if (h >= 0) el.preferredHeight = h;
            if (flexW >= 0) el.flexibleWidth = flexW;
            if (flexH >= 0) el.flexibleHeight = flexH;
            return el;
        }

        private static T Group<T>(RectTransform rt, float spacing, int pad) where T : HorizontalOrVerticalLayoutGroup
        {
            var g = rt.gameObject.AddComponent<T>();
            g.spacing = spacing;
            g.padding = new RectOffset(pad, pad, pad, pad);
            g.childControlWidth = true;
            g.childControlHeight = true;
            g.childForceExpandWidth = true;
            g.childForceExpandHeight = false;
            g.childAlignment = TextAnchor.UpperLeft;
            return g;
        }

        public static RectTransform Column(Transform parent, string name, float spacing = 12f, int pad = 0)
        {
            var rt = Node(parent, name);
            Group<VerticalLayoutGroup>(rt, spacing, pad);
            return rt;
        }

        public static RectTransform Row(Transform parent, string name, float spacing = 12f, int pad = 0)
        {
            var rt = Node(parent, name);
            var g = Group<HorizontalLayoutGroup>(rt, spacing, pad);
            g.childForceExpandHeight = true;
            g.childForceExpandWidth = false;
            return rt;
        }

        /// <summary>Cadre à fond uni et trait fin, rangé en colonne.</summary>
        public static RectTransform Panel(Transform parent, string name, Color fill, Color? line = null, float spacing = 8f, int pad = 20)
        {
            var rt = Column(parent, name, spacing, pad);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = fill;
            if (line.HasValue)
            {
                var outline = rt.gameObject.AddComponent<Outline>();
                outline.effectColor = line.Value;
                outline.effectDistance = new Vector2(LineWidth, -LineWidth);
            }
            return rt;
        }

        public static Text Label(Transform parent, string text, int size = Body, Color? color = null, TextAnchor anchor = TextAnchor.UpperLeft, FontStyle style = FontStyle.Normal)
        {
            var rt = Node(parent, "Label");
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color ?? Pal.Text;
            t.alignment = anchor;
            t.fontStyle = style;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        public static Image Block(Transform parent, string name, Color color, float w = -1f, float h = -1f)
        {
            var rt = Node(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            Size(rt, w, h);
            return img;
        }

        /// <summary>Bouton rectangulaire ; le nom du GameObject sert aux tests pour le retrouver.</summary>
        public static Button Button(Transform parent, string name, string text, Action onClick, bool primary = false, int size = Heading, float height = Touch)
        {
            var rt = Node(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = primary ? Pal.Accent : Pal.PanelHi;
            var outline = rt.gameObject.AddComponent<Outline>();
            outline.effectColor = primary ? Pal.Accent : Pal.Line;
            outline.effectDistance = new Vector2(LineWidth, -LineWidth);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.colors = Tints();
            if (onClick != null) b.onClick.AddListener(() => onClick());
            Size(rt, h: height);
            var label = Label(rt, text, size, primary ? Pal.OnAccent : Pal.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(label.rectTransform);
            return b;
        }

        private static ColorBlock Tints() => new ColorBlock
        {
            normalColor = Color.white,
            highlightedColor = Color.white,
            pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f),
            selectedColor = Color.white,
            disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.7f),
            colorMultiplier = 1f,
            fadeDuration = 0.05f,
        };

        /// <summary>Zone défilante ; rend le contenu, où ranger les éléments.</summary>
        public static RectTransform Scroll(Transform parent, string name, bool vertical, float spacing = 12f, int pad = 0)
        {
            var root = Node(parent, name);
            var scroll = root.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = !vertical;
            scroll.vertical = vertical;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = ScrollSpeed;
            var view = Node(root, "View");
            Stretch(view);
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            var content = Node(view, "Content");
            content.anchorMin = vertical ? new Vector2(0, 1) : new Vector2(0, 0);
            content.anchorMax = vertical ? new Vector2(1, 1) : new Vector2(0, 1);
            content.pivot = new Vector2(0, 1);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            if (vertical)
            {
                Group<VerticalLayoutGroup>(content, spacing, pad);
                content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            else
            {
                var g = Group<HorizontalLayoutGroup>(content, spacing, pad);
                g.childForceExpandWidth = false;
                g.childForceExpandHeight = true;
                content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            scroll.viewport = view;
            scroll.content = content;
            return content;
        }

        /// <summary>Jauge : fond sombre et remplissage à `ratio` (0 à 1).</summary>
        public static void Bar(Transform parent, float ratio, Color fill, float height = 22f)
        {
            var back = Block(parent, "Bar", Pal.PanelHi, h: height);
            var fillRt = Node(back.transform, "Fill");
            var img = fillRt.gameObject.AddComponent<Image>();
            img.color = fill;
            img.raycastTarget = false;
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
        }
    }
}
