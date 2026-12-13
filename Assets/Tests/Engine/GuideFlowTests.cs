using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Lullbreakers.Engine;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Les scripts du combat guidé : données des dix champions, avancement du fil, combat d'essai de la run.</summary>
    public class GuideFlowTests
    {
        private static readonly string[] Targets = { "beats", "intent", "endTurn", "meter" };
        /// <summary>Cartes créées en cours de combat : elles ne sont pas dans la pioche de départ.</summary>
        private static readonly string[] MadeInFight = { "scrap", "sampled" };

        private static GameEvent Event(string type, string card = null, string kind = null, int? chain = null)
        {
            var data = new Dictionary<string, object>();
            if (card != null) data["cardId"] = card;
            if (kind != null) data["kind"] = kind;
            if (chain != null) data["chain"] = chain.Value;
            return new GameEvent { Type = type, Data = data };
        }

        private static GuideStep NextStep(string text = "next", int turn = 1) => new GuideStep { Target = "beats", Text = text, Turn = turn };
        private static GuideStep PlayStep(string card, int turn = 1) => new GuideStep { Target = "card:" + card, UntilType = "play", UntilCard = card, Text = card, Turn = turn };

        [Test]
        public void EveryChampionHasAGuide()
        {
            foreach (string id in Cards.Champions.Keys)
            {
                var guide = Guides.Of(id);
                Assert.IsNotNull(guide, id);
                Assert.AreEqual(id, guide.Champion);
                Assert.Greater(guide.EnemyVoice, 0, id);
                Assert.AreEqual(10, guide.Deck.Length, id);
                foreach (string card in guide.Deck) Assert.IsTrue(Cards.ById.ContainsKey(card), id + " : " + card);
                Assert.GreaterOrEqual(guide.Steps.Length, 7, id);
            }
        }

        [Test]
        public void TheFourNewChampionsFollowTheirScripts()
        {
            foreach (string id in new[] { "fray", "tarry", "crank", "pager" })
            {
                Assert.IsTrue(Guides.Has(id), id);
                Assert.AreEqual(Guides.Of(id).Steps[0].Target, "beats");
                Assert.AreEqual(Guides.Of(id).Steps[1].Target, "intent");
            }
            Assert.AreEqual(40, Guides.Of("fray").EnemyVoice);
            Assert.AreEqual(34, Guides.Of("crank").EnemyVoice);
            var crank = Guides.Of("crank").Steps;
            Assert.AreEqual("meter", crank[4].Target, "l'étape 5 de Crank montre le panneau Sampled");
            Assert.IsTrue(crank[4].IsNext);
        }

        [Test]
        public void EveryStepNamesATargetAndSaysSomething()
        {
            foreach (string id in Guides.Champions)
                foreach (var step in Guides.Of(id).Steps)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(step.Text), id);
                    bool ok = Targets.Contains(step.Target) || (step.Target.StartsWith("card:") && (Cards.ById.ContainsKey(step.Target.Substring(5)) || MadeInFight.Contains(step.Target.Substring(5))));
                    Assert.IsTrue(ok, id + " : " + step.Target);
                    if (step.UntilCard != null) Assert.IsTrue(Cards.ById.ContainsKey(step.UntilCard), id + " : " + step.UntilCard);
                }
        }

        [Test]
        public void ANextStepWaitsForItsButton()
        {
            var flow = new GuideFlow(new[] { NextStep(), PlayStep("hit") });
            Assert.AreEqual(1, flow.Current(1).Value.Number);
            Assert.AreEqual(1, flow.Current(1).Value.Number, "rien ne l'avance");
            flow.Ack();
            Assert.AreEqual(2, flow.Current(1).Value.Number);
        }

        [Test]
        public void ANextStepEndsWhenTheFollowingStepAlreadyHappened()
        {
            var flow = new GuideFlow(new[] { NextStep(), PlayStep("hit") });
            flow.Feed(new[] { Event("play", "hit") }, 1);
            Assert.IsNull(flow.Current(1), "le joueur a pris de l'avance : les deux étapes sont faites");
        }

        [Test]
        public void AnEventStepWaitsForItsCard()
        {
            var flow = new GuideFlow(new[] { PlayStep("hit") });
            flow.Feed(new[] { Event("play", "cover") }, 1);
            Assert.AreEqual(1, flow.Current(1).Value.Number);
            flow.Feed(new[] { Event("play", "hit") }, 1);
            Assert.IsNull(flow.Current(1));
        }

        [Test]
        public void AStepOfALaterTurnWaitsAndIgnoresEarlierEvents()
        {
            var flow = new GuideFlow(new[] { PlayStep("hit", 2) });
            flow.Feed(new[] { Event("play", "hit") }, 1);
            var now = flow.Current(1).Value;
            Assert.IsTrue(now.Waiting);
            Assert.IsFalse(flow.Current(2).Value.Waiting);
            flow.Feed(new[] { Event("play", "hit") }, 2);
            Assert.IsNull(flow.Current(2));
        }

        [Test]
        public void ChainAndKindFieldsMustMatch()
        {
            var chain3 = new GuideStep { Target = "card:handshake", UntilType = "chain", UntilChain = 3, Text = "x" };
            var flow = new GuideFlow(new[] { chain3 });
            flow.Feed(new[] { Event("chain", chain: 2) }, 1);
            Assert.IsNotNull(flow.Current(1));
            flow.Feed(new[] { Event("chain", chain: 3) }, 1);
            Assert.IsNull(flow.Current(1));
            var broke = new GuideStep { Target = "card:warCry", UntilType = "chain", UntilKind = "break", Text = "x" };
            var second = new GuideFlow(new[] { broke });
            second.Feed(new[] { Event("chain", kind: "up", chain: 2) }, 1);
            Assert.IsNotNull(second.Current(1));
            second.Feed(new[] { Event("chain", kind: "break", chain: 1) }, 1);
            Assert.IsNull(second.Current(1));
        }

        [TestCase("rasp")]
        [TestCase("keena")]
        [TestCase("lathe")]
        [TestCase("bodge")]
        [TestCase("rally")]
        [TestCase("mend")]
        [TestCase("fray")]
        [TestCase("tarry")]
        [TestCase("crank")]
        [TestCase("pager")]
        public void TheGuidedFightDealsTheScriptedFirstHand(string id)
        {
            var guide = Guides.Of(id);
            var run = new MapRun(7, id, MapConfig.Playable());
            Assert.IsTrue(run.StartGuidedPractice(guide));
            Assert.AreEqual(MapStage.Combat, run.Stage);
            Assert.IsTrue(run.Practice);
            Assert.IsTrue(run.Guided);
            var snap = run.Combat.Snapshot();
            Assert.AreEqual(Guides.PracticeEnemy, snap.Enemies.Single().Id);
            Assert.AreEqual(guide.EnemyVoice, snap.Enemies.Single().Voice);
            foreach (var step in guide.Steps.Where(s => s.Turn == 1 && s.Target.StartsWith("card:")))
            {
                string card = step.Target.Substring(5);
                if (MadeInFight.Contains(card)) continue;
                Assert.IsTrue(snap.Hand.Any(c => c.Id == card), id + " : " + card + " absent de la main de départ");
            }
        }

        [Test]
        public void AGuidedFightCannotStartAfterTheRunMovedOn()
        {
            var run = new MapRun(7, "rasp", MapConfig.Playable());
            Assert.IsTrue(run.StartGuidedPractice(Guides.Of("rasp")));
            Assert.IsFalse(run.StartGuidedPractice(Guides.Of("rasp")), "déjà en combat");
            Assert.IsFalse(new MapRun(7, "rasp", MapConfig.Playable()).StartGuidedPractice(null));
        }
    }
}
