using System.Linq;
using Lullbreakers.Engine;
using NUnit.Framework;

namespace Lullbreakers.Engine.Tests
{
    public class BandTests
    {
        [TestCase(1, "a")]
        [TestCase(4, "a")]
        [TestCase(5, "b")]
        [TestCase(8, "b")]
        [TestCase(9, "a")]
        [TestCase(12, "a")]
        [TestCase(13, "c")]
        [TestCase(16, "c")]
        [TestCase(17, "a")]
        public void VariantFollowsTheSixteenBarCycle(int bar, string variant) => Assert.AreEqual(variant, BandGrid.VariantAt(bar));

        [Test]
        public void CutsFallOnBarsEightAndSixteenFromBeatThree()
        {
            Assert.IsFalse(BandGrid.IsCut(8, 2));
            Assert.IsTrue(BandGrid.IsCut(8, 3));
            Assert.IsTrue(BandGrid.IsCut(16, 4));
            Assert.IsFalse(BandGrid.IsCut(9, 4));
            Assert.IsTrue(BandGrid.IsCut(24, 3));
        }

        [Test]
        public void TheDropReplacesTheCutOfBarSixteen()
        {
            Assert.IsTrue(BandGrid.CutActive(16, 3, hasDrop: false));
            Assert.IsFalse(BandGrid.CutActive(16, 3, hasDrop: true));
            Assert.IsTrue(BandGrid.CutActive(8, 3, hasDrop: true));
        }

        [Test]
        public void RiseLeadsIntoSectionCAndDropLeavesIt()
        {
            Assert.AreEqual("rise", BandGrid.TransitionAt(12));
            Assert.AreEqual("drop", BandGrid.TransitionAt(16));
            Assert.IsNull(BandGrid.TransitionAt(8));
            Assert.IsNull(BandGrid.TransitionAt(13));
        }

        [Test]
        public void DrumsAreOutFromBarNineToTwelve()
        {
            Assert.IsFalse(BandGrid.DrumsOut(8));
            Assert.IsTrue(BandGrid.DrumsOut(9));
            Assert.IsTrue(BandGrid.DrumsOut(12));
            Assert.IsFalse(BandGrid.DrumsOut(13));
        }

        [Test]
        public void GridPositionAndNextBeatAgree()
        {
            double start = 10.0;
            Assert.AreEqual((1, 1), BandGrid.Position(start, start));
            Assert.AreEqual((1, 2), BandGrid.Position(start + BandGrid.BeatSeconds, start));
            Assert.AreEqual((2, 1), BandGrid.Position(start + BandGrid.BarSeconds, start));
            Assert.AreEqual(start + BandGrid.BeatSeconds, BandGrid.NextBeat(start + 0.1, start), 1e-9);
            Assert.AreEqual(start, BandGrid.NextBeat(start - 1, start), 1e-9);
            Assert.AreEqual(5, BandGrid.NextSpanBar(1));
            Assert.AreEqual(5, BandGrid.NextSpanBar(4));
            Assert.AreEqual(9, BandGrid.NextSpanBar(5));
        }

        [Test]
        public void LayerNamesFollowTheChampion()
        {
            Assert.AreEqual("attack_quiet", BandNames.Layer("rasp", "attack"));
            Assert.AreEqual("guard_loud", BandNames.Layer("rasp", "guard", true));
            Assert.AreEqual("keena_trick", BandNames.Layer("keena", "trick", true));
            Assert.AreEqual("bodge_gasket", BandNames.Ally("bodge", "oldGasket"));
            Assert.AreEqual("gravy", BandNames.Ally("rasp", "gravy"));
            Assert.IsNull(BandNames.Ally("lathe", "gravy"));
            Assert.AreEqual("attack", BandNames.TypeOf("attack_loud"));
            Assert.AreEqual("attack", BandNames.TypeOf("keena_attack"));
            Assert.AreEqual("gravy", BandNames.TypeOf("gravy"));
            Assert.AreEqual("attack_loud_c", BandNames.Variant("attack_loud", "c"));
        }

        [Test]
        public void BaseLayersMatchTheShippedFiles()
        {
            Assert.AreEqual(10, BandNames.Base("rasp").Count);
            foreach (var champion in new[] { "keena", "lathe", "bodge", "rally", "mend" }) Assert.AreEqual(6, BandNames.Base(champion).Count, champion);
        }

        [Test]
        public void QuietTurnPlaysTheTwoSocleLayers()
        {
            var plan = new LivePlan("rasp");
            plan.ResetTurn(null);
            var targets = plan.Targets();
            CollectionAssert.AreEqual(new[] { "attack_quiet", "guard_quiet" }, targets.Select(t => t.Name).ToArray());
            Assert.AreEqual(LivePlan.SocleGain, targets[0].Gain, 1e-9);
        }

        [Test]
        public void PlayedCardsReplaceTheSocleAndScaleTheMix()
        {
            var plan = new LivePlan("rasp");
            plan.ResetTurn("gravy");
            plan.PlayCard(CardType.Attack, loud: true, "hit");
            plan.PlayCard(CardType.Trick, loud: false, "x");
            var targets = plan.Targets();
            CollectionAssert.AreEqual(new[] { "attack_loud", "guard_quiet", "trick_quiet", "gravy" }, targets.Select(t => t.Name).ToArray());
            double scale = 1.0 / System.Math.Sqrt(3);
            Assert.AreEqual(LivePlan.LoudGain * scale, targets[0].Gain, 1e-9);
            Assert.AreEqual(LivePlan.SocleGain, targets[1].Gain, 1e-9);
            Assert.AreEqual(LivePlan.GravyGain * scale, targets[3].Gain, 1e-9);
        }

        [Test]
        public void SparseLeavesOutTheBaseAttackLayerUnlessPlayed()
        {
            var plan = new LivePlan("keena");
            plan.ResetTurn(null);
            CollectionAssert.AreEqual(new[] { "keena_guard" }, plan.Targets(sparse: true).Select(t => t.Name).ToArray());
            plan.PlayCard(CardType.Attack, loud: false, "x");
            Assert.IsTrue(plan.Targets(sparse: true).Any(t => t.Name == "keena_attack"));
        }

        [Test]
        public void AllyCardSetsTheAllyLayerAndNewTurnResetsPlays()
        {
            var plan = new LivePlan("lathe");
            plan.ResetTurn(null);
            plan.PlayCard(CardType.Ally, false, "fen");
            plan.PlayCard(CardType.Anthem, false, "x");
            Assert.IsTrue(plan.Targets().Any(t => t.Name == "lathe_fen"));
            plan.ResetTurn("fen");
            CollectionAssert.AreEqual(new[] { "lathe_attack", "lathe_guard", "lathe_fen" }, plan.Targets().Select(t => t.Name).ToArray());
        }
    }
}
