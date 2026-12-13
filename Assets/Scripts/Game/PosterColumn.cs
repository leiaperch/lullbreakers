using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    /// <summary>Ce qui survit aux reconstructions de l'écran titre : angle, face visée, affiches déjà déchirées.</summary>
    public sealed class ColumnState
    {
        public float Angle;
        public float Goal;
        public int Target;
        public bool NeedsEntry = true;
        public bool PendingReveal;
        public bool Out;
        public readonly HashSet<string> Torn = new HashSet<string>();
        public readonly Dictionary<string, int> LastLine = new Dictionary<string, int>();
    }

    /// <summary>
    /// Moitié d'une affiche de la ville coupée le long d'une déchirure dentelée (les points du proto, en pourcentages).
    /// Posée avec un Mask, elle découpe aussi le texte de l'affiche.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TearGraphic : MaskableGraphic
    {
        private static readonly Vector2[] Tear =
        {
            new Vector2(0.52f, 0f), new Vector2(0.47f, 0.09f), new Vector2(0.55f, 0.18f), new Vector2(0.46f, 0.29f),
            new Vector2(0.54f, 0.40f), new Vector2(0.47f, 0.51f), new Vector2(0.55f, 0.62f), new Vector2(0.46f, 0.73f),
            new Vector2(0.54f, 0.84f), new Vector2(0.48f, 0.93f), new Vector2(0.51f, 1f),
        };

        public bool Right;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            var r = GetPixelAdjustedRect();
            Color32 c = color;
            float edge = Right ? r.xMax : r.xMin;
            for (int i = 0; i + 1 < Tear.Length; i++)
            {
                var a = Tear[i];
                var b = Tear[i + 1];
                float ya = r.yMax - a.y * r.height, yb = r.yMax - b.y * r.height;
                float xa = r.xMin + a.x * r.width, xb = r.xMin + b.x * r.width;
                int n = vh.currentVertCount;
                vh.AddVert(new Vector3(edge, ya), c, Vector2.zero);
                vh.AddVert(new Vector3(xa, ya), c, Vector2.zero);
                vh.AddVert(new Vector3(xb, yb), c, Vector2.zero);
                vh.AddVert(new Vector3(edge, yb), c, Vector2.zero);
                if (Right) { vh.AddTriangle(n, n + 2, n + 1); vh.AddTriangle(n, n + 3, n + 2); }
                else { vh.AddTriangle(n, n + 1, n + 2); vh.AddTriangle(n, n + 2, n + 3); }
            }
        }
    }

    /// <summary>Une face de la colonne : tout ce que la rotation et la révélation animent.</summary>
    public sealed class ColumnFace
    {
        public string Id;
        public RectTransform Slot;
        public RectTransform Left, Right;
        public Image Cutout;
        public CanvasGroup Tag;
        public GameObject FlyerName;
    }

    /// <summary>
    /// Colonne de six affiches qui tourne comme celle du proto (posterColumn.js) : perspective simulée à plat, glissement en
    /// ease-out cubique, affiche de la ville déchirée une fois par face, puis à chaque arrêt la découpe, le flash et la réplique.
    /// </summary>
    public sealed class PosterColumn : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IInitializePotentialDragHandler
    {
        public static int FaceCount => GameText.Champions.Count;
        public static float FaceAngle => 360f / FaceCount;
        /// <summary>Colonne du proto à 450 px de large : --pc-face-h 255 px et --pc-face-w 170 px (0,667).</summary>
        public const float FaceW = 170f, FaceH = 255f;
        /// <summary>Rayon du prisme : 1,1 face à six affiches, 1,95 à dix, comme --pc-apothem du proto.</summary>
        private static float Apothem => FaceW * 0.5f / Mathf.Tan(Mathf.PI / FaceCount) * 1.27f;
        private const float OutZ = FaceW * 0.38f;
        private const float Perspective = 2200f;
        private const float EntryDegrees = 540f, EntrySeconds = 1.9f;
        private const float DegreesPerPx = 0.3f, ReleaseProjectionSeconds = 0.26f, StaleDragSeconds = 0.09f, SpeedSmoothing = 0.6f;
        private const int MaxFlickFaces = 3;
        private const float RubGap = 0.07f;
        private const float FreshDelay = 0.15f, FallSeconds = 0.3f, ExitSeconds = 0.52f, FlashSeconds = 0.42f, TagSeconds = 0.2f;
        private static readonly float[] Tilts = { -1.6f, 1.2f, -0.8f, 1.8f, -1.3f, 0.9f };

        private ColumnState _s;
        private ColumnFace[] _faces;
        private RectTransform _flash;
        private Image _flashInk, _flashWhite;
        private float _k;
        private Action<int> _onMoveStart;
        private Action<int> _onArrive;
        private Action<string> _onTear;
        private Action _onRub;
        private bool _tweening;
        private float _from, _to, _t0, _duration;
        private bool _reveal;
        private float _revealT0;
        private bool _revealFresh;
        private int _lastSlot;
        private float _lastRub;
        private float _dragStart, _dragAngle, _dragSpeed, _dragLastAngle, _dragLastTime;
        private bool _dragging, _forwarding;
        private ScrollRect _parentScroll;

        public bool Moving => _tweening || _dragging || _s.Angle != _s.Goal;
        public int TargetIndex => _s.Target;

        public void Init(ColumnState state, ColumnFace[] faces, RectTransform flash, Image flashInk, Image flashWhite, float k,
            Action<int> onMoveStart, Action<int> onArrive, Action<string> onTear, Action onRub)
        {
            _s = state;
            _faces = faces;
            _flash = flash;
            _flashInk = flashInk;
            _flashWhite = flashWhite;
            _k = k;
            _onMoveStart = onMoveStart;
            _onArrive = onArrive;
            _onTear = onTear;
            _onRub = onRub;
            foreach (var face in _faces) Pose(RevealPose.Retracted(face, _s.Torn.Contains(face.Id)));
            _lastSlot = Mathf.RoundToInt(_s.Angle / FaceAngle);
            if (_s.NeedsEntry && !Motion.Reduced)
            {
                _s.NeedsEntry = false;
                _s.Angle = _s.Goal - EntryDegrees;
                _lastSlot = Mathf.RoundToInt(_s.Angle / FaceAngle);
                Tween(_s.Goal, EntrySeconds, true);
            }
            else
            {
                _arriveAtOnce = _s.NeedsEntry;
                _s.NeedsEntry = false;
                _s.Angle = _s.Goal;
                if (_s.PendingReveal) StartReveal();
                else if (_s.Out) Pose(RevealAt(1000f, false));
            }
            ApplyAngle();
        }

        // ---- rotation -------------------------------------------------------

        public static float EaseOutCubic(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);

        public static int FaceIndexAt(float angle) => ((Mathf.RoundToInt(angle / FaceAngle) % FaceCount) + FaceCount) % FaceCount;

        public static float TweenSeconds(float from, float to)
        {
            float faces = Mathf.Abs(to - from) / FaceAngle;
            return Mathf.Clamp(0.32f + faces * 0.14f, 0.32f, 1.1f);
        }

        private static float SnapAngle(float angle) => Mathf.Round(angle / FaceAngle) * FaceAngle;

        private static float AngleOfFace(float angle, int index)
        {
            float from = SnapAngle(angle);
            int delta = (((index - FaceIndexAt(from)) % FaceCount) + FaceCount) % FaceCount;
            if (delta > FaceCount / 2) delta -= FaceCount;
            return from + delta * FaceAngle;
        }

        public void Go(int direction) => MoveTo(_s.Goal + direction * FaceAngle);

        public void GoToFace(int index)
        {
            if (index == _s.Target) return;
            MoveTo(AngleOfFace(_s.Goal, index));
        }

        private void MoveTo(float to)
        {
            int index = FaceIndexAt(to);
            _s.Goal = to;
            _s.Target = index;
            Retract();
            _onMoveStart?.Invoke(index);
            if (Motion.Reduced)
            {
                _tweening = false;
                _s.Angle = to;
                ApplyAngle();
                _onArrive?.Invoke(index);
                return;
            }
            Tween(to, TweenSeconds(_s.Angle, to), false);
        }

        private void Tween(float to, float seconds, bool entry)
        {
            _from = _s.Angle;
            _to = to;
            _t0 = Time.unscaledTime;
            _duration = seconds;
            _tweening = true;
            _entry = entry;
        }

        private bool _entry;
        private bool _arriveAtOnce;

        private void Update()
        {
            if (_arriveAtOnce)
            {
                _arriveAtOnce = false;
                _onArrive?.Invoke(_s.Target);
                return;
            }
            if (_tweening)
            {
                float t = (Time.unscaledTime - _t0) / _duration;
                _s.Angle = _from + (_to - _from) * EaseOutCubic(t);
                ApplyAngle();
                if (t >= 1f)
                {
                    _tweening = false;
                    _s.Angle = _to;
                    ApplyAngle();
                    _onArrive?.Invoke(_s.Target);
                }
            }
            if (_reveal) AnimateReveal(Time.unscaledTime - _revealT0);
        }

        private void ApplyAngle()
        {
            int slot = Mathf.RoundToInt(_s.Angle / FaceAngle);
            if (slot != _lastSlot)
            {
                _lastSlot = slot;
                if (Time.unscaledTime - _lastRub >= RubGap)
                {
                    _lastRub = Time.unscaledTime;
                    _onRub?.Invoke();
                }
            }
            var order = new (float depth, int index)[FaceCount];
            for (int i = 0; i < FaceCount; i++)
            {
                float theta = (i * FaceAngle - _s.Angle) * Mathf.Deg2Rad;
                float c = Mathf.Cos(theta), sn = Mathf.Sin(theta);
                var slotRect = _faces[i].Slot;
                bool front = c > 0.02f;
                if (slotRect.gameObject.activeSelf != front) slotRect.gameObject.SetActive(front);
                order[i] = (c, i);
                if (!front) continue;
                float s = Perspective / (Perspective - Apothem * c);
                slotRect.anchoredPosition = new Vector2(s * Apothem * sn * _k, 0f);
                slotRect.localScale = new Vector3(s * c, s, 1f);
            }
            Array.Sort(order, (a, b) => a.depth.CompareTo(b.depth));
            for (int n = 0; n < FaceCount; n++) _faces[order[n].index].Slot.SetSiblingIndex(n);
        }

        // ---- révélation -----------------------------------------------------

        /// <summary>Remet les découpes dans leur face, comme au début d'un déplacement dans le proto.</summary>
        private void Retract()
        {
            _reveal = false;
            _s.Out = false;
            _s.PendingReveal = false;
            foreach (var face in _faces) Pose(RevealPose.Retracted(face, _s.Torn.Contains(face.Id)));
            SetFlash(0f, 1f);
        }

        private void StartReveal()
        {
            _s.PendingReveal = false;
            string id = _faces[_s.Target].Id;
            _revealFresh = !_s.Torn.Contains(id);
            if (_revealFresh)
            {
                _s.Torn.Add(id);
                _onTear?.Invoke(id);
            }
            _s.Out = true;
            SelectSfx.Burst();
            if (Motion.Reduced)
            {
                Pose(RevealAt(1000f, _revealFresh));
                SetFlash(0f, 1f);
                return;
            }
            _reveal = true;
            _revealT0 = Time.unscaledTime;
            AnimateReveal(0f);
        }

        /// <summary>Pour les captures : pose l'arrêt sur la face visée à `seconds` après l'arrivée (négatif : affiche encore intacte).</summary>
        public void Scrub(float seconds)
        {
            _tweening = false;
            _reveal = false;
            _s.Angle = _s.Goal;
            ApplyAngle();
            var face = _faces[_s.Target];
            if (seconds < 0f)
            {
                Pose(RevealPose.Intact(face));
                SetFlash(0f, 1f);
                return;
            }
            Pose(RevealAt(seconds, true));
            EvaluateFlash(seconds, FreshDelay);
        }

        /// <summary>Pour les captures : angle brut de la colonne, sans animation.</summary>
        public void Preview(float angle)
        {
            _tweening = false;
            _reveal = false;
            _s.Angle = angle;
            ApplyAngle();
        }

        private void AnimateReveal(float e)
        {
            var pose = RevealAt(e, _revealFresh);
            Pose(pose);
            EvaluateFlash(e, _revealFresh ? FreshDelay : 0f);
            if (e > (_revealFresh ? FreshDelay : 0f) + Mathf.Max(ExitSeconds, FlashSeconds) + 0.05f) _reveal = false;
        }

        private void EvaluateFlash(float e, float delay)
        {
            float x = (e - delay) / FlashSeconds;
            if (x <= 0f || x >= 1f) { SetFlash(0f, 1f); return; }
            float alpha = x < 0.15f ? 0.95f * Motion.EaseOut(x / 0.15f) : 0.95f * (1f - Motion.EaseOut((x - 0.15f) / 0.85f));
            SetFlash(alpha, Mathf.Lerp(0.8f, 1.25f, Motion.EaseOut(x)));
        }

        private void SetFlash(float alpha, float scale)
        {
            if (_flash == null) return;
            _flash.localScale = new Vector3(scale, scale, 1f);
            var ink = _flashInk.color;
            ink.a = alpha;
            _flashInk.color = ink;
            var white = _flashWhite.color;
            white.a = alpha;
            _flashWhite.color = white;
        }

        private struct RevealPose
        {
            public ColumnFace Face;
            public bool HalvesGone;
            public float FallU;
            public float CutoutAlpha, CutoutScale, TagAlpha;
            public bool NameHidden;

            public static RevealPose Intact(ColumnFace face) => new RevealPose { Face = face, FallU = 0f, CutoutScale = 0.9f };

            public static RevealPose Retracted(ColumnFace face, bool torn) => new RevealPose { Face = face, HalvesGone = torn, FallU = torn ? 1f : 0f, CutoutScale = 0.9f };
        }

        private RevealPose RevealAt(float e, bool fresh)
        {
            var face = _faces[_s.Target];
            float delay = fresh ? FreshDelay : 0f;
            var pose = new RevealPose { Face = face, NameHidden = true };
            pose.FallU = fresh ? Mathf.Clamp01(e / FallSeconds) : 1f;
            pose.HalvesGone = pose.FallU >= 1f;
            float u = Mathf.Clamp01((e - delay) / ExitSeconds);
            if (e < delay) { pose.CutoutAlpha = 0f; pose.CutoutScale = 0.9f; }
            else
            {
                float z, grow, alpha;
                if (u < 0.6f)
                {
                    float p = Motion.Curve(0.2f, 0.8f, 0.3f, 1f, u / 0.6f);
                    z = OutZ * 1.3f * p;
                    grow = Mathf.Lerp(0.9f, 1f, p);
                    alpha = p;
                }
                else
                {
                    float p = Motion.Curve(0.2f, 0.8f, 0.3f, 1f, (u - 0.6f) / 0.4f);
                    z = Mathf.Lerp(OutZ * 1.3f, OutZ, p);
                    grow = 1f;
                    alpha = 1f;
                }
                pose.CutoutAlpha = alpha;
                pose.CutoutScale = grow * Perspective / (Perspective - z);
            }
            pose.TagAlpha = Mathf.Clamp01((e - delay) / TagSeconds) * 1f;
            pose.TagAlpha = Motion.EaseOut(pose.TagAlpha);
            return pose;
        }

        private void Pose(RevealPose p)
        {
            var face = p.Face;
            float w = FaceW * _k, h = FaceH * _k;
            PoseHalf(face.Left, p, -0.22f, -1.30f, 16f, w, h);
            PoseHalf(face.Right, p, 0.22f, -1.40f, -13f, w, h);
            if (face.Cutout != null)
            {
                var c = face.Cutout.color;
                c.a = p.CutoutAlpha;
                face.Cutout.color = c;
                face.Cutout.rectTransform.localScale = new Vector3(p.CutoutScale, p.CutoutScale, 1f);
            }
            if (face.Tag != null) face.Tag.alpha = p.TagAlpha;
            if (face.FlyerName != null && face.FlyerName.activeSelf == p.NameHidden) face.FlyerName.SetActive(!p.NameHidden);
        }

        private static void PoseHalf(RectTransform half, RevealPose p, float dx, float dy, float uiDegrees, float w, float h)
        {
            if (half == null) return;
            if (half.gameObject.activeSelf == p.HalvesGone) half.gameObject.SetActive(!p.HalvesGone);
            if (p.HalvesGone) return;
            float u = Motion.EaseIn(p.FallU);
            half.anchoredPosition = new Vector2(dx * w * u, dy * h * u);
            half.localRotation = Quaternion.Euler(0f, 0f, uiDegrees * u);
        }

        // ---- glisser --------------------------------------------------------

        public void OnInitializePotentialDrag(PointerEventData e)
        {
            _parentScroll = GetComponentInParent<ScrollRect>();
            if (_parentScroll != null) ExecuteEvents.Execute(_parentScroll.gameObject, e, ExecuteEvents.initializePotentialDrag);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            _forwarding = Mathf.Abs(e.delta.y) > Mathf.Abs(e.delta.x) && _parentScroll != null;
            if (_forwarding)
            {
                ExecuteEvents.Execute(_parentScroll.gameObject, e, ExecuteEvents.beginDragHandler);
                return;
            }
            _tweening = false;
            _dragging = true;
            _dragStart = e.position.x;
            _dragAngle = _s.Angle;
            _dragLastAngle = _s.Angle;
            _dragLastTime = Time.unscaledTime;
            _dragSpeed = 0f;
            if (Motion.Reduced) return;
            Retract();
            _onMoveStart?.Invoke(_s.Target);
        }

        public void OnDrag(PointerEventData e)
        {
            if (_forwarding)
            {
                ExecuteEvents.Execute(_parentScroll.gameObject, e, ExecuteEvents.dragHandler);
                return;
            }
            if (!_dragging || Motion.Reduced) return;
            float scale = Mathf.Max(0.01f, transform.lossyScale.x * _k);
            float angle = _dragAngle - (e.position.x - _dragStart) / scale * DegreesPerPx;
            float now = Time.unscaledTime;
            float dt = Mathf.Max(0.001f, now - _dragLastTime);
            _dragSpeed = SpeedSmoothing * ((angle - _dragLastAngle) / dt) + (1f - SpeedSmoothing) * _dragSpeed;
            _dragLastAngle = angle;
            _dragLastTime = now;
            _s.Angle = angle;
            ApplyAngle();
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (_forwarding)
            {
                ExecuteEvents.Execute(_parentScroll.gameObject, e, ExecuteEvents.endDragHandler);
                _forwarding = false;
                return;
            }
            if (!_dragging) return;
            _dragging = false;
            if (Motion.Reduced)
            {
                float dx = e.position.x - _dragStart;
                if (Mathf.Abs(dx) > 8f) Go(dx < 0f ? 1 : -1);
                return;
            }
            float speed = Time.unscaledTime - _dragLastTime > StaleDragSeconds ? 0f : _dragSpeed;
            float limit = MaxFlickFaces * FaceAngle;
            float travel = Mathf.Clamp(speed * ReleaseProjectionSeconds, -limit, limit);
            float target = SnapAngle(_s.Angle + travel);
            _s.Goal = target;
            _s.Target = FaceIndexAt(target);
            _onMoveStart?.Invoke(_s.Target);
            Tween(target, TweenSeconds(_s.Angle, target), false);
        }
    }
}
