using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game.Tests
{
    /// <summary>Affiche principale du mur : décor sans personnage, sprite de combat, retournement sur le dos de cartes.</summary>
    public class TrophyPosterTests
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

        private Transform Find(string name) => _app.Content.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private void Open(string id)
        {
            _app = GameApp.Create(_store, false);
            _app.ShowForTest("trophies", id);
        }

        [Test]
        public void EveryChampionHasItsTwoBackdrops()
        {
            foreach (string id in Cards.Champions.Keys)
            {
                Assert.IsNotNull(Resources.Load<Sprite>("Art/flyers/" + id + "_bg"), id);
                Assert.IsNotNull(Resources.Load<Sprite>("Art/flyers/" + id + "_alt_bg"), id + " alt");
            }
        }

        [Test]
        public void ThePosterShowsTheBackdropAndTheStageSpriteAndHidesTheBack()
        {
            Open("rasp");
            Assert.IsTrue(Find("PosterFront").gameObject.activeSelf);
            Assert.IsFalse(Find("PosterBack").gameObject.activeSelf);
            Assert.IsNotNull(Find("PosterStage"));
            Assert.IsFalse(Find("BackName").gameObject.activeSelf);
        }

        [Test]
        public void APressTurnsThePosterToTheDefaultStripesAndBack()
        {
            Open("rasp");
            var button = Find("Poster").GetComponent<Button>();
            button.onClick.Invoke();
            Assert.IsFalse(Find("PosterFront").gameObject.activeSelf);
            Assert.IsTrue(Find("PosterBack").gameObject.activeSelf);
            var caption = Find("BackName");
            Assert.IsTrue(caption.gameObject.activeSelf);
            Assert.AreEqual("Card back: Default", caption.GetComponent<Text>().text);
            button.onClick.Invoke();
            Assert.IsTrue(Find("PosterFront").gameObject.activeSelf);
            Assert.IsFalse(Find("BackName").gameObject.activeSelf);
        }

        [Test]
        public void TheWornBackIsNamedOnTheBackFace()
        {
            _store.ProfileJson = ProfileRules.ToJson(ProfileRules.Equip(ProfileRules.WinBack(ProfileRules.NewProfile(Now), "keena"), "rasp", "back", "keena"));
            Open("rasp");
            Find("Poster").GetComponent<Button>().onClick.Invoke();
            StringAssert.Contains("Keena", Find("BackName").GetComponent<Text>().text);
        }

        [Test]
        public void TheAlternatePosterUsesTheAlternateBackdrop()
        {
            var p = ProfileRules.Equip(ProfileRules.WinPoster(ProfileRules.NewProfile(Now), "rasp"), "rasp", "backdrop", Equipment.Alt);
            Assert.AreEqual("rasp_alt_bg", Art.Backdrop(p, "rasp").name);
            Assert.AreEqual("rasp_bg", Art.Backdrop(ProfileRules.NewProfile(Now), "rasp").name);
        }
    }
}
