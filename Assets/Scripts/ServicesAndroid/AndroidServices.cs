using Lullbreakers.Game;
using UnityEngine;

namespace Lullbreakers.Services.Android
{
    /// <summary>Branche les vrais services sur l'appareil Android ; l'éditeur et les tests gardent les faux.</summary>
    public static class AndroidServices
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
#if !UNITY_EDITOR
            GameServices.Install(new UmpConsentService(), new AdMobAdsService(), new PlayBillingPurchaseService(), null, Analytics());
#endif
        }

#if !UNITY_EDITOR
        /// <summary>Firebase si le build porte sa configuration, TikTok si le build de sortie porte ses identifiants ; chacun attend la réponse UMP.</summary>
        private static IAnalyticsSink Analytics()
        {
            var sinks = new System.Collections.Generic.List<IAnalyticsSink>();
            if (FirebaseAnalyticsSink.Configured) sinks.Add(new FirebaseAnalyticsSink());
            var ids = AttributionIds.Load();
            if (ids != null) sinks.Add(new AttributionGate(new TikTokAttributionClient(ids)));
            return sinks.Count == 0 ? null : new CompositeAnalyticsSink(sinks.ToArray());
        }
#endif
    }

    /// <summary>Identifiants de TEST officiels de Google (exemples publics) pour les builds de test ; le build de sortie embarque ceux du compte AdMob.</summary>
    public static class AdMobIds
    {
        /// <summary>ID d'application de test, aussi écrit dans GoogleMobileAdsSettings par BuildApk.</summary>
        public const string TestAppId = "ca-app-pub-3940256099942544~3347511713";
        /// <summary>Bloc de pub récompensée de test.</summary>
        public const string TestRewardedUnitId = "ca-app-pub-3940256099942544/5224354917";

        private const string UnitResource = "AdMobUnit";

        /// <summary>Bloc de production lu dans Resources/AdMobUnit.txt, que seul le build de sortie écrit ; sinon, et en build de développement, le bloc de test.</summary>
        public static string RewardedUnitId
        {
            get
            {
                var file = Resources.Load<TextAsset>(UnitResource);
                bool real = file != null && !string.IsNullOrWhiteSpace(file.text) && !Debug.isDebugBuild;
                return real ? file.text.Trim() : TestRewardedUnitId;
            }
        }
    }
}
