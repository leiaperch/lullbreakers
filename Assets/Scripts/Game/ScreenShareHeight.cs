using UnityEngine;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    /// <summary>Donne à un élément de colonne une part fixe de la hauteur du canvas, relue à chaque image : la hauteur d'écran n'est pas connue à la construction.</summary>
    public sealed class ScreenShareHeight : MonoBehaviour
    {
        public float Share = 0.4f;
        public float Fallback = 1920f;
        private LayoutElement _element;

        public float Height
        {
            get
            {
                var canvas = GetComponentInParent<Canvas>();
                float screen = canvas != null ? ((RectTransform)canvas.rootCanvas.transform).rect.height : 0f;
                return Mathf.Round((screen > 100f ? screen : Fallback) * Share);
            }
        }

        public void Apply()
        {
            if (_element == null) _element = GetComponent<LayoutElement>();
            if (_element == null) return;
            float height = Height;
            if (Mathf.Approximately(_element.minHeight, height)) return;
            _element.minHeight = height;
            _element.preferredHeight = height;
            _element.flexibleHeight = 0f;
            LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
        }

        private void OnEnable() => Apply();

        private void Update() => Apply();
    }
}
