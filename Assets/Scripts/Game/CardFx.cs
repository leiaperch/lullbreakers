using UnityEngine;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    internal static class FxDestroy
    {
        /// <summary>Détruit tout de suite hors lecture (tests, captures), à la fin de l'image en jeu.</summary>
        public static void Now(Object o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
    }

    /// <summary>Dos d'une carte : l'image du champion portée, ou le dos d'origine (fond sombre, bord papier, bande de ruban).</summary>
    public static class CardBack
    {
        private static readonly Color Dark = new Color32(0x1B, 0x1B, 0x21, 255);

        public static RectTransform Make(Transform parent, Sprite sprite)
        {
            var rt = Ui.Node(parent, "Back");
            Ui.Stretch(rt);
            var outer = rt.gameObject.AddComponent<Image>();
            outer.raycastTarget = false;
            if (sprite != null)
            {
                outer.sprite = sprite;
                outer.color = Color.white;
                return rt;
            }
            outer.color = Pal.Paper;
            var inner = Ui.Node(rt, "Inner");
            Ui.Stretch(inner);
            inner.offsetMin = new Vector2(3f, 3f);
            inner.offsetMax = new Vector2(-3f, -3f);
            var fill = inner.gameObject.AddComponent<Image>();
            fill.color = Dark;
            fill.raycastTarget = false;
            var tape = Ui.Node(inner, "Tape");
            tape.anchorMin = new Vector2(0.32f, 0.4f);
            tape.anchorMax = new Vector2(0.68f, 0.62f);
            tape.offsetMin = tape.offsetMax = Vector2.zero;
            tape.localRotation = Quaternion.Euler(0f, 0f, 8f);
            var tapeImage = tape.gameObject.AddComponent<Image>();
            tapeImage.color = Pal.Accent;
            tapeImage.raycastTarget = false;
            return rt;
        }
    }

    /// <summary>
    /// Carte piochée : elle part de la pioche en dos, plane au-dessus de sa place, puis se retourne de face et se pose.
    /// Proto : `Fx.deal` (360 ms + 150 ms ; arrivée à 0,42, retournement de 0,55 à 0,92, tranche à 0,725).
    /// </summary>
    public sealed class DealFlip : MonoBehaviour
    {
        public const float Seconds = 0.51f;
        public const float ArriveAt = 0.42f;
        public const float TurnStart = 0.55f;
        public const float EdgeAt = 0.725f;
        public const float TurnEnd = 0.92f;
        public const float FromScale = 0.9f;
        public const float HoverPx = 30f;
        public Vector2 FromOffset;
        public float Delay;
        public Sprite BackSprite;
        private RectTransform _rt;
        private CanvasGroup _group;
        private RectTransform _back;
        private Vector2 _pos;
        private float _t;
        private bool _ready;

        private void Init()
        {
            if (_ready) return;
            _ready = true;
            _rt = (RectTransform)transform;
            _pos = _rt.anchoredPosition;
            _group = gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _back = CardBack.Make(_rt, BackSprite);
        }

        private void Start()
        {
            Init();
            if (Motion.Reduced) { Finish(); return; }
            Apply(-Delay);
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            Apply(_t - Delay);
        }

        /// <summary>Banc et captures : place la carte à l'instant t (secondes).</summary>
        public void Scrub(float t)
        {
            Init();
            _t = t + Delay;
            Apply(t);
        }

        private void Finish()
        {
            _rt.anchoredPosition = _pos;
            _rt.localScale = Vector3.one;
            if (_back != null) FxDestroy.Now(_back.gameObject);
            if (_group != null) { _group.alpha = 1f; _group.blocksRaycasts = true; FxDestroy.Now(_group); }
            FxDestroy.Now(this);
        }

        private void Apply(float seconds)
        {
            float k = seconds / Seconds;
            if (k >= 1f) { Finish(); return; }
            if (k <= 0f) { _group.alpha = 0f; return; }
            _group.alpha = 1f;
            float hover = HoverPx * CombatK;
            Vector2 start = _pos + FromOffset;
            Vector2 at;
            float scale;
            if (k < ArriveAt)
            {
                float e = Motion.EaseOut(k / ArriveAt);
                at = Vector2.Lerp(start, _pos + Vector2.up * hover, e);
                scale = Mathf.Lerp(FromScale, 1f, e);
            }
            else if (k < TurnStart)
            {
                at = _pos + Vector2.up * hover;
                scale = 1f;
            }
            else
            {
                float e = Mathf.Clamp01((k - TurnStart) / (TurnEnd - TurnStart));
                at = Vector2.Lerp(_pos + Vector2.up * hover, _pos, Motion.Ease(e));
                scale = 1f;
            }
            float angle;
            if (k < TurnStart) angle = 0f;
            else if (k < EdgeAt) angle = 90f * Motion.EaseIn((k - TurnStart) / (EdgeAt - TurnStart));
            else if (k < TurnEnd) angle = -90f * (1f - Motion.EaseOut((k - EdgeAt) / (TurnEnd - EdgeAt)));
            else angle = 0f;
            _back.gameObject.SetActive(k < EdgeAt);
            _rt.anchoredPosition = at;
            _rt.localScale = new Vector3(scale * Mathf.Abs(Mathf.Cos(angle * Mathf.Deg2Rad)), scale, 1f);
        }

        private const float CombatK = 1080f / 390f;
    }

    /// <summary>
    /// Pioche mélangée : sept dos s'ouvrent en éventail au point de départ, se croisent en deux paquets et filent vers la pioche.
    /// Proto : `Fx.shuffle` (800 ms, éventail à 0,25, paquets à 0,45, croisement à 0,65, fin à 0,95). Animations réduites : un seul dos apparaît et s'efface.
    /// </summary>
    public sealed class ShuffleFx : MonoBehaviour
    {
        public const int Cards = 7;
        public const float Seconds = 0.8f;
        public const float StaggerSeconds = 0.014f;
        public const float FadeSeconds = 0.25f;
        public const float CardW = 56f;
        public const float CardH = 80f;
        private const float FanStepDeg = 11f;
        private const float PackGapPx = 46f;
        private const float StackStepPx = 2f;
        private const float EndScale = 0.7f;
        private const float Px = 1080f / 390f;

        private sealed class Piece
        {
            public RectTransform Rt;
            public CanvasGroup Group;
            public int Index;
        }

        private readonly Piece[] _pieces = new Piece[Cards];
        private Vector2 _to;
        private float _t;
        private bool _reduced;

        /// <summary>`center` : point de départ de l'éventail ; `to` : décalage jusqu'à la pioche (unités de l'écran) ; `home` : position du centre dans la couche.</summary>
        public static ShuffleFx Spawn(Transform layer, Vector2 home, Vector2 to, Sprite backSprite)
        {
            var host = Ui.Node(layer, "shuffle");
            Ui.Stretch(host);
            var fx = host.gameObject.AddComponent<ShuffleFx>();
            fx._to = to;
            fx._reduced = Motion.Reduced;
            int count = fx._reduced ? 1 : Cards;
            for (int i = 0; i < count; i++)
            {
                var rt = Ui.Node(host, "card" + i);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = fx._reduced ? new Vector2(0.5f, 0.5f) : new Vector2(0.5f, -0.4f);
                rt.sizeDelta = new Vector2(CardW * Px, CardH * Px);
                rt.anchoredPosition = fx._reduced ? home + to : home;
                var group = rt.gameObject.AddComponent<CanvasGroup>();
                group.alpha = 0f;
                group.blocksRaycasts = false;
                CardBack.Make(rt, backSprite);
                fx._pieces[i] = new Piece { Rt = rt, Group = group, Index = i };
            }
            fx._home = home;
            return fx;
        }

        private Vector2 _home;

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            Apply(_t);
        }

        /// <summary>Banc et captures : place les dos à l'instant t (secondes).</summary>
        public void Scrub(float t)
        {
            _t = t;
            Apply(t);
        }

        private void Apply(float t)
        {
            float total = _reduced ? FadeSeconds : Seconds;
            if (t >= total) { FxDestroy.Now(gameObject); return; }
            if (_reduced) { _pieces[0].Group.alpha = Mathf.Clamp01(Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / FadeSeconds))); return; }
            foreach (var p in _pieces) Place(p, t - p.Index * StaggerSeconds);
        }

        private void Place(Piece p, float t)
        {
            float duration = Seconds - (Cards - 1) * StaggerSeconds;
            float k = Mathf.Clamp01(t / duration);
            if (t <= 0f) { p.Group.alpha = 0f; return; }
            int side = p.Index % 2 == 0 ? -1 : 1;
            float fan = (p.Index - (Cards - 1) / 2f) * FanStepDeg;
            float stack = p.Index * StackStepPx * Px;
            Vector2 pos;
            float rot, scale, alpha = 1f;
            if (k < 0.25f)
            {
                float e = Motion.Curve(0.42f, 0f, 0.58f, 1f, k / 0.25f);
                pos = Vector2.zero; rot = fan * e; scale = Mathf.Lerp(0.9f, 1f, e); alpha = e;
            }
            else if (k < 0.45f)
            {
                float e = Motion.Curve(0.42f, 0f, 0.58f, 1f, (k - 0.25f) / 0.2f);
                pos = Vector2.Lerp(Vector2.zero, new Vector2(side * PackGapPx * Px, stack), e); rot = Mathf.Lerp(fan, side * 4f, e); scale = 1f;
            }
            else if (k < 0.65f)
            {
                float e = Motion.Curve(0.42f, 0f, 0.58f, 1f, (k - 0.45f) / 0.2f);
                pos = Vector2.Lerp(new Vector2(side * PackGapPx * Px, stack), new Vector2(-side * PackGapPx * Px / 3f, stack), e); rot = Mathf.Lerp(side * 4f, -side * 2f, e); scale = 1f;
            }
            else if (k < 0.95f)
            {
                float e = Motion.EaseIn((k - 0.65f) / 0.3f);
                pos = Vector2.Lerp(new Vector2(-side * PackGapPx * Px / 3f, stack), _to, e); rot = Mathf.Lerp(-side * 2f, 0f, e); scale = Mathf.Lerp(1f, EndScale, e);
            }
            else
            {
                pos = _to; rot = 0f; scale = EndScale; alpha = 1f - (k - 0.95f) / 0.05f;
            }
            p.Rt.anchoredPosition = _home + pos;
            p.Rt.localRotation = Quaternion.Euler(0f, 0f, -rot);
            p.Rt.localScale = Vector3.one * scale;
            p.Group.alpha = alpha;
        }
    }
}
