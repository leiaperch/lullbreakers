using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Lullbreakers.Engine;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Traduction de proto/test/shop.test.js, plus le plancher du deck de la pièce de Hock.</summary>
    public class ShopTests
    {
        private static readonly string[] Hits = TestHelpers.Repeat("hit", 20);
        private const int SafeVoice = 300;
        private const int SeedScan = 40;

        private static Run RunAtShop(uint seed = 11, string champion = "rasp", string[] deck = null)
        {
            var run = new Run(new RunOptions
            {
                Seed = seed, Champion = champion, Deck = deck ?? Hits, StartVoice = SafeVoice,
                Encounters = Enemies.ClassicEncounters.Select(e => (IReadOnlyList<string>)e).ToList(),
            });
            while (run.Stage != RunStage.Shop)
            {
                if (run.Stage == RunStage.Combat)
                {
                    TestHelpers.PlayOutFight(run.Combat);
                    run.FinishCombat();
                }
                else run.PickReward(null);
            }
            return run;
        }

        private static HockItem Cheapest(Run run) => run.ShopStock.OrderBy(s => s.Price).First();

        [Test]
        public void GoldStartsAt40AndGrowsBy30PerWonFight()
        {
            var run = new Run(new RunOptions { Seed = 11, Deck = Hits, StartVoice = SafeVoice });
            Assert.AreEqual(Constants.StartGold, run.Gold);
            TestHelpers.PlayOutFight(run.Combat);
            run.FinishCombat();
            Assert.AreEqual(Constants.StartGold + Constants.GoldPerFight, run.Gold);
        }

        [Test]
        public void ShopComesAfterTheSecondRewardAndBeforeTheCampfire()
        {
            var run = RunAtShop();
            Assert.AreEqual(Constants.StartGold + 2 * Constants.GoldPerFight, run.Gold);
            Assert.IsTrue(run.LeaveShop());
            Assert.AreEqual(RunStage.Campfire, run.Stage);
        }

        [Test]
        public void StockHoldsFiveDistinctNonAllyCardsPricedByRarityPlusAtMostOneAlly()
        {
            foreach (var pair in Cards.Champions.Concat(Cards.BenchChampions))
            {
                for (uint seed = 1; seed <= 8; seed++)
                {
                    var run = RunAtShop(seed, pair.Key);
                    var stock = run.ShopStock;
                    var cards = stock.Where(s => !s.Ally).ToList();
                    var allies = stock.Where(s => s.Ally).ToList();
                    Assert.AreEqual(Constants.ShopStockSize, cards.Count, $"{pair.Key} {seed}");
                    Assert.AreEqual(stock.Count, stock.Select(s => s.Id).Distinct().Count());
                    Assert.LessOrEqual(allies.Count, 1);
                    foreach (var s in cards)
                    {
                        Assert.IsTrue(pair.Value.RewardPool.Contains(s.Id));
                        Assert.AreNotEqual(CardType.Ally, Cards.ById[s.Id].Type);
                        Assert.AreEqual(Constants.ShopPrices[Cards.ById[s.Id].Rarity], s.Price);
                    }
                    foreach (var s in allies)
                    {
                        Assert.AreEqual(CardType.Ally, Cards.ById[s.Id].Type);
                        Assert.AreEqual(Constants.ShopAllyPrice, s.Price);
                    }
                }
            }
        }

        [Test]
        public void AllyAppearsOnSomeSeedsOnly()
        {
            var counts = Enumerable.Range(1, SeedScan).Select(i => RunAtShop((uint)i).ShopStock.Count(s => s.Ally)).ToList();
            Assert.IsTrue(counts.Contains(0) && counts.Contains(1));
            CollectionAssert.AreEqual(RunAtShop(7).ShopStock.Select(s => s.Id), RunAtShop(7).ShopStock.Select(s => s.Id));
        }

        [Test]
        public void BuyAddsTheCardAndTakesItsPrice()
        {
            var run = RunAtShop();
            var item = Cheapest(run);
            int gold = run.Gold;
            Assert.IsTrue(run.Buy(item.Id));
            Assert.AreEqual(gold - item.Price, run.Gold);
            Assert.AreEqual(Hits.Length + 1, run.Deck.Count);
            Assert.IsTrue(run.ShopStock.First(s => s.Id == item.Id).Sold);
        }

        [Test]
        public void BuyRefusesTooDearSecondPurchaseAndUnknownCards()
        {
            var run = RunAtShop();
            var item = Cheapest(run);
            Assert.IsTrue(run.Buy(item.Id));
            int gold = run.Gold;
            Assert.IsFalse(run.Buy(item.Id));
            Assert.IsFalse(run.Buy("nothing"));
            Assert.AreEqual(gold, run.Gold);
            var dear = run.ShopStock.Where(s => !s.Sold && s.Price > run.Gold).FirstOrDefault();
            if (dear != null) Assert.IsFalse(run.Buy(dear.Id));
            run.LeaveShop();
            Assert.IsFalse(run.Buy(run.ShopStock.First().Id));
        }

        [Test]
        public void PieceRemovesACardForFiftyOncePerVisit()
        {
            var run = RunAtShop();
            int gold = run.Gold;
            string uid = run.Deck[0].Uid;
            Assert.IsTrue(run.SellPiece(uid));
            Assert.AreEqual(gold - Constants.ShopPiecePrice, run.Gold);
            Assert.AreEqual(Hits.Length - 1, run.Deck.Count);
            Assert.IsTrue(run.PieceSold);
            Assert.IsFalse(run.SellPiece(run.Deck[0].Uid));
        }

        [Test]
        public void PieceRefusesAnUnknownCardAndADeckOfSixOrFewer()
        {
            var run = RunAtShop();
            Assert.IsFalse(run.SellPiece("nope"));
            var small = RunAtShop(11, "rasp", TestHelpers.Repeat("hit", 6));
            int gold = small.Gold;
            Assert.IsFalse(small.SellPiece(small.Deck[0].Uid));
            Assert.AreEqual(gold, small.Gold);
            Assert.AreEqual(6, small.Deck.Count);
        }

        [Test]
        public void PieceRefusesWhenTheGoldIsShort()
        {
            var run = RunAtShop();
            foreach (var s in run.ShopStock.OrderBy(s => s.Price)) run.Buy(s.Id);
            if (run.Gold >= Constants.ShopPiecePrice) Assert.Ignore("or reste suffisant sur cette graine");
            Assert.IsFalse(run.SellPiece(run.Deck[0].Uid));
        }
    }
}
