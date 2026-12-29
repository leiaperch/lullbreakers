using System;
using System.Collections.Generic;

namespace Lullbreakers.Game
{
    /// <summary>Un paramètre d'événement : une chaîne ou un entier, jamais de donnée personnelle.</summary>
    public readonly struct AnalyticsParam
    {
        public readonly string Key;
        public readonly string Text;
        public readonly long Number;
        public readonly bool IsNumber;

        public AnalyticsParam(string key, string text) { Key = key; Text = text; Number = 0; IsNumber = false; }
        public AnalyticsParam(string key, long number) { Key = key; Text = null; Number = number; IsNumber = true; }
    }

    /// <summary>Noms des événements (snake_case) et de leurs paramètres.</summary>
    public static class AnalyticsEvents
    {
        public const string RunStart = "run_start";
        public const string RunEnd = "run_end";
        public const string ChampionPurchase = "champion_purchase";
        public const string CassettePackPurchase = "cassette_pack_purchase";
        public const string RewardedAdWatched = "rewarded_ad_watched";
        public const string TutorialBegin = "tutorial_begin";
        public const string TutorialComplete = "tutorial_complete";
        public const string FightStart = "fight_start";
        public const string FightEnd = "fight_end";

        public const string Champion = "champion";
        public const string Mode = "mode";
        public const string Result = "result";
        public const string District = "district";
        public const string Crossroad = "crossroad";
        public const string PackId = "pack_id";
        public const string Placement = "placement";
        public const string Fight = "fight";
        public const string Turns = "turns";

        public const string ResultVictory = "victory";
        public const string ResultDefeat = "defeat";
    }

    /// <summary>
    /// Les quatre signaux du Consent Mode v2 de Google. <see cref="AttributionAllowed"/> commande le SDK d'attribution TikTok :
    /// il faut que le joueur ait répondu au formulaire UMP et accepté la finalité « données utilisateur pour la publicité ».
    /// </summary>
    public readonly struct ConsentChoices
    {
        /// <summary>Hors de l'EEE, du Royaume-Uni et de la Suisse l'UMP ne montre aucun formulaire (statut NotRequired) : le joueur n'a rien accepté, l'attribution TikTok reste donc éteinte.</summary>
        public const bool AttributionOnNotRequired = false;

        public readonly bool AnalyticsStorage, AdStorage, AdUserData, AdPersonalization, AttributionAllowed;

        public ConsentChoices(bool analyticsStorage, bool adStorage, bool adUserData, bool adPersonalization, bool attributionAllowed)
        {
            AnalyticsStorage = analyticsStorage;
            AdStorage = adStorage;
            AdUserData = adUserData;
            AdPersonalization = adPersonalization;
            AttributionAllowed = attributionAllowed;
        }

        public static ConsentChoices Denied => default;

        /// <summary>
        /// Traduit la réponse UMP. Les finalités viennent de la chaîne TCF <c>IABTCF_PurposeConsents</c> (un caractère 0 ou 1 par finalité, la première en tête) :
        /// ad_storage = finalité 1 ; analytics_storage = 1 et 7 ; ad_user_data = 1 et 7 ; ad_personalization = 1, 3 et 4.
        /// Sans formulaire requis tout est accordé à Firebase ; tant que la réponse manque tout est refusé.
        /// </summary>
        public static ConsentChoices From(ConsentStatus status, string purposeConsents)
        {
            switch (status)
            {
                case ConsentStatus.NotRequired:
                    return new ConsentChoices(true, true, true, true, AttributionOnNotRequired);
                case ConsentStatus.Obtained:
                    bool storage = Purpose(purposeConsents, 1);
                    bool measure = storage && Purpose(purposeConsents, 7);
                    bool personal = storage && Purpose(purposeConsents, 3) && Purpose(purposeConsents, 4);
                    return new ConsentChoices(measure, storage, measure, personal, measure);
                default:
                    return Denied;
            }
        }

        /// <summary>Vrai quand la finalité n°<paramref name="number"/> (à partir de 1) est accordée dans la chaîne TCF.</summary>
        public static bool Purpose(string purposeConsents, int number)
            => !string.IsNullOrEmpty(purposeConsents) && number >= 1 && number <= purposeConsents.Length && purposeConsents[number - 1] == '1';
    }

    /// <summary>Un destinataire des mesures : Firebase Analytics, ou le SDK d'attribution TikTok.</summary>
    public interface IAnalyticsSink
    {
        /// <summary>Appelé à chaque nouvelle réponse de consentement : au lancement puis après « Privacy options ».</summary>
        void ApplyConsent(ConsentChoices consent);
        void Log(string name, IReadOnlyList<AnalyticsParam> parameters);
        /// <summary>Un achat en argent réel ; <paramref name="amount"/> est le prix payé, <paramref name="currency"/> son code ISO 4217.</summary>
        void Purchase(string productId, double amount, string currency);
    }

    public sealed class NullAnalyticsSink : IAnalyticsSink
    {
        public void ApplyConsent(ConsentChoices consent) { }
        public void Log(string name, IReadOnlyList<AnalyticsParam> parameters) { }
        public void Purchase(string productId, double amount, string currency) { }
    }

    /// <summary>Transmet chaque appel à tous les destinataires ; l'échec de l'un n'arrête pas les autres.</summary>
    public sealed class CompositeAnalyticsSink : IAnalyticsSink
    {
        private readonly IAnalyticsSink[] _sinks;

        public CompositeAnalyticsSink(params IAnalyticsSink[] sinks) => _sinks = sinks ?? new IAnalyticsSink[0];

        public void ApplyConsent(ConsentChoices consent) => Each(s => s.ApplyConsent(consent));
        public void Log(string name, IReadOnlyList<AnalyticsParam> parameters) => Each(s => s.Log(name, parameters));
        public void Purchase(string productId, double amount, string currency) => Each(s => s.Purchase(productId, amount, currency));

        private void Each(Action<IAnalyticsSink> call)
        {
            foreach (var sink in _sinks)
            {
                try { call(sink); }
                catch (Exception error) { GameServices.Crash.Record(error); }
            }
        }
    }

    /// <summary>Le SDK d'attribution côté appareil (TikTok) : ce que <see cref="AttributionGate"/> pilote.</summary>
    public interface IAttributionClient
    {
        /// <summary>Initialise le SDK et le démarre : à partir d'ici il envoie les installations, les lancements et les achats.</summary>
        void Start();
        /// <summary>Arrête l'envoi et vide ce qui attendait d'être envoyé.</summary>
        void Stop();
        void TrackPurchase(string productId, double amount, string currency);
    }

    /// <summary>
    /// Règle de consentement du SDK d'attribution : rien n'est initialisé ni envoyé avant la réponse UMP, le SDK s'arrête si le joueur retire son accord
    /// et redémarre s'il le redonne. Un achat hors consentement est abandonné, pas mis en file.
    /// </summary>
    public sealed class AttributionGate : IAnalyticsSink
    {
        private readonly IAttributionClient _client;

        public bool Running { get; private set; }

        public AttributionGate(IAttributionClient client) => _client = client;

        public void ApplyConsent(ConsentChoices consent)
        {
            if (consent.AttributionAllowed && !Running)
            {
                _client.Start();
                Running = true;
            }
            else if (!consent.AttributionAllowed && Running)
            {
                Running = false;
                _client.Stop();
            }
        }

        /// <summary>L'attribution ne remonte que l'installation, le lancement (faits par le SDK) et les achats : les autres événements ne la concernent pas.</summary>
        public void Log(string name, IReadOnlyList<AnalyticsParam> parameters) { }

        public void Purchase(string productId, double amount, string currency)
        {
            if (Running) _client.TrackPurchase(productId, amount, currency);
        }
    }

    /// <summary>Enregistre ce qu'il reçoit : pour les tests et l'éditeur.</summary>
    public sealed class FakeAnalyticsSink : IAnalyticsSink
    {
        public readonly List<string> Events = new List<string>();
        public readonly List<IReadOnlyList<AnalyticsParam>> Parameters = new List<IReadOnlyList<AnalyticsParam>>();
        public readonly List<(string Product, double Amount, string Currency)> Purchases = new List<(string, double, string)>();
        public ConsentChoices Consent { get; private set; }
        public int ConsentCalls;

        public void ApplyConsent(ConsentChoices consent) { Consent = consent; ConsentCalls++; }

        public void Log(string name, IReadOnlyList<AnalyticsParam> parameters)
        {
            Events.Add(name);
            Parameters.Add(parameters);
        }

        public void Purchase(string productId, double amount, string currency) => Purchases.Add((productId, amount, currency));
    }
}
