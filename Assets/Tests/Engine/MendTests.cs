using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Traduction de la part moteur de proto/test/mend.test.js et mendChain.test.js (sans les tests de Run, de panneau ni d'audio).</summary>
    public class MendTests
    {
        private const int Pad = 40;
        private const int PlayerVoice = 500;
        private const string Hound = "Leashed Hound";

        private static readonly EnemySpec[] OneHound = { new EnemySpec("leashedHound", Big) };
        private static readonly EnemySpec[] TwoHounds = { new EnemySpec("leashedHound", Big), new EnemySpec("leashedHound", Big) };
        private static readonly EnemySpec[] Inert = { new EnemySpec("announcer", Big) };

        private static readonly string[] MendIds =
        {
            "handshake", "warCry", "cleanVocals", "fryScream", "harmony", "gutturals", "patois", "armWrestle", "sideBet", "drop", "chug",
            "sewnPatch", "bridge", "pinchHarmonic", "openCouncil", "truce", "bloodFeud", "slam", "patchwork", "ottilie", "unison",
            "endOfTheFeud", "allClansSign", "brask",
        };

        /// <summary>L'ordre du deck est l'ordre de pioche : les cinq premières cartes forment la main de départ.</summary>
        private static Combat Mend(string[] deck, EnemySpec[] enemies = null)
        {
            var full = deck.Select(id => new DeckCard(id)).ToList();
            while (full.Count < Pad) full.Add("cover");
            return new Combat(new CombatOptions
            {
                Rng = new Rng(1), Deck = full, Enemies = enemies ?? OneHound, Voice = PlayerVoice, MaxVoice = PlayerVoice,
                ShuffleDeck = false, Champion = "mend",
            });
        }

        private static string[] Deck(params string[] ids) => ids;

        private static IReadOnlyDictionary<string, object> View(Combat c) => c.Snapshot().Champion;

        private static int Chain(Combat c) => (int)View(c)["chain"];

        private static int Signs(Combat c) => (int)View(c)["signs"];

        private static string LastVoice(Combat c) => (string)View(c)["lastVoice"];

        private static int Brace(Combat c) => c.Snapshot().Player.Brace;

        private static int Beats(Combat c) => c.Snapshot().Player.Beats;

        private static int HandSize(Combat c) => c.Snapshot().Hand.Count;

        private static int Dealt(Combat c, string name = Hound) => Big - VoiceOf(c, name);

        private static List<GameEvent> Types(IEnumerable<GameEvent> events, string type) => events.Where(e => e.Type == type).ToList();

        private static int[] DamageOf(IEnumerable<GameEvent> events) => Types(events, "damage").Select(e => e.Get<int>("amount")).ToArray();

        private static string[] Kinds(IEnumerable<GameEvent> events) => Types(events, "chain").Select(e => e.Get<string>("kind")).ToArray();

        private static void PlayAll(Combat c, params string[] ids)
        {
            foreach (var id in ids) Play(c, id);
        }

        private static string FirstUid(Combat c) => c.Snapshot().Enemies[0].Uid;

        private static ChampionDef MendDef() => Lullbreakers.Engine.Cards.ChampionOf("mend");

        private static CardDef Def(string id) => Lullbreakers.Engine.Cards.ById[id];

        // ---- définition ------------------------------------------------------

        [Test]
        public void DeckRewardPoolCardIdsCostsAndVoices()
        {
            var def = MendDef();
            Assert.AreEqual("mend", def.Id);
            Assert.AreEqual("Mend", def.Name);
            Assert.AreEqual("she", def.Pronoun);
            int Count(string id) => def.StarterDeck.Count(x => x == id);
            Assert.AreEqual(
                new[] { 2, 1, 2, 2, 1, 1, 1 },
                new[] { "hit", "cover", "handshake", "warCry", "chug", "sewnPatch", "drop" }.Select(Count).ToArray());
            Assert.AreEqual(10, def.StarterDeck.Count);
            Assert.AreEqual(MendIds.Concat(new[] { "twoVoices" }).ToArray(), def.Cards.Select(d => d.Id).ToArray());
            Assert.AreEqual(22, def.RewardPool.Count);
            foreach (var id in new[] { "handshake", "warCry" }) Assert.IsFalse(def.RewardPool.Contains(id));
            Assert.IsTrue(def.RewardPool.Contains("drop"));
            int Rarities(Rarity r) => def.RewardPool.Count(id => Def(id).Rarity == r);
            Assert.AreEqual(new[] { 10, 8, 4 }, new[] { Rarities(Rarity.Common), Rarities(Rarity.Uncommon), Rarities(Rarity.Rare) });
            Assert.AreEqual(
                new[] { 1, 1, 1, 1, 1, 1, 0, 1, 0, 1, 0, 0, 1, 1, 1, 2, 2, 2, 1, 1, 3, 2, 1, 2 },
                MendIds.Select(id => Def(id).Cost).ToArray());
            Assert.AreEqual(
                new[]
                {
                    "clean", "scream", "clean", "scream", "clean", "scream", "any", "scream", "clean", null, "scream", "clean", "any",
                    "scream", null, "clean", "scream", null, null, null, null, null, "clean", null,
                },
                MendIds.Select(id => Def(id).Voice).ToArray());
            Assert.AreEqual(new[] { "drop", "slam", "unison" }, MendIds.Where(id => Def(id).Breakdown).ToArray());
            Assert.AreEqual(10, Def("ottilie").AllyVoice);
            Assert.AreEqual("ottilie_zine_a", Def("ottilie").Image);
            Assert.AreEqual(16, Def("brask").AllyVoice);
            Assert.AreEqual("brask_zine_a", Def("brask").Image);
        }

        [Test]
        public void TheSnapshotNamesMendWithAnEmptyChain()
        {
            var view = View(Mend(Deck("hit")));
            Assert.AreEqual("mend", view["id"]);
            Assert.AreEqual(0, view["chain"]);
            Assert.IsNull(view["lastVoice"]);
            Assert.AreEqual(6, view["max"]);
            Assert.AreEqual(false, view["keeps"]);
            Assert.AreEqual(false, view["feud"]);
            Assert.AreEqual(0, view["signs"]);
        }

        // ---- cartes ----------------------------------------------------------

        [Test]
        public void HitAndCoverKeepTheirCommonValuesAndLeaveTheChainAlone()
        {
            var c = Mend(Deck("sewnPatch", "hit", "cover", "chug"));
            PlayAll(c, "sewnPatch", "hit", "cover");
            Assert.AreEqual(6, Dealt(c));
            Assert.AreEqual(2 + 5, Brace(c));
            Play(c, "chug");
            Assert.AreEqual(2, Chain(c));
        }

        [Test]
        public void HandshakeGains6Brace()
        {
            var c = Mend(Deck("handshake"));
            Play(c, "handshake");
            Assert.AreEqual(6, Brace(c));
        }

        [Test]
        public void WarCryDeals5()
        {
            var c = Mend(Deck("warCry"));
            Play(c, "warCry");
            Assert.AreEqual(5, Dealt(c));
        }

        [Test]
        public void CleanVocalsDeals6()
        {
            var c = Mend(Deck("cleanVocals"));
            Play(c, "cleanVocals");
            Assert.AreEqual(6, Dealt(c));
        }

        [Test]
        public void FryScreamDeals4AndCracksOnce()
        {
            var c = Mend(Deck("fryScream"));
            Play(c, "fryScream");
            Assert.AreEqual(4, Dealt(c));
            Assert.AreEqual(1, EnemyNamed(c, Hound).Crack);
        }

        [Test]
        public void HarmonyGains6Brace()
        {
            var c = Mend(Deck("harmony"));
            Play(c, "harmony");
            Assert.AreEqual(6, Brace(c));
        }

        [Test]
        public void GutturalsGains4BraceAndMutesTheTarget()
        {
            var c = Mend(Deck("gutturals"));
            Play(c, "gutturals");
            Assert.AreEqual(4, Brace(c));
            Assert.AreEqual(1, EnemyNamed(c, Hound).Mute);
        }

        [Test]
        public void PatoisCostsNothingAndDrawsACard()
        {
            var c = Mend(Deck("patois"));
            int before = c.Snapshot().Piles.Draw;
            Play(c, "patois");
            Assert.AreEqual(4, Beats(c));
            Assert.AreEqual(before - 1, c.Snapshot().Piles.Draw);
            Assert.AreEqual(5, HandSize(c));
        }

        [Test]
        public void ArmWrestleDeals8AndFourMoreAgainstAnEnemyThatIntendsToAttack()
        {
            var calm = Mend(Deck("armWrestle"), Inert);
            Play(calm, "armWrestle");
            Assert.AreEqual(8, Dealt(calm, "Announcer"));
            var attacked = Mend(Deck("armWrestle"));
            Play(attacked, "armWrestle");
            Assert.AreEqual(12, Dealt(attacked));
        }

        [Test]
        public void SideBetCostsNothingAndDoesNothingByItself()
        {
            var c = Mend(Deck("sideBet"));
            Play(c, "sideBet");
            Assert.AreEqual(4, Beats(c));
            Cycle(c);
            Assert.AreEqual(5, HandSize(c));
        }

        [Test]
        public void DropDeals8TimesTheChainAndALoneDropHitsOnce()
        {
            var alone = Mend(Deck("drop"));
            var result = Play(alone, "drop");
            Assert.AreEqual(8, Dealt(alone));
            Assert.AreEqual(new[] { (0, 1) }, Types(result.Events, "breakdown").Select(e => (e.Get<int>("chain"), e.Get<int>("multiplier"))).ToArray());
            var chained = Mend(Deck("sewnPatch", "chug", "sewnPatch", "drop"));
            PlayAll(chained, "sewnPatch", "chug", "sewnPatch");
            Assert.AreEqual(new[] { 24 }, DamageOf(Play(chained, "drop").Events));
        }

        [Test]
        public void ChugCostsNothingAndDeals3()
        {
            var c = Mend(Deck("chug"));
            Play(c, "chug");
            Assert.AreEqual(4, Beats(c));
            Assert.AreEqual(3, Dealt(c));
        }

        [Test]
        public void SewnPatchCostsNothingAndGains2Brace()
        {
            var c = Mend(Deck("sewnPatch"));
            Play(c, "sewnPatch");
            Assert.AreEqual(4, Beats(c));
            Assert.AreEqual(2, Brace(c));
        }

        [Test]
        public void BridgeIsAnyThenChainPlusOneAndDrawsACard()
        {
            var c = Mend(Deck("bridge"));
            int before = c.Snapshot().Piles.Draw;
            Play(c, "bridge");
            Assert.AreEqual(2, Chain(c));
            Assert.AreEqual("any", LastVoice(c));
            Assert.AreEqual(before - 1, c.Snapshot().Piles.Draw);
        }

        [Test]
        public void PinchHarmonicDeals5Twice()
        {
            var c = Mend(Deck("pinchHarmonic"));
            Assert.AreEqual(new[] { 5, 5 }, DamageOf(Play(c, "pinchHarmonic").Events));
        }

        [Test]
        public void OpenCouncilIsAnAnthemThatKeepsTheChain()
        {
            var c = Mend(Deck("openCouncil"));
            Play(c, "openCouncil");
            Assert.AreEqual(new[] { "openCouncil" }, c.Snapshot().Anthems.Select(a => a.Id).ToArray());
            Assert.AreEqual(true, View(c)["keeps"]);
        }

        [Test]
        public void TruceGains10BraceAndMutesAllEnemies()
        {
            var c = Mend(Deck("truce"), TwoHounds);
            Play(c, "truce");
            Assert.AreEqual(10, Brace(c));
            Assert.AreEqual(2, Beats(c));
            Assert.AreEqual(new[] { 1, 1 }, c.Snapshot().Enemies.Select(e => e.Mute).ToArray());
        }

        [Test]
        public void BloodFeudHitsOneBelowChain3AndAllFromChain3()
        {
            var single = Mend(Deck("bloodFeud"), TwoHounds);
            Play(single, "bloodFeud", FirstUid(single));
            Assert.AreEqual(new[] { 12, 0 }, single.Snapshot().Enemies.Select(e => Big - e.Voice).ToArray());
            var all = Mend(Deck("sewnPatch", "chug", "harmony", "bloodFeud"), TwoHounds);
            string first = FirstUid(all);
            Play(all, "sewnPatch");
            Play(all, "chug", first);
            Play(all, "harmony");
            var result = Play(all, "bloodFeud", first);
            Assert.AreEqual(4, Chain(all));
            Assert.AreEqual(new[] { 12, 12 }, DamageOf(result.Events));
        }

        [Test]
        public void BloodFeudCountsItsOwnVoice()
        {
            var c = Mend(Deck("sewnPatch", "bloodFeud"), TwoHounds);
            Play(c, "sewnPatch");
            Play(c, "bloodFeud", FirstUid(c));
            Assert.AreEqual(2, Chain(c));
            Assert.AreEqual(new[] { 12, 0 }, c.Snapshot().Enemies.Select(e => Big - e.Voice).ToArray());
        }

        [Test]
        public void SlamDealsFourTimesTheChainToAllEnemies()
        {
            var c = Mend(Deck("sewnPatch", "chug", "slam"), TwoHounds);
            Play(c, "sewnPatch");
            Play(c, "chug", FirstUid(c));
            Assert.AreEqual(new[] { 8, 8 }, DamageOf(Play(c, "slam").Events));
            Assert.AreEqual(2, Beats(c));
        }

        [Test]
        public void PatchworkGains2BraceWheneverTheChainGoesUp()
        {
            var c = Mend(Deck("patchwork", "sewnPatch", "chug"));
            Play(c, "patchwork");
            Assert.AreEqual(new[] { "patchwork" }, c.Snapshot().Anthems.Select(a => a.Id).ToArray());
            PlayAll(c, "sewnPatch", "chug");
            Assert.AreEqual(2 + 4, Brace(c));
        }

        [Test]
        public void OttilieIsAnAllyWithVoice10()
        {
            var c = Mend(Deck("ottilie"));
            Play(c, "ottilie");
            Assert.AreEqual("ottilie", c.Snapshot().Ally.Id);
            Assert.AreEqual(10, c.Snapshot().Ally.Voice);
        }

        [Test]
        public void UnisonDeals6TimesTheChainAndBurns()
        {
            var c = Mend(Deck("sewnPatch", "chug", "unison"));
            PlayAll(c, "sewnPatch", "chug");
            Assert.AreEqual(new[] { 12 }, DamageOf(Play(c, "unison").Events));
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void TheEndOfTheFeudSetsTheFeudFlag()
        {
            var c = Mend(Deck("endOfTheFeud"));
            Play(c, "endOfTheFeud");
            Assert.AreEqual(new[] { "endOfTheFeud" }, c.Snapshot().Anthems.Select(a => a.Id).ToArray());
            Assert.AreEqual(true, View(c)["feud"]);
        }

        [Test]
        public void AllClansSignIsCleanArmsOneSignAndBurns()
        {
            var c = Mend(Deck("allClansSign"));
            Play(c, "allClansSign");
            Assert.AreEqual(1, Signs(c));
            Assert.AreEqual(1, Chain(c));
            Assert.AreEqual("clean", LastVoice(c));
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void BraskIsAnAllyWithVoice16()
        {
            var c = Mend(Deck("brask"));
            Play(c, "brask");
            Assert.AreEqual("brask", c.Snapshot().Ally.Id);
            Assert.AreEqual(16, c.Snapshot().Ally.Voice);
        }

        [Test]
        public void AMendFightPlaysOutWithTheGreedyBot()
        {
            var deck = MendDef().StarterDeck.Concat(MendDef().RewardPool).ToArray();
            var c = Mend(deck, new[] { new EnemySpec("patrolRecruit", 30) });
            for (int turn = 0; turn < 10 && c.Result == null; turn++)
            {
                foreach (var card in c.Snapshot().Hand.Where(h => h.Playable).ToList())
                {
                    if (c.Result == null) c.PlayCard(card.Uid, c.Snapshot().Enemies.FirstOrDefault()?.Uid);
                }
                if (c.Result == null) Cycle(c);
            }
            Assert.AreEqual("won", c.Result);
        }

        // ---- la Chain --------------------------------------------------------

        [Test]
        public void TheChainStartsAt1OnTheFirstVoiceThenRisesWithADifferentVoice()
        {
            var c = Mend(Deck("sewnPatch", "chug", "sewnPatch"));
            var first = Types(Play(c, "sewnPatch").Events, "chain").Single();
            Assert.AreEqual((1, "clean", "start"), (first.Get<int>("chain"), first.Get<string>("voice"), first.Get<string>("kind")));
            var second = Types(Play(c, "chug").Events, "chain").Single();
            Assert.AreEqual((2, "scream", "up"), (second.Get<int>("chain"), second.Get<string>("voice"), second.Get<string>("kind")));
            Play(c, "sewnPatch");
            Assert.AreEqual((3, "clean"), (Chain(c), LastVoice(c)));
        }

        [Test]
        public void TheSameVoiceTwiceBreaksTheChainWhichRestartsAt1()
        {
            var c = Mend(Deck("chug", "sewnPatch", "chug", "chug"));
            PlayAll(c, "chug", "sewnPatch", "chug");
            Assert.AreEqual(3, Chain(c));
            var broken = Play(c, "chug");
            Assert.AreEqual(new[] { "break" }, Kinds(broken.Events));
            Assert.AreEqual((1, "scream"), (Chain(c), LastVoice(c)));
        }

        [Test]
        public void AnyAtTheStartGivesChain1AndKeepsAny()
        {
            var c = Mend(Deck("patois", "chug", "patois"));
            var first = Types(Play(c, "patois").Events, "chain").Single();
            Assert.AreEqual((1, "any", "start"), (first.Get<int>("chain"), first.Get<string>("voice"), first.Get<string>("kind")));
            Play(c, "chug");
            Assert.AreEqual((2, "scream"), (Chain(c), LastVoice(c)));
            Play(c, "patois");
            Assert.AreEqual((3, "any"), (Chain(c), LastVoice(c)));
            var same = Mend(Deck("patois", "chug"));
            PlayAll(same, "patois", "chug");
            Assert.AreEqual(2, Chain(same));
        }

        [Test]
        public void AnyInTheMiddleOfAChainRaisesItEvenAfterTheSameVoice()
        {
            var c = Mend(Deck("chug", "patois", "chug"));
            PlayAll(c, "chug", "patois", "chug");
            Assert.AreEqual(3, Chain(c));
        }

        [Test]
        public void TheChainStopsAt6AndALostRiseTriggersNoPatchwork()
        {
            var deck = Deck("patchwork", "patois", "patois", "patois", "chug", "sewnPatch", "chug", "sewnPatch", "chug", "sewnPatch");
            var c = Mend(deck);
            PlayAll(c, "patchwork", "patois", "patois", "patois", "chug", "sewnPatch", "chug");
            Assert.AreEqual(6, Chain(c));
            Assert.AreEqual(12 + 2, Brace(c));
            var capped = Play(c, "sewnPatch");
            Assert.AreEqual(6, Chain(c));
            Assert.AreEqual(12 + 2 + 2, Brace(c));
            var full = Types(capped.Events, "chain").Select(e => (e.Get<string>("kind"), e.Get<int>("chain"), e.Text)).ToArray();
            Assert.AreEqual(new[] { ("full", 6, "Chain stays at 6") }, full);
        }

        [Test]
        public void ABreakdownWithoutAChainCountsX1ThenEverythingClears()
        {
            var none = Mend(Deck("drop"));
            var result = Play(none, "drop");
            Assert.AreEqual(new[] { (0, 1) }, Types(result.Events, "breakdown").Select(e => (e.Get<int>("chain"), e.Get<int>("multiplier"))).ToArray());
            Assert.AreEqual(8, Dealt(none));
            var c = Mend(Deck("sewnPatch", "chug", "sewnPatch", "drop", "chug"));
            PlayAll(c, "sewnPatch", "chug", "sewnPatch");
            var hit = Play(c, "drop");
            Assert.AreEqual(new[] { (3, 3) }, Types(hit.Events, "breakdown").Select(e => (e.Get<int>("chain"), e.Get<int>("multiplier"))).ToArray());
            Assert.AreEqual(new[] { 24 }, DamageOf(hit.Events));
            Assert.AreEqual(0, Chain(c));
            Assert.IsNull(LastVoice(c));
            Play(c, "chug");
            Assert.AreEqual((1, "scream"), (Chain(c), LastVoice(c)));
        }

        [Test]
        public void ACardWithNoVoiceNeitherRaisesNorBreaksTheChain()
        {
            var c = Mend(Deck("chug", "hit", "cover", "drop", "chug"));
            PlayAll(c, "chug", "hit", "cover");
            Assert.AreEqual((1, "scream"), (Chain(c), LastVoice(c)));
        }

        [Test]
        public void TheChainAndTheKeptVoiceResetAtTheEndOfTheTurn()
        {
            var c = Mend(Deck("sewnPatch", "chug"));
            PlayAll(c, "sewnPatch", "chug");
            Assert.AreEqual(2, Chain(c));
            Cycle(c);
            Assert.AreEqual(0, Chain(c));
            Assert.IsNull(LastVoice(c));
        }

        [Test]
        public void TheEndOfTheTurnWritesChainResetsOnlyWhenThereWasAChain()
        {
            var c = Mend(Deck("sewnPatch", "chug"));
            PlayAll(c, "sewnPatch", "chug");
            List<GameEvent> Resets(List<GameEvent> events) => Types(events, "chain").Where(e => e.Get<string>("kind") == "reset").ToList();
            var first = Resets(Cycle(c));
            Assert.AreEqual(new[] { (0, "Chain resets") }, first.Select(e => (e.Get<int>("chain"), e.Text)).ToArray());
            Assert.AreEqual(0, Resets(Cycle(c)).Count);
        }

        [Test]
        public void OpenCouncilKeepsTheChainAndTheVoiceAcrossTurns()
        {
            var c = Mend(Deck("openCouncil", "sewnPatch", "chug", "cover", "cover", "chug"));
            PlayAll(c, "openCouncil", "sewnPatch", "chug");
            Cycle(c);
            Assert.AreEqual((2, "scream", true), (Chain(c), LastVoice(c), (bool)View(c)["keeps"]));
            Play(c, "chug");
            Assert.AreEqual((1, "scream"), (Chain(c), LastVoice(c)));
        }

        [Test]
        public void OpenCouncilABreakdownStillResetsTheChain()
        {
            var c = Mend(Deck("openCouncil", "sewnPatch", "chug", "cover", "cover", "drop"));
            PlayAll(c, "openCouncil", "sewnPatch", "chug");
            Cycle(c);
            Assert.AreEqual(new[] { 16 }, DamageOf(Play(c, "drop").Events));
            Assert.AreEqual(0, Chain(c));
            Assert.IsNull(LastVoice(c));
            Cycle(c);
            Assert.AreEqual(0, Chain(c));
        }

        [Test]
        public void TheEndOfTheFeudTwoIdenticalVoicesRaiseTheChain()
        {
            var c = Mend(Deck("endOfTheFeud", "chug", "chug", "sewnPatch", "sewnPatch"));
            PlayAll(c, "endOfTheFeud", "chug");
            Assert.AreEqual(1, Chain(c));
            Assert.AreEqual(new[] { "up" }, Kinds(Play(c, "chug").Events));
            PlayAll(c, "sewnPatch", "sewnPatch");
            Assert.AreEqual(4, Chain(c));
        }

        [Test]
        public void PatchworkGivesBraceOnEveryRiseNothingOnABreak()
        {
            var c = Mend(Deck("patchwork", "sewnPatch", "sewnPatch", "chug"));
            Play(c, "patchwork");
            Play(c, "sewnPatch");
            Assert.AreEqual(2 + 2, Brace(c));
            Play(c, "sewnPatch");
            Assert.AreEqual(1, Chain(c));
            Assert.AreEqual(2 + 4, Brace(c));
            Play(c, "chug");
            Assert.AreEqual(4 + 4, Brace(c));
        }

        [Test]
        public void PatchworkAlsoReactsToBridge()
        {
            var c = Mend(Deck("patchwork", "bridge"));
            PlayAll(c, "patchwork", "bridge");
            Assert.AreEqual(2, Chain(c));
            Assert.AreEqual(4, Brace(c));
        }

        [Test]
        public void OttilieStartsTheChainAt1AndWithoutOpenCouncilItResetsEveryTurn()
        {
            var c = Mend(Deck("ottilie", "chug"));
            Play(c, "ottilie");
            Assert.AreEqual(0, Chain(c));
            var start = Types(Cycle(c), "chain");
            Assert.AreEqual(new[] { (1, "clean", "start") }, start.Select(e => (e.Get<int>("chain"), e.Get<string>("voice"), e.Get<string>("kind"))).ToArray());
            Assert.AreEqual((1, "clean"), (Chain(c), LastVoice(c)));
            Cycle(c);
            Assert.AreEqual((1, "clean"), (Chain(c), LastVoice(c)));
        }

        [Test]
        public void OttiliesScreamCardRaisesTheChainSheStarted()
        {
            var c = Mend(Deck("ottilie", "cover", "cover", "cover", "cover", "chug", "sewnPatch"));
            Play(c, "ottilie");
            Cycle(c);
            Play(c, "chug");
            Assert.AreEqual(2, Chain(c));
        }

        [Test]
        public void OttilieWithOpenCouncilStartsAnEmptyChainAndLeavesAKeptOneAlone()
        {
            var c = Mend(Deck("ottilie", "openCouncil", "cover", "cover", "cover", "sewnPatch", "chug", "cover", "cover", "cover"));
            PlayAll(c, "ottilie", "openCouncil");
            Cycle(c);
            Assert.AreEqual(1, Chain(c));
            PlayAll(c, "chug", "sewnPatch");
            Assert.AreEqual(3, Chain(c));
            Cycle(c);
            Assert.AreEqual(3, Chain(c));
        }

        [Test]
        public void OttilieAndPatchworkGive2BraceAtTheStartOfTheTurn()
        {
            var c = Mend(Deck("ottilie", "patchwork"));
            PlayAll(c, "ottilie", "patchwork");
            Cycle(c);
            Assert.AreEqual(2, Brace(c));
        }

        [Test]
        public void BraskHits6OnEveryEnemyAfterTheBreakdown()
        {
            var c = Mend(Deck("brask", "drop"), TwoHounds);
            Play(c, "brask");
            var result = Play(c, "drop", FirstUid(c));
            Assert.AreEqual(new[] { 8, 6, 6 }, DamageOf(result.Events));
            Assert.AreEqual(new[] { 14, 6 }, c.Snapshot().Enemies.Select(e => Big - e.Voice).ToArray());
        }

        [Test]
        public void BraskDoesNothingForACardThatIsNotABreakdown()
        {
            var c = Mend(Deck("brask", "cleanVocals"), TwoHounds);
            Play(c, "brask");
            var result = Play(c, "cleanVocals", FirstUid(c));
            Assert.AreEqual(new[] { 6 }, DamageOf(result.Events));
        }

        [Test]
        public void AllClansSignMakesTheNextBreakdownCountTheChainTwice()
        {
            var c = Mend(Deck("allClansSign", "chug", "sewnPatch", "drop"));
            PlayAll(c, "allClansSign", "chug", "sewnPatch");
            Assert.AreEqual((3, 1), (Chain(c), Signs(c)));
            var result = Play(c, "drop");
            Assert.AreEqual(new[] { (3, 6) }, Types(result.Events, "breakdown").Select(e => (e.Get<int>("chain"), e.Get<int>("multiplier"))).ToArray());
            Assert.AreEqual(new[] { 48 }, DamageOf(result.Events));
            Assert.AreEqual(0, Signs(c));
        }

        [Test]
        public void TwoAllClansSignCountTheChainFourTimesAndTheBreakdownSpendsBoth()
        {
            var c = Mend(Deck("allClansSign", "chug", "allClansSign", "drop", "drop"));
            PlayAll(c, "allClansSign", "chug", "allClansSign");
            Assert.AreEqual((3, 2), (Chain(c), Signs(c)));
            Assert.AreEqual(new[] { 96 }, DamageOf(Play(c, "drop").Events));
            Assert.AreEqual(0, Signs(c));
        }

        [Test]
        public void AnUnusedAllClansSignIsLostAtTheEndOfTheTurn()
        {
            var c = Mend(Deck("allClansSign", "cover", "cover", "cover", "cover", "drop"));
            Play(c, "allClansSign");
            Cycle(c);
            Assert.AreEqual(0, Signs(c));
            Play(c, "drop");
            Assert.AreEqual(8, Dealt(c));
        }

        [Test]
        public void SideBetABreakdownTheSameTurnDraws2MoreCardsNextTurnPerCopy()
        {
            var one = Mend(Deck("sideBet", "drop"));
            PlayAll(one, "sideBet", "drop");
            var events = Cycle(one);
            Assert.AreEqual(new[] { 2 }, Types(events, "bet").Select(e => e.Get<int>("cards")).ToArray());
            Assert.AreEqual(7, HandSize(one));
            var two = Mend(Deck("sideBet", "sideBet", "drop"));
            PlayAll(two, "sideBet", "sideBet", "drop");
            Cycle(two);
            Assert.AreEqual(9, HandSize(two));
        }

        [Test]
        public void SideBetTheBreakdownMayComeFirstAndWithoutOneNothingIsDrawn()
        {
            var first = Mend(Deck("drop", "sideBet"));
            PlayAll(first, "drop", "sideBet");
            Cycle(first);
            Assert.AreEqual(7, HandSize(first));
            var lost = Mend(Deck("sideBet"));
            Play(lost, "sideBet");
            var events = Cycle(lost);
            Assert.AreEqual(0, Types(events, "bet").Count);
            Assert.AreEqual(5, HandSize(lost));
        }

        [Test]
        public void TheStateOfATurnDoesNotLeakASideBetPaysOnce()
        {
            var c = Mend(Deck("sideBet", "drop"));
            PlayAll(c, "sideBet", "drop");
            Cycle(c);
            Cycle(c);
            Assert.AreEqual(5, HandSize(c));
        }

        // ---- aperçu de la Chain ----------------------------------------------

        private static Dictionary<string, object> ViewAt(int chain = 0, string lastVoice = null, bool feud = false, int signs = 0) =>
            new Dictionary<string, object>
            {
                { "chain", chain }, { "lastVoice", lastVoice }, { "max", 6 }, { "keeps", false }, { "feud", feud }, { "signs", signs },
            };

        private static void AssertPreview(string kind, int chain, ChainPreview actual)
        {
            Assert.AreEqual((kind, chain), (actual.Kind, actual.Chain));
        }

        [Test]
        public void PreviewChainShowsWhatAVoiceCardWouldDo()
        {
            AssertPreview("start", 1, MendChampion.PreviewChain(ViewAt(), "chug"));
            AssertPreview("break", 1, MendChampion.PreviewChain(ViewAt(2, "scream"), "chug"));
            AssertPreview("up", 3, MendChampion.PreviewChain(ViewAt(2, "scream"), "sewnPatch"));
            AssertPreview("up", 3, MendChampion.PreviewChain(ViewAt(2, "scream"), "patois"));
            AssertPreview("up", 3, MendChampion.PreviewChain(ViewAt(2, "any"), "chug"));
            AssertPreview("up", 3, MendChampion.PreviewChain(ViewAt(2, "scream", feud: true), "chug"));
            AssertPreview("up", 6, MendChampion.PreviewChain(ViewAt(6, "scream"), "sewnPatch"));
            AssertPreview("start", 2, MendChampion.PreviewChain(ViewAt(), "bridge"));
            AssertPreview("none", 0, MendChampion.PreviewChain(ViewAt(), "hit"));
        }

        [Test]
        public void PreviewChainBreakdownDamageWithSignsAtChain0AndForAllEnemies()
        {
            void Check(ChainPreview p, int chain, int multiplier, int damage, bool all)
            {
                Assert.AreEqual(("breakdown", chain, multiplier, damage, all), (p.Kind, p.Chain, p.Multiplier, p.Damage, p.All));
            }
            Check(MendChampion.PreviewChain(ViewAt(), "drop"), 0, 1, 8, false);
            Check(MendChampion.PreviewChain(ViewAt(4, "clean"), "drop"), 4, 4, 32, false);
            Check(MendChampion.PreviewChain(ViewAt(4, "clean", signs: 2), "unison"), 4, 16, 96, false);
            Check(MendChampion.PreviewChain(ViewAt(4, "clean"), "slam"), 4, 4, 16, true);
        }

        [Test]
        public void PreviewChainAgreesWithTheEngineOnTheLiveView()
        {
            var c = Mend(Deck("sewnPatch", "chug", "sewnPatch", "chug", "drop"));
            Play(c, "sewnPatch");
            var expected = MendChampion.PreviewChain(View(c), "chug");
            Play(c, "chug");
            Assert.AreEqual(expected.Chain, Chain(c));
            var drop = MendChampion.PreviewChain(View(c), "drop");
            Assert.AreEqual(new[] { drop.Damage }, DamageOf(Play(c, "drop").Events));
        }
    }
}
