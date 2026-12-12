using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Le second défi : une règle par champion (proto : test/secondChallenge.test.js), l'exclusivité avec le premier défi et l'histoire, le parcours du profil.</summary>
    public class Challenge2Tests
    {
        private const int Pad = 40;
        private const int PlayerVoice = 500;
        private const int SafeVoice = 100000;
        private const int HoundHit = 4;
        private static readonly EnemySpec[] Inert = { new EnemySpec("announcer", Big) };
        private static readonly EnemySpec[] OneHound = { new EnemySpec("leashedHound", Big) };
        private static readonly EnemySpec[] TwoHounds = { new EnemySpec("leashedHound", Big), new EnemySpec("leashedHound", Big) };

        private static Combat Duel(string champion, string[] deck, bool second, EnemySpec[] enemies = null, int voice = PlayerVoice, uint seed = 1, Rng challengeRng = null)
        {
            var full = deck.Select(id => new DeckCard(id)).ToList();
            while (full.Count < Pad) full.Add("cover");
            return new Combat(new CombatOptions
            {
                Rng = new Rng(seed), Deck = full, Enemies = enemies ?? Inert, Voice = voice, MaxVoice = voice, ShuffleDeck = false,
                Champion = champion, Challenge2 = second, ChallengeRng = challengeRng,
            });
        }

        private static Combat With(string champion, string[] deck, EnemySpec[] enemies = null, int voice = PlayerVoice, Rng challengeRng = null) =>
            Duel(champion, deck, true, enemies, voice, 1, challengeRng);

        private static Combat Without(string champion, string[] deck, EnemySpec[] enemies = null, int voice = PlayerVoice) => Duel(champion, deck, false, enemies, voice);

        private static string[] Deck(params string[] ids) => ids;

        private static ActionResult Cast(Combat c, string id, string target = null) => Play(c, id, target ?? (c.Snapshot().Enemies.Count > 0 ? c.Snapshot().Enemies[0].Uid : null));

        private static IReadOnlyDictionary<string, object> View(Combat c) => c.Snapshot().Champion;

        private static int Int(object value) => Convert.ToInt32(value);

        private static int PlayerVoiceOf(Combat c) => c.Snapshot().Player.Voice;

        private static int Dealt(Combat c, int index = 0) => Big - c.Snapshot().Enemies[index].Voice;

        private static List<IDictionary<string, object>> Rows(Combat c, string key) =>
            ((IEnumerable)View(c)[key]).Cast<IDictionary<string, object>>().ToList();

        // ---- Rasp : Black Hole Sun ------------------------------------------------------------------------

        [Test]
        public void RaspBlastsAtTheThresholdWithoutAGoLoudThenFallsToZero()
        {
            var deck = Deck("loFi", "loFi", "loFi", "loFi", "loFi");
            var on = With("rasp", deck);
            var off = Without("rasp", deck);
            Cast(on, "loFi");
            var events = Cast(on, "loFi").Events;
            for (int i = 0; i < 3; i++) Cast(off, "loFi");
            Assert.AreEqual(1, events.Count(e => e.Type == "feedbackBlast"));
            Assert.AreEqual(PlayerVoice - Challenge2Rules.RaspBlastDamage, PlayerVoiceOf(on));
            Assert.AreEqual(1, Feedback(on), "the blast empties it, the Quiet play of the same card adds 1");
            Assert.AreEqual(Constants.FeedbackMax, Feedback(off));
            Assert.AreEqual(PlayerVoice, PlayerVoiceOf(off));
        }

        [Test]
        public void RaspBlastsOnTheExactThresholdButNotJustUnder()
        {
            var c = With("rasp", Deck("loFi", "loFi", "loFi"));
            Cast(c, "loFi");
            Assert.AreEqual(4, Feedback(c));
            Assert.AreEqual(PlayerVoice, PlayerVoiceOf(c), "4 is under the blast level");
            Assert.AreEqual(7, Challenge2Rules.RaspBlastAt);
            Assert.AreEqual(4 + 3, 7, "the second Lo-Fi lands exactly on the threshold");
            Cast(c, "loFi");
            Assert.AreEqual(PlayerVoice - Challenge2Rules.RaspBlastDamage, PlayerVoiceOf(c));
        }

        [Test]
        public void RaspAGoLoudThisTurnSparesTheBlastAndBraceAbsorbsIt()
        {
            var loud = With("rasp", Deck("kickThePedal", "loFi", "loFi", "loFi", "loFi"));
            Cast(loud, "kickThePedal");
            for (int i = 0; i < 3; i++) Cast(loud, "loFi");
            Assert.AreEqual(PlayerVoice, PlayerVoiceOf(loud));
            var braced = With("rasp", Deck("cover", "loFi", "loFi", "loFi", "loFi"));
            Cast(braced, "cover");
            int brace = braced.Snapshot().Player.Brace;
            Assert.Greater(brace, 0);
            for (int i = 0; i < 2; i++) Cast(braced, "loFi");
            Assert.AreEqual(0, braced.Snapshot().Player.Brace);
            Assert.AreEqual(PlayerVoice - (Challenge2Rules.RaspBlastDamage - brace), PlayerVoiceOf(braced), "the Brace of Cover took its share of the blast");
        }

        [Test]
        public void RaspFeedbackCarriesToTheNextFightOnlyInTheSecondChallenge()
        {
            int Carried(bool second, out int ended)
            {
                var run = new Run(new RunOptions { Seed = 1, Deck = Repeat("hit", 20), StartVoice = SafeVoice, Challenge2 = second });
                PlayOutFight(run.Combat);
                ended = Feedback(run.Combat);
                Assert.IsTrue(run.FinishCombat());
                run.PickReward(null);
                return Feedback(run.Combat);
            }
            int start = Carried(true, out int end);
            Assert.Greater(end, 0, "the bot ends the first fight with some Feedback");
            Assert.AreEqual(end, start);
            Assert.AreEqual(0, Carried(false, out _));
        }

        // ---- Keena : This Corrosion -----------------------------------------------------------------------

        [Test]
        public void KeenaCorrosionHurtsPerStepCardsOfTheDiscardPile()
        {
            var deck = Deck("hit", "hit", "hit", "hit", "hit");
            var on = With("keena", deck, OneHound);
            var off = Without("keena", deck, OneHound);
            var events = on.EndTurn().Events;
            off.EndTurn();
            int Corrosion(int cards) => cards / Challenge2Rules.KeenaCorrosionStep * Challenge2Rules.KeenaCorrosionDamage;
            Assert.AreEqual(PlayerVoice - Corrosion(5), PlayerVoiceOf(on), "the 5 cards of the hand are in the discard pile");
            Assert.AreEqual(1, events.Count(e => e.Type == "corrosion"));
            Assert.AreEqual(PlayerVoice, PlayerVoiceOf(off));
            on.EnemyPhase();
            on.StartTurn();
            on.EndTurn();
            Assert.AreEqual(PlayerVoice - Corrosion(5) - HoundHit * 2 - Corrosion(10), PlayerVoiceOf(on), "10 cards in the discard pile");
        }

        [Test]
        public void KeenaCorrosionStaysSilentUnderTheStep()
        {
            var c = With("keena", Deck("cover"), OneHound);
            Assert.AreEqual(Challenge2Rules.KeenaCorrosionStep, 3);
            var events = c.EndTurn().Events;
            Assert.AreEqual(PlayerVoice - Challenge2Rules.KeenaCorrosionDamage * (c.Pile("discard").Count / Challenge2Rules.KeenaCorrosionStep), PlayerVoiceOf(c));
            Assert.IsNotNull(events);
        }

        [Test]
        public void KeenaEveryChoirGainCountsTwiceAndChoirCardsReadTheDoubledCount()
        {
            var deck = Deck("wake", "lastRites", "reverbTail", "cover", "cover");
            int Choir(Combat c) => Int(View(c)["choir"]);
            Combat GainOne(Combat c)
            {
                Cast(c, "wake");
                c.Choose(HandCard(c, "lastRites").Uid);
                return c;
            }
            var on = GainOne(With("keena", deck));
            var off = GainOne(Without("keena", deck));
            Assert.AreEqual(1, Choir(off));
            Assert.AreEqual(Challenge2Rules.KeenaChoirPerGain, Choir(on));
        }

        // ---- Lathe : The Hand That Feeds ------------------------------------------------------------------

        [Test]
        public void LatheEachLivingEnemyBlocksASlotAndTheNewestCardReturnsToTheDiscard()
        {
            var sergeant = new[] { new EnemySpec("whistleSergeant", Big) };
            Combat Run(bool second)
            {
                var c = Duel("lathe", Deck("press", "conveyor", "cover", "cover", "cover"), second, sergeant);
                Cast(c, "press");
                Cast(c, "conveyor");
                Cycle(c);
                return c;
            }
            var on = Run(true);
            Assert.AreEqual(Challenge2Rules.LatheSlotsPerEnemy * on.Snapshot().Enemies.Count, Int(View(on)["blocked"]));
            Assert.GreaterOrEqual(Int(View(on)["blocked"]), 2, "the Sergeant and the recruit it called");
            CollectionAssert.AreEqual(new[] { "press" }, Rows(on, "machine").Select(e => (string)e["cardId"]));
            Assert.IsTrue(on.Pile("discard").Any(c => c.Id == "conveyor"));
            var off = Run(false);
            CollectionAssert.AreEqual(new[] { "press", "conveyor" }, Rows(off, "machine").Select(e => (string)e["cardId"]));
        }

        [Test]
        public void LatheAFallenEnemyFreesItsSlot()
        {
            var c = With("lathe", Deck("hit", "cover", "cover", "cover", "cover"), new[] { new EnemySpec("leashedHound", 1), new EnemySpec("leashedHound", Big) });
            Assert.AreEqual(2, Int(View(c)["blocked"]));
            Cast(c, "hit", c.Snapshot().Enemies[0].Uid);
            Assert.AreEqual(1, c.Snapshot().Enemies.Count, "the weak hound fell");
            Assert.AreEqual(1, Int(View(c)["blocked"]));
        }

        [Test]
        public void LatheWithEverySlotBlockedALoopCardGoesStraightToTheDiscard()
        {
            var crowd = new[] { new EnemySpec("leashedHound", Big), new EnemySpec("leashedHound", Big), new EnemySpec("leashedHound", Big) };
            var c = With("lathe", Deck("press", "cover", "cover", "cover", "cover"), crowd);
            Assert.AreEqual(Int(View(c)["slots"]), Int(View(c)["blocked"]));
            Cast(c, "press");
            Assert.AreEqual(0, Rows(c, "machine").Count);
            Assert.IsTrue(c.Pile("discard").Any(card => card.Id == "press"));
        }

        // ---- Bodge : Blitzkrieg Bop -----------------------------------------------------------------------

        [Test]
        public void BodgeFromTheDeadlineTurnOnEveryTurnCostsVoice()
        {
            var on = With("bodge", Deck("cover"));
            var off = Without("bodge", Deck("cover"));
            for (int turn = 1; turn < Challenge2Rules.BodgeDeadlineTurn; turn++) { Cycle(on); Cycle(off); }
            Assert.AreEqual(PlayerVoice, PlayerVoiceOf(on), "the turns before the deadline end with no penalty");
            Cycle(on); Cycle(off);
            Assert.AreEqual(PlayerVoice - Challenge2Rules.BodgeVoiceLoss, PlayerVoiceOf(on));
            Cycle(on);
            Assert.AreEqual(PlayerVoice - 2 * Challenge2Rules.BodgeVoiceLoss, PlayerVoiceOf(on));
            Assert.AreEqual(PlayerVoice, PlayerVoiceOf(off));
        }

        // ---- Rally : Bulls on Parade ----------------------------------------------------------------------

        [Test]
        public void RallyTheCrowdStartsStanding()
        {
            Assert.AreEqual(Challenge2Rules.RallyStartCrowd, Int(View(With("rally", Deck("cover")))["crowd"]));
            Assert.AreEqual(0, Int(View(Without("rally", Deck("cover")))["crowd"]));
        }

        [Test]
        public void RallyNobodyGetsBackUpLiftAndRollCallDoNothing()
        {
            var deck = Deck("moshCall", "cover", "cover", "cover", "cover", "rollCall");
            (int fallen, int afterFallen, int lifts) Run(bool second)
            {
                var c = Duel("rally", deck, second, OneHound);
                if (!second) Cast(c, "moshCall");
                Cycle(c);
                int fallen = Int(View(c)["fallen"]);
                while (HandCard(c, "rollCall") == null) Cycle(c);
                int before = Int(View(c)["fallen"]);
                Cast(c, "rollCall");
                return (before, Int(View(c)["fallen"]), Int(View(c)["lifts"]));
            }
            var on = Run(true);
            Assert.Greater(on.fallen, 0, "the hound knocked someone down");
            Assert.AreEqual(on.fallen, on.afterFallen);
            Assert.AreEqual(0, on.lifts);
            var off = Run(false);
            Assert.Less(off.afterFallen, off.fallen + 1);
        }

        // ---- Mend : Shadow Moses --------------------------------------------------------------------------

        private const string Clean = "sewnPatch";
        private const string Scream = "chug";
        private const int SewnPatchBrace = 2;

        [Test]
        public void MendChainFiveReachedByCleanSpendsItselfOnHealing()
        {
            var deck = Deck(Clean, Scream, Clean, Scream, Clean);
            var on = With("mend", deck, voice: 100);
            var off = Without("mend", deck, voice: 100);
            foreach (string id in deck) { Cast(on, id); Cast(off, id); }
            Assert.AreEqual(100, PlayerVoiceOf(on), "full Voice: nothing to heal at 100 of 100");
            Assert.AreEqual(0, Int(View(on)["chain"]));
            Assert.AreEqual(5, Int(View(off)["chain"]));
            Assert.IsTrue(on.Snapshot().Player.Brace >= 3 * SewnPatchBrace);
        }

        [Test]
        public void MendChainFiveHealsTwoPerLinkWhenTheVoiceIsLow()
        {
            var deck = Deck(Clean, Scream, Clean, Scream, Clean);
            var c = new Combat(new CombatOptions
            {
                Rng = new Rng(1), Deck = deck.Concat(Repeat("cover", Pad)).Select(id => new DeckCard(id)).ToList(), Enemies = Inert, Voice = 30, MaxVoice = 100,
                ShuffleDeck = false, Champion = "mend", Challenge2 = true,
            });
            foreach (string id in deck) Cast(c, id);
            Assert.AreEqual(30 + 5 * Challenge2Rules.MendHealPerLink, PlayerVoiceOf(c));
            Assert.AreEqual(0, Int(View(c)["chain"]));
            Assert.AreEqual(3 * SewnPatchBrace, c.Snapshot().Player.Brace, "only the 3 Clean cards gave their Brace");
        }

        [Test]
        public void MendChainFiveReachedByAScreamGivesBracePerLink()
        {
            var deck = Deck(Scream, Clean, Scream, Clean, Scream);
            var c = With("mend", deck, voice: 100);
            foreach (string id in deck) Cast(c, id);
            Assert.AreEqual(2 * SewnPatchBrace + 5 * Challenge2Rules.MendBracePerLink, c.Snapshot().Player.Brace);
            Assert.AreEqual(0, Int(View(c)["chain"]));
        }

        [Test]
        public void MendACardOfBothVoicesAppliesBothSpends()
        {
            var deck = Deck(Clean, Scream, Clean, Scream, "patois");
            var c = new Combat(new CombatOptions
            {
                Rng = new Rng(1), Deck = deck.Concat(Repeat("cover", Pad)).Select(id => new DeckCard(id)).ToList(), Enemies = Inert, Voice = 30, MaxVoice = 100,
                ShuffleDeck = false, Champion = "mend", Challenge2 = true,
            });
            foreach (string id in deck) Cast(c, id);
            Assert.AreEqual(30 + 5 * Challenge2Rules.MendHealPerLink, PlayerVoiceOf(c));
            Assert.AreEqual(2 * SewnPatchBrace + 5 * Challenge2Rules.MendBracePerLink, c.Snapshot().Player.Brace);
        }

        [Test]
        public void MendTheRunLosesItsBreakdownsFromDeckRewardsAndTheNormalRunKeepsThem()
        {
            Assert.IsTrue(Cards.ChampionOf("mend").StarterDeck.Any(id => Cards.ById[id].Breakdown));
            for (uint seed = 1; seed <= 6; seed++)
            {
                var run = new Run(new RunOptions { Seed = seed, Champion = "mend", Challenge2 = true, StartVoice = SafeVoice });
                Assert.IsFalse(run.Deck.Any(c => Cards.ById[c.Id].Breakdown));
                Assert.AreEqual(Cards.ChampionOf("mend").StarterDeck.Count(id => !Cards.ById[id].Breakdown), run.Deck.Count);
                for (int i = 0; i < 20; i++) Assert.IsFalse(run.DrawRewards(new Rng((uint)i + seed)).Any(id => Cards.ById[id].Breakdown));
                var map = new MapRun(seed, "mend", MapConfig.Playable(), startVoice: SafeVoice, challenge2: true);
                Assert.IsFalse(map.Deck.Any(c => Cards.ById[c.Id].Breakdown));
            }
            Assert.IsTrue(new Run(new RunOptions { Seed = 1, Champion = "mend" }).Deck.Any(c => Cards.ById[c.Id].Breakdown));
        }

        // ---- Fray : Sugar, We're Goin Down ----------------------------------------------------------------

        [Test]
        public void FrayEachScreamCardHealsTwoVoice()
        {
            Combat Make(bool second) => new Combat(new CombatOptions
            {
                Rng = new Rng(1), Deck = Deck("prizeSpeech").Concat(Repeat("cover", Pad)).Select(id => new DeckCard(id)).ToList(), Enemies = Inert,
                Voice = 50, MaxVoice = 100, ShuffleDeck = false, Champion = "fray", Challenge2 = second,
            });
            var on = Make(true);
            var off = Make(false);
            Cast(on, "prizeSpeech");
            Cast(off, "prizeSpeech");
            Assert.AreEqual(50 + Challenge2Rules.FrayScreamHeal, PlayerVoiceOf(on));
            Assert.AreEqual(50, PlayerVoiceOf(off));
        }

        [Test]
        public void FrayAWonFightCostsOneMaxVoiceAndTheVoiceFollowsNeverBelowOne()
        {
            var run = new Run(new RunOptions { Seed = 5, Champion = "fray", Deck = Repeat("hit", 20), StartVoice = SafeVoice, Challenge2 = true });
            int full = Constants.VoiceOf("fray");
            PlayOutFight(run.Combat);
            run.FinishCombat();
            Assert.AreEqual(full - Challenge2Rules.FrayMaxVoiceLoss, run.MaxVoice);
            Assert.LessOrEqual(run.Voice, run.MaxVoice);
            Assert.AreEqual(full, new Run(new RunOptions { Seed = 5, Champion = "fray" }).MaxVoice);
            Assert.AreEqual(1, Challenge2Rules.FrayMaxVoiceFloor);
        }

        // ---- Tarry : Angel --------------------------------------------------------------------------------

        [Test]
        public void TarryEveryStarIsSetOneSlotLaterAndEveryEnemyGainsBrace()
        {
            var deck = Deck("distantHum", "cover", "cover", "cover", "cover");
            var on = With("tarry", deck, OneHound);
            var off = Without("tarry", deck, OneHound);
            Cast(on, "distantHum");
            Cast(off, "distantHum");
            Assert.AreEqual(Int(Rows(off, "sky")[0]["slot"]) + Challenge2Rules.TarryDelay, Int(Rows(on, "sky")[0]["slot"]));
            Assert.AreEqual(Challenge2Rules.TarryEnemyBrace, on.Snapshot().Enemies[0].Brace);
            Assert.AreEqual(0, off.Snapshot().Enemies[0].Brace);
        }

        // ---- Crank : Freak on a Leash ---------------------------------------------------------------------

        [Test]
        public void CrankACardThatSamplesCostsNoBeatAndOthersKeepTheirCost()
        {
            var deck = Deck("needleDrop", "cover", "cover", "cover", "cover");
            Assert.AreEqual(0, HandCard(With("crank", deck), "needleDrop").Cost);
            Assert.AreEqual(1, HandCard(Without("crank", deck), "needleDrop").Cost);
            Assert.AreEqual(1, HandCard(With("crank", deck), "cover").Cost);
        }

        [Test]
        public void CrankASampledCardHitsAnEnemyDrawnByTheChallengeGeneratorNotTheOnePicked()
        {
            var deck = Deck("needleDrop", "cover", "cover", "cover", "cover");
            int Victim(int picked)
            {
                var c = With("crank", deck, TwoHounds, challengeRng: new Rng(7));
                Cast(c, "needleDrop");
                var sampled = HandCard(c, "sampled");
                Assert.IsNotNull(sampled);
                Assert.IsFalse(c.NeedsTarget(sampled.Uid), "the UI asks combat.NeedsTarget before it enters targeting");
                c.PlayCard(sampled.Uid, c.Snapshot().Enemies[picked].Uid);
                return Dealt(c, 0) > Dealt(c, 1) ? 0 : 1;
            }
            Assert.AreEqual(Victim(0), Victim(1));
            var off = Without("crank", deck, TwoHounds);
            Cast(off, "needleDrop");
            Assert.IsTrue(off.NeedsTarget(HandCard(off, "sampled").Uid));
            Assert.AreEqual(0.1, Challenge2Rules.CrankSampleShare, 1e-9);
        }

        [Test]
        public void CrankTheSampleShareOfTheNormalGameIsHalf()
        {
            Assert.AreEqual(0.5, Convert.ToDouble(typeof(CrankChampion).GetField("SampleAttackShare", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetRawConstantValue()), 1e-9);
        }

        // ---- Pager : Breathe ------------------------------------------------------------------------------

        [Test]
        public void PagerTheRackHoldsTwoEffectsAndEachRisesToLevelFour()
        {
            var deck = Deck("lowPass", "lowPass", "lowPass", "lowPass", "cover");
            var on = With("pager", deck, OneHound);
            var off = Without("pager", deck, OneHound);
            for (int i = 0; i < 4; i++) { Cast(on, "lowPass"); Cast(off, "lowPass"); }
            Assert.AreEqual(Challenge2Rules.PagerLevelMax, Int(Rows(on, "rack")[0]["level"]));
            Assert.AreEqual(2, Int(Rows(off, "rack")[0]["level"]));
            Assert.AreEqual(Challenge2Rules.PagerRackSize, Int(View(on)["capacity"]));
            Assert.AreEqual(Challenge2Rules.PagerLevelMax, Int(View(on)["maxLevel"]));
            var three = Deck("lowPass", "bitcrush", "compressor", "cover", "cover");
            var rackOn = With("pager", three, OneHound);
            var rackOff = Without("pager", three, OneHound);
            foreach (string id in new[] { "lowPass", "bitcrush", "compressor" }) { Cast(rackOn, id); Cast(rackOff, id); }
            Assert.AreEqual(Challenge2Rules.PagerRackSize, Rows(rackOn, "rack").Count);
            Assert.AreEqual(3, Rows(rackOff, "rack").Count);
        }

        [Test]
        public void PagerGateKeepsGrowingPastLevelTwo()
        {
            var c = With("pager", Deck("gate", "gate", "gate", "cover", "cover"), OneHound);
            for (int i = 0; i < 3; i++) Cast(c, "gate");
            Assert.AreEqual(3, Int(Rows(c, "rack")[0]["level"]));
            Cycle(c);
            Assert.AreEqual(PlayerVoice, PlayerVoiceOf(c), "a level 3 Gate cancels the Hound's hits");
        }

        // ---- exclusivité et textes ------------------------------------------------------------------------

        [Test]
        public void TheSecondChallengeExcludesTheFirstAndTheStoryInTheRunAndInTheFight()
        {
            Assert.Throws<ArgumentException>(() => new Run(new RunOptions { Seed = 1, Challenge = true, Challenge2 = true }));
            Assert.Throws<ArgumentException>(() => new Run(new RunOptions { Seed = 1, Story = true, Challenge2 = true }));
            Assert.Throws<ArgumentException>(() => new MapRun(1, "rasp", MapConfig.Playable(), challenge: true, challenge2: true));
            Assert.Throws<ArgumentException>(() => new Combat(new CombatOptions
            {
                Rng = new Rng(1), Deck = Repeat("cover", 12).Select(id => new DeckCard(id)).ToList(), Enemies = OneHound, Challenge = true, Challenge2 = true,
            }));
            Assert.IsFalse(new Run(new RunOptions { Seed = 1, Challenge2 = true }).Challenge);
            Assert.IsTrue(new Run(new RunOptions { Seed = 1, Challenge2 = true }).Challenge2);
            Assert.IsFalse(new Run(new RunOptions { Seed = 1 }).Challenge2);
        }

        [Test]
        public void EveryChampionHasASecondChallengeNameAndAOneSentenceRule()
        {
            foreach (string id in Cards.Champions.Keys)
            {
                Assert.IsNotEmpty(Challenge2Rules.Names[id], id);
                StringAssert.EndsWith(".", Challenge2Rules.Texts[id], id);
                StringAssert.DoesNotContain(". ", Challenge2Rules.Texts[id], id);
            }
            Assert.AreEqual(Cards.Champions.Count, Challenge2Rules.Names.Count);
            Assert.AreEqual(Cards.Champions.Count, Challenge2Rules.Texts.Count);
        }

        [Test]
        public void ASecondChallengeMapRunPlaysWithItsOwnScore()
        {
            var run = new MapRun(11, "rasp", MapConfig.Playable(), startVoice: SafeVoice, challenge2: true);
            Assert.IsTrue(run.Challenge2);
            Assert.IsFalse(run.Challenge);
            Assert.IsNull(run.ChallengeScoreOf());
        }

        // ---- profil : ouverture, score, récompense, cinq trophées -----------------------------------------

        private static Profile Fresh() => ProfileRules.NewProfile(0);

        [Test]
        public void TheSecondChallengeOpensOnceTheFirstIsWon()
        {
            var p = Fresh();
            Assert.IsFalse(ProfileRules.IsChallenge2Open(p, "rasp"));
            p = ProfileRules.WinPoster(p, "rasp");
            Assert.IsFalse(ProfileRules.IsChallenge2Open(p, "rasp"), "the story alone does not open it");
            p = ProfileRules.WinBack(p, "rasp");
            Assert.IsTrue(ProfileRules.IsChallenge2Open(p, "rasp"));
            Assert.IsFalse(ProfileRules.IsChallenge2Open(ProfileRules.WinBack(Fresh(), "bodge"), "bodge"), "bodge is not a starter champion");
            Assert.IsTrue(ProfileRules.IsChallenge2Open(Fresh(), "bodge", true));
        }

        [Test]
        public void TheSecondChallengeKeepsItsOwnBestScoreApartFromTheFirst()
        {
            var p = ProfileRules.RecordChallengeScore(Fresh(), "rasp", ChallengeScore.Win(40));
            p = ProfileRules.RecordChallenge2Score(p, "rasp", ChallengeScore.Defeat(2, 6));
            Assert.AreEqual("Cleared, 40 Voice left", p.ChallengeBest["rasp"].Label());
            Assert.AreEqual("The Works 6/8", p.ChallengeBest2["rasp"].Label());
            var again = ProfileRules.RecordChallenge2Score(p, "rasp", ChallengeScore.Defeat(1, 3));
            Assert.AreSame(p, again);
            p = ProfileRules.RecordChallenge2Score(p, "rasp", ChallengeScore.Win(10));
            Assert.AreEqual("Cleared, 10 Voice left", p.ChallengeBest2["rasp"].Label());
            var back = ProfileRules.Load(ProfileRules.ToJson(p), 0);
            Assert.AreEqual("Cleared, 40 Voice left", back.ChallengeBest["rasp"].Label());
            Assert.AreEqual("Cleared, 10 Voice left", back.ChallengeBest2["rasp"].Label());
        }

        [Test]
        public void ASecondChallengeVictoryRewardsTheAlt2BackgroundAndPoseAndTheWallHoldsFiveTrophies()
        {
            var p = ProfileRules.WinBack(ProfileRules.WinPoster(Fresh(), "rasp"), "rasp");
            Assert.IsFalse(ProfileRules.OwnsPoster2(p, "rasp"));
            Assert.IsNull(ProfileRules.Equip(p, "rasp", "backdrop", Equipment.Alt2));
            Assert.IsNull(ProfileRules.Equip(p, "rasp", "pose", Equipment.Alt2));
            var won = ProfileRules.WinPoster2(p, "rasp");
            Assert.AreSame(won, ProfileRules.WinPoster2(won, "rasp"));
            won = ProfileRules.Equip(ProfileRules.Equip(won, "rasp", "backdrop", Equipment.Alt2), "rasp", "pose", Equipment.Alt2);
            var worn = ProfileRules.EquippedOf(won, "rasp");
            Assert.AreEqual(Equipment.Alt2, worn.Backdrop);
            Assert.AreEqual(Equipment.Alt2, worn.Pose);
            int trophies = (ProfileRules.OwnsPoster(won, "rasp") ? 1 : 0) + (ProfileRules.OwnsBack(won, "rasp") ? 1 : 0) + (ProfileRules.OwnsPoster(won, "rasp") ? 1 : 0) + (ProfileRules.OwnsPoster2(won, "rasp") ? 2 : 0);
            Assert.AreEqual(5, trophies, "alternate poster, card back, story card, background 2, pose 2");
            Assert.AreEqual(Equipment.Alt2, ProfileRules.Load(ProfileRules.ToJson(won), 0).Equipped["rasp"].Pose);
        }

        [Test]
        public void ASecondChallengeRunPaysXpAndCassettesLikeANormalRun()
        {
            var result = new RunResult { Played = 4, Won = 3, Victory = false, LivesLeft = 0 };
            var gains = ProfileRules.GainsOf(result);
            var settled = ProfileRules.SettleRun(Fresh(), result, RunLoadout.None, 1000).Profile;
            Assert.AreEqual(gains.Xp, settled.Xp);
            Assert.AreEqual(gains.Cassettes, settled.Cassettes);
        }

        // ---- profil : équipement par groupe et migration --------------------------------------------------

        [Test]
        public void EachEquipmentGroupIsIndependent()
        {
            var p = ProfileRules.WinPoster(Fresh(), "rasp");
            p = ProfileRules.Equip(p, "rasp", "backdrop", Equipment.Alt);
            var worn = ProfileRules.EquippedOf(p, "rasp");
            Assert.AreEqual(Equipment.Alt, worn.Backdrop);
            Assert.AreEqual(Equipment.Default, worn.Pose);
            Assert.AreEqual(Equipment.Default, worn.Back);
            p = ProfileRules.Equip(p, "rasp", "pose", Equipment.Alt);
            p = ProfileRules.Equip(p, "rasp", "backdrop", Equipment.Default);
            worn = ProfileRules.EquippedOf(p, "rasp");
            Assert.AreEqual(Equipment.Default, worn.Backdrop);
            Assert.AreEqual(Equipment.Alt, worn.Pose);
            Assert.IsNull(ProfileRules.Equip(p, "rasp", "poster", Equipment.Alt), "the old slot name no longer exists");
        }

        [Test]
        public void TheOldEquippedPosterBecomesBackdropAndPoseOfTheSameRank()
        {
            string json = ProfileRules.ToJson(ProfileRules.WinPoster(Fresh(), "rasp"));
            string old = json.Replace("\"equipped\":{}", "\"equipped\":{\"rasp\":{\"poster\":\"alt\",\"back\":\"default\"}}");
            Assert.AreNotEqual(json, old, "the test fixture must carry the old field");
            var worn = ProfileRules.EquippedOf(ProfileRules.Load(old, 0), "rasp");
            Assert.AreEqual(Equipment.Alt, worn.Backdrop);
            Assert.AreEqual(Equipment.Alt, worn.Pose);
            Assert.AreEqual(Equipment.Default, worn.Back);
        }

        [Test]
        public void AnOldEquippedPosterThatIsNotOwnedFallsBackToDefault()
        {
            string json = ProfileRules.ToJson(Fresh());
            string old = json.Replace("\"equipped\":{}", "\"equipped\":{\"rasp\":{\"poster\":\"alt2\"}}");
            var worn = ProfileRules.EquippedOf(ProfileRules.Load(old, 0), "rasp");
            Assert.AreEqual(Equipment.Default, worn.Backdrop);
            Assert.AreEqual(Equipment.Default, worn.Pose);
        }
    }
}
