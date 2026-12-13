using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game.Tests
{
    /// <summary>Run d'histoire côté appli : sauvegarde, compte (victoires, affiches), écran de scène, fin.</summary>
    public class StoryFlowTests
    {
        private GameApp _app;
        private MemoryStore _store;

        [SetUp]
        public void SetUp()
        {
            GameServices.UseFakes();
            VoicePlayer.Muted = true;
            _store = new MemoryStore();
        }

        [TearDown]
        public void TearDown()
        {
            if (_app != null) Object.DestroyImmediate(_app.gameObject);
            GameServices.UseFakes();
        }

        private static long Now => System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private Profile Account() => ProfileRules.Load(_store.ProfileJson, Now);

        private Button Named(string name) => _app.Content.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);

        [Test]
        public void ASaveKeepsTheStoryFlagsAndReplays()
        {
            var s = new GameSession(5, "keena", 100000, null, story: true, storyCard: true);
            var restored = GameSession.Restore(s.Serialize());
            Assert.IsNotNull(restored);
            Assert.IsTrue(restored.Story);
            Assert.IsTrue(restored.StoryCard);
            Assert.IsTrue(s.Run.Story);
        }

        [TestCase("gold")]
        [TestCase("heal")]
        [TestCase("rare")]
        [TestCase("card")]
        public void ASceneAnswerSurvivesASaveAndRestore(string effect)
        {
            var s = new GameSession(5, "rasp", 100000, null, story: true);
            for (int i = 0; i < 400 && s.Run.Stage != MapStage.Scene; i++) GameSessionTests.AutoPlay(s, 1);
            Assert.AreEqual(MapStage.Scene, s.Run.Stage);
            Assert.IsTrue(s.ChooseScene(effect));
            var restored = GameSession.Restore(s.Serialize());
            Assert.IsNotNull(restored);
            Assert.AreEqual(s.Run.Stage, restored.Run.Stage);
            Assert.AreEqual(s.Run.Gold, restored.Run.Gold);
            Assert.AreEqual(s.Run.Deck.Count, restored.Run.Deck.Count);
            Assert.AreEqual(s.Run.Voice, restored.Run.Voice);
        }

        [Test]
        public void MidRunSaveRestoresTheSameStage()
        {
            var s = new GameSession(5, "rasp", 100000, null, story: true);
            for (int i = 0; i < 400 && s.Run.Stage != MapStage.Scene; i++) GameSessionTests.AutoPlay(s, 1);
            Assert.AreEqual(MapStage.Scene, s.Run.Stage);
            Assert.IsTrue(s.ChooseScene("gold"));
            var restored = GameSession.Restore(s.Serialize());
            Assert.IsNotNull(restored);
            Assert.AreEqual(s.Run.Stage, restored.Run.Stage);
            Assert.AreEqual(s.Run.Gold, restored.Run.Gold);
        }

        [Test]
        public void AnOldV2SaveStillLoads()
        {
            var s = new GameSession(5, "rasp", 100000, null);
            var parts = s.Serialize().Split('|').ToList();
            parts.RemoveAt(5);
            parts[0] = "v2";
            var restored = GameSession.Restore(string.Join("|", parts));
            Assert.IsNotNull(restored);
            Assert.IsFalse(restored.Story);
        }

        [Test]
        public void TheAccountKeepsVictoriesAndPosters()
        {
            var p = ProfileRules.NewProfile(Now);
            p = ProfileRules.RecordVictory(p, "rasp");
            p = ProfileRules.WinPoster(p, "rasp");
            var back = ProfileRules.Load(ProfileRules.ToJson(p), Now);
            Assert.IsTrue(ProfileRules.HasWon(back, "rasp"));
            Assert.IsTrue(ProfileRules.OwnsPoster(back, "rasp"));
            Assert.IsFalse(ProfileRules.HasWon(back, "keena"));
            Assert.IsTrue(ReferenceEquals(back, ProfileRules.RecordVictory(back, "rasp")));
        }

        [Test]
        public void TheStoryOpensOnlyAfterANormalWin()
        {
            var p = ProfileRules.NewProfile(Now);
            Assert.IsFalse(ProfileRules.StoryOpen(p, "rasp"));
            Assert.IsTrue(ProfileRules.StoryOpen(ProfileRules.RecordVictory(p, "rasp"), "rasp"));
        }

        [Test]
        public void EveryChampionHasTwoScenesWithTwoAnswersAndAClipPerVoicedBubble()
        {
            foreach (string id in Cards.Champions.Keys)
                for (int n = 1; n <= 2; n++)
                {
                    var scene = StoryScenes.Of(id, n);
                    Assert.IsNotNull(scene, id + n);
                    Assert.AreEqual(2, scene.Choices.Length, id + n);
                    Assert.IsTrue(scene.Choices.All(c => StoryConstants.SceneEffects.Contains(c.Effect)), id + n);
                    foreach (var clip in ClipsOf(id, n)) Assert.IsNotNull(Resources.Load<AudioClip>($"Voix/{clip.Speaker}/{clip.Id}"), clip.Id);
                    Assert.IsNotNull(Art.Scene(id, n), id + n);
                }
        }

        private static IEnumerable<SceneClip> ClipsOf(string id, int n)
        {
            var scene = StoryScenes.Of(id, n);
            var beats = StoryScenes.Beats(scene);
            for (int i = 0; i < beats.Count; i++)
            {
                var clip = StoryScenes.Clip(id, n, i + 1, beats[i]);
                if (clip.HasValue) yield return clip.Value;
            }
            for (int i = 0; i < scene.Choices.Length; i++) yield return StoryScenes.AnswerClip(id, n, beats.Count, i);
        }

        [Test]
        public void TheMuteBubbleAndDirectionsHaveNoClip()
        {
            var scene = StoryScenes.Of("fray", 1);
            var beats = StoryScenes.Beats(scene);
            Assert.IsTrue(beats[4].IsDirection);
            Assert.IsNull(StoryScenes.Clip("fray", 1, 5, beats[4]));
            Assert.IsTrue(new SceneBeat(1, "Rasp", "(it rains)").IsDirection);
            Assert.IsNull(StoryScenes.Clip("rasp", 1, 1, new SceneBeat(1, "Rasp", "(it rains)")));
        }

        [Test]
        public void TheSceneScreenWalksBubblesThenAnswers()
        {
            _app = GameApp.Create(_store, false);
            _app.StartStoryForTest("rasp", 100000);
            var run = _app.Session.Run;
            for (int i = 0; i < 400 && run.Stage != MapStage.Scene; i++) GameSessionTests.AutoPlay(_app.Session, 1);
            _app.RefreshForTest();
            Assert.AreEqual("scene", _app.ScreenName);
            Assert.IsNotNull(_app.Content.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == "Caption"), "la réplique est dans un cadre sous la planche");
            var art = _app.Content.GetComponentsInChildren<RectTransform>(true).First(r => r.name == "Art");
            Assert.AreEqual(1.07f, art.localScale.x, 0.0001f, "la planche est agrandie de 7 % pour rogner sa marge blanche");
            var plate = art.parent;
            Assert.IsNotNull(plate.Find("GutterH"), "ruban d'encre sur la gouttière horizontale");
            Assert.IsNotNull(plate.Find("GutterV"), "ruban d'encre sur la gouttière verticale");
            var horizontal = (RectTransform)plate.Find("GutterH");
            Assert.AreEqual(0.553f - 0.03f, horizontal.anchorMin.y, 0.0001f);
            Assert.AreEqual(0.553f, horizontal.anchorMax.y, 0.0001f);
            var vertical = (RectTransform)plate.Find("GutterV");
            Assert.AreEqual(0.482f, vertical.anchorMin.x, 0.0001f);
            Assert.AreEqual(0.482f + 0.036f, vertical.anchorMax.x, 0.0001f);
            var mark = (RectTransform)plate.Find("Mark");
            Assert.IsNotNull(mark, "la case qui parle est cernée");
            Assert.IsNotNull(mark.Find("Ring"), "d'un trait d'accent, plus du double cadre de papier");
            Assert.IsNull(mark.Find("Top"), "l'ancien cadre papier a disparu");
            Assert.IsNull(_app.Content.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == "Bubble"));
            int beats = StoryScenes.Beats(StoryScenes.Of("rasp", 1)).Count;
            for (int i = 0; i < beats; i++)
            {
                Assert.IsNotNull(Named("scene-next"), "bulle " + i);
                Named("scene-next").onClick.Invoke();
            }
            Assert.IsNotNull(Named("scene-choice-0"));
            Assert.IsNotNull(Named("scene-choice-1"));
            Assert.IsNull(_app.Content.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(r => r.name == "Caption"), "le cadre de réplique se cache aux choix");
            Named("scene-choice-0").onClick.Invoke();
            Assert.AreNotEqual("scene", _app.ScreenName);
        }
    }
}
