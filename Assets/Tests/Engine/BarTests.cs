using System.Linq;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    public class BarTests
    {
        private static PlayRecord Record(string cardId, int cost) => new PlayRecord { CardId = cardId, Cost = cost, Posture = "quiet" };

        private static Bar Build(PlayRecord[] plays, int available, int lull) => BarBuilder.Build(plays, available, lull, null, 0, false);

        [Test]
        public void ACardTakesAsManyBeatsAsItCostsUnspentBeatsAreSilences()
        {
            var bar = Build(new[] { Record("hit", 1), Record("sludge", 2) }, 4, 0);
            CollectionAssert.AreEqual(new[] { "hit", "sludge" }, bar.Notes.Select(n => n.CardId));
            CollectionAssert.AreEqual(new[] { 0.0, 1.0 }, bar.Notes.Select(n => n.At));
            CollectionAssert.AreEqual(new[] { 1, 2 }, bar.Notes.Select(n => n.Span));
            CollectionAssert.AreEqual(new[] { 3 }, bar.Silences);
            Assert.AreEqual(4, bar.Length);
        }

        [Test]
        public void AZeroCostCardIsAnOrnamentOnTheOffBeat()
        {
            var bar = Build(new[] { Record("hit", 1), Record("meh", 0) }, 4, 0);
            var meh = bar.Notes.First(n => n.CardId == "meh");
            Assert.IsTrue(meh.Ornament);
            Assert.AreEqual(0.5, meh.At);
        }

        [Test]
        public void BeatsRemovedByLullComeLastAsSpeakerHum()
        {
            var bar = Build(new[] { Record("hit", 1) }, 3, 1);
            CollectionAssert.AreEqual(new[] { 3 }, bar.Hums);
            CollectionAssert.AreEqual(new[] { 1, 2 }, bar.Silences);
            Assert.AreEqual(4, bar.Length);
        }

        [Test]
        public void WithSlackerTheBarCountsFiveBeats()
        {
            var c = MakeCombat(new[] { "slacker" });
            Play(c, "slacker");
            Cycle(c);
            var bar = c.EndTurn().Bar;
            Assert.AreEqual(5, bar.Length);
            Assert.AreEqual(5, bar.Silences.Count);
        }

        [Test]
        public void EndTurnReturnsTheBarOfTheTurnWithThePlayedCardsInOrder()
        {
            var c = MakeCombat(new[] { "hit", "cover", "hum" });
            Play(c, "hit");
            Play(c, "cover");
            var bar = c.EndTurn().Bar;
            CollectionAssert.AreEqual(new[] { "hit", "cover" }, bar.Notes.Select(n => n.CardId));
            Assert.IsFalse(bar.FullBar);
        }
    }
}
