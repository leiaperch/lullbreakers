using System;
using System.Linq;
using NUnit.Framework;
using Lullbreakers.Engine;
using Lullbreakers.Engine.Simulation;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Receleur et événements de la carte (valeurs de la spec, non validées).</summary>
    public class MapExtrasTests
    {
        private const int SafeVoice = 100000;
        private const int GuardSteps = 300;
        private const int MaxSeeds = 1500;

        private static void Fight(MapRun run) => Simulator.PlayFight(run.Combat, Simulator.NewContext(run.Champion), new SimStats());

        /// <summary>Avance au premier carrefour qui offre `type`, y entre, et rend la run (null si la graine n'en offre pas).</summary>
        private static MapRun Enter(uint seed, StepType type, MapConfig config = null, int gold = 0)
        {
            var cfg = config ?? new MapConfig();
            cfg.StartGold = gold;
            var run = new MapRun(seed, "rasp", cfg, startVoice: SafeVoice);
            for (int guard = 0; guard < GuardSteps && run.Stage != MapStage.End; guard++)
            {
                switch (run.Stage)
                {
                    case MapStage.Crossroad:
                        int index = run.Doors.ToList().FindIndex(d => d.Type == type);
                        if (index >= 0) { run.ChooseDoor(index); return run; }
                        run.ChooseDoor(0);
                        break;
                    case MapStage.Combat: Fight(run); run.FinishCombat(); break;
                    case MapStage.Reward: run.ClaimReward(run.RewardChoices.FirstOrDefault()); break;
                    case MapStage.Campfire: run.Rest(); run.LeaveCampfire(); break;
                    default: run.LeaveStep(); break;
                }
            }
            return null;
        }

        private static MapRun EnterEvent(string id, int gold = 0, int maxGold = int.MaxValue)
        {
            for (uint seed = 1; seed < MaxSeeds; seed++)
            {
                var run = Enter(seed, StepType.Event, gold: gold);
                if (run != null && run.EventId == id && run.Gold <= maxGold) return run;
            }
            throw new InvalidOperationException($"événement {id} introuvable");
        }

        /// <summary>Premier receleur atteint avec moins de `maxEarned` d'or gagné en route (l'or de départ est `gold`).</summary>
        private static MapRun EnterShop(int gold, int maxEarned = int.MaxValue)
        {
            for (uint seed = 1; seed < MaxSeeds; seed++)
            {
                var run = Enter(seed, StepType.Fence, gold: gold);
                if (run != null && run.Gold - gold <= maxEarned) return run;
            }
            throw new InvalidOperationException("receleur introuvable");
        }

        [Test]
        public void TheShopStocksFiveDistinctCardsAtTheSpecPrices()
        {
            var run = EnterShop(0);
            var cards = run.Shop.Where(i => i.Kind == ShopKind.Card).ToList();
            Assert.AreEqual(5, cards.Count);
            Assert.AreEqual(5, cards.Select(i => i.CardId).Distinct().Count());
            foreach (var item in cards)
            {
                int expected = Cards.ById[item.CardId].Rarity == Rarity.Rare ? 110 : Cards.ById[item.CardId].Rarity == Rarity.Uncommon ? 70 : 40;
                Assert.AreEqual(expected, item.Price, item.CardId);
            }
            foreach (var ally in run.Shop.Where(i => i.Kind == ShopKind.Ally)) Assert.AreEqual(120, ally.Price);
        }

        [Test]
        public void BuyingNeedsGoldTakesGoldAndAddsTheCard()
        {
            var poor = EnterShop(0, maxEarned: 0);
            Assert.IsFalse(poor.Buy(0));
            var rich = EnterShop(1000);
            int deck = rich.Deck.Count, price = rich.Shop[0].Price, gold = rich.Gold;
            Assert.IsTrue(rich.Buy(0));
            Assert.AreEqual(gold - price, rich.Gold);
            Assert.AreEqual(deck + 1, rich.Deck.Count);
            Assert.IsFalse(rich.Buy(0), "already sold");
        }

        [Test]
        public void RehearseCostsFiftyAndWorksOncePerVisit()
        {
            var run = EnterShop(1000);
            string uid = run.Deck[0].Uid;
            int deck = run.Deck.Count, gold = run.Gold;
            Assert.IsTrue(run.BuyRehearse(uid));
            Assert.AreEqual(gold - 50, run.Gold);
            Assert.AreEqual(deck - 1, run.Deck.Count);
            Assert.IsFalse(run.BuyRehearse(run.Deck[0].Uid));
            Assert.IsFalse(EnterShop(0, maxEarned: 0).BuyRehearse("k1"), "not enough gold");
        }

        [Test]
        public void LeavingTheShopMovesOnWithoutSpending()
        {
            var run = EnterShop(500);
            int crossroad = run.Crossroad, gold = run.Gold;
            Assert.IsTrue(run.LeaveStep());
            Assert.AreEqual(gold, run.Gold);
            Assert.AreNotEqual(MapStage.Fence, run.Stage);
            Assert.AreEqual(crossroad + 1, run.Stage == MapStage.Crossroad ? run.Crossroad : crossroad + 1);
        }

        [Test]
        public void EveryEventOffersTwoOptions()
        {
            foreach (string id in EventIds.All)
            {
                var run = EnterEvent(id, 100);
                Assert.AreEqual(2, run.EventOptions().Count, id);
                Assert.IsFalse(run.ChooseEventOption(5));
            }
        }

        [Test]
        public void RadioGivesARareCardAndAStatic()
        {
            var run = EnterEvent(EventIds.Radio);
            int deck = run.Deck.Count;
            Assert.IsTrue(run.ChooseEventOption(0));
            Assert.AreEqual(EventPhases.PickCard, run.EventPhase);
            Assert.AreEqual(1, run.Deck.Count - deck);
            Assert.IsTrue(run.Deck.Any(c => c.Id == "static"));
            Assert.IsTrue(run.RewardChoices.All(id => Cards.ById[id].Rarity == Rarity.Rare));
            Assert.IsTrue(run.PickEventCard(run.RewardChoices[0]));
            Assert.AreEqual(deck + 2, run.Deck.Count);
            Assert.AreEqual(MapStage.Crossroad, run.Stage);
        }

        [Test]
        public void JamTradesVoiceForGold()
        {
            var run = EnterEvent(EventIds.Jam);
            int voice = run.Voice;
            int gold = run.Gold;
            Assert.IsTrue(run.ChooseEventOption(0));
            Assert.AreEqual(voice - 8, run.Voice);
            Assert.AreEqual(gold + 60, run.Gold);
        }

        [Test]
        public void ControlCanBePaidOrFought()
        {
            var poor = EnterEvent(EventIds.Control, maxGold: 39);
            Assert.IsFalse(poor.ChooseEventOption(0), "40 gold needed");
            var paid = EnterEvent(EventIds.Control, 100);
            int before = paid.Gold;
            Assert.IsTrue(paid.ChooseEventOption(0));
            Assert.AreEqual(before - 40, paid.Gold);
            var fight = EnterEvent(EventIds.Control, 100);
            int goldIn = fight.Gold;
            Assert.IsTrue(fight.ChooseEventOption(1));
            Assert.AreEqual(MapStage.Combat, fight.Stage);
            Assert.AreEqual(2, fight.Combat.Snapshot().Enemies.Count);
            Fight(fight);
            Assert.IsTrue(fight.FinishCombat());
            Assert.AreEqual(MapStage.Crossroad, fight.Stage, "no reward");
            Assert.AreEqual(goldIn, fight.Gold);
        }

        [Test]
        public void SpeakerRaisesMaxVoice()
        {
            var run = EnterEvent(EventIds.Speaker);
            int max = run.MaxVoice;
            Assert.IsTrue(run.ChooseEventOption(0));
            Assert.AreEqual(max + 5, run.MaxVoice);
        }

        [Test]
        public void CassetteOffersUncommonCards()
        {
            var run = EnterEvent(EventIds.Cassette);
            Assert.IsTrue(run.ChooseEventOption(0));
            Assert.IsTrue(run.RewardChoices.All(id => Cards.ById[id].Rarity == Rarity.Uncommon));
            Assert.IsTrue(run.PickEventCard(null));
            Assert.AreEqual(MapStage.Crossroad, run.Stage);
        }

        [Test]
        public void MealHealsOrRemovesACard()
        {
            var heal = EnterEvent(EventIds.Meal);
            Assert.IsTrue(heal.ChooseEventOption(0));
            Assert.AreEqual(MapStage.Crossroad, heal.Stage);
            var cut = EnterEvent(EventIds.Meal);
            int deck = cut.Deck.Count;
            Assert.IsTrue(cut.ChooseEventOption(1));
            Assert.AreEqual(EventPhases.RemoveCard, cut.EventPhase);
            Assert.IsTrue(cut.EventRemoveCard(cut.Deck[0].Uid));
            Assert.AreEqual(deck - 1, cut.Deck.Count);
        }

        [Test]
        public void WalkingAwayLeavesTheRunUntouched()
        {
            var run = EnterEvent(EventIds.Speaker);
            int max = run.MaxVoice, deck = run.Deck.Count, gold = run.Gold;
            Assert.IsTrue(run.ChooseEventOption(1));
            Assert.AreEqual((max, deck, gold), (run.MaxVoice, run.Deck.Count, run.Gold));
        }

        [Test]
        public void ThePlayablePresetFollowsTheSpecRecommendations()
        {
            var cfg = MapConfig.Playable();
            Assert.AreEqual((5, 3, 4, 2), (cfg.CrossroadsPerDistrict, cfg.EliteWindowFirst, cfg.EliteWindowLast, cfg.FullRestCostFactor));
        }

        [Test]
        public void ThePlayablePresetStartsWithOneHundredGold()
        {
            Assert.AreEqual(100, MapConfig.Playable().StartGold);
            Assert.AreEqual(100, new MapRun(7, "rasp", MapConfig.Playable()).Gold);
        }

        [Test]
        public void PracticeFightEndsTheRunAfterOneCombat()
        {
            var run = new MapRun(7, "rasp", MapConfig.Playable(), startVoice: SafeVoice);
            Assert.IsTrue(run.StartPractice());
            Assert.AreEqual(MapStage.Combat, run.Stage);
            Assert.AreEqual(StepType.Combat, run.StepType);
            Fight(run);
            Assert.IsTrue(run.FinishCombat());
            Assert.AreEqual(MapStage.End, run.Stage);
            Assert.AreEqual("practice", run.Result);
            Assert.IsFalse(new MapRun(7, "rasp", MapConfig.Playable()).Practice);
        }

        [Test]
        public void PracticeCannotStartAfterAStep()
        {
            var run = new MapRun(7, "rasp", MapConfig.Playable(), startVoice: SafeVoice);
            Assert.IsTrue(run.ChooseDoor(0));
            Assert.IsFalse(run.StartPractice());
        }
    }
}
