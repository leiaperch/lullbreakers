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
            GameServices.Install(new UmpConsentService(), new AdMobAdsService(), new PlayBillingPurchaseService(), null);
#endif
        }
    }

    /// <summary>Identifiants de TEST officiels de Google (exemples publics) : à remplacer par ceux d'AdMob avant toute publication.</summary>
    public static class AdMobIds
    {
        /// <summary>ID d'application de test, aussi écrit dans GoogleMobileAdsSettings par BuildApk.</summary>
        public const string TestAppId = "ca-app-pub-3940256099942544~3347511713";
        /// <summary>Bloc de pub récompensée de test.</summary>
        public const string TestRewardedUnitId = "ca-app-pub-3940256099942544/5224354917";
    }
}
