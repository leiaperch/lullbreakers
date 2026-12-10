using UnityEngine;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    /// <summary>Le manteau de Hock qui s'ouvre : largeur de 0,55 à 1 et luminosité de 0,25 à 1 en 0,8 s, ease-out (hock-coat du proto).</summary>
    public sealed class HockCoat : MonoBehaviour
    {
        public const float OpenSeconds = 0.8f, PauseSeconds = 1f, StartWidth = 0.55f, StartLight = 0.25f;

        /// <summary>Image animée ; sans elle, la première image enfant.</summary>
        public Image Target;
        private Image _image;
        private float _t;

        private void Start()
        {
            _image = Target != null ? Target : GetComponentInChildren<Image>();
            Apply(0f);
        }

        private void Update()
        {
            if (_t >= OpenSeconds) return;
            _t += Time.unscaledDeltaTime;
            Apply(Mathf.Clamp01(_t / OpenSeconds));
        }

        private void Apply(float k)
        {
            if (_image == null) return;
            float ease = 1f - Mathf.Pow(1f - k, 2.2f);
            _image.rectTransform.localScale = new Vector3(Mathf.Lerp(StartWidth, 1f, ease), 1f, 1f);
            float light = Mathf.Lerp(StartLight, 1f, ease);
            _image.color = new Color(light, light, light, 1f);
        }
    }
}
