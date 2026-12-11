using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Runs d'histoire : plan de 4 combats, scènes, boss à mécanique et cartes d'histoire (proto : storyRun, storyBosses, storyCards).</summary>
    public class StoryTests
    {
        private const int Pad = 30;
        private const int PlayerVoice = 500;

        private static Combat Fight(string champion, string[] deck, params EnemySpec[] enemies)
        {
            var full = deck.Select(id => new DeckCard(id)).ToList();
            while (full.Count < Pad) full.Add("cover");
            return new Combat(new CombatOptions
            {
                Rng = new Rng(1), Deck = full, Enemies = enemies, Voice = PlayerVoice, MaxVoice = PlayerVoice, ShuffleDeck = false, Champion = champion,
            });
        }

        private static EnemySpec Boss(string id, int voice = Big) => new EnemySpec(id, voice);

        private static IEnumerable<string> Rules(IEnumerable<GameEvent> events) => events.Where(e => e.Type == "bossRule").Select(e => e.Text);

        private static List<GameEvent> OfType(IEnumerable<GameEvent> events, string type) => events.Where(e => e.Type == type).ToList();

        private static ActionResult CastAt(Combat c, string id, int index) => c.PlayCard(HandCard(c, id).Uid, c.Snapshot().Enemies[index].Uid);

        private static ActionResult Cast(Combat c, string id) => HandCard(c, id).NeedsTarget ? CastAt(c, id, 0) : Play(c, id);

        private static IReadOnlyDictionary<string, object> View(Combat c) => c.Snapshot().Champion;

        private static string[] Pads(int n, string id = "cover") => Enumerable.Repeat(id, n).ToArray();

        private static EnemyView Enemy(Combat c, int i = 0) => c.Snapshot().Enemies[i];

        // ---- la run ------------------------------------------------------------------------------------------

        private static Run StoryRun(string champion = "rasp", bool storyCard = false, uint seed = 7) =>
            new Run(new RunOptions { Seed = seed, Champion = champion, Story = true, StoryCard = storyCard, Deck = Enumerable.Repeat("hit", 20).ToArray(), StartVoice = 3000 });

        private static void WinFight(Run run)
        {
            TestHelpers.PlayOutFight(run.Combat);
            Assert.IsTrue(run.FinishCombat());
        }

        [Test]
        public void TheStoryRunHasFourFightsEndingOnTheBossOfTheChampion()
        {
            foreach (var champion in StoryConstants.CardIds.Keys)
            {
                var run = StoryRun(champion);
                Assert.AreEqual(4, run.Encounters.Count, champion);
                CollectionAssert.AreEqual(Enemies.StoryEncounters[champion], run.Encounters[3], champion);
                Assert.AreNotEqual(string.Join(",", run.Encounters[1]), string.Join(",", run.Encounters[2]), "the elite is not the fight before it");
            }
        }

        [Test]
        public void TheStoryPlanRunsCombatRewardSceneCombatRewardShopCombatRewardSceneBoss()
        {
            var run = StoryRun();
            var seen = new List<string>();
            for (int guard = 0; guard < 60 && run.Stage != RunStage.End; guard++)
            {
                seen.Add(run.Stage);
                switch (run.Stage)
                {
                    case RunStage.Combat: WinFight(run); break;
                    case RunStage.Reward: run.PickReward(null); break;
                    case RunStage.Scene: Assert.IsTrue(run.ChooseScene("gold")); break;
                    case RunStage.Shop: run.LeaveShop(); break;
                }
            }
            CollectionAssert.AreEqual(
                new[] { "combat", "reward", "scene", "combat", "reward", "shop", "combat", "reward", "scene", "combat" }, seen);
            Assert.AreEqual("victory", run.Result);
        }

        [Test]
        public void ASceneChoiceCardOpensABonusRewardThenTheNextFight()
        {
            var run = StoryRun();
            WinFight(run);
            run.PickReward(null);
            Assert.AreEqual(RunStage.Scene, run.Stage);
            Assert.AreEqual(1, run.Scene);
            Assert.IsTrue(run.ChooseScene("card"));
            Assert.AreEqual(RunStage.Reward, run.Stage);
            Assert.AreEqual(3, run.Rewards.Count);
            run.PickReward(run.Rewards[0]);
            Assert.AreEqual(RunStage.Combat, run.Stage);
            Assert.AreEqual(1, run.Fight);
        }

        [Test]
        public void SceneEffectsRareHealGoldApplyAndMoveOn()
        {
            var gold = StoryRun();
            WinFight(gold);
            gold.PickReward(null);
            int before = gold.Gold;
            Assert.IsTrue(gold.ChooseScene("gold"));
            Assert.AreEqual(before + StoryConstants.Gold, gold.Gold);
            Assert.AreEqual(RunStage.Combat, gold.Stage);

            var rare = StoryRun();
            WinFight(rare);
            rare.PickReward(null);
            int size = rare.Deck.Count;
            Assert.IsTrue(rare.ChooseScene("rare"));
            Assert.AreEqual(size + 1, rare.Deck.Count);
            Assert.AreEqual(Rarity.Rare, Cards.ById[rare.Deck.Last().Id].Rarity);

            var heal = StoryRun();
            WinFight(heal);
            heal.PickReward(null);
            Assert.IsTrue(heal.ChooseScene("heal"));
            Assert.AreEqual(RunStage.Combat, heal.Stage);
            Assert.LessOrEqual(heal.Voice, heal.MaxVoice);
        }

        [Test]
        public void AnUnknownSceneEffectOrTheWrongStageChangesNothing()
        {
            var run = StoryRun();
            Assert.IsFalse(run.ChooseScene("gold"), "not a scene yet");
            WinFight(run);
            run.PickReward(null);
            Assert.IsFalse(run.ChooseScene("teleport"));
            Assert.AreEqual(RunStage.Scene, run.Stage);
        }

        [Test]
        public void HealRestoresTwentyPercentOfTheMaxVoiceRoundedUp()
        {
            var run = new Run(new RunOptions { Seed = 3, Champion = "rasp", Story = true, StartVoice = 40, Deck = Enumerable.Repeat("hit", 20).ToArray() });
            WinFight(run);
            run.PickReward(null);
            int before = run.Voice;
            run.ChooseScene("heal");
            Assert.AreEqual(Math.Min(run.MaxVoice, before + (int)Math.Ceiling(run.MaxVoice * 0.2)), run.Voice);
        }

        [Test]
        public void StoryRewardsNameThePosterAndTheStoryCardOfAWonRun()
        {
            var run = StoryRun("keena");
            for (int guard = 0; guard < 60 && run.Stage != RunStage.End; guard++)
            {
                switch (run.Stage)
                {
                    case RunStage.Combat: WinFight(run); break;
                    case RunStage.Reward: run.PickReward(null); break;
                    case RunStage.Scene: run.ChooseScene("gold"); break;
                    case RunStage.Shop: run.LeaveShop(); break;
                }
            }
            var rewards = run.StoryRewards();
            Assert.IsTrue(rewards.HasValue);
            Assert.AreEqual(("keena", "herNameAgain"), rewards.Value);
        }

        [Test]
        public void TheStoryCardEntersThePoolOnlyWhenItIsOpen()
        {
            foreach (var champion in StoryConstants.CardIds.Keys)
            {
                string id = StoryConstants.CardIds[champion];
                Assert.IsTrue(Cards.ById[id].Story, id);
                Assert.IsFalse(Cards.ChampionOf(champion).RewardPool.Contains(id), $"{id} stays out of the base pool");
                bool seen = false;
                for (uint seed = 1; seed <= 400 && !seen; seed++)
                {
                    var open = new Run(new RunOptions { Seed = seed, Champion = champion, Story = true, StoryCard = true });
                    seen = open.DrawRewards(new Rng(seed)).Contains(id);
                    var plain = new Run(new RunOptions { Seed = seed, Champion = champion, Story = true });
                    Assert.IsFalse(plain.DrawRewards(new Rng(seed)).Contains(id));
                }
                Assert.IsTrue(seen, $"{id} can be offered");
            }
        }

        [Test]
        public void TheNormalRunKeepsItsThreeFights()
        {
            var run = new Run(new RunOptions { Seed = 7, Champion = "rasp" });
            Assert.AreEqual(3, run.Encounters.Count);
            Assert.IsFalse(run.Story);
        }

        // ---- boss ---------------------------------------------------------------------------------------------

        [Test]
        public void NoiseGateDropsTheFeedbackToTheGateOnEvenTurns()
        {
            var c = Fight("rasp", new[] { "loFi", "loFi", "loFi", "cover", "cover" }, Boss("soundEngineer"));
            for (int i = 0; i < 3; i++) Cast(c, "loFi");
            int feedback = Feedback(c);
            Assert.Greater(feedback, StoryConstants.NoiseGateFeedback);
            CollectionAssert.IsEmpty(Rules(Cycle(c)), "turn 1: the gate is open");
            Assert.AreEqual(feedback, Feedback(c));
            var events = Cycle(c);
            Assert.AreEqual(StoryConstants.NoiseGateFeedback, Feedback(c));
            StringAssert.Contains("Noise Gate", Rules(events).First());
        }

        [Test]
        public void TheLimiterCapsAGoLoudWhileTheConsoleStandsAndLiftsWhenItFalls()
        {
            var deck = new[] { "loFi", "loFi", "loFi", "overload", "hit" };
            var capped = Fight("rasp", deck, Boss("soundEngineer"), new EnemySpec("soundConsole"));
            for (int i = 0; i < 3; i++) Cast(capped, "loFi");
            var events = Play(capped, "overload").Events;
            Assert.AreEqual(Big - StoryConstants.LimiterGoLoudCap, Enemy(capped).Voice);
            Assert.AreEqual(1, OfType(events, "limiter").Count);
            Assert.AreEqual(StoryConstants.SoundConsoleVoice - StoryConstants.LimiterGoLoudCap, Enemy(capped, 1).Voice);

            var open = Fight("rasp", new[] { "loFi", "loFi", "loFi", "hit", "overload" }, Boss("soundEngineer"), new EnemySpec("soundConsole", 1));
            for (int i = 0; i < 3; i++) Cast(open, "loFi");
            var down = CastAt(open, "hit", 1);
            StringAssert.Contains("Limiter is lifted", Rules(down.Events).First());
            Assert.AreEqual(1, open.Snapshot().Enemies.Count);
            Play(open, "overload");
            Assert.AreEqual(Big - 40, Enemy(open).Voice, "Feedback 10, doubled, no cap");
        }

        [Test]
        public void TheConsoleNeverActsAndLeavesWithTheEngineer()
        {
            var c = Fight("rasp", Pads(10), Boss("soundEngineer", 30), new EnemySpec("soundConsole"));
            Assert.IsTrue(Enemy(c, 1).SecondTarget);
            Assert.AreEqual("idle", Enemy(c, 1).Intent.Kind);
            var acts = OfType(Cycle(c), "enemyAct");
            Assert.AreEqual(1, acts.Count);
            CollectionAssert.AreEqual(new[] { "Noise Gate", "Limiter" }, c.Snapshot().Enemies.Select(e => e.Rule?.Name).ToArray());

            var kill = Fight("rasp", new[] { "hit", "hit", "hit", "hit", "hit" }, Boss("soundEngineer", 1), new EnemySpec("soundConsole"));
            var events = CastAt(kill, "hit", 0).Events;
            Assert.AreEqual("won", kill.Result);
            CollectionAssert.IsEmpty(Rules(events));
        }

        [Test]
        public void TheExhumerGainsBraceForEachCardInTheDiscardPile()
        {
            var c = Fight("keena", Pads(10), Boss("exhumer"));
            c.EndTurn();
            int discarded = c.Snapshot().Piles.Discard;
            Assert.GreaterOrEqual(discarded, 5);
            var events = c.EnemyPhase().Events;
            Assert.AreEqual(discarded, Enemy(c).Brace);
            StringAssert.Contains("Exhumer", Rules(events).First());
        }

        [Test]
        public void TheSmelterBurnsTheOldestCardOfTheMachineEachTurn()
        {
            var c = Fight("lathe", new[] { "press", "conveyor", "cover", "cover", "cover" }, Boss("smelter"));
            Cast(c, "press");
            Cast(c, "conveyor");
            Assert.AreEqual(2, ((IEnumerable<object>)View(c)["machine"]).Count());
            c.EndTurn();
            var events = c.EnemyPhase().Events;
            Assert.AreEqual(1, ((IEnumerable<object>)View(c)["machine"]).Count());
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
            StringAssert.Contains("Smelter melts down", OfType(events, "burn").First().Text);
        }

        [Test]
        public void TheRepoManLoadsACardAndBreakingTheTruckGivesItBack()
        {
            var deck = Pads(5).Concat(new[] { "hit" }).Concat(Pads(4)).ToArray();
            var c = Fight("bodge", deck, Boss("repoMan"), new EnemySpec("repoTruck", 1));
            c.EndTurn();
            int before = c.Snapshot().Piles.Discard;
            var events = c.EnemyPhase().Events;
            Assert.AreEqual(before - 1, c.Snapshot().Piles.Discard);
            StringAssert.Contains("Repo Man loads Cover into the truck (1 aboard)", Rules(events).First());
            Assert.IsTrue(c.StartTurn().Ok);
            int hand = c.Snapshot().Hand.Count;
            var broken = CastAt(c, "hit", 1);
            StringAssert.Contains("truck breaks open: 1 card back", Rules(broken.Events).First());
            Assert.AreEqual(hand, c.Snapshot().Hand.Count);
            Assert.AreEqual(1, c.Snapshot().Enemies.Count);
            Assert.AreEqual("hand", OfType(broken.Events, "truckOut").Single().Get<string>("to"));
        }

        [Test]
        public void TheRiotLineHasThreeGuardsAndEachFallenOneJoinsTheCrowd()
        {
            CollectionAssert.AreEqual(Enumerable.Repeat("riotGuard", 3), Enemies.StoryEncounters["rally"]);
            Assert.AreEqual(StoryConstants.RiotGuardVoice, Enemies.ById["riotGuard"].Voice);
            var c = Fight("rally", new[] { "hit", "hit", "hit", "cover", "cover" }, Enemies.StoryEncounters["rally"].Select(id => new EnemySpec(id, 1)).ToArray());
            Assert.AreEqual(3, c.Snapshot().Enemies.Count);
            var first = CastAt(c, "hit", 0).Events;
            StringAssert.Contains("lays down the shield and joins the Crowd", Rules(first).First());
            Assert.AreEqual(1, (int)View(c)["crowd"]);
            Assert.IsNull(c.Result);
            CastAt(c, "hit", 0);
            Assert.IsNull(c.Result);
            CastAt(c, "hit", 0);
            Assert.AreEqual("won", c.Result);
            Assert.AreEqual(3, (int)View(c)["crowd"]);
        }

        [Test]
        public void TheMediatorBreaksAChainCarriedThroughFewerThanTwoVoiceChanges()
        {
            var kept = Fight("mend", new[] { "openCouncil", "handshake", "warCry", "cleanVocals", "cover" }, Boss("mediator"));
            foreach (var id in new[] { "openCouncil", "handshake", "warCry", "cleanVocals" }) Cast(kept, id);
            Assert.AreEqual(3, (int)View(kept)["chain"]);
            Assert.AreEqual(2, (int)View(kept)["voiceChanges"]);
            CollectionAssert.IsEmpty(Rules(kept.EndTurn().Events));
            Assert.AreEqual(3, (int)View(kept)["chain"]);

            var broken = Fight("mend", new[] { "openCouncil", "handshake", "warCry", "cover", "cover" }, Boss("mediator"));
            foreach (var id in new[] { "openCouncil", "handshake", "warCry" }) Cast(broken, id);
            Assert.AreEqual(1, (int)View(broken)["voiceChanges"]);
            var events = broken.EndTurn().Events;
            StringAssert.Contains("Mediator breaks your Chain: 1 voice change this turn, 2 needed", Rules(events).First());
            Assert.AreEqual(0, (int)View(broken)["chain"]);
        }

        [Test]
        public void TheMediatorKeepsAChainWithoutOpenCouncilWhenTwoVoicesChanged()
        {
            var c = Fight("mend", new[] { "handshake", "warCry", "cleanVocals", "cover", "cover" }, Boss("mediator"));
            foreach (var id in new[] { "handshake", "warCry", "cleanVocals" }) Cast(c, id);
            CollectionAssert.IsEmpty(Rules(c.EndTurn().Events));
            Assert.AreEqual(3, (int)View(c)["chain"]);
        }

        [Test]
        public void TheMascotGainsBraceEqualToTheHeartacheOfFray()
        {
            var c = Fight("fray", new[] { "sleeveHeart", "sleeveHeart", "cover", "cover", "cover" }, Boss("mascot"));
            Cast(c, "sleeveHeart");
            Cast(c, "sleeveHeart");
            int heartache = (int)View(c)["heartache"];
            Assert.GreaterOrEqual(heartache, 2);
            c.EndTurn();
            var events = c.EnemyPhase().Events;
            Assert.AreEqual(heartache, Enemy(c).Brace);
            StringAssert.Contains($"{heartache} Brace", Rules(events).First());
        }

        [Test]
        public void LightsOutHalvesTheFallingStarsOnEvenTurns()
        {
            int Dealt(Combat c) => Big - Enemy(c).Voice;
            Combat Run(EnemySpec enemy)
            {
                var c = Fight("tarry", new[] { "distantHum", "cover", "cover", "cover", "cover" }, enemy);
                Cast(c, "distantHum");
                Cycle(c);
                return c;
            }
            var control = Run(new EnemySpec("leashedHound", Big));
            var lights = Run(Boss("curfewWarden"));
            int full = Dealt(control);
            Assert.Greater(full, 0);
            Assert.AreEqual((int)Math.Floor(full * StoryConstants.LightsOutFactor), Dealt(lights));
            Assert.IsTrue(Enemy(lights).Rule.Active);
        }

        [Test]
        public void TheParadeMarshalHidesItsIntentOnEvenTurnsAndCannotBeSampled()
        {
            var deck = new[] { "needleDrop" }.Concat(Pads(4)).Concat(new[] { "needleDrop" }).Concat(Pads(4)).ToArray();
            var c = Fight("crank", deck, Boss("paradeMarshal"));
            Assert.AreNotEqual("hidden", Enemy(c).Intent.Kind);
            Assert.AreEqual(1, OfType(Play(c, "needleDrop", Enemy(c).Uid).Events, "sample").Count);
            var events = Cycle(c);
            StringAssert.Contains("Parade Marshal hides its intent", Rules(events).First());
            Assert.AreEqual("hidden", Enemy(c).Intent.Kind);
            Assert.AreEqual("???", Enemy(c).Intent.Text);
            var second = Play(c, "needleDrop", Enemy(c).Uid).Events;
            Assert.AreEqual(0, OfType(second, "sample").Count);
            Assert.IsTrue(OfType(second, "sampleEmpty").First().Get<bool>("hidden"));
            Cycle(c);
            Assert.AreNotEqual("hidden", Enemy(c).Intent.Kind);
        }

        [Test]
        public void TheJammerUnplugsTheMostRecentRackEffectEachTurn()
        {
            var c = Fight("pager", new[] { "boost", "compressor", "cover", "cover", "cover" }, Boss("jammer"));
            Cast(c, "boost");
            Cast(c, "compressor");
            Assert.AreEqual(2, ((IEnumerable<object>)View(c)["rack"]).Count());
            c.EndTurn();
            var events = c.EnemyPhase().Events;
            Assert.AreEqual(1, ((IEnumerable<object>)View(c)["rack"]).Count());
            StringAssert.Contains("Jammer unplugs your Compressor (level 1)", Rules(events).First());
        }

        [Test]
        public void ABossMetByAnotherChampionKeepsItsAttacksAndNoRule()
        {
            var foreign = new Dictionary<string, string>
            {
                ["soundEngineer"] = "keena", ["exhumer"] = "rasp", ["smelter"] = "rasp", ["repoMan"] = "rasp", ["mediator"] = "rasp",
                ["mascot"] = "rasp", ["curfewWarden"] = "rasp", ["paradeMarshal"] = "rasp", ["jammer"] = "rasp",
            };
            foreach (var pair in foreign)
            {
                var enemies = pair.Key == "soundEngineer" ? new[] { Boss(pair.Key), new EnemySpec("soundConsole") } : new[] { Boss(pair.Key) };
                var c = Fight(pair.Value, Pads(20), enemies);
                var events = new List<GameEvent>();
                for (int i = 0; i < 4; i++) events.AddRange(Cycle(c));
                CollectionAssert.IsEmpty(Rules(events), $"{pair.Key} has no rule against {pair.Value}");
                Assert.IsTrue(c.Snapshot().Enemies.All(e => e.Rule == null), pair.Key);
                Assert.AreNotEqual("hidden", Enemy(c).Intent.Kind);
            }
        }

        [Test]
        public void OnlyRaspAndBodgeBringASecondTarget()
        {
            foreach (var pair in Enemies.StoryBosses)
            {
                var ids = Enemies.StoryEncounters[pair.Key];
                Assert.IsTrue(ids.All(Enemies.ById.ContainsKey), pair.Key);
                Assert.AreEqual(pair.Key == "rasp" || pair.Key == "bodge", ids.Any(id => Enemies.ById[id].SecondTarget), pair.Key);
                Assert.IsTrue(ids[0] == pair.Value || pair.Key == "rally", pair.Key);
                Assert.AreEqual($"stories/{pair.Key}_boss", Enemies.ById[ids[0]].Image);
            }
        }

        // ---- les dix cartes d'histoire --------------------------------------------------------------------

        [Test]
        public void PirateSignalFillsTheFeedbackToTenAndBurns()
        {
            var c = Fight("rasp", new[] { "pirateSignal", "cover", "cover", "cover", "cover" }, new EnemySpec("leashedHound", Big));
            Play(c, "pirateSignal");
            Assert.AreEqual(Constants.FeedbackMax, Feedback(c));
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void HerNameAgainDealsThreePerChoirToEveryEnemy()
        {
            var c = Fight("keena", new[] { "herNameAgain", "cover", "cover", "cover", "cover" }, new EnemySpec("leashedHound", Big), new EnemySpec("leashedHound", Big));
            int choir = (int)View(c)["choir"];
            Play(c, "herNameAgain");
            Assert.AreEqual(Big - 3 * choir, Enemy(c, 0).Voice);
            Assert.AreEqual(Big - 3 * choir, Enemy(c, 1).Voice);
        }

        [Test]
        public void MentorsMetronomeReplaysEveryCardInTheMachineOnce()
        {
            var c = Fight("lathe", new[] { "press", "mentorsMetronome", "cover", "cover", "cover" }, new EnemySpec("leashedHound", Big));
            CastAt(c, "press", 0);
            int afterPress = Big - Enemy(c).Voice;
            Play(c, "mentorsMetronome");
            Assert.Greater(Big - Enemy(c).Voice, afterPress);
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
            Assert.AreEqual(1, ((IEnumerable<object>)View(c)["machine"]).Count(), "the card keeps its place in the Machine");
        }

        [Test]
        public void CarStereoTapeCreatesThreeScrapAndSmashes()
        {
            var c = Fight("bodge", new[] { "carStereoTape", "cover", "cover", "cover", "cover" }, new EnemySpec("leashedHound", Big));
            int before = (int)View(c)["scraps"];
            Play(c, "carStereoTape");
            Assert.AreEqual(before + 3, (int)View(c)["scraps"]);
            CollectionAssert.Contains(c.Smashed, c.Smashed.Single());
        }

        [Test]
        public void LayDownArmsLiftsTheFallenAndGivesTwoBracePerCrowd()
        {
            var c = Fight("rally", new[] { "layDownArms", "cover", "cover", "cover", "cover" }, new EnemySpec("leashedHound", Big));
            int crowd = (int)View(c)["crowd"];
            Play(c, "layDownArms");
            Assert.AreEqual(2 * (int)View(c)["crowd"], c.Snapshot().Player.Brace);
            Assert.GreaterOrEqual((int)View(c)["crowd"], crowd);
        }

        [Test]
        public void TwoVoicesCountsAsBothVoicesAndRaisesTheChainByTwo()
        {
            var c = Fight("mend", new[] { "handshake", "twoVoices", "cover", "cover", "cover" }, new EnemySpec("leashedHound", Big));
            Play(c, "handshake");
            Assert.AreEqual(1, (int)View(c)["chain"]);
            Play(c, "twoVoices");
            Assert.AreEqual(3, (int)View(c)["chain"]);
        }

        [Test]
        public void AllowedToCryGivesFiveBraceAndHealsOnePerHeartacheSpent()
        {
            var c = Fight("fray", new[] { "sleeveHeart", "sleeveHeart", "allowedToCry", "cover", "cover" }, new EnemySpec("leashedHound", Big));
            Play(c, "sleeveHeart");
            Play(c, "sleeveHeart");
            int heartache = (int)View(c)["heartache"];
            Assert.GreaterOrEqual(heartache, 2);
            int brace = c.Snapshot().Player.Brace;
            Play(c, "allowedToCry");
            Assert.AreEqual(brace + 5, c.Snapshot().Player.Brace);
            Assert.AreEqual(0, (int)View(c)["heartache"]);
        }

        [Test]
        public void WakeCallMakesEveryStarFallAndBurns()
        {
            var c = Fight("tarry", new[] { "distantHum", "wakeCall", "cover", "cover", "cover" }, new EnemySpec("leashedHound", Big));
            CastAt(c, "distantHum", 0);
            Assert.AreEqual(Big, Enemy(c).Voice);
            Play(c, "wakeCall");
            Assert.Less(Enemy(c).Voice, Big);
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void SirenBankSamplesEveryEnemyIntent()
        {
            var c = Fight("crank", new[] { "sirenBank", "cover", "cover", "cover", "cover" }, new EnemySpec("leashedHound", Big), new EnemySpec("patrolRecruit", Big));
            var events = Play(c, "sirenBank").Events;
            Assert.AreEqual(2, OfType(events, "sample").Count);
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void JailbreakUnplugsEveryFilterOnEnemiesAndHitsSixPerLevel()
        {
            var c = Fight("pager", new[] { "lowPass", "jailbreak", "cover", "cover", "cover" }, new EnemySpec("leashedHound", Big));
            CastAt(c, "lowPass", 0);
            Assert.AreEqual(1, ((IEnumerable<object>)View(c)["rack"]).Count());
            int before = Enemy(c).Voice;
            CastAt(c, "jailbreak", 0);
            Assert.AreEqual(0, ((IEnumerable<object>)View(c)["rack"]).Count());
            Assert.AreEqual(before - 6, Enemy(c).Voice);
        }
    }
}
