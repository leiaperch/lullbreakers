using System;
using GoogleMobileAds.Api;
using Lullbreakers.Game;

namespace Lullbreakers.Services.Android
{
    /// <summary>Pub récompensée AdMob : identifiants de test, sauf dans le build de sortie.</summary>
    public sealed class AdMobAdsService : IAdsService
    {
        private RewardedAd _ad;

        public bool IsInitialized { get; private set; }
        public bool IsLoaded => _ad != null && _ad.CanShowAd();

        public void Initialize(Action done)
        {
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            MobileAds.Initialize(_ =>
            {
                IsInitialized = true;
                done?.Invoke();
            });
        }

        public void Load(Action<bool> done)
        {
            if (!IsInitialized) { done?.Invoke(false); return; }
            _ad?.Destroy();
            _ad = null;
            RewardedAd.Load(AdMobIds.RewardedUnitId, new AdRequest(), (ad, error) =>
            {
                if (error != null || ad == null) { done?.Invoke(false); return; }
                _ad = ad;
                done?.Invoke(true);
            });
        }

        public void ShowRewarded(Action onRewarded, Action<string> onFailed)
        {
            if (!IsLoaded) { onFailed?.Invoke("not loaded"); return; }
            var ad = _ad;
            _ad = null;
            bool earned = false;
            ad.OnAdFullScreenContentFailed += error => onFailed?.Invoke(error.GetMessage());
            ad.OnAdFullScreenContentClosed += () =>
            {
                if (!earned) onFailed?.Invoke("closed before the reward");
                Load(_ => { });
            };
            ad.Show(_ =>
            {
                earned = true;
                onRewarded?.Invoke();
            });
        }
    }
}
