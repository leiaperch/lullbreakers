using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static Lullbreakers.Engine.Tests.TestHelpers;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Traduction de la part moteur de proto/test/rally.test.js et rallyCrowd.test.js (sans les tests de Run, de panneau ni de voix).</summary>
    public class RallyTests
    {
        private const int Pad = 40;
        private const int PlayerVoice = 500;
        private const string Hound = "Leashed Hound";
        private const string HollisName = "Hollis, Turned Guard";
        private const int BailiffLow = 10;
        private const int HoundVoice = 16;

        private static EnemySpec Spec(string id, int voice = Big) => new EnemySpec(id, voice);

        private static readonly EnemySpec[] OneHound = { Spec("leashedHound") };
        private static readonly EnemySpec[] TwoHounds = { Spec("leashedHound"), Spec("leashedHound") };
        private static readonly EnemySpec[] FourHounds = { Spec("leashedHound"), Spec("leashedHound"), Spec("leashedHound"), Spec("leashedHound") };
        private static readonly EnemySpec[] Inert = { Spec("announcer") };

        private static readonly string[] RallyIds =
        {
            "doorsAtSeven", "handUp", "gangVocals", "stageDive", "barricade", "flyer", "circlePit", "strongTea", "youOkay",
            "shoulderPads", "whoDidThis", "moshCall", "xMarks", "holdTheLine", "singalong", "killTheWhistle", "wallOfBodies",
            "rollCall", "pileOn", "joinUs", "bannedInTheCity", "everyName", "tamsin", "hollis",
        };

        /// <summary>L'ordre du deck est l'ordre de pioche : les cinq premières cartes forment la main de départ.</summary>
        private static Combat Rally(string[] deck, EnemySpec[] enemies = null)
        {
            var full = deck.Select(id => new DeckCard(id)).ToList();
            while (full.Count < Pad) full.Add("cover");
            return new Combat(new CombatOptions
            {
                Rng = new Rng(1), Deck = full, Enemies = enemies ?? OneHound, Voice = PlayerVoice, MaxVoice = PlayerVoice,
                ShuffleDeck = false, Champion = "rally",
            });
        }

        private static string[] Copies(string id, int count) => Repeat(id, count);

        private static IReadOnlyDictionary<string, object> View(Combat c) => c.Snapshot().Champion;

        private static int Crowd(Combat c) => (int)View(c)["crowd"];

        private static int Fallen(Combat c) => (int)View(c)["fallen"];

        private static int Lifts(Combat c) => (int)View(c)["lifts"];

        private static int[] State(Combat c) => new[] { Crowd(c), Fallen(c), Lifts(c) };

        private static int Brace(Combat c) => c.Snapshot().Player.Brace;

        private static int Beats(Combat c) => c.Snapshot().Player.Beats;

        private static int HandSize(Combat c) => c.Snapshot().Hand.Count;

        private static int Dealt(Combat c, string name = Hound) => Big - VoiceOf(c, name);

        private static List<GameEvent> Types(IEnumerable<GameEvent> events, string type) => events.Where(e => e.Type == type).ToList();

        private static int[] DamageOf(IEnumerable<GameEvent> events) => Types(events, "damage").Select(e => e.Get<int>("amount")).ToArray();

        private static void PlayAll(Combat c, params string[] ids)
        {
            foreach (var id in ids) Play(c, id);
        }

        private static ChampionDef RallyDef() => Lullbreakers.Engine.Cards.ChampionOf("rally");

        private static CardDef Def(string id) => Lullbreakers.Engine.Cards.ById[id];

        /// <summary>Un Flyer puis un Stage Dive : une personne se tient prête, puis tombe (foule 0, 1 à terre).</summary>
        private static void OneDown(Combat c) => PlayAll(c, "flyer", "stageDive");

        /// <summary>Fin de tour puis phase ennemie, sans commencer le tour suivant.</summary>
        private static List<GameEvent> EndAndAct(Combat c)
        {
            var events = new List<GameEvent>(c.EndTurn().Events);
            if (c.Result == null) events.AddRange(c.EnemyPhase().Events);
            return events;
        }

        // ---- définition ------------------------------------------------------

        [Test]
        public void DeckRewardPoolCardIdsAndValues()
        {
            var def = RallyDef();
            Assert.AreEqual("rally", def.Id);
            Assert.AreEqual("Rally", def.Name);
            Assert.AreEqual("she", def.Pronoun);
            int Count(string id) => def.StarterDeck.Count(x => x == id);
            Assert.AreEqual(
                new[] { 2, 1, 2, 2, 1, 1, 1 },
                new[] { "hit", "cover", "doorsAtSeven", "handUp", "gangVocals", "youOkay", "flyer" }.Select(Count).ToArray());
            Assert.AreEqual(10, def.StarterDeck.Count);
            Assert.AreEqual(RallyIds.Concat(new[] { "layDownArms" }).ToArray(), def.Cards.Select(d => d.Id).ToArray());
            Assert.AreEqual(22, def.RewardPool.Count);
            foreach (var id in new[] { "doorsAtSeven", "handUp" }) Assert.IsFalse(def.RewardPool.Contains(id));
            int Rarities(Rarity r) => def.RewardPool.Count(id => Def(id).Rarity == r);
            Assert.AreEqual(new[] { 10, 8, 4 }, new[] { Rarities(Rarity.Common), Rarities(Rarity.Uncommon), Rarities(Rarity.Rare) });
            Assert.AreEqual(10, Def("tamsin").AllyVoice);
            Assert.AreEqual("tamsin_zine_a", Def("tamsin").Image);
            Assert.AreEqual(18, Def("hollis").AllyVoice);
            Assert.AreEqual("hollis_zine_b", Def("hollis").Image);
            Assert.IsTrue(Def("hollis").Taunt);
            Assert.IsTrue(Def("joinUs").Dismissable);
            Assert.AreEqual(
                new[] { 1, 1, 1, 1, 2, 0, 1, 1, 0, 1, 1, 1, 1, 1, 1, 1, 1, 0, 2, 2, 3, 1, 1, 3 },
                RallyIds.Select(id => Def(id).Cost).ToArray());
        }

        [Test]
        public void TheSnapshotNamesRallyWithAnEmptyCrowd()
        {
            var view = View(Rally(new[] { "hit" }));
            Assert.AreEqual("rally", view["id"]);
            Assert.AreEqual(new[] { 0, 0, 0, 10 }, new[] { view["crowd"], view["fallen"], view["lifts"], view["max"] });
            Assert.AreEqual(false, view["singalong"]);
        }

        // ---- cartes ----------------------------------------------------------

        [Test]
        public void DoorsAtSevenGivesBraceAndOneCrowd()
        {
            var c = Rally(new[] { "doorsAtSeven" });
            Play(c, "doorsAtSeven");
            Assert.AreEqual(4, Brace(c));
            Assert.AreEqual(1, Crowd(c));
        }

        [Test]
        public void HandUpGivesBraceAndLiftsThePersonWhoFell()
        {
            var c = Rally(new[] { "flyer", "stageDive", "handUp" });
            OneDown(c);
            Assert.AreEqual(new[] { 0, 1 }, new[] { Crowd(c), Fallen(c) });
            Play(c, "handUp");
            Assert.AreEqual(5, Brace(c));
            Assert.AreEqual(new[] { 1, 0, 1 }, State(c));
        }

        [Test]
        public void GangVocalsAddsOneDamagePerCrowd()
        {
            var alone = Rally(new[] { "gangVocals" });
            Play(alone, "gangVocals");
            Assert.AreEqual(4, Dealt(alone));
            var crowd = Rally(new[] { "flyer", "flyer", "gangVocals" });
            PlayAll(crowd, "flyer", "flyer", "gangVocals");
            Assert.AreEqual(6, Dealt(crowd));
        }

        [Test]
        public void StageDiveDropsOnePersonButNobodyAtCrowdZero()
        {
            var c = Rally(new[] { "flyer", "stageDive" });
            Play(c, "flyer");
            var result = Play(c, "stageDive");
            Assert.AreEqual(9, Dealt(c));
            Assert.AreEqual(new[] { 0, 1 }, new[] { Crowd(c), Fallen(c) });
            Assert.AreEqual(1, Types(result.Events, "fall").Count);
            var empty = Rally(new[] { "stageDive" });
            var none = Play(empty, "stageDive");
            Assert.AreEqual(9, Dealt(empty));
            Assert.AreEqual(0, Fallen(empty));
            Assert.AreEqual(0, Types(none.Events, "fall").Count);
        }

        [Test]
        public void BarricadeCostsTwoBeatsAndGivesTwelveBrace()
        {
            var c = Rally(new[] { "barricade" });
            Play(c, "barricade");
            Assert.AreEqual(12, Brace(c));
            Assert.AreEqual(2, Beats(c));
        }

        [Test]
        public void FlyerIsFreeAndEmitsACrowdEvent()
        {
            var c = Rally(new[] { "flyer" });
            var result = Play(c, "flyer");
            Assert.AreEqual(4, Beats(c));
            Assert.AreEqual(1, Crowd(c));
            var e = Types(result.Events, "crowd").Single();
            Assert.AreEqual(new[] { 1, 1, 0 }, new[] { e.Get<int>("delta"), e.Get<int>("crowd"), e.Get<int>("fallen") });
        }

        [Test]
        public void CirclePitHitsEveryoneAndGainsOneCrowd()
        {
            var c = Rally(new[] { "circlePit" }, TwoHounds);
            Play(c, "circlePit");
            Assert.AreEqual(new[] { 5, 5 }, c.Snapshot().Enemies.Select(e => Big - e.Voice).ToArray());
            Assert.AreEqual(1, Crowd(c));
        }

        [Test]
        public void StrongTeaGivesBraceAndLiftsTwo()
        {
            var c = Rally(new[] { "flyer", "flyer", "stageDive", "stageDive", "strongTea" });
            PlayAll(c, "flyer", "flyer", "stageDive", "stageDive");
            Assert.AreEqual(2, Fallen(c));
            var result = Play(c, "strongTea");
            Assert.AreEqual(5, Brace(c));
            Assert.AreEqual(new[] { 2, 0, 2 }, State(c));
            var lift = Types(result.Events, "lift").Single();
            Assert.AreEqual(new[] { 2, 2 }, new[] { lift.Get<int>("amount"), lift.Get<int>("lifts") });
        }

        [Test]
        public void YouOkayIsFreeLiftsOneAndDraws()
        {
            var c = Rally(new[] { "flyer", "stageDive", "youOkay" });
            OneDown(c);
            int before = HandSize(c);
            int beats = Beats(c);
            Play(c, "youOkay");
            Assert.AreEqual(beats, Beats(c));
            Assert.AreEqual(before, HandSize(c));
            Assert.AreEqual(new[] { 1, 0, 1 }, State(c));
        }

        [Test]
        public void ShoulderPadsGiveThreeMoreFromFiveCrowd()
        {
            var four = Rally(new[] { "flyer", "flyer", "flyer", "flyer", "shoulderPads" });
            PlayAll(four, Copies("flyer", 4));
            Play(four, "shoulderPads");
            Assert.AreEqual(7, Brace(four));
            var five = Rally(Copies("flyer", 5).Append("shoulderPads").ToArray(), Inert);
            PlayAll(five, Copies("flyer", 5));
            Cycle(five);
            Play(five, "shoulderPads");
            Assert.AreEqual(10, Brace(five));
        }

        [Test]
        public void WhoDidThisDoublesOnceACrowdFell()
        {
            var plain = Rally(new[] { "whoDidThis" });
            Play(plain, "whoDidThis");
            Assert.AreEqual(6, Dealt(plain));
            var dived = Rally(new[] { "flyer", "stageDive", "whoDidThis" });
            OneDown(dived);
            Assert.AreEqual(new[] { 12 }, DamageOf(Play(dived, "whoDidThis").Events));
        }

        [Test]
        public void WhoDidThisReadsAFallOfTheEnemyPhaseThenForgetsItTwoTurnsLater()
        {
            var deck = new[] { "flyer", "flyer", "cover", "cover", "cover" }.Concat(Copies("cover", 5)).Append("whoDidThis").ToArray();
            var c = Rally(new[] { "flyer", "flyer", "cover", "cover", "cover", "whoDidThis" });
            PlayAll(c, "flyer", "flyer");
            Cycle(c);
            Assert.AreEqual(2, Fallen(c));
            Assert.AreEqual(new[] { 12 }, DamageOf(Play(c, "whoDidThis").Events));
            var later = Rally(deck);
            PlayAll(later, "flyer", "flyer");
            Cycle(later);
            Cycle(later);
            Assert.AreEqual(5, HandSize(later));
            Assert.AreEqual(new[] { 6 }, DamageOf(Play(later, "whoDidThis").Events));
        }

        [Test]
        public void MoshCallHitsAndGainsOneCrowd()
        {
            var c = Rally(new[] { "moshCall" });
            Play(c, "moshCall");
            Assert.AreEqual(7, Dealt(c));
            Assert.AreEqual(1, Crowd(c));
        }

        [Test]
        public void XMarksAddsTwoDamagePerLift()
        {
            var none = Rally(new[] { "xMarks" });
            Assert.AreEqual(new[] { 4 }, DamageOf(Play(none, "xMarks").Events));
            var c = Rally(new[] { "flyer", "stageDive", "handUp", "xMarks" });
            OneDown(c);
            Play(c, "handUp");
            Assert.AreEqual(new[] { 6 }, DamageOf(Play(c, "xMarks").Events));
        }

        [Test]
        public void KillTheWhistleHitsAndMutesTheTarget()
        {
            var c = Rally(new[] { "killTheWhistle" });
            Play(c, "killTheWhistle");
            Assert.AreEqual(8, Dealt(c));
            Assert.AreEqual(1, EnemyNamed(c, Hound).Mute);
        }

        [Test]
        public void WallOfBodiesGivesNothingAtCrowdZero()
        {
            var empty = Rally(new[] { "wallOfBodies" });
            Play(empty, "wallOfBodies");
            Assert.AreEqual(0, Brace(empty));
            var c = Rally(new[] { "flyer", "flyer", "flyer", "wallOfBodies" });
            PlayAll(c, "flyer", "flyer", "flyer", "wallOfBodies");
            Assert.AreEqual(6, Brace(c));
        }

        [Test]
        public void RollCallLiftsEveryoneWhoFellAndBurns()
        {
            var c = Rally(new[] { "flyer", "flyer", "stageDive", "stageDive", "rollCall" });
            PlayAll(c, "flyer", "flyer", "stageDive", "stageDive");
            Assert.AreEqual(2, Fallen(c));
            Play(c, "rollCall");
            Assert.AreEqual(new[] { 2, 0, 2 }, State(c));
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
            Assert.AreEqual(2, Beats(c));
        }

        [Test]
        public void PileOnHitsTwiceForTwoPerCrowd()
        {
            var c = Rally(new[] { "flyer", "flyer", "flyer", "pileOn" });
            PlayAll(c, "flyer", "flyer", "flyer");
            Assert.AreEqual(new[] { 6, 6 }, DamageOf(Play(c, "pileOn").Events));
            var empty = Rally(new[] { "pileOn" });
            Assert.AreEqual(0, DamageOf(Play(empty, "pileOn").Events).Length);
        }

        [Test]
        public void EveryNameHitsThreePerLiftAndBurns()
        {
            var c = Rally(new[] { "flyer", "flyer", "stageDive", "stageDive", "strongTea", "everyName" }, Inert);
            PlayAll(c, "flyer", "flyer", "stageDive", "stageDive", "strongTea");
            Cycle(c);
            Assert.AreEqual(2, Lifts(c));
            Assert.AreEqual(new[] { 6 }, DamageOf(Play(c, "everyName").Events));
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
        }

        [Test]
        public void BannedInTheCityBringsTwoCrowdAtTheStartOfEachTurn()
        {
            var c = Rally(new[] { "bannedInTheCity" }, Inert);
            Play(c, "bannedInTheCity");
            Assert.AreEqual(0, Crowd(c));
            Cycle(c);
            Assert.AreEqual(2, Crowd(c));
            Cycle(c);
            Assert.AreEqual(4, Crowd(c));
        }

        // ---- chute -----------------------------------------------------------

        [Test]
        public void HitsFullyAbsorbedByBraceDropNobody()
        {
            var c = Rally(new[] { "flyer", "flyer", "cover", "cover" });
            PlayAll(c, "flyer", "flyer", "cover", "cover");
            var events = EndAndAct(c);
            Assert.AreEqual(0, Types(events, "fall").Count);
            Assert.AreEqual(new[] { 2, 0 }, new[] { Crowd(c), Fallen(c) });
        }

        [Test]
        public void APartlyAbsorbedHitStillDropsOnePerson()
        {
            var c = Rally(new[] { "flyer", "flyer", "cover" });
            PlayAll(c, "flyer", "flyer", "cover");
            var events = EndAndAct(c);
            Assert.AreEqual(2, Types(events, "hit").Count);
            var fall = Types(events, "fall").Single();
            Assert.AreEqual(new[] { 1, 1 }, new[] { fall.Get<int>("crowd"), fall.Get<int>("fallen") });
            Assert.AreEqual(PlayerVoice - 3, c.Snapshot().Player.Voice);
        }

        [Test]
        public void EachHitOfAMultiHitAttackThatPassesDropsOnePerson()
        {
            var c = Rally(Copies("flyer", 3));
            PlayAll(c, Copies("flyer", 3));
            var events = EndAndAct(c);
            Assert.AreEqual(2, Types(events, "fall").Count);
            Assert.AreEqual(new[] { 1, 2 }, new[] { Crowd(c), Fallen(c) });
        }

        [Test]
        public void NobodyFallsAtCrowdZero()
        {
            var c = Rally(new[] { "cover" });
            var events = EndAndAct(c);
            Assert.AreEqual(2, Types(events, "hit").Count);
            Assert.AreEqual(0, Types(events, "fall").Count);
            Assert.AreEqual(new[] { 0, 0 }, new[] { Crowd(c), Fallen(c) });
        }

        [Test]
        public void AHitOnAnAllyDropsNobody()
        {
            var c = Rally(new[] { "flyer", "flyer", "hollis" });
            PlayAll(c, "flyer", "flyer", "hollis");
            var events = EndAndAct(c);
            Assert.IsTrue(Types(events, "hit").All(e => e.Get<bool>("ally")));
            Assert.AreEqual(0, Types(events, "fall").Count);
            Assert.AreEqual(new[] { 2, 0 }, new[] { Crowd(c), Fallen(c) });
            Assert.AreEqual(PlayerVoice, c.Snapshot().Player.Voice);
        }

        // ---- plafond et Lift -------------------------------------------------

        [Test]
        public void TheStandingCrowdStopsAtTen()
        {
            var c = Rally(Copies("flyer", 11).Append("cover").ToArray(), Inert);
            PlayAll(c, Copies("flyer", 5));
            Cycle(c);
            PlayAll(c, Copies("flyer", 5));
            Assert.AreEqual(10, Crowd(c));
            Cycle(c);
            var result = Play(c, "flyer");
            Assert.AreEqual(10, Crowd(c));
            Assert.AreEqual(0, Types(result.Events, "crowd").Count);
        }

        [Test]
        public void PeopleOnTheGroundTakeRoomFromTheCap()
        {
            var c = Rally(Copies("flyer", 10).Append("stageDive").Append("flyer").ToArray(), Inert);
            PlayAll(c, Copies("flyer", 5));
            Cycle(c);
            PlayAll(c, Copies("flyer", 5));
            Cycle(c);
            Play(c, "stageDive");
            Assert.AreEqual(new[] { 9, 1 }, new[] { Crowd(c), Fallen(c) });
            var result = Play(c, "flyer");
            Assert.AreEqual(new[] { 9, 1 }, new[] { Crowd(c), Fallen(c) });
            Assert.AreEqual(0, Types(result.Events, "crowd").Count);
        }

        [Test]
        public void LiftRaisesAtMostTheFallenAndOnlyRealLiftsCount()
        {
            var c = Rally(new[] { "flyer", "flyer", "flyer", "stageDive", "strongTea" });
            PlayAll(c, "flyer", "flyer", "flyer", "stageDive");
            var result = Play(c, "strongTea");
            Assert.AreEqual(new[] { 3, 0, 1 }, State(c));
            var lift = Types(result.Events, "lift").Single();
            Assert.AreEqual(new[] { 1, 1 }, new[] { lift.Get<int>("amount"), lift.Get<int>("lifts") });
            var none = Rally(new[] { "handUp" });
            var idle = Play(none, "handUp");
            Assert.AreEqual(0, Lifts(none));
            Assert.AreEqual(0, Types(idle.Events, "lift").Count);
        }

        // ---- chant -----------------------------------------------------------

        [Test]
        public void TheChantHitsOneRandomEnemyForTheCrowdBeforeTheEnemiesAct()
        {
            var c = Rally(Copies("flyer", 3), TwoHounds);
            PlayAll(c, Copies("flyer", 3));
            var events = c.EndTurn().Events;
            var chant = Types(events, "chant").Single();
            Assert.AreEqual(3, chant.Get<int>("amount"));
            Assert.AreEqual(1, chant.Get<List<string>>("targets").Count);
            Assert.AreEqual(0, Types(events, "enemyAct").Count);
            var taken = c.Snapshot().Enemies.Select(e => Big - e.Voice).OrderBy(n => n).ToArray();
            Assert.AreEqual(new[] { 0, 3 }, taken);
            Assert.AreEqual("bar", c.State);
        }

        [Test]
        public void SingalongHitsEveryEnemyAndExtraCopiesChangeNothing()
        {
            var c = Rally(new[] { "flyer", "flyer", "singalong", "singalong" }, TwoHounds);
            PlayAll(c, "flyer", "flyer", "singalong", "singalong");
            Assert.AreEqual(true, View(c)["singalong"]);
            var chant = Types(c.EndTurn().Events, "chant").Single();
            Assert.AreEqual(new[] { 2, 2 }, new[] { chant.Get<int>("amount"), chant.Get<List<string>>("targets").Count });
            Assert.AreEqual(new[] { 2, 2 }, c.Snapshot().Enemies.Select(e => Big - e.Voice).ToArray());
        }

        [Test]
        public void NoChantAtCrowdZero()
        {
            var c = Rally(new[] { "singalong" });
            Play(c, "singalong");
            var events = c.EndTurn().Events;
            Assert.AreEqual(0, Types(events, "chant").Count);
            Assert.AreEqual(0, Dealt(c));
        }

        [Test]
        public void MuteOnRallyDoesNotReduceTheChant()
        {
            var officers = new[] { Spec("smileOfficer"), Spec("smileOfficer") };
            var c = Rally(new[] { "flyer", "flyer", "flyer", "cover", "cover", "hit" }, officers);
            PlayAll(c, Copies("flyer", 3));
            Cycle(c);
            Assert.AreEqual(2, c.Snapshot().Player.Mute);
            Assert.AreEqual(4, DamageOf(Play(c, "hit", c.Snapshot().Enemies[0].Uid).Events)[0]);
            var events = c.EndTurn().Events;
            Assert.AreEqual(1, c.Snapshot().Player.Mute, "Mute is still on when the chant hits");
            Assert.AreEqual(new[] { 3 }, DamageOf(events));
        }

        [Test]
        public void EnemyBraceAbsorbsTheChant()
        {
            var c = Rally(Copies("flyer", 3), new[] { Spec("riotSquad") });
            PlayAll(c, Copies("flyer", 3));
            Cycle(c);
            Assert.AreEqual(8, EnemyNamed(c, "Riot Squad").Brace);
            var damage = Types(c.EndTurn().Events, "damage").Single();
            Assert.AreEqual(new[] { 3, 3 }, new[] { damage.Get<int>("amount"), damage.Get<int>("absorbed") });
            Assert.AreEqual(Big - 3, VoiceOf(c, "Riot Squad"));
        }

        [Test]
        public void TheChantThatEmptiesTheStageWinsTheFight()
        {
            var c = Rally(Copies("flyer", 3), new[] { Spec("leashedHound", 3) });
            PlayAll(c, Copies("flyer", 3));
            var result = c.EndTurn();
            Assert.IsTrue(result.Ok);
            Assert.AreEqual("won", c.Result);
            Assert.AreEqual(1, Types(result.Events, "victory").Count);
        }

        [Test]
        public void HoldTheLineGivesBracePerCrowdBeforeTheChant()
        {
            var c = Rally(new[] { "flyer", "flyer", "flyer", "holdTheLine" }, Inert);
            PlayAll(c, "flyer", "flyer", "flyer", "holdTheLine");
            Assert.AreEqual(0, Brace(c));
            var types = c.EndTurn().Events.Select(e => e.Type).ToList();
            Assert.AreEqual(3, Brace(c));
            Assert.Less(types.IndexOf("brace"), types.IndexOf("chant"));
        }

        [Test]
        public void HoldTheLineAddsItsBracePerCopy()
        {
            var c = Rally(new[] { "flyer", "flyer", "flyer", "holdTheLine", "holdTheLine" }, Inert);
            PlayAll(c, "flyer", "flyer", "flyer", "holdTheLine", "holdTheLine");
            c.EndTurn();
            Assert.AreEqual(6, Brace(c));
        }

        [Test]
        public void BannedInTheCityBringsTwoMoreCrowdPerCopy()
        {
            var c = Rally(new[] { "bannedInTheCity", "cover", "cover", "cover", "cover", "bannedInTheCity" }, Inert);
            Play(c, "bannedInTheCity");
            Cycle(c);
            Assert.AreEqual(2, Crowd(c));
            Play(c, "bannedInTheCity");
            Cycle(c);
            Assert.AreEqual(6, Crowd(c));
        }

        // ---- alliés ----------------------------------------------------------

        [Test]
        public void TamsinLiftsOnceWhenACrowdFalls()
        {
            var c = Rally(new[] { "flyer", "flyer", "tamsin", "stageDive", "stageDive" });
            PlayAll(c, "flyer", "flyer", "tamsin");
            var first = Play(c, "stageDive");
            Assert.AreEqual(new[] { 1 }, Types(first.Events, "lift").Select(e => e.Get<int>("amount")).ToArray());
            Assert.AreEqual(new[] { 2, 0, 1 }, State(c));
            var second = Play(c, "stageDive");
            Assert.AreEqual(0, Types(second.Events, "lift").Count);
            Assert.AreEqual(new[] { 1, 1, 1 }, State(c));
        }

        [Test]
        public void TamsinIsReadyNextTurnAndLiftsForAFallOfTheEnemyPhase()
        {
            var c = Rally(new[] { "flyer", "flyer", "tamsin", "cover" }, OneHound);
            PlayAll(c, "flyer", "flyer", "tamsin");
            Assert.IsNull(c.Snapshot().Enemies[0].Intent.Target);
            var events = EndAndAct(c);
            Assert.AreEqual(2, Types(events, "fall").Count);
            Assert.AreEqual(new[] { 1 }, Types(events, "lift").Select(e => e.Get<int>("amount")).ToArray());
            Assert.AreEqual(new[] { 1, 1, 1 }, State(c));
        }

        [Test]
        public void TamsinOncePerTurnComesBackOnTheNextTurn()
        {
            var c = Rally(new[] { "flyer", "flyer", "tamsin", "stageDive", "cover", "stageDive" }, Inert);
            PlayAll(c, "flyer", "flyer", "tamsin", "stageDive");
            Assert.AreEqual(new[] { 2, 0, 1 }, State(c));
            Cycle(c);
            var again = Play(c, "stageDive");
            Assert.AreEqual(new[] { 1 }, Types(again.Events, "lift").Select(e => e.Get<int>("amount")).ToArray());
            Assert.AreEqual(new[] { 2, 0, 2 }, State(c));
        }

        [Test]
        public void NobodyIsLiftedWithoutTamsinNorWithHollisOnStage()
        {
            var alone = Rally(new[] { "flyer", "flyer", "stageDive" }, Inert);
            PlayAll(alone, "flyer", "flyer", "stageDive");
            Assert.AreEqual(new[] { 1, 1, 0 }, State(alone));
            var hollis = Rally(new[] { "flyer", "flyer", "hollis", "stageDive" }, Inert);
            PlayAll(hollis, "flyer", "flyer", "hollis", "stageDive");
            Assert.AreEqual(0, Lifts(hollis));
        }

        [Test]
        public void HollisTakesEveryAttackAndTheAttackIsLostOnceSheFalls()
        {
            var c = Rally(new[] { "hollis" }, FourHounds);
            Play(c, "hollis");
            var targets = c.Snapshot().Enemies.Select(e => e.Intent.Target).ToArray();
            Assert.AreEqual(Copies(HollisName, 4), targets);
            var events = EndAndAct(c);
            Assert.IsNull(c.Snapshot().Ally);
            Assert.AreEqual(1, Types(events, "allyDown").Count);
            Assert.AreEqual(1, Types(events, "attackLost").Count);
            Assert.AreEqual(PlayerVoice, c.Snapshot().Player.Voice);
        }

        [Test]
        public void HollisBringsOneCrowdAtTheStartOfEachTurn()
        {
            var c = Rally(new[] { "hollis" }, Inert);
            Play(c, "hollis");
            Assert.AreEqual(0, Crowd(c));
            Cycle(c);
            Assert.AreEqual(1, Crowd(c));
            Cycle(c);
            Assert.AreEqual(2, Crowd(c));
        }

        [Test]
        public void HollisAnnouncesHerCrowdOnlyWhenThereIsRoomForIt()
        {
            var c = Rally(Copies("flyer", 5).Append("hollis").Concat(Copies("flyer", 4)).ToArray(), Inert);
            PlayAll(c, Copies("flyer", 5));
            Cycle(c);
            Play(c, "hollis");
            PlayAll(c, Copies("flyer", 4));
            Assert.AreEqual(9, Crowd(c));
            Assert.AreEqual(1, Types(Cycle(c), "allyAct").Count);
            Assert.AreEqual(10, Crowd(c));
            Assert.AreEqual(0, Types(Cycle(c), "allyAct").Count);
            Assert.AreEqual(10, Crowd(c));
        }

        [Test]
        public void TheSnapshotSaysHollisTakesTheHitsAndTamsinDoesNot()
        {
            var hollis = Rally(new[] { "hollis" });
            Play(hollis, "hollis");
            Assert.IsTrue(hollis.Snapshot().Ally.Taunt);
            var tamsin = Rally(new[] { "tamsin" });
            Play(tamsin, "tamsin");
            Assert.IsFalse(tamsin.Snapshot().Ally.Taunt);
        }

        // ---- Join Us ---------------------------------------------------------

        [Test]
        public void JoinUsOnlyTargetsAnEnemyAtFifteenVoiceOrLess()
        {
            var c = Rally(new[] { "joinUs" }, new[] { Spec("leashedHound", 16), Spec("patrolRecruit", 15) });
            var enemies = c.Snapshot().Enemies;
            Assert.AreEqual(new[] { false, true }, enemies.Select(e => e.Dismissable).ToArray());
            Assert.IsTrue(HandCard(c, "joinUs").Playable);
            var refused = c.PlayCard(HandCard(c, "joinUs").Uid, enemies[0].Uid);
            Assert.IsFalse(refused.Ok);
            Assert.AreEqual(2, c.Snapshot().Enemies.Count);
        }

        [Test]
        public void JoinUsLetsTheEnemyLeaveAliveGivesThreeCrowdAndBurns()
        {
            var c = Rally(new[] { "joinUs" }, new[] { Spec("leashedHound"), Spec("patrolRecruit", 15) });
            var recruit = EnemyNamed(c, "Patrol Recruit");
            var result = c.PlayCard(HandCard(c, "joinUs").Uid, recruit.Uid);
            Assert.IsTrue(result.Ok);
            Assert.AreEqual(new[] { recruit.Uid }, Types(result.Events, "dismiss").Select(e => e.Get<string>("enemy")).ToArray());
            Assert.AreEqual(0, Types(result.Events, "enemyDown").Count);
            Assert.AreEqual(new[] { Hound }, c.Snapshot().Enemies.Select(e => e.Name).ToArray());
            Assert.AreEqual(3, Crowd(c));
            Assert.AreEqual(1, c.Snapshot().Piles.Burn);
            Assert.IsNull(c.Result);
        }

        [Test]
        public void JoinUsIsNotPlayableWhenEveryEnemyIsTooStrong()
        {
            var c = Rally(new[] { "joinUs" }, OneHound);
            var card = HandCard(c, "joinUs");
            Assert.IsFalse(card.Playable);
            Assert.AreEqual("No enemy can leave: needs a non-boss with 15 Voice or less", card.Reason);
            Assert.IsFalse(c.CanPlay(card.Uid).Ok);
        }

        [Test]
        public void JoinUsRefusesABossWhateverItsVoice()
        {
            var c = Rally(new[] { "joinUs" }, new[] { Spec("bailiff", BailiffLow) });
            Assert.IsFalse(c.Snapshot().Enemies[0].Dismissable);
            Assert.IsFalse(HandCard(c, "joinUs").Playable);
            Assert.IsFalse(c.PlayCard(HandCard(c, "joinUs").Uid, null).Ok);
        }

        [Test]
        public void TheLastEnemyLeavingWinsTheFight()
        {
            var c = Rally(new[] { "hit", "joinUs", "cover", "cover", "cover" }, new[] { Spec("leashedHound", HoundVoice) });
            Play(c, "hit");
            Assert.AreEqual(10, VoiceOf(c, Hound));
            var result = Play(c, "joinUs");
            Assert.IsTrue(result.Ok);
            Assert.AreEqual("won", c.Result);
            Assert.AreEqual(1, Types(result.Events, "victory").Count);
        }
    }
}
