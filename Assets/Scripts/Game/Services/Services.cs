using System;
using System.Collections.Generic;

namespace Lullbreakers.Game
{
    /// <summary>Un paquet de monnaie à vendre : l'identifiant du magasin, le gain, le prix tel que le magasin le localise (jamais codé en dur).</summary>
    public sealed class CoinPack
    {
        public string Id;
        public int Coins;
        public string Price = "";
    }

    /// <summary>Identifiants placeholder des paquets de monnaie, à remplacer par ceux de la Play Console.</summary>
    public static class CoinPacks
    {
        public const string Small = "lb_coins_small";
        public const string Medium = "lb_coins_medium";
        public const string Large = "lb_coins_large";

        public static List<CoinPack> Defaults() => new List<CoinPack>
        {
            new CoinPack { Id = Small, Coins = 100 },
            new CoinPack { Id = Medium, Coins = 550 },
            new CoinPack { Id = Large, Coins = 1200 },
        };
    }

    public enum ConsentStatus { Unknown, Required, NotRequired, Obtained }

    /// <summary>Formulaire de consentement (UMP) : demandé au premier lancement, avant toute requête de pub.</summary>
    public interface IConsentService
    {
        ConsentStatus Status { get; }
        /// <summary>Vrai quand une requête de pub est permise.</summary>
        bool CanRequestAds { get; }
        /// <summary>Vrai quand l'entrée « Confidentialité » doit rouvrir le formulaire.</summary>
        bool PrivacyOptionsRequired { get; }
        /// <summary>Met à jour l'état puis montre le formulaire s'il est requis ; rend CanRequestAds.</summary>
        void Gather(Action<bool> done);
        /// <summary>Rouvre le formulaire de choix ; rend un message d'erreur ou null.</summary>
        void ShowPrivacyOptions(Action<string> done);
    }

    /// <summary>Pub récompensée seulement : ni interstitielle, ni bannière.</summary>
    public interface IAdsService
    {
        bool IsInitialized { get; }
        bool IsLoaded { get; }
        void Initialize(Action done);
        void Load(Action<bool> done);
        /// <summary>Montre la pub chargée. onRewarded si le joueur l'a regardée, onFailed(message) sinon.</summary>
        void ShowRewarded(Action onRewarded, Action<string> onFailed);
    }

    public interface IPurchaseService
    {
        bool IsReady { get; }
        IReadOnlyList<CoinPack> Packs { get; }
        void Initialize(Action<bool> done);
        /// <summary>Lance l'achat ; rend le gain en pièces ou un message d'erreur.</summary>
        void Buy(string productId, Action<int, string> done);
        /// <summary>Restaure les achats ; rend le nombre de produits retrouvés.</summary>
        void Restore(Action<int, string> done);
    }

    public interface ICrashReporter
    {
        void Log(string message);
        void Record(Exception error);
        void SetKey(string key, string value);
    }

    /// <summary>Adaptateur vide : le projet Firebase n'existe pas encore.</summary>
    public sealed class NullCrashReporter : ICrashReporter
    {
        public void Log(string message) { }
        public void Record(Exception error) { }
        public void SetKey(string key, string value) { }
    }

    /// <summary>Points d'accès aux services. Les faux servent dans l'éditeur et les tests, l'adaptateur Android les remplace au démarrage.</summary>
    public static class GameServices
    {
        public static IConsentService Consent { get; private set; } = new FakeConsentService();
        public static IAdsService Ads { get; private set; } = new FakeAdsService();
        public static IPurchaseService Purchases { get; private set; } = new FakePurchaseService();
        public static ICrashReporter Crash { get; private set; } = new NullCrashReporter();
        private static bool _started;

        public static void Install(IConsentService consent, IAdsService ads, IPurchaseService purchases, ICrashReporter crash)
        {
            Consent = consent ?? Consent;
            Ads = ads ?? Ads;
            Purchases = purchases ?? Purchases;
            Crash = crash ?? Crash;
            _started = false;
        }

        /// <summary>Remet les faux (tests).</summary>
        public static void UseFakes() => Install(new FakeConsentService(), new FakeAdsService(), new FakePurchaseService(), new NullCrashReporter());

        /// <summary>Premier lancement : consentement d'abord, puis seulement les pubs et les achats. Sans effet au deuxième appel.</summary>
        public static void Start()
        {
            if (_started) return;
            _started = true;
            Purchases.Initialize(_ => { });
            Consent.Gather(canRequestAds =>
            {
                if (canRequestAds) Ads.Initialize(() => Ads.Load(_ => { }));
            });
        }
    }

    public sealed class FakeConsentService : IConsentService
    {
        public ConsentStatus Status { get; private set; } = ConsentStatus.Unknown;
        public bool CanRequestAds => Status == ConsentStatus.Obtained || Status == ConsentStatus.NotRequired;
        public bool PrivacyOptionsRequired { get; set; } = true;
        public int GatherCalls, PrivacyCalls;

        public void Gather(Action<bool> done)
        {
            GatherCalls++;
            Status = ConsentStatus.Obtained;
            done?.Invoke(true);
        }

        public void ShowPrivacyOptions(Action<string> done)
        {
            PrivacyCalls++;
            done?.Invoke(null);
        }
    }

    public sealed class FakeAdsService : IAdsService
    {
        public bool IsInitialized { get; private set; }
        public bool IsLoaded { get; private set; }
        public bool Succeeds = true;
        public int Shown, Loads;

        public void Initialize(Action done)
        {
            IsInitialized = true;
            done?.Invoke();
        }

        public void Load(Action<bool> done)
        {
            Loads++;
            IsLoaded = IsInitialized && Succeeds;
            done?.Invoke(IsLoaded);
        }

        public void ShowRewarded(Action onRewarded, Action<string> onFailed)
        {
            if (!IsLoaded) { onFailed?.Invoke("not loaded"); return; }
            IsLoaded = false;
            Shown++;
            onRewarded?.Invoke();
        }
    }

    public sealed class FakePurchaseService : IPurchaseService
    {
        private readonly List<CoinPack> _packs = CoinPacks.Defaults();
        public bool IsReady { get; private set; }
        public IReadOnlyList<CoinPack> Packs => _packs;
        public int Restores;
        public int OwnedToRestore = 1;

        public void Initialize(Action<bool> done)
        {
            foreach (var pack in _packs) pack.Price = "";
            IsReady = true;
            done?.Invoke(true);
        }

        public void Buy(string productId, Action<int, string> done)
        {
            var pack = _packs.Find(p => p.Id == productId);
            if (!IsReady || pack == null) { done?.Invoke(0, "unknown product"); return; }
            done?.Invoke(pack.Coins, null);
        }

        public void Restore(Action<int, string> done)
        {
            Restores++;
            done?.Invoke(OwnedToRestore, null);
        }
    }
}
