using System.Linq;
using NUnit.Framework;

namespace Lullbreakers.Engine.Tests
{
    public class RngTests
    {
        private const uint KnownSeed = 5;
        private const double Epsilon = 1e-15;

        [Test]
        public void TheSameSeedGivesTheSameSequence()
        {
            var a = new Rng(KnownSeed);
            var b = new Rng(KnownSeed);
            CollectionAssert.AreEqual(new[] { a.Next(), a.Next(), a.Next() }, new[] { b.Next(), b.Next(), b.Next() });
        }

        [Test]
        public void ShuffleReturnsAPermutationAndLeavesTheInputAlone()
        {
            var input = new[] { 1, 2, 3, 4, 5, 6 };
            var output = new Rng(9).Shuffle(input);
            CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5, 6 }, input);
            CollectionAssert.AreEqual(input, output.OrderBy(x => x));
        }

        [Test]
        public void SequenceAndShuffleMatchTheJsEngine()
        {
            var rng = new Rng(KnownSeed);
            Assert.AreEqual(0.68977491091936827, rng.Next(), Epsilon);
            Assert.AreEqual(0.77274327329359949, rng.Next(), Epsilon);
            Assert.AreEqual(0.21976301027461886, rng.Next(), Epsilon);
            CollectionAssert.AreEqual(new[] { 4, 6, 3, 1, 5, 2 }, new Rng(9).Shuffle(new[] { 1, 2, 3, 4, 5, 6 }));
        }

        [Test]
        public void ParseSeedMatchesTheJsEngine()
        {
            Assert.AreEqual(42u, Rng.ParseSeed("42"));
            Assert.AreEqual(1u, Rng.ParseSeed("4294967297"), "digits wrap modulo 2^32 like Number(text) >>> 0");
            Assert.AreEqual(3662140496u, Rng.ParseSeed("lullaby"));
            Assert.AreEqual(57943934u, Rng.ParseSeed("Léïa"));
        }
    }
}
