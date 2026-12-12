using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Lullbreakers.Engine;
using Lullbreakers.Engine.Simulation;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Les dix défis : chaque règle se voit avec le défi et disparaît sans lui (proto : challenge, docs/mur-et-defis-spec.md).</summary>
    public class ChallengeTests
    {
        private const int SafeVoice = 100000;

        private static Combat Fight(string champion, bool challenge, uint seed = 3)
        {
            var deck = Cards.ChampionOf(champion).StarterDeck.Select(id => new DeckCard(id)).ToList();
            return new Combat(new CombatOptions
            {
                Rng = new Rng(seed), Deck = deck, Enemies = new[] { TestHelpers.Recruit }, ShuffleDeck = false,
                Champion = champion, Challenge = challenge, Voice = SafeVoice, MaxVoice = SafeVoice,
            });
        }

        private static object View(Combat combat, string key) => combat.Snapshot().Champion[key];

        [Test]
        public void RaspFeedbackMaxIs20OnlyInTheChallenge()
        {
            Assert.AreEqual(Constants.FeedbackMax, Convert.ToInt32(Fight("rasp", false).Snapshot().Player.Extras["feedbackMax"]));
            Assert.AreEqual(ChallengeRules.FeedbackMax, Convert.ToInt32(Fight("rasp", true).Snapshot().Player.Extras["feedbackMax"]));
        }

        [Test]
        public void RallyCrowdMaxIs20OnlyInTheChallenge()
        {
            Assert.AreEqual(Constants.CrowdMax, Convert.ToInt32(View(Fight("rally", false), "max")));
            Assert.AreEqual(ChallengeRules.CrowdMax, Convert.ToInt32(View(Fight("rally", true), "max")));
        }

        [Test]
        public void MendChainMaxAndBreakdownFactorAreChallengeOnly()
        {
            var normal = Fight("mend", false);
            var hard = Fight("mend", true);
            Assert.AreEqual(Constants.ChainMax, Convert.ToInt32(View(normal, "max")));
            Assert.IsFalse(normal.Snapshot().Champion.ContainsKey("breakdownFactor"));
            Assert.AreEqual(ChallengeRules.ChainMax, Convert.ToInt32(View(hard, "max")));
            Assert.AreEqual(ChallengeRules.BreakdownFactor, Convert.ToInt32(View(hard, "breakdownFactor")));
        }

        [Test]
        public void BodgeSmashFloorIs6OnlyInTheChallenge()
        {
            Assert.AreEqual(Constants.SmashFloor, Convert.ToInt32(View(Fight("bodge", false), "floor")));
            Assert.AreEqual(ChallengeRules.BodgeSmashFloor, Convert.ToInt32(View(Fight("bodge", true), "floor")));
        }

        [Test]
        public void KeenaDrawsOneLessCardOnlyInTheChallenge()
        {
            int Hand(bool challenge)
            {
                var c = Fight("keena", challenge);
                return c.Snapshot().Hand.Count;
            }
            Assert.AreEqual(Hand(false) - ChallengeRules.KeenaDrawPenalty, Hand(true));
        }

        [Test]
        public void PagerStartsTheChallengeFightWithTwoEffectsPlugged()
        {
            int Rack(bool challenge) => ((IList<Dictionary<string, object>>)View(Fight("pager", challenge), "rack")).Count;
            Assert.AreEqual(0, Rack(false));
            Assert.AreEqual(ChallengeRules.PagerPlugs, Rack(true));
        }

        [Test]
        public void PagerPlugsComeFromTheChallengeGeneratorAndLeaveTheCombatOnesAlone()
        {
            string Rack(Combat c) => string.Join(",", ((IList<Dictionary<string, object>>)View(c, "rack")).Select(e => e["effect"] + "@" + e["level"]));
            Assert.AreEqual(Rack(Fight("pager", true, 5)), Rack(Fight("pager", true, 5)));
            var deckA = Fight("pager", true, 5).Snapshot().Hand.Select(c => c.Id);
            var deckB = Fight("pager", false, 5).Snapshot().Hand.Select(c => c.Id);
            CollectionAssert.AreEqual(deckB, deckA);
        }

        [Test]
        public void RaspLosesUnpluggedAndFrayKeepsOnlyScreamAttacks()
        {
            var rasp = ChallengeRules.Pool("rasp", Cards.ChampionOf("rasp").RewardPool);
            Assert.IsFalse(rasp.Contains("unplugged"));
            Assert.IsTrue(Cards.ChampionOf("rasp").RewardPool.Contains("unplugged"));
            var fray = ChallengeRules.Pool("fray", Cards.ChampionOf("fray").RewardPool);
            Assert.IsTrue(fray.Where(id => Cards.ById[id].Type == CardType.Attack).All(id => Cards.ById[id].Scream));
            Assert.IsTrue(fray.Any(id => Cards.ById[id].Scream));
        }

        [Test]
        public void EveryChampionHasANameATextAndAHook()
        {
            foreach (string id in Cards.Champions.Keys.Where(k => ChallengeRules.Names.ContainsKey(k)))
            {
                Assert.IsNotEmpty(ChallengeRules.Names[id], id);
                Assert.IsNotEmpty(ChallengeRules.Texts[id], id);
                Assert.IsNotEmpty(ChallengeRules.Hooks[id], id);
            }
            Assert.AreEqual(10, ChallengeRules.Names.Count);
        }

        [Test]
        public void AChallengeRunWithoutTheFlagIsTheNormalRun()
        {
            var a = new MapRun(11, "bodge", MapConfig.Playable(), startVoice: SafeVoice);
            var b = new MapRun(11, "bodge", MapConfig.Playable(), startVoice: SafeVoice, challenge: false);
            Assert.AreEqual(a.Doors.Count, b.Doors.Count);
            Assert.IsFalse(a.Challenge);
            Assert.AreEqual(1, a.RewardRounds);
        }

        [Test]
        public void ABodgeChallengeRewardHoldsTwoRoundsInARow()
        {
            var run = new MapRun(11, "bodge", MapConfig.Playable(), startVoice: SafeVoice, challenge: true);
            Assert.AreEqual(ChallengeRules.BodgeRewardRounds, run.RewardRounds);
            for (int i = 0; i < 200 && !(run.Stage == MapStage.Reward && run.PendingReward.Reward == RewardKind.Card); i++)
            {
                if (run.Stage == MapStage.Combat) { Simulator.PlayFight(run.Combat, Simulator.NewContext(run.Champion), new SimStats()); run.FinishCombat(); }
                else if (run.Stage == MapStage.Reward) run.ClaimReward();
                else if (run.Stage == MapStage.Crossroad) run.ChooseDoor(0);
                else run.LeaveStep();
            }
            Assert.AreEqual(MapStage.Reward, run.Stage);
            int before = run.Deck.Count;
            Assert.IsTrue(run.ClaimReward(run.RewardChoices[0]));
            Assert.AreEqual(MapStage.Reward, run.Stage);
            Assert.AreEqual(2, run.RewardRound);
            Assert.IsTrue(run.ClaimReward(run.RewardChoices[0]));
            Assert.AreNotEqual(MapStage.Reward == run.Stage && run.RewardRound == 2, true);
            Assert.AreEqual(before + 2, run.Deck.Count);
        }

        // ---- profil -----------------------------------------------------------

        private static Profile Fresh() => ProfileRules.NewProfile(0);

        [Test]
        public void ACleanedChallengeNeedsTheChampionAndItsAlternatePoster()
        {
            var p = Fresh();
            Assert.IsFalse(ProfileRules.IsChallengeOpen(p, "rasp"));
            p = ProfileRules.WinPoster(p, "rasp");
            Assert.IsTrue(ProfileRules.IsChallengeOpen(p, "rasp"));
            p = ProfileRules.WinPoster(p, "bodge");
            Assert.IsFalse(ProfileRules.IsChallengeOpen(p, "bodge"));
            Assert.IsTrue(ProfileRules.IsChallengeOpen(p, "bodge", true));
        }

        [Test]
        public void TheBestScoreIsKept()
        {
            var p = ProfileRules.RecordChallengeScore(Fresh(), "rasp", ChallengeScore.Defeat(2, 4));
            Assert.AreSame(p, ProfileRules.RecordChallengeScore(p, "rasp", ChallengeScore.Defeat(2, 3)));
            p = ProfileRules.RecordChallengeScore(p, "rasp", ChallengeScore.Defeat(2, 6));
            Assert.AreEqual("The Works 6/8", p.ChallengeBest["rasp"].Label());
            p = ProfileRules.RecordChallengeScore(p, "rasp", ChallengeScore.Win(10));
            p = ProfileRules.RecordChallengeScore(p, "rasp", ChallengeScore.Defeat(3, 9));
            Assert.AreEqual("Cleared, 10 Voice left", p.ChallengeBest["rasp"].Label());
            p = ProfileRules.RecordChallengeScore(p, "rasp", ChallengeScore.Win(34));
            Assert.AreEqual(34, p.ChallengeBest["rasp"].VoiceLeft);
            Assert.AreEqual("The Core boss", ChallengeScore.Defeat(3, 9).Label());
        }

        [Test]
        public void EquipmentFallsBackToTheDefaultForWhatIsNotWon()
        {
            var p = Fresh();
            Assert.IsNull(ProfileRules.Equip(p, "rasp", "backdrop", Equipment.Alt));
            Assert.IsNull(ProfileRules.Equip(p, "rasp", "pose", Equipment.Alt2));
            Assert.IsNull(ProfileRules.Equip(p, "rasp", "back", "rasp"));
            p = ProfileRules.WinBack(ProfileRules.WinPoster(p, "rasp"), "rasp");
            p = ProfileRules.Equip(p, "rasp", "backdrop", Equipment.Alt);
            p = ProfileRules.Equip(p, "rasp", "back", "rasp");
            var worn = ProfileRules.EquippedOf(p, "rasp");
            Assert.AreEqual(Equipment.Alt, worn.Backdrop);
            Assert.AreEqual(Equipment.Default, worn.Pose);
            Assert.AreEqual("rasp", worn.Back);
            Assert.AreEqual(Equipment.Default, ProfileRules.EquippedOf(p, "keena").Backdrop);
        }

        [Test]
        public void TheNewFieldsSurviveASaveAndAnUnreadableOneIsDropped()
        {
            var p = ProfileRules.WinBack(ProfileRules.WinPoster(Fresh(), "rasp"), "rasp");
            p = ProfileRules.Equip(p, "rasp", "back", "rasp");
            p = ProfileRules.RecordChallengeScore(p, "rasp", ChallengeScore.Defeat(2, 5));
            var back = ProfileRules.Load(ProfileRules.ToJson(p), 0);
            Assert.AreEqual("rasp", back.Equipped["rasp"].Back);
            Assert.AreEqual(5, back.ChallengeBest["rasp"].Node);
            var broken = ProfileRules.Load("{\"challengeBest\":{\"rasp\":{\"cleared\":false,\"district\":9,\"node\":1}},\"equipped\":{\"rasp\":{\"poster\":\"alt\",\"back\":\"rasp\"}}}", 0);
            Assert.IsFalse(broken.ChallengeBest.ContainsKey("rasp"));
            Assert.AreEqual(Equipment.Default, broken.Equipped["rasp"].Backdrop);
            Assert.AreEqual(Equipment.Default, broken.Equipped["rasp"].Back);
        }

        [Test]
        public void TheThreeFightRunCarriesTheChallenge()
        {
            var plain = new Run(new RunOptions { Seed = 9, Champion = "rasp" });
            var run = new Run(new RunOptions { Seed = 9, Champion = "rasp", Challenge = true });
            Assert.IsFalse(plain.Challenge);
            Assert.IsTrue(run.Challenge);
            Assert.IsNull(run.ChallengeScoreOf());
            for (int i = 0; i < 30; i++) Assert.IsFalse(run.DrawRewards(new Rng((uint)i)).Contains(ChallengeRules.RaspBannedCard));
            Assert.Throws<System.ArgumentException>(() => new Run(new RunOptions { Seed = 9, Champion = "rasp", Story = true, Challenge = true }));
        }

        [Test]
        public void TheThreeFightRunGivesBodgeTwoRewardRounds()
        {
            var run = new Run(new RunOptions { Seed = 9, Champion = "bodge", Challenge = true });
            Simulation.Simulator.PlayFight(run.Combat, Simulation.Simulator.NewContext(run.Champion), new Simulation.SimStats());
            run.FinishCombat();
            Assert.AreEqual(RunStage.Reward, run.Stage);
            Assert.AreEqual(2, run.RewardRounds);
            Assert.IsTrue(run.PickReward(null));
            Assert.AreEqual(RunStage.Reward, run.Stage);
            Assert.AreEqual(2, run.RewardRound);
            Assert.IsTrue(run.PickReward(null));
            Assert.AreNotEqual(RunStage.Reward, run.Stage);
        }

        [Test]
        public void TheThreeFightRunScoresTheDistrictReachedOnADefeat()
        {
            var run = new Run(new RunOptions { Seed = 9, Champion = "rasp", Challenge = true, StartVoice = 1 });
            while (run.Stage == RunStage.Combat)
            {
                Simulation.Simulator.PlayFight(run.Combat, Simulation.Simulator.NewContext(run.Champion), new Simulation.SimStats());
                run.FinishCombat();
            }
            Assert.AreEqual(RunStage.End, run.Stage);
            var score = run.ChallengeScoreOf();
            Assert.IsFalse(score.Cleared);
            Assert.AreEqual(1, score.District);
            Assert.AreEqual("The Outskirts boss", score.Label());
        }

        [Test]
        public void ThePathScoreLabelsLikeTheProto()
        {
            Assert.AreEqual("The Works 6/8", ChallengeScore.Defeat(2, 6).Label());
            Assert.AreEqual("The Core boss", ChallengeScore.Defeat(3, ChallengeScore.BossNode).Label());
            Assert.AreEqual("Cleared, 34 Voice left", ChallengeScore.Win(34).Label());
        }
    }
}
