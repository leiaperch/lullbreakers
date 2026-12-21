using System;
using Lullbreakers.Game;
using UnityEngine;

namespace Lullbreakers.Services.Android
{
    /// <summary>Identifiants TikTok du build de sortie, lus dans Resources/AttributionIds.txt que seul le build de sortie écrit.</summary>
    [Serializable]
    public sealed class AttributionIds
    {
        public string tiktokAppId;
        public string tiktokAndroidAppId;
        /// <summary>App Secret de l'Events Manager ; vide, le SDK démarre sans.</summary>
        public string tiktokAppSecret;

        private const string Resource = "AttributionIds";

        public bool Valid => !string.IsNullOrWhiteSpace(tiktokAppId) && !string.IsNullOrWhiteSpace(tiktokAndroidAppId);

        /// <summary>Les identifiants du build, ou null : un build de test n'a pas le fichier et n'envoie rien à TikTok.</summary>
        public static AttributionIds Load()
        {
            var file = Resources.Load<TextAsset>(Resource);
            if (file == null || Debug.isDebugBuild) return null;
            var ids = JsonUtility.FromJson<AttributionIds>(file.text);
            return ids != null && ids.Valid ? ids : null;
        }
    }

    /// <summary>Le SDK TikTok Business pour Android, par le pont Java <c>TikTokBridge</c>.</summary>
    public sealed class TikTokAttributionClient : IAttributionClient
    {
        private const string BridgeClass = "com.altaxia.lullbreakers.TikTokBridge";
        private readonly AttributionIds _ids;

        public TikTokAttributionClient(AttributionIds ids) => _ids = ids;

        public void Start() => Call("start", _ids.tiktokAndroidAppId, _ids.tiktokAppId, _ids.tiktokAppSecret ?? "");

        public void Stop() => Call("stop");

        public void TrackPurchase(string productId, double amount, string currency) => Call("purchase", productId, amount, currency);

        private static void Call(string method, params object[] args)
        {
            try
            {
                using (var bridge = new AndroidJavaClass(BridgeClass)) bridge.CallStatic(method, args);
            }
            catch (Exception error) { GameServices.Crash.Record(error); }
        }
    }
}
