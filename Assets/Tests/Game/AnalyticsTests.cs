using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game.Tests
{
    /// <summary>Consentement des mesures : traduction de la réponse UMP, règle de TikTok et événements envoyés par le jeu.</summary>
    public class AnalyticsTests
    {
        private const string AllPurposes = "1111111111";
        private const string NoPurposes = "0000000000";

        private sealed class FakeClient : IAttributionClient
        {
            public int Starts, Stops;
            public readonly List<string> Purchases = new List<string>();
            public void Start() => Starts++;
            public void Stop() => Stops++;
            public void TrackPurchase(string productId, double amount, string currency) => Purchases.Add($"{productId} {amount} {currency}");
        }

        private GameApp _app;
        private MemoryStore _store;

        [SetUp]
        public void SetUp()
        {
            GameServices.UseFakes();
            ((FakeAdsService)GameServices.Ads).Initialize(null);
            _store = new MemoryStore();
        }

        [TearDown]
        public void TearDown()
        {
            if (_app != null) Object.DestroyImmediate(_app.gameObject);
            GameServices.UseFakes();
        }

        private static FakeAnalyticsSink Sink => (FakeAnalyticsSink)GameServices.Analytics;

        // --- traduction de la réponse UMP ---

        [Test]
        public void UnknownAndRequiredStatusesGrantNothing()
        {
            Assert.AreEqual(ConsentChoices.Denied, ConsentChoices.From(ConsentStatus.Unknown, AllPurposes));
            Assert.AreEqual(ConsentChoices.Denied, ConsentChoices.From(ConsentStatus.Required, AllPurposes));
        }

        [Test]
        public void ObtainedGrantsEachSignalFromItsPurposes()
        {
            var all = ConsentChoices.From(ConsentStatus.Obtained, AllPurposes);
            Assert.IsTrue(all.AdStorage && all.AnalyticsStorage && all.AdUserData && all.AdPersonalization && all.AttributionAllowed);

            var none = ConsentChoices.From(ConsentStatus.Obtained, NoPurposes);
            Assert.IsFalse(none.AdStorage || none.AnalyticsStorage || none.AdUserData || none.AdPersonalization || none.AttributionAllowed);

            // Finalités 1 et 7 seules : mesure accordée, personnalisation refusée.
            var measureOnly = ConsentChoices.From(ConsentStatus.Obtained, "1000001000");
            Assert.IsTrue(measureOnly.AnalyticsStorage && measureOnly.AdUserData && measureOnly.AttributionAllowed);
            Assert.IsFalse(measureOnly.AdPersonalization);

            // Sans la finalité 1 (stockage), rien d'autre ne tient.
            var noStorage = ConsentChoices.From(ConsentStatus.Obtained, "0001001000");
            Assert.IsFalse(noStorage.AdStorage || noStorage.AnalyticsStorage || noStorage.AdPersonalization || noStorage.AttributionAllowed);
        }

        [Test]
        public void ObtainedWithoutTcfStringGrantsNothing()
        {
            Assert.AreEqual(ConsentChoices.Denied, ConsentChoices.From(ConsentStatus.Obtained, ""));
            Assert.AreEqual(ConsentChoices.Denied, ConsentChoices.From(ConsentStatus.Obtained, null));
        }

        [Test]
        public void NotRequiredGrantsFirebaseButNotAttribution()
        {
            var choices = ConsentChoices.From(ConsentStatus.NotRequired, "");
            Assert.IsTrue(choices.AnalyticsStorage && choices.AdStorage && choices.AdUserData && choices.AdPersonalization);
            Assert.AreEqual(ConsentChoices.AttributionOnNotRequired, choices.AttributionAllowed);
            Assert.IsFalse(choices.AttributionAllowed, "TikTok ne démarre qu'après une réponse explicite au formulaire");
        }

        // --- règle du SDK d'attribution ---

        [Test]
        public void AttributionStaysOffBeforeAnyAnswer()
        {
            var client = new FakeClient();
            var gate = new AttributionGate(client);
            gate.ApplyConsent(ConsentChoices.Denied);
            gate.Purchase("lb_coins_small", 0.99, "EUR");
            Assert.AreEqual(0, client.Starts);
            Assert.AreEqual(0, client.Stops);
            Assert.IsEmpty(client.Purchases);
            Assert.IsFalse(gate.Running);
        }

        [Test]
        public void AttributionStartsOnceOnAcceptanceAndSendsPurchases()
        {
            var client = new FakeClient();
            var gate = new AttributionGate(client);
            var yes = ConsentChoices.From(ConsentStatus.Obtained, AllPurposes);
            gate.ApplyConsent(yes);
            gate.ApplyConsent(yes);
            Assert.AreEqual(1, client.Starts);
            gate.Purchase("lb_coins_small", 0.99, "EUR");
            Assert.AreEqual(1, client.Purchases.Count);
        }

        [Test]
        public void AttributionStopsWhenConsentIsWithdrawnAndRestartsWhenGivenAgain()
        {
            var client = new FakeClient();
            var gate = new AttributionGate(client);
            var yes = ConsentChoices.From(ConsentStatus.Obtained, AllPurposes);
            gate.ApplyConsent(yes);
            gate.ApplyConsent(ConsentChoices.From(ConsentStatus.Obtained, NoPurposes));
            Assert.AreEqual(1, client.Stops);
            Assert.IsFalse(gate.Running);
            gate.Purchase("lb_coins_small", 0.99, "EUR");
            Assert.IsEmpty(client.Purchases, "un achat hors consentement est abandonné");
            gate.ApplyConsent(yes);
            Assert.AreEqual(2, client.Starts);
        }

        [Test]
        public void AttributionIgnoresGameEvents()
        {
            var client = new FakeClient();
            var gate = new AttributionGate(client);
            gate.ApplyConsent(ConsentChoices.From(ConsentStatus.Obtained, AllPurposes));
            gate.Log(AnalyticsEvents.RunStart, new[] { new AnalyticsParam(AnalyticsEvents.Champion, "lathe") });
            Assert.IsEmpty(client.Purchases);
        }

        // --- build de sortie sans identifiants TikTok ---

        [Test]
        public void TikTokStaysInactiveWhileItsIdsAreMissing()
        {
            Assert.IsFalse(Lullbreakers.EditorTools.BuildApk.TikTokActive("", "", out string warning));
            StringAssert.Contains("tiktokAppId", warning);
            Assert.IsFalse(Lullbreakers.EditorTools.BuildApk.TikTokActive(null, null, out _));
            Assert.IsFalse(Lullbreakers.EditorTools.BuildApk.TikTokActive("REMPLACER_TIKTOK_APP_ID", "com.exemple.jeu", out _));
            Assert.IsFalse(Lullbreakers.EditorTools.BuildApk.TikTokActive("7000000000000000001", " ", out _), "un seul identifiant ne suffit pas");
        }

        [Test]
        public void TikTokIsActiveOnceBothIdsAreFilled()
        {
            Assert.IsTrue(Lullbreakers.EditorTools.BuildApk.TikTokActive("7000000000000000001", "com.exemple.jeu", out string warning));
            Assert.IsNull(warning);
        }

        [Test]
        public void WithoutAttributionIdsResourceNoAttributionClientIsBuilt()
        {
            Assert.IsNull(Resources.Load<TextAsset>("AttributionIds"), "le fichier n'existe que pendant un build de sortie avec les deux identifiants");
        }

        // --- branchement dans GameServices ---

        [Test]
        public void ConsentReachesTheSinksAfterTheFormAndAfterPrivacyOptions()
        {
            var consent = (FakeConsentService)GameServices.Consent;
            consent.Answer = ConsentChoices.From(ConsentStatus.Obtained, AllPurposes);
            GameServices.Start();
            Assert.AreEqual(1, Sink.ConsentCalls);
            Assert.IsTrue(Sink.Consent.AttributionAllowed);

            consent.Answer = ConsentChoices.From(ConsentStatus.Obtained, NoPurposes);
            string result = "pas appelé";
            GameServices.OpenPrivacyOptions(error => result = error);
            Assert.AreEqual(2, Sink.ConsentCalls);
            Assert.IsFalse(Sink.Consent.AttributionAllowed, "l'accord retiré dans « Privacy options » arrive aux destinataires");
            Assert.IsNull(result);
        }

        [Test]
        public void PackPurchaseSendsTheGameEventAndTheAmount()
        {
            GameServices.Purchases.Initialize(null);
            string pack = CoinPacks.Small;
            GameServices.Purchases.Buy(pack, (coins, error) => { });
            CollectionAssert.Contains(Sink.Events, AnalyticsEvents.CassettePackPurchase);
            Assert.AreEqual(1, Sink.Purchases.Count);
            Assert.AreEqual(pack, Sink.Purchases[0].Product);
        }

        // --- événements du jeu ---

        private static string Text(IReadOnlyList<AnalyticsParam> parameters, string key) => parameters.First(p => p.Key == key).Text;

        private static IReadOnlyList<AnalyticsParam> Last(string name) => Sink.Parameters[Sink.Events.LastIndexOf(name)];

        [Test]
        public void StartingARunSendsChampionAndMode()
        {
            _app = GameApp.Create(_store, false);
            _app.StartForTest("lathe", 0);
            CollectionAssert.Contains(Sink.Events, AnalyticsEvents.RunStart);
            Assert.AreEqual("lathe", Text(Last(AnalyticsEvents.RunStart), AnalyticsEvents.Champion));
            Assert.AreEqual("run", Text(Last(AnalyticsEvents.RunStart), AnalyticsEvents.Mode));
        }

        [Test]
        public void BuyingAChampionSendsTheChampionPurchase()
        {
            var profile = ProfileRules.NewProfile(System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            profile.Cassettes = 700;
            _store.ProfileJson = ProfileRules.ToJson(profile);
            _app = GameApp.Create(_store, false);
            _app.ShowForTest("dealer");
            var buy = _app.Content.GetComponentsInChildren<Button>(false).First(b => b.name == "buy:pager" && b.interactable);
            buy.onClick.Invoke();
            CollectionAssert.Contains(Sink.Events, AnalyticsEvents.ChampionPurchase);
            Assert.AreEqual("pager", Text(Last(AnalyticsEvents.ChampionPurchase), AnalyticsEvents.Champion));
        }

        [Test]
        public void WatchingTheDailyAdSendsTheRewardedAdEvent()
        {
            _app = GameApp.Create(_store, false);
            _app.ShowForTest("dealer");
            var daily = _app.Content.GetComponentsInChildren<Button>(false).First(b => b.name == "daily");
            daily.onClick.Invoke();
            CollectionAssert.Contains(Sink.Events, AnalyticsEvents.RewardedAdWatched);
            Assert.AreEqual("daily", Text(Last(AnalyticsEvents.RewardedAdWatched), AnalyticsEvents.Placement));
        }

        // --- premiers combats ---

        private const int SafeVoice = 400;
        private const int LowVoice = 1;
        private const int Guard = 3000;

        /// <summary>Joue la run action par action et la règle après chacune, comme le fait l'appli.</summary>
        private void PlayUntil(System.Func<MapRun, bool> done)
        {
            var session = _app.Session;
            for (int i = 0; i < Guard && !done(session.Run); i++)
            {
                GameSessionTests.AutoPlay(session, 1);
                _app.SettleForTest();
            }
            Assert.IsTrue(done(session.Run), "étape jamais atteinte");
        }

        private static int Count(string name) => Sink.Events.Count(e => e == name);

        private static long Number(IReadOnlyList<AnalyticsParam> parameters, string key) => parameters.First(p => p.Key == key).Number;

        private static List<long> Fights(string name) =>
            Sink.Events.Select((e, i) => (e, i)).Where(x => x.e == name).Select(x => Number(Sink.Parameters[x.i], AnalyticsEvents.Fight)).ToList();

        [Test]
        public void TheFirstFightSendsItsStartThenItsEnd()
        {
            _app = GameApp.Create(_store, false);
            _app.StartForTest("rasp", SafeVoice);
            Assert.AreEqual(0, Count(AnalyticsEvents.FightStart), "la carte n'est pas un combat");
            PlayUntil(run => run.Stage == MapStage.Combat);
            _app.SettleForTest();
            Assert.AreEqual(1, Count(AnalyticsEvents.FightStart), "un seul envoi, même après une mise en pause");
            Assert.AreEqual(0, Count(AnalyticsEvents.FightEnd));
            Assert.AreEqual("rasp", Text(Last(AnalyticsEvents.FightStart), AnalyticsEvents.Champion));
            Assert.AreEqual("run", Text(Last(AnalyticsEvents.FightStart), AnalyticsEvents.Mode));

            PlayUntil(run => run.Stage != MapStage.Combat);
            Assert.AreEqual(1, Count(AnalyticsEvents.FightEnd));
            Assert.AreEqual(1, Number(Last(AnalyticsEvents.FightEnd), AnalyticsEvents.Fight));
            Assert.AreEqual("victory", Text(Last(AnalyticsEvents.FightEnd), AnalyticsEvents.Result));
            Assert.GreaterOrEqual(Number(Last(AnalyticsEvents.FightEnd), AnalyticsEvents.Turns), 1);
        }

        [Test]
        public void OnlyTheFirstFightsOfARunAreSent()
        {
            _app = GameApp.Create(_store, false);
            _app.StartForTest("rasp", SafeVoice);
            PlayUntil(run => run.CombatsPlayed > GameApp.TrackedFights + 1 || run.Stage == MapStage.End);
            Assert.Greater(_app.Session.Run.CombatsPlayed, GameApp.TrackedFights, "la run va au-delà des combats mesurés");
            var expected = Enumerable.Range(1, GameApp.TrackedFights).Select(n => (long)n).ToList();
            CollectionAssert.AreEqual(expected, Fights(AnalyticsEvents.FightStart));
            CollectionAssert.AreEqual(expected, Fights(AnalyticsEvents.FightEnd));
        }

        [Test]
        public void ALostFightIsSentBeforeTheEndOfTheRun()
        {
            _app = GameApp.Create(_store, false);
            _app.StartForTest("rasp", LowVoice);
            PlayUntil(run => run.Stage == MapStage.End);
            Assert.AreEqual("defeat", Text(Last(AnalyticsEvents.FightEnd), AnalyticsEvents.Result));
            Assert.Less(Sink.Events.LastIndexOf(AnalyticsEvents.FightEnd), Sink.Events.IndexOf(AnalyticsEvents.RunEnd));
        }

        [Test]
        public void AResumedRunDoesNotSendItsFightTwice()
        {
            _app = GameApp.Create(_store, false);
            _app.StartForTest("rasp", SafeVoice);
            PlayUntil(run => run.Stage == MapStage.Combat);
            Object.DestroyImmediate(_app.gameObject);

            _app = GameApp.Create(_store, false);
            _app.SelectForTest("rasp");
            _app.Content.GetComponentsInChildren<Button>(false).First(b => b.name == "continue").onClick.Invoke();
            _app.SettleForTest();
            Assert.AreEqual(1, Count(AnalyticsEvents.FightStart));
            PlayUntil(run => run.Stage != MapStage.Combat);
            Assert.AreEqual(1, Count(AnalyticsEvents.FightEnd));
            Assert.AreEqual(1, Number(Last(AnalyticsEvents.FightEnd), AnalyticsEvents.Fight));
        }

        [Test]
        public void TheGuidedFightSendsItsBeginningAndNoRunFight()
        {
            _app = GameApp.Create(_store, false);
            _app.SelectForTest("lathe");
            _app.Content.GetComponentsInChildren<Button>(false).First(b => b.name == "try-fight").onClick.Invoke();
            Assert.IsTrue(_app.GuidedOpen);
            _app.SettleForTest();
            Assert.AreEqual(1, Count(AnalyticsEvents.TutorialBegin));
            Assert.AreEqual("lathe", Text(Last(AnalyticsEvents.TutorialBegin), AnalyticsEvents.Champion));
            Assert.AreEqual(0, Count(AnalyticsEvents.FightStart));
        }

        [Test]
        public void EventParametersCarryNoPersonalData()
        {
            var allowed = new HashSet<string>
            {
                AnalyticsEvents.Champion, AnalyticsEvents.Mode, AnalyticsEvents.Result, AnalyticsEvents.District,
                AnalyticsEvents.Crossroad, AnalyticsEvents.PackId, AnalyticsEvents.Placement,
                AnalyticsEvents.Fight, AnalyticsEvents.Turns,
            };
            _app = GameApp.Create(_store, false);
            _app.StartForTest("lathe", SafeVoice);
            PlayUntil(run => run.Stage == MapStage.End);
            CollectionAssert.Contains(Sink.Events, AnalyticsEvents.FightEnd);
            CollectionAssert.Contains(Sink.Events, AnalyticsEvents.RunEnd);
            GameServices.Purchases.Initialize(null);
            GameServices.Purchases.Buy(CoinPacks.Small, (coins, error) => { });
            foreach (var parameters in Sink.Parameters)
                foreach (var p in parameters)
                    Assert.IsTrue(allowed.Contains(p.Key), "paramètre hors liste blanche : " + p.Key);
        }
    }
}
