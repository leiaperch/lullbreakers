using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Palette du prototype : encre noire sur béton, papier de ransom pour les cartes, trait blanc, et l'accent du champion
    /// (violet pour Rasp, rose Keena, citron Lathe, jaune Bodge, rouge Rally, cyan Mend).
    /// </summary>
    public static class Pal
    {
        public static readonly Color Ink = new Color32(0x0D, 0x0D, 0x0D, 255);
        public static readonly Color Bg = Ink;
        public static readonly Color Panel = new Color32(0x14, 0x14, 0x14, 235);
        public static readonly Color PanelHi = new Color32(0x22, 0x22, 0x24, 240);
        public static readonly Color Paper = new Color32(0xEF, 0xEC, 0xE4, 255);
        public static readonly Color Paper2 = new Color32(0xCF, 0xCA, 0xBE, 255);
        public static readonly Color Line = new Color32(0xF2, 0xF2, 0xF2, 255);
        public static readonly Color Text = new Color32(0xF2, 0xF2, 0xF2, 255);
        public static readonly Color Dim = new Color32(0xA4, 0xA4, 0xAC, 255);
        public static readonly Color OnAccent = Ink;
        public static readonly Color Danger = new Color32(0xFF, 0x2A, 0x2A, 255);
        public static readonly Color Good = new Color32(0x6F, 0xE0, 0x8A, 255);
        public static readonly Color Shade = new Color(0f, 0f, 0f, 0.82f);

        private static readonly Dictionary<string, (Color Accent, Color Ink)> Accents = new Dictionary<string, (Color, Color)>
        {
            ["rasp"] = (new Color32(0xB4, 0x6B, 0xFF, 255), new Color32(0x5B, 0x12, 0xC9, 255)),
            ["keena"] = (new Color32(0xFF, 0x2D, 0x8F, 255), new Color32(0xB3, 0x12, 0x5F, 255)),
            ["lathe"] = (new Color32(0xA6, 0xFF, 0x00, 255), new Color32(0x3D, 0x62, 0x00, 255)),
            ["bodge"] = (new Color32(0xFF, 0xE6, 0x00, 255), new Color32(0x6B, 0x5C, 0x00, 255)),
            ["rally"] = (new Color32(0xFF, 0x2A, 0x2A, 255), new Color32(0xB0, 0x08, 0x08, 255)),
            ["mend"] = (new Color32(0x19, 0xE6, 0xFF, 255), new Color32(0x00, 0x6D, 0x7A, 255)),
            ["fray"] = (new Color32(0xFF, 0x6A, 0x00, 255), new Color32(0x8A, 0x33, 0x00, 255)),
            ["tarry"] = (new Color32(0x2F, 0x5B, 0xFF, 255), new Color32(0x14, 0x31, 0x8F, 255)),
            ["crank"] = (new Color32(0xC2, 0x57, 0x1A, 255), new Color32(0x6B, 0x2C, 0x08, 255)),
            ["pager"] = (new Color32(0xFF, 0xB3, 0xD9, 255), new Color32(0x9C, 0x2F, 0x66, 255)),
            ["silt"] = (new Color32(0x6B, 0x6F, 0x2E, 255), new Color32(0x4A, 0x50, 0x20, 255)),
            ["rudie"] = (new Color32(0xB5, 0x8B, 0x2E, 255), new Color32(0x5E, 0x47, 0x10, 255)),
            ["knell"] = (new Color32(0x5E, 0x14, 0x22, 255), new Color32(0x4A, 0x0A, 0x14, 255)),
            ["veil"] = (new Color32(0x9D, 0xB0, 0xC0, 255), new Color32(0x3F, 0x55, 0x68, 255)),
        };

        private static Color _accent = new Color32(0xB4, 0x6B, 0xFF, 255);
        private static Color _accentInk = new Color32(0x5B, 0x12, 0xC9, 255);

        /// <summary>Accent vif, pour les boutons et les valeurs sur fond sombre.</summary>
        public static Color Accent => Fade(_accent);
        /// <summary>Même teinte assombrie, lisible sur le papier des cartes.</summary>
        public static Color AccentInk => Fade(_accentInk);

        public static Color AccentOf(string id) => Fade(Vivid(id));

        /// <summary>Accent du champion sans le délavage du silence : les haut-parleurs de la tour qui reprennent la couleur.</summary>
        public static Color Vivid(string id) => Accents.TryGetValue(id, out var pair) ? pair.Accent : _accent;

        private static float _grey;

        /// <summary>Délavage des accents, 0 (couleurs pleines) à 1 (gris) : le silence de The Lull.</summary>
        public static float Grey => _grey;

        public static void SetGrey(float amount) => _grey = Mathf.Clamp01(amount);

        private static Color Fade(Color c)
        {
            if (_grey <= 0f) return c;
            float luma = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            return Color.Lerp(c, new Color(luma, luma, luma, c.a), _grey);
        }

        public static Color AccentInkOf(string id) => Fade(Accents.TryGetValue(id, out var pair) ? pair.Ink : _accentInk);

        public static void SetChampion(string id)
        {
            if (id == null || !Accents.TryGetValue(id, out var pair)) return;
            _accent = pair.Accent;
            _accentInk = pair.Ink;
        }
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
        /// <summary>Anton est plus étroit et plus bas que le corps de texte : il se lit mieux un peu plus grand.</summary>
        private const float DisplayScale = 1.12f;
        private const float ScrollSpeed = 40f;

        private static Font _body;
        private static Font _display;
        private static Font _fallback;

        private static Font Fallback => _fallback != null ? _fallback : (_fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        /// <summary>Special Elite, la machine à écrire du proto, pour le texte courant.</summary>
        public static Font Font => _body != null ? _body : (_body = Resources.Load<Font>("Fonts/SpecialElite") ?? Fallback);

        /// <summary>Anton, les titres du proto : étroit et lourd, toujours en capitales.</summary>
        public static Font Display => _display != null ? _display : (_display = Resources.Load<Font>("Fonts/Anton") ?? Fallback);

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
            Size(rt, flexH: 0f);
            return rt;
        }

        /// <summary>Cadre à fond uni et trait fin, rangé en colonne.</summary>
        public static RectTransform Panel(Transform parent, string name, Color fill, Color? line = null, float spacing = 8f, int pad = 20)
        {
            var rt = Column(parent, name, spacing, pad);
            var img = rt.gameObject.AddComponent<PaperGraphic>();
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
            bool display = style == FontStyle.Bold;
            t.font = display ? Display : style == FontStyle.Italic ? Zine.Marker : Font;
            t.text = display ? text.ToUpperInvariant() : text;
            t.fontSize = display ? Mathf.RoundToInt(size * DisplayScale) : size;
            t.color = color ?? Pal.Text;
            t.alignment = anchor;
            t.fontStyle = FontStyle.Normal;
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

        /// <summary>
        /// Image qui couvre le parent en gardant ses proportions (le surplus est rogné). Posée derrière le reste, hors de la mise en page.
        /// Rend null quand il n'y a pas d'image.
        /// </summary>
        public static Image Cover(Transform parent, Sprite sprite, Color tint)
        {
            if (sprite == null) return null;
            if (parent.GetComponent<RectMask2D>() == null && parent.GetComponent<Mask>() == null) parent.gameObject.AddComponent<RectMask2D>();
            var rt = Node(parent, "Art");
            rt.SetAsFirstSibling();
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = tint;
            img.raycastTarget = false;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            var fit = rt.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = sprite.rect.width / sprite.rect.height;
            return img;
        }

        private static Sprite _disc;

        /// <summary>Le disque plein, pour les boutons d'ampli et les pastilles.</summary>
        public static Sprite DiscSprite => Disc;

        /// <summary>Disque plein à bord franc, généré une fois : sert de pastille (coût d'une carte).</summary>
        private static Sprite Disc
        {
            get
            {
                if (_disc != null) return _disc;
                const int size = 128;
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                float r = size / 2f;
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                        tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)));
                    }
                tex.Apply();
                return _disc = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
            }
        }

        /// <summary>Pastille ronde ancrée en bas à gauche du parent, hors de la mise en page, avec un nombre dessus.</summary>
        public static void Badge(Transform parent, string text, Color fill, Color ink, float diameter = 76f)
        {
            var rt = Node(parent, "Badge");
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Disc;
            img.color = fill;
            img.raycastTarget = false;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(8f, 8f);
            rt.sizeDelta = new Vector2(diameter, diameter);
            var label = Label(rt, text, Mathf.RoundToInt(diameter * 0.6f), ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(label.rectTransform);
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        /// <summary>Zone d'illustration qui prend la hauteur libre : l'image couvre la zone et le surplus est rogné.</summary>
        public static RectTransform ArtBox(Transform parent, Sprite sprite, Color tint, Color empty)
        {
            var rt = Node(parent, "ArtBox");
            var bg = rt.gameObject.AddComponent<Image>();
            bg.color = empty;
            bg.raycastTarget = false;
            Size(rt, flexW: 1f, flexH: 1f);
            Cover(rt, sprite, tint);
            return rt;
        }

        /// <summary>Étiquette de papier (ou d'encre) légèrement penchée, comme un bout collé sur la scène.</summary>
        public static Text Tag(Transform parent, string text, int size, float tilt, bool dark = false, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var rt = Node(parent, "Tag");
            var img = rt.gameObject.AddComponent<Image>();
            img.color = dark ? Pal.Ink : Pal.Paper;
            img.raycastTarget = false;
            var group = Group<HorizontalLayoutGroup>(rt, 0f, 10);
            group.childForceExpandHeight = true;
            Size(rt, flexW: 0f);
            rt.localRotation = Quaternion.Euler(0f, 0f, tilt);
            return Label(rt, text, size, dark ? Pal.Paper : Pal.Ink, anchor, FontStyle.Bold);
        }

        /// <summary>Image entière, à taille donnée, dans une mise en page.</summary>
        public static Image Picture(Transform parent, Sprite sprite, float w, float h, string name = "Picture")
        {
            var rt = Node(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            Size(rt, w, h);
            return img;
        }

        /// <summary>
        /// Bouton du proto : papier, trait d'encre, ombre dure ; le principal prend l'accent du champion et un texte blanc.
        /// Le nom du GameObject sert aux tests pour le retrouver.
        /// </summary>
        public static Button Button(Transform parent, string name, string text, Action onClick, bool primary = false, int size = Heading, float height = Touch)
        {
            var rt = Node(parent, name);
            var img = rt.gameObject.AddComponent<PaperGraphic>();
            img.color = primary ? Pal.Accent : Pal.Paper;
            Hard(rt.gameObject, 3f, ShadowOffset);
            var b = rt.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.colors = Tints();
            if (onClick != null) b.onClick.AddListener(() => onClick());
            Size(rt, h: height);
            var label = Label(rt, text, size, primary ? Pal.Text : Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(label.rectTransform);
            return b;
        }

        private const float ButtonIconInset = 22f;
        private const float ButtonIconSize = 46f;
        private const float ButtonIconGap = 10f;

        /// <summary>Icône à gauche du texte d'un bouton ; le texte est décalé pour ne pas la recouvrir.</summary>
        public static Image IconOn(Button button, Sprite sprite)
        {
            var rt = Node(button.transform, "Icon");
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.anchoredPosition = new Vector2(ButtonIconInset, 0f);
            rt.sizeDelta = new Vector2(ButtonIconSize, ButtonIconSize);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            var label = button.GetComponentInChildren<Text>();
            if (label != null) label.rectTransform.offsetMin = new Vector2(ButtonIconInset + ButtonIconSize + ButtonIconGap, label.rectTransform.offsetMin.y);
            return img;
        }

        private const float ShadowOffset = 6f;

        /// <summary>Trait d'encre autour de la forme et ombre dure décalée vers le bas à droite.</summary>
        public static void Hard(GameObject go, float line, float shadow)
        {
            var outline = go.AddComponent<Outline>();
            outline.effectColor = Pal.Ink;
            outline.effectDistance = new Vector2(line, -line);
            if (shadow <= 0f) return;
            var drop = go.AddComponent<Shadow>();
            drop.effectColor = Pal.Ink;
            drop.effectDistance = new Vector2(shadow, -shadow);
        }

        /// <summary>Aplat de papier (ou de bande) hors mise en page, collé aux bords du parent, aux bords déchirés.</summary>
        public static PaperGraphic Paper(Transform parent, string name, Color fill, bool tornTop, bool tornBottom, float amplitude = 8f, int seed = 1)
        {
            var rt = Node(parent, name);
            var g = rt.gameObject.AddComponent<PaperGraphic>();
            g.color = fill;
            g.raycastTarget = false;
            g.Configure(tornTop, tornBottom, amplitude, 22f, seed);
            return g;
        }

        /// <summary>Colonne sur papier déchiré : le fond est le premier enfant, hors de la mise en page.</summary>
        public static RectTransform Sheet(Transform parent, string name, Color fill, bool tornTop, bool tornBottom, float spacing = 12f, int pad = 24, float amplitude = 10f, int seed = 1)
        {
            var rt = Column(parent, name, spacing, pad);
            var g = rt.gameObject.AddComponent<PaperGraphic>();
            g.color = fill;
            g.Configure(tornTop, tornBottom, amplitude, 24f, seed);
            Hard(rt.gameObject, 3f, 0f);
            return rt;
        }

        /// <summary>Bande de ruban adhésif, inclinée, posée par-dessus (hors mise en page), centrée sur l'ancre.</summary>
        public static RectTransform Tape(Transform parent, Vector2 anchor, Vector2 offset, float length, float thickness, float angle)
        {
            var g = Paper(parent, "Tape", Zine.Tape, true, true, 5f, Mathf.RoundToInt(angle * 10f));
            var rt = g.rectTransform;
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.sizeDelta = new Vector2(thickness, length);
            rt.localRotation = Quaternion.Euler(0f, 0f, angle + 90f);
            return rt;
        }

        /// <summary>Hauteur d'une tuile en corps de police : <c>line-height: 1</c> plus le padding haut et la bordure du <c>.rz</c> du proto.</summary>
        private const float RansomTileHeight = 1.07f;

        /// <summary>Mot en lettres découpées : chaque lettre sur sa tuile de papier ou d'encre, un peu de travers.</summary>
        private static readonly Dictionary<(int size, char ch), Vector2> LetterSizes = new Dictionary<(int, char), Vector2>();

        /// <summary>
        /// Nom en lettres découpées, posé à la main (aucun LayoutGroup : leur reconstruction à chaque rendu coûtait plusieurs ms).
        /// La rangée fait la taille de son contenu ; les lettres sont calées à gauche, centrées en hauteur.
        /// </summary>
        public static RectTransform Ransom(Transform parent, string text, int size, float maxWidth = 0f, float spacing = 4f)
        {
            text = text.ToUpperInvariant();
            if (maxWidth > 0f)
            {
                float width = text.Length * (size * 0.58f + 14f + spacing);
                if (width > maxWidth) size = Mathf.Max(14, Mathf.FloorToInt(size * maxWidth / width));
            }
            int pad = Mathf.Max(2, size / 8);
            var row = Node(parent, "Ransom");
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 0.5f);
            int n = 0;
            float x = 0f, height = 0f;
            bool first = true;
            foreach (char ch in text)
            {
                if (!first) x += spacing;
                first = false;
                if (ch == ' ')
                {
                    x += size * 0.4f;
                    continue;
                }
                var tile = Node(row, "Letter");
                var fill = Zine.RansomFill(n);
                var img = tile.gameObject.AddComponent<Image>();
                img.color = fill;
                img.raycastTarget = false;
                var letter = Label(tile, ch.ToString(), size, fill == Pal.Ink ? Pal.Paper : Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                letter.horizontalOverflow = HorizontalWrapMode.Overflow;
                letter.verticalOverflow = VerticalWrapMode.Overflow;
                if (!LetterSizes.TryGetValue((size, ch), out var inner)) LetterSizes[(size, ch)] = inner = new Vector2(letter.preferredWidth, letter.preferredHeight);
                float w = inner.x + 2f * (pad + 2), h = size * RansomTileHeight;
                tile.anchorMin = tile.anchorMax = new Vector2(0f, 0.5f);
                tile.sizeDelta = new Vector2(w, h);
                tile.anchoredPosition = new Vector2(x + w / 2f, 0f);
                tile.localRotation = Quaternion.Euler(0f, 0f, Zine.Tilt(n));
                Stretch(letter.rectTransform);
                letter.rectTransform.offsetMin = new Vector2(pad + 2, 0f);
                letter.rectTransform.offsetMax = new Vector2(-(pad + 2), 0f);
                x += w;
                height = Mathf.Max(height, h);
                n++;
            }
            row.sizeDelta = new Vector2(x, height);
            var element = row.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = x;
            element.preferredHeight = height;
            return row;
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
