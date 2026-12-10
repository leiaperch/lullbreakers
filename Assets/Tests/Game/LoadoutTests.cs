using System.Linq;
using Lullbreakers.Engine;
using NUnit.Framework;

namespace Lullbreakers.Game.Tests
{
    /// <summary>Ce qu'une run emporte du compte : or de départ, vies, carte rare, et la sauvegarde qui le conserve.</summary>
    public class LoadoutTests
    {
        private const uint Seed = 7;

        [Test]
        public void NoLoadoutKeepsTheBaseRun()
        {
            var plain = new MapRun(Seed, "rasp", MapConfig.Playable());
            var none = new MapRun(Seed, "rasp", MapConfig.Playable(), loadout: RunLoadout.None);
            Assert.AreEqual(plain.Gold, none.Gold);
            Assert.AreEqual(plain.Deck.Count, none.Deck.Count);
            Assert.AreEqual(0, none.LivesLeft);
        }

        [Test]
        public void LoadoutAddsGoldLivesAndARareCard()
        {
            var baseRun = new MapRun(Seed, "rasp", MapConfig.Playable());
            var run = new MapRun(Seed, "rasp", MapConfig.Playable(), loadout: new RunLoadout { Lives = 2, RareCard = true, StartGold = ProfileConstants.StartGold });
            Assert.AreEqual(baseRun.Gold + ProfileConstants.StartGold, run.Gold);
            Assert.AreEqual(2, run.LivesLeft);
            Assert.AreEqual(baseRun.Deck.Count + 1, run.Deck.Count);
            var extra = run.Deck.Select(c => c.Id).Except(baseRun.Deck.Select(c => c.Id)).Single();
            Assert.AreEqual(Rarity.Rare, Cards.ById[extra].Rarity);
            Assert.Contains(extra, Cards.Champions["rasp"].RewardPool.ToList());
        }

        [Test]
        public void RareCardIsTheSameForTheSameSeed()
        {
            var loadout = new RunLoadout { RareCard = true };
            var a = new MapRun(Seed, "keena", MapConfig.Playable(), loadout: loadout);
            var b = new MapRun(Seed, "keena", MapConfig.Playable(), loadout: loadout);
            CollectionAssert.AreEqual(a.Deck.Select(c => c.Id).ToList(), b.Deck.Select(c => c.Id).ToList());
        }

        [Test]
        public void SessionSaveKeepsTheLoadout()
        {
            var loadout = new RunLoadout { Lives = 2, ReserveLife = 1, BonusLife = 1, RareCard = true, StartGold = 40 };
            var session = new GameSession(Seed, "rasp", null, loadout);
            var back = GameSession.Restore(session.Serialize());
            Assert.IsNotNull(back);
            Assert.AreEqual(2, back.Loadout.Lives);
            Assert.AreEqual(1, back.Loadout.ReserveLife);
            Assert.AreEqual(1, back.Loadout.BonusLife);
            Assert.IsTrue(back.Loadout.RareCard);
            Assert.AreEqual(40, back.Loadout.StartGold);
            Assert.AreEqual(session.Run.Gold, back.Run.Gold);
            Assert.AreEqual(session.Run.Deck.Count, back.Run.Deck.Count);
        }

        [Test]
        public void OldSaveWithoutLoadoutStillRestores()
        {
            var back = GameSession.Restore("v1|5|rasp|-|");
            Assert.IsNotNull(back);
            Assert.AreEqual(0, back.Loadout.Lives);
            Assert.IsNull(GameSession.Restore("v2|5|rasp|-|1,2|"));
            Assert.IsNull(GameSession.Restore("v2|5|rasp|-|x,0,0,0,0|"));
            Assert.IsNull(GameSession.Restore("v2|5|rasp|-|-1,0,0,0,0|"));
        }
    }
}
