using System.Linq;
using NUnit.Framework;
using Lullbreakers.Engine;
using Lullbreakers.Game;

namespace Lullbreakers.Game.Tests
{
    public class GameSessionTests
    {
        /// <summary>Assez de Voix pour avancer loin, pas assez pour qu un bot qui tourne en rond ne finisse jamais.</summary>
        private const int SafeVoice = 400;
        private const int Guard = 3000;

        /// <summary>Joue la partie avec un bot minimal : première carte jouable, première porte, première option.</summary>
        public static void AutoPlay(GameSession s, int maxActions = Guard)
        {
            var run = s.Run;
            for (int i = 0; i < maxActions && run.Stage != MapStage.End; i++)
            {
                bool ok;
                switch (run.Stage)
                {
                    case MapStage.Crossroad: ok = s.ChooseDoor(i % run.Doors.Count); break;
                    case MapStage.Combat: ok = Combat(s); break;
                    case MapStage.Reward: ok = s.ClaimReward(run.RewardChoices.FirstOrDefault()); break;
                    case MapStage.Campfire: ok = run.CampfireDone ? s.LeaveCampfire() : s.Rest(); break;
                    case MapStage.Fence: ok = s.LeaveStep(); break;
                    case MapStage.Halt: ok = Halt(s); break;
                    case MapStage.Scene: ok = s.ChooseScene("gold"); break;
                    default: ok = Event(s); break;
                }
                Assert.IsTrue(ok, $"action refusée à l'étape {run.Stage}");
            }
        }

        private static bool Halt(GameSession s)
        {
            var run = s.Run;
            if (run.HaltPhase == HaltPhases.Pick) return s.PickHaltCard(run.RewardChoices[0]);
            if (run.HaltPhase == HaltPhases.Remove) return s.HaltRemoveCard(run.Deck[0].Uid);
            return s.ChooseHaltGift(GiftIndex(run));
        }

        private static int GiftIndex(MapRun run) => run.HaltNumber == 1 ? 0 : 2;

        private static bool Combat(GameSession s)
        {
            var combat = s.Run.Combat;
            var snap = combat.Snapshot();
            if (snap.State == "choosing") return s.Choose(snap.Choice.Options[0]);
            var card = snap.Hand.FirstOrDefault(c => c.Playable);
            if (card != null) return s.PlayCard(card.Uid, card.NeedsTarget ? snap.Enemies[0].Uid : null);
            return s.EndTurn();
        }

        private static bool Event(GameSession s)
        {
            var run = s.Run;
            if (run.EventPhase == EventPhases.PickCard) return s.PickEventCard(run.RewardChoices.FirstOrDefault());
            if (run.EventPhase == EventPhases.RemoveCard) return s.EventRemoveCard(run.Deck[0].Uid);
            return s.LeaveStep();
        }

        [Test]
        public void AFullRunEndsInVictoryOrDefeat()
        {
            foreach (string champion in Cards.Champions.Keys)
            {
                var s = new GameSession(7, champion, SafeVoice);
                AutoPlay(s);
                Assert.AreEqual(MapStage.End, s.Run.Stage, champion);
                Assert.IsNotNull(s.Run.Result);
            }
        }

        [Test]
        public void SavingAndRestoringReplaysTheSameState()
        {
            var s = new GameSession(11, "rasp", SafeVoice);
            AutoPlay(s, 120);
            var back = GameSession.Restore(s.Serialize());
            Assert.IsNotNull(back);
            Assert.AreEqual((s.Run.Stage, s.Run.Voice, s.Run.Gold, s.Run.Deck.Count, s.Run.Crossroad, s.Run.District),
                (back.Run.Stage, back.Run.Voice, back.Run.Gold, back.Run.Deck.Count, back.Run.Crossroad, back.Run.District));
            if (s.Run.Stage == MapStage.Combat)
                Assert.AreEqual(s.Run.Combat.Snapshot().Hand.Select(c => c.Uid), back.Run.Combat.Snapshot().Hand.Select(c => c.Uid));
            AutoPlay(back, 5);
        }

        [Test]
        public void ABrokenSaveIsRefused()
        {
            Assert.IsNull(GameSession.Restore(null));
            Assert.IsNull(GameSession.Restore("garbage"));
            Assert.IsNull(GameSession.Restore("v1|1|nobody|-|"));
            Assert.IsNull(GameSession.Restore("v1|1|rasp|-|door:0;door:0"));
        }

        [Test]
        public void ARefusedActionIsNotRecorded()
        {
            var s = new GameSession(3, "rasp");
            Assert.IsFalse(s.EndTurn());
            Assert.IsFalse(s.Rest());
            Assert.AreEqual(0, s.ActionCount);
            Assert.IsTrue(s.ChooseDoor(0));
            Assert.AreEqual(1, s.ActionCount);
        }

        [Test]
        public void TheLogKeepsTheLatestLines()
        {
            var s = new GameSession(5, "rasp", SafeVoice);
            AutoPlay(s, 60);
            Assert.LessOrEqual(s.Log.Count, GameSession.LogLimit);
        }
    }
}
