using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Lullbreakers.Game
{
    /// <summary>Glisser une carte de la main : la relâcher au-dessus de la main la joue, sur une affiche elle vise cet ennemi.</summary>
    public sealed class CardDrag : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        /// <summary>Appelé au relâchement : zone de jeu atteinte ou non, et l'ennemi survolé s'il y en a un.</summary>
        public Action<bool, string> Released;
        /// <summary>Ordonnée locale (repère du parent) au-dessus de laquelle une carte relâchée est jouée.</summary>
        public float PlayLine;

        /// <summary>Couche qui porte les affiches « enemy:* » (elle n'est pas le parent de la carte).</summary>
        public RectTransform EnemiesLayer;

        private RectTransform _rt;
        private RectTransform _parent;
        private Canvas _canvas;
        private Vector2 _grab;

        private Vector2 Local(PointerEventData e)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_parent, e.position, e.pressEventCamera, out var p);
            return p - new Vector2(_parent.rect.xMin, _parent.rect.yMax);
        }

        public void OnBeginDrag(PointerEventData e)
        {
            _rt = (RectTransform)transform;
            _parent = (RectTransform)_rt.parent;
            var p = Local(e);
            _grab = _rt.anchoredPosition - p;
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.overrideSorting = true;
            _canvas.sortingOrder = 8;
            _rt.localRotation = Quaternion.identity;
        }

        public void OnDrag(PointerEventData e)
        {
            if (_rt == null) return;
            var p = Local(e);
            _rt.anchoredPosition = p + _grab;
        }

        /// <summary>Uid de l'ennemi dont l'affiche contient ce point d'écran (la dernière dessinée l'emporte), sinon null.</summary>
        public static string EnemyAt(RectTransform layer, Vector2 screenPoint, Camera camera)
        {
            string enemy = null;
            if (layer == null) return null;
            foreach (Transform child in layer)
            {
                if (!child.name.StartsWith("enemy:", StringComparison.Ordinal)) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)child, screenPoint, camera)) enemy = child.name.Substring(6);
            }
            return enemy;
        }

        public void OnEndDrag(PointerEventData e)
        {
            if (_rt == null) return;
            var p = Local(e);
            string enemy = EnemyAt(EnemiesLayer, e.position, e.pressEventCamera);
            if (_canvas != null) Destroy(_canvas);
            Released?.Invoke(p.y > PlayLine, enemy);
        }
    }
}
