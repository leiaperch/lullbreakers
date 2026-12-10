using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Lullbreakers.Engine;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Traduction de proto/test/run.test.js.</summary>
    public class RunTests
    {
        private static readonly string[] Hits = TestHelpers.Repeat("hit", 20);
        private const int SafeVoice = 300;
        private const uint CapSeed = 53;
        private const uint RestSeed = 6;
        private static readonly string[] CapDeck = TestHelpers.Repeat("hit", 4).Concat(TestHelpers.Repeat("flannelLayers", 16)).ToArray();

        private sealed class Played
        {
            public Run Run;
            public List<string> Stages;
            public List<string[]> Rewards;
        }

        private static Played ScriptedRun(uint seed, string[] deck = null)
        {
            var run = new Run(new RunOptions { Seed = seed, Deck = deck ?? Hits, StartVoice = SafeVoice });
            var played = new Played { Run = run, Stages = new List<string> { run.Stage }, Rewards = new List<string[]>() };
            while (run.Stage != RunStage.End)
            {
                if (run.Stage == RunStage.Combat)
                {
                    TestHelpers.PlayOutFight(run.Combat);
                    run.FinishCombat();
                }
                else if (run.Stage == RunStage.Reward)
                {
                    played.Rewards.Add(run.Rewards.ToArray());
                    run.PickReward(run.Rewards[0]);
                }
                else if (run.Stage == RunStage.Shop) run.LeaveShop();
                else
                {
                    run.Rehearse(run.Deck[0].Uid);
                    run.LeaveCampfire();
                }
                played.Stages.Add(run.Stage);
            }
            return played;
        }

        private static void ReachCampfire(Run run)
        {
            while (run.Stage != RunStage.Campfire)
            {
                if (run.Stage == RunStage.Combat)
                {
                    TestHelpers.PlayOutFight(run.Combat);
                    run.FinishCombat();
                }
                else if (run.Stage == RunStage.Shop) run.LeaveShop();
                else run.PickReward(null);
            }
        }

        private static string Summary(Played p)
        {
            var track = string.Join(";", p.Run.Track.Select(t => $"{t.Fight}:{t.Kind}:{t.Bar}:{t.Sound}:{t.Coverage}"));
            var rewards = string.Join(";", p.Rewards.Select(r => string.Join(",", r)));
            var deck = string.Join(",", p.Run.Deck.Select(c => c.Uid + c.Id));
            return $"{rewards}|{track}|{deck}|{p.Run.Voice}";
        }

        [Test]
        public void RunFollowsCombatRewardCombatRewardShopCampfireCombatEnd()
        {
            var p = ScriptedRun(11);
            CollectionAssert.AreEqual(new[] { "combat", "reward", "combat", "reward", "shop", "campfire", "combat", "end" }, p.Stages);
            Assert.AreEqual("victory", p.Run.Result);
            Assert.AreEqual(Hits.Length + 2 - 1, p.Run.Deck.Count);
        }

        [Test]
        public void VoiceCarriesOverBetweenFights()
        {
            var run = new Run(new RunOptions { Seed = 5, Deck = Hits });
            TestHelpers.PlayOutFight(run.Combat);
            int left = run.Combat.Voice;
            run.FinishCombat();
            Assert.AreEqual(left, run.Voice);
            Assert.Less(run.Voice, Constants.MaxVoice);
            run.PickReward(null);
            Assert.AreEqual(left, run.Combat.Snapshot().Player.Voice);
        }

        [Test]
        public void RestHeals18VoiceCappedAtMaximum()
        {
            var run = new Run(new RunOptions { Seed = RestSeed, Deck = CapDeck, Encounters = Enemies.ClassicEncounters.Select(e => (IReadOnlyList<string>)e).ToList() });
            ReachCampfire(run);
            int before = run.Voice;
            Assert.LessOrEqual(before + Constants.RestHeal, Constants.VoiceOf("rasp"), $"precondition: {before} Voice");
            Assert.IsTrue(run.Rest());
            Assert.AreEqual(before + Constants.RestHeal, run.Voice);
            Assert.IsFalse(run.Rest(), "one choice only");
        }

        [Test]
        public void RestStopsAtMaximumVoice()
        {
            var run = new Run(new RunOptions { Seed = CapSeed, Deck = CapDeck, Encounters = Enemies.ClassicEncounters.Select(e => (IReadOnlyList<string>)e).ToList() });
            ReachCampfire(run);
            Assert.AreEqual(64, run.Voice, "precondition: a Voice that RestHeal would push past the maximum");
            Assert.IsTrue(run.Rest());
            Assert.AreEqual(Constants.VoiceOf("rasp"), run.Voice);
        }

        [Test]
        public void StaticFromEvictionNoticeDoesNotStayInDeck()
        {
            var run = new Run(new RunOptions { Seed = 5, Deck = Hits, StartVoice = SafeVoice });
            ReachCampfire(run);
            run.Rest();
            run.LeaveCampfire();
            int before = run.Deck.Count;
            TestHelpers.PlayOutFight(run.Combat);
            var piles = new[] { "draw", "discard", "burn" }.SelectMany(n => run.Combat.Pile(n));
            Assert.IsTrue(piles.Any(c => c.Id == "static"), "the Bailiff did add Static during the fight");
            run.FinishCombat();
            Assert.AreEqual(before, run.Deck.Count);
            Assert.IsTrue(run.Deck.All(c => c.Id != "static"));
        }

        [Test]
        public void RehearseRemovesChosenCard()
        {
            var run = new Run(new RunOptions { Seed = 5, Deck = Hits, StartVoice = SafeVoice });
            ReachCampfire(run);
            string gone = run.Deck[3].Uid;
            Assert.IsTrue(run.Rehearse(gone));
            Assert.AreEqual(Hits.Length - 1, run.Deck.Count);
            Assert.IsFalse(run.Deck.Any(c => c.Uid == gone));
        }

        [Test]
        public void StaticAndBurnLastOneFight()
        {
            var p = ScriptedRun(21, new[] { "loFi" }.Concat(Hits).ToArray());
            Assert.IsTrue(p.Run.Deck.All(c => c.Id != "static"));
            Assert.AreEqual(Hits.Length + 1 + 2 - 1, p.Run.Deck.Count, "Burn did not remove Lo-Fi from the deck");
            Assert.AreEqual(3, p.Run.Track.Count(i => i.Kind == "cut"));
        }

        [Test]
        public void RunningOutOfVoiceEndsRunOnDefeat()
        {
            var run = new Run(new RunOptions { Seed = 2, Deck = TestHelpers.Repeat("static", 10) });
            TestHelpers.PlayOutFight(run.Combat);
            Assert.AreEqual("lost", run.Combat.Result);
            run.FinishCombat();
            Assert.AreEqual("end", run.Stage);
            Assert.AreEqual("defeat", run.Result);
        }

        [Test]
        public void SameSeedGivesSameGameAnotherSeedDoesNot()
        {
            string a = Summary(ScriptedRun(42));
            string b = Summary(ScriptedRun(42));
            string c = Summary(ScriptedRun(43));
            Assert.AreEqual(a, b);
            Assert.AreNotEqual(a, c);
        }

        [Test]
        public void SameSeedShufflesSameOpeningHand()
        {
            Func<uint, string[]> hands = seed => new Run(new RunOptions { Seed = seed }).Combat.Snapshot().Hand.Select(c => c.Id).ToArray();
            CollectionAssert.AreEqual(hands(7), hands(7));
            Assert.AreEqual(5, hands(7).Length);
        }

        [Test]
        public void RewardOffersThreeDifferentCardsFromPool()
        {
            var pool = Cards.ChampionOf("rasp").RewardPool;
            Assert.AreEqual(22, pool.Count);
            Assert.IsTrue(pool.All(id => Cards.ById[id].Rarity != Rarity.Starter));
            var run = new Run(new RunOptions { Seed = 1 });
            var rng = new Rng(99);
            for (int i = 0; i < 200; i++)
            {
                var picks = run.DrawRewards(rng);
                Assert.AreEqual(3, picks.Distinct().Count());
                Assert.IsTrue(picks.All(id => pool.Contains(id)));
            }
        }

        [Test]
        public void RewardRaritiesFollow60_30_10()
        {
            var run = new Run(new RunOptions { Seed = 1 });
            var rng = new Rng(2024);
            var counts = new Dictionary<Rarity, int> { { Rarity.Common, 0 }, { Rarity.Uncommon, 0 }, { Rarity.Rare, 0 } };
            const int draws = 3000;
            for (int i = 0; i < draws; i++)
                foreach (string id in run.DrawRewards(rng)) counts[Cards.ById[id].Rarity] += 1;
            double total = draws * 3;
            Assert.Less(Math.Abs(counts[Rarity.Common] / total - 0.6), 0.03);
            Assert.Less(Math.Abs(counts[Rarity.Uncommon] / total - 0.3), 0.03);
            Assert.Less(Math.Abs(counts[Rarity.Rare] / total - 0.1), 0.03);
        }

        [Test]
        public void SeedParsingKeepsNumbersAndHashesText()
        {
            Assert.AreEqual(123u, Rng.ParseSeed("123"));
            Assert.AreEqual(Rng.ParseSeed("abc"), Rng.ParseSeed("abc"));
            Assert.AreNotEqual(Rng.ParseSeed("abc"), Rng.ParseSeed("abd"));
        }
    }
}
