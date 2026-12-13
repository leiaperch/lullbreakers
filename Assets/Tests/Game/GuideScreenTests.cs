using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;
using Lullbreakers.Engine.Simulation;

namespace Lullbreakers.Game.Tests
{
    /// <summary>Le combat guidé joué au script, le bouton « Try a fight » des champions verrouillés et la fenêtre Keep.</summary>
    public class GuideScreenTests
    {
        private const int Guard = 300;
        private const int FightAttempts = 6;
        private GameApp _app;
        private MemoryStore _store;

        [SetUp]
        public void SetUp()
        {
            GameServices.UseFakes();
            ((FakeAdsService)GameServices.Ads).Initialize(null);
            VoicePlayer.Muted = true;
            _store = new MemoryStore();
        }

        [TearDown]
        public void TearDown()
        {
            Motion.ForceReduced(false);
            if (_app != null) Object.DestroyImmediate(_app.gameObject);
            GameServices.UseFakes();
        }

        private static long Now => System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private Profile Account() => ProfileRules.Load(_store.ProfileJson, Now);

        private void Give(System.Action<Profile> set)
        {
            var p = ProfileRules.NewProfile(Now);
            set(p);
            _store.ProfileJson = ProfileRules.ToJson(p);
        }

        private void Open() => _app = GameApp.Create(_store, false);

        private List<Button> Buttons(string name) =>
            _app.Content.GetComponentsInChildren<Button>(false).Concat(_app.Overlay.GetComponentsInChildren<Button>(false)).Where(b => b.name == name).ToList();

        private Button Named(string name) => Buttons(name).FirstOrDefault();

        private bool Click(string name)
        {
            var b = Named(name);
            if (b == null || !b.interactable) return false;
            b.onClick.Invoke();
            return true;
        }

        private IEnumerable<string> Texts() =>
            _app.Content.GetComponentsInChildren<Text>(false).Concat(_app.Overlay.GetComponentsInChildren<Text>(false)).Select(t => t.text);

        private bool Shows(string text) => Texts().Any(t => string.Equals(t, text, System.StringComparison.OrdinalIgnoreCase));

        private bool KeepOpen => Named("keep-later") != null;

        /// <summary>Joue le combat guidé en cliquant le script à la lettre ; renvoie les étapes non finies.</summary>
        private static bool Walk(GameSession s)
        {
            var combat = s.Run.Combat;
            for (int guard = 0; guard < Guard && combat.Result == null; guard++)
            {
                var snap = combat.Snapshot();
                if (snap.State == "choosing")
                {
                    var step0 = s.Guide.Current(snap.Turn)?.Step;
                    var pick = snap.Choice.Cards?.FirstOrDefault(c => step0 != null && c.Id == step0.UntilCard) ?? snap.Choice.Cards?.FirstOrDefault();
                    s.Choose(pick != null ? pick.Uid : snap.Choice.Options[0]);
                    continue;
                }
                var now = s.Guide.Current(snap.Turn);
                if (now == null) return true;
                if (now.Value.Waiting) { s.EndTurn(); continue; }
                var step = now.Value.Step;
                if (step.IsNext) { s.Guide.Ack(); continue; }
                if (step.UntilType == "endTurn") { s.EndTurn(); continue; }
                string aim = step.Target.StartsWith("card:") ? step.Target.Substring(5) : null;
                var card = snap.Hand.FirstOrDefault(c => c.Playable && c.Id == step.UntilCard)
                    ?? snap.Hand.FirstOrDefault(c => c.Playable && c.Id == aim)
                    ?? snap.Hand.FirstOrDefault(c => c.Playable);
                if (card == null || !s.PlayCard(card.Uid, card.NeedsTarget ? snap.Enemies[0].Uid : null)) s.EndTurn();
            }
            return s.Guide.Current(combat.Snapshot().Turn) == null;
        }

        [TestCase("rasp")]
        [TestCase("keena")]
        [TestCase("lathe")]
        [TestCase("bodge")]
        [TestCase("rally")]
        [TestCase("mend")]
        [TestCase("fray")]
        [TestCase("tarry")]
        [TestCase("crank")]
        [TestCase("pager")]
        public void TheScriptRunsToItsLastStep(string champion)
        {
            var s = new GameSession(3, champion);
            Assert.IsTrue(s.StartGuided());
            bool done = Walk(s);
            var left = s.Guide.Current(s.Run.Combat.Snapshot().Turn);
            Assert.IsTrue(done || s.Run.Combat.Result == "won", champion + " bloqué à l'étape " + (left == null ? "?" : left.Value.Number + " : " + left.Value.Step.Text));
            Assert.AreEqual(MapStage.Combat, s.Run.Stage, "un combat guidé ne règle pas sa fin tout seul");
        }

        // ---- le bouton Try ------------------------------------------------------

        [Test]
        public void TryShowsOnLockedFacesOnly()
        {
            Open();
            _app.SelectForTest("lathe");
            Assert.IsNotNull(Named("try-fight"));
            _app.SelectForTest("rasp");
            Assert.IsNull(Named("try-fight"));
            _app.ShowForTest("champions", "lathe");
            Assert.IsNotNull(Named("try-lathe"));
            _app.ShowForTest("champions", "rasp");
            Assert.IsNull(Named("try-rasp"));
        }

        [Test]
        public void ATrialPaysNothingAndLeavesNoRun()
        {
            Give(p => p.Cassettes = ProfileConstants.ChampionPrice);
            Open();
            string before = _store.ProfileJson;
            _app.SelectForTest("lathe");
            Assert.IsTrue(Click("try-fight"));
            Assert.AreEqual("combat", _app.ScreenName);
            Assert.IsTrue(_app.GuidedTrial);
            Assert.IsNull(Named("menu"), "pas de sortie par l'abandon de run");
            Assert.IsNotNull(Named("guide-skip"));
            Assert.IsEmpty(_store.Load() ?? "");
            Assert.AreEqual(before, _store.ProfileJson);
            Assert.AreEqual(0, _store.Runs);
        }

        [Test]
        public void SkipOpensTheKeepWindowBackOnTheMenu()
        {
            Give(p => p.Cassettes = ProfileConstants.ChampionPrice);
            Open();
            _app.SelectForTest("lathe");
            Click("try-fight");
            Assert.IsTrue(Click("guide-skip"));
            Assert.AreEqual("menu", _app.ScreenName);
            Assert.IsTrue(KeepOpen);
            Assert.IsFalse(_app.GuidedOpen);
            var window = _app.Overlay.GetComponentsInChildren<RectTransform>(false).First(r => r.name == "Window");
            var order = Enumerable.Range(0, window.childCount).Select(i => window.GetChild(i).name).ToList();
            Assert.Less(order.IndexOf("keep-unlock"), order.IndexOf("keep-later"), "Unlock puis Later");
            Assert.AreEqual("Label", order.Last(), "la phrase du palier vient après les boutons");
            Assert.AreEqual($"OR REACH SETLIST TIER {ProfileRules.TierOfChampion("lathe")} TO OPEN LATHE FOR FREE.", window.GetChild(window.childCount - 1).GetComponent<Text>().text.ToUpperInvariant());
            Assert.AreEqual("KEEP LATHE?", window.GetChild(0).GetComponent<Text>().text.ToUpperInvariant());
            Assert.AreEqual($"UNLOCK FOR {ProfileConstants.ChampionPrice} CASSETTES", Named("keep-unlock").GetComponentInChildren<Text>().text.ToUpperInvariant());
            Assert.IsNotNull(Named("keep-unlock").transform.Find("Icon"), "l'icône de cassette");
        }

        [Test]
        public void KeepSaysHowManyCassettesAreMissing()
        {
            Give(p => p.Cassettes = ProfileConstants.ChampionPrice - 7);
            Open();
            _app.SelectForTest("lathe");
            Click("try-fight");
            Click("guide-skip");
            var unlock = _app.Overlay.GetComponentsInChildren<Button>(false).First(b => b.name == "keep-unlock");
            Assert.IsFalse(unlock.interactable);
            Assert.IsTrue(Shows("Need 7 more cassettes"));
        }

        [Test]
        public void LaterKeepsTheChampionLockedAndTrialsAreUnlimited()
        {
            Give(p => p.Cassettes = ProfileConstants.ChampionPrice);
            Open();
            for (int round = 0; round < 3; round++)
            {
                _app.SelectForTest("lathe");
                Assert.IsTrue(Click("try-fight"), "essai " + round);
                Assert.IsTrue(Click("guide-skip"));
                Assert.IsTrue(KeepOpen);
                Assert.IsTrue(Click("keep-later"));
                Assert.IsFalse(KeepOpen);
                Assert.AreEqual("menu", _app.ScreenName);
            }
            CollectionAssert.DoesNotContain(Account().Unlocked, "lathe");
            Assert.AreEqual(ProfileConstants.ChampionPrice, Account().Cassettes);
        }

        [Test]
        public void UnlockNeedsASecondPressThenReturnsToTheSelect()
        {
            Give(p => p.Cassettes = ProfileConstants.ChampionPrice);
            Open();
            _app.SelectForTest("lathe");
            Click("try-fight");
            Click("guide-skip");
            Assert.IsTrue(Click("keep-unlock"));
            Assert.IsTrue(KeepOpen, "la première pression demande confirmation");
            CollectionAssert.DoesNotContain(Account().Unlocked, "lathe");
            Assert.AreEqual($"CONFIRM: SPEND {ProfileConstants.ChampionPrice} CASSETTES", Named("keep-unlock").GetComponentInChildren<Text>().text.ToUpperInvariant());
            Assert.IsTrue(Click("keep-unlock"));
            CollectionAssert.Contains(Account().Unlocked, "lathe");
            Assert.AreEqual(0, Account().Cassettes);
            Assert.AreEqual("menu", _app.ScreenName);
            Assert.IsFalse(KeepOpen);
            Assert.IsNotNull(Named("start"), "Lathe est choisi et jouable");
            Assert.IsTrue(Shows("Lathe is yours."));
        }

        [Test]
        public void ATrialOpenedFromTheDetailSheetComesBackToIt()
        {
            Open();
            _app.ShowForTest("champions", "lathe");
            Assert.IsTrue(Click("try-lathe"));
            Assert.IsTrue(Click("guide-skip"));
            Assert.AreEqual("champions", _app.ScreenName);
            Assert.IsNotNull(Named("try-lathe"), "la fiche de Lathe est revenue");
            Assert.IsTrue(KeepOpen);
            Click("keep-later");
            Assert.IsNotNull(Named("try-lathe"));
        }

        [Test]
        public void AWonTrialShowsItsVictoryThenKeepOpens()
        {
            Give(p => p.Cassettes = ProfileConstants.ChampionPrice);
            Open();
            _app.SelectForTest("lathe");
            Click("try-fight");
            var run = _app.Session.Run;
            for (int attempt = 0; attempt < FightAttempts && run.Combat.Result != "won"; attempt++)
            {
                if (run.Combat.Result == "lost") { _app.RefreshForTest(); Click("guide-again"); run = _app.Session.Run; }
                Simulator.PlayFight(run.Combat, Simulator.NewContext("lathe"), new SimStats());
            }
            Assert.AreEqual("won", run.Combat.Result);
            _app.RefreshForTest();
            Assert.AreEqual("combat", _app.ScreenName, "la victoire reste à l'écran");
            Assert.IsNotNull(Named("guide-again"));
            Assert.AreEqual("Keep Lathe?", Named("guide-start").GetComponentInChildren<Text>().text);
            Assert.IsNull(Named("guide-skip"));
            Assert.IsFalse(KeepOpen);
            _app.ReleaseHoldForTest();
            Assert.IsTrue(KeepOpen);
            Assert.AreEqual("menu", _app.ScreenName);
        }

        [Test]
        public void AnOpenChampionPracticesWithoutAKeepWindow()
        {
            Open();
            Assert.IsTrue(Click("help"));
            Assert.IsTrue(Click("practice"));
            Assert.IsTrue(_app.GuidedOpen);
            Assert.IsFalse(_app.GuidedTrial);
            Assert.IsTrue(Click("guide-skip"));
            Assert.AreEqual("menu", _app.ScreenName);
            Assert.IsFalse(KeepOpen);
            Assert.IsEmpty(_store.Load() ?? "");
        }

        [Test]
        public void StartMyRunAfterAWonPracticeStartsARealRun()
        {
            Open();
            Click("help");
            Click("practice");
            var run = _app.Session.Run;
            Simulator.PlayFight(run.Combat, Simulator.NewContext("rasp"), new SimStats());
            Assert.AreEqual("won", run.Combat.Result);
            _app.RefreshForTest();
            Assert.AreEqual("Start my run", Named("guide-start").GetComponentInChildren<Text>().text);
            Assert.IsTrue(Click("guide-start"));
            Assert.IsFalse(_app.GuidedOpen);
            Assert.AreEqual("map", _app.ScreenName);
            Assert.IsFalse(_app.Session.Run.Practice);
        }

        [Test]
        public void TheBubbleNamesTheStepAndTheRingSitsOnItsTarget()
        {
            Open();
            Click("help");
            Click("practice");
            var texts = Texts().ToList();
            Assert.IsTrue(texts.Any(t => t.StartsWith("STEP 1 OF", System.StringComparison.OrdinalIgnoreCase)), "compteur d'étapes");
            Assert.IsNotNull(Named("guide-next"));
            var beats = _app.Content.GetComponentsInChildren<RectTransform>(false).First(r => r.name == "Beats");
            Assert.IsNotNull(beats.Find("GuideRing"), "Beats est cerné à la première étape");
            Click("guide-next");
            var intent = _app.Content.GetComponentsInChildren<RectTransform>(false).First(r => r.name == "Intent");
            Assert.IsNotNull(intent.Find("GuideRing"));
            Assert.AreEqual(1, _app.Content.GetComponentsInChildren<RectTransform>(false).Count(r => r.name == "GuideRing"), "un seul cerne à la fois");
        }
    }
}
