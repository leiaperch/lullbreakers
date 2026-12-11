using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Traduction de la part moteur de proto/test/lathe.test.js (sans les tests de Run ni le Crack de Detune, carte de Rasp injouable dans un deck de Lathe).</summary>
    public class LatheTests
    {
        private const int Pad = 40;
        private const int PlayerVoice = 500;
        private const int PressLoops = 2;
        private const string Hound = "Leashed Hound";
        private const string Bailiff = "The Bailiff";

        private static readonly EnemySpec[] OneHound = { new EnemySpec("leashedHound", Big) };

        private static readonly string[] LatheIds =
        {
            "press", "conveyor", "stamp", "handLikeAHammer", "rivet", "sheetMetal", "nightShift", "clockIn", "markedDeck",
            "blueprint", "noiseWall", "overtime", "sequencer", "pullTheLever", "spannerInTheWorks", "bodyMusic",
            "clockworkGuard", "offTheClock", "metronome", "marchOfThePresses", "theOldBreaker", "walkout", "fen", "dorsey",
        };

        /// <summary>L'ordre du deck est l'ordre de pioche : les cinq premières cartes forment la main de départ.</summary>
        private static Combat Lathe(string[] deck, EnemySpec[] enemies = null, uint seed = 1, int pad = Pad) =>
            MakeCombat(deck, enemies ?? OneHound, seed, PlayerVoice, pad, null, "lathe");

        private static string[] Deck(params string[] ids) => ids;

        private static List<Dictionary<string, object>> Machine(Combat c) => (List<Dictionary<string, object>>)c.Snapshot().Champion["machine"];

        private static string[] MachineIds(Combat c) => Machine(c).Select(e => (string)e["cardId"]).ToArray();

        private static int[] MachineLoops(Combat c) => Machine(c).Select(e => (int)e["loops"]).ToArray();

        private static int Champ(Combat c, string key) => Convert.ToInt32(c.Snapshot().Champion[key]);

        private static int Voice(Combat c, string name = Hound) => VoiceOf(c, name);

        private static int Beats(Combat c) => c.Snapshot().Player.Beats;

        private static int Brace(Combat c) => c.Snapshot().Player.Brace;

        private static List<GameEvent> Types(IEnumerable<GameEvent> events, string type) => events.Where(e => e.Type == type).ToList();

        private static string[] DiscardIds(Combat c) => c.Pile("discard").Select(x => x.Id).ToArray();

        private static int[] DamageAmounts(IEnumerable<GameEvent> events) => Types(events, "damage").Select(e => e.Get<int>("amount")).ToArray();

        private static ActionResult Choose(Combat c, string id)
        {
            var card = c.Snapshot().Choice.Cards.FirstOrDefault(x => x.Id == id);
            Assert.IsNotNull(card, $"{id} is not a possible choice");
            return c.Choose(card.Uid);
        }

        private static ChampionDef LatheDef() => Lullbreakers.Engine.Cards.ChampionOf("lathe");

        // ---- définition ------------------------------------------------------

        [Test]
        public void DeckRewardPoolCardIdsAndAllyVoice()
        {
            var def = LatheDef();
            Assert.AreEqual("lathe", def.Id);
            Assert.AreEqual("Lathe", def.Name);
            Assert.AreEqual("he", def.Pronoun);
            int Count(string id) => def.StarterDeck.Count(x => x == id);
            Assert.AreEqual(new[] { 2, 1, 2, 2, 1, 1, 1 }, new[] { "hit", "cover", "press", "conveyor", "stamp", "sheetMetal", "rivet" }.Select(Count).ToArray());
            Assert.AreEqual(10, def.StarterDeck.Count);
            Assert.AreEqual(LatheIds.Concat(new[] { "mentorsMetronome" }).ToArray(), def.Cards.Select(d => d.Id).ToArray());
            Assert.AreEqual(22, def.RewardPool.Count);
            Assert.IsFalse(def.RewardPool.Contains("press") || def.RewardPool.Contains("conveyor"));
            int Rarities(Rarity r) => def.RewardPool.Count(id => Lullbreakers.Engine.Cards.ById[id].Rarity == r);
            Assert.AreEqual(new[] { 10, 8, 4 }, new[] { Rarities(Rarity.Common), Rarities(Rarity.Uncommon), Rarities(Rarity.Rare) });
            Assert.AreEqual(12, Lullbreakers.Engine.Cards.ById["fen"].AllyVoice);
            Assert.AreEqual(14, Lullbreakers.Engine.Cards.ById["dorsey"].AllyVoice);
            Assert.AreEqual(
                "Look at the top 3 cards of your draw pile. Put one in your hand and the rest back on top.",
                Lullbreakers.Engine.Cards.ById["markedDeck"].Text);
        }

        [Test]
        public void TheSnapshotNamesLatheWithAnEmptyMachine()
        {
            var view = Lathe(Deck("press")).Snapshot().Champion;
            Assert.AreEqual("lathe", view["id"]);
            Assert.AreEqual(0, ((List<Dictionary<string, object>>)view["machine"]).Count);
            Assert.AreEqual(3, view["slots"]);
            Assert.AreEqual(0, view["replaysThisTurn"]);
        }

        // ---- cartes ----------------------------------------------------------

        [Test]
        public void PressEntersTheMachineWithLoop2ReplaysAndLeavesAtZero()
        {
            var c = Lathe(Deck("press"));
            Play(c, "press");
            Assert.AreEqual(Big - 4, Voice(c));
            Assert.AreEqual(new[] { "press" }, MachineIds(c));
            Assert.AreEqual(new[] { PressLoops }, MachineLoops(c));
            Assert.IsFalse(DiscardIds(c).Contains("press"));
            var first = Cycle(c);
            var replay = Types(first, "replay")[0];
            Assert.AreEqual(("press", 1, 1), (replay.Get<string>("cardId"), replay.Get<int>("loops"), replay.Get<int>("slot")));
            Assert.AreEqual(Big - 8, Voice(c));
            Assert.AreEqual(1, MachineLoops(c)[0]);
            var second = Cycle(c);
            Assert.AreEqual(Big - 12, Voice(c));
            Assert.AreEqual("press", Types(second, "machineOut")[0].Get<string>("cardId"));
            Assert.AreEqual(0, Machine(c).Count);
            Assert.IsTrue(DiscardIds(c).Contains("press"));
        }

        [Test]
        public void ConveyorReplaysItsBraceAfterTheReset()
        {
            var c = Lathe(Deck("conveyor"));
            Play(c, "conveyor");
            Assert.AreEqual(3, Brace(c));
            Cycle(c);
            Assert.AreEqual(3, Brace(c));
            Assert.AreEqual(1, MachineLoops(c)[0]);
        }

        [Test]
        public void StampLoop1ReplaysOnce()
        {
            var c = Lathe(Deck("stamp"));
            Play(c, "stamp");
            Assert.AreEqual(Big - 6, Voice(c));
            Cycle(c);
            Assert.AreEqual(Big - 12, Voice(c));
            Assert.AreEqual(0, Machine(c).Count);
        }

        [Test]
        public void HandLikeAHammerCosts2Deals9AndLoops1()
        {
            var c = Lathe(Deck("handLikeAHammer"));
            int before = Beats(c);
            Play(c, "handLikeAHammer");
            Assert.AreEqual(2, before - Beats(c));
            Assert.AreEqual(Big - 9, Voice(c));
            Assert.AreEqual(1, MachineLoops(c)[0]);
        }

        [Test]
        public void RivetIsFreeAndLoops3()
        {
            var c = Lathe(Deck("rivet"));
            int before = Beats(c);
            Play(c, "rivet");
            Assert.AreEqual(before, Beats(c));
            Assert.AreEqual(Big - 2, Voice(c));
            Assert.AreEqual(3, MachineLoops(c)[0]);
            Cycle(c);
            Assert.AreEqual(Big - 4, Voice(c));
            Assert.AreEqual(2, MachineLoops(c)[0]);
        }

        [Test]
        public void SheetMetalGivesFourBraceAndLoops1()
        {
            var c = Lathe(Deck("sheetMetal"));
            Play(c, "sheetMetal");
            Assert.AreEqual(4, Brace(c));
            Assert.AreEqual(1, MachineLoops(c)[0]);
        }

        [Test]
        public void NightShiftCountsTheMachineWithoutItself()
        {
            var c = Lathe(Deck("press", "conveyor", "nightShift"));
            Play(c, "press");
            Play(c, "conveyor");
            int before = Brace(c);
            Play(c, "nightShift");
            Assert.AreEqual(8, Brace(c) - before);
            Assert.AreEqual(new[] { "press", "conveyor" }, MachineIds(c));
        }

        [Test]
        public void ClockInDrawsOnPlayAndEntersTheMachine()
        {
            var c = Lathe(Deck("clockIn"));
            Play(c, "clockIn");
            Assert.AreEqual(5, c.Snapshot().Hand.Count);
            Assert.AreEqual("clockIn", MachineIds(c)[0]);
        }

        [Test]
        public void ClockInReplayedAtTurnStartRaisesTheHandToSix()
        {
            var c = Lathe(Deck("clockIn"));
            Play(c, "clockIn");
            Cycle(c);
            Assert.AreEqual(6, c.Snapshot().Hand.Count);
            Assert.AreEqual(0, Machine(c).Count);
        }

        [Test]
        public void MarkedDeckPicksOneOfTheTopThreeAndKeepsTheRestOnTopInOrder()
        {
            var c = Lathe(Deck("markedDeck", "cover", "cover", "cover", "cover", "press", "stamp", "rivet", "sheetMetal"));
            Play(c, "markedDeck");
            var choice = c.Snapshot().Choice;
            Assert.AreEqual("choosing", c.Snapshot().State);
            Assert.AreEqual("drawTop", choice.Kind);
            Assert.AreEqual(new[] { "press", "stamp", "rivet" }, choice.Cards.Select(x => x.Id).ToArray());
            Assert.IsTrue(Choose(c, "stamp").Ok);
            Assert.AreEqual("player", c.Snapshot().State);
            Assert.IsNotNull(HandCard(c, "stamp"));
            Assert.AreEqual(Pad - 5 - 1, c.Snapshot().Piles.Draw);
            Cycle(c);
            Assert.AreEqual(new[] { "press", "rivet", "sheetMetal" }, c.Snapshot().Hand.Take(3).Select(x => x.Id).ToArray());
        }

        [Test]
        public void BlueprintListsChoicesByNameAndPutsTheChosenCardOnTop()
        {
            var c = Lathe(Deck("blueprint", "cover", "cover", "cover", "cover", "cover", "cover", "cover", "walkout", "rivet"));
            Play(c, "blueprint");
            var choice = c.Snapshot().Choice;
            Assert.AreEqual("drawPile", choice.Kind);
            var names = choice.Cards.Select(x => x.Name).ToList();
            CollectionAssert.AreEqual(names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList(), names);
            Assert.IsTrue(Choose(c, "walkout").Ok);
            Cycle(c);
            Assert.AreEqual("walkout", c.Snapshot().Hand[0].Id);
        }

        [Test]
        public void BlueprintOnAnEmptyDrawPileSkipsTheChoice()
        {
            var c = Lathe(Deck("blueprint"), pad: 5);
            var events = Play(c, "blueprint").Events;
            Assert.AreEqual(1, Types(events, "choiceSkipped").Count);
            Assert.AreEqual("player", c.Snapshot().State);
        }

        [Test]
        public void NoiseWallHitsAllEnemiesAndAgainOnTheLivingAtTheReplay()
        {
            var c = Lathe(Deck("noiseWall"), new[] { new EnemySpec("leashedHound", Big), new EnemySpec("leashedHound", 3) });
            Play(c, "noiseWall");
            Assert.AreEqual(1, c.Snapshot().Enemies.Count);
            Assert.AreEqual(Big - 3, Voice(c));
            Cycle(c);
            Assert.AreEqual(Big - 6, Voice(c));
        }

        [Test]
        public void OvertimeAddsFivePerCardInTheMachine()
        {
            var c = Lathe(Deck("press", "conveyor", "overtime"));
            Play(c, "press");
            Play(c, "conveyor");
            int before = Voice(c);
            Play(c, "overtime");
            Assert.AreEqual(5 + 5 * 2, before - Voice(c));
        }

        [Test]
        public void SequencerAddsASlot()
        {
            var c = Lathe(Deck("sequencer"));
            Play(c, "sequencer");
            Assert.AreEqual(4, Champ(c, "slots"));
            Assert.AreEqual(1, c.Snapshot().Anthems.Count);
        }

        [Test]
        public void PullTheLeverReplaysTheMachineNowAndConsumesLoop()
        {
            var c = Lathe(Deck("press", "pullTheLever"));
            Play(c, "press");
            var events = Play(c, "pullTheLever").Events;
            Assert.AreEqual(1, Types(events, "replay").Count);
            Assert.AreEqual(Big - 8, Voice(c));
            Assert.AreEqual(1, MachineLoops(c)[0]);
            Assert.AreEqual(1, Champ(c, "replaysThisTurn"));
        }

        [Test]
        public void SpannerMutesTheTargetAndItsReplayMutesAgain()
        {
            var c = Lathe(Deck("spannerInTheWorks"));
            Play(c, "spannerInTheWorks");
            Assert.AreEqual(2, EnemyNamed(c, Hound).Mute);
            Cycle(c);
            Assert.AreEqual(3, EnemyNamed(c, Hound).Mute);
            Assert.AreEqual(0, Machine(c).Count);
        }

        [Test]
        public void BodyMusicGivesFourBracePerReplayPerCopy()
        {
            var c = Lathe(Deck("bodyMusic", "press", "conveyor"));
            Play(c, "bodyMusic");
            Play(c, "press");
            Play(c, "conveyor");
            Cycle(c);
            Assert.AreEqual(3 + 4 * 2, Brace(c));
        }

        [Test]
        public void ClockworkGuardCosts2GivesFourteenBraceAndLoops2()
        {
            var c = Lathe(Deck("clockworkGuard"));
            int before = Beats(c);
            Play(c, "clockworkGuard");
            Assert.AreEqual(2, before - Beats(c));
            Assert.AreEqual(14, Brace(c));
            Assert.AreEqual(2, MachineLoops(c)[0]);
        }

        [Test]
        public void OffTheClockDiscardsTheChosenMachineCardThenGivesTwoBeats()
        {
            var c = Lathe(Deck("press", "conveyor", "offTheClock"));
            Play(c, "press");
            Play(c, "conveyor");
            int before = Beats(c);
            Play(c, "offTheClock");
            Assert.AreEqual("machine", c.Snapshot().Choice.Kind);
            Assert.AreEqual(new[] { "press", "conveyor" }, c.Snapshot().Choice.Cards.Select(x => x.Id).ToArray());
            var events = Choose(c, "press").Events;
            Assert.AreEqual("press", Types(events, "machineOut")[0].Get<string>("cardId"));
            Assert.AreEqual(new[] { "conveyor" }, MachineIds(c));
            Assert.IsTrue(DiscardIds(c).Contains("press"));
            Assert.AreEqual(before + 2, Beats(c));
        }

        [Test]
        public void OffTheClockOnAnEmptyMachineSkipsTheChoiceAndStillGivesTheBeats()
        {
            var c = Lathe(Deck("offTheClock"));
            int before = Beats(c);
            var events = Play(c, "offTheClock").Events;
            Assert.AreEqual(1, Types(events, "choiceSkipped").Count);
            Assert.AreEqual("player", c.Snapshot().State);
            Assert.AreEqual(before + 2, Beats(c));
        }

        [Test]
        public void MetronomeGainsTwoDamagePerReplayThisCombat()
        {
            var c = Lathe(Deck("metronome"));
            Play(c, "metronome");
            Assert.AreEqual(Big - 3, Voice(c));
            var damage = new List<int>();
            for (int i = 0; i < 3; i++)
            {
                int before = Voice(c);
                Cycle(c);
                damage.Add(before - Voice(c));
            }
            Assert.AreEqual(new[] { 3, 5, 7 }, damage.ToArray());
            Assert.AreEqual(0, Machine(c).Count);
        }

        [Test]
        public void MarchOfThePressesAddsAPassWithoutLoopLossAndTwoCopiesAddOneMore()
        {
            var c = Lathe(Deck("marchOfThePresses", "press", "cover", "cover", "cover", "marchOfThePresses"));
            Play(c, "marchOfThePresses");
            Play(c, "press");
            Cycle(c);
            Assert.AreEqual(2, Champ(c, "replaysThisTurn"));
            Assert.AreEqual(PressLoops - 1, MachineLoops(c)[0]);
            Assert.AreEqual(Big - 4 - 8, Voice(c));
            Play(c, "marchOfThePresses");
            Assert.AreEqual(2, c.Snapshot().Anthems.Count);
            Cycle(c);
            Assert.AreEqual(2, Champ(c, "replaysThisTurn"));
            Assert.AreEqual(0, Machine(c).Count);
        }

        [Test]
        public void MarchOfThePressesLetsALoop1CardReplayTwiceBeforeLeaving()
        {
            var c = Lathe(Deck("marchOfThePresses", "stamp"));
            Play(c, "marchOfThePresses");
            Play(c, "stamp");
            Cycle(c);
            Assert.AreEqual(Big - 6 - 12, Voice(c));
            Assert.AreEqual(0, Machine(c).Count);
        }

        [Test]
        public void TheOldBreakerAddsLoopOnlyToCardsEnteringAfterwards()
        {
            var c = Lathe(Deck("press", "theOldBreaker", "conveyor"));
            Play(c, "press");
            Play(c, "theOldBreaker");
            Play(c, "conveyor");
            Assert.AreEqual(new[] { PressLoops, PressLoops + 1 }, MachineLoops(c));
        }

        [Test]
        public void WalkoutEmptiesTheMachineHitsEightPerCardAndBurns()
        {
            var c = Lathe(Deck("press", "conveyor", "walkout"));
            Play(c, "press");
            Play(c, "conveyor");
            int before = Voice(c);
            var events = Play(c, "walkout").Events;
            Assert.AreEqual(16, before - Voice(c));
            Assert.AreEqual(2, Types(events, "machineOut").Count);
            Assert.AreEqual(0, Machine(c).Count);
            Assert.AreEqual(new[] { "walkout" }, c.Pile("burn").Select(x => x.Id).ToArray());
            Assert.IsTrue(new[] { "press", "conveyor" }.All(id => DiscardIds(c).Contains(id)));
        }

        [Test]
        public void WalkoutOnAnEmptyMachineDealsNothingAndStillBurns()
        {
            var c = Lathe(Deck("walkout"));
            var events = Play(c, "walkout").Events;
            Assert.AreEqual(Big, Voice(c));
            Assert.AreEqual(0, Types(events, "machineOut").Count);
            Assert.AreEqual(new[] { "walkout" }, c.Pile("burn").Select(x => x.Id).ToArray());
        }

        // ---- alliés ----------------------------------------------------------

        [Test]
        public void FenHitsARandomEnemyForEightAtEachTurnStart()
        {
            var c = Lathe(Deck("fen"));
            Play(c, "fen");
            Assert.AreEqual("fen", c.Snapshot().Ally.Id);
            Assert.AreEqual(12, c.Snapshot().Ally.MaxVoice);
            Assert.AreEqual(0, Machine(c).Count);
            var events = Cycle(c);
            Assert.AreEqual(Big - 8, Voice(c));
            Assert.IsTrue(events.Any(e => e.Type == "allyAct"));
        }

        [Test]
        public void FenDownsTheLastEnemyBeforeTheMachineRuns()
        {
            var c = Lathe(Deck("press", "fen"), new[] { new EnemySpec("leashedHound", 8) });
            Play(c, "press");
            Play(c, "fen");
            var events = Cycle(c);
            Assert.AreEqual("won", c.Result);
            Assert.AreEqual(0, Types(events, "replay").Count);
        }

        [Test]
        public void DorseyAddsASlotAndFiveDamageOnReplaysOnly()
        {
            var c = Lathe(Deck("press", "dorsey", "cover", "cover", "cover", "hit"));
            Play(c, "press");
            Play(c, "dorsey");
            Assert.AreEqual(4, Champ(c, "slots"));
            Cycle(c);
            Assert.AreEqual(Big - 4 - 9, Voice(c));
            int before = Voice(c);
            Play(c, "hit");
            Assert.AreEqual(6, before - Voice(c));
        }

        [Test]
        public void SlotsStopAtFive()
        {
            var c = Lathe(Deck("sequencer", "sequencer", "dorsey"));
            Play(c, "sequencer");
            Play(c, "sequencer");
            Play(c, "dorsey");
            Assert.AreEqual(5, Champ(c, "slots"));
        }

        [Test]
        public void ReplacingDorseySendsTheOldestExcessCardToTheDiscardAfterAllyLeave()
        {
            var c = Lathe(Deck("dorsey", "rivet", "press", "conveyor", "cover", "stamp", "fen"));
            foreach (var id in new[] { "dorsey", "rivet", "press", "conveyor" }) Play(c, id);
            Cycle(c);
            Play(c, "stamp");
            Assert.AreEqual(4, Machine(c).Count);
            var events = Play(c, "fen").Events;
            Assert.AreEqual(3, Champ(c, "slots"));
            Assert.AreEqual(new[] { "press", "conveyor", "stamp" }, MachineIds(c));
            Assert.AreEqual(new[] { "rivet" }, Types(events, "machineOut").Select(e => e.Get<string>("cardId")).ToArray());
            Assert.IsTrue(DiscardIds(c).Contains("rivet"));
            var order = events.Select(e => e.Type).ToList();
            Assert.Less(order.IndexOf("allyLeave"), order.IndexOf("machineOut"));
        }

        [Test]
        public void DorseyFelledByAnEnemyHitsThenAllyDownThenTheExcessCardLeaves()
        {
            var c = Lathe(Deck("dorsey", "rivet", "press", "conveyor", "cover", "stamp"), new[] { new EnemySpec("bailiff", Big) });
            foreach (var id in new[] { "dorsey", "rivet", "press", "conveyor" }) Play(c, id);
            Cycle(c);
            Assert.AreEqual("dorsey", c.Snapshot().Ally.Id);
            Play(c, "stamp");
            Assert.AreEqual(4, Machine(c).Count);
            var order = Cycle(c).Select(e => e.Type).ToList();
            int down = order.IndexOf("allyDown");
            Assert.Greater(down, order.IndexOf("hit"));
            Assert.AreEqual(down + 1, order.IndexOf("machineOut"));
            Assert.AreEqual(3, Champ(c, "slots"));
            Assert.IsTrue(DiscardIds(c).Contains("rivet"));
        }

        [Test]
        public void DorseyAddsFiveDamageToEachEnemyOnAReplayedNoiseWall()
        {
            var c = Lathe(Deck("noiseWall", "dorsey"), new[] { new EnemySpec("leashedHound", Big), new EnemySpec("leashedHound", Big) });
            Play(c, "noiseWall");
            Play(c, "dorsey");
            Assert.AreEqual(new[] { 8, 8 }, DamageAmounts(Cycle(c)));
        }

        // ---- Machine ---------------------------------------------------------

        [Test]
        public void AFullMachinePushesTheOldestCardToTheDiscardFirst()
        {
            var c = Lathe(Deck("rivet", "press", "conveyor", "stamp"));
            foreach (var id in new[] { "rivet", "press", "conveyor" }) Play(c, id);
            var events = Play(c, "stamp").Events;
            Assert.AreEqual(new[] { "rivet" }, Types(events, "machineOut").Select(e => e.Get<string>("cardId")).ToArray());
            Assert.AreEqual(new[] { "press", "conveyor", "stamp" }, MachineIds(c));
            Assert.IsTrue(DiscardIds(c).Contains("rivet"));
        }

        [Test]
        public void AReplayedSingleTargetCardKeepsItsTargetThenFallsBackToTheFirstLivingEnemy()
        {
            var c = Lathe(Deck("press", "hit"), new[] { new EnemySpec("leashedHound", Big), new EnemySpec("leashedHound", 10) });
            Play(c, "press", "e2");
            Assert.AreEqual("e2", Machine(c)[0]["target"]);
            Play(c, "hit", "e2");
            Assert.AreEqual(1, c.Snapshot().Enemies.Count);
            var events = Cycle(c);
            var hit = Types(events, "damage").First(e => e.Get<int>("amount") == 4);
            Assert.AreEqual("e1", hit.Get<string>("target"));
            Assert.AreEqual("e2", Machine(c)[0]["target"]);
        }

        [Test]
        public void AReplayHitsTheKeptTargetWhileItStands()
        {
            var c = Lathe(Deck("press"), new[] { new EnemySpec("leashedHound", Big), new EnemySpec("leashedHound", Big) });
            Play(c, "press", "e2");
            var events = Cycle(c);
            Assert.AreEqual("e2", Types(events, "damage").First(e => e.Get<int>("amount") == 4).Get<string>("target"));
        }

        [Test]
        public void ThePlayersMuteReducesAReplay()
        {
            var c = Lathe(Deck("press"), new[] { new EnemySpec("smileOfficer", Big) });
            Play(c, "press", "e1");
            var events = Cycle(c);
            Assert.AreEqual(1, c.Snapshot().Player.Mute);
            var damage = Types(events, "damage").First(e => e.Get<string>("target") == "e1");
            Assert.AreEqual((int)Math.Floor(4 * 0.75), damage.Get<int>("amount"));
        }

        [Test]
        public void AReplayCostsNothingAndIsNotAPlayedCard()
        {
            var c = Lathe(Deck("press"));
            Play(c, "press");
            Cycle(c);
            var snap = c.Snapshot();
            Assert.AreEqual(4, snap.Player.Beats);
            Assert.AreEqual(0, snap.Player.Spent);
            var ended = c.EndTurn();
            Assert.IsFalse(ended.FullBar);
            Assert.AreEqual(0, ended.Bar.Notes.Count);
        }

        [Test]
        public void AReplayThatKillsTheLastEnemyEndsTheFight()
        {
            var c = Lathe(Deck("press"), new[] { new EnemySpec("leashedHound", 8) });
            Play(c, "press");
            Cycle(c);
            Assert.AreEqual("won", c.Result);
        }

        [Test]
        public void MuffleHalvesAReplayWhileAMufflerStands()
        {
            var c = Lathe(Deck("press", "pullTheLever"), new[] { new EnemySpec("leashedHound", Big), new EnemySpec("soundBaffle", Big) });
            Play(c, "press", "e1");
            Assert.AreEqual(new[] { 2 }, DamageAmounts(Play(c, "pullTheLever").Events));
        }

        [Test]
        public void AReplayCanTriggerTheBailiffEvictionNotice()
        {
            var c = Lathe(Deck("press"), new[] { new EnemySpec("bailiff", 66) });
            Play(c, "press");
            Assert.AreEqual(62, Voice(c, Bailiff));
            var events = Cycle(c);
            Assert.AreEqual(58, Voice(c, Bailiff));
            Assert.IsTrue(Types(events, "intent").Any(e => e.Text.Contains("Eviction Notice")));
        }

        [Test]
        public void ALoopCardsPlayEventHasFateMachineAndTheMachineAnnouncesItsEntry()
        {
            var c = Lathe(Deck("press", "hit"));
            var events = Play(c, "press").Events;
            Assert.AreEqual("machine", Types(events, "play")[0].Get<string>("fate"));
            var entry = Types(events, "machineIn")[0];
            Assert.AreEqual(("press", PressLoops, 1), (entry.Get<string>("cardId"), entry.Get<int>("loops"), entry.Get<int>("slot")));
            Assert.AreEqual("discard", Types(Play(c, "hit").Events, "play")[0].Get<string>("fate"));
        }

        [Test]
        public void MarkedDeckWithAnEmptyDrawPileReshufflesTheDiscardFirst()
        {
            var c = Lathe(Deck("cover", "cover", "cover", "cover", "cover", "markedDeck", "cover", "cover", "cover", "cover"), pad: 10);
            Cycle(c);
            Assert.AreEqual(0, c.Snapshot().Piles.Draw);
            Assert.AreEqual(5, c.Snapshot().Piles.Discard);
            var events = Play(c, "markedDeck").Events;
            Assert.AreEqual(1, Types(events, "reshuffle").Count);
            Assert.AreEqual(3, c.Snapshot().Choice.Cards.Count);
            Assert.IsTrue(c.Choose(c.Snapshot().Choice.Options[0]).Ok);
            Assert.AreEqual(4, c.Snapshot().Piles.Draw);
        }

        [Test]
        public void BlueprintWithAnEmptyDrawPileReshufflesTheDiscardFirst()
        {
            var c = Lathe(Deck("cover", "cover", "cover", "cover", "cover", "blueprint", "cover", "cover", "cover", "cover"), pad: 10);
            Cycle(c);
            var events = Play(c, "blueprint").Events;
            Assert.AreEqual(1, Types(events, "reshuffle").Count);
            Assert.AreEqual("drawPile", c.Snapshot().Choice.Kind);
            Assert.AreEqual(5, c.Snapshot().Choice.Cards.Count);
        }
    }
}
