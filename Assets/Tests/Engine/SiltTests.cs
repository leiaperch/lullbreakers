using System.Linq;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Règles propres à Silt : Sludge, enlisement, vente chez le receleur. Le détail carte par carte est couvert par les traces dorées.</summary>
    public class SiltTests
    {
        private const int Pad = 40;
        private const int TarPitSludge = 2;
        private const int BogAt = 4;

        private static Combat Make(params string[] deck)
        {
            var full = deck.Select(id => new DeckCard(id)).ToList();
            while (full.Count < Pad) full.Add("cover");
            return new Combat(new CombatOptions
            {
                Rng = new Rng(1), Deck = full, Enemies = new[] { new EnemySpec("leashedHound", Big) }, Voice = Big, MaxVoice = Big,
                ShuffleDeck = false, Champion = "silt",
            });
        }

        private static int SludgeOf(Combat c) => System.Convert.ToInt32(c.Snapshot().Enemies[0].Extras["sludge"]);

        private static void PlayTarPit(Combat c)
        {
            var snap = c.Snapshot();
            Assert.IsTrue(c.PlayCard(snap.Hand.First(h => h.Id == "tarPit").Uid, snap.Enemies[0].Uid).Ok);
        }

        [Test]
        public void SiltIsRegisteredWithItsCards()
        {
            var def = Cards.ChampionOf("silt");
            Assert.AreEqual(26, def.Cards.Count);
            Assert.AreEqual(23, def.RewardPool.Count);
            Assert.AreEqual(10, def.StarterDeck.Count);
        }

        [Test]
        public void TarPitAddsSludgeAndTwoOfThemReachTheBogThreshold()
        {
            var c = Make("tarPit", "tarPit");
            Assert.AreEqual(0, SludgeOf(c));
            PlayTarPit(c);
            Assert.AreEqual(TarPitSludge, SludgeOf(c));
            PlayTarPit(c);
            Assert.AreEqual(BogAt, SludgeOf(c));
            Assert.AreEqual(true, c.Snapshot().Enemies[0].Extras["bogging"]);
        }

        [Test]
        public void SiltIsSoldByTheDealerOnly()
        {
            CollectionAssert.AreEqual(new[] { "silt" }, ProfileConstants.PurchaseOnlyChampions);
            CollectionAssert.DoesNotContain(ProfileConstants.TierRewards.Select(r => r.Id), "silt");
        }
    }
}
