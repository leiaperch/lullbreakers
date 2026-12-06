using UnityEngine;

namespace Lullbreakers.Game
{
    /// <summary>Crée le jeu au lancement, sans scène à remplir : la scène du build est vide.</summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start()
        {
            if (Object.FindFirstObjectByType<GameApp>() != null) return;
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;
            GameApp.Create(new PlayerPrefsStore());
        }
    }
}
