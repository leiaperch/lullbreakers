using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Lullbreakers.Engine;
using Lullbreakers.Engine.Simulation;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Run d'histoire sur la carte : plan en ligne, scènes, effets des réponses, carte d'histoire (proto : STORY_PLAN, storyRun).</summary>
    public class StoryRunTests
    {
        private const int SafeVoice = 100000;
        private const int Guard = 200;

        private static MapRun Fresh(uint seed = 7, string champion = "rasp", bool card = false) =>
            new MapRun(seed, champion, MapConfig.Playable(), startVoice: SafeVoice, story: true, storyCard: card);

        private static void Fight(MapRun run) => Simulator.PlayFight(run.Combat, Simulator.NewContext(run.Champion), new SimStats());

        /// <summary>Joue la run jusqu'à la fin ; `answer` choisit l'effet de chaque scène. Rend l'ordre des étapes rencontrées.</summary>
        private static List<string> Play(MapRun run, System.Func<int, string> answer)
        {
            var seen = new List<string>();
            for (int i = 0; i < Guard && run.Stage != MapStage.End; i++)
            {
                if (seen.Count == 0 || seen.Last() != run.Stage) seen.Add(run.Stage);
                switch (run.Stage)
                {
                    case MapStage.Combat: Fight(run); run.FinishCombat(); break;
                    case MapStage.Reward: run.ClaimReward(run.RewardChoices.FirstOrDefault()); break;
                    case MapStage.Scene: Assert.IsTrue(run.ChooseScene(answer(run.Scene))); break;
                    default: run.LeaveStep(); break;
                }
            }
            return seen;
        }

        [Test]
        public void TheRunStartsOnTheFirstFightWithoutDoors()
        {
            var run = Fresh();
            Assert.IsTrue(run.Story);
            Assert.AreEqual(MapStage.Combat, run.Stage);
            Assert.AreEqual(0, run.Scene);
        }

        [Test]
        public void ThePlanIsFourFightsTwoScenesAndAShop()
        {
            var run = Fresh();
            var seen = Play(run, _ => "gold");
            Assert.AreEqual("victory", run.Result);
            Assert.AreEqual(4, run.CombatsWon);
            CollectionAssert.AreEqual(
                new[] { MapStage.Combat, MapStage.Reward, MapStage.Scene, MapStage.Combat, MapStage.Reward, MapStage.Fence, MapStage.Combat, MapStage.Reward, MapStage.Scene, MapStage.Combat },
                seen);
        }

        [Test]
        public void TheLastFightIsTheStoryBoss()
        {
            var run = Fresh();
            Play(run, _ => "gold");
            Assert.AreEqual(StepType.Boss, run.Path.Last().Type);
        }

        [Test]
        public void GoldAnswerGivesThirtyGold()
        {
            var run = Fresh();
            ToScene(run);
            int before = run.Gold;
            Assert.IsTrue(run.ChooseScene("gold"));
            Assert.AreEqual(before + StoryConstants.Gold, run.Gold);
            Assert.AreEqual(MapStage.Combat, run.Stage);
        }

        [Test]
        public void HealAnswerGivesTwentyPercentOfMaxVoice()
        {
            var run = new MapRun(7, "rasp", MapConfig.Playable(), startVoice: 40, story: true);
            ToScene(run);
            int before = run.Voice;
            run.ChooseScene("heal");
            Assert.AreEqual(System.Math.Min(run.MaxVoice, before + (int)System.Math.Ceiling(run.MaxVoice * 0.2)), run.Voice);
        }

        [Test]
        public void RareAnswerAddsOneRareCard()
        {
            var run = Fresh();
            ToScene(run);
            int size = run.Deck.Count;
            run.ChooseScene("rare");
            Assert.AreEqual(size + 1, run.Deck.Count);
            Assert.AreEqual(Rarity.Rare, Cards.ById[run.Deck.Last().Id].Rarity);
        }

        [Test]
        public void CardAnswerOpensABonusRewardThenTheNextFight()
        {
            var run = Fresh();
            ToScene(run);
            Assert.IsTrue(run.ChooseScene("card"));
            Assert.AreEqual(MapStage.Reward, run.Stage);
            Assert.IsTrue(run.RewardChoices.Count > 0);
            run.ClaimReward(run.RewardChoices[0]);
            Assert.AreEqual(MapStage.Combat, run.Stage);
        }

        [Test]
        public void AnUnknownEffectIsRefusedAndNothingMoves()
        {
            var run = Fresh();
            ToScene(run);
            Assert.IsFalse(run.ChooseScene("nope"));
            Assert.AreEqual(MapStage.Scene, run.Stage);
        }

        [Test]
        public void ASceneAnswerOutsideASceneIsRefused()
        {
            Assert.IsFalse(Fresh().ChooseScene("gold"));
        }

        [Test]
        public void TheStoryCardIsOfferedOnlyWhenItsPosterIsWon()
        {
            const string id = "pirateSignal";
            var closed = new HashSet<string>();
            var open = new HashSet<string>();
            for (uint seed = 1; seed <= 40; seed++)
            {
                foreach (var c in Choices(Fresh(seed, "rasp", false))) closed.Add(c);
                foreach (var c in Choices(Fresh(seed, "rasp", true))) open.Add(c);
            }
            Assert.IsFalse(closed.Contains(id));
            Assert.IsTrue(open.Contains(id));
        }

        private static IEnumerable<string> Choices(MapRun run)
        {
            var found = new List<string>();
            for (int i = 0; i < Guard && run.Stage != MapStage.End; i++)
            {
                if (run.Stage == MapStage.Reward) found.AddRange(run.RewardChoices);
                switch (run.Stage)
                {
                    case MapStage.Combat: Fight(run); run.FinishCombat(); break;
                    case MapStage.Reward: run.ClaimReward(run.RewardChoices.FirstOrDefault()); break;
                    case MapStage.Scene: run.ChooseScene("gold"); break;
                    default: run.LeaveStep(); break;
                }
            }
            return found;
        }

        [Test]
        public void StoryRewardsOnlyOnAWonStoryRun()
        {
            var run = Fresh();
            Assert.IsNull(run.StoryRewards());
            Play(run, _ => "gold");
            Assert.AreEqual(("rasp", "pirateSignal"), run.StoryRewards().Value);
            var normal = new MapRun(7, "rasp", MapConfig.Playable(), startVoice: SafeVoice);
            Assert.IsNull(normal.StoryRewards());
        }

        [Test]
        public void SameSeedSameStory()
        {
            var a = Fresh(11, "keena");
            var b = Fresh(11, "keena");
            Assert.AreEqual(Play(a, _ => "rare").Count, Play(b, _ => "rare").Count);
            Assert.AreEqual(a.Deck.Select(c => c.Id), b.Deck.Select(c => c.Id));
        }

        private static void ToScene(MapRun run)
        {
            Fight(run);
            run.FinishCombat();
            run.ClaimReward(run.RewardChoices.FirstOrDefault());
            Assert.AreEqual(MapStage.Scene, run.Stage);
        }
    }
}
