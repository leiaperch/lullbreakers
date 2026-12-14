using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Écran de scène d'une run d'histoire (proto : storyScene.js) : la planche de trois cases, un phylactère à la fois avec sa voix,
    /// puis les deux réponses du champion. La bulle suivante vient 450 ms après la fin du clip, ou au toucher.
    /// </summary>
    public sealed partial class GameApp
    {
        private const float PlateRatio = 2f / 3f;
        private const int SceneLine = 28, SceneWho = 22;

        private string _sceneKey;
        private int _sceneBeat;
        private bool _sceneDone;
        private bool _sceneLocked;
        private Coroutine _sceneTimer;

        // ---- état de la scène ------------------------------------------------

        /// <summary>Entre dans la scène (première bulle, musique) ou la quitte ; appelé avant chaque rendu.</summary>
        private void SyncScene()
        {
            bool on = _view == View.Run && _s != null && _s.Run.Stage == MapStage.Scene;
            if (!on)
            {
                if (_sceneKey != null) LeaveScene();
                return;
            }
            string key = $"{_s.Seed}:{_s.Run.Scene}";
            if (key == _sceneKey) return;
            _sceneKey = key;
            _sceneBeat = 0;
            _sceneDone = false;
            _sceneLocked = false;
            if (Application.isPlaying) (_band ??= gameObject.AddComponent<BandPlayer>()).SceneMusic(_s.Champion);
            Speak();
        }

        private void LeaveScene()
        {
            _sceneKey = null;
            StopSceneTimer();
            VoicePlayer.StopLine();
            if (_band != null) _band.StopSceneMusic();
        }

        private void StopSceneTimer()
        {
            if (_sceneTimer != null) StopCoroutine(_sceneTimer);
            _sceneTimer = null;
        }

        private SceneData CurrentScene() => StoryScenes.Of(_s.Champion, _s.Run.Scene);

        private IEnumerator After(float seconds, System.Action then)
        {
            yield return new WaitForSecondsRealtime(seconds);
            _sceneTimer = null;
            then();
        }

        /// <summary>Joue la voix de la bulle à l'écran ; la suivante suit la fin du clip. Sans clip, on attend le toucher.</summary>
        private void Speak()
        {
            StopSceneTimer();
            VoicePlayer.StopLine();
            var scene = CurrentScene();
            if (scene == null) return;
            var beats = StoryScenes.Beats(scene);
            var clip = StoryScenes.Clip(_s.Champion, _s.Run.Scene, _sceneBeat + 1, beats[_sceneBeat]);
            if (clip == null) return;
            float length = VoicePlayer.Line(clip.Value.Speaker, clip.Value.Id);
            if (length > 0f) _sceneTimer = StartCoroutine(After(length + StoryScenes.PauseBetweenBubblesMs / 1000f, SceneAdvance));
        }

        private void SceneAdvance()
        {
            if (_sceneDone || _s == null || _s.Run.Stage != MapStage.Scene) return;
            StopSceneTimer();
            var scene = CurrentScene();
            if (_sceneBeat + 1 < StoryScenes.Beats(scene).Count)
            {
                _sceneBeat++;
                Speak();
            }
            else ShowSceneChoices();
            Render();
        }

        private void ShowSceneChoices()
        {
            if (_sceneDone) return;
            _sceneDone = true;
            StopSceneTimer();
            VoicePlayer.StopLine();
        }

        /// <summary>Verrouille les deux réponses, joue celle du champion, puis applique l'effet à la run.</summary>
        private void PickSceneAnswer(int index)
        {
            if (_sceneLocked) return;
            var scene = CurrentScene();
            string effect = scene.Choices[index].Effect;
            var clip = StoryScenes.AnswerClip(_s.Champion, _s.Run.Scene, StoryScenes.Beats(scene).Count, index);
            float length = VoicePlayer.Line(clip.Speaker, clip.Id);
            if (length <= 0f || !Application.isPlaying)
            {
                ApplySceneAnswer(effect);
                return;
            }
            _sceneLocked = true;
            Render();
            _sceneTimer = StartCoroutine(After(length, () => ApplySceneAnswer(effect)));
        }

        private void ApplySceneAnswer(string effect)
        {
            _sceneLocked = false;
            Act(() => _s.ChooseScene(effect));
        }

        // ---- écran -----------------------------------------------------------

        private void BuildScene()
        {
            var scene = CurrentScene();
            var col = NewScreen("Scene");
            if (scene == null)
            {
                Ui.Label(col, "This scene is missing.", Ui.Heading, Pal.Ink, TextAnchor.MiddleCenter);
                Ui.Button(col, "scene-skip", "Go on", () => Act(() => _s.ChooseScene("gold")), primary: true);
                return;
            }
            var beats = StoryScenes.Beats(scene);
            var beat = beats[_sceneBeat];
            var holder = Ui.Node(col, "Plate");
            Ui.Size(holder, flexH: 1f);
            var fit = Ui.Node(holder, "Frame");
            Ui.Stretch(fit);
            fit.gameObject.AddComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.GetComponent<AspectRatioFitter>().aspectRatio = PlateRatio;
            var back = fit.gameObject.AddComponent<Image>();
            back.color = Color.black;
            fit.gameObject.AddComponent<RectMask2D>();
            var art = Ui.Node(fit, "Art");
            Ui.Stretch(art);
            art.localScale = Vector3.one * PlateZoom;
            var picture = art.gameObject.AddComponent<Image>();
            picture.sprite = Art.Scene(_s.Champion, _s.Run.Scene);
            picture.color = picture.sprite == null ? Color.black : Color.white;
            picture.raycastTarget = false;
            Gutters(fit);
            Ui.Hard(fit.gameObject, 4f, 8f);
            var tap = fit.gameObject.AddComponent<Button>();
            tap.targetGraphic = back;
            tap.transition = Selectable.Transition.None;
            tap.interactable = !_sceneDone;
            tap.onClick.AddListener(SceneAdvance);
            if (!_sceneDone)
            {
                PanelMark(fit, beat.Panel);
                Caption(col, beat);
            }
            var bar = Ui.Column(col, "Bar", 12, 0);
            if (!_sceneDone) SceneBar(bar, beat.Panel, scene.Panels.Length);
            else SceneChoices(bar, scene);
        }

        /// <summary>Les planches ont une marge de papier blanc de 2,5 à 3 % : l'image est agrandie de 7 % pour la rogner (proto : `.scene-art`).</summary>
        private const float PlateZoom = 1.07f;
        /// <summary>Ruban d'encre posé sur les gouttières blanches : l'horizontale à 44,7 % de la hauteur sur 3 %, la verticale à 48,2 % de la largeur sur 3,6 % (proto : `.scene-frame::before/::after`).</summary>
        private const float GutterTop = 0.447f, GutterHeight = 0.03f, GutterLeft = 0.482f, GutterWidth = 0.036f;
        private const float PanelMarkCss = 4f;

        private static void Gutters(Transform plate)
        {
            Ink(plate, "GutterH", new Vector2(0f, 1f - GutterTop - GutterHeight), new Vector2(1f, 1f - GutterTop));
            Ink(plate, "GutterV", new Vector2(GutterLeft, 0f), new Vector2(GutterLeft + GutterWidth, 1f - GutterTop - GutterHeight));
        }

        private static void Ink(Transform plate, string name, Vector2 min, Vector2 max)
        {
            var band = Ui.Node(plate, name);
            band.anchorMin = min;
            band.anchorMax = max;
            band.offsetMin = band.offsetMax = Vector2.zero;
            var img = band.gameObject.AddComponent<Image>();
            img.color = Pal.Ink;
            img.raycastTarget = false;
        }

        /// <summary>Anneau de 4 px à l'accent autour de la case qui parle (proto : `.scene-panel-mark`).</summary>
        private static void PanelMark(Transform plate, int panel)
        {
            float lower = 1f - GutterTop - GutterHeight;
            var min = panel == 3 ? new Vector2(GutterLeft + GutterWidth, 0f) : panel == 2 ? Vector2.zero : new Vector2(0f, 1f - GutterTop);
            var max = panel == 3 ? new Vector2(1f, lower) : panel == 2 ? new Vector2(GutterLeft, lower) : Vector2.one;
            var mark = Ui.Node(plate, "Mark");
            mark.anchorMin = min;
            mark.anchorMax = max;
            mark.offsetMin = mark.offsetMax = Vector2.zero;
            Frame(mark, "Ring", 0f, PanelMarkCss * 1080f / 390f, Pal.Accent);
        }

        /// <summary>Hauteur minimale du cadre de réplique : 6,4 rem du proto (16 px la rem, 390 px de large), pour que la planche ne saute pas d'une réplique à l'autre.</summary>
        private const float CaptionMinHeight = 6.4f * 16f * 1080f / 390f;

        /// <summary>La réplique dans un cadre sous la planche : nom du locuteur, puis la ligne (proto : `.scene-card`).</summary>
        private const float SceneBubbleRise = 6f * 1080f / 390f;

        private static void Caption(Transform col, SceneBeat beat)
        {
            var card = Ui.Panel(col, "Caption", Pal.Paper, Pal.Ink, 4f, 16);
            var enter = card.gameObject.AddComponent<Entrance>();
            enter.Seconds = 0.16f;
            enter.Rise = SceneBubbleRise;
            var layout = card.gameObject.AddComponent<LayoutElement>();
            layout.minHeight = CaptionMinHeight;
            var drop = card.gameObject.AddComponent<Shadow>();
            drop.effectColor = Pal.Ink;
            drop.effectDistance = new Vector2(7f, -7f);
            Ui.Label(card, beat.Who.ToUpperInvariant(), SceneWho, Pal.Ink, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(card, beat.IsDirection ? beat.Line : $"“{beat.Line}”", SceneLine, Pal.Ink, TextAnchor.UpperLeft, beat.IsDirection ? FontStyle.Italic : FontStyle.Normal);
        }

        private void SceneBar(Transform bar, int panel, int panelCount)
        {
            Ui.Label(bar, $"Panel {panel} of {panelCount}", Ui.Small, Pal.Ink, TextAnchor.MiddleCenter);
            var row = Ui.Row(bar, "Buttons", 16, 0);
            Ui.Size(row, h: Ui.Touch);
            Ui.Size(Ui.Button(row, "scene-next", "Next", SceneAdvance, primary: true), flexW: 1f);
            Ui.Size(Ui.Button(row, "scene-skip", "Skip", () => { ShowSceneChoices(); Render(); }), flexW: 1f);
        }

        private void SceneChoices(Transform bar, SceneData scene)
        {
            Ui.Label(bar, "Your answer", Ui.Small, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            for (int i = 0; i < scene.Choices.Length; i++)
            {
                int index = i;
                var choice = scene.Choices[i];
                var button = Ui.Button(bar, "scene-choice-" + i, $"“{choice.Line}”\n{StoryScenes.EffectLabel(choice.Effect)}", () => PickSceneAnswer(index), size: Ui.Small, height: 190f);
                button.interactable = !_sceneLocked;
            }
        }
    }
}
