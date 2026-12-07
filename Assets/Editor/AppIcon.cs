using UnityEditor;
using UnityEditor.Android;
using UnityEditor.Build;
using UnityEngine;

namespace Lullbreakers.EditorTools
{
    /// <summary>
    /// Icône Android : image de Mend en premier plan de l'icône adaptative sur fond noir uni, la même image pour l'icône classique et ronde.
    /// À relancer par `-executeMethod Lullbreakers.EditorTools.AppIcon.Apply` si les images changent.
    /// </summary>
    public static class AppIcon
    {
        private const string Foreground = "Assets/Art/Icon/icon_foreground.png";
        private const string Background = "Assets/Art/Icon/icon_background.png";

        [MenuItem("Lullbreakers/Appliquer l'icône Android")]
        public static void Apply()
        {
            var fg = AssetDatabase.LoadAssetAtPath<Texture2D>(Foreground);
            var bg = AssetDatabase.LoadAssetAtPath<Texture2D>(Background);
            if (fg == null || bg == null) { Debug.LogError("[AppIcon] images absentes"); return; }
            var target = NamedBuildTarget.Android;
            foreach (var kind in new PlatformIconKind[] { AndroidPlatformIconKind.Adaptive, AndroidPlatformIconKind.Round, AndroidPlatformIconKind.Legacy })
            {
                var icons = PlayerSettings.GetPlatformIcons(target, kind);
                foreach (var icon in icons)
                    icon.SetTextures(kind == AndroidPlatformIconKind.Adaptive ? new[] { bg, fg } : new[] { fg });
                PlayerSettings.SetPlatformIcons(target, kind, icons);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[AppIcon] appliquée");
        }
    }
}
