using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game.Tests
{
    /// <summary>Joue la partie en cliquant les boutons de l'interface, comme le ferait un joueur.</summary>
    public class UiFlowTests
    {
        private const int SafeVoice = 400;
        private const int MaxClicks = 6000;
        /// <summary>Plafond de cartes jouées par tour : une carte à coût nul qui se repioche tournerait sans fin.</summary>
        private const int MaxPlaysPerTurn = 12;
        private GameApp _app;
        private int _plays;

        [TearDown]
        public void TearDown()
        {
            if (_app != null) Object.DestroyImmediate(_app.gameObject);
        }

        private List<Button> Buttons(string prefix) =>
            _app.Content.GetComponentsInChildren<Button>(false).Concat(_app.Overlay.GetComponentsInChildren<Button>(false))
                .Where(b => b.name.StartsWith(prefix) && b.interactable).ToList();

        private bool Click(string prefix)
        {
            var b = Buttons(prefix).FirstOrDefault();
            if (b == null) return false;
            b.onClick.Invoke();
            return true;
        }

        /// <summary>Appuie sur le bouton de ce nom exact (« card:k1 » ne doit pas prendre « card:k10 »).</summary>
        private bool ClickExact(string name)
        {
            var b = Buttons(name).FirstOrDefault(x => x.name == name);
            if (b == null) return false;
            b.onClick.Invoke();
            return true;
        }

        private void PlayCombatStep()
        {
            if (Click("choice:")) return;
            var snap = _app.Session.Run.Combat.Snapshot();
            var card = _plays >= MaxPlaysPerTurn ? null : snap.Hand.FirstOrDefault(c => c.Playable);
            if (card == null)
            {
                _plays = 0;
                Assert.IsTrue(Click("end"), "ni carte jouable ni bouton de fin de tour");
                return;
            }
            _plays++;
            Assert.IsTrue(Click("card:" + card.Uid), "carte jouable sans bouton");
            Assert.IsTrue(Click("card:" + card.Uid), "second appui sans bouton");
            if (card.NeedsTarget && snap.Enemies.Count > 1) Assert.IsTrue(Click("enemy:" + snap.Enemies[0].Uid), "cible sans bouton");
        }

        private void PlayFence(ref int visits)
        {
            if (Click("pick:")) return;
            if (visits == 0 && Click("rehearse")) { visits++; return; }
            if (visits <= 1 && Click("buy:")) { visits = 2; return; }
            Assert.IsTrue(Click("leave"));
            visits = 0;
        }

        private void Step(ref int fence)
        {
            switch (_app.ScreenName)
            {
                case "menu": Assert.IsTrue(Click("start")); break;
                case "map": Assert.IsTrue(Click("door:")); break;
                case "combat": PlayCombatStep(); break;
                case "reward": Assert.IsTrue(Click("claim:") || Click("take") || Click("skip")); break;
                case "campfire": Assert.IsTrue(Click("continue") || Click("rest")); break;
                case "fence": PlayFence(ref fence); break;
                case "event": Assert.IsTrue(Click("pick:") || Click("remove:") || Click("event:") || Click("skip")); break;
                default: Assert.Fail("écran inattendu " + _app.ScreenName); break;
            }
        }

        private HashSet<string> PlayToEnd(string champion)
        {
            _app = GameApp.Create(new MemoryStore(), false);
            _app.StartForTest(champion, SafeVoice);
            var seen = new HashSet<string>();
            int fence = 0;
            for (int i = 0; i < MaxClicks && _app.ScreenName != "end"; i++)
            {
                seen.Add(_app.ScreenName);
                Step(ref fence);
            }
            Assert.AreEqual("end", _app.ScreenName, "la partie ne finit pas : " + champion);
            return seen;
        }

        [Test]
        public void EveryChampionReachesTheEndScreen([ValueSource(nameof(ChampionIds))] string champion)
        {
            var seen = PlayToEnd(champion);
            foreach (var screen in new[] { "map", "combat", "reward" }) Assert.Contains(screen, seen.ToList());
            Assert.IsNotNull(_app.Content.Find("End/Stats") ?? _app.Content.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "Stats"));
            Assert.IsTrue(Buttons("again").Count == 1 && Buttons("menu").Count == 1);
        }

        public static IEnumerable<string> ChampionIds() => Cards.Champions.Keys;

        [Test]
        public void RunSurvivesLeavingToTheMenuAndContinuing()
        {
            var store = new MemoryStore();
            _app = GameApp.Create(store, false);
            _app.StartForTest(ChampionIds().First(), SafeVoice);
            Assert.IsTrue(Click("door:"));
            Assert.IsTrue(Click("menu"));
            Assert.IsTrue(Click("to-menu"));
            Assert.AreEqual("menu", _app.ScreenName);
            Assert.IsTrue(Click("continue"));
            Assert.AreNotEqual("menu", _app.ScreenName);
        }

        [Test]
        public void TapOutsideLowersTheLiftedCardAndAnotherCardReplacesIt()
        {
            _app = GameApp.Create(new MemoryStore(), false);
            _app.StartForTest(ChampionIds().First(), SafeVoice);
            Assert.IsTrue(Click("door:"));
            Assert.AreEqual("combat", _app.ScreenName);
            var playable = _app.Session.Run.Combat.Snapshot().Hand.Where(c => c.Playable).Take(2).ToList();
            Assert.GreaterOrEqual(playable.Count, 2, "main de départ sans deux cartes jouables");
            Assert.IsNull(_app.LiftedUid);
            Assert.IsTrue(ClickExact("card:" + playable[0].Uid));
            Assert.AreEqual(playable[0].Uid, _app.LiftedUid);
            Assert.IsTrue(Click("dismiss"));
            Assert.IsNull(_app.LiftedUid);
            Assert.IsTrue(ClickExact("card:" + playable[0].Uid));
            Assert.IsTrue(ClickExact("card:" + playable[1].Uid));
            Assert.AreEqual(playable[1].Uid, _app.LiftedUid);
        }

        [Test]
        public void TapOnEnemyPlaysTheLiftedAttack()
        {
            foreach (string champion in ChampionIds())
            {
                _app = GameApp.Create(new MemoryStore(), false);
                _app.StartForTest(champion, SafeVoice);
                Assert.IsTrue(Click("door:"));
                var snap = _app.Session.Run.Combat.Snapshot();
                var attack = snap.Hand.FirstOrDefault(c => c.Playable && c.NeedsTarget);
                if (attack != null)
                {
                    Assert.IsTrue(ClickExact("card:" + attack.Uid));
                    Assert.AreEqual(attack.Uid, _app.LiftedUid, champion);
                    Assert.IsTrue(ClickExact("enemy:" + snap.Enemies[0].Uid), champion + " : pas de bouton ennemi");
                    Assert.IsFalse(_app.Session.Run.Combat.Snapshot().Hand.Any(c => c.Uid == attack.Uid), champion + " : la carte n'a pas été jouée");
                    Assert.IsNull(_app.LiftedUid);
                }
                Object.DestroyImmediate(_app.gameObject);
                _app = null;
            }
        }

        [Test]
        public void EachChampionShowsItsOwnMechanic()
        {
            var expected = new Dictionary<string, string>
            {
                ["rasp"] = "FeedbackLabel", ["bodge"] = "Cards this turn", ["keena"] = "Choir", ["lathe"] = "Machine", ["rally"] = "Crowd", ["mend"] = "Chain",
            };
            foreach (string champion in ChampionIds())
            {
                _app = GameApp.Create(new MemoryStore(), false);
                _app.StartForTest(champion, SafeVoice);
                Assert.IsTrue(Click("door:"));
                bool feedback = _app.Content.GetComponentsInChildren<Transform>().Any(t => t.name == "FeedbackLabel");
                var texts = _app.Content.GetComponentsInChildren<Text>().Select(t => t.text).ToList();
                if (champion == "rasp") Assert.IsTrue(feedback, "Rasp sans jauge Feedback");
                else
                {
                    Assert.IsFalse(feedback, champion + " affiche la jauge de Rasp");
                    Assert.IsTrue(texts.Any(t => t.Contains(expected[champion])), champion + " sans son panneau (" + expected[champion] + ")");
                }
                Object.DestroyImmediate(_app.gameObject);
                _app = null;
            }
        }

        [Test]
        public void IntroAdvancesByTapAndLeavesToTheMenu()
        {
            var store = new MemoryStore();
            _app = GameApp.Create(store, false);
            Assert.IsTrue(Click("help"));
            Assert.IsTrue(Click("replay-intro"));
            Assert.AreEqual("intro", _app.ScreenName);
            _app.ShowIntroPanel(0);
            for (int i = 0; i < Art.IntroPanels; i++)
            {
                Assert.AreEqual("intro", _app.ScreenName, "case " + (i + 1));
                Assert.IsTrue(Click("intro-next"));
            }
            Assert.AreEqual("menu", _app.ScreenName);
            Assert.IsTrue(store.IntroSeen);
        }

        [Test]
        public void IntroCanBeSkippedFromTheFirstPanel()
        {
            var store = new MemoryStore();
            _app = GameApp.Create(store, false);
            _app.ShowIntroPanel(0);
            Assert.IsTrue(Click("skip"));
            Assert.AreEqual("menu", _app.ScreenName);
            Assert.IsTrue(store.IntroSeen);
        }

        [Test]
        public void HelpScreenOpensAndCloses()
        {
            _app = GameApp.Create(new MemoryStore(), false);
            Assert.IsTrue(Click("help"));
            Assert.AreEqual("help", _app.ScreenName);
            Assert.IsTrue(Click("back"));
            Assert.AreEqual("menu", _app.ScreenName);
        }

        [Test]
        public void MenuCyclesThroughEveryChampion()
        {
            _app = GameApp.Create(new MemoryStore(), false);
            Assert.AreEqual(1, Buttons("start").Count);
            for (int i = 0; i < Cards.Champions.Count; i++) Assert.IsTrue(Click("next"));
            Assert.AreEqual(1, Buttons("start").Count);
            Assert.AreEqual("menu", _app.ScreenName);
        }

        [Test]
        public void PracticeFightFromHelpDoesNotCountAsARun()
        {
            var store = new MemoryStore();
            _app = GameApp.Create(store, false);
            Assert.IsTrue(Click("help"));
            Assert.IsTrue(Click("practice"));
            Assert.AreEqual("combat", _app.ScreenName);
            Assert.IsTrue(_app.Session.Run.Practice);
            for (int guard = 0; guard < 400 && _app.ScreenName != "end"; guard++)
            {
                var cards = Buttons("card:");
                if (cards.Count > 0) { string card = cards[0].name; Click(card); Click(card); }
                if (_app.ScreenName == "combat") Click("end");
            }
            Assert.AreEqual("end", _app.ScreenName);
            Assert.AreEqual(0, store.Runs);
        }
    }
}
