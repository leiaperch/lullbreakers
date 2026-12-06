using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>
    /// Part moteur de proto/test/pileMoves.test.js : ce que le moteur expose des mouvements de piles (compteurs de Snapshot().Piles,
    /// événements play, discard, burn, return, reshuffle, static, eviction, seize, machineOut).
    /// planMoves, pileSteps, netChange, residual et pileLabel appartiennent à la couche d'interface (src/ui) et n'ont pas de version C#.
    /// </summary>
    public class PileMovesTests
    {
        private const int HandSize = Constants.HandSize;
        private const int DefaultPad = 12;
        private const int KeenaPad = 5;
        private const int LathePad = 40;
        private const int LatheVoice = 500;
        private const int EvictionTestVoice = 64;
        private const int EvictionStatic = 2;
        private const int MaxSeizeTurns = 6;

        private static Combat KeenaFight(string[] deck, int pad = DefaultPad) => MakeCombat(deck, champion: "keena", pad: pad);

        private static Combat LatheCombat(string[] deck) =>
            MakeCombat(deck, new[] { new EnemySpec("leashedHound", Big) }, voice: LatheVoice, pad: LathePad, champion: "lathe");

        private static string Pick(Combat c, string id) => HandCard(c, id).Uid;

        private static PilesView Piles(Combat c) => c.Snapshot().Piles;

        /// <summary>Cartes comptées en main et dans les trois piles ; une carte jouée qui attend un choix n'est nulle part.</summary>
        private static int CardsInPlay(Combat c)
        {
            var piles = Piles(c);
            return c.Snapshot().Hand.Count + piles.Draw + piles.Discard + piles.Burn;
        }

        private static List<GameEvent> Types(IEnumerable<GameEvent> events, string type) => events.Where(e => e.Type == type).ToList();

        private static string FateOfPlay(IEnumerable<GameEvent> events) => Types(events, "play").Single().Get<string>("fate");

        private static int MachineCount(Combat c) =>
            ((List<Dictionary<string, object>>)c.Snapshot().Champion["machine"]).Count;

        [Test]
        public void TheOpeningHandIsDealtFromTheDrawPile()
        {
            var c = MakeCombat(new[] { "hit", "cover" }, pad: DefaultPad);
            var snap = c.Snapshot();
            Assert.AreEqual(HandSize, snap.Hand.Count);
            Assert.AreEqual(DefaultPad - HandSize, snap.Piles.Draw);
            Assert.AreEqual(HandSize, Types(c.OpeningEvents, "draw").Single().Get<int>("count"));
        }

        [Test]
        public void APlayedCardGoesToTheDiscardPileOrToBurnWhenItBurns()
        {
            var c = MakeCombat(new[] { "hit", "loFi", "cover", "cover", "cover" });
            var first = Play(c, "hit");
            Assert.AreEqual("discard", FateOfPlay(first.Events));
            Assert.AreEqual(1, Piles(c).Discard);
            var second = Play(c, "loFi");
            Assert.AreEqual("burn", FateOfPlay(second.Events));
            Assert.AreEqual(1, Piles(c).Burn);
            Assert.AreEqual(1, Piles(c).Discard);
        }

        [Test]
        public void AnthemsAndAlliesStayInPlayNoPileChange()
        {
            var c = MakeCombat(new[] { "nightjar", "cover", "cover", "cover", "cover" });
            var events = Play(c, "nightjar").Events;
            Assert.AreEqual("ally", FateOfPlay(events));
            Assert.AreEqual(0, Piles(c).Discard);
            Assert.AreEqual(0, Piles(c).Burn);
        }

        [Test]
        public void EndingTheTurnSweepsTheHandIntoTheDiscardPile()
        {
            var c = MakeCombat(new[] { "hit", "cover", "cover", "cover", "cover" });
            var handUids = c.Snapshot().Hand.Select(x => x.Uid).ToList();
            c.EndTurn();
            Assert.AreEqual(0, c.Snapshot().Hand.Count);
            Assert.AreEqual(handUids.Count, Piles(c).Discard);
            Assert.AreEqual(handUids.OrderBy(u => u), c.Pile("discard").Select(x => x.Uid).OrderBy(u => u));
        }

        [Test]
        public void TheNextHandAReshuffleComesFirstThenTheDrawsAndTheCountsAddUp()
        {
            var c = MakeCombat(new[] { "hit", "cover", "cover", "cover", "cover" }, pad: 0);
            c.EndTurn();
            c.EnemyPhase();
            var events = c.StartTurn().Events;
            var shuffle = Types(events, "reshuffle").Single();
            Assert.AreEqual(HandSize, shuffle.Get<int>("count"));
            Assert.Less(events.IndexOf(shuffle), events.IndexOf(Types(events, "draw").Single()));
            Assert.AreEqual(HandSize, c.Snapshot().Hand.Count);
            Assert.AreEqual(0, Piles(c).Draw);
            Assert.AreEqual(0, Piles(c).Discard);
        }

        [Test]
        public void EvictionNoticeAddsStaticToTheDiscardPileFromTheEnemyThatServedIt()
        {
            var c = MakeCombat(new[] { "hit", "hit", "cover", "cover", "cover" }, new[] { new EnemySpec("bailiff", EvictionTestVoice) });
            Play(c, "hit");
            Play(c, "hit");
            c.EndTurn();
            var added = Types(c.EnemyStep().Events, "eviction").Single();
            Assert.AreEqual(EnemyNamed(c, "The Bailiff").Uid, added.Get<string>("enemy"));
            Assert.AreEqual(EvictionStatic, added.Get<int>("count"));
            Assert.AreEqual(HandSize + EvictionStatic, Piles(c).Discard);
        }

        [Test]
        public void AStaticEventAddsItsCountToDiscardFromTheEnemyThatPlayedIt()
        {
            var c = MakeCombat(new[] { "hit", "cover", "cover", "cover", "cover" }, new[] { new EnemySpec("loudspeakerPost", 30) });
            c.EndTurn();
            var added = Types(c.EnemyStep().Events, "static").Single();
            Assert.AreEqual(EnemyNamed(c, "Loudspeaker Post").Uid, added.Get<string>("enemy"));
            Assert.AreEqual(1, added.Get<int>("count"));
            Assert.AreEqual(HandSize + 1, Piles(c).Discard);
        }

        [Test]
        public void SeizeMovesACardFromTheDiscardPileToBurn()
        {
            var c = MakeCombat(new[] { "hit", "cover", "cover", "cover", "cover" }, new[] { new EnemySpec("bailiff") });
            for (int i = 0; i < MaxSeizeTurns && EnemyNamed(c, "The Bailiff").Intent.Kind != IntentKind.Seize; i++) Cycle(c);
            c.EndTurn();
            int discardBefore = Piles(c).Discard;
            var events = c.EnemyPhase().Events;
            var seized = Types(events, "seize").Single();
            Assert.IsNotNull(seized.Get<string>("cardId"), "a card is burned");
            Assert.AreEqual(1, Types(events, "burn").Count, "Seize is one move, not two");
            Assert.AreEqual(1, Piles(c).Burn);
            Assert.AreEqual(discardBefore - 1, Piles(c).Discard);
        }

        [Test]
        public void AChoiceToDiscardThePlayedCardWaitsThenTheChosenCardGoesToDiscardAndTheCardLands()
        {
            var c = KeenaFight(new[] { "wake", "hit", "hit", "cover", "cover" });
            var played = Play(c, "wake");
            Assert.AreEqual("choosing", c.Snapshot().State);
            Assert.AreEqual("discard", FateOfPlay(played.Events));
            Assert.AreEqual(0, Piles(c).Discard, "the played card waits for the choice");
            var chosen = c.Choose(Pick(c, "hit"));
            Assert.AreEqual(1, Types(chosen.Events, "discard").Count);
            Assert.AreEqual(2, Piles(c).Discard);
        }

        [Test]
        public void BurningACardFromTheHandCountsOnceTheCardThatAskedLandsInDiscard()
        {
            var c = KeenaFight(new[] { "dryFlowers", "lastRites", "hit", "hit", "cover" });
            Play(c, "dryFlowers");
            var events = c.Choose(Pick(c, "lastRites")).Events;
            Assert.AreEqual(1, Types(events, "burn").Count);
            Assert.AreEqual(1, Piles(c).Burn);
            Assert.AreEqual(1, Piles(c).Discard);
        }

        [Test]
        public void APlayedCardWithBurnIsOneMoveItsOwnBurnEventAddsNothing()
        {
            var c = KeenaFight(new[] { "ashes", "hit", "hit", "cover", "cover" });
            var events = Play(c, "ashes").Events;
            Assert.AreEqual("burn", FateOfPlay(events));
            Assert.AreEqual(1, Piles(c).Burn);
            Assert.AreEqual(0, Piles(c).Discard);
        }

        [Test]
        public void GraveGossipReturnsABurnedCardToTheHandWhichIsNotADrawAndBurnsItself()
        {
            var c = KeenaFight(new[] { "dryFlowers", "graveGossip", "hit", "hit", "cover" });
            Play(c, "dryFlowers");
            c.Choose(Pick(c, "hit"));
            Play(c, "graveGossip");
            var choice = c.Snapshot().Choice;
            Assert.AreEqual(ChoiceKinds.ReturnBurned, choice.Kind);
            string burned = choice.Options[0];
            var events = c.Choose(burned).Events;
            var moves = events.Where(e => e.Type == "return" || e.Type == "burn").ToList();
            Assert.AreEqual(new[] { "return", "burn" }, moves.Select(e => e.Type).ToArray());
            Assert.AreEqual(burned, moves[0].Get<string>("uid"));
            Assert.AreEqual(0, Types(events, "draw").Count);
            Assert.AreEqual(1, Piles(c).Burn);
            Assert.IsTrue(c.Snapshot().Hand.Any(x => x.Uid == burned));
        }

        [Test]
        public void BurnTheLettersWithAReshuffleTheDiscardsLandFirstThenTheMixAndNoCardIsLost()
        {
            var c = KeenaFight(new[] { "burnTheLetters", "hit", "hit", "cover", "cover" }, KeenaPad);
            var events = Play(c, "burnTheLetters").Events;
            var types = events.Select(e => e.Type).ToList();
            Assert.AreEqual(KeenaPad - 1, types.Count(t => t == "discard"));
            Assert.Greater(types.IndexOf("reshuffle"), types.LastIndexOf("discard"), "the mix follows the discards");
            Assert.AreEqual(KeenaPad, CardsInPlay(c));
            Assert.AreEqual(1, Piles(c).Burn);
        }

        [Test]
        public void DirgeWithAReshuffleCountsNeverGoBelowZeroAndNoCardIsLost()
        {
            var c = KeenaFight(new[] { "dirge", "hit", "cover", "cover", "cover" }, KeenaPad);
            Play(c, "dirge");
            Assert.AreEqual(KeenaPad - 1, CardsInPlay(c), "the played card waits for the choice");
            var events = c.Choose(Pick(c, "hit")).Events;
            Assert.IsTrue(events.Any(e => e.Type == "reshuffle"));
            Assert.AreEqual(KeenaPad, CardsInPlay(c));
            Assert.GreaterOrEqual(Piles(c).Draw, 0);
        }

        [Test]
        public void ACardPlayedWithTheFateMachineLandsInNoPile()
        {
            var c = LatheCombat(new[] { "press", "cover", "cover", "cover", "cover" });
            var events = Play(c, "press").Events;
            Assert.AreEqual("machine", FateOfPlay(events));
            Assert.AreEqual(0, Piles(c).Discard);
            Assert.AreEqual(1, MachineCount(c));
        }

        [Test]
        public void AReplayMovesNoPileAndTheCardThatLeavesTheMachineAddsOneToDiscard()
        {
            var c = LatheCombat(new[] { "press", "cover", "cover", "cover", "cover" });
            Play(c, "press");
            var first = Cycle(c);
            Assert.AreEqual(0, Types(first, "machineOut").Count);
            Assert.AreEqual(1, MachineCount(c));
            var last = Cycle(c);
            Assert.AreEqual(1, Types(last, "machineOut").Count);
            Assert.AreEqual(0, MachineCount(c));
        }
    }
}
