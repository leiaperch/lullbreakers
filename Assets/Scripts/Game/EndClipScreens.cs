using UnityEngine;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    /// <summary>Écran de fin en deux temps comme le proto : le clip seul avec Skip, puis le résultat sur la dernière image du clip.</summary>
    public sealed partial class GameApp
    {
        private const float StillWidth = 216f, StillHeight = 387f;

        private EndClip _clip;
        private GameSession _endFor;
        private bool _clipPhase;
        private bool _clipsOn;

        /// <summary>Test seulement : active les clips de fin, coupés par défaut hors lecture (pas de VideoPlayer en EditMode).</summary>
        public void EndClipsForTest(bool on) { _clipsOn = on; _endFor = null; }

        public bool ClipPhase => _clipPhase;

        private bool ClipEligible() => _clipsOn && !Motion.Reduced && _s.Run.Result != "practice";

        /// <summary>Premier passage sur l'écran de fin d'une session : décide s'il commence par le clip. Vrai tant que le clip est à l'écran.</summary>
        private bool BuildEndClip()
        {
            if (_endFor != _s)
            {
                _endFor = _s;
                _clipPhase = ClipEligible();
            }
            if (!_clipPhase) return false;
            bool won = _s.Run.Result == "victory";
            var col = NewScreen("EndClip");
            var holder = Ui.Node(col, "Clip");
            Ui.Size(holder, flexH: 1f);
            var fit = Ui.Node(holder, "Frame");
            Ui.Stretch(fit);
            var ratio = fit.gameObject.AddComponent<AspectRatioFitter>();
            ratio.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            ratio.aspectRatio = (float)EndMedia.Width / EndMedia.Height;
            var raw = fit.gameObject.AddComponent<RawImage>();
            raw.color = Color.black;
            raw.raycastTarget = false;
            if (_clip == null && Application.isPlaying) _clip = EndClip.Create(transform, _s.Champion, won, FinishClip);
            if (_clip != null) { raw.texture = _clip.Texture; raw.color = Color.white; }
            Ui.Button(col, "end-skip", "Skip", FinishClip, primary: true);
            return true;
        }

        private void FinishClip()
        {
            if (!_clipPhase) return;
            _clipPhase = false;
            DisposeClip();
            Render();
        }

        private void DisposeClip()
        {
            if (_clip == null) return;
            _clip.Stop();
            var go = _clip.gameObject;
            _clip = null;
            go.SetActive(false);
            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
        }

        /// <summary>Dernière image du clip, sous le titre du résultat ; rien si le fichier manque.</summary>
        private void EndStill(Transform col)
        {
            var sprite = EndMedia.Still(_s.Champion, _s.Run.Result == "victory");
            if (sprite == null || _s.Run.Result == "practice") return;
            Ui.Picture(col, sprite, StillWidth, StillHeight, "Final frame");
        }
    }
}
