using System;
using System.Diagnostics;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;
using Lullbreakers.Game;
using Debug = UnityEngine.Debug;

namespace Lullbreakers.EditorTools
{
    /// <summary>
    /// Coût CPU d'une sélection de carte en combat : <c>Unity -batchmode -projectPath . -executeMethod Lullbreakers.EditorTools.Perf.Run</c>.
    /// Mesure le clic (Render) puis la mise à jour des canevas, en ms et en Ko alloués.
    /// </summary>
    public static class Perf
    {
        private sealed class MemoryStore : ISaveStore
        {
            private string _save;
            public string Load() => _save;
            public void Save(string save) => _save = save;
            public void Clear() => _save = null;
            public int Runs { get; set; }
            public int Wins { get; set; }
            public bool IntroSeen { get; set; }
            public bool SoundOff { get; set; }
            public string LastChampion { get; set; } = "";
            public string ProfileJson { get; set; } = "";
            public float MusicVolume { get; set; } = 1f;
            public float EffectsVolume { get; set; } = 1f;
            public float VoiceVolume { get; set; } = 1f;
            public bool Vibration { get; set; } = true;
            public bool ReduceMotion { get; set; }
        }

        public static void Run()
        {
            var app = GameApp.Create(new MemoryStore());
            try
            {
                app.StartForTest("rasp", 400);
                while (app.ScreenName != "combat")
                {
                    if (!Click(app, "start") && !Click(app, "door:0")) throw new Exception("pas de combat : " + app.ScreenName);
                }
                var canvas = app.GetComponentInChildren<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                Canvas.ForceUpdateCanvases();
                Debug.Log($"[Perf] objets={app.Content.GetComponentsInChildren<Transform>(true).Length} graphics={app.Content.GetComponentsInChildren<Graphic>(true).Length}" +
                          $" effets={app.Content.GetComponentsInChildren<Shadow>(true).Length} texts={app.Content.GetComponentsInChildren<Text>(true).Length}");
                var select = new double[40];
                var update = new double[40];
                var alloc = new long[40];
                var play = new double[40];
                for (int i = 0; i < 40; i++)
                {
                    var snap = app.Session.Run.Combat.Snapshot();
                    var card = snap.Hand.FirstOrDefault(c => c.Playable);
                    if (card == null) { Click(app, "end"); i--; continue; }
                    GC.Collect();
                    long before = GC.GetTotalMemory(false);
                    var sw = Stopwatch.StartNew();
                    Click(app, "card:" + card.Uid);
                    select[i] = sw.Elapsed.TotalMilliseconds;
                    sw.Restart();
                    Canvas.ForceUpdateCanvases();
                    update[i] = sw.Elapsed.TotalMilliseconds;
                    alloc[i] = (GC.GetTotalMemory(false) - before) / 1024;
                    sw.Restart();
                    Click(app, "card:" + card.Uid);
                    play[i] = sw.Elapsed.TotalMilliseconds;
                }
                Debug.Log($"[Perf] selection ms med={Median(select):F1} max={select.Max():F1} | canevas ms med={Median(update):F1} max={update.Max():F1} | jouer ms med={Median(play):F1} max={play.Max():F1} | alloc Ko med={alloc.OrderBy(x => x).ElementAt(20)}");
            }
            catch (Exception e) { Debug.LogError("[Perf] echec : " + e); }
            finally
            {
                UnityEngine.Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        private static double Median(double[] v) => v.OrderBy(x => x).ElementAt(v.Length / 2);

        private static bool Click(GameApp app, string prefix)
        {
            var b = app.Content.GetComponentsInChildren<Button>(false).FirstOrDefault(x => x.name.StartsWith(prefix) && x.interactable);
            if (b == null) return false;
            b.onClick.Invoke();
            return true;
        }
    }
}
