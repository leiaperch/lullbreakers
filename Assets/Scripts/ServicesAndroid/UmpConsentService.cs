using System;
using Lullbreakers.Game;
using UnityEngine;
using Ump = GoogleMobileAds.Ump.Api;

namespace Lullbreakers.Services.Android
{
    /// <summary>Formulaire de consentement Google UMP.</summary>
    public sealed class UmpConsentService : IConsentService
    {
        public ConsentStatus Status
        {
            get
            {
                switch (Ump.ConsentInformation.ConsentStatus)
                {
                    case Ump.ConsentStatus.Required: return ConsentStatus.Required;
                    case Ump.ConsentStatus.NotRequired: return ConsentStatus.NotRequired;
                    case Ump.ConsentStatus.Obtained: return ConsentStatus.Obtained;
                    default: return ConsentStatus.Unknown;
                }
            }
        }

        public bool CanRequestAds => Ump.ConsentInformation.CanRequestAds();

        public bool PrivacyOptionsRequired => Ump.ConsentInformation.PrivacyOptionsRequirementStatus == Ump.PrivacyOptionsRequirementStatus.Required;

        private const string PurposeConsentsKey = "IABTCF_PurposeConsents";

        /// <summary>La réponse UMP en signaux Consent Mode ; les finalités sont lues dans les préférences par défaut, où l'UMP écrit la chaîne TCF.</summary>
        public ConsentChoices Choices => ConsentChoices.From(Status, ReadPurposes());

        private static string ReadPurposes()
        {
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var manager = new AndroidJavaClass("android.preference.PreferenceManager"))
                using (var prefs = manager.CallStatic<AndroidJavaObject>("getDefaultSharedPreferences", activity))
                    return prefs.Call<string>("getString", PurposeConsentsKey, "");
            }
            catch (Exception) { return ""; }
        }

        public void Gather(Action<bool> done)
        {
            Ump.ConsentInformation.Update(new Ump.ConsentRequestParameters(), updateError =>
            {
                if (updateError != null) { done?.Invoke(CanRequestAds); return; }
                Ump.ConsentForm.LoadAndShowConsentFormIfRequired(formError => done?.Invoke(CanRequestAds));
            });
        }

        public void ShowPrivacyOptions(Action<string> done) => Ump.ConsentForm.ShowPrivacyOptionsForm(error => done?.Invoke(error?.Message));
    }
}
