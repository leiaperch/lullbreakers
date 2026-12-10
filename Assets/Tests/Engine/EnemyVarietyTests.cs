using System.Linq;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Ennemis de la run complète : pools par quartier, Clean-Up Crew, Quota Foreman, Assembly Line, Spokespeople, Silencer, Furnace Warden, The Lull.</summary>
    public class EnemyVarietyTests
    {
        private const int PlayerVoice = 1000;
        private const int FourHits = 4;
        private const int HitDamage = 6;
        private const int PhaseOneVoice = 205;
        private static readonly string[] Hits = Repeat("hit", 12);

        private static Combat Fight(params EnemySpec[] enemies) => MakeCombat(Hits, enemies, voice: PlayerVoice);

        private static string KindOf(Combat c, int index = 0) => c.Snapshot().Enemies[index].Intent.Kind;

        private static void PlayHits(Combat c, int count, string targetUid = null)
        {
            for (int i = 0; i < count; i++) Play(c, "hit", targetUid);
        }

        [Test]
        public void EveryDistrictHasFiveOrdinaryTwoEliteAndOneBossPool()
        {
            Assert.AreEqual(3, Enemies.DistrictPools.Count);
            foreach (var district in Enemies.DistrictPools)
            {
                Assert.AreEqual(5, district[Enemies.PoolKind.Ordinary].Length);
                Assert.AreEqual(2, district[Enemies.PoolKind.Elite].Length);
                Assert.AreEqual(1, district[Enemies.PoolKind.Boss].Length);
                foreach (var fight in district.Values.SelectMany(p => p))
                {
                    Assert.IsTrue(fight.All(Enemies.ById.ContainsKey), string.Join(",", fight));
                    Assert.IsNotNull(Fight(fight.Select(id => new EnemySpec(id)).ToArray()).Snapshot());
                }
            }
        }

        [Test]
        public void EachDistrictEndsOnItsOwnBoss()
        {
            var bosses = Enemies.DistrictPools.Select(d => d[Enemies.PoolKind.Boss][0][0]).ToArray();
            CollectionAssert.AreEqual(new[] { "bailiff", "furnaceWarden", "theLull" }, bosses);
            Assert.IsTrue(bosses.All(id => Enemies.ById[id].Boss));
        }

        [Test]
        public void TheThreeCombatRunKeepsItsOwnPools()
        {
            CollectionAssert.AreEqual(new[] { "bailiff" }, Enemies.EncounterPools[2][0]);
        }

        [Test]
        public void TheCrewAlternatesSweepAndAttackInOppositeOrder()
        {
            var c = Fight("cleanUpA", "cleanUpB");
            Assert.AreEqual((IntentKind.Sweep, IntentKind.Attack), (KindOf(c, 0), KindOf(c, 1)));
            Cycle(c);
            Assert.AreEqual((IntentKind.Attack, IntentKind.Sweep), (KindOf(c, 0), KindOf(c, 1)));
        }

        [Test]
        public void ASoleCrewMemberKeepsAlternating()
        {
            var c = Fight("cleanUpB");
            Assert.AreEqual(IntentKind.Attack, KindOf(c));
            Cycle(c);
            Assert.AreEqual(IntentKind.Sweep, KindOf(c));
            Cycle(c);
            Assert.AreEqual(IntentKind.Attack, KindOf(c));
        }

        [Test]
        public void TheForemanAnnouncesAndPunishesAShortTurn()
        {
            var c = Fight("quotaForeman");
            StringAssert.Contains("Watching: 3 cards", c.Snapshot().Enemies[0].Intent.Text);
            PlayHits(c, 2);
            Cycle(c);
            Assert.AreEqual(3, c.Snapshot().Enemies[0].Cadence);
            StringAssert.StartsWith("Attack 13", c.Snapshot().Enemies[0].Intent.Text);
        }

        [Test]
        public void TheForemanLeavesThreeCardsAlone()
        {
            var c = Fight("quotaForeman");
            PlayHits(c, 3);
            Cycle(c);
            Assert.AreEqual(0, c.Snapshot().Enemies[0].Cadence);
        }

        [Test]
        public void TheForemanCadenceAccumulates()
        {
            var c = Fight("quotaForeman");
            Cycle(c);
            Cycle(c);
            Assert.AreEqual(6, c.Snapshot().Enemies[0].Cadence);
        }

        [Test]
        public void TheAssemblyLineRunsOneStationPerTurnInOrder()
        {
            var c = Fight("assemblyLine");
            var seen = new[] { KindOf(c), Next(c), Next(c), Next(c) };
            CollectionAssert.AreEqual(new[] { IntentKind.Attack, IntentKind.Static, IntentKind.Sweep, IntentKind.Attack }, seen);
            Assert.AreEqual(1, c.Snapshot().Enemies.Count);
        }

        private static string Next(Combat c)
        {
            Cycle(c);
            return KindOf(c);
        }

        [Test]
        public void TheSpokespeopleAttackDoubleWhileBothStand()
        {
            var c = Fight("spokespeopleA", "spokespeopleB");
            StringAssert.StartsWith("Attack 12", c.Snapshot().Enemies[0].Intent.Text);
        }

        [Test]
        public void TheSurvivorSpeaksAloneWithCadenceFour()
        {
            var c = MakeCombat(Hits, new[] { new EnemySpec("spokespeopleA"), new EnemySpec("spokespeopleB", 1) }, voice: PlayerVoice);
            string weak = c.Snapshot().Enemies[1].Uid;
            Play(c, "hit", weak);
            var left = c.Snapshot().Enemies;
            Assert.AreEqual(1, left.Count);
            Assert.AreEqual(4, left[0].Cadence);
            StringAssert.StartsWith("Attack 10", left[0].Intent.Text);
        }

        [Test]
        public void TheSilencerCallsATotalLullEveryThirdTurn()
        {
            var c = Fight("silencer");
            var kinds = new[] { KindOf(c), Next(c), Next(c) };
            CollectionAssert.AreEqual(new[] { IntentKind.Attack, IntentKind.Attack, IntentKind.TotalLull }, kinds);
            Cycle(c);
            var player = c.Snapshot().Player;
            Assert.AreEqual(2, player.Lull);
            Assert.AreEqual(Constants.BeatsPerTurn - 2, player.Beats);
        }

        [Test]
        public void LullNeverRemovesMoreThanTwoBeatsInATurn()
        {
            var c = Fight("silencer", "silencer");
            Cycle(c);
            Cycle(c);
            Cycle(c);
            var player = c.Snapshot().Player;
            Assert.AreEqual(Constants.LullMaxPerTurn, player.Lull);
            Assert.AreEqual(Constants.BeatsPerTurn - Constants.LullMaxPerTurn, player.Beats);
        }

        [Test]
        public void TheWardenHeatsUpEveryEnemyTurn()
        {
            var c = Fight("furnaceWarden");
            Assert.AreEqual(1, c.Snapshot().Enemies[0].Heat);
            StringAssert.StartsWith("Attack 10", c.Snapshot().Enemies[0].Intent.Text);
            Cycle(c);
            Assert.AreEqual(PlayerVoice - 10, c.Voice);
            Assert.AreEqual(2, c.Snapshot().Enemies[0].Heat);
            Cycle(c);
            Assert.AreEqual(3, c.Snapshot().Enemies[0].Heat);
        }

        [Test]
        public void AFullBarRemovesTwoHeat()
        {
            var c = Fight("furnaceWarden");
            Cycle(c);
            Cycle(c);
            PlayHits(c, FourHits);
            Cycle(c);
            Assert.AreEqual(2, c.Snapshot().Enemies[0].Heat);
        }

        [Test]
        public void HeatNeverGoesBelowZero()
        {
            var c = Fight("furnaceWarden");
            PlayHits(c, FourHits);
            Cycle(c);
            Assert.AreEqual(2, c.Snapshot().Enemies[0].Heat);
        }

        [Test]
        public void SlagReplacesTheFourthIntent()
        {
            var c = Fight("furnaceWarden");
            var kinds = new[] { KindOf(c), Next(c), Next(c), Next(c) };
            Assert.AreEqual(IntentKind.Slag, kinds[3]);
            Assert.AreNotEqual(IntentKind.Slag, kinds[2]);
        }

        [Test]
        public void TheLullStartsInItsFirstPhaseWithStaticAndAttack()
        {
            var c = Fight("theLull");
            var e = c.Snapshot().Enemies[0];
            Assert.AreEqual("Announcements", e.Phase);
            StringAssert.Contains("Static", e.Intent.Text);
            StringAssert.Contains("Attack 12", e.Intent.Text);
        }

        [Test]
        public void TheLullChangesPhaseWhenItsVoiceDrops()
        {
            var c = Fight(new EnemySpec("theLull", PhaseOneVoice));
            Assert.AreEqual("Announcements", c.Snapshot().Enemies[0].Phase);
            Play(c, "hit");
            var e = c.Snapshot().Enemies[0];
            Assert.Less(e.Voice, 201);
            Assert.AreEqual("Silence", e.Phase);
            StringAssert.Contains("Lull 1", e.Intent.Text);
            StringAssert.Contains("Attack 18", e.Intent.Text);
        }

        [Test]
        public void TheLullFinalPhaseAttacksOneTurnInTwo()
        {
            var c = Fight(new EnemySpec("theLull", 50));
            Assert.AreEqual("Switchover", c.Snapshot().Enemies[0].Phase);
            var kinds = new[] { KindOf(c), Next(c), Next(c), Next(c) };
            CollectionAssert.AreEqual(new[] { IntentKind.Attack, IntentKind.Idle, IntentKind.Attack, IntentKind.Idle }, kinds);
        }

        [Test]
        public void TheLullSecondPhasePutsTheLullOnTheNextTurn()
        {
            var c = Fight(new EnemySpec("theLull", 150));
            Cycle(c);
            Assert.AreEqual(1, c.Snapshot().Player.Lull);
        }
    }
}
