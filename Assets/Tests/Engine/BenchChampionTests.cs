using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Part moteur de proto/test/{fray,tarry,crank,pager,lives}.test.js : règles de chaque champion de banc et vie supplémentaire.</summary>
    public class BenchChampionTests
    {
        private const int Pad = 40;
        private const int Starlight = 2;
        private const int MaxVoice = 60;
        private static readonly EnemySpec Hound = new EnemySpec("leashedHound", Big);

        private static Combat Make(string champion, string[] deck, EnemySpec[] enemies = null, int voice = Big, int? maxVoice = null)
        {
            var full = deck.Select(id => new DeckCard(id)).ToList();
            while (full.Count < Pad) full.Add("cover");
            return new Combat(new CombatOptions
            {
                Rng = new Rng(1), Deck = full, Enemies = enemies ?? new[] { Hound }, Voice = voice, MaxVoice = maxVoice ?? voice,
                ShuffleDeck = false, Champion = champion,
            });
        }

        private static string FirstUid(Combat c) => c.Snapshot().Enemies[0].Uid;
        private static int Dealt(Combat c, int index = 0) => Big - c.Snapshot().Enemies[index].Voice;
        private static int Brace(Combat c) => c.Snapshot().Player.Brace;
        private static int Hand(Combat c) => c.Snapshot().Hand.Count;

        // ---- Cartes et listes -------------------------------------------------------------------------------

        [TestCase("fray", 25, 22)]
        [TestCase("tarry", 25, 22)]
        [TestCase("crank", 26, 22)]
        [TestCase("pager", 25, 22)]
        public void BenchChampionsAreRegisteredWithTheirCards(string id, int cards, int rewardPool)
        {
            var def = Cards.ChampionOf(id);
            Assert.AreEqual(id, def.Id);
            Assert.AreEqual(cards, def.Cards.Count);
            Assert.AreEqual(rewardPool, def.RewardPool.Count);
            Assert.AreEqual(10, def.StarterDeck.Count);
            Assert.IsTrue(def.Cards.All(card => Cards.ById.ContainsKey(card.Id)));
        }

        [Test]
        public void AllElevenChampionsAreRegistered() => Assert.AreEqual(11, Cards.Champions.Count);

        // ---- Vie supplémentaire -----------------------------------------------------------------------------

        [Test]
        public void ALifeLiftsTheChampionToAQuarterOfMaxVoiceWithoutBrace()
        {
            var c = new Combat(new CombatOptions
            {
                Rng = new Rng(1), Deck = Repeat("hit", 12).Select(id => new DeckCard(id)).ToList(),
                Enemies = new[] { new EnemySpec("leashedHound", 500) }, Voice = 3, ShuffleDeck = false, Lives = 1,
            });
            var events = Cycle(c);
            Assert.IsNull(c.Result);
            Assert.AreEqual((int)Math.Ceiling(Constants.VoiceOf("rasp") * Constants.ReviveShare), c.Snapshot().Player.Voice);
            Assert.AreEqual(18, c.Snapshot().Player.Voice);
            Assert.AreEqual(0, Brace(c));
            Assert.AreEqual(0, c.LivesLeft);
            Assert.AreEqual(1, events.Count(e => e.Type == "revive"));
        }

        [Test]
        public void WithoutALifeTheChampionFalls()
        {
            var c = new Combat(new CombatOptions
            {
                Rng = new Rng(1), Deck = Repeat("hit", 12).Select(id => new DeckCard(id)).ToList(),
                Enemies = new[] { new EnemySpec("leashedHound", 500) }, Voice = 3, ShuffleDeck = false, Lives = 0,
            });
            Cycle(c);
            Assert.AreEqual("lost", c.Result);
        }

        // ---- Fray -------------------------------------------------------------------------------------------

        private static int Heartache(Combat c) => Convert.ToInt32(c.Snapshot().Champion["heartache"]);

        private static void Charge(Combat c, int n)
        {
            for (int i = 0; i < n; i++) Play(c, "sourCandy");
        }

        [Test]
        public void FrayHurtGivesThreeHeartachePerAttackThatTakesVoice()
        {
            var c = Make("fray", Repeat("twinkle", 5));
            Cycle(c);
            Assert.AreEqual(3, Heartache(c));
        }

        [Test]
        public void FrayScreamSpendsAllTheHeartache()
        {
            var c = Make("fray", new[] { "prizeSpeech", "prizeSpeech", "sourCandy", "sourCandy", "sourCandy" });
            Play(c, "prizeSpeech", FirstUid(c));
            Assert.AreEqual(4, Dealt(c));
            Charge(c, 3);
            Play(c, "prizeSpeech", FirstUid(c));
            Assert.AreEqual(4 + 4 + 3 * 3, Dealt(c));
            Assert.AreEqual(0, Heartache(c));
        }

        [Test]
        public void FrayScreamHealsOneVoiceForEveryTwoHeartacheSpent()
        {
            var c = Make("fray", new[] { "prizeSpeech", "sourCandy", "sourCandy", "sourCandy", "sourCandy" }, voice: 40, maxVoice: 78);
            Charge(c, 4);
            Play(c, "prizeSpeech", FirstUid(c));
            Assert.AreEqual(40 + 4 / 2, c.Snapshot().Player.Voice);
        }

        [Test]
        public void FrayScreamXSpendsExactlyXOrNothing()
        {
            var c = Make("fray", new[] { "tornSleeve", "tornSleeve", "sourCandy", "sourCandy", "sourCandy" });
            Play(c, "tornSleeve");
            Assert.AreEqual(3, Brace(c));
            Charge(c, 3);
            Play(c, "tornSleeve");
            Assert.AreEqual(3 + 3 + 9, Brace(c));
            Assert.AreEqual(1, Heartache(c));
        }

        [Test]
        public void FrayHeartacheCapsAtTenAndFifteenWithTruancy()
        {
            var c = Make("fray", new[] { "overshare", "overshare", "overshare", "overshare", "overshare", "overshare", "overshare", "overshare", "truancy" });
            for (int i = 0; i < 5; i++) Play(c, "overshare");
            Assert.AreEqual(10, Heartache(c));
            Play(c, "truancy");
            for (int i = 0; i < 3; i++) Play(c, "overshare");
            Assert.AreEqual(15, Heartache(c));
        }

        [Test]
        public void FrayPerfectlyFineHalvesScreamRoundedUp()
        {
            var c = Make("fray", new[] { "perfectlyFine", "crescendo", "sourCandy", "sourCandy", "sourCandy", "spokenWord" });
            Play(c, "perfectlyFine");
            Charge(c, 3);
            Play(c, "crescendo", FirstUid(c));
            Assert.AreEqual(8 + 3 * 2, Dealt(c));
            Assert.AreEqual(1, Heartache(c));
        }

        [Test]
        public void FrayMothHitsARandomEnemyForTheHeartacheSpent()
        {
            var c = Make("fray", new[] { "moth", "sourCandy", "sourCandy", "prizeSpeech", "twinkle" });
            Play(c, "moth");
            Charge(c, 2);
            Play(c, "prizeSpeech", FirstUid(c));
            Assert.AreEqual(4 + 3 * 2 + 2, Dealt(c));
        }

        // ---- Tarry ------------------------------------------------------------------------------------------

        private static IEnumerable<IDictionary<string, object>> Sky(Combat c) =>
            ((System.Collections.IEnumerable)c.Snapshot().Champion["sky"]).Cast<IDictionary<string, object>>();

        [Test]
        public void TarryDelayOneStarFallsNextTurnWithStarlight()
        {
            var c = Make("tarry", new[] { "distantHum" });
            Play(c, "distantHum", FirstUid(c));
            Assert.AreEqual(0, Dealt(c));
            var star = Sky(c).Single();
            Assert.AreEqual(1, Convert.ToInt32(star["slot"]));
            Assert.AreEqual(7, Convert.ToInt32(star["amount"]));
            Cycle(c);
            Assert.AreEqual(7 + Starlight, Dealt(c));
            Assert.IsEmpty(Sky(c));
        }

        [Test]
        public void TarryStarsFallFromTheOldestToTheNewest()
        {
            var c = Make("tarry", new[] { "distantHum", "tarryLoFi" });
            Play(c, "distantHum", FirstUid(c));
            Play(c, "tarryLoFi", FirstUid(c));
            var falls = Cycle(c).Where(e => e.Type == "starFall").ToList();
            Assert.AreEqual(2, falls.Count);
            Assert.AreEqual(7 + 5 + 2 * Starlight, Dealt(c));
        }

        [Test]
        public void TarryNightSkyHoldsFourStars()
        {
            var c = Make("tarry", Repeat("tarryLoFi", 5));
            for (int i = 0; i < 4; i++) Play(c, "tarryLoFi", FirstUid(c));
            Assert.AreEqual(4, Sky(c).Count());
            Assert.AreEqual(0, Dealt(c));
            Play(c, "tarryLoFi", FirstUid(c));
            Assert.AreEqual(4, Sky(c).Count());
            Assert.AreEqual(5, Dealt(c));
        }

        [Test]
        public void TarryDaybreakDropsEveryStarWithItsFullStarlight()
        {
            var c = Make("tarry", new[] { "namedStar", "distantHum", "daybreak" });
            Play(c, "namedStar", FirstUid(c));
            Play(c, "distantHum", FirstUid(c));
            Play(c, "daybreak", FirstUid(c));
            Assert.AreEqual((8 + 3 * Starlight) + (7 + Starlight), Dealt(c));
            Assert.IsEmpty(Sky(c));
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void TarryWennaHitsEveryEnemyOnEachFall()
        {
            var c = Make("tarry", new[] { "distantHum", "tarryLoFi", "wenna" }, new[] { Hound, Hound });
            Play(c, "distantHum", FirstUid(c));
            Play(c, "tarryLoFi", FirstUid(c));
            Play(c, "wenna");
            Cycle(c);
            Assert.AreEqual(7 + 5 + 2 * Starlight + 2 * 3, Dealt(c, 0));
            Assert.AreEqual(2 * 3, Dealt(c, 1));
        }

        // ---- Crank ------------------------------------------------------------------------------------------

        private static IEnumerable<IDictionary<string, object>> Samples(Combat c) =>
            ((System.Collections.IEnumerable)c.Snapshot().Champion["samples"]).Cast<IDictionary<string, object>>();

        [Test]
        public void CrankSamplingAMultiHitAttackKeepsItsTimes()
        {
            var c = Make("crank", new[] { "needleDrop" });
            Play(c, "needleDrop");
            var s = Samples(c).Single();
            Assert.AreEqual("attack", s["kind"]);
            Assert.AreEqual(2, Convert.ToInt32(s["amount"]));
            Assert.AreEqual(2, Convert.ToInt32(s["times"]));
        }

        [Test]
        public void CrankSampledCopyStaysInHandWithFrozenFigures()
        {
            var c = Make("crank", new[] { "needleDrop" }, new[] { Recruit });
            Play(c, "needleDrop");
            var before = Convert.ToInt32(Samples(c).Single()["amount"]);
            Cycle(c);
            Assert.AreEqual(before, Convert.ToInt32(Samples(c).Single()["amount"]));
            Assert.AreEqual(5, before);
            Assert.IsNotNull(HandCard(c, "sampled"));
        }

        [Test]
        public void CrankPlayingTheCopyDealsTheFrozenDamage()
        {
            var c = Make("crank", new[] { "needleDrop" });
            Play(c, "needleDrop");
            var damages = Play(c, "sampled", FirstUid(c)).Events.Where(e => e.Type == "damage").Select(e => e.Get<int>("amount")).ToList();
            CollectionAssert.AreEqual(new[] { 2, 2 }, damages);
            Assert.IsNull(HandCard(c, "sampled"));
        }

        // ---- Pager ------------------------------------------------------------------------------------------

        private static List<string> Rack(Combat c) =>
            ((System.Collections.IEnumerable)c.Snapshot().Champion["rack"]).Cast<IDictionary<string, object>>()
                .Select(e => $"{e["effect"]}:{e["target"]}:{e["level"]}").ToList();

        private static void ChooseEffect(Combat c, string effect)
        {
            var rack = ((System.Collections.IEnumerable)c.Snapshot().Champion["rack"]).Cast<IDictionary<string, object>>();
            var pick = rack.First(e => (string)e["effect"] == effect && c.Snapshot().Choice.Options.Contains((string)e["uid"]));
            c.Choose((string)pick["uid"]);
        }

        [Test]
        public void PagerPlugInRisesToLevelTwoAndNoFurther()
        {
            var c = Make("pager", new[] { "lowPass", "lowPass", "lowPass" });
            string e1 = FirstUid(c);
            Play(c, "lowPass", e1);
            CollectionAssert.AreEqual(new[] { $"lowPass:{e1}:1" }, Rack(c));
            Play(c, "lowPass", e1);
            CollectionAssert.AreEqual(new[] { $"lowPass:{e1}:2" }, Rack(c));
            Play(c, "lowPass", e1);
            CollectionAssert.AreEqual(new[] { $"lowPass:{e1}:2" }, Rack(c));
        }

        [Test]
        public void PagerLowPassCutsOnePerLevel()
        {
            var c = Make("pager", new[] { "lowPass", "lowPass" });
            Play(c, "lowPass", FirstUid(c));
            Play(c, "lowPass", FirstUid(c));
            var hits = Cycle(c).Where(e => e.Type == "hit").Select(e => e.Get<int>("amount")).ToList();
            CollectionAssert.AreEqual(new[] { 2, 2 }, hits);
        }

        [Test]
        public void PagerGateCancelsAHitUnderItsThreshold()
        {
            var c = Make("pager", new[] { "lowPass", "gate" });
            Play(c, "lowPass", FirstUid(c));
            Play(c, "gate", FirstUid(c));
            var hits = Cycle(c).Where(e => e.Type == "hit").Select(e => e.Get<int>("amount")).ToList();
            CollectionAssert.AreEqual(new[] { 0, 0 }, hits);
        }

        [Test]
        public void PagerPullThePlugDealsEightPerLevelLost()
        {
            var c = Make("pager", new[] { "lowPass", "lowPass", "pullThePlug" });
            string e1 = FirstUid(c);
            Play(c, "lowPass", e1);
            Play(c, "lowPass", e1);
            Play(c, "pullThePlug", e1);
            ChooseEffect(c, "lowPass");
            Assert.IsEmpty(Rack(c));
            Assert.AreEqual(16, Dealt(c));
        }

        [Test]
        public void PagerDeadAirUnplugsEverythingAndHitsAllPerLevel()
        {
            var c = Make("pager", new[] { "lowPass", "boost", "deadAir" }, new[] { Hound, Hound });
            Play(c, "lowPass", FirstUid(c));
            Play(c, "boost");
            Play(c, "deadAir");
            Assert.IsEmpty(Rack(c));
            Assert.AreEqual(10, Dealt(c, 0));
            Assert.AreEqual(10, Dealt(c, 1));
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
        }

        private static readonly EnemySpec Recruit = TestHelpers.Recruit;
    }
}
