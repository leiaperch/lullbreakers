using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>
    /// La tour de The Lull sur son affiche : cadrage sur la zone des haut-parleurs et points qui s'allument à la bascule.
    /// Les positions sont lues sur the_lull_zine_a (0 à 1, origine en haut à gauche), du haut vers le bas.
    /// </summary>
    public static class LullArt
    {
        /// <summary>Ligne de l'image placée au centre de la fenêtre de l'affiche.</summary>
        public const float FocusY = 0.29f;

        public static readonly Vector2[] Speakers =
        {
            new Vector2(0.596f, 0.175f), new Vector2(0.528f, 0.190f), new Vector2(0.421f, 0.193f), new Vector2(0.603f, 0.223f),
            new Vector2(0.421f, 0.228f), new Vector2(0.531f, 0.233f), new Vector2(0.405f, 0.257f), new Vector2(0.615f, 0.274f),
            new Vector2(0.528f, 0.292f), new Vector2(0.395f, 0.308f), new Vector2(0.622f, 0.334f), new Vector2(0.531f, 0.337f),
            new Vector2(0.638f, 0.392f),
        };

        /// <summary>Recentre l'image de la tour sur la zone des haut-parleurs (la fenêtre de l'affiche est bien plus large que haute).</summary>
        public static void Frame(Image art)
        {
            var rt = art.rectTransform;
            rt.anchoredPosition = new Vector2(0f, -(0.5f - FocusY) * rt.sizeDelta.y);
        }

        /// <summary>Allume les haut-parleurs de la bascule, dans la couleur du champion ; rend leur nombre.</summary>
        public static int Light(Image art, int voice, Color color, float size)
        {
            int lit = LullStaging.LitSpeakers(voice, Speakers.Length);
            for (int i = 0; i < lit; i++)
            {
                var dot = Ui.Picture(art.transform, Ui.DiscSprite, size, size, "Speaker");
                dot.color = color;
                var rt = dot.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(Speakers[i].x, 1f - Speakers[i].y);
                rt.anchoredPosition = Vector2.zero;
                var ring = dot.gameObject.AddComponent<Outline>();
                ring.effectColor = Pal.Ink;
                ring.effectDistance = new Vector2(size * 0.12f, -size * 0.12f);
            }
            return lit;
        }

        /// <summary>Bannière des annonces : les slogans défilent ; sans animation, le premier reste fixe.</summary>
        public static SloganBanner Banner(Text text)
        {
            var banner = text.transform.parent.gameObject;
            if (banner.GetComponent<RectMask2D>() == null) banner.AddComponent<RectMask2D>();
            var scroll = banner.AddComponent<SloganBanner>();
            scroll.Setup(text);
            return scroll;
        }
    }

    /// <summary>Texte qui défile en boucle de droite à gauche dans la bannière.</summary>
    public sealed class SloganBanner : MonoBehaviour
    {
        public const string Separator = "   ///   ";
        public const float Speed = 110f;

        private Text _text;
        private float _start;

        public bool Scrolling { get; private set; }

        public void Setup(Text text)
        {
            _text = text;
            _start = text.rectTransform.anchoredPosition.x;
            string all = string.Join(Separator, LullStaging.Slogans);
            Scrolling = !Motion.Reduced;
            if (!Scrolling)
            {
                text.text = LullStaging.Slogans[0];
                return;
            }
            text.alignment = TextAnchor.MiddleLeft;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.resizeTextForBestFit = false;
            text.text = all + Separator + all;
        }

        private void Update()
        {
            if (!Scrolling || _text == null) return;
            float period = _text.preferredWidth * 0.5f;
            if (period <= 1f) return;
            var rt = _text.rectTransform;
            float x = rt.anchoredPosition.x - Speed * Time.unscaledDeltaTime;
            if (x < _start - period) x += period;
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
        }
    }
}
