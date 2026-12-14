using UnityEngine;

namespace Lullbreakers.Game
{
    /// <summary>Courbes et réglage commun des animations.</summary>
    public static class Motion
    {
        private static int _reduced = -1;

        /// <summary>Équivalent de prefers-reduced-motion : sur Android, « Supprimer les animations » (échelle de durée à 0) ; ailleurs, jamais.</summary>
        public static bool Reduced
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                if (_reduced < 0)
                {
                    try
                    {
                        using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                        using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                        using (var resolver = activity.Call<AndroidJavaObject>("getContentResolver"))
                        using (var global = new AndroidJavaClass("android.provider.Settings$Global"))
                            _reduced = global.CallStatic<float>("getFloat", resolver, "animator_duration_scale", 1f) <= 0f ? 1 : 0;
                    }
                    catch (System.Exception) { _reduced = 0; }
                }
#else
                if (_reduced < 0) _reduced = 0;
#endif
                return Levels.ReduceMotion || _reduced == 1;
            }
        }

        /// <summary>Test seulement : force le réglage.</summary>
        public static void ForceReduced(bool on) => _reduced = on ? 1 : 0;

        /// <summary>CSS « ease » : cubic-bezier(0.25, 0.1, 0.25, 1).</summary>
        public static float Ease(float x) => Bezier(0.25f, 0.1f, 0.25f, 1f, x);

        /// <summary>CSS « ease-out » : cubic-bezier(0, 0, 0.58, 1).</summary>
        public static float EaseOut(float x) => Bezier(0f, 0f, 0.58f, 1f, x);

        /// <summary>CSS « ease-in » : cubic-bezier(0.42, 0, 1, 1).</summary>
        public static float EaseIn(float x) => Bezier(0.42f, 0f, 1f, 1f, x);

        /// <summary>cubic-bezier(x1, y1, x2, y2) évalué en x, comme le CSS.</summary>
        public static float Curve(float x1, float y1, float x2, float y2, float x) => Bezier(x1, y1, x2, y2, x);

        private static float Bezier(float x1, float y1, float x2, float y2, float x)
        {
            if (x <= 0f) return 0f;
            if (x >= 1f) return 1f;
            float lo = 0f, hi = 1f, t = x;
            for (int i = 0; i < 24; i++)
            {
                float cx = 3f * x1 * t * (1f - t) * (1f - t) + 3f * x2 * t * t * (1f - t) + t * t * t;
                if (cx < x) lo = t; else hi = t;
                t = (lo + hi) / 2f;
            }
            return 3f * y1 * t * (1f - t) * (1f - t) + 3f * y2 * t * t * (1f - t) + t * t * t;
        }
    }

    /// <summary>
    /// Carte qui se soulève ou se repose : de la géométrie de départ à celle posée par la construction de l'écran.
    /// Proto : `.fan-slot { transition: translate 0.15s, rotate 0.15s, left 0.15s, width 0.15s }`, courbe CSS par défaut « ease ».
    /// </summary>
    public sealed class CardMove : MonoBehaviour
    {
        public const float Seconds = 0.15f;
        public Vector2 FromOffset;
        public Vector3 FromScale = Vector3.one;
        public float FromAngle;
        private RectTransform _rt;
        private Vector2 _pos;
        private Quaternion _rot;
        private Vector3 _scale;
        private float _t;
        private bool _ready;

        private void Init()
        {
            if (_ready) return;
            _ready = true;
            _rt = (RectTransform)transform;
            _pos = _rt.anchoredPosition;
            _rot = _rt.localRotation;
            _scale = _rt.localScale;
        }

        private void Start()
        {
            Init();
            if (Motion.Reduced) { Destroy(this); return; }
            Apply(0f);
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / Seconds);
            Apply(Motion.Ease(k));
            if (k >= 1f) { Apply(1f); Destroy(this); }
        }

        /// <summary>Banc et captures : place la carte à l'instant t (secondes) sans attendre les images.</summary>
        public void Scrub(float t)
        {
            Init();
            _t = t;
            Apply(Motion.Ease(Mathf.Clamp01(t / Seconds)));
        }

        private void Apply(float e)
        {
            _rt.anchoredPosition = Vector2.LerpUnclamped(_pos + FromOffset, _pos, e);
            _rt.localRotation = _rot * Quaternion.Euler(0f, 0f, Mathf.LerpUnclamped(FromAngle, 0f, e));
            _rt.localScale = Vector3.LerpUnclamped(Vector3.Scale(_scale, FromScale), _scale, e);
        }
    }

    /// <summary>
    /// Le chemin pris s'encre jusqu'au nouveau point, puis le point s'estampille. Proto : le tampon `stamp` (2,4 vers 0,93 puis 1, 0,35 s, ease-in) ;
    /// le trait suit la même durée que les gestes de la scène (0,5 s, ease-out).
    /// </summary>
    public sealed class Inking : MonoBehaviour
    {
        public const float TraceSeconds = 0.5f;
        private RoutePath _path;
        private float _from;
        private float _t;
        private bool _ready;

        private void Init()
        {
            if (_ready) return;
            _ready = true;
            _path = GetComponent<RoutePath>();
            if (_path == null) return;
            _path.ForceRebuild();
            _from = _path.LastSegmentStart;
        }

        private void Start()
        {
            Init();
            if (Motion.Reduced || _path == null) { Destroy(this); return; }
            _path.Reveal = _from;
        }

        /// <summary>Banc et captures : place le trait à l'instant t (secondes).</summary>
        public void Scrub(float t)
        {
            Init();
            _t = t;
            _path.Reveal = Mathf.Lerp(_from, 1f, Motion.EaseOut(Mathf.Clamp01(t / TraceSeconds)));
        }

        private void Update()
        {
            if (_path == null) { Destroy(this); return; }
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / TraceSeconds);
            _path.Reveal = Mathf.Lerp(_from, 1f, Motion.EaseOut(k));
            if (k >= 1f) { _path.Reveal = 1f; Destroy(this); }
        }
    }

    /// <summary>Tampon : l'élément arrive grossi et opaque à zéro, retombe un peu sous sa taille puis se pose (`@keyframes stamp`, 0,35 s, ease-in ; `slam` : 2,2 → 0,94 à 70 %, 0,3 s).</summary>
    public sealed class Stamp : MonoBehaviour
    {
        public float Delay;
        public float FromScale = 2.4f;
        public float UnderScale = 0.93f;
        public float Landing = 0.65f;
        public float Seconds = 0.35f;
        private CanvasGroup _group;
        private float _t;

        private void Init()
        {
            if (_group != null) return;
            _group = gameObject.GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
        }

        private void Start()
        {
            Init();
            if (Motion.Reduced) { Destroy(this); return; }
            Apply(0f);
        }

        /// <summary>Banc et captures : place le tampon à l'instant t (secondes, retard compris).</summary>
        public void Scrub(float t)
        {
            Init();
            Apply(Mathf.Clamp01((t - Delay) / Seconds));
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01((_t - Delay) / Seconds);
            Apply(k);
            if (k >= 1f) { transform.localScale = Vector3.one; _group.alpha = 1f; Destroy(this); }
        }

        private void Apply(float k)
        {
            float scale, alpha;
            if (k < Landing) { float e = Motion.EaseIn(k / Landing); scale = Mathf.Lerp(FromScale, UnderScale, e); alpha = e; }
            else { float e = Motion.EaseIn((k - Landing) / (1f - Landing)); scale = Mathf.Lerp(UnderScale, 1f, e); alpha = 1f; }
            transform.localScale = Vector3.one * scale;
            _group.alpha = alpha;
        }
    }

    /// <summary>Petites animations de l'écran de combat, sur le temps réel (les écrans se reconstruisent à chaque action).</summary>
    public sealed class Sway : MonoBehaviour
    {
        public float Degrees = 1.6f;
        private float _base;
        private float _t;

        private void Start() { _base = transform.localEulerAngles.z; _t = Random.value * 6f; if (Motion.Reduced) Destroy(this); }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float swing = Mathf.Sin(_t * 3.1f) * 0.6f + Mathf.Sin(_t * 7.3f) * 0.4f;
            transform.localRotation = Quaternion.Euler(0f, 0f, _base + swing * Degrees);
        }
    }

    /// <summary>Apparition en fondu, avec une montée facultative (`tw-preview-in` : 0,16 s ; `scene-bubble-in` : 160 ms, départ 6 px plus bas, ease-out).</summary>
    public sealed class Entrance : MonoBehaviour
    {
        public float Seconds = 0.16f;
        public float Rise;
        private RectTransform _rt;
        private CanvasGroup _group;
        private Vector2 _home;
        private float _t;
        private bool _ready;

        private void Init()
        {
            if (_ready) return;
            _ready = true;
            _rt = (RectTransform)transform;
            _group = gameObject.GetComponent<CanvasGroup>();
            if (_group == null) _group = gameObject.AddComponent<CanvasGroup>();
            _home = _rt.anchoredPosition;
        }

        private void Start()
        {
            if (Motion.Reduced) { Destroy(this); return; }
            Init();
            Apply(0f);
        }

        /// <summary>Banc et captures : place l'apparition à l'instant t (secondes).</summary>
        public void Scrub(float t)
        {
            Init();
            Apply(Mathf.Clamp01(t / Seconds));
        }

        private void Apply(float k)
        {
            float e = Motion.EaseOut(k);
            _group.alpha = e;
            _rt.anchoredPosition = _home + new Vector2(0f, -Rise * (1f - e));
        }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / Seconds);
            Apply(k);
            if (k >= 1f) Destroy(this);
        }
    }

    /// <summary>Apparition d'une carte piochée : elle grossit en quelques centièmes de seconde.</summary>
    public sealed class Pop : MonoBehaviour
    {
        public float Seconds = 0.22f;
        private float _t;

        private void Start() { if (Motion.Reduced) { Destroy(this); return; } transform.localScale = Vector3.one * 0.6f; }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / Seconds);
            float back = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);
            transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(back));
            if (k >= 1f) { transform.localScale = Vector3.one; Destroy(this); }
        }
    }

    /// <summary>Secousse d'une affiche qui encaisse des dégâts.</summary>
    public sealed class Shake : MonoBehaviour
    {
        public float Seconds = 0.32f;
        public float Pixels = 14f;
        private RectTransform _rt;
        private Vector2 _home;
        private float _t;

        private void Start() { _rt = (RectTransform)transform; _home = _rt.anchoredPosition; if (Motion.Reduced) Destroy(this); }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / Seconds);
            _rt.anchoredPosition = _home + new Vector2(Mathf.Sin(_t * 90f) * Pixels * (1f - k), 0f);
            if (k >= 1f) { _rt.anchoredPosition = _home; Destroy(this); }
        }
    }
}
