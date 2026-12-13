using UnityEngine;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Affiche qui se retourne sur son dos de cartes (proto : .tw-card). Rotation en 0,45 s autour de l'axe vertical,
    /// les faces échangent leur place à mi-course ; sans animation, le changement est immédiat.
    /// </summary>
    public sealed class PosterFlip : MonoBehaviour
    {
        public const float Seconds = 0.45f;

        private GameObject _front, _back;
        private string _backName;
        private float _t = -1f;
        private bool _target;

        /// <summary>Texte annoncé sous l'affiche, rempli par l'écran.</summary>
        public Text Caption;
        /// <summary>Fond de la légende, montré et caché avec elle.</summary>
        public GameObject CaptionBox;
        public bool Flipped { get; private set; }
        public bool Turning => _t >= 0f;

        public void Setup(GameObject front, GameObject back, string backName)
        {
            _front = front;
            _back = back;
            _backName = backName;
            Apply(false);
        }

        /// <summary>Remet la légende dans l'état de la face montrée (après l'avoir créée).</summary>
        public void Hide() => Apply(Flipped);

        public void Toggle()
        {
            _target = !Flipped;
            if (Motion.Reduced) { Finish(); return; }
            if (!Turning) _t = 0f;
            else _t = Mathf.Max(0f, Seconds - _t);
        }

        private void Update()
        {
            if (!Turning) return;
            _t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(_t / Seconds);
            if (k >= 0.5f && Flipped != _target) Apply(_target);
            float turn = Mathf.Abs(Mathf.Cos(k * Mathf.PI));
            transform.localScale = new Vector3(turn, 1f, 1f);
            if (k >= 1f) Finish();
        }

        private void Finish()
        {
            _t = -1f;
            transform.localScale = Vector3.one;
            Apply(_target);
        }

        private void Apply(bool flipped)
        {
            Flipped = flipped;
            _front.SetActive(!flipped);
            _back.SetActive(flipped);
            if (Caption == null) return;
            if (CaptionBox != null) CaptionBox.SetActive(flipped);
            Caption.gameObject.SetActive(flipped);
            Caption.text = $"Card back: {_backName}";
        }
    }
}
