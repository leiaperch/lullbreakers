using System.Linq;
using NUnit.Framework;
using Lullbreakers.Engine;
using Lullbreakers.Engine.Simulation;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Halte entre deux quartiers : soin, visiteur, cadeaux, et absence après le dernier boss.</summary>
    public class MapHaltTests
    {
        private const int SafeVoice = 100000;
        private const int Seeds = 25;
        private const int GuardSteps = 800;

        private static MapConfig Config(bool halt = true) => new MapConfig
        {
            CrossroadsPerDistrict = 2, EliteWindowFirst = 1, EliteWindowLast = 2, HaltEnabled = halt,
        };

        private static void Fight(MapRun run) => Simulator.PlayFight(run.Combat, Simulator.NewContext(run.Champion), new SimStats());

        /// <summary>Joue la run jusqu'à la prochaine halte (ou la fin) ; `expectedHeal` reçoit le soin attendu au boss battu.</summary>
        private static void ToHalt(MapRun run, out int voiceBefore)
        {
            voiceBefore = run.Voice;
            for (int guard = 0; guard < GuardSteps && run.Stage != MapStage.End && run.Stage != MapStage.Halt; guard++)
            {
                switch (run.Stage)
                {
                    case MapStage.Crossroad: run.ChooseDoor(0); break;
                    case MapStage.Combat:
                        Fight(run);
                        voiceBefore = run.Combat.Voice;
                        run.FinishCombat();
                        break;
                    case MapStage.Reward: run.ClaimReward(run.RewardChoices.FirstOrDefault()); break;
                    case MapStage.Campfire: run.Rest(); run.LeaveCampfire(); break;
                    default: run.LeaveStep(); break;
                }
            }
        }

        private static MapRun Fresh(uint seed, string champion = "rasp", bool halt = true) => new MapRun(seed, champion, Config(halt), startVoice: SafeVoice);

        [Test]
        public void TheFirstBossOpensAHaltThatHealsHalfTheMaxVoice()
        {
            var run = new MapRun(1, "rasp", Config(), startVoice: 120);
            ToHalt(run, out int before);
            Assert.AreEqual(MapStage.Halt, run.Stage);
            Assert.AreEqual(1, run.HaltNumber);
            Assert.AreEqual(System.Math.Min(run.MaxVoice, before + run.MaxVoice * 50 / 100), run.Voice);
            Assert.AreEqual(run.Voice - before, run.HaltHealed);
        }

        [Test]
        public void TheVisitorIsAnotherChampionAndNeverTheSameTwice()
        {
            for (uint seed = 1; seed <= Seeds; seed++)
            {
                var run = Fresh(seed, "keena");
                ToHalt(run, out _);
                string first = run.HaltVisitor;
                Assert.AreNotEqual("keena", first);
                Assert.IsTrue(run.LeaveHalt());
                ToHalt(run, out _);
                Assert.AreEqual(MapStage.Halt, run.Stage);
                Assert.AreEqual(2, run.HaltNumber);
                Assert.AreNotEqual(first, run.HaltVisitor, $"seed {seed}");
                Assert.AreNotEqual("keena", run.HaltVisitor);
            }
        }

        [Test]
        public void ThereIsNoHaltAfterTheLastBoss()
        {
            var run = Fresh(3);
            ToHalt(run, out _);
            run.LeaveHalt();
            ToHalt(run, out _);
            run.LeaveHalt();
            ToHalt(run, out _);
            Assert.AreEqual(MapStage.End, run.Stage);
            Assert.AreEqual("victory", run.Result);
            Assert.AreEqual(2, run.HaltVisitors.Count);
        }

        [Test]
        public void WithoutTheOptionTheBossLeadsStraightToTheNextDistrict()
        {
            var run = Fresh(3, halt: false);
            ToHalt(run, out _);
            Assert.AreEqual(MapStage.End, run.Stage);
            Assert.AreEqual(0, run.HaltVisitors.Count);
        }

        [Test]
        public void ThreeGiftsAreOffered()
        {
            var run = Fresh(5);
            ToHalt(run, out _);
            CollectionAssert.AreEqual(new[] { HaltGiftIds.Rare, HaltGiftIds.Ally, HaltGiftIds.Remove }, run.HaltGifts().Select(g => g.Id));
            Assert.IsTrue(run.HaltGifts().All(g => g.Enabled));
        }

        [Test]
        public void TheRareGiftOffersThreeRareCardsAndKeepsTheOneChosen()
        {
            var run = Fresh(5);
            ToHalt(run, out _);
            int deck = run.Deck.Count;
            Assert.IsTrue(run.ChooseHaltGift(0));
            Assert.AreEqual(3, run.RewardChoices.Count);
            Assert.IsTrue(run.RewardChoices.All(id => Cards.ById[id].Rarity == Rarity.Rare));
            Assert.IsFalse(run.PickHaltCard("cover"), "a card that was not offered");
            Assert.IsTrue(run.PickHaltCard(run.RewardChoices[1]));
            Assert.AreEqual(deck + 1, run.Deck.Count);
            Assert.AreEqual(MapStage.Crossroad, run.Stage);
            Assert.AreEqual(1, run.District);
        }

        [Test]
        public void TheAllyGiftOffersAlliesOnly()
        {
            var run = Fresh(5);
            ToHalt(run, out _);
            Assert.IsTrue(run.ChooseHaltGift(1));
            Assert.IsTrue(run.RewardChoices.Count > 0);
            Assert.IsTrue(run.RewardChoices.All(id => Cards.ById[id].Type == CardType.Ally));
            Assert.IsTrue(run.PickHaltCard(run.RewardChoices[0]));
            Assert.AreEqual(MapStage.Crossroad, run.Stage);
        }

        [Test]
        public void TheRemoveGiftTakesTwoCardsOutOfTheDeck()
        {
            var run = Fresh(5);
            ToHalt(run, out _);
            int deck = run.Deck.Count;
            Assert.IsTrue(run.ChooseHaltGift(2));
            Assert.AreEqual(2, run.HaltRemovalsLeft);
            Assert.IsTrue(run.HaltRemoveCard(run.Deck[0].Uid));
            Assert.AreEqual(MapStage.Halt, run.Stage);
            Assert.IsTrue(run.HaltRemoveCard(run.Deck[0].Uid));
            Assert.AreEqual(deck - 2, run.Deck.Count);
            Assert.AreEqual(MapStage.Crossroad, run.Stage);
        }

        [Test]
        public void AGiftCanBeAbandonedForAnother()
        {
            var run = Fresh(5);
            ToHalt(run, out _);
            run.ChooseHaltGift(0);
            Assert.IsTrue(run.BackToHaltGifts());
            Assert.AreEqual(HaltPhases.Gift, run.HaltPhase);
            Assert.IsTrue(run.ChooseHaltGift(2));
        }

        [Test]
        public void TheVisitorDrawLeavesTheOtherDrawsAlone()
        {
            var with = Fresh(7);
            var without = Fresh(7, halt: false);
            Assert.AreEqual(without.Doors.Count, with.Doors.Count);
            CollectionAssert.AreEqual(without.Doors.Select(d => d.Type), with.Doors.Select(d => d.Type));
        }

        [Test]
        public void EveryChampionRunWithAHaltEnds()
        {
            foreach (string champion in Cards.Champions.Keys)
            {
                var run = MapSimulator.PlayRun(1001, Simulator.NewContext(champion), new MapBotPolicy { Config = MapConfig.Playable(), StartVoice = SafeVoice });
                Assert.IsTrue(run.Combats > 0, champion);
            }
        }
    }
}
