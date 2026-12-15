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
        public void TheConstantsOfTheRule()
        {
            Assert.AreEqual(0.25, LivePlan.StartGain);
            Assert.AreEqual(0.5, LivePlan.AgedFactor);
            Assert.AreEqual(0.5, LivePlan.CutMasterGain);
            Assert.AreEqual(BandGrid.BeatSeconds, BandGrid.FadeSeconds, 1e-12);
            Assert.AreEqual(60.0 / 96.0, BandGrid.FadeSeconds, 1e-12);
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

        private static LivePlan Started(string champion, string ally = null)
        {
            var plan = new LivePlan(champion);
            plan.StartTurn(ally);
            return plan;
        }

        private static double GainOf(LivePlan plan, string name) => plan.Targets().First(t => t.Name == name).Gain;

        [Test]
        public void ACombatStartsOnTheLoneGuardLayerAtAQuarter()
        {
            var targets = Started("rasp").Targets();
            Assert.AreEqual(1, targets.Count);
            Assert.AreEqual("guard_quiet", targets[0].Name);
            Assert.AreEqual(0.25, targets[0].Gain, 1e-12);
            Assert.AreEqual("keena_guard", Started("keena").Targets()[0].Name);
        }

        [Test]
        public void TheAllyJoinsTheLoneGuardAtItsOwnGain()
        {
            var targets = Started("rasp", "gravy").Targets();
            CollectionAssert.AreEqual(new[] { "guard_quiet", "gravy" }, targets.Select(t => t.Name).ToArray());
            Assert.AreEqual(LivePlan.GravyGain, targets[1].Gain, 1e-12);
        }

        [Test]
        public void TheFirstCardRemovesTheBaseGuardAndPlaysAtFullGain()
        {
            var plan = Started("rasp");
            plan.PlayCard(CardType.Attack, loud: false, "hit");
            var targets = plan.Targets();
            CollectionAssert.AreEqual(new[] { "attack_quiet" }, targets.Select(t => t.Name).ToArray());
            Assert.AreEqual(1.0, targets[0].Gain, 1e-12);
        }

        [Test]
        public void LayersAccumulateWithoutTheSquareRootScale()
        {
            var plan = Started("rasp", "nightjar");
            plan.PlayCard(CardType.Attack, loud: true, "hit");
            plan.PlayCard(CardType.Trick, loud: false, "x");
            plan.PlayCard(CardType.Anthem, loud: false, "y");
            var targets = plan.Targets();
            CollectionAssert.AreEqual(new[] { "attack_loud", "trick_quiet", "anthem_quiet", "nightjar" }, targets.Select(t => t.Name).ToArray());
            Assert.AreEqual(LivePlan.LoudGain, targets[0].Gain, 1e-12);
            Assert.AreEqual(1.0, targets[1].Gain, 1e-12);
            Assert.AreEqual(1.0, targets[2].Gain, 1e-12);
            Assert.AreEqual(1.0, targets[3].Gain, 1e-12);
        }

        [Test]
        public void TheNextTurnTakesEarlierLayersToHalfGainAndKeepsTheAlly()
        {
            var plan = Started("rasp", "gravy");
            plan.PlayCard(CardType.Attack, loud: true, "hit");
            plan.PlayCard(CardType.Trick, loud: false, "x");
            plan.StartTurn("gravy");
            Assert.AreEqual(LivePlan.LoudGain * 0.5, GainOf(plan, "attack_loud"), 1e-12);
            Assert.AreEqual(0.5, GainOf(plan, "trick_quiet"), 1e-12);
            Assert.AreEqual(LivePlan.GravyGain, GainOf(plan, "gravy"), 1e-12);
        }

        [Test]
        public void LayersStayForTheWholeCombatAndAreHalvedOnlyOnce()
        {
            var plan = Started("rasp");
            plan.PlayCard(CardType.Guard, loud: false, "x");
            for (int turn = 0; turn < 5; turn++) plan.StartTurn(null);
            var targets = plan.Targets();
            CollectionAssert.AreEqual(new[] { "guard_quiet" }, targets.Select(t => t.Name).ToArray());
            Assert.AreEqual(0.5, targets[0].Gain, 1e-12);
        }

        [Test]
        public void ReplayingATypeInTheNewTurnTakesItsLayerBackToFullGain()
        {
            var plan = Started("rasp");
            plan.PlayCard(CardType.Attack, loud: false, "hit");
            plan.PlayCard(CardType.Guard, loud: false, "x");
            plan.StartTurn(null);
            plan.PlayCard(CardType.Attack, loud: false, "hit");
            Assert.AreEqual(1.0, GainOf(plan, "attack_quiet"), 1e-12);
            Assert.AreEqual(0.5, GainOf(plan, "guard_quiet"), 1e-12);
        }

        [Test]
        public void ALoudThenAQuietCardInTheSameTurnStaysLoudButTheLatestTurnWins()
        {
            var plan = Started("rasp");
            plan.PlayCard(CardType.Attack, loud: true, "hit");
            plan.PlayCard(CardType.Attack, loud: false, "hit");
            CollectionAssert.AreEqual(new[] { "attack_loud" }, plan.Targets().Select(t => t.Name).ToArray());
            plan.StartTurn(null);
            plan.PlayCard(CardType.Attack, loud: false, "hit");
            CollectionAssert.AreEqual(new[] { "attack_quiet" }, plan.Targets().Select(t => t.Name).ToArray());
            Assert.AreEqual(1.0, GainOf(plan, "attack_quiet"), 1e-12);
        }

        [Test]
        public void AllyCardSetsTheAllyLayerAndNewTurnTakesTheAllyOnStage()
        {
            var plan = Started("lathe");
            plan.PlayCard(CardType.Ally, false, "fen");
            plan.PlayCard(CardType.Anthem, false, "x");
            Assert.IsTrue(plan.Targets().Any(t => t.Name == "lathe_fen"));
            plan.StartTurn("dorsey");
            CollectionAssert.AreEqual(new[] { "lathe_anthem", "lathe_dorsey" }, plan.Targets().Select(t => t.Name).ToArray());
        }

        [Test]
        public void StatusCardsChangeNothing()
        {
            var plan = Started("rasp");
            plan.PlayCard(CardType.Status, false, "daze");
            CollectionAssert.AreEqual(new[] { "guard_quiet" }, plan.Targets().Select(t => t.Name).ToArray());
        }

        [Test]
        public void TheCeilingScalesTheMixOnlyAboveTheLimit()
        {
            Assert.AreEqual(1.0, LivePlan.CeilingScale(LivePlan.MixCeiling));
            Assert.AreEqual(0.5, LivePlan.CeilingScale(LivePlan.MixCeiling * 2), 1e-12);
        }
    }
}
