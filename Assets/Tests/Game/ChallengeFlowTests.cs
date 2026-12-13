using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game.Tests
{
    /// <summary>Défis côté appli : sauvegarde, mur des trophées, lancement, fin de run (score, dos de cartes), animations de pioche.</summary>
    public class ChallengeFlowTests
    {
        private GameApp _app;
        private MemoryStore _store;

        [SetUp]
        public void SetUp()
        {
            GameServices.UseFakes();
            VoicePlayer.Muted = true;
            Motion.ForceReduced(true);
            _store = new MemoryStore();
        }

        [TearDown]
        public void TearDown()
        {
            if (_app != null) Object.DestroyImmediate(_app.gameObject);
            Motion.ForceReduced(false);
            GameServices.UseFakes();
        }

        private static long Now => System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private Profile Account() => ProfileRules.Load(_store.ProfileJson, Now);

        private Button Named(string name) => _app.Content.GetComponentsInChildren<Button>(true).Concat(_app.Overlay.GetComponentsInChildren<Button>(true)).FirstOrDefault(b => b.name == name);

        private void Give(System.Func<Profile, Profile> change) => _store.ProfileJson = ProfileRules.ToJson(change(Account()));

        [Test]
        public void ASaveKeepsTheChallengeFlag()
        {
            var s = new GameSession(5, "keena", 100000, null, challenge: true);
            var restored = GameSession.Restore(s.Serialize());
            Assert.IsNotNull(restored);
            Assert.IsTrue(restored.Challenge);
            Assert.IsTrue(restored.Run.Challenge);
            Assert.IsFalse(GameSession.Restore(new GameSession(5, "keena", 100000).Serialize()).Challenge);
        }

        [Test]
        public void TheWallIsACarouselWithElevenDotsAndEachDotShowsItsChampion()
        {
            _app = GameApp.Create(_store, false);
            _app.ShowForTest("trophies");
            Assert.AreEqual("trophies", _app.ScreenName);
            Assert.AreEqual(11, _app.Content.GetComponentsInChildren<Button>(true).Count(b => b.name.StartsWith("dot:")));
            Assert.IsNotNull(Named("challenge"));
            Assert.IsNotNull(Named("story"));
            Named("dot:keena").onClick.Invoke();
            Assert.IsTrue(_app.Content.GetComponentsInChildren<Text>(false).Any(t => t.text.ToUpperInvariant() == "KEENA"), "the plate names Keena");
            Named("next").onClick.Invoke();
            Assert.IsNotNull(Named("dot:lathe"));
            Named("previous").onClick.Invoke();
            Named("previous").onClick.Invoke();
            Assert.IsNotNull(Named("hub"));
        }

        [Test]
        public void ThePlayChallengeButtonWaitsForTheAlternatePoster()
        {
            _app = GameApp.Create(_store, false);
            _app.ShowForTest("trophies", "rasp");
            Assert.IsFalse(Named("challenge").interactable);
            Give(p => ProfileRules.WinPoster(p, "rasp"));
            _app.ShowForTest("trophies", "rasp");
            Assert.IsTrue(Named("challenge").interactable);
            Named("challenge").onClick.Invoke();
            Assert.IsTrue(_app.Session.Challenge);
            Assert.IsTrue(_app.Session.Run.Challenge);
        }

        [Test]
        public void TheStoryButtonLivesOnTheWallNotOnTheChampionSheet()
        {
            _app = GameApp.Create(_store, false);
            _app.ShowForTest("champions", "rasp");
            Assert.IsNull(Named("story"));
            _app.ShowForTest("trophies", "rasp");
            Assert.IsNotNull(Named("story"));
        }

        [Test]
        public void AChallengeDefeatRecordsTheScoreAndAWinWinsTheBack()
        {
            _app = GameApp.Create(_store, false);
            _app.StartChallengeForTest("rasp", 1);
            for (int i = 0; i < 400 && _app.Session.Run.Stage != MapStage.End; i++) GameSessionTests.AutoPlay(_app.Session, 1);
            Assert.AreEqual(MapStage.End, _app.Session.Run.Stage);
            _app.SettleForTest();
            Assert.IsTrue(Account().ChallengeBest.ContainsKey("rasp"));
            Assert.AreEqual(ProfileRules.OwnsBack(Account(), "rasp"), _app.Session.Run.Result == "victory");
        }

        [Test]
        public void AWonBackCanBeWornByAnotherChampion()
        {
            _app = GameApp.Create(_store, false);
            Give(p => ProfileRules.WinBack(p, "rasp"));
            _app.ShowForTest("trophies", "keena");
            Assert.IsNotNull(Named("option:back:rasp"));
            Named("option:back:rasp").onClick.Invoke();
            Named("preview-equip").onClick.Invoke();
            Assert.AreEqual("rasp", ProfileRules.EquippedOf(Account(), "keena").Back);
        }

        [Test]
        public void ARebuiltScreenLeavesNoHalfPlayedAnimation()
        {
            Motion.ForceReduced(false);
            _app = GameApp.Create(_store, false);
            _app.StartChallengeForTest("keena", 100000);
            _app.Session.ChooseDoor(0);
            _app.RefreshForTest();
            _app.RefreshForTest();
            Assert.AreEqual(0, _app.Content.GetComponentsInChildren<DealFlip>(true).Length);
            Assert.AreEqual(0, _app.Content.GetComponentsInChildren<ShuffleFx>(true).Length);
            Assert.IsTrue(_app.Content.GetComponentsInChildren<CanvasGroup>(true).All(g => g.alpha > 0f || g.GetComponent<ShuffleFx>() != null));
        }

        [Test]
        public void TheCardBackImagesExistForEveryChampion()
        {
            foreach (string id in Cards.Champions.Keys) Assert.IsNotNull(Art.Back(id), id);
            Assert.IsNull(Art.Back(Equipment.Default));
            Assert.IsNotNull(Art.Planque("trophees"));
        }

        [Test]
        public void ADealFlipRunsFromTheDrawPileAndLeavesTheCardUntouched()
        {
            Motion.ForceReduced(false);
            var go = new GameObject("slot", typeof(RectTransform));
            var parent = new GameObject("p", typeof(RectTransform));
            go.transform.SetParent(parent.transform, false);
            var rt = (RectTransform)go.transform;
            rt.anchoredPosition = new Vector2(100f, -50f);
            var deal = go.AddComponent<DealFlip>();
            deal.FromOffset = new Vector2(-200f, -300f);
            deal.Scrub(0.01f);
            Assert.AreNotEqual(new Vector2(100f, -50f), rt.anchoredPosition);
            deal.Scrub(DealFlip.Seconds * 0.64f);
            Assert.Less(rt.localScale.x, 0.9f, "de chant : le retournement rétrécit la carte");
            deal.Scrub(DealFlip.Seconds);
            Assert.AreEqual(new Vector2(100f, -50f), rt.anchoredPosition);
            Assert.AreEqual(Vector3.one, rt.localScale);
            Object.DestroyImmediate(parent);
        }

        [Test]
        public void TheShuffleSpawnsSevenBacksOrOneWhenMotionIsReduced()
        {
            var layer = new GameObject("layer", typeof(RectTransform));
            Motion.ForceReduced(false);
            var full = ShuffleFx.Spawn(layer.transform, Vector2.zero, new Vector2(100f, 0f), null);
            Assert.AreEqual(ShuffleFx.Cards, full.transform.childCount);
            Motion.ForceReduced(true);
            var reduced = ShuffleFx.Spawn(layer.transform, Vector2.zero, new Vector2(100f, 0f), null);
            Assert.AreEqual(1, reduced.transform.childCount);
            Object.DestroyImmediate(layer);
        }
    }
}
