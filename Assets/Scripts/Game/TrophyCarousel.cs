using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Bord déchiré d'une affiche voisine (proto : clip-path des .tw-neighbour). Les points sont en proportions, y vers le bas ;
    /// le côté opposé reste droit. Posé avec un Mask, il découpe l'affiche entière.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TornEdgeGraphic : MaskableGraphic
    {
        private static readonly Vector2[] RightTear =
        {
            new Vector2(0.97f, 0f), new Vector2(1f, 0.06f), new Vector2(0.95f, 0.13f), new Vector2(0.99f, 0.21f), new Vector2(0.94f, 0.29f),
            new Vector2(1f, 0.38f), new Vector2(0.96f, 0.46f), new Vector2(0.99f, 0.55f), new Vector2(0.93f, 0.63f), new Vector2(0.98f, 0.72f),
            new Vector2(0.94f, 0.81f), new Vector2(1f, 0.90f), new Vector2(0.96f, 0.97f), new Vector2(0.93f, 1f),
        };

        private static readonly Vector2[] LeftTear =
        {
            new Vector2(0.07f, 0f), new Vector2(0f, 0.08f), new Vector2(0.05f, 0.15f), new Vector2(0.01f, 0.24f), new Vector2(0.07f, 0.33f),
            new Vector2(0.02f, 0.42f), new Vector2(0.05f, 0.51f), new Vector2(0f, 0.60f), new Vector2(0.06f, 0.69f), new Vector2(0.01f, 0.78f),
            new Vector2(0.04f, 0.86f), new Vector2(0f, 0.94f), new Vector2(0.05f, 1f),
        };

        /// <summary>Vrai : l'affiche est à droite de l'écran, son bord déchiré est à gauche.</summary>
        public bool TornOnLeft;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            var tear = TornOnLeft ? LeftTear : RightTear;
            float edge = TornOnLeft ? r.xMax : r.xMin;
            Color32 c = color;
            for (int i = 0; i + 1 < tear.Length; i++)
            {
                var a = tear[i];
                var b = tear[i + 1];
                float ya = r.yMax - a.y * r.height, yb = r.yMax - b.y * r.height;
                float xa = r.xMin + a.x * r.width, xb = r.xMin + b.x * r.width;
                int n = vh.currentVertCount;
                vh.AddVert(new Vector3(edge, ya), c, Vector2.zero);
                vh.AddVert(new Vector3(xa, ya), c, Vector2.zero);
                vh.AddVert(new Vector3(xb, yb), c, Vector2.zero);
                vh.AddVert(new Vector3(edge, yb), c, Vector2.zero);
                if (TornOnLeft) { vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n, n + 2, n + 3); }
                else { vh.AddTriangle(n, n + 2, n + 1); vh.AddTriangle(n, n + 3, n + 2); }
            }
        }
    }

    /// <summary>Triangle plein, pointe à droite ou à gauche : la flèche des boutons du carrousel (la police titre n'a pas les chevrons).</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class ArrowGraphic : MaskableGraphic
    {
        public bool PointsLeft;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            Color32 c = color;
            float tip = PointsLeft ? r.xMin : r.xMax, back = PointsLeft ? r.xMax : r.xMin;
            vh.AddVert(new Vector3(tip, r.center.y), c, Vector2.zero);
            vh.AddVert(new Vector3(back, r.yMax), c, Vector2.zero);
            vh.AddVert(new Vector3(back, r.yMin), c, Vector2.zero);
            if (PointsLeft) vh.AddTriangle(0, 2, 1); else vh.AddTriangle(0, 1, 2);
        }
    }

    /// <summary>
    /// Scène du carrousel : le glissement horizontal change de champion (proto : swipeStep), le glissement vertical fait défiler la page,
    /// les touches (flèches, PageUp et PageDown, épaules de la manette) font la même chose que les flèches à l'écran.
    /// </summary>
    public sealed class TrophyStage : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>Part de la largeur de l'écran qu'un glissement doit parcourir (50 px sur 375 dans le proto).</summary>
        public const float SwipeShare = 0.13f;

        public Action<int> Step;
        public Func<bool> Active = () => true;

        private ScrollRect _page;
        private bool _horizontal;
        private float _travel;

        public static int SwipeStep(float dx, float dy, float screenWidth)
        {
            if (Mathf.Abs(dx) < SwipeShare * screenWidth || Mathf.Abs(dx) <= Mathf.Abs(dy)) return 0;
            return dx < 0f ? 1 : -1;
        }

        private void Awake() => _page = GetComponentInParent<ScrollRect>();

        public void OnBeginDrag(PointerEventData e)
        {
            _horizontal = Mathf.Abs(e.delta.x) > Mathf.Abs(e.delta.y);
            _travel = 0f;
            if (!_horizontal && _page != null) ExecuteEvents.Execute(_page.gameObject, e, ExecuteEvents.beginDragHandler);
        }

        public void OnDrag(PointerEventData e)
        {
            if (_horizontal) _travel += e.delta.x;
            else if (_page != null) ExecuteEvents.Execute(_page.gameObject, e, ExecuteEvents.dragHandler);
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (!_horizontal) { if (_page != null) ExecuteEvents.Execute(_page.gameObject, e, ExecuteEvents.endDragHandler); return; }
            int step = SwipeStep(_travel, 0f, Screen.width);
            if (step != 0) Step?.Invoke(step);
        }

        private void Update()
        {
            if (!Active()) return;
            bool free = EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null;
            if (Input.GetKeyDown(KeyCode.PageDown) || Input.GetKeyDown(KeyCode.JoystickButton5) || (free && Input.GetKeyDown(KeyCode.RightArrow))) Step?.Invoke(1);
            else if (Input.GetKeyDown(KeyCode.PageUp) || Input.GetKeyDown(KeyCode.JoystickButton4) || (free && Input.GetKeyDown(KeyCode.LeftArrow))) Step?.Invoke(-1);
        }
    }

    /// <summary>Affiche qui arrive du côté d'où l'on vient (proto : tw-in-right et tw-in-left, 0,24 s ease-out, décalage de 30 %).</summary>
    public sealed class PosterSlideIn : MonoBehaviour
    {
        public const float Seconds = 0.24f;
        public const float Offset = 0.3f;

        private RectTransform _rt;
        private CanvasGroup _group;
        private Vector2 _home;
        private float _from, _t;

        public void Begin(int direction, float width)
        {
            _rt = (RectTransform)transform;
            _home = _rt.anchoredPosition;
            _group = gameObject.GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            _from = direction * Offset * width;
            Apply(0f);
        }

        private void Apply(float k)
        {
            float e = Motion.EaseOut(k);
            _rt.anchoredPosition = _home + new Vector2(_from * (1f - e), 0f);
            _group.alpha = e;
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / Seconds);
            Apply(k);
            if (k >= 1f) Destroy(this);
        }
    }

    /// <summary>Rend à la page du mur sa position après une reconstruction (ouvrir un aperçu, porter un choix).</summary>
    public sealed class ScrollMemory : MonoBehaviour
    {
        public ScrollRect Scroll;
        public float Saved;
        public Action<float> Remember;

        private void Start()
        {
            Canvas.ForceUpdateCanvases();
            if (Scroll == null || Scroll.content == null) return;
            Scroll.content.anchoredPosition = new Vector2(0f, Saved);
            Scroll.onValueChanged.AddListener(_ => Remember?.Invoke(Scroll.content.anchoredPosition.y));
        }
    }
}
