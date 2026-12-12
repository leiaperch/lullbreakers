using NUnit.Framework;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Mise en scène de The Lull selon sa Voice (docs/ennemis.md : annonces, silence, bascule).</summary>
    public class LullStagingTests
    {
        [Test]
        public void TheStagesFollowThePhasesOfTheEnemy()
        {
            Assert.AreEqual(LullStage.Announcements, LullStaging.StageOf(300));
            Assert.AreEqual(LullStage.Announcements, LullStaging.StageOf(201));
            Assert.AreEqual(LullStage.Silence, LullStaging.StageOf(200));
            Assert.AreEqual(LullStage.Silence, LullStaging.StageOf(91));
            Assert.AreEqual(LullStage.Switch, LullStaging.StageOf(90));
            Assert.AreEqual(LullStage.Switch, LullStaging.StageOf(0));
        }

        [Test]
        public void TheStagesMatchThePhaseNamesOfTheEnemyDefinition()
        {
            foreach (int voice in new[] { 300, 201, 200, 91, 90, 1 })
            {
                string name = System.Linq.Enumerable.First(Enemies.ById["theLull"].Phases, p => voice >= p.FromVoice).Name;
                var expected = LullStaging.StageOf(voice) == LullStage.Announcements ? "Announcements" : LullStaging.StageOf(voice) == LullStage.Silence ? "Silence" : "Switchover";
                Assert.AreEqual(expected, name, voice.ToString());
            }
        }

        [Test]
        public void TheSilenceGrowsFromZeroToOneAndStaysAtOne()
        {
            Assert.AreEqual(0f, LullStaging.Silence(300));
            Assert.AreEqual(0f, LullStaging.Silence(201));
            Assert.AreEqual(1f / 110f, LullStaging.Silence(199), 0.0001f);
            Assert.AreEqual(0.5f, LullStaging.Silence(145), 0.0001f);
            Assert.AreEqual(1f, LullStaging.Silence(90));
            Assert.AreEqual(1f, LullStaging.Silence(10));
        }

        [Test]
        public void ThePlayerSoundFadesDuringTheSilenceAndComesBackAtTheSwitch()
        {
            Assert.AreEqual(1f, LullStaging.PlayerSound(250));
            Assert.AreEqual(0.5f, LullStaging.PlayerSound(145), 0.0001f);
            Assert.Less(LullStaging.PlayerSound(91), 0.02f);
            Assert.AreEqual(1f, LullStaging.PlayerSound(90));
        }

        [Test]
        public void TheSpeakersLightOneByOneBelowTheSwitch()
        {
            Assert.AreEqual(0, LullStaging.LitSpeakers(91, 13));
            Assert.AreEqual(1, LullStaging.LitSpeakers(90, 13), "la bascule allume déjà le premier");
            Assert.AreEqual(1, LullStaging.LitSpeakers(89, 13));
            Assert.AreEqual(7, LullStaging.LitSpeakers(45, 13));
            Assert.AreEqual(13, LullStaging.LitSpeakers(0, 13));
            Assert.AreEqual(13, LullStaging.LitSpeakers(-5, 13));
        }

        [Test]
        public void ThePlayerHearsAtLeastOneSirenVoicePerPhaseChange()
        {
            Assert.AreNotEqual(LullStaging.OpeningVoice, LullStaging.SilenceVoice);
            Assert.GreaterOrEqual(LullStaging.Slogans.Count, 3);
        }
    }
}
