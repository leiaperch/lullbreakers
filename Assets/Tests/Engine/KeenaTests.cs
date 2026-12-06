using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Traduction de proto/test/keena.test.js et de la partie moteur de keenaBar.test.js.</summary>
    public class KeenaTests
    {
        private const int Pad = 40;
        private const int BailiffVoice = 24;
        private const int BailiffTurnsBeforeSeize = 3;
        private const int MaxSeizeCycles = 6;
        private const string Recruit = "Patrol Recruit";
        private const string Bailiff = "The Bailiff";

        private static readonly EnemySpec[] OneRecruit = { new EnemySpec("patrolRecruit", Big) };
        private static readonly EnemySpec[] TwoRecruits = { new EnemySpec("patrolRecruit", Big), new EnemySpec("patrolRecruit", Big) };

        /// <summary>L'ordre du deck est l'ordre de pioche : les cinq premières cartes forment la main de départ.</summary>
        private static Combat Keena(string[] deck, EnemySpec[] enemies = null, uint seed = 1, int pad = Pad, Action<TrackEvent> onTrack = null) =>
            MakeCombat(deck, enemies ?? OneRecruit, seed, Big, pad, onTrack, "keena");

        private static int Voice(Combat c, string name = Recruit) => VoiceOf(c, name);

        private static List<GameEvent> Types(IEnumerable<GameEvent> events, string type) => events.Where(e => e.Type == type).ToList();

        private static int Champ(Combat c, string key) => Convert.ToInt32(c.Snapshot().Champion[key]);

        /// <summary>Répond au choix ouvert par la première carte de cet id parmi les options.</summary>
        private static ActionResult Choose(Combat c, string id)
        {
            var snap = c.Snapshot();
            var card = snap.Hand.Concat(c.Pile("burn")).FirstOrDefault(x => x.Id == id && snap.Choice.Options.Contains(x.Uid));
            Assert.IsNotNull(card, $"{id} is not a possible choice");
            return c.Choose(card.Uid);
        }

        private static string[] Deck(params string[] ids) => ids;

        private static string[] Spread(string id, int count, params string[] rest) => Repeat(id, count).Concat(rest).ToArray();

        private static void UntilSeize(Combat c)
        {
            for (int i = 0; i < MaxSeizeCycles && EnemyNamed(c, Bailiff).Intent.Kind != IntentKind.Seize; i++) Cycle(c);
            Assert.AreEqual(IntentKind.Seize, EnemyNamed(c, Bailiff).Intent.Kind);
        }

        private static Combat BailiffFight(string[] deck, int voice = Big, Action<TrackEvent> onTrack = null, int pad = Pad) =>
            MakeCombat(deck, new[] { new EnemySpec("bailiff", voice) }, 1, Big, pad, onTrack, "keena");

        // ---- définition ------------------------------------------------------

        [Test]
        public void StarterDeckRewardPoolAndUniqueCardIds()
        {
            var def = KeenaDef();
            Assert.AreEqual(2, def.StarterDeck.Count(id => id == "hit"));
            Assert.AreEqual(2, def.StarterDeck.Count(id => id == "cover"));
            Assert.IsTrue(new[] { "lastRites", "wake", "dirge", "keen", "tapeWrap", "candleJar" }.All(id => def.StarterDeck.Contains(id)));
            Assert.AreEqual(22, def.RewardPool.Count);
            int Count(Rarity rarity) => def.RewardPool.Count(id => Lullbreakers.Engine.Cards.ById[id].Rarity == rarity);
            Assert.AreEqual(new[] { 10, 8, 4 }, new[] { Count(Rarity.Common), Count(Rarity.Uncommon), Count(Rarity.Rare) });
            var all = RaspChampion.Def.RewardPool.Concat(def.RewardPool).Concat(def.StarterDeck);
            Assert.IsTrue(all.All(id => Lullbreakers.Engine.Cards.ById.ContainsKey(id)));
            Assert.AreEqual("she", def.Pronoun);
        }

        private static ChampionDef KeenaDef() => Lullbreakers.Engine.Cards.ChampionOf("keena");

        [Test]
        public void TextsMatchTheCardSheetDryFlowersReordered()
        {
            var byId = Lullbreakers.Engine.Cards.ById;
            Assert.AreEqual("Gain 3 Brace. Burn a card in your hand.", byId["dryFlowers"].Text);
            Assert.AreEqual("Deal 5 damage. Requiem: deal 9 damage to a random enemy.", byId["lastRites"].Text);
            Assert.AreEqual("Unplayable. Requiem: gain 2 Beats and draw 3 cards.", byId["mothersSong"].Text);
        }

        [Test]
        public void RaspSnapshotNamesItsChampionAndHasNoChoice()
        {
            var snap = MakeCombat(Deck("hit")).Snapshot();
            Assert.AreEqual("rasp", snap.Champion["id"]);
            Assert.IsNull(snap.Choice);
        }

        [Test]
        public void TheLogSaysKeenaNotRasp()
        {
            var c = Keena(Deck("lastRites"));
            var events = Play(c, "lastRites").Events;
            Assert.AreEqual("Keena plays Last Rites", events[0].Text);
            Assert.IsTrue(c.OpeningEvents.Any(e => e.Text == "Keena draws 5 cards"));
        }

        [Test]
        public void ChampionIdsAreCheckedAnUnknownOneIsOutOfRange()
        {
            foreach (var id in new[] { "nobody", "toString" })
            {
                Assert.Throws<ArgumentOutOfRangeException>(() => new Combat(new CombatOptions
                {
                    Rng = new Rng(1), Deck = new List<DeckCard> { "hit" }, Enemies = new[] { new EnemySpec("patrolRecruit") }, Champion = id,
                }));
            }
        }

        // ---- Discard et choix ------------------------------------------------

        [Test]
        public void LastRitesPlayedFiveDamageAndNoRequiem()
        {
            var c = Keena(Deck("lastRites"));
            var events = Play(c, "lastRites").Events;
            Assert.AreEqual(Big - 5, Voice(c));
            Assert.AreEqual(0, Types(events, "requiem").Count);
            Assert.AreEqual(0, Champ(c, "choir"));
        }

        [Test]
        public void WakeBraceThenAChoicePlayAndEndTurnAreRefusedUntilItIsAnswered()
        {
            var c = Keena(Deck("wake", "lastRites", "keen", "cover", "cover"));
            Play(c, "wake");
            var snap = c.Snapshot();
            Assert.AreEqual("choosing", snap.State);
            Assert.AreEqual(4, snap.Player.Brace);
            Assert.AreEqual("discard", snap.Choice.Kind);
            Assert.AreEqual("Choose a card to discard", snap.Choice.Prompt);
            CollectionAssert.AreEqual(snap.Hand.Select(h => h.Uid).ToList(), snap.Choice.Options.ToList());
            Assert.IsFalse(c.CanPlay(snap.Hand[0].Uid).Ok);
            Assert.IsFalse(c.PlayCard(snap.Hand[0].Uid, null).Ok);
            var refused = c.EndTurn();
            Assert.IsFalse(refused.Ok);
            Assert.AreEqual("Choose a card first", refused.Reason);
            Assert.IsFalse(c.Choose("nope").Ok);
            Assert.AreEqual("choosing", c.Snapshot().State);
        }

        [Test]
        public void ChooseDiscardsTheCardRunsItsRequiemAndReopensPlay()
        {
            var c = Keena(Deck("wake", "lastRites", "keen", "cover", "cover"));
            Play(c, "wake");
            var result = Choose(c, "lastRites");
            Assert.IsTrue(result.Ok);
            Assert.AreEqual("player", c.Snapshot().State);
            Assert.IsNull(c.Snapshot().Choice);
            Assert.AreEqual(Big - 9, Voice(c));
            Assert.AreEqual(1, Types(result.Events, "requiem").Count);
            Assert.AreEqual(1, Champ(c, "choir"));
            Assert.AreEqual(1, Champ(c, "discardsThisTurn"));
            Assert.AreEqual(2, c.Snapshot().Piles.Discard);
            Assert.IsFalse(c.Choose("x").Ok);
        }

        [Test]
        public void ChoiceModeNoCardToDiscardTheChoiceIsSkippedAndLogged()
        {
            var c = Keena(Deck("wake", "ashes", "ashes", "ashes", "ashes"));
            for (int i = 0; i < 4; i++) Play(c, "ashes");
            var events = Play(c, "wake").Events;
            Assert.AreEqual("player", c.Snapshot().State);
            Assert.IsNull(c.Snapshot().Choice);
            var skipped = Types(events, "choiceSkipped");
            Assert.AreEqual(1, skipped.Count);
            StringAssert.Contains("no card to pick", skipped[0].Text);
        }

        [Test]
        public void ChoiceModeGraveGossipWithAnEmptyBurnPileIsSkipped()
        {
            var c = Keena(Deck("graveGossip", "cover", "cover", "cover", "cover"));
            var events = Play(c, "graveGossip").Events;
            Assert.AreEqual("player", c.Snapshot().State);
            Assert.AreEqual(1, Types(events, "choiceSkipped").Count);
        }

        [Test]
        public void DirgeAsksForADiscardFirstThenDrawsACard()
        {
            var c = Keena(Deck("dirge", "keen", "cover", "cover", "cover", "lastRites"));
            Play(c, "dirge");
            Assert.AreEqual(4, c.Snapshot().Hand.Count);
            Assert.AreEqual(4, c.Snapshot().Choice.Options.Count);
            Choose(c, "keen");
            Assert.AreEqual(4, c.Snapshot().Hand.Count);
            Assert.IsNotNull(HandCard(c, "lastRites"));
            Assert.AreEqual(Big - 4, Voice(c));
            Assert.AreEqual(4, c.Snapshot().Player.Beats);
        }

        [Test]
        public void DirgeWithNothingToDiscardSkipsTheChoiceAndStillDraws()
        {
            var c = Keena(Deck("dirge", "ashes", "ashes", "ashes", "ashes", "keen"));
            for (int i = 0; i < 4; i++) Play(c, "ashes");
            Play(c, "dirge");
            Assert.AreEqual("player", c.Snapshot().State);
            CollectionAssert.AreEqual(new[] { "keen" }, c.Snapshot().Hand.Select(h => h.Id).ToList());
        }

        [Test]
        public void GossipDrawsTwoAsksForADiscard()
        {
            var c = Keena(Deck("gossip", "cover", "cover", "cover", "cover", "keen", "lastRites"));
            Play(c, "gossip");
            Assert.AreEqual(6, c.Snapshot().Hand.Count);
            Choose(c, "keen");
            Assert.AreEqual(5, c.Snapshot().Hand.Count);
            Assert.AreEqual(Big - 4, Voice(c));
        }

        // ---- cartes ----------------------------------------------------------

        [Test]
        public void KeenSevenDamagePlayedFourToARandomEnemyAsARequiemOnly()
        {
            var played = Keena(Deck("keen"));
            Play(played, "keen");
            Assert.AreEqual(Big - 7, Voice(played));
            Assert.AreEqual(0, Champ(played, "choir"));
            var lost = Keena(Deck("wake", "keen"));
            Play(lost, "wake");
            Choose(lost, "keen");
            Assert.AreEqual(Big - 4, Voice(lost));
        }

        [Test]
        public void PallbearerSevenBracePlayedSevenMoreAsARequiem()
        {
            var c = Keena(Deck("wake", "pallbearer"));
            Play(c, "pallbearer");
            Assert.AreEqual(7, c.Snapshot().Player.Brace);
            Play(c, "wake");
            Choose(c, "cover");
            Assert.AreEqual(7 + 4, c.Snapshot().Player.Brace);
            var d = Keena(Deck("wake", "pallbearer"));
            Play(d, "wake");
            Choose(d, "pallbearer");
            Assert.AreEqual(4 + 7, d.Snapshot().Player.Brace);
        }

        [Test]
        public void TapeWrapFourTwiceSixTwiceOnceACardWasDiscardedThisTurn()
        {
            var plain = Keena(Deck("tapeWrap"));
            Play(plain, "tapeWrap");
            Assert.AreEqual(Big - 8, Voice(plain));
            var boosted = Keena(Deck("wake", "tapeWrap"));
            Play(boosted, "wake");
            Choose(boosted, "cover");
            Play(boosted, "tapeWrap");
            Assert.AreEqual(Big - 12, Voice(boosted));
        }

        [Test]
        public void AshesPlayedDealsThreeBurnsThenItsRequiemHitsAllEnemiesForThree()
        {
            var c = Keena(Deck("ashes"), TwoRecruits);
            var events = Play(c, "ashes", c.Snapshot().Enemies[0].Uid).Events;
            var list = c.Snapshot().Enemies;
            Assert.AreEqual(Big - 6, list[0].Voice);
            Assert.AreEqual(Big - 3, list[1].Voice);
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
            Assert.AreEqual(1, Champ(c, "burnedCount"));
            Assert.AreEqual(1, Champ(c, "choir"));
            var order = events.Select(e => e.Type).Where(t => t == "damage" || t == "burn" || t == "requiem").ToList();
            CollectionAssert.AreEqual(new[] { "damage", "burn", "requiem", "damage", "damage" }, order);
        }

        [Test]
        public void CandleJarItsRequiemMakesTheNextAttackCostZeroOnce()
        {
            var c = Keena(Deck("wake", "candleJar", "keen", "keen", "cover"));
            Play(c, "wake");
            Choose(c, "candleJar");
            Assert.AreEqual(0, HandCard(c, "keen").Cost);
            Assert.AreEqual(1, HandCard(c, "cover").Cost);
            int beats = c.Snapshot().Player.Beats;
            Play(c, "keen");
            Assert.AreEqual(beats, c.Snapshot().Player.Beats);
            Assert.AreEqual(1, HandCard(c, "keen").Cost);
        }

        [Test]
        public void CandleJarPlayedFiveBraceAndNoFreeAttack()
        {
            var c = Keena(Deck("candleJar", "keen"));
            Play(c, "candleJar");
            Assert.AreEqual(5, c.Snapshot().Player.Brace);
            Assert.AreEqual(1, HandCard(c, "keen").Cost);
        }

        [Test]
        public void GallowsLaughPlusOnePerCardBurnedCappedAtPlusTen()
        {
            var none = Keena(Deck("gallowsLaugh"));
            Play(none, "gallowsLaugh");
            Assert.AreEqual(Big - 6, Voice(none));

            var c = Keena(Spread("ashes", 12, "gallowsLaugh"));
            for (int i = 0; i < 5; i++) Play(c, "ashes");
            Cycle(c);
            for (int i = 0; i < 5; i++) Play(c, "ashes");
            Cycle(c);
            Play(c, "ashes");
            Play(c, "ashes");
            Assert.AreEqual(12, Champ(c, "burnedCount"));
            int before = Voice(c);
            Play(c, "gallowsLaugh");
            Assert.AreEqual(6 + 10, before - Voice(c));
        }

        [Test]
        public void DryFlowersThreeBraceThenBurnsACardOfTheHandRequiemIncluded()
        {
            var c = Keena(Deck("dryFlowers", "lastRites", "cover", "cover", "cover"));
            Play(c, "dryFlowers");
            Assert.AreEqual(3, c.Snapshot().Player.Brace);
            Assert.AreEqual("burnHand", c.Snapshot().Choice.Kind);
            Assert.AreEqual("Choose a card to burn", c.Snapshot().Choice.Prompt);
            Choose(c, "lastRites");
            Assert.AreEqual(Big - 9, Voice(c));
            Assert.AreEqual(1, Champ(c, "burnedCount"));
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
            Assert.AreEqual(1, Champ(c, "choir"));
        }

        [Test]
        public void ColdwaveCostsOneLessPerDiscardThisTurnNeverBelowZero()
        {
            var c = Keena(Deck("coldwave", "dirge", "dirge", "cover", "cover", "cover"));
            Assert.AreEqual(2, HandCard(c, "coldwave").Cost);
            Play(c, "dirge");
            Choose(c, "cover");
            Assert.AreEqual(1, HandCard(c, "coldwave").Cost);
            Play(c, "dirge");
            Choose(c, "cover");
            Assert.AreEqual(0, HandCard(c, "coldwave").Cost);
            int beats = c.Snapshot().Player.Beats;
            Play(c, "coldwave");
            Assert.AreEqual(beats, c.Snapshot().Player.Beats);
            Assert.AreEqual(Big - 10, Voice(c));
        }

        [Test]
        public void ColdwaveDiscountDoesNotCarryToTheNextTurn()
        {
            var c = Keena(Deck("wake", "cover", "cover", "cover", "cover", "coldwave"));
            Play(c, "wake");
            Choose(c, "cover");
            Cycle(c);
            Assert.AreEqual(0, Champ(c, "discardsThisTurn"));
            Assert.AreEqual(2, HandCard(c, "coldwave").Cost);
        }

        [Test]
        public void TearLinesSixBracePlayedOneMuteToAllEnemiesAsARequiem()
        {
            var c = Keena(Deck("wake", "tearLines"), TwoRecruits);
            Play(c, "tearLines");
            Assert.AreEqual(6, c.Snapshot().Player.Brace);
            Assert.AreEqual(0, c.Snapshot().Enemies[0].Mute);
            Play(c, "wake");
            Choose(c, "cover");
            var d = Keena(Deck("wake", "tearLines"), TwoRecruits);
            Play(d, "wake");
            Choose(d, "tearLines");
            CollectionAssert.AreEqual(new[] { 1, 1 }, d.Snapshot().Enemies.Select(e => e.Mute).ToList());
        }

        [Test]
        public void EtherealEachDiscardEffectHitsARandomEnemyForTwoNotTheEndOfTurnDiscard()
        {
            var c = Keena(Deck("ethereal", "wake", "dirge", "cover", "cover"));
            Play(c, "ethereal");
            Assert.AreEqual(1, c.Snapshot().Anthems.Count);
            Play(c, "wake");
            Choose(c, "cover");
            Assert.AreEqual(Big - 2, Voice(c));
            Play(c, "dirge");
            Choose(c, "cover");
            Assert.AreEqual(Big - 4, Voice(c));
            var events = c.EndTurn().Events;
            Assert.AreEqual(Big - 4, Voice(c));
            Assert.AreEqual(0, Types(events, "damage").Count);
        }

        [Test]
        public void GraveGossipReturnsABurnedCardAtCostZeroThenBurnsItself()
        {
            var c = Keena(Deck("dryFlowers", "graveGossip", "keen", "cover", "cover"));
            Play(c, "dryFlowers");
            Choose(c, "keen");
            Assert.AreEqual(Big - 4, Voice(c));
            Play(c, "graveGossip");
            Assert.AreEqual("returnBurned", c.Snapshot().Choice.Kind);
            Assert.AreEqual("Choose a burned card to return", c.Snapshot().Choice.Prompt);
            Choose(c, "keen");
            Assert.AreEqual(0, HandCard(c, "keen").Cost);
            int beats = c.Snapshot().Player.Beats;
            Play(c, "keen");
            Assert.AreEqual(beats, c.Snapshot().Player.Beats);
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
            Assert.AreEqual(2, Champ(c, "burnedCount"));
        }

        [Test]
        public void ReverbTailFourDamagePlusTwoPerChoir()
        {
            var c = Keena(Deck("wake", "lastRites", "reverbTail", "cover", "cover"));
            Play(c, "wake");
            Choose(c, "lastRites");
            Assert.AreEqual(1, Champ(c, "choir"));
            int before = Voice(c);
            Play(c, "reverbTail");
            Assert.AreEqual(4 + 2, before - Voice(c));
        }

        [Test]
        public void ADesertEightToAllEnemiesPlayedEightToAllEnemiesAsARequiem()
        {
            var played = Keena(Deck("aDesert"), TwoRecruits);
            Play(played, "aDesert");
            CollectionAssert.AreEqual(new[] { Big - 8, Big - 8 }, played.Snapshot().Enemies.Select(e => e.Voice).ToList());
            var lost = Keena(Deck("wake", "aDesert"), TwoRecruits);
            Play(lost, "wake");
            Choose(lost, "aDesert");
            CollectionAssert.AreEqual(new[] { Big - 8, Big - 8 }, lost.Snapshot().Enemies.Select(e => e.Voice).ToList());
        }

        [Test]
        public void BurnTheLettersDiscardsTheWholeHandWithRequiemsDrawsAsManyThenBurns()
        {
            var c = Keena(Deck("burnTheLetters", "lastRites", "lastRites", "keen", "cover"));
            var events = Play(c, "burnTheLetters").Events;
            Assert.AreEqual(3, Types(events, "requiem").Count);
            Assert.AreEqual(Big - 9 - 9 - 4, Voice(c));
            Assert.AreEqual(3, Champ(c, "choir"));
            Assert.AreEqual(4, Champ(c, "discardsThisTurn"));
            Assert.AreEqual(4, c.Snapshot().Hand.Count);
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
            Assert.AreEqual("player", c.Snapshot().State);
        }

        [Test]
        public void WireLaceEveryBurnGivesFourBracePlayedCardsAndChosenCardsAlike()
        {
            var c = Keena(Deck("wireLace", "dryFlowers", "cover", "cover", "cover"));
            Play(c, "wireLace");
            Assert.AreEqual(0, c.Snapshot().Player.Brace);
            Play(c, "dryFlowers");
            Assert.AreEqual(3, c.Snapshot().Player.Brace);
            Choose(c, "cover");
            Assert.AreEqual(3 + 4, c.Snapshot().Player.Brace);
            var d = Keena(Deck("wireLace", "ashes", "cover", "cover", "cover"));
            Play(d, "wireLace");
            Play(d, "ashes");
            Assert.AreEqual(4, d.Snapshot().Player.Brace);
        }

        [Test]
        public void TempleOfLossEachRequiemTriggersTwiceAndGivesTwoChoir()
        {
            var c = Keena(Deck("templeOfLoss", "wake", "lastRites", "cover", "cover"));
            Play(c, "templeOfLoss");
            Assert.AreEqual(3, Lullbreakers.Engine.Cards.ById["templeOfLoss"].Cost);
            Play(c, "wake");
            var events = Choose(c, "lastRites").Events;
            Assert.AreEqual(2, Types(events, "requiem").Count);
            Assert.AreEqual(Big - 18, Voice(c));
            Assert.AreEqual(2, Champ(c, "choir"));
        }

        [Test]
        public void TheDeadAnswerThreePerBurnedCardCountedBeforeItsOwnBurn()
        {
            var c = Keena(Deck("ashes", "ashes", "theDeadAnswer", "cover", "cover"));
            Play(c, "ashes");
            Play(c, "ashes");
            Assert.AreEqual(2, Champ(c, "burnedCount"));
            int before = Voice(c);
            Play(c, "theDeadAnswer");
            Assert.AreEqual(6, before - Voice(c));
            Assert.AreEqual(3, Champ(c, "burnedCount"));
            Assert.AreEqual(3, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void MothersSongIsUnplayableAndADiscardGivesTwoBeatsAndThreeCards()
        {
            var c = Keena(Deck("wake", "mothersSong", "cover", "cover", "cover"));
            var song = HandCard(c, "mothersSong");
            Assert.IsFalse(song.Playable);
            Assert.IsNull(song.Cost);
            Assert.AreEqual("Unplayable", c.CanPlay(song.Uid).Reason);
            Play(c, "wake");
            Choose(c, "mothersSong");
            Assert.AreEqual(4 - 1 + 2, c.Snapshot().Player.Beats);
            Assert.AreEqual(3 + 3, c.Snapshot().Hand.Count);
        }

        [Test]
        public void MothersSongBurnTheLettersTriggersItAndItsDrawLandsAfterTheDiscard()
        {
            var c = Keena(Deck("burnTheLetters", "mothersSong", "cover", "cover", "cover"));
            Play(c, "burnTheLetters");
            Assert.AreEqual(4 + 2, c.Snapshot().Player.Beats);
            Assert.AreEqual(3 + 4, c.Snapshot().Hand.Count);
        }

        // ---- alliés ----------------------------------------------------------

        [Test]
        public void SorrelAtTheStartOfTheTurnAfterTheDrawADiscardChoiceThenOneDraw()
        {
            var c = Keena(Deck("sorrel", "cover", "cover", "cover", "cover"));
            Play(c, "sorrel");
            Assert.AreEqual("sorrel", c.Snapshot().Ally.Id);
            var events = Cycle(c);
            var snap = c.Snapshot();
            Assert.AreEqual("choosing", snap.State);
            Assert.AreEqual("discard", snap.Choice.Kind);
            Assert.AreEqual(5, snap.Hand.Count);
            Assert.Less(events.FindIndex(e => e.Type == "draw"), events.FindIndex(e => e.Type == "choice"));
            Assert.IsFalse(c.EndTurn().Ok);
            Choose(c, "cover");
            Assert.AreEqual("player", c.Snapshot().State);
            Assert.AreEqual(5, c.Snapshot().Hand.Count);
            Assert.AreEqual(1, Champ(c, "discardsThisTurn"));
        }

        [Test]
        public void SorrelADiscardedRequiemCardFires()
        {
            var c = Keena(Deck("sorrel", "cover", "cover", "cover", "cover", "lastRites", "cover", "cover", "cover", "cover"));
            Play(c, "sorrel");
            Cycle(c);
            int before = Voice(c);
            Choose(c, "lastRites");
            Assert.AreEqual(9, before - Voice(c));
            Assert.AreEqual(1, Champ(c, "choir"));
        }

        [Test]
        public void NualaEveryRequiemTriggerAlsoHitsARandomEnemyForThree()
        {
            var c = Keena(Deck("nuala", "wake", "lastRites", "cover", "cover"));
            Play(c, "nuala");
            Assert.AreEqual("nuala", c.Snapshot().Ally.Id);
            Assert.AreEqual(15, Lullbreakers.Engine.Cards.ById["nuala"].AllyVoice);
            Play(c, "wake");
            Choose(c, "lastRites");
            Assert.AreEqual(Big - 9 - 3, Voice(c));
        }

        // ---- Requiem, Seize, combat ------------------------------------------

        [Test]
        public void NoRequiemOnTheEndOfTurnDiscard()
        {
            var c = Keena(Repeat("lastRites", 5));
            var events = c.EndTurn().Events;
            Assert.AreEqual(0, Types(events, "requiem").Count);
            Assert.AreEqual(0, Champ(c, "choir"));
            Assert.AreEqual(Big, Voice(c));
        }

        [Test]
        public void SeizeBurnsACardFromTheLastHandAndTriggersItsRequiem()
        {
            var c = BailiffFight(Spread("cover", 10).Concat(Repeat("lastRites", 5)).ToArray());
            UntilSeize(c);
            int before = EnemyNamed(c, Bailiff).Voice;
            var events = c.EndTurn().Events.Concat(c.EnemyPhase().Events).ToList();
            Assert.IsTrue(events.Any(e => e.Type == "seize"));
            Assert.AreEqual(1, Types(events, "requiem").Count);
            Assert.AreEqual(9, before - EnemyNamed(c, Bailiff).Voice);
            Assert.AreEqual(1, Champ(c, "burnedCount"));
            Assert.AreEqual(1, Champ(c, "choir"));
        }

        [Test]
        public void TheBurnedCardCounterSurvivesGraveGossipEmptyingThePile()
        {
            var c = Keena(Deck("ashes", "graveGossip", "cover", "cover", "cover"));
            Play(c, "ashes");
            Play(c, "graveGossip");
            Choose(c, "ashes");
            Assert.AreEqual(2, Champ(c, "burnedCount"));
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void RandomRequiemTargetsAreReproducibleForASeed()
        {
            List<int> Run()
            {
                var c = Keena(Deck("wake", "lastRites", "wake", "lastRites", "keen"), TwoRecruits, 9);
                Play(c, "wake");
                Choose(c, "lastRites");
                Play(c, "wake");
                Choose(c, "lastRites");
                return c.Snapshot().Enemies.Select(e => e.Voice).ToList();
            }
            CollectionAssert.AreEqual(Run(), Run());
        }

        [Test]
        public void ARequiemThatKillsTheLastEnemyWinsTheFight()
        {
            var c = Keena(Deck("wake", "lastRites"), new[] { new EnemySpec("patrolRecruit", 9) });
            Play(c, "wake");
            Choose(c, "lastRites");
            Assert.AreEqual("won", c.Result);
            Assert.IsNull(c.Snapshot().Choice);
        }

        [Test]
        public void EndTurnDuringAChoiceSaysToChooseACardFirst()
        {
            var c = Keena(Deck("wake", "keen", "cover", "cover", "cover"));
            Play(c, "wake");
            Assert.AreEqual("Choose a card first", c.EndTurn().Reason);
            Assert.AreEqual("choosing", c.Snapshot().State);
        }

        [Test]
        public void SeizeBurningMothersSongTheBeatsAndTheCardsWaitForTheNextTurn()
        {
            var c = BailiffFight(Repeat("cover", 10).Concat(Repeat("mothersSong", 5)).ToArray());
            UntilSeize(c);
            c.EndTurn();
            int beatsBefore = c.Snapshot().Player.Beats;
            c.EnemyPhase();
            Assert.AreEqual(beatsBefore, c.Snapshot().Player.Beats);
            Assert.AreEqual(0, c.Snapshot().Hand.Count);
            c.StartTurn();
            Assert.AreEqual(4 + 2, c.Snapshot().Player.Beats);
            Assert.AreEqual(5 + 3, c.Snapshot().Hand.Count);
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void SeizeBurningCandleJarTheFirstAttackOfTheNextTurnIsFree()
        {
            var c = BailiffFight(Repeat("cover", 10).Concat(Repeat("candleJar", 5)).Concat(new[] { "keen", "keen" }).ToArray());
            UntilSeize(c);
            c.EndTurn();
            c.EnemyPhase();
            c.StartTurn();
            Assert.AreEqual(0, HandCard(c, "keen").Cost);
            int beats = c.Snapshot().Player.Beats;
            Play(c, "keen");
            Assert.AreEqual(beats, c.Snapshot().Player.Beats);
            Assert.AreEqual(1, HandCard(c, "keen")?.Cost ?? 1);
        }

        [Test]
        public void AnEnemyThatDiesOnItsOwnSeizeHasNoActionLineAndNoNewIntent()
        {
            var c = BailiffFight(Repeat("cover", 10).Concat(Repeat("lastRites", 5)).ToArray(), 9);
            for (int i = 0; i < MaxSeizeCycles && EnemyNamed(c, Bailiff).Intent.Kind != IntentKind.Seize; i++) Cycle(c);
            var events = c.EndTurn().Events.Concat(c.EnemyPhase().Events).ToList();
            Assert.AreEqual("won", c.Result);
            Assert.AreEqual(0, Types(events, "enemyAct").Count);
            Assert.AreEqual(1, Types(events, "requiem").Count);
        }

        // ---- anthems cumulés -------------------------------------------------

        [Test]
        public void TwoEtherealAddUpEachDiscardHitsTwice()
        {
            var c = Keena(Deck("ethereal", "cover", "cover", "cover", "cover", "ethereal", "wake", "cover", "cover", "cover"));
            Play(c, "ethereal");
            Cycle(c);
            Play(c, "ethereal");
            Play(c, "wake");
            Choose(c, "cover");
            Assert.AreEqual(Big - 4, Voice(c));
        }

        [Test]
        public void TwoWireLaceABurnGivesEightBrace()
        {
            var c = Keena(Deck("wireLace", "cover", "cover", "cover", "cover", "wireLace", "ashes", "cover", "cover", "cover"));
            Play(c, "wireLace");
            Cycle(c);
            Play(c, "wireLace");
            Play(c, "ashes");
            Assert.AreEqual(8, c.Snapshot().Player.Brace);
        }

        [Test]
        public void TwoTemplesOfLossStillTriggerARequiemTwice()
        {
            var c = Keena(Deck("templeOfLoss", "cover", "cover", "cover", "cover", "templeOfLoss", "wake", "lastRites", "cover", "cover"));
            Play(c, "templeOfLoss");
            Cycle(c);
            Play(c, "templeOfLoss");
            Assert.AreEqual(2, c.Snapshot().Anthems.Count);
            Play(c, "wake");
            var events = Choose(c, "lastRites").Events;
            Assert.AreEqual(2, Types(events, "requiem").Count);
            Assert.AreEqual(2, Champ(c, "choir"));
        }

        [Test]
        public void TempleOfLossWithNualaTwoRequiemTriggersTwoNualaHitsEach()
        {
            var c = Keena(Deck("templeOfLoss", "cover", "cover", "cover", "cover", "nuala", "wake", "lastRites", "cover", "cover"));
            Play(c, "templeOfLoss");
            Cycle(c);
            Play(c, "nuala");
            Play(c, "wake");
            int before = Voice(c);
            var events = Choose(c, "lastRites").Events;
            Assert.AreEqual(2, Types(events, "requiem").Count);
            Assert.AreEqual(2 * (9 + 3), before - Voice(c));
            Assert.AreEqual(2, Champ(c, "choir"));
        }

        [Test]
        public void ACardThatOpensAChoiceSettlesAfterItGraveGossipBurnsItselfOnceThePickIsMade()
        {
            var c = Keena(Deck("ashes", "graveGossip", "cover", "cover", "cover"));
            Play(c, "ashes");
            Play(c, "graveGossip");
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
            Assert.AreEqual(0, c.Snapshot().Piles.Discard);
            Choose(c, "ashes");
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
            CollectionAssert.AreEqual(new[] { "graveGossip" }, c.Pile("burn").Select(x => x.Id).ToList());
        }

        // ---- journal et piste ------------------------------------------------

        [Test]
        public void RaspJournalParityAPlayedBurnCardAndSeizeLogAsBefore()
        {
            var rasp = MakeCombat(Deck("loFi"), voice: Big, pad: Pad);
            var played = Play(rasp, "loFi").Events;
            CollectionAssert.AreEqual(new[] { "Rasp plays Lo-Fi" }, played.Where(e => !string.IsNullOrEmpty(e.Text)).Select(e => e.Text).ToList());
            Assert.AreEqual(1, Types(played, "burn").Count);
            Assert.IsNull(Types(played, "burn")[0].Text);

            var b = MakeCombat(Repeat("cover", 10).Concat(Repeat("hit", 5)).ToArray(), new[] { new EnemySpec("bailiff", Big) }, voice: Big, pad: Pad);
            UntilSeize(b);
            var events = b.EndTurn().Events.Concat(b.EnemyPhase().Events).ToList();
            var seizeLines = events.Where(e => !string.IsNullOrEmpty(e.Text)).Select(e => e.Text).Where(t => Regex.IsMatch(t, "burn|Seize")).ToList();
            CollectionAssert.AreEqual(
                new[] { "Seize: Hit is burned for this fight", "The Bailiff: Seize: Burn a card from your last hand" }, seizeLines);
        }

        [Test]
        public void ABurnChosenFromTheHandKeepsItsLogLine()
        {
            var c = Keena(Deck("dryFlowers", "keen", "cover", "cover", "cover"));
            Play(c, "dryFlowers");
            var events = Choose(c, "keen").Events;
            Assert.AreEqual("Keen is burned", Types(events, "burn")[0].Text);
        }

        [Test]
        public void AVictoryInTheEnemyPhaseDoesNotPutTheBarOfThatTurnOnTheTrackTwice()
        {
            var items = new List<TrackEvent>();
            var c = BailiffFight(Repeat("lastRites", 15), BailiffVoice, items.Add, 0);
            for (int turn = 0; turn < BailiffTurnsBeforeSeize; turn++)
            {
                Play(c, "lastRites");
                Cycle(c);
            }
            Play(c, "lastRites");
            var events = c.EndTurn().Events.Concat(c.EnemyPhase().Events).ToList();
            Assert.AreEqual("won", c.Result);
            Assert.IsTrue(events.Any(e => e.Type == "seize"));
            Assert.IsTrue(events.Any(e => e.Type == "victory" && e.Data["bar"] == null));
            Assert.AreEqual(BailiffTurnsBeforeSeize + 1, items.Count(i => i.Kind == "bar"), "one bar per turn");
            Assert.AreEqual("cut", items.Last().Kind);
        }

        [Test]
        public void AVictoryInThePlayerTurnStillRecordsTheBarOfTheTurn()
        {
            var items = new List<TrackEvent>();
            var c = Keena(Deck("lastRites"), new[] { new EnemySpec("patrolRecruit", 5) }, 1, 0, items.Add);
            Play(c, "lastRites");
            Assert.AreEqual("won", c.Result);
            CollectionAssert.AreEqual(new[] { "bar", "cut" }, items.Select(i => i.Kind).ToList());
        }

        [Test]
        public void TheBarIsAllQuietNotesWithoutFeedback()
        {
            var c = MakeCombat(Deck("hit", "cover", "lastRites", "ashes", "dirge"), champion: "keena");
            Play(c, "hit");
            Play(c, "cover");
            Play(c, "ashes");
            var bar = c.EndTurn().Bar;
            Assert.GreaterOrEqual(bar.Notes.Count, 3);
            Assert.IsTrue(bar.Notes.All(n => n.Posture == "quiet" && n.Release == 0));
            Assert.AreEqual(0, bar.FeedbackEnd);
        }
    }
}
