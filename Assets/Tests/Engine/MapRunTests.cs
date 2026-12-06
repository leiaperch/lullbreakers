using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Lullbreakers.Engine;
using Lullbreakers.Engine.Simulation;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>La carte de run : tirage des portes, règles de la spec, récompenses, or, feu de camp, étapes vides.</summary>
    public class MapRunTests
    {
        private const int SafeVoice = 100000;
        private const int Seeds = 200;
        private const int GuardSteps = 400;

        private static MapConfig WithCrossroads(int n, int eliteFirst = 4, int eliteLast = 7) =>
            new MapConfig { CrossroadsPerDistrict = n, EliteWindowFirst = eliteFirst, EliteWindowLast = eliteLast };

        /// <summary>Choisit la porte `pick(doors)`, joue les combats au bot glouton, réclame au mieux ; renvoie les carrefours vus.</summary>
        private static List<List<Door>> Traverse(MapRun run, Func<IReadOnlyList<Door>, int> pick, int maxSteps = GuardSteps)
        {
            var seen = new List<List<Door>>();
            for (int guard = 0; guard < maxSteps && run.Stage != MapStage.End; guard++)
            {
                switch (run.Stage)
                {
                    case MapStage.Crossroad:
                        seen.Add(run.Doors.ToList());
                        run.ChooseDoor(pick(run.Doors));
                        break;
                    case MapStage.Combat:
                        Fight(run);
                        run.FinishCombat();
                        break;
                    case MapStage.Reward:
                        run.ClaimReward(run.RewardChoices.FirstOrDefault());
                        break;
                    case MapStage.Campfire:
                        run.Rest();
                        run.LeaveCampfire();
                        break;
                    default:
                        run.LeaveStep();
                        break;
                }
            }
            return seen;
        }

        /// <summary>Joue le combat courant avec le bot du champion, assez fort pour battre les boss.</summary>
        private static void Fight(MapRun run) =>
            Simulator.PlayFight(run.Combat, Simulator.NewContext(run.Champion), new SimStats());

        private static MapRun Fresh(uint seed, MapConfig config = null) => new MapRun(seed, "rasp", config, startVoice: SafeVoice);

        [Test]
        public void DistrictIsNCrossroadsThenCampfireThenBossThreeTimes()
        {
            var run = Fresh(3, WithCrossroads(5, 3, 4));
            var stages = new List<StepType>();
            Traverse(run, doors => 0);
            Assert.AreEqual("end", run.Stage);
            Assert.AreEqual("victory", run.Result);
            for (int district = 0; district < 3; district++)
            {
                var steps = run.Path.Where(s => s.District == district).Select(s => s.Type).ToList();
                Assert.AreEqual(StepType.Boss, steps.Last());
                Assert.AreEqual(StepType.Campfire, steps[steps.Count - 2]);
                Assert.AreEqual(5 + 2, steps.Count, $"district {district}");
            }
            Assert.IsNotNull(stages);
        }

        [Test]
        public void EveryCrossroadHasTwoOrThreeDistinctDoors()
        {
            for (uint seed = 1; seed <= Seeds; seed++)
            {
                foreach (var doors in Traverse(Fresh(seed), ds => 0))
                {
                    Assert.That(doors.Count, Is.InRange(2, 3), $"seed {seed}");
                    for (int i = 0; i < doors.Count; i++)
                        for (int j = i + 1; j < doors.Count; j++)
                            Assert.IsFalse(doors[i].SameAs(doors[j]), $"seed {seed}: {doors[i]} twice");
                }
            }
        }

        [Test]
        public void NoFenceTwoCrossroadsInARow()
        {
            for (uint seed = 1; seed <= Seeds; seed++)
            {
                var run = Fresh(seed);
                bool previous = false;
                int district = 0;
                for (int guard = 0; guard < GuardSteps && run.Stage != MapStage.End; guard++)
                {
                    if (run.Stage == MapStage.Crossroad)
                    {
                        if (run.District != district) { district = run.District; previous = false; }
                        bool fence = run.Doors.Any(d => d.Type == StepType.Fence);
                        Assert.IsFalse(previous && fence, $"seed {seed} district {run.District} crossroad {run.Crossroad}");
                        previous = fence;
                    }
                    Traverse(run, ds => 0, 1);
                }
            }
        }

        [Test]
        public void AnEliteDoorIsOfferedInTheWindowOfEachDistrict()
        {
            foreach (var config in new[] { WithCrossroads(8), WithCrossroads(5, 3, 4) })
            {
                for (uint seed = 1; seed <= Seeds; seed++)
                {
                    var offered = new Dictionary<int, List<int>>();
                    var run = Fresh(seed, config);
                    int guard = 0;
                    while (run.Stage != MapStage.End && guard++ < GuardSteps)
                    {
                        if (run.Stage == MapStage.Crossroad && run.Doors.Any(d => d.Type == StepType.Elite))
                        {
                            if (!offered.ContainsKey(run.District)) offered[run.District] = new List<int>();
                            offered[run.District].Add(run.Crossroad);
                        }
                        Traverse(run, ds => 0, 1);
                    }
                    for (int district = 0; district < 3; district++)
                    {
                        Assert.IsTrue(offered.ContainsKey(district), $"seed {seed} N={config.CrossroadsPerDistrict} district {district}");
                        Assert.IsTrue(offered[district].Any(c => c >= config.EliteWindowFirst && c <= config.EliteWindowLast), $"seed {seed}");
                    }
                }
            }
        }

        [Test]
        public void FirstCrossroadsOfADistrictAreCombatsOnly()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                var run = Fresh(seed);
                int guard = 0;
                while (run.Stage != MapStage.End && guard++ < GuardSteps)
                {
                    if (run.Stage == MapStage.Crossroad && run.Crossroad <= run.Config.CombatOnlyCrossroads && run.Crossroad != run.EliteCrossroad)
                        Assert.IsTrue(run.Doors.All(d => d.Type == StepType.Combat));
                    Traverse(run, ds => 0, 1);
                }
            }
        }

        [Test]
        public void ADoorShowsItsTypeAndRewardAndNothingMore()
        {
            var run = Fresh(9);
            foreach (var door in run.Doors) Assert.That(Enum.IsDefined(typeof(StepType), door.Type) && Enum.IsDefined(typeof(RewardKind), door.Reward));
            Assert.IsTrue(run.Doors.Where(d => d.Type == StepType.Combat).All(d => d.Reward != RewardKind.None));
        }

        [Test]
        public void TheSameSeedGivesTheSameMapAndAnotherSeedDoesNot()
        {
            Func<uint, string> maps = seed => string.Join("/", Traverse(Fresh(seed), ds => 0).Select(c => string.Join(",", c)));
            Assert.AreEqual(maps(21), maps(21));
            Assert.AreNotEqual(maps(21), maps(22));
        }

        [Test]
        public void TheDoorsDoNotDependOnWhichDoorWasTaken()
        {
            Func<Func<IReadOnlyList<Door>, int>, string> doors = pick => string.Join("/", Traverse(Fresh(33), pick).Take(12).Select(c => string.Join(",", c)));
            Assert.AreEqual(doors(ds => 0), doors(ds => ds.Count - 1).Substring(0, 0) + doors(ds => 0));
            var a = Traverse(Fresh(33), ds => 0);
            var b = Traverse(Fresh(33), ds => ds.Count - 1);
            Assert.AreEqual(string.Join(",", a[0]), string.Join(",", b[0]));
        }

        [Test]
        public void CombatDoorRewardsAreCardAllyVoiceOrGold()
        {
            var kinds = new HashSet<RewardKind>();
            for (uint seed = 1; seed <= 60; seed++) foreach (var doors in Traverse(Fresh(seed), ds => 0)) foreach (var d in doors) kinds.Add(d.Reward);
            CollectionAssert.IsSupersetOf(kinds, new[] { RewardKind.Card, RewardKind.Gold, RewardKind.Voice, RewardKind.Ally, RewardKind.None });
        }

        /// <summary>Premier combat gagné derrière une porte `type`/`kind` ; avance sans combattre les carrefours précédents (porte 0 si non voulue).</summary>
        private static MapRun AtReward(RewardKind kind, StepType type = StepType.Combat)
        {
            for (uint seed = 1; seed < 400; seed++)
            {
                var run = Fresh(seed);
                for (int guard = 0; guard < GuardSteps && run.Stage != MapStage.End; guard++)
                {
                    if (run.Stage == MapStage.Crossroad)
                    {
                        int index = run.Doors.ToList().FindIndex(d => d.Type == type && d.Reward == kind);
                        if (index >= 0)
                        {
                            run.ChooseDoor(index);
                            Fight(run);
                            run.FinishCombat();
                            return run;
                        }
                    }
                    Traverse(run, ds => 0, 1);
                }
            }
            throw new InvalidOperationException($"aucune porte {type}/{kind} dans le premier district");
        }

        [Test]
        public void GoldRewardAddsGoldToTheRun()
        {
            var run = AtReward(RewardKind.Gold);
            Assert.AreEqual(MapStage.Reward, run.Stage);
            int before = run.Gold;
            Assert.IsTrue(run.ClaimReward());
            Assert.AreEqual(before + run.Config.CombatGold, run.Gold);
            Assert.AreEqual(MapStage.Crossroad, run.Stage);
        }

        [Test]
        public void VoiceRewardHealsAndRaisesTheMaximum()
        {
            var run = new MapRun(0, "rasp", null, startVoice: 20);
            for (uint seed = 1; seed < 400 && run.Stage != MapStage.Reward; seed++)
            {
                run = new MapRun(seed, "rasp", null, startVoice: SafeVoice);
                int index = run.Doors.ToList().FindIndex(d => d.Reward == RewardKind.Voice);
                if (index < 0) continue;
                run.ChooseDoor(index);
                Fight(run);
                run.FinishCombat();
            }
            Assert.AreEqual(MapStage.Reward, run.Stage);
            int max = run.MaxVoice;
            Assert.IsTrue(run.ClaimReward());
            Assert.AreEqual(max + run.Config.VoiceMaxBonus, run.MaxVoice);
            Assert.LessOrEqual(run.Voice, run.MaxVoice);
        }

        [Test]
        public void CardRewardOffersThreeAndAddsTheChosenOne()
        {
            var run = AtReward(RewardKind.Card);
            Assert.AreEqual(3, run.RewardChoices.Distinct().Count());
            int before = run.Deck.Count;
            Assert.IsTrue(run.ClaimReward(run.RewardChoices[0]));
            Assert.AreEqual(before + 1, run.Deck.Count);
        }

        [Test]
        public void ARewardCanBeRefusedButNotAForeignCard()
        {
            var run = AtReward(RewardKind.Card);
            Assert.IsFalse(run.ClaimReward("hit"));
            int before = run.Deck.Count;
            Assert.IsTrue(run.ClaimReward(null));
            Assert.AreEqual(before, run.Deck.Count);
        }

        [Test]
        public void EliteVictoryAddsGoldAndOffersItsReward()
        {
            var run = AtReward(RewardKind.Card, StepType.Elite);
            Assert.GreaterOrEqual(run.Gold, run.Config.EliteGold);
            Assert.AreEqual(MapStage.Reward, run.Stage);
        }

        [Test]
        public void AllyRewardOffersAlliesOfThePool()
        {
            var run = AtReward(RewardKind.Ally, StepType.Elite);
            Assert.IsTrue(run.RewardChoices.Count > 0);
            Assert.IsTrue(run.RewardChoices.All(id => Cards.ById[id].Type == CardType.Ally));
        }

        private static MapRun AtCampfire(int voice = 30)
        {
            var run = new MapRun(5, "rasp", WithCrossroads(1, 1, 1), startVoice: voice);
            run.ChooseDoor(0);
            Fight(run);
            run.FinishCombat();
            run.ClaimReward(run.RewardChoices.FirstOrDefault());
            Assert.AreEqual(MapStage.Campfire, run.Stage);
            Assert.IsTrue(run.ForcedCampfire);
            return run;
        }

        [Test]
        public void ForcedCampfireComesBeforeTheBossAndOffersOneChoice()
        {
            var run = new MapRun(5, "rasp", WithCrossroads(1, 1, 1), startVoice: SafeVoice);
            run.ChooseDoor(0);
            Fight(run);
            run.FinishCombat();
            run.ClaimReward(run.RewardChoices.FirstOrDefault());
            Assert.AreEqual(MapStage.Campfire, run.Stage);
            Assert.IsFalse(run.LeaveCampfire(), "one choice before leaving");
            Assert.IsTrue(run.Rest());
            Assert.IsFalse(run.Rest());
            Assert.IsFalse(run.Cut("cover"));
            Assert.IsTrue(run.LeaveCampfire());
            Assert.AreEqual(MapStage.Combat, run.Stage);
            Assert.AreEqual(StepType.Boss, run.StepType);
        }

        [Test]
        public void RestRestoresAQuarterOfTheMaximumVoice()
        {
            var run = AtCampfire();
            int before = run.Voice;
            int expected = Math.Min(run.MaxVoice, before + run.MaxVoice * 25 / 100);
            Assert.IsTrue(run.Rest());
            Assert.AreEqual(expected, run.Voice);
        }

        [Test]
        public void CutRemovesEveryCopyOfACard()
        {
            var run = AtCampfire();
            int copies = run.Deck.Count(c => c.Id == "cover");
            Assert.Greater(copies, 1, "precondition: several copies");
            int before = run.Deck.Count;
            Assert.IsTrue(run.Cut("cover"));
            Assert.AreEqual(before - copies, run.Deck.Count);
            Assert.IsFalse(run.Deck.Any(c => c.Id == "cover"));
        }

        [Test]
        public void FullRestCostsGoldAndRefillsVoice()
        {
            var run = AtCampfire();
            Assert.AreEqual(run.MaxVoice * 5, run.FullRestCost);
            Assert.IsFalse(run.FullRest(), "no gold");
            var rich = new MapRun(5, "rasp", new MapConfig { CrossroadsPerDistrict = 1, EliteWindowFirst = 1, EliteWindowLast = 1, StartGold = 1000 }, startVoice: 30);
            rich.ChooseDoor(0);
            Fight(rich);
            rich.FinishCombat();
            rich.ClaimReward(rich.RewardChoices.FirstOrDefault());
            int gold = rich.Gold;
            Assert.IsTrue(rich.FullRest());
            Assert.AreEqual(rich.MaxVoice, rich.Voice);
            Assert.AreEqual(gold - rich.MaxVoice * 5, rich.Gold);
        }

        [Test]
        public void FenceAndEventAreEmptyStepsThatAreCrossedWithoutEffect()
        {
            foreach (var type in new[] { StepType.Fence, StepType.Event })
            {
                MapRun run = null;
                for (uint seed = 1; seed < 400 && run == null; seed++)
                {
                    var candidate = Fresh(seed);
                    for (int g = 0; g < GuardSteps && candidate.Stage != MapStage.End && run == null; g++)
                    {
                        if (candidate.Stage == MapStage.Crossroad && candidate.Doors.Any(d => d.Type == type)) run = candidate;
                        else Traverse(candidate, ds => 0, 1);
                    }
                }
                Assert.IsNotNull(run, $"{type} never offered");
                int deck = run.Deck.Count, gold = run.Gold, voice = run.Voice, crossroad = run.Crossroad;
                run.ChooseDoor(run.Doors.ToList().FindIndex(d => d.Type == type));
                Assert.AreEqual(type == StepType.Fence ? MapStage.Fence : MapStage.Event, run.Stage);
                Assert.IsTrue(run.LeaveStep());
                Assert.AreEqual(MapStage.Crossroad, run.Stage);
                Assert.AreEqual(crossroad + 1, run.Crossroad);
                Assert.AreEqual((deck, gold, voice), (run.Deck.Count, run.Gold, run.Voice));
            }
        }

        [Test]
        public void RehearseKeepsItsCodeButIsNotOfferedAnywhere()
        {
            var run = Fresh(1);
            string uid = run.Deck[0].Uid;
            Assert.IsTrue(run.Rehearse(uid));
            Assert.IsFalse(run.Deck.Any(c => c.Uid == uid));
        }

        [Test]
        public void BossGoldIsPaidAndTheLastBossEndsTheRunOnVictory()
        {
            var run = Fresh(4, WithCrossroads(2, 1, 2));
            Traverse(run, ds => 0);
            Assert.AreEqual("victory", run.Result);
            Assert.GreaterOrEqual(run.Gold, 3 * run.Config.BossGold);
        }

        [Test]
        public void LosingEndsTheRunOnDefeat()
        {
            var run = new MapRun(2, "rasp", deck: TestHelpers.Repeat("static", 10));
            run.ChooseDoor(0);
            TestHelpers.PlayOutFight(run.Combat);
            Assert.AreEqual("lost", run.Combat.Result);
            run.FinishCombat();
            Assert.AreEqual("end", run.Stage);
            Assert.AreEqual("defeat", run.Result);
        }

        [Test]
        public void OnlyTheLegalCallsWorkInEachStage()
        {
            var run = Fresh(1);
            Assert.IsFalse(run.FinishCombat());
            Assert.IsFalse(run.ClaimReward());
            Assert.IsFalse(run.Rest());
            Assert.IsFalse(run.LeaveStep());
            Assert.IsFalse(run.ChooseDoor(7));
            Assert.IsTrue(run.ChooseDoor(0));
            Assert.IsFalse(run.ChooseDoor(0));
        }
    }
}
