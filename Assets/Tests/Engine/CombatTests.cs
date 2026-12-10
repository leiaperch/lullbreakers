using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Traduction de proto/test/combat.test.js.</summary>
    public class CombatTests
    {
        private static EnemySpec[] Pair(string a, int voiceA, string b, int voiceB) =>
            new[] { new EnemySpec(a, voiceA), new EnemySpec(b, voiceB) };

        private static EnemySpec[] One(string id, int voice) => new[] { new EnemySpec(id, voice) };

        [Test]
        public void FullBarAfterFourBeatsSpentGivesAnAccent()
        {
            var c = MakeCombat(new[] { "hit", "hit", "hit", "hit", "cover" });
            for (int i = 0; i < 4; i++) Play(c, "hit");
            Assert.AreEqual(0, c.Snapshot().Player.Beats);
            var end = c.EndTurn();
            Assert.IsTrue(end.FullBar);
            Assert.IsTrue(end.Events.Any(e => e.Type == "fullBar"));
            c.EnemyPhase();
            c.StartTurn();
            Assert.AreEqual(6, c.Snapshot().Hand.Count);
        }

        [Test]
        public void NoFullBarWhenFewerThanFourBeatsWereSpent()
        {
            var c = MakeCombat(new[] { "hit", "hit", "hit", "cover", "cover" });
            for (int i = 0; i < 3; i++) Play(c, "hit");
            Assert.IsFalse(c.EndTurn().FullBar);
            c.EnemyPhase();
            c.StartTurn();
            Assert.AreEqual(5, c.Snapshot().Hand.Count);
        }

        [Test]
        public void NoFullBarWhenLullLeavesThreeBeatsEvenIfAllAreSpent()
        {
            var c = MakeCombat(Repeat("hit", 12), One("curfewSiren", Big));
            Cycle(c);
            Assert.AreEqual(3, c.Snapshot().Player.Beats);
            for (int i = 0; i < 3; i++) Play(c, "hit");
            Assert.AreEqual(0, c.Snapshot().Player.Beats);
            Assert.IsFalse(c.EndTurn().FullBar);
        }

        [Test]
        public void FeedbackIsCappedAtTen()
        {
            var c = MakeCombat(new[] { "loFi", "loFi", "loFi", "cover" });
            for (int i = 0; i < 3; i++) Play(c, "loFi");
            Assert.AreEqual(10, Feedback(c));
            Assert.AreEqual(3, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void ACardPlayedInQuietAddsOneFeedbackAfterItsEffectHumAddsOneMore()
        {
            var c = MakeCombat(new[] { "cover", "hum", "cover" });
            Play(c, "cover");
            Assert.AreEqual(1, Feedback(c));
            Play(c, "hum");
            Assert.AreEqual(3, Feedback(c));
        }

        [Test]
        public void KickThePedalGoLoudDealsTwiceFeedbackToAllThenFourToTheTargetAndGainsNoFeedback()
        {
            var c = MakeCombat(new[] { "hum", "kickThePedal", "cover" }, Pair("patrolRecruit", 100, "curfewSiren", 100));
            var target = EnemyNamed(c, "Patrol Recruit").Uid;
            Play(c, "hum");
            Assert.AreEqual(2, Feedback(c));
            Play(c, "kickThePedal", target);
            Assert.AreEqual(100 - 4 - 4, VoiceOf(c, "Patrol Recruit"));
            Assert.AreEqual(100 - 4, VoiceOf(c, "Curfew Siren"));
            Assert.AreEqual("loud", Posture(c));
            Assert.AreEqual(0, Feedback(c));
            Play(c, "cover");
            Assert.AreEqual(0, Feedback(c), "no Feedback is gained in Loud");
        }

        [Test]
        public void RaspReturnsToQuietAtTheEndOfTheTurn()
        {
            var c = MakeCombat(new[] { "kickThePedal" });
            Play(c, "kickThePedal");
            Assert.AreEqual("loud", Posture(c));
            Cycle(c);
            Assert.AreEqual("quiet", Posture(c));
        }

        [Test]
        public void OverloadDoublesTheReleasedFeedback()
        {
            var c = MakeCombat(new[] { "loFi", "loFi", "overload" });
            Play(c, "loFi");
            Play(c, "loFi");
            Assert.AreEqual(8, Feedback(c));
            Play(c, "overload");
            Assert.AreEqual(Big - 8 * 2 * 2, VoiceOf(c, "Patrol Recruit"));
            Assert.AreEqual(3, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void EverySpeakerReleasesTheFeedbackTwiceBeforeItDropsToZero()
        {
            var c = MakeCombat(new[] { "loFi", "loFi", "everySpeaker", "kickThePedal" });
            Play(c, "loFi");
            Play(c, "loFi");
            Play(c, "everySpeaker");
            Assert.AreEqual(9, Feedback(c));
            Play(c, "kickThePedal");
            Assert.AreEqual(Big - 9 * 2 * 2 - 4, VoiceOf(c, "Patrol Recruit"));
            Assert.AreEqual(0, Feedback(c));
        }

        [Test]
        public void OverloadWithEverySpeakerDoublesEachRelease()
        {
            var c = MakeCombat(new[] { "loFi", "loFi", "everySpeaker", "overload" });
            Play(c, "loFi");
            Play(c, "loFi");
            Play(c, "everySpeaker");
            Play(c, "overload");
            Assert.AreEqual(Big - 9 * 2 * 2 * 2, VoiceOf(c, "Patrol Recruit"));
        }

        [Test]
        public void CrackAddsFiftyPercentDamageRoundedDown()
        {
            var c = MakeCombat(new[] { "detune", "hit", "fuzz" });
            Play(c, "detune");
            Assert.AreEqual(1, EnemyNamed(c, "Patrol Recruit").Crack);
            Play(c, "hit");
            Assert.AreEqual(Big - 5 - 9, VoiceOf(c, "Patrol Recruit"));
            Play(c, "fuzz");
            Assert.AreEqual(Big - 5 - 9 - 4 - 4,VoiceOf(c, "Patrol Recruit"));
        }

        [Test]
        public void MuteCutsEnemyDamageByTwentyFivePercentRoundedDownAndWearsOffAfterItsTurn()
        {
            var c = MakeCombat(new[] { "attentionCitizens" });
            Play(c, "attentionCitizens");
            Assert.AreEqual(1, EnemyNamed(c, "Patrol Recruit").Mute);
            Assert.AreEqual("Attack 7", EnemyNamed(c, "Patrol Recruit").Intent.Text);
            Cycle(c);
            Assert.AreEqual(Constants.VoiceOf("rasp") - 7, c.Snapshot().Player.Voice);
            Assert.AreEqual(0, EnemyNamed(c, "Patrol Recruit").Mute);
        }

        [Test]
        public void LullIsCappedAtTwoBeatsPerTurn()
        {
            var siren = new EnemySpec("curfewSiren", Big);
            var c = MakeCombat(new[] { "cover" }, new[] { siren, siren, siren });
            Cycle(c);
            var player = c.Snapshot().Player;
            Assert.AreEqual(2, player.Beats);
            Assert.AreEqual(2, player.Lull);
        }

        [Test]
        public void StaticCannotBePlayedAndComesBackIntoTheHandWhenTheDrawPileIsRebuilt()
        {
            var deck = new[] { "hit", "cover", "cover" };
            var c = MakeCombat(deck, One("bailiff", 64), pad: 0);
            Play(c, "hit");
            Assert.AreEqual(0, c.Snapshot().Piles.Draw, "the whole deck is in hand or discard");
            var events = Cycle(c);
            Assert.IsTrue(events.Any(e => e.Type == "reshuffle"), "the discard pile, Static included, is shuffled back");
            var card = HandCard(c, "static");
            Assert.IsNotNull(card, "a Static is drawn into the next hand");
            Assert.IsFalse(card.Playable);
            Assert.AreEqual("Unplayable", card.Reason);
            Assert.IsFalse(c.PlayCard(card.Uid).Ok);
            Assert.AreEqual(2, StaticCount(c));
            var snap = c.Snapshot();
            Assert.AreEqual(deck.Length + 2, snap.Hand.Count + snap.Piles.Draw + snap.Piles.Discard);
        }

        [Test]
        public void EvictionNoticeFiresOnceThenTheLoopResumes()
        {
            var c = MakeCombat(new[] { "hit", "hit", "cover", "cover", "cover" }, One("bailiff", 64));
            Play(c, "hit");
            Assert.AreEqual("eviction", EnemyNamed(c, "The Bailiff").Intent.Kind);
            Play(c, "hit");
            Cycle(c);
            Assert.AreEqual(2, StaticCount(c));
            Assert.AreEqual("attack", EnemyNamed(c, "The Bailiff").Intent.Kind);
            Cycle(c);
            Cycle(c);
            Assert.AreEqual(2, StaticCount(c), "no second Eviction Notice");
        }

        [Test]
        public void SeizeBurnsACardFromTheLastHand()
        {
            var c = MakeCombat(new[] { "hit", "cover", "cover", "cover", "cover" }, new EnemySpec[] { "bailiff" });
            Cycle(c);
            Cycle(c);
            Assert.AreEqual("seize", EnemyNamed(c, "The Bailiff").Intent.Kind);
            var ids = c.Snapshot().Hand.Select(x => x.Uid).ToList();
            Cycle(c);
            var burned = c.Pile("burn");
            Assert.AreEqual(1, burned.Count);
            Assert.Contains(burned[0].Uid, ids);
        }

        [Test]
        public void WhistleSergeantCallsARecruitWhenAloneAtMostTwice()
        {
            var c = MakeCombat(Repeat("hit", 12), Pair("whistleSergeant", Big, "patrolRecruit", 6));
            Assert.AreEqual("attack", EnemyNamed(c, "Whistle Sergeant").Intent.Kind);
            Play(c, "hit", EnemyNamed(c, "Patrol Recruit").Uid);
            Assert.IsNull(EnemyNamed(c, "Patrol Recruit"));
            Assert.AreEqual("whistle", EnemyNamed(c, "Whistle Sergeant").Intent.Kind);
            Cycle(c);
            Assert.AreEqual(2, c.Snapshot().Enemies.Count, "first call");
            Assert.AreEqual("attack", EnemyNamed(c, "Whistle Sergeant").Intent.Kind);
            KillRecruit(c);
            Assert.AreEqual("whistle", EnemyNamed(c, "Whistle Sergeant").Intent.Kind);
            Cycle(c);
            Assert.AreEqual(2, c.Snapshot().Enemies.Count, "second call");
            KillRecruit(c);
            Assert.AreEqual("attack", EnemyNamed(c, "Whistle Sergeant").Intent.Kind, "no third call");
        }

        private static void KillRecruit(Combat c)
        {
            var uid = EnemyNamed(c, "Patrol Recruit").Uid;
            for (int i = 0; i < 4 && EnemyNamed(c, "Patrol Recruit") != null; i++) Play(c, "hit", uid);
        }

        [Test]
        public void TheAllyActsBeforeTheDrawAtTheStartOfTheTurn()
        {
            var c = MakeCombat(new[] { "gravy" });
            Play(c, "gravy");
            var types = Cycle(c).Select(e => e.Type).ToList();
            Assert.Greater(types.IndexOf("allyAct"), -1);
            Assert.Less(types.IndexOf("allyAct"), types.IndexOf("draw"));
            Assert.AreEqual(Big - 3, VoiceOf(c, "Patrol Recruit"));
        }

        [Test]
        public void NightjarAddsFeedbackAtTheStartOfTheTurnWithoutACardPlayed()
        {
            var c = MakeCombat(new[] { "nightjar" });
            Play(c, "nightjar");
            Cycle(c);
            Assert.AreEqual(1 + 2, Feedback(c));
        }

        [Test]
        public void ASecondAllySendsTheFirstOneToTheDiscardPile()
        {
            var c = MakeCombat(new[] { "gravy", "nightjar" });
            Play(c, "gravy");
            Play(c, "nightjar");
            Assert.AreEqual("nightjar", c.Snapshot().Ally.Id);
            Assert.IsTrue(c.Pile("discard").Any(x => x.Id == "gravy"));
        }

        private static Combat SergeantFight(uint seed) =>
            MakeCombat(new[] { "gravy", "cover" }, Pair("whistleSergeant", Big, "patrolRecruit", Big), seed, pad: 0);

        private static uint FindSeedWhereSergeantTargetsAlly()
        {
            for (uint seed = 1; seed < 500; seed++)
            {
                var c = SergeantFight(seed);
                Play(c, "gravy");
                if (EnemyNamed(c, "Whistle Sergeant").Intent.Target != null) return seed;
            }
            throw new System.InvalidOperationException("no seed found");
        }

        [Test]
        public void AnAllyAtZeroVoiceGoesToTheDiscardPileAndReturnsWithFullVoice()
        {
            var c = SergeantFight(FindSeedWhereSergeantTargetsAlly());
            Play(c, "gravy");
            Assert.AreEqual("Attack 14", EnemyNamed(c, "Whistle Sergeant").Intent.Text);
            Assert.AreEqual("Gravy and the Strays", EnemyNamed(c, "Whistle Sergeant").Intent.Target);
            c.EndTurn();
            c.EnemyPhase();
            Assert.IsNull(c.Snapshot().Ally);
            Assert.IsTrue(c.Pile("discard").Any(x => x.Id == "gravy"));
            c.StartTurn();
            Assert.IsNotNull(HandCard(c, "gravy"), "the discard pile was shuffled back");
            Play(c, "gravy");
            Assert.AreEqual(8, c.Snapshot().Ally.Voice);
        }

        [Test]
        public void TheDrawPileIsRebuiltFromTheDiscardPileWhenEmpty()
        {
            var c = MakeCombat(new[] { "hit", "hit", "hit", "hit", "hit", "cover" }, pad: 0);
            Assert.AreEqual(1, c.Snapshot().Piles.Draw);
            var events = Cycle(c);
            Assert.IsTrue(events.Any(e => e.Type == "reshuffle"));
            var snap = c.Snapshot();
            Assert.AreEqual(5, snap.Hand.Count);
            Assert.AreEqual(6, snap.Hand.Count + snap.Piles.Draw + snap.Piles.Discard);
        }

        [Test]
        public void SlackerGivesAFifthBeatOnlyAfterATurnWithoutGoLoud()
        {
            var c = MakeCombat(new[] { "slacker", "cover", "cover", "cover", "cover", "kickThePedal" });
            Play(c, "slacker");
            Cycle(c);
            Assert.AreEqual(5, c.Snapshot().Player.Beats);
            Play(c, "kickThePedal");
            Cycle(c);
            Assert.AreEqual(4, c.Snapshot().Player.Beats);
        }

        [Test]
        public void SnoozeDrawsTwoExtraCardsNextTurn()
        {
            var c = MakeCombat(new[] { "snooze" });
            Play(c, "snooze");
            Cycle(c);
            Assert.AreEqual(7, c.Snapshot().Hand.Count);
        }

        [Test]
        public void TouchMeImStaticGivesFeedbackForEachEnemyAttackBraceFallsNextTurn()
        {
            var c = MakeCombat(new[] { "touchMeImStatic" });
            Play(c, "touchMeImStatic");
            Assert.AreEqual(8, c.Snapshot().Player.Brace);
            Cycle(c);
            var player = c.Snapshot().Player;
            Assert.AreEqual(2, Feedback(c));
            Assert.AreEqual(0, player.Brace);
            Assert.AreEqual(Constants.VoiceOf("rasp") - 2, player.Voice, "Brace 8 against an Attack 10");
        }

        [Test]
        public void QuietLoudGivesSixBraceOnGoLoud()
        {
            var c = MakeCombat(new[] { "quietLoud", "kickThePedal" });
            Play(c, "quietLoud");
            Play(c, "kickThePedal");
            Assert.AreEqual(6, c.Snapshot().Player.Brace);
        }

        [Test]
        public void BlackStaticSunHitsEveryEnemyInLoudAndOneInQuiet()
        {
            var pair = Pair("patrolRecruit", 100, "curfewSiren", 100);
            var loud = MakeCombat(new[] { "kickThePedal", "blackStaticSun" }, pair);
            Play(loud, "kickThePedal", EnemyNamed(loud, "Patrol Recruit").Uid);
            Play(loud, "blackStaticSun");
            Assert.AreEqual(100 - 4 - 20, VoiceOf(loud, "Patrol Recruit"));
            Assert.AreEqual(100 - 20, VoiceOf(loud, "Curfew Siren"));
            var quiet = MakeCombat(new[] { "blackStaticSun" }, pair);
            Play(quiet, "blackStaticSun", EnemyNamed(quiet, "Curfew Siren").Uid);
            Assert.AreEqual(100, VoiceOf(quiet, "Patrol Recruit"));
            Assert.AreEqual(80, VoiceOf(quiet, "Curfew Siren"));
        }

        [Test]
        public void TheStateMachineRejectsActionsOutOfOrder()
        {
            var c = MakeCombat(new[] { "hit" });
            Assert.IsFalse(c.EnemyPhase().Ok);
            Assert.IsTrue(c.EndTurn().Ok);
            Assert.IsFalse(c.EndTurn().Ok, "no double End Turn");
            Assert.AreEqual("Card not in hand", c.PlayCard(HandCard(c, "hit")?.Uid ?? "x").Reason);
            Assert.AreEqual("bar", c.Snapshot().State);
        }

        [Test]
        public void ACardStillInHandCannotBePlayedOnceTheFightIsOver()
        {
            var c = MakeCombat(new[] { "hit", "cover" }, One("patrolRecruit", 6));
            var cover = HandCard(c, "cover");
            Play(c, "hit");
            Assert.AreEqual("won", c.Result);
            Assert.IsNotNull(HandCard(c, "cover"), "the card is still in the hand");
            var result = c.PlayCard(cover.Uid);
            Assert.IsFalse(result.Ok);
            Assert.AreEqual("Enemies are acting", result.Reason, "refused by the state guard, not by the hand check");
        }

        [Test]
        public void SludgeCostsOneLessInLoud()
        {
            var c = MakeCombat(new[] { "kickThePedal", "sludge" });
            Assert.AreEqual(2, HandCard(c, "sludge").Cost);
            Play(c, "kickThePedal");
            Assert.AreEqual(1, HandCard(c, "sludge").Cost);
        }

        [Test]
        public void WinningEndsTheFightRecordsTheLastBarAndACutOfTheCitySound()
        {
            var items = new List<TrackEvent>();
            var c = MakeCombat(new[] { "hit" }, One("patrolRecruit", 6), onTrack: items.Add);
            var events = Play(c, "hit").Events;
            Assert.AreEqual("won", c.Result);
            Assert.IsTrue(events.Any(e => e.Type == "victory"));
            CollectionAssert.AreEqual(new[] { "bar", "cut" }, items.Select(i => i.Kind));
            Assert.IsFalse(c.EndTurn().Ok);
        }

        [Test]
        public void CrackLosesOneAtTheEndOfTheEnemyTurnSoItLastsOneEnemyAction()
        {
            var c = MakeCombat(new[] { "detune", "detune", "hit" });
            Play(c, "detune");
            Play(c, "detune");
            Assert.AreEqual(2, EnemyNamed(c, "Patrol Recruit").Crack);
            Cycle(c);
            Assert.AreEqual(1, EnemyNamed(c, "Patrol Recruit").Crack);
            Cycle(c);
            Assert.AreEqual(0, EnemyNamed(c, "Patrol Recruit").Crack);
        }

        [Test]
        public void GoLoudLogsTheDamageReallyDealtCrackIncludedBeforeAnyDeath()
        {
            var pair = Pair("patrolRecruit", 10, "curfewSiren", 100);
            var c = MakeCombat(new[] { "detune", "loFi", "turnItUp" }, pair);
            var recruitUid = EnemyNamed(c, "Patrol Recruit").Uid;
            var sirenUid = EnemyNamed(c, "Curfew Siren").Uid;
            Play(c, "detune", recruitUid);
            Play(c, "loFi");
            Assert.AreEqual(5, Feedback(c));
            var events = Play(c, "turnItUp").Events;
            var loud = events.First(e => e.Type == "goLoud");
            Assert.AreEqual(10 * 1.5 + 10, System.Convert.ToDouble(loud.Data["total"]), "Crack raises the Recruit hit to 15, the Siren takes 10");
            CollectionAssert.AreEqual(new[] { recruitUid, sirenUid }, loud.Get<List<string>>("targets"));
            var order = events.Select(e => e.Type).ToList();
            Assert.Less(order.IndexOf("goLoud"), order.IndexOf("enemyDown"));
            Assert.IsNull(EnemyNamed(c, "Patrol Recruit"));
        }

        [Test]
        public void GravyHowlLogsItsTotalAndTheEnemiesItHit()
        {
            var c = MakeCombat(new[] { "gravy", "turnItUp" }, Pair("patrolRecruit", 100, "curfewSiren", 100));
            Play(c, "gravy");
            var events = Play(c, "turnItUp").Events;
            var howl = events.Last(e => e.Type == "allyAct");
            Assert.AreEqual(6, System.Convert.ToInt32(howl.Data["total"]));
            Assert.AreEqual(2, howl.Get<List<string>>("targets").Count);
        }

        [Test]
        public void SeizeNeverBurnsStaticItBurnsTheOrdinaryCardAndNothingWhenNoneIsLeft()
        {
            var c = MakeCombat(new[] { "hit" }, One("bailiff", 64), voice: 200, pad: 0);
            Play(c, "hit");
            UntilSeize(c);
            var events = Cycle(c);
            CollectionAssert.AreEqual(new[] { "hit" }, c.Pile("burn").Select(x => x.Id));
            Assert.IsTrue(events.Any(e => e.Type == "seize" && e.Get<string>("cardId") == "hit"));
            Assert.AreEqual(2, StaticCount(c));
            var nothing = new List<GameEvent>();
            for (int i = 0; i < 6 && nothing.Count == 0; i++) nothing.AddRange(Cycle(c).Where(e => e.Type == "seize"));
            Assert.AreEqual("Seize finds nothing to burn", nothing[0].Text);
            CollectionAssert.AreEqual(new[] { "hit" }, c.Pile("burn").Select(x => x.Id));
        }

        private static void UntilSeize(Combat c)
        {
            for (int i = 0; i < 6 && EnemyNamed(c, "The Bailiff").Intent.Kind != "seize"; i++) Cycle(c);
            Assert.AreEqual("seize", EnemyNamed(c, "The Bailiff").Intent.Kind);
            CollectionAssert.AreEqual(new[] { "hit", "static", "static" }, c.Snapshot().Hand.Select(x => x.Id).OrderBy(x => x, System.StringComparer.Ordinal));
        }
    }
}
