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
            var art = fit.gameObject.AddComponent<Image>();
            art.sprite = Art.Scene(_s.Champion, _s.Run.Scene);
            art.color = art.sprite == null ? Color.black : Color.white;
            Ui.Hard(fit.gameObject, 4f, 8f);
            var tap = fit.gameObject.AddComponent<Button>();
            tap.targetGraphic = art;
            tap.transition = Selectable.Transition.None;
            tap.interactable = !_sceneDone;
            tap.onClick.AddListener(SceneAdvance);
            if (!_sceneDone)
            {
                PanelMark(fit, beat.Panel);
                Bubble(fit, beat);
            }
            var bar = Ui.Column(col, "Bar", 12, 0);
            if (!_sceneDone) SceneBar(bar, beat.Panel, scene.Panels.Length);
            else SceneChoices(bar, scene);
        }

        private static (float x0, float y0, float x1, float y1) PanelRect(int panel)
        {
            if (panel == 2) return (0.025f, 0.02f, 0.49f, 0.525f);
            if (panel == 3) return (0.51f, 0.02f, 0.975f, 0.525f);
            return (0.025f, 0.545f, 0.975f, 0.985f);
        }

        /// <summary>Cadre papier autour de la case qui parle.</summary>
        private static void PanelMark(Transform plate, int panel)
        {
            var (x0, y0, x1, y1) = PanelRect(panel);
            var mark = Ui.Node(plate, "Mark");
            mark.anchorMin = new Vector2(x0, y0);
            mark.anchorMax = new Vector2(x1, y1);
            mark.offsetMin = mark.offsetMax = Vector2.zero;
            const float t = 7f;
            void Edge(string n, Vector2 a0, Vector2 a1, Vector2 o0, Vector2 o1)
            {
                var e = Ui.Node(mark, n);
                e.anchorMin = a0; e.anchorMax = a1; e.offsetMin = o0; e.offsetMax = o1;
                var img = e.gameObject.AddComponent<Image>();
                img.color = Pal.Paper;
                img.raycastTarget = false;
            }
            Edge("Top", new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -t), Vector2.zero);
            Edge("Bottom", Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, t));
            Edge("Left", Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(t, 0));
            Edge("Right", new Vector2(1, 0), Vector2.one, new Vector2(-t, 0), Vector2.zero);
        }

        private void Bubble(Transform plate, SceneBeat beat)
        {
            float x0 = 0.04f, x1 = 0.96f, top = 0.96f;
            if (beat.Panel == 2) { x1 = 0.47f; top = 0.50f; }
            else if (beat.Panel == 3) { x0 = 0.53f; top = 0.50f; }
            var card = Ui.Panel(plate, "Bubble", Pal.Paper, Pal.Ink, 4f, 16);
            card.anchorMin = new Vector2(x0, top);
            card.anchorMax = new Vector2(x1, top);
            card.pivot = new Vector2(0.5f, 1f);
            card.anchoredPosition = Vector2.zero;
            card.sizeDelta = Vector2.zero;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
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
