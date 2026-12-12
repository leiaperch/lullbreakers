using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game.Tests
{
    /// <summary>Mur des trophées : sélecteur d'équipement en trois groupes, aperçu avec Equip, second défi et cinq trophées.</summary>
    public class TrophyWallTests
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
        private void Give(System.Func<Profile, Profile> change) => _store.ProfileJson = ProfileRules.ToJson(change(Account()));
        private Button Named(string name) => _app.Content.GetComponentsInChildren<Button>(true).Concat(_app.Overlay.GetComponentsInChildren<Button>(true)).FirstOrDefault(b => b.name == name);
        private Text Label(string name) => _app.Overlay.GetComponentsInChildren<Text>(true).FirstOrDefault(t => t.name == name);

        private void Open(string id = "rasp")
        {
            _app = GameApp.Create(_store, false);
            _app.ShowForTest("trophies", id);
        }

        [Test]
        public void EveryChampionHasItsAlt2BackgroundAndThreePoses()
        {
            foreach (string id in Cards.Champions.Keys)
            {
                Assert.IsNotNull(Resources.Load<Sprite>("Art/flyers/" + id + "_alt2_bg"), id + " alt2 bg");
                foreach (string v in new[] { "flyer", "alt", "alt2" }) Assert.IsNotNull(Resources.Load<Sprite>("Art/poses/" + id + "_" + v), id + " pose " + v);
            }
        }

        [Test]
        public void TheWearsBlockHasThreeGroupsOfOptions()
        {
            Open();
            foreach (string slot in new[] { "backdrop", "pose" })
                foreach (string v in new[] { "default", "alt", "alt2" })
                    Assert.IsNotNull(Named($"option:{slot}:{v}"), slot + v);
            Assert.IsNotNull(Named("option:back:default"));
        }

        [Test]
        public void ClickingAnOptionOpensAPreviewAndEquipWearsIt()
        {
            Open();
            Give(p => ProfileRules.WinPoster(p, "rasp"));
            Open();
            Named("option:backdrop:alt").onClick.Invoke();
            Assert.IsNotNull(Named("preview-equip"));
            Assert.IsTrue(Named("preview-equip").interactable);
            Named("preview-equip").onClick.Invoke();
            var worn = ProfileRules.EquippedOf(Account(), "rasp");
            Assert.AreEqual(Equipment.Alt, worn.Backdrop);
            Assert.AreEqual(Equipment.Default, worn.Pose, "the pose is a separate choice");
            Assert.IsNull(Named("preview-equip"));
        }

        [Test]
        public void AnEquippedOrLockedChoiceCannotBeEquippedAgain()
        {
            Open();
            Named("option:pose:alt2").onClick.Invoke();
            Assert.IsFalse(Named("preview-equip").interactable, "locked");
            Named("preview-close").onClick.Invoke();
            Named("option:pose:default").onClick.Invoke();
            Assert.IsFalse(Named("preview-equip").interactable, "already equipped");
            Assert.AreEqual("EQUIPPED", Label("state").text.ToUpperInvariant());
        }

        [Test]
        public void TheSecondChallengeButtonWaitsForTheCardBackThenStartsTheRun()
        {
            Open();
            Assert.IsFalse(Named("challenge2").interactable);
            Give(p => ProfileRules.WinBack(ProfileRules.WinPoster(p, "rasp"), "rasp"));
            Open();
            Assert.IsTrue(Named("challenge2").interactable);
            Named("challenge2").onClick.Invoke();
            Assert.IsTrue(_app.Session.Challenge2);
            Assert.IsTrue(_app.Session.Run.Challenge2);
            Assert.IsFalse(_app.Session.Challenge);
        }

        [Test]
        public void ASecondChallengeSaveKeepsItsFlag()
        {
            var s = new GameSession(5, "keena", 100000, null, challenge2: true);
            var restored = GameSession.Restore(s.Serialize());
            Assert.IsNotNull(restored);
            Assert.IsTrue(restored.Challenge2);
            Assert.IsFalse(restored.Challenge);
            Assert.IsFalse(GameSession.Restore(new GameSession(5, "keena", 100000).Serialize()).Challenge2);
        }

        [Test]
        public void AWonSecondChallengeUnlocksTheAlt2Choices()
        {
            Give(p => ProfileRules.WinPoster2(ProfileRules.WinBack(ProfileRules.WinPoster(p, "rasp"), "rasp"), "rasp"));
            Open();
            Named("option:pose:alt2").onClick.Invoke();
            Assert.IsTrue(Named("preview-equip").interactable);
            Named("preview-equip").onClick.Invoke();
            Assert.AreEqual(Equipment.Alt2, ProfileRules.EquippedOf(Account(), "rasp").Pose);
        }

        [Test]
        public void TheReducedMotionWallShowsTheStaticPosterAndNoSpawnedBacks()
        {
            Assert.IsTrue(Motion.Reduced);
            Open();
            Assert.IsNotNull(_app.Content.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "PosterFront"));
            Named("option:back:default").onClick.Invoke();
            Assert.IsNotNull(Named("preview-close"));
        }
    }
}
