using UnityEngine;

namespace Lullbreakers.Game
{
    /// <summary>Petites animations de l'écran de combat, sur le temps réel (les écrans se reconstruisent à chaque action).</summary>
    public sealed class Sway : MonoBehaviour
    {
        public float Degrees = 1.6f;
        private float _base;
        private float _t;

        private void Start() { _base = transform.localEulerAngles.z; _t = Random.value * 6f; }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float swing = Mathf.Sin(_t * 3.1f) * 0.6f + Mathf.Sin(_t * 7.3f) * 0.4f;
            transform.localRotation = Quaternion.Euler(0f, 0f, _base + swing * Degrees);
        }
    }

    /// <summary>Apparition d'une carte piochée : elle grossit en quelques centièmes de seconde.</summary>
    public sealed class Pop : MonoBehaviour
    {
        public float Seconds = 0.22f;
        private float _t;

        private void Start() { transform.localScale = Vector3.one * 0.6f; }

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

        private void Start() { _rt = (RectTransform)transform; _home = _rt.anchoredPosition; }

        private void Update()
        {
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / Seconds);
            _rt.anchoredPosition = _home + new Vector2(Mathf.Sin(_t * 90f) * Pixels * (1f - k), 0f);
            if (k >= 1f) { _rt.anchoredPosition = _home; Destroy(this); }
        }
    }
}
