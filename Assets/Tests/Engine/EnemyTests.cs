using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>
    /// Traduction de la part moteur de proto/test/enemies.test.js : attaques à plusieurs coups, Brace donné aux ennemis, Static, Mute, Muffles.
    /// Hors périmètre : Run, tirages de rencontres, audio, voix.
    /// </summary>
    public class EnemyTests
    {
        private const int KeenaPad = 40;
        private const int HitDamage = 6;
        private const int DesertHit = 8;
        private const int EtherealHit = 2;
        private const int NualaHit = 3;
        private const int LastRitesRequiem = 9;
        private const int GravyHowl = 3;
        private const int HoundSorrelSeeds = 500;
        private const int SeedSearchLimit = 500;
        private const int SergeantAttack = 14;
        private const int LowVoice = 60;
        private const int SeizeTestVoice = 200;
        private const string Hound = "Leashed Hound";

        private static readonly string[] Hits = Repeat("hit", 12);
        private static readonly EnemySpec[] MutedStage = { Foe("smileOfficer") };

        private static EnemySpec Foe(string id, int voice = Big) => new EnemySpec(id, voice);

        private static EnemySpec[] Stage(params EnemySpec[] specs) => specs;

        private static IReadOnlyList<EnemyView> Foes(Combat c) => c.Snapshot().Enemies;

        private static List<EnemyView> ByName(Combat c, string name) => Foes(c).Where(e => e.Name == name).ToList();

        private static Combat Keena(string[] deck, EnemySpec[] enemies, int? voice = null) =>
            MakeCombat(deck, enemies, voice: voice, pad: KeenaPad, champion: "keena");

        private static Combat KeenaWithSorrel(uint seed)
        {
            var c = MakeCombat(new[] { "sorrel" }, Stage(Foe("leashedHound")), seed, LowVoice, KeenaPad, champion: "keena");
            Play(c, "sorrel");
            return c;
        }

        private static void AnswerChoice(Combat c)
        {
            var choice = c.Snapshot().Choice;
            if (choice != null) c.Choose(choice.Options[0]);
        }

        private static void ChooseCard(Combat c, string id) => c.Choose(c.Snapshot().Hand.First(x => x.Id == id).Uid);

        /// <summary>Une graine où le Hound vise Sorrel au premier tour puis au second.</summary>
        private static uint FindSeedWhereHoundKeepsTargetingSorrel()
        {
            for (uint seed = 1; seed < HoundSorrelSeeds; seed++)
            {
                var c = KeenaWithSorrel(seed);
                if (Foes(c)[0].Intent.Target == null) continue;
                Cycle(c);
                AnswerChoice(c);
                if (c.Snapshot().Ally != null && Foes(c)[0].Intent.Target != null) return seed;
            }
            throw new InvalidOperationException("no seed found");
        }

        /// <summary>Une graine où les deux Sergeants visent Gravy dès qu'elle est en scène.</summary>
        private static uint FindSeedWhereBothAimAtGravy()
        {
            for (uint seed = 1; seed < SeedSearchLimit; seed++)
            {
                var c = MakeCombat(new[] { "gravy" }, Stage(Foe("whistleSergeant"), Foe("whistleSergeant")), seed, 200);
                Play(c, "gravy");
                if (Foes(c).All(e => e.Intent.Target != null)) return seed;
            }
            throw new InvalidOperationException("no seed found");
        }

        private static Combat GravyAgainstTwoSergeants(string[] deck) =>
            MakeCombat(deck, Stage(Foe("whistleSergeant"), Foe("whistleSergeant")), FindSeedWhereBothAimAtGravy(), 200);

        private static List<GameEvent> HitsOnPlayer(IEnumerable<GameEvent> events) =>
            events.Where(e => e.Type == "hit" && !e.Get<bool>("ally")).ToList();

        private static List<GameEvent> EndAndEnemies(Combat c)
        {
            var events = new List<GameEvent>(c.EndTurn().Events);
            events.AddRange(c.EnemyPhase().Events);
            return events;
        }

        private static (int Amount, int Absorbed)[] AmountsAndAbsorbed(IEnumerable<GameEvent> events) =>
            events.Select(e => (e.Get<int>("amount"), e.Get<int>("absorbed"))).ToArray();

        private static int Floor(double value) => (int)Math.Floor(value);

        // ---- attaques à plusieurs coups --------------------------------------

        [Test]
        public void AnAttackWithTimesResolvesEachHitApartBraceAndEventsOneFeedbackPerAttack()
        {
            var c = MakeCombat(new[] { "touchMeImStatic" }, Stage(Foe("leashedHound")), voice: LowVoice);
            Assert.AreEqual("Attack 4×2", Foes(c)[0].Intent.Text);
            Play(c, "touchMeImStatic");
            int feedbackBefore = Feedback(c);
            var hits = HitsOnPlayer(EndAndEnemies(c));
            Assert.AreEqual(new[] { (4, 4), (4, 4) }, AmountsAndAbsorbed(hits), "one 8 Brace pool takes both hits");
            Assert.AreEqual(LowVoice, c.Snapshot().Player.Voice);
            Assert.AreEqual(1, Feedback(c) - feedbackBefore, "OnEnemyAttack ran once for the whole attack");
        }

        [Test]
        public void TheSecondHitGoesThroughWhatTheFirstOneLeftOfTheBrace()
        {
            var c = MakeCombat(new[] { "cover" }, Stage(Foe("leashedHound")), voice: LowVoice);
            Play(c, "cover");
            var hits = HitsOnPlayer(Cycle(c));
            Assert.AreEqual(new[] { (4, 4), (4, 1) }, AmountsAndAbsorbed(hits));
            Assert.AreEqual(57, c.Snapshot().Player.Voice);
        }

        [Test]
        public void ATimesAttackAimedAtTheAllyDoesNotContinueOnTheChampionOnceTheAllyFalls()
        {
            var c = KeenaWithSorrel(FindSeedWhereHoundKeepsTargetingSorrel());
            Cycle(c);
            Assert.AreEqual(2, c.Snapshot().Ally.Voice, "two hits of 4 left Sorrel at 2 Voice");
            AnswerChoice(c);
            Assert.AreEqual("Sorrel, Desert Mourner", Foes(c)[0].Intent.Target);
            int before = c.Snapshot().Player.Voice;
            var events = EndAndEnemies(c);
            Assert.IsNull(c.Snapshot().Ally, "Sorrel is down");
            Assert.AreEqual(before, c.Snapshot().Player.Voice, "the remaining hit is lost");
            Assert.AreEqual(1, events.Count(e => e.Type == "hit"));
        }

        [Test]
        public void AnAttackAnnouncedOnAnAllyThatFallsBeforeItStartsIsLostNotTurnedOnTheChampion()
        {
            var c = GravyAgainstTwoSergeants(new[] { "gravy" });
            Play(c, "gravy");
            var events = EndAndEnemies(c);
            Assert.IsNull(c.Snapshot().Ally, "the first Sergeant dropped Gravy");
            Assert.AreEqual(200, c.Snapshot().Player.Voice, "the second attack is lost");
            var hits = events.Where(e => e.Type == "hit").ToList();
            Assert.AreEqual(1, hits.Count);
            Assert.AreEqual(SergeantAttack, hits[0].Get<int>("amount"));
            Assert.IsTrue(hits[0].Get<bool>("ally"));
        }

        [Test]
        public void ALostAttackOnAFallenAllySaysSoInTheViewTheEventAndTheLogLabel()
        {
            var c = GravyAgainstTwoSergeants(new[] { "gravy" });
            Play(c, "gravy");
            c.EndTurn();
            var first = c.EnemyStep();
            Assert.IsNull(c.Snapshot().Ally, "the first Sergeant dropped Gravy");
            var second = Foes(c)[1];
            Assert.AreEqual("Attack lost: Gravy and the Strays is down", second.Intent.Text);
            Assert.IsNull(second.Intent.Target);
            var events = c.EnemyStep().Events;
            var lost = events.First(e => e.Type == "attackLost");
            Assert.IsNull(lost.Text, "the log keeps one line, the enemyAct one");
            Assert.AreEqual("Gravy and the Strays", lost.Get<string>("ally"));
            Assert.AreEqual("Whistle Sergeant: Attack lost: Gravy and the Strays is down", events.First(e => e.Type == "enemyAct").Text);
            Assert.IsTrue(first.Ok);
        }

        [Test]
        public void TouchMeImStaticGivesFeedbackOnceWhenTheSecondAttackIsLostBeforeItsFirstHit()
        {
            var c = GravyAgainstTwoSergeants(new[] { "gravy", "touchMeImStatic" });
            Play(c, "gravy");
            Play(c, "touchMeImStatic");
            int before = Feedback(c);
            c.EndTurn();
            c.EnemyPhase();
            Assert.IsNull(c.Snapshot().Ally);
            Assert.AreEqual(1, Feedback(c) - before, "only the attack that started counts");
        }

        // ---- intentions -------------------------------------------------------

        [Test]
        public void BraceToTheOthersWithNobodyElseAliveEmitsNothing()
        {
            var c = MakeCombat(new[] { "hit" }, Stage(Foe("soundBaffle")));
            Assert.AreEqual(0, Cycle(c).Count(e => e.Type == "enemyBrace"));
        }

        [Test]
        public void ABaffleAloneShowsAndLogsANeutralIntentInsteadOfABraceForTheOthers()
        {
            var c = MakeCombat(new[] { "hit" }, Stage(Foe("soundBaffle")));
            Assert.AreEqual("Holds still", Foes(c)[0].Intent.Text);
            Assert.AreEqual("idle", Foes(c)[0].Intent.Kind);
            var act = Cycle(c).First(e => e.Type == "enemyAct");
            Assert.AreEqual("Sound Baffle: Holds still", act.Text);
            Assert.AreEqual("idle", act.Get<string>("kind"));
            var withOthers = MakeCombat(new[] { "hit" }, Stage(Foe("soundBaffle"), Foe("patrolRecruit")));
            Assert.AreEqual("Brace 15 to the others", Foes(withOthers)[0].Intent.Text);
        }

        [Test]
        public void IntentTextsOfTheNewKinds()
        {
            Assert.AreEqual("Attack 4×2", Enemies.IntentText(Intent.Of(IntentKind.Attack, 4, times: 2), 4));
            Assert.AreEqual("Attack 6", Enemies.IntentText(Intent.Of(IntentKind.Attack, 6), 6));
            Assert.AreEqual("Brace 8", Enemies.IntentText(Intent.Of(IntentKind.Brace, 8, to: "self")));
            Assert.AreEqual("Brace 8 to all enemies", Enemies.IntentText(Intent.Of(IntentKind.Brace, 8, to: "all")));
            Assert.AreEqual("Brace 15 to the others", Enemies.IntentText(Intent.Of(IntentKind.Brace, 15, to: "others")));
            Assert.AreEqual("Static: 1 Static in your discard", Enemies.IntentText(Intent.Of(IntentKind.Static, 1)));
            Assert.AreEqual("Winding up", Enemies.IntentText(Intent.Of(IntentKind.Windup)));
            Assert.AreEqual("Holds still", Enemies.IntentText(Intent.Of(IntentKind.Idle)));
            Assert.AreEqual("Attack lost: the ally is down", Enemies.IntentText(Intent.Of(IntentKind.AttackLost)));
            Assert.AreEqual("Attack lost: the ally is down and Brace 5", Enemies.IntentText(Intent.Of(IntentKind.AttackLost, brace: 5)));
            Assert.AreEqual("Cadence 2 to all enemies", Enemies.IntentText(Intent.Of(IntentKind.Cadence, 2, all: true)));
            Assert.AreEqual("Mute 1 on you", Enemies.IntentText(Intent.Of(IntentKind.Mute, 1)));
        }

        // ---- Brace donné aux ennemis -----------------------------------------

        [Test]
        public void BraceToSelfStaysOnTheEnemyThroughThePlayerTurnThenGoesAtTheNextEnemyPhase()
        {
            var c = MakeCombat(new[] { "hit" }, Stage(Foe("riotSquad")));
            Assert.AreEqual("Brace 8", Foes(c)[0].Intent.Text);
            var events = Cycle(c);
            Assert.IsTrue(events.Any(e => e.Type == "enemyBrace" && e.Text == "Riot Squad gives 8 Brace to itself"));
            Assert.AreEqual(8, Foes(c)[0].Brace);
            Cycle(c);
            Assert.AreEqual(0, Foes(c)[0].Brace, "the attack turn starts without Brace");
        }

        [Test]
        public void BraceToAllEnemiesIncludesTheGiverAndTheReceiverKeepsItPastItsOwnAction()
        {
            var c = MakeCombat(new[] { "hit" }, Stage(Foe("lineOverseer"), Foe("patrolRecruit")));
            Cycle(c);
            var foes = Foes(c);
            Assert.AreEqual(8, foes[0].Brace, "the giver is covered too");
            Assert.AreEqual(8, foes[1].Brace, "the Recruit acted after the Overseer and kept the Brace");
        }

        [Test]
        public void BraceToTheOthersSkipsTheGiverAndIsSpentAsDamageAbsorbed()
        {
            var c = MakeCombat(Hits, Stage(Foe("soundBaffle"), Foe("leashedHound", 100)));
            Cycle(c);
            var foes = Foes(c);
            Assert.AreEqual(0, foes[0].Brace);
            Assert.AreEqual(15, foes[1].Brace);
            var result = Play(c, "hit", foes[1].Uid);
            Assert.AreEqual(3, result.Events.First(e => e.Type == "damage").Get<int>("absorbed"), "a hit of 6 is halved by the Baffle, then absorbed by the Brace");
            Assert.AreEqual(100, Foes(c)[1].Voice);
        }

        [Test]
        public void BraceGivenByAnEnemyThatActsLastIsKeptToo()
        {
            var c = MakeCombat(new[] { "hit" }, Stage(Foe("patrolRecruit"), Foe("lineOverseer")));
            Cycle(c);
            Assert.AreEqual(new[] { 8, 8 }, Foes(c).Select(e => e.Brace).ToArray());
        }

        // ---- Static, windup, cadence -----------------------------------------

        [Test]
        public void StaticAddsItsCountToTheDiscardPileAndLogsAReadableEvent()
        {
            var c = MakeCombat(new[] { "hit" }, Stage(Foe("loudspeakerPost")));
            Assert.AreEqual("Static: 1 Static in your discard", Foes(c)[0].Intent.Text);
            var added = Cycle(c).First(e => e.Type == "static");
            Assert.AreEqual("Loudspeaker Post: 1 Static join your discard pile", added.Text);
            Assert.AreEqual(1, added.Get<int>("count"));
            Assert.AreEqual(1, StaticCount(c));
            Assert.AreEqual("Attack 9", Foes(c)[0].Intent.Text);
        }

        [Test]
        public void WindupDoesNothingTwiceThenThePressHitsFor30()
        {
            var c = MakeCombat(new[] { "hit" }, Stage(Foe("stampingPress")), voice: LowVoice);
            Assert.AreEqual("Winding up", Foes(c)[0].Intent.Text);
            Assert.AreEqual(0, HitsOnPlayer(Cycle(c)).Count);
            Assert.AreEqual("Winding up", Foes(c)[0].Intent.Text);
            Assert.AreEqual(0, HitsOnPlayer(Cycle(c)).Count);
            Assert.AreEqual(LowVoice, c.Snapshot().Player.Voice);
            Assert.AreEqual("Attack 30", Foes(c)[0].Intent.Text);
            Cycle(c);
            Assert.AreEqual(30, c.Snapshot().Player.Voice);
        }

        [Test]
        public void CadenceWithAllReachesEveryLivingEnemyTheGiverIncluded()
        {
            var c = MakeCombat(new[] { "hit" }, Stage(Foe("shiftBell"), Foe("patrolRecruit"), Foe("curfewSiren", 3)), voice: 200);
            Play(c, "hit", Foes(c)[2].Uid);
            Assert.AreEqual(2, Foes(c).Count, "the Siren is down");
            Cycle(c);
            Assert.AreEqual(new[] { 0, 0 }, Foes(c).Select(e => e.Cadence).ToArray(), "the Bell only lulls first");
            var events = Cycle(c);
            Assert.AreEqual(new[] { 2, 2 }, Foes(c).Select(e => e.Cadence).ToArray());
            Assert.IsTrue(events.Any(e => e.Type == "cadence"));
            Assert.AreEqual("Attack 12", Foes(c)[1].Intent.Text, "Cadence 2 raises the next Recruit attack");
        }

        // ---- Mute sur le joueur ----------------------------------------------

        [Test]
        public void MuteFromAnEnemyScalesTheDamageTheChampionDealsThenWearsOffAtTheEndOfHerTurn()
        {
            var c = MakeCombat(Hits, Stage(Foe("smileOfficer")));
            Assert.AreEqual("Mute 1 on you", Foes(c)[0].Intent.Text);
            Assert.AreEqual(0, c.Snapshot().Player.Mute);
            var events = Cycle(c);
            Assert.IsTrue(events.Any(e => e.Type == "status" && e.Text == "Smile Officer gives Rasp Mute 1"));
            Assert.AreEqual(1, c.Snapshot().Player.Mute);
            int before = Foes(c)[0].Voice;
            Play(c, "hit");
            Assert.AreEqual(before - Floor(HitDamage * Constants.MuteFactor), Foes(c)[0].Voice);
            c.EndTurn();
            Assert.AreEqual(0, c.Snapshot().Player.Mute, "one turn of Mute");
            c.EnemyPhase();
            c.StartTurn();
            int full = Foes(c)[0].Voice;
            Play(c, "hit");
            Assert.AreEqual(full - HitDamage, Foes(c)[0].Voice, "the attack turn of the Officer leaves no Mute");
        }

        [Test]
        public void MuteLeavesTheAllyHitsInFullTheGravyBiteDeals3UnderMute1()
        {
            var c = MakeCombat(new[] { "gravy" }, Stage(Foe("smileOfficer")));
            Play(c, "gravy");
            int before = Foes(c)[0].Voice;
            Cycle(c);
            Assert.AreEqual(1, c.Snapshot().Player.Mute);
            Assert.AreEqual(3, before - Foes(c)[0].Voice);
        }

        [Test]
        public void MuteBySourceACardTheChampionPlaysIsReduced()
        {
            var c = Keena(new[] { "cover", "cover", "cover", "cover", "cover", "hit" }, MutedStage);
            Cycle(c);
            Assert.AreEqual(1, c.Snapshot().Player.Mute);
            int before = Foes(c)[0].Voice;
            Play(c, "hit");
            Assert.AreEqual(Floor(HitDamage * Constants.MuteFactor), before - Foes(c)[0].Voice);
        }

        [Test]
        public void MuteBySourceTheEtherealAnthemHitsInFull()
        {
            var c = Keena(new[] { "ethereal", "cover", "cover", "cover", "cover", "wake", "cover", "cover", "cover", "cover" }, MutedStage);
            Play(c, "ethereal");
            Cycle(c);
            Assert.AreEqual(1, c.Snapshot().Player.Mute);
            int before = Foes(c)[0].Voice;
            Play(c, "wake");
            ChooseCard(c, "cover");
            Assert.AreEqual(EtherealHit, before - Foes(c)[0].Voice);
        }

        [Test]
        public void MuteBySourceNualaAndTheRequiemSheFollowsHitInFull()
        {
            var c = Keena(new[] { "nuala", "cover", "cover", "cover", "cover", "wake", "lastRites", "cover", "cover", "cover" }, MutedStage);
            Play(c, "nuala");
            Cycle(c);
            Assert.AreEqual(1, c.Snapshot().Player.Mute);
            int before = Foes(c)[0].Voice;
            Play(c, "wake");
            ChooseCard(c, "lastRites");
            Assert.AreEqual(LastRitesRequiem + NualaHit, before - Foes(c)[0].Voice);
        }

        [Test]
        public void MuteBySourceTheRequiemOfACardSorrelMakesTheChampionDiscardHitsInFull()
        {
            var c = Keena(new[] { "sorrel", "cover", "cover", "cover", "cover", "lastRites", "cover", "cover", "cover", "cover" }, MutedStage);
            Play(c, "sorrel");
            Cycle(c);
            Assert.AreEqual("choosing", c.Snapshot().State, "Sorrel opened her discard at the start of the muted turn");
            Assert.AreEqual(1, c.Snapshot().Player.Mute);
            int before = Foes(c)[0].Voice;
            ChooseCard(c, "lastRites");
            Assert.AreEqual(LastRitesRequiem, before - Foes(c)[0].Voice);
        }

        [Test]
        public void MuteBySourceTheRequiemBurnedBySeizeHitsInFull()
        {
            var deck = Repeat("cover", 2 * Constants.HandSize).Concat(Repeat("lastRites", Constants.HandSize)).ToArray();
            var c = Keena(deck, Stage(Foe("bailiff"), Foe("smileOfficer"), Foe("smileOfficer"), Foe("smileOfficer")), SeizeTestVoice);
            for (int i = 0; i < 2; i++) Cycle(c);
            c.EndTurn();
            int before = Foes(c)[0].Voice;
            int muteAtSeize = 0;
            for (; ; )
            {
                int mute = c.Snapshot().Player.Mute;
                var step = c.EnemyStep();
                if (!step.Ok) break;
                if (step.Events.Any(e => e.Type == "seize" && e.Get<string>("cardId") == "lastRites")) muteAtSeize = mute;
                if (step.Done) break;
            }
            Assert.Greater(muteAtSeize, 0, "Mute is active when Seize burns the Requiem");
            Assert.AreEqual(LastRitesRequiem, before - Foes(c)[0].Voice);
        }

        [Test]
        public void MuteBySourceTheGravyHowlHitsInFull()
        {
            var stage = Stage(Foe("smileOfficer", 200), Foe("patrolRecruit", 200));
            var c = MakeCombat(new[] { "gravy", "cover", "cover", "cover", "cover", "turnItUp" }, stage, voice: 200);
            Play(c, "gravy");
            Cycle(c);
            Assert.AreEqual(1, c.Snapshot().Player.Mute);
            var howl = Play(c, "turnItUp").Events.Last(e => e.Type == "allyAct");
            Assert.AreEqual(2 * GravyHowl, howl.Get<int>("total"));
        }

        [Test]
        public void MuteStacksWithCrackUnderOneFinalFloor()
        {
            var c = MakeCombat(new[] { "cover", "cover", "cover", "cover", "cover", "detune", "hit" }, Stage(Foe("smileOfficer")));
            Cycle(c);
            Assert.AreEqual(1, c.Snapshot().Player.Mute);
            Play(c, "detune");
            int before = Foes(c)[0].Voice;
            Assert.Greater(Foes(c)[0].Crack, 0, "precondition: Detune cracks");
            Play(c, "hit");
            Assert.AreEqual(Floor(HitDamage * Constants.CrackFactor * Constants.MuteFactor), before - Foes(c)[0].Voice);
        }

        // ---- Muffles ---------------------------------------------------------

        [Test]
        public void ALivingSoundBaffleHalvesEveryHitItselfIncludedAndSaysSo()
        {
            var c = MakeCombat(new[] { "hit", "hit" }, Stage(Foe("soundBaffle"), Foe("patrolRecruit")));
            var foes = Foes(c);
            Assert.IsTrue(foes[0].Muffles);
            Assert.IsFalse(foes[1].Muffles);
            Play(c, "hit", foes[1].Uid);
            Play(c, "hit", foes[0].Uid);
            Assert.AreEqual(Big - Floor(HitDamage * Constants.MuffleFactor), Foes(c)[1].Voice);
            Assert.AreEqual(Big - Floor(HitDamage * Constants.MuffleFactor), Foes(c)[0].Voice);
        }

        [Test]
        public void AVolleyReadsTheBaffleAtEachReleaseTheSecondOneIsFullOnceTheBaffleIsAt0()
        {
            var c = MakeCombat(new[] { "loFi", "loFi", "everySpeaker", "kickThePedal" }, Stage(Foe("patrolRecruit"), Foe("soundBaffle", 1)));
            Play(c, "loFi");
            Play(c, "loFi");
            Play(c, "everySpeaker");
            int perRelease = 9 * 2;
            Play(c, "kickThePedal", Foes(c)[0].Uid);
            Assert.AreEqual(1, Foes(c).Count, "the Baffle fell");
            Assert.AreEqual(Big - Floor(perRelease * Constants.MuffleFactor) - perRelease - 4, Foes(c)[0].Voice);
        }

        [Test]
        public void RequiemOfAshesUnderABaffleThatSurvivesGivesTheSameResultInBothEnemyOrders()
        {
            (string Id, int Dealt)[] Dealt(params string[] ids)
            {
                var c = Keena(new[] { "ashes" }, ids.Select(id => Foe(id)).ToArray());
                Play(c, "ashes", Foes(c).First(e => e.Id == "patrolRecruit").Uid);
                return Foes(c).Select(e => (e.Id, Big - e.Voice)).OrderBy(x => x.Id, StringComparer.Ordinal).ToArray();
            }
            int hit = Floor(3 * Constants.MuffleFactor);
            var expected = new[] { ("patrolRecruit", hit * 2), ("soundBaffle", hit) };
            Assert.AreEqual(Dealt("patrolRecruit", "soundBaffle"), Dealt("soundBaffle", "patrolRecruit"));
            Assert.AreEqual(expected, Dealt("soundBaffle", "patrolRecruit"));
        }

        [Test]
        public void MufflesEndsWhenTheBaffleFalls()
        {
            var c = MakeCombat(new[] { "hit", "hit" }, Stage(Foe("soundBaffle", 3), Foe("patrolRecruit")));
            var foes = Foes(c);
            Play(c, "hit", foes[0].Uid);
            Assert.AreEqual(1, Foes(c).Count, "a halved hit of 3 was enough to drop the Baffle");
            Play(c, "hit", foes[1].Uid);
            Assert.AreEqual(Big - HitDamage, Foes(c)[0].Voice);
        }

        [Test]
        public void AnAreaHitReadsTheBaffleOnceABafflePlacedFirstAndKilledByTheHitStillMufflesTheOthers()
        {
            var c = Keena(new[] { "aDesert" }, Stage(Foe("soundBaffle", 1), Foe("patrolRecruit")));
            Play(c, "aDesert");
            Assert.AreEqual(1, Foes(c).Count, "the Baffle fell");
            Assert.AreEqual(Big - Floor(DesertHit * Constants.MuffleFactor), Foes(c)[0].Voice);
        }

        [Test]
        public void AGoLoudReleaseReadsTheBaffleOnceTheRecruitBehindABaffleThatFallsIsMuffledToo()
        {
            var c = MakeCombat(new[] { "loFi", "loFi", "everySpeaker", "kickThePedal" }, Stage(Foe("soundBaffle", 1), Foe("patrolRecruit")));
            Play(c, "loFi");
            Play(c, "loFi");
            Play(c, "everySpeaker");
            int perRelease = 9 * 2;
            Play(c, "kickThePedal", Foes(c)[1].Uid);
            Assert.AreEqual(1, Foes(c).Count, "the Baffle fell");
            Assert.AreEqual(Big - Floor(perRelease * Constants.MuffleFactor) - perRelease - 4, Foes(c)[0].Voice);
        }

        // ---- deux ennemis de même id -----------------------------------------

        [Test]
        public void TwoLeashedHoundsHaveTheirOwnUidAndAreTargetedOneAtATime()
        {
            var c = MakeCombat(new[] { "hit", "hit" }, Stage(Foe("leashedHound"), Foe("leashedHound")));
            var foes = Foes(c);
            Assert.AreNotEqual(foes[0].Uid, foes[1].Uid);
            Assert.AreEqual(foes[0].Id, foes[1].Id);
            Play(c, "hit", foes[1].Uid);
            Assert.AreEqual(Big, ByName(c, Hound)[0].Voice);
            Assert.AreEqual(Big - HitDamage, ByName(c, Hound)[1].Voice);
            Assert.IsFalse(c.PlayCard(c.Snapshot().Hand[0].Uid, null).Ok, "two targets: one must be chosen");
        }

        [Test]
        public void EachHoundAttacksTwiceFourHitsOf4OnTheChampion()
        {
            var c = MakeCombat(new[] { "hit" }, Stage(Foe("leashedHound"), Foe("leashedHound")), voice: LowVoice);
            Assert.AreEqual(4, HitsOnPlayer(Cycle(c)).Count);
            Assert.AreEqual(44, c.Snapshot().Player.Voice);
        }
    }
}
