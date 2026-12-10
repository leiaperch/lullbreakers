using UnityEngine;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    /// <summary>Animation décorative d'un panneau de champion : clignotement, rotation du vinyle ou balancement d'une carte. Détruite si les animations sont réduites.</summary>
    public sealed class KitMotion : MonoBehaviour
    {
        public enum Kind { Blink, Spin, Sway }

        public Kind Mode;
        public Graphic[] Targets;
        public Color A, B;
        public float Speed = 1f, Amplitude = 3f, Phase;

        private void Start() { if (Motion.Reduced) Destroy(this); }

        private void Update()
        {
            float t = Time.unscaledTime + Phase;
            switch (Mode)
            {
                case Kind.Blink:
                    var c = Mathf.FloorToInt(t / Speed) % 2 == 0 ? A : B;
                    if (Targets != null) foreach (var g in Targets) if (g != null) g.color = c;
                    break;
                case Kind.Spin:
                    transform.localRotation = Quaternion.Euler(0f, 0f, -t * 360f / Speed);
                    break;
                default:
                    transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 2f / Speed) * Amplitude);
                    break;
            }
        }
    }
}
