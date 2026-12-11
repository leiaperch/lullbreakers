using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Traduction de la part moteur de proto/test/bodge.test.js et bodgeSmash.test.js (sans les tests de Run, de voix, d'interface ni de journal).</summary>
    public class BodgeTests
    {
        private const int Pad = 40;
        private const int PlayerVoice = 500;
        private const int SmashFloor = 5;
        private const string Hound = "Leashed Hound";

        private static readonly EnemySpec[] OneHound = { new EnemySpec("leashedHound", Big) };
        private static readonly EnemySpec[] TwoHounds = { new EnemySpec("leashedHound", Big), new EnemySpec("leashedHound", Big) };

        private static readonly string[] BodgeIds =
        {
            "icebox", "spareParts", "hoodDrum", "downstrokes", "ductTape", "junkWall", "safetyPin", "tinSweets", "pogo",
            "bustedAmp", "dumpsterDive", "snappedString", "workbench", "twoMinutesFlat", "scrapyardBop", "towChain",
            "patchJob", "startAgain", "garageShow", "threeChords", "rebuiltFromNothing", "faster", "rattle", "oldGasket", "scrap",
        };

        /// <summary>L'ordre du deck est l'ordre de pioche : les cinq premières cartes forment la main de départ.</summary>
        private static Combat Bodge(string[] deck, EnemySpec[] enemies = null, int? runDeckSize = null, string[] smashedBefore = null)
        {
            var full = deck.Select(id => new DeckCard(id)).ToList();
            while (full.Count < Pad) full.Add("cover");
            return new Combat(new CombatOptions
            {
                Rng = new Rng(1), Deck = full, Enemies = enemies ?? OneHound, Voice = PlayerVoice, MaxVoice = PlayerVoice,
                ShuffleDeck = false, Champion = "bodge", RunDeckSize = runDeckSize, SmashedBefore = smashedBefore ?? new string[0],
            });
        }

        private static string[] Deck(params string[] ids) => ids;

        private static int Champ(Combat c, string key) => Convert.ToInt32(c.Snapshot().Champion[key]);

        private static int Brace(Combat c) => c.Snapshot().Player.Brace;

        private static int Beats(Combat c) => c.Snapshot().Player.Beats;

        private static int HandSize(Combat c) => c.Snapshot().Hand.Count;

        private static string[] HandIds(Combat c) => c.Snapshot().Hand.Select(x => x.Id).ToArray();

        private static int Dealt(Combat c, string name = Hound) => Big - VoiceOf(c, name);

        private static List<GameEvent> Types(IEnumerable<GameEvent> events, string type) => events.Where(e => e.Type == type).ToList();

        private static ActionResult Choose(Combat c, string id)
        {
            var card = c.Snapshot().Choice.Cards.FirstOrDefault(x => x.Id == id);
            Assert.IsNotNull(card, $"{id} is not a possible choice");
            return c.Choose(card.Uid);
        }

        private static ChampionDef BodgeDef() => Lullbreakers.Engine.Cards.ChampionOf("bodge");

        // ---- définition ------------------------------------------------------

        [Test]
        public void DeckRewardPoolCardIdsAndScrapOutOfThePool()
        {
            var def = BodgeDef();
            Assert.AreEqual("bodge", def.Id);
            Assert.AreEqual("Bodge", def.Name);
            Assert.AreEqual("he", def.Pronoun);
            int Count(string id) => def.StarterDeck.Count(x => x == id);
            Assert.AreEqual(
                new[] { 1, 1, 2, 1, 1, 1, 1, 1, 1 },
                new[] { "hit", "cover", "icebox", "spareParts", "ductTape", "hoodDrum", "junkWall", "safetyPin", "downstrokes" }.Select(Count).ToArray());
            Assert.AreEqual(10, def.StarterDeck.Count);
            Assert.AreEqual(BodgeIds.Concat(new[] { "carStereoTape" }).ToArray(), def.Cards.Select(d => d.Id).ToArray());
            Assert.AreEqual(22, def.RewardPool.Count);
            foreach (var id in new[] { "icebox", "spareParts", "scrap" }) Assert.IsFalse(def.RewardPool.Contains(id));
            int Rarities(Rarity r) => def.RewardPool.Count(id => Lullbreakers.Engine.Cards.ById[id].Rarity == r);
            Assert.AreEqual(new[] { 10, 8, 4 }, new[] { Rarities(Rarity.Common), Rarities(Rarity.Uncommon), Rarities(Rarity.Rare) });
            Assert.AreEqual(Rarity.Token, Lullbreakers.Engine.Cards.ById["scrap"].Rarity);
            Assert.AreEqual(8, Lullbreakers.Engine.Cards.ById["rattle"].AllyVoice);
            Assert.AreEqual(14, Lullbreakers.Engine.Cards.ById["oldGasket"].AllyVoice);
            Assert.AreEqual("Gain 5 Brace. Smash a card in your hand, then gain 8 Brace.", Lullbreakers.Engine.Cards.ById["patchJob"].Text);
        }

        [Test]
        public void TheSnapshotNamesBodgeWithItsCounters()
        {
            var view = Bodge(Deck("hit")).Snapshot().Champion;
            Assert.AreEqual("bodge", view["id"]);
            Assert.AreEqual(0, view["playedThisTurn"]);
            Assert.AreEqual(0, view["scraps"]);
            Assert.AreEqual(0, view["smashedThisFight"]);
            Assert.AreEqual(Pad, view["deckSize"]);
            Assert.AreEqual(SmashFloor, view["floor"]);
        }

        // ---- cartes ----------------------------------------------------------

        [Test]
        public void ScrapCostsNothingDeals3BurnsIsTemporaryAndNotInTheDeck()
        {
            var c = Bodge(Deck("spareParts"));
            Play(c, "spareParts");
            var scrap = HandCard(c, "scrap");
            Assert.AreEqual("x1", scrap.Uid);
            Assert.IsTrue(scrap.Temp);
            Assert.AreEqual(0, scrap.Cost);
            Assert.AreEqual(1, Champ(c, "scraps"));
            var result = Play(c, "scrap");
            Assert.AreEqual(3, Dealt(c));
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
            Assert.AreEqual(1, c.Snapshot().Piles.Discard);
            Assert.AreEqual(0, Types(result.Events, "smash").Count);
            Assert.AreEqual(0, c.Smashed.Count);
        }

        [Test]
        public void IceboxDeals2PlusTwoPerOtherCardPlayedThisTurn()
        {
            var alone = Bodge(Deck("icebox"));
            Play(alone, "icebox");
            Assert.AreEqual(2, Dealt(alone));
            var after = Bodge(Deck("ductTape", "ductTape", "icebox"));
            Play(after, "ductTape");
            Play(after, "ductTape");
            Play(after, "icebox");
            Assert.AreEqual(6, Dealt(after));
        }

        [Test]
        public void SparePartsIsFreeAddsAScrapAndEmitsTheScrapEvent()
        {
            var c = Bodge(Deck("spareParts"));
            var result = Play(c, "spareParts");
            Assert.AreEqual(4, Beats(c));
            Assert.AreEqual(5, HandSize(c));
            Assert.AreEqual(new[] { false }, Types(result.Events, "scrap").Select(e => e.Get<bool>("toDiscard")).ToArray());
        }

        [Test]
        public void HoodDrumDeals3AndDrawsAfterTwoOtherCardsWerePlayed()
        {
            var late = Bodge(Deck("ductTape", "ductTape", "hoodDrum"));
            Play(late, "ductTape");
            Play(late, "ductTape");
            Play(late, "hoodDrum");
            Assert.AreEqual(3, Dealt(late));
            Assert.AreEqual(3, HandSize(late));
            var early = Bodge(Deck("ductTape", "hoodDrum"));
            Play(early, "ductTape");
            Play(early, "hoodDrum");
            Assert.AreEqual(3, HandSize(early));
        }

        [Test]
        public void DownstrokesDeals2ThreeTimes()
        {
            var c = Bodge(Deck("downstrokes"));
            var result = Play(c, "downstrokes");
            Assert.AreEqual(new[] { 2, 2, 2 }, Types(result.Events, "damage").Select(e => e.Get<int>("amount")).ToArray());
            Assert.AreEqual(6, Dealt(c));
        }

        [Test]
        public void DuctTapeJunkWallAndBustedAmpGiveBraceAndJunkWallAddsAScrap()
        {
            var c = Bodge(Deck("ductTape", "junkWall", "bustedAmp"));
            Play(c, "ductTape");
            Assert.AreEqual(3, Brace(c));
            Play(c, "junkWall");
            Assert.AreEqual(7, Brace(c));
            Assert.AreEqual(1, Champ(c, "scraps"));
            Play(c, "bustedAmp");
            Assert.AreEqual(7 + 5 + 2, Brace(c));
        }

        [Test]
        public void SafetyPinTinSweetsAndSnappedStringHaveTheirEffectThenSmash()
        {
            var c = Bodge(Deck("safetyPin", "tinSweets", "snappedString"));
            Play(c, "safetyPin");
            Assert.AreEqual(6, Brace(c));
            Play(c, "tinSweets");
            Assert.AreEqual(6, Beats(c));
            Play(c, "snappedString");
            Assert.AreEqual(12, Dealt(c));
            Assert.AreEqual(3, Champ(c, "smashedThisFight"));
            Assert.AreEqual(3, c.Smashed.Count);
            Assert.AreEqual(3, c.Snapshot().Piles.Burn);
            Assert.AreEqual(0, c.Snapshot().Piles.Discard);
        }

        [Test]
        public void PogoDeals2ToAllEnemies()
        {
            var c = Bodge(Deck("pogo"), TwoHounds);
            Play(c, "pogo");
            Assert.AreEqual(new[] { 2, 2 }, c.Snapshot().Enemies.Select(e => Big - e.Voice).ToArray());
        }

        [Test]
        public void DumpsterDiveAddsTwoScraps()
        {
            var c = Bodge(Deck("dumpsterDive"));
            Play(c, "dumpsterDive");
            Assert.AreEqual(2, Champ(c, "scraps"));
        }

        [Test]
        public void WorkbenchAddsTwoScrapsPerCopyAtEachSmash()
        {
            var c = Bodge(Deck("workbench", "workbench", "safetyPin", "safetyPin"));
            Play(c, "workbench");
            Play(c, "workbench");
            Play(c, "safetyPin");
            Assert.AreEqual(4, Champ(c, "scraps"));
            Play(c, "safetyPin");
            Assert.AreEqual(8, Champ(c, "scraps"));
        }

        [Test]
        public void TwoMinutesFlatGivesOneBeatPerCopyOnThe4thCardOnce()
        {
            var c = Bodge(Deck("twoMinutesFlat", "ductTape", "ductTape", "ductTape", "ductTape"));
            Play(c, "twoMinutesFlat");
            Play(c, "ductTape");
            Play(c, "ductTape");
            Assert.AreEqual(3, Beats(c));
            Play(c, "ductTape");
            Assert.AreEqual(4, Beats(c));
            Play(c, "ductTape");
            Assert.AreEqual(4, Beats(c));
        }

        [Test]
        public void TwoMinutesFlatBonusOfEachCopyComesOnThe4thCard()
        {
            var c = Bodge(Deck("twoMinutesFlat", "twoMinutesFlat", "ductTape", "ductTape"));
            Play(c, "twoMinutesFlat");
            Play(c, "twoMinutesFlat");
            Play(c, "ductTape");
            Assert.AreEqual(2, Beats(c));
            var events = Play(c, "ductTape").Events;
            Assert.AreEqual(4, Beats(c));
            Assert.AreEqual("Two Minutes Flat: 2 Beats", Types(events, "anthem")[0].Text);
        }

        [Test]
        public void ScrapyardBopBurnsEveryScrapAndHitsAllEnemiesFiveTimesEachInOneAreaHit()
        {
            var c = Bodge(Deck("spareParts", "spareParts", "scrapyardBop"), TwoHounds);
            Play(c, "spareParts");
            Play(c, "spareParts");
            var result = Play(c, "scrapyardBop");
            Assert.AreEqual(new[] { 10, 10 }, c.Snapshot().Enemies.Select(e => Big - e.Voice).ToArray());
            Assert.AreEqual(2, Types(result.Events, "damage").Count);
            Assert.AreEqual(0, Champ(c, "scraps"));
            Assert.AreEqual(2, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void ScrapyardBopWithNoScrapDealsNothing()
        {
            var c = Bodge(Deck("scrapyardBop"));
            var result = Play(c, "scrapyardBop", c.Snapshot().Enemies[0].Uid);
            Assert.AreEqual(0, Types(result.Events, "damage").Count);
        }

        [Test]
        public void TowChainDeals6AndFetchesARandomDiscardedCardOrNothing()
        {
            var empty = Bodge(Deck("towChain"));
            Play(empty, "towChain");
            Assert.AreEqual(6, Dealt(empty));
            Assert.AreEqual(4, HandSize(empty));
            var c = Bodge(Deck("ductTape", "towChain"));
            Play(c, "ductTape");
            Play(c, "towChain");
            Assert.AreEqual(4, HandSize(c));
            Assert.AreEqual(1, c.Snapshot().Piles.Discard);
            Assert.IsTrue(HandIds(c).Contains("ductTape"));
        }

        [Test]
        public void PatchJobGives5BraceSmashesAHandCardThenGives8More()
        {
            var c = Bodge(Deck("patchJob", "ductTape"));
            var opened = Play(c, "patchJob");
            Assert.AreEqual("choosing", c.State);
            Assert.AreEqual(5, Brace(c));
            Assert.AreEqual("smashHand", c.Snapshot().Choice.Kind);
            Assert.AreEqual(1, Types(opened.Events, "choice").Count);
            var result = Choose(c, "ductTape");
            Assert.AreEqual(13, Brace(c));
            Assert.AreEqual("player", c.State);
            Assert.AreEqual(1, c.Smashed.Count);
            Assert.AreEqual(1, Types(result.Events, "smash").Count);
            Assert.AreEqual(1, c.Snapshot().Piles.Discard);
        }

        [Test]
        public void PatchJobWithAnEmptyHandSkipsTheChoiceAndGivesOnlyTheFirstBrace()
        {
            var c = Bodge(Deck("patchJob", "ductTape", "ductTape", "ductTape", "ductTape"));
            for (int i = 0; i < 4; i++) Play(c, "ductTape");
            var result = Play(c, "patchJob");
            Assert.AreEqual("player", c.State);
            Assert.AreEqual(12 + 5, Brace(c));
            Assert.AreEqual(1, Types(result.Events, "choiceSkipped").Count);
        }

        [Test]
        public void PatchJobSmashingAScrapCountsAsASmashButRemovesNothingFromTheDeck()
        {
            var c = Bodge(Deck("workbench", "spareParts", "patchJob"));
            Play(c, "workbench");
            Play(c, "spareParts");
            Play(c, "patchJob");
            Choose(c, "scrap");
            Assert.AreEqual(0, c.Smashed.Count);
            Assert.AreEqual(2, Champ(c, "scraps"));
            Assert.AreEqual(13, Brace(c));
        }

        [Test]
        public void StartAgainShufflesTheDiscardIntoTheDrawPileThenDrawsTwo()
        {
            var c = Bodge(Deck("ductTape", "ductTape", "startAgain"));
            Play(c, "ductTape");
            Play(c, "ductTape");
            var before = c.Snapshot().Piles;
            Assert.AreEqual(2, before.Discard);
            Play(c, "startAgain");
            var after = c.Snapshot();
            Assert.AreEqual(1, after.Piles.Discard);
            Assert.AreEqual(2 + 2, after.Hand.Count);
            Assert.AreEqual(before.Draw + 2 - 2, after.Piles.Draw);
        }

        [Test]
        public void GarageShowDeals4ForEachCardPlayedThisTurn()
        {
            var c = Bodge(Deck("ductTape", "ductTape", "ductTape", "garageShow"));
            for (int i = 0; i < 3; i++) Play(c, "ductTape");
            Play(c, "garageShow");
            Assert.AreEqual(12, Dealt(c));
        }

        [Test]
        public void ThreeChordsAddsAScrapPerCopyAtEachTurnStartAndScrapsDeal3MorePerCopy()
        {
            var c = Bodge(Deck("threeChords", "threeChords"));
            Play(c, "threeChords");
            Play(c, "threeChords");
            Assert.AreEqual(0, Champ(c, "scraps"));
            Cycle(c);
            Assert.AreEqual(2, Champ(c, "scraps"));
            Play(c, "scrap");
            Assert.AreEqual(9, Dealt(c));
        }

        [Test]
        public void RebuiltFromNothingAddsATemporaryCopyOfEachSmashedCardEarlierFightsFirstThenBurns()
        {
            var c = Bodge(Deck("safetyPin", "rebuiltFromNothing"), smashedBefore: new[] { "snappedString", "tinSweets" });
            Play(c, "safetyPin");
            Play(c, "rebuiltFromNothing");
            var copies = c.Snapshot().Hand.Where(x => x.Temp).ToList();
            Assert.AreEqual(new[] { "snappedString", "tinSweets", "safetyPin" }, copies.Select(x => x.Id).ToArray());
            Assert.IsTrue(copies.All(x => x.Uid.StartsWith("x")));
            Assert.AreEqual(2, c.Snapshot().Piles.Burn);
            Assert.AreEqual(0, c.Snapshot().Piles.Discard);
        }

        [Test]
        public void RebuiltFromNothingStopsWhenTheHandIsFull()
        {
            var c = Bodge(Deck("rebuiltFromNothing"), smashedBefore: Repeat("ductTape", 12));
            Play(c, "rebuiltFromNothing");
            Assert.AreEqual(10, HandSize(c));
        }

        [Test]
        public void CreatedCardsGoToTheDiscardPileWithALogLineWhenTheHandIsFull()
        {
            var c = Bodge(Deck("rebuiltFromNothing", "dumpsterDive"), smashedBefore: Repeat("ductTape", 12));
            Play(c, "rebuiltFromNothing");
            var result = Play(c, "dumpsterDive");
            Assert.AreEqual(10, HandSize(c));
            Assert.AreEqual(new[] { false, true }, Types(result.Events, "scrap").Select(e => e.Get<bool>("toDiscard")).ToArray());
            var full = Types(result.Events, "created").First(e => e.Get<bool>("toDiscard"));
            Assert.AreEqual("Hand full: Scrap goes to the discard pile", full.Text);
            Assert.IsTrue(c.Pile("discard").Any(x => x.Id == "scrap"));
        }

        // ---- alliés ----------------------------------------------------------

        [Test]
        public void RattleDeals1ForEachZeroCostCardPlayedAndNoOtherCard()
        {
            var c = Bodge(Deck("rattle", "ductTape", "ductTape", "hit"));
            Play(c, "rattle");
            Assert.AreEqual(0, Dealt(c));
            Play(c, "ductTape");
            Play(c, "ductTape");
            Assert.AreEqual(2, Dealt(c));
            Play(c, "hit");
            Assert.AreEqual(2 + 6, Dealt(c));
        }

        [Test]
        public void OldGasketBringsBackATemporaryCopyThatBurnsWithoutBreaking()
        {
            var c = Bodge(Deck("oldGasket", "safetyPin"));
            Play(c, "oldGasket");
            var result = Play(c, "safetyPin");
            Assert.AreEqual(1, Types(result.Events, "smash").Count);
            var copy = HandCard(c, "safetyPin");
            Assert.IsTrue(copy.Temp);
            var copyResult = c.PlayCard(copy.Uid);
            Assert.AreEqual(0, Types(copyResult.Events, "smash").Count);
            Assert.AreEqual(12, Brace(c));
            Assert.AreEqual(1, c.Smashed.Count);
            Assert.AreEqual(2, c.Snapshot().Piles.Burn);
            Assert.IsNull(HandCard(c, "safetyPin"));
        }

        // ---- Smash -----------------------------------------------------------

        [Test]
        public void SmashBurnsTheCardJoinsSmashedAndLogsTheSmashEvent()
        {
            var c = Bodge(Deck("safetyPin"));
            string uid = HandCard(c, "safetyPin").Uid;
            var result = Play(c, "safetyPin");
            Assert.AreEqual(new[] { uid }, c.Smashed.ToArray());
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
            Assert.AreEqual(0, c.Snapshot().Piles.Discard);
            var smash = Types(result.Events, "smash")[0];
            Assert.AreEqual(("safetyPin", uid, false), (smash.Get<string>("cardId"), smash.Get<string>("uid"), smash.Get<bool>("floor")));
            Assert.AreEqual(Pad - 1, Champ(c, "deckSize"));
        }

        [Test]
        public void SmashFloorKeepsTheDeckAtFiveAndTheLogSaysSo()
        {
            var c = Bodge(Deck("safetyPin", "safetyPin", "safetyPin"), runDeckSize: SmashFloor + 2);
            var first = Play(c, "safetyPin");
            Assert.IsFalse(Types(first.Events, "smash")[0].Get<bool>("floor"));
            Assert.AreEqual(SmashFloor + 1, Champ(c, "deckSize"));
            var second = Play(c, "safetyPin");
            var third = Play(c, "safetyPin");
            Assert.IsFalse(Types(second.Events, "smash")[0].Get<bool>("floor"));
            Assert.AreEqual(SmashFloor, Champ(c, "deckSize"));
            var floor = Types(third.Events, "smash")[0];
            Assert.IsTrue(floor.Get<bool>("floor"));
            Assert.AreEqual("deck at 5 cards, Safety Pin burns instead", floor.Text);
            Assert.AreEqual(2, c.Smashed.Count);
            Assert.AreEqual(3, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void SmashFloorCountsTheCardsBrokenInEarlierFightsThroughRunDeckSize()
        {
            var c = Bodge(Deck("snappedString"), runDeckSize: SmashFloor);
            var result = Play(c, "snappedString");
            Assert.IsTrue(Types(result.Events, "smash")[0].Get<bool>("floor"));
            Assert.AreEqual(0, c.Smashed.Count);
            Assert.AreEqual(12, Dealt(c));
        }

        [Test]
        public void ASmashAtTheFloorStillTriggersWorkbench()
        {
            var c = Bodge(Deck("workbench", "safetyPin"), runDeckSize: SmashFloor);
            Play(c, "workbench");
            Play(c, "safetyPin");
            Assert.AreEqual(2, Champ(c, "scraps"));
            Assert.AreEqual(0, c.Smashed.Count);
        }

        [Test]
        public void ATemporaryCopyOfASmashCardBurnsAndNeverBreaks()
        {
            var c = Bodge(Deck("rebuiltFromNothing"), smashedBefore: new[] { "tinSweets" });
            Play(c, "rebuiltFromNothing");
            var copy = HandCard(c, "tinSweets");
            Assert.IsTrue(copy.Temp);
            var result = c.PlayCard(copy.Uid);
            Assert.AreEqual(0, Types(result.Events, "smash").Count);
            Assert.AreEqual(3 + 2, Beats(c));
            Assert.AreEqual(0, c.Smashed.Count);
            Assert.AreEqual(2, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void SmashedBeforeIsNotMutatedByTheFightAndFeedsRebuiltFromNothing()
        {
            var before = new[] { "safetyPin" };
            var c = Bodge(Deck("rebuiltFromNothing"), smashedBefore: before);
            Play(c, "rebuiltFromNothing");
            Assert.AreEqual(new[] { "safetyPin" }, before);
            Assert.AreEqual(5, HandSize(c));
        }

        // ---- Faster! ---------------------------------------------------------

        [Test]
        public void FasterPlaysThe4thCardTwiceWithNoCostOnTheSameEnemy()
        {
            var c = Bodge(Deck("faster", "ductTape", "ductTape", "ductTape", "ductTape"));
            Play(c, "faster");
            Play(c, "ductTape");
            Play(c, "ductTape");
            int before = Beats(c);
            var fourth = Play(c, "ductTape");
            Assert.AreEqual(1, Types(fourth.Events, "replay").Count);
            Assert.AreEqual(3 * 3 + 3, Brace(c));
            Assert.AreEqual(before, Beats(c));
            var fifth = Play(c, "ductTape");
            Assert.AreEqual(0, Types(fifth.Events, "replay").Count);
            Assert.AreEqual(3 * 3 + 3 + 3, Brace(c));
        }

        [Test]
        public void FasterReplaysThe4thAnd8thCardsAndAScrapReplayHitsTheSameTarget()
        {
            var c = Bodge(Deck("faster", "spareParts", "spareParts", "spareParts", "spareParts"),
                new[] { new EnemySpec("leashedHound", Big), new EnemySpec("patrolRecruit", Big) });
            string second = c.Snapshot().Enemies[1].Uid;
            var replays = new List<GameEvent>();
            foreach (var id in new[] { "faster", "spareParts", "spareParts", "spareParts", "spareParts", "scrap", "scrap", "scrap" })
                replays.AddRange(Types(Play(c, id, second).Events, "replay"));
            Assert.AreEqual(2, replays.Count);
            Assert.AreEqual(8, Champ(c, "playedThisTurn"));
            Assert.AreEqual(3 * 4, Big - c.Snapshot().Enemies[1].Voice);
            Assert.AreEqual(0, Big - c.Snapshot().Enemies[0].Voice);
        }

        [Test]
        public void FasterSeveralCopiesReplayOnlyOnceMore()
        {
            var c = Bodge(Deck("faster", "faster", "ductTape", "ductTape", "ductTape"));
            Play(c, "faster");
            Play(c, "faster");
            Play(c, "ductTape");
            var result = Play(c, "ductTape");
            Assert.AreEqual(1, Types(result.Events, "replay").Count);
            Assert.AreEqual(3 + 3 + 3, Brace(c));
        }

        [Test]
        public void FasterDoesNotReplayACardThatOpensAChoice()
        {
            var c = Bodge(Deck("faster", "ductTape", "ductTape", "patchJob", "ductTape"));
            Play(c, "faster");
            Play(c, "ductTape");
            Play(c, "ductTape");
            var opened = Play(c, "patchJob");
            Assert.AreEqual(0, Types(opened.Events, "replay").Count);
            Assert.AreEqual("choosing", c.State);
            var done = Choose(c, "ductTape");
            Assert.AreEqual(0, Types(done.Events, "replay").Count);
            Assert.AreEqual(3 + 3 + 5 + 8, Brace(c));
        }

        [Test]
        public void AReplayCountsForNothingNotTheTurnNotTwoMinutesFlatNotRattleAndSmashAppliesOnce()
        {
            var c = Bodge(Deck("twoMinutesFlat", "faster", "ductTape", "ductTape", "safetyPin"));
            Play(c, "twoMinutesFlat");
            Play(c, "faster");
            Play(c, "ductTape");
            Play(c, "ductTape");
            Assert.AreEqual(3, Beats(c));
            Assert.AreEqual(4, Champ(c, "playedThisTurn"));
            var pin = Play(c, "safetyPin");
            Assert.AreEqual(5, Champ(c, "playedThisTurn"));
            Assert.AreEqual(3, Beats(c));
            Assert.AreEqual(0, Types(pin.Events, "replay").Count);
            Assert.AreEqual(1, c.Smashed.Count);
        }

        [Test]
        public void FasterReplayingASmashCardBreaksItOnce()
        {
            var c = Bodge(Deck("faster", "ductTape", "ductTape", "safetyPin"));
            Play(c, "faster");
            Play(c, "ductTape");
            Play(c, "ductTape");
            var result = Play(c, "safetyPin");
            Assert.AreEqual(1, Types(result.Events, "replay").Count);
            Assert.AreEqual(3 + 3 + 6 + 6, Brace(c));
            Assert.AreEqual(1, Types(result.Events, "smash").Count);
            Assert.AreEqual(1, c.Smashed.Count);
        }

        [Test]
        public void RattleDoesNotReactToAReplayedCard()
        {
            var c = Bodge(Deck("rattle", "faster", "ductTape", "ductTape", "ductTape"));
            Play(c, "rattle");
            Play(c, "faster");
            Play(c, "ductTape");
            Play(c, "ductTape");
            Play(c, "ductTape");
            Assert.AreEqual(3, Dealt(c));
        }
    }
}
