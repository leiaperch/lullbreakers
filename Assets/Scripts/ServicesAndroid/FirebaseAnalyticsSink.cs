using System;
using System.Collections.Generic;
using Firebase;
using Firebase.Analytics;
using Firebase.Extensions;
using Lullbreakers.Game;
using UnityEngine;
using FirebaseConsentStatus = Firebase.Analytics.ConsentStatus;

namespace Lullbreakers.Services.Android
{
    /// <summary>
    /// Firebase Analytics en Consent Mode v2 : le manifeste refuse les quatre signaux par défaut, la réponse UMP les accorde ensuite.
    /// Sans <c>google-services.json</c> dans le build, <see cref="Configured"/> est faux et cette classe n'est pas créée.
    /// </summary>
    public sealed class FirebaseAnalyticsSink : IAnalyticsSink
    {
        private const int MaxWaiting = 64;
        private const string ConfigResource = "google_app_id";

        private readonly Queue<Action> _waiting = new Queue<Action>();
        private ConsentChoices? _consent;
        private bool _ready, _failed;

        /// <summary>Vrai quand le build contient la configuration Firebase (la ressource <c>google_app_id</c> que génère google-services.json).</summary>
        public static bool Configured
        {
            get
            {
                try
                {
                    using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                    using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    using (var resources = activity.Call<AndroidJavaObject>("getResources"))
                        return resources.Call<int>("getIdentifier", ConfigResource, "string", activity.Call<string>("getPackageName")) != 0;
                }
                catch (Exception) { return false; }
            }
        }

        public FirebaseAnalyticsSink()
        {
            FirebaseApp.CheckAndFixDependenciesAsync().ContinueWithOnMainThread(task =>
            {
                if (task.IsFaulted || task.Result != DependencyStatus.Available)
                {
                    _failed = true;
                    _waiting.Clear();
                    return;
                }
                _ready = true;
                Guard(() => { if (_consent.HasValue) Send(_consent.Value); });
                while (_waiting.Count > 0) Guard(_waiting.Dequeue());
            });
        }

        public void ApplyConsent(ConsentChoices consent)
        {
            _consent = consent;
            if (_ready) Guard(() => Send(consent));
        }

        public void Log(string name, IReadOnlyList<AnalyticsParam> parameters)
        {
            if (_failed) return;
            void Send()
            {
                var list = new Parameter[parameters.Count];
                for (int i = 0; i < list.Length; i++)
                {
                    var p = parameters[i];
                    list[i] = p.IsNumber ? new Parameter(p.Key, p.Number) : new Parameter(p.Key, p.Text ?? "");
                }
                FirebaseAnalytics.LogEvent(name, list);
            }
            if (_ready) Guard(Send);
            else if (_waiting.Count < MaxWaiting) _waiting.Enqueue(Send);
        }

        /// <summary>L'événement standard <c>purchase</c> avec le montant payé ; sans prix connu du magasin (montant nul ou devise vide) rien n'est envoyé.</summary>
        public void Purchase(string productId, double amount, string currency)
        {
            if (amount <= 0 || string.IsNullOrEmpty(currency)) return;
            void Send() => FirebaseAnalytics.LogEvent(FirebaseAnalytics.EventPurchase,
                new Parameter(FirebaseAnalytics.ParameterValue, amount),
                new Parameter(FirebaseAnalytics.ParameterCurrency, currency),
                new Parameter(AnalyticsEvents.PackId, productId));
            if (_ready) Guard(Send);
            else if (!_failed && _waiting.Count < MaxWaiting) _waiting.Enqueue(Send);
        }

        private static void Send(ConsentChoices consent)
        {
            FirebaseAnalytics.SetConsent(new Dictionary<ConsentType, FirebaseConsentStatus>
            {
                { ConsentType.AnalyticsStorage, Status(consent.AnalyticsStorage) },
                { ConsentType.AdStorage, Status(consent.AdStorage) },
                { ConsentType.AdUserData, Status(consent.AdUserData) },
                { ConsentType.AdPersonalization, Status(consent.AdPersonalization) },
            });
        }

        private static FirebaseConsentStatus Status(bool granted) => granted ? FirebaseConsentStatus.Granted : FirebaseConsentStatus.Denied;

        private static void Guard(Action call)
        {
            try { call(); }
            catch (Exception error) { GameServices.Crash.Record(error); }
        }
    }
}
