using System.Linq;
using NUnit.Framework;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Plan de la chanson de Mend (proto : test/songPlan.test.js).</summary>
    public class SongPlanTests
    {
        private static string[] Run(string[][] boundaries, SongPlan plan = null)
        {
            plan ??= new SongPlan();
            return boundaries.Select(cards =>
            {
                foreach (string id in cards) { if (id == "BIG") plan.BigBreakdown(); else plan.PlayCard(id); }
                return plan.Next();
            }).ToArray();
        }

        private static string[][] B(params string[][] x) => x;
        private static string[] C(params string[] x) => x;

        [Test]
        public void TheSectionsAreTheFifteenFilesOfTheTakeInOrder()
        {
            CollectionAssert.AreEqual(new[]
            {
                "riff_1", "riff_2", "riff_3", "verse_1", "chorus_1", "chorus_2", "verse_2", "verse_3", "chorus_3", "chorus_4",
                "breakdown_1", "breakdown_2", "final_1", "final_2", "outro",
            }, SongNames.Sections.ToArray());
            Assert.AreEqual(13, SongNames.Playable().Count());
        }

        [Test]
        public void WithoutACardTheRiffsFollowEachOtherAndStartOver() =>
            CollectionAssert.AreEqual(new[] { "riff_1", "riff_2", "riff_3", "riff_1", "riff_2" }, Run(B(C(), C(), C(), C(), C())));

        [Test]
        public void AScreamGivesTheNextVerseACleanVoiceTheNextChorus() =>
            CollectionAssert.AreEqual(new[] { "verse_1", "chorus_1", "verse_2", "chorus_2", "verse_3" },
                Run(B(C("warCry"), C("handshake"), C("fryScream"), C("harmony"), C("gutturals"))));

        [Test]
        public void VersesAndChorusesStartOverOnceTheListIsDone()
        {
            CollectionAssert.AreEqual(new[] { "verse_1", "verse_2", "verse_3", "verse_1" }, Run(B(C("warCry"), C("warCry"), C("warCry"), C("warCry"))));
            CollectionAssert.AreEqual(new[] { "chorus_1", "chorus_2", "chorus_3", "chorus_4", "chorus_1" },
                Run(B(C("harmony"), C("harmony"), C("harmony"), C("harmony"), C("harmony"))));
        }

        [Test]
        public void TheVoiceOfTheLastCardWithAVoiceDecides()
        {
            CollectionAssert.AreEqual(new[] { "chorus_1" }, Run(B(C("warCry", "handshake"))));
            CollectionAssert.AreEqual(new[] { "verse_1" }, Run(B(C("handshake", "warCry"))));
            CollectionAssert.AreEqual(new[] { "chorus_1" }, Run(B(C("handshake", "hit", "cover", "static"))), "une carte sans voix ne change rien");
        }

        [Test]
        public void ASungSectionIsNotPlayedAgainWithoutANewCard() =>
            CollectionAssert.AreEqual(new[] { "verse_1", "riff_1", "verse_2", "riff_2" }, Run(B(C("warCry"), C(), C("warCry"), C())));

        [Test]
        public void CardsWithoutAVoiceGiveTheRiff() =>
            CollectionAssert.AreEqual(new[] { "riff_1", "riff_2", "riff_3", "riff_1" }, Run(B(C("hit"), C("cover", "static"), C("unknownCard"), C("openCouncil"))));

        [Test]
        public void TheAnyVoiceContinuesTheFamilyInProgressOrGivesAChorus()
        {
            CollectionAssert.AreEqual(new[] { "chorus_1" }, Run(B(C("patois"))));
            CollectionAssert.AreEqual(new[] { "verse_1", "verse_2", "verse_3" }, Run(B(C("warCry"), C("patois"), C("bridge"))));
            CollectionAssert.AreEqual(new[] { "chorus_1", "chorus_2" }, Run(B(C("handshake"), C("patois"))));
            CollectionAssert.AreEqual(new[] { "riff_1", "chorus_1" }, Run(B(C(), C("patois"))));
            CollectionAssert.AreEqual(new[] { "verse_1", "riff_1", "chorus_1" }, Run(B(C("warCry"), C(), C("patois"))));
        }

        [Test]
        public void ABreakdownGivesBreakdown1AndABigOneTakesTheNextBoundaryToo()
        {
            CollectionAssert.AreEqual(new[] { "breakdown_1" }, Run(B(C("warCry", "drop"))));
            CollectionAssert.AreEqual(new[] { "breakdown_1" }, Run(B(C("drop", "warCry"))));
            CollectionAssert.AreEqual(new[] { "breakdown_1", "riff_1" }, Run(B(C("slam"), C())));
            CollectionAssert.AreEqual(new[] { "breakdown_1", "breakdown_2", "riff_1" }, Run(B(C("BIG", "unison"), C(), C())));
            CollectionAssert.AreEqual(new[] { "breakdown_1", "breakdown_2" }, Run(B(C("unison", "BIG"), C("warCry"))));
            CollectionAssert.AreEqual(new[] { "breakdown_1", "breakdown_2" }, Run(B(C("BIG"), C())));
        }

        [Test]
        public void TheBreakdownDoesNotMoveTheIndexesOfTheOtherFamilies() =>
            CollectionAssert.AreEqual(new[] { "verse_1", "breakdown_1", "verse_2" }, Run(B(C("warCry"), C("drop"), C("warCry"))));

        [Test]
        public void IsJoinedIsTrueOnlyForTheSectionThatFollowsInTheRecording()
        {
            var plan = new SongPlan();
            Assert.IsTrue(plan.IsJoined("riff_1", "riff_2"));
            Assert.IsTrue(plan.IsJoined("chorus_1", "chorus_2"));
            Assert.IsTrue(plan.IsJoined("chorus_3", "chorus_4"));
            Assert.IsFalse(plan.IsJoined("riff_2", "riff_3"));
            Assert.IsFalse(plan.IsJoined("breakdown_1", "breakdown_2"));
            Assert.IsFalse(plan.IsJoined("riff_1", "verse_1"));
            Assert.IsFalse(plan.IsJoined("riff_2", "riff_1"));
            Assert.IsFalse(plan.IsJoined("riff_1", "riff_1"));
            Assert.IsFalse(plan.IsJoined("chorus_4", "riff_1"));
            Assert.IsFalse(plan.IsJoined("nothing", "riff_1"));
        }

        [Test]
        public void ResetStartsTheSongOver()
        {
            var plan = new SongPlan();
            Run(B(C("warCry"), C("BIG"), C()), plan);
            plan.PlayCard("handshake");
            plan.Reset();
            CollectionAssert.AreEqual(new[] { "riff_1", "verse_1" }, Run(B(C(), C("warCry")), plan));
            Assert.AreEqual("riff_1", plan.CurrentRiff);
        }

        [Test]
        public void ThePlanReadsVoicesAndBreakdownsOnACardTableItIsGiven()
        {
            var table = new System.Collections.Generic.Dictionary<string, CardDef>
            {
                ["x"] = new CardDef { Voice = "clean" },
                ["y"] = new CardDef { Breakdown = true },
            };
            var plan = new SongPlan(id => table.TryGetValue(id, out var d) ? d : null);
            CollectionAssert.AreEqual(new[] { "chorus_1", "breakdown_1" }, Run(B(C("x"), C("y")), plan));
        }
    }
}
