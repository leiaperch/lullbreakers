using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Game;

namespace Lullbreakers.EditorTools
{
    /// <summary>
    /// Captures de l'interface : <c>Unity -batchmode -projectPath . -executeMethod Lullbreakers.EditorTools.Screenshots.Capture </c>
    /// (sans -nographics ni -quit). Chaque écran est joué par clics, rendu dans une texture 1080 x 1920 et écrit dans Builds/Screens.
    /// </summary>
    public static class Screenshots
    {
        private const int Width = 1080;
        private const int Height = 1920;
        private const string OutDir = "Builds/Screens";
        private const int MaxSteps = 40;

        private sealed class MemoryStore : ISaveStore
        {
            private string _save;
            public string Load() => _save;
            public void Save(string save) => _save = save;
            public void Clear() => _save = null;
            public int Runs { get; set; }
            public int Wins { get; set; }
        }

        public static void Capture()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore());
            try
            {
                string champion = ArgValue("-champion") ?? "rasp";
                Click(app, "champion:" + champion);
                Write(app, "menu");
                Click(app, "start");
                Write(app, "map");
                Click(app, "door:0");
                Write(app, "combat");
                Debug.Log("[Screenshots] fait");
            }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        private static string ArgValue(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private static bool Click(GameApp app, string prefix)
        {
            var b = app.Content.GetComponentsInChildren<Button>(false).FirstOrDefault(x => x.name.StartsWith(prefix) && x.interactable);
            if (b == null) return false;
            b.onClick.Invoke();
            return true;
        }

        private static void Write(GameApp app, string name)
        {
            var canvas = app.GetComponentInChildren<Canvas>();
            var cam = app.GetComponentInChildren<Camera>();
            var rt = new RenderTexture(Width, Height, 24);
            cam.targetTexture = rt;
            cam.orthographic = true;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
