using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game.Tests
{
    /// <summary>Fin de run en deux temps : clip avec Skip, puis résultat sur la dernière image. Pas de VideoPlayer en EditMode.</summary>
    public class EndClipTests
    {
        private GameApp _app;

        [SetUp]
        public void SetUp()
        {
            GameServices.UseFakes();
            VoicePlayer.Muted = true;
            Motion.ForceReduced(false);
        }

        [TearDown]
        public void TearDown()
        {
            if (_app != null) Object.DestroyImmediate(_app.gameObject);
            Motion.ForceReduced(false);
            GameServices.UseFakes();
        }

        private Button Named(string name) => _app.Content.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);

        private void ReachEnd(bool clips)
        {
            _app = GameApp.Create(new MemoryStore(), false);
            _app.EndClipsForTest(clips);
            _app.StartForTest("rasp", 1);
            for (int i = 0; i < 400 && _app.Session.Run.Stage != MapStage.End; i++) GameSessionTests.AutoPlay(_app.Session, 1);
            Assert.AreEqual(MapStage.End, _app.Session.Run.Stage);
            _app.SettleForTest();
            _app.RefreshForTest();
        }

        [Test]
        public void EveryChampionHasAClipAndAStillForBothResults()
        {
            foreach (string id in Cards.Champions.Keys)
                foreach (bool won in new[] { true, false })
                {
                    string name = EndMedia.Name(id, won);
                    Assert.IsTrue(System.IO.File.Exists(EndMedia.Url(id, won)), name + ".mp4");
                    Assert.IsNotNull(EndMedia.Still(id, won), name + "_fin");
                }
        }

        [Test]
        public void TheClipComesFirstAndSkipShowsTheResultWithItsStill()
        {
            ReachEnd(true);
            Assert.IsTrue(_app.ClipPhase);
            Assert.IsNotNull(Named("end-skip"));
            Assert.IsNull(Named("again"));
            Named("end-skip").onClick.Invoke();
            Assert.IsFalse(_app.ClipPhase);
            Assert.IsNotNull(Named("again"));
            Assert.IsNull(Named("end-skip"));
            Assert.IsTrue(_app.Content.GetComponentsInChildren<Image>(true).Any(i => i.name == "Final frame" && i.sprite != null));
        }

        [Test]
        public void ARebuiltScreenStaysOnTheClip()
        {
            ReachEnd(true);
            _app.RefreshForTest();
            Assert.IsTrue(_app.ClipPhase);
            Assert.IsNotNull(Named("end-skip"));
        }

        [Test]
        public void ReducedAnimationSkipsTheClip()
        {
            Motion.ForceReduced(true);
            ReachEnd(true);
            Assert.IsFalse(_app.ClipPhase);
            Assert.IsNotNull(Named("again"));
        }

        [Test]
        public void WithoutClipsTheResultShowsDirectly()
        {
            ReachEnd(false);
            Assert.IsNull(Named("end-skip"));
            Assert.IsNotNull(Named("again"));
        }

        [Test]
        public void ANewRunStartsOnItsClipAgain()
        {
            ReachEnd(true);
            Named("end-skip").onClick.Invoke();
            _app.StartForTest("rasp", 1);
            for (int i = 0; i < 400 && _app.Session.Run.Stage != MapStage.End; i++) GameSessionTests.AutoPlay(_app.Session, 1);
            _app.SettleForTest();
            _app.RefreshForTest();
            Assert.IsTrue(_app.ClipPhase);
        }
    }
}
