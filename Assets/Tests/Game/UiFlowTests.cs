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
        private string _lastHit;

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

        /// <summary>
        /// Simule le tap : prend le dernier graphique raycastable (ordre de dessin) dont le rectangle contient le centre
        /// de l'objet, remonte à son bouton et le presse. Un bouton dont le graphique n'est pas raycastable n'est pas atteint.
        /// </summary>
        private bool TapCenterOf(string name)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)_app.Content);
            var target = _app.Content.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(r => r.name == name);
            if (target == null) return false;
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector2 center = (corners[0] + corners[2]) * 0.5f;
            var hit = _app.Content.GetComponentsInChildren<Graphic>(false)
                .Where(g => g.raycastTarget && g.enabled)
                .LastOrDefault(g =>
                {
                    var c = new Vector3[4];
                    g.rectTransform.GetWorldCorners(c);
                    return center.x >= c[0].x && center.x <= c[2].x && center.y >= c[0].y && center.y <= c[2].y;
                });
            var button = hit == null ? null : hit.GetComponentInParent<Button>();
            _lastHit = hit == null ? "aucun graphique" : hit.name + " (bouton " + (button == null ? "aucun" : button.name) + ")";
            if (button == null || button.name != name) return false;
            button.onClick.Invoke();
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
                    Assert.IsTrue(TapCenterOf("enemy:" + snap.Enemies[0].Uid), champion + " : le tap au centre de l'affiche n'atteint pas son bouton");
                    Assert.IsFalse(_app.Session.Run.Combat.Snapshot().Hand.Any(c => c.Uid == attack.Uid), champion + " : la carte n'a pas été jouée");
                    Assert.IsNull(_app.LiftedUid);
                }
                Object.DestroyImmediate(_app.gameObject);
                _app = null;
            }
        }

        [Test]
        public void DroppingACardOnTheSecondPosterHitsTheSecondEnemy()
        {
            _app = GameApp.Create(new MemoryStore(), false);
            _app.StartForTest(ChampionIds().First(), SafeVoice);
            int fence = 0;
            for (int i = 0; i < MaxClicks; i++)
            {
                if (_app.ScreenName == "combat")
                {
                    var snap = _app.Session.Run.Combat.Snapshot();
                    var attack = snap.State == "player" && snap.Enemies.Count > 1 ? snap.Hand.FirstOrDefault(c => c.Playable && c.NeedsTarget) : null;
                    if (attack != null)
                    {
                        var second = snap.Enemies[1];
                        var poster = _app.Content.GetComponentsInChildren<RectTransform>(false).First(r => r.name == "enemy:" + second.Uid);
                        var corners = new Vector3[4];
                        poster.GetWorldCorners(corners);
                        Vector2 center = (corners[0] + corners[2]) * 0.5f;
                        var drag = _app.Content.GetComponentsInChildren<CardDrag>(false).First(d => d.name == "card:" + attack.Uid);
                        Assert.AreEqual(second.Uid, CardDrag.EnemyAt(drag.EnemiesLayer, center, null), "l'affiche survolée n'est pas trouvée");
                        int before = second.Voice;
                        drag.Released(true, CardDrag.EnemyAt(drag.EnemiesLayer, center, null));
                        var after = _app.Session.Run.Combat.Snapshot();
                        Assert.IsFalse(after.Hand.Any(c => c.Uid == attack.Uid), "la carte n'a pas été jouée");
                        Assert.Less(after.Enemies.First(en => en.Uid == second.Uid).Voice, before, "le second ennemi n'a pas été touché");
                        return;
                    }
                }
                Step(ref fence);
            }
            Assert.Fail("aucun combat à plusieurs ennemis atteint");
        }

        [Test]
        public void RestAtTheCampfireRespondsToATapWithoutGold()
        {
            _app = GameApp.Create(new MemoryStore(), false);
            _app.StartForTest(ChampionIds().First(), SafeVoice);
            int fence = 0;
            for (int i = 0; i < MaxClicks && _app.ScreenName != "campfire"; i++) Step(ref fence);
            Assert.AreEqual("campfire", _app.ScreenName);
            Assert.IsTrue(TapCenterOf("rest"), "le tap au centre de Rest n'atteint pas son bouton : " + _lastHit);
            Assert.IsTrue(_app.Session.Run.CampfireDone, "Rest n'a pas été pris");
        }

        [Test]
        public void RallyCrowdIsTenPaperFiguresStandingDownOrFree()
        {
            _app = GameApp.Create(new MemoryStore(), false);
            _app.StartForTest("rally", SafeVoice);
            Assert.IsTrue(Click("door:"));
            _app.PreviewChampion(new Dictionary<string, object> { ["id"] = "rally", ["crowd"] = 6, ["fallen"] = 2, ["lifts"] = 1, ["max"] = 10, ["singalong"] = false });
            var strip = _app.Content.GetComponentsInChildren<RectTransform>(false).First(r => r.name == "Crowd");
            var kids = strip.Cast<Transform>().Select(t => t.name).ToList();
            Assert.AreEqual(6, kids.Count(n => n == "stand"));
            Assert.AreEqual(2, kids.Count(n => n == "down"));
            Assert.AreEqual(2, kids.Count(n => n == "free"));
            Assert.AreEqual(1, strip.GetComponentsInChildren<Text>().Count(t => t.text == "X"), "un X par relevé");
            Assert.IsTrue(_app.Content.GetComponentsInChildren<Text>().Any(t => t.text == "Crowd 6 · down 2 · lifted 1"));
            Assert.IsTrue(_app.Content.GetComponentsInChildren<Text>().Where(t => System.Text.RegularExpressions.Regex.IsMatch(t.text, @"^\d+/\d+$")).All(t => t.resizeTextForBestFit), "les valeurs Voice se réduisent pour tenir à trois chiffres");
        }

        [Test]
        public void ASpokenLineShowsATapeBubbleNamingTheSpeaker()
        {
            _app = GameApp.Create(new MemoryStore(), false);
            _app.StartForTest("rasp", SafeVoice);
            Assert.IsTrue(Click("door:"));
            Assert.IsTrue(_app.SayForTest("rasp_start"));
            Assert.AreEqual("rasp", _app.Spoken.Speaker);
            var bubble = _app.Content.GetComponentsInChildren<RectTransform>(false).First(r => r.name == "Bubble");
            StringAssert.StartsWith("<b>RASP:</b> ", bubble.GetComponentInChildren<Text>().text);
            var enemy = _app.Session.Run.Combat.Snapshot().Enemies[0];
            Assert.IsTrue(_app.SayForTest("recruit_attack", enemy.Uid));
            Assert.AreEqual("recruit", _app.Spoken.Speaker);
            Assert.AreEqual(1, _app.Content.GetComponentsInChildren<RectTransform>(false).Count(r => r.name == "Bubble"), "une seule bulle à la fois");
        }

        [Test]
        public void VoiceLinesFollowTheEventAndNeverLetAChampionSpeakForAnother()
        {
            var ctx = new SpeechContext { Champion = "rasp" };
            Assert.AreEqual("rasp_win", VoiceLines.GroupFor(new GameEvent { Type = "victory" }, ctx));
            Assert.IsNull(VoiceLines.GroupFor(new GameEvent { Type = "requiem" }, ctx), "le Requiem est celui de Keena");
            ctx.Champion = "keena";
            Assert.AreEqual("keena_requiem", VoiceLines.GroupFor(new GameEvent { Type = "requiem" }, ctx));
            ctx.Enemies["e1"] = "bailiff";
            Assert.AreEqual("keena_vs_bailiff", VoiceLines.GroupFor(new GameEvent { Type = "combatStart" }, ctx));
            Assert.AreEqual("bailiff_start_keena", VoiceLines.FollowUp("keena_vs_bailiff", ctx));
            Assert.IsTrue(VoiceLines.Variants("rasp_start", "rasp").Count >= 3);
            Assert.IsTrue(VoiceLines.Rules.Keys.All(g => VoiceLines.Variants(g, "rasp").Count > 0 || g.StartsWith("rasp_") == false), "chaque groupe a des répliques");
        }

        [Test]
        public void TheHerePointNeverCoversTheDoorsWhateverTheCrossroad()
        {
            foreach (int crossroads in new[] { 5, 8, 10 }) Assert.IsTrue(GameApp.RouteClearsDoors(crossroads), $"{crossroads} carrefours");
        }

        [Test]
        public void TheDeckIsAGridOfRealCardsWithDuplicatesCounted()
        {
            _app = GameApp.Create(new MemoryStore(), false);
            _app.StartForTest("rasp", SafeVoice);
            _app.OpenDeckForTest();
            var cells = _app.Content.GetComponentsInChildren<RectTransform>(true).Concat(_app.Overlay.GetComponentsInChildren<RectTransform>(true)).Where(r => r.name.StartsWith("deck:")).ToList();
            int distinct = _app.Session.Run.Deck.Select(c => c.Id).Distinct().Count();
            Assert.AreEqual(distinct, cells.Count, "une carte par carte différente");
            Assert.IsTrue(cells.All(c => c.GetComponentsInChildren<Image>(true).Count(i => i.name == "Photo") == 1), "chaque carte porte son image");
            Assert.IsTrue(cells.Select(c => c.GetComponentsInChildren<Text>(true).Count(t => System.Text.RegularExpressions.Regex.IsMatch(t.text, @"^x\d+$"))).Sum() >= 1, "les doublons se lisent xN");
        }

        [Test]
        public void ACardLeavingTheMachineStaysAsAGhostInItsSlot()
        {
            Motion.ForceReduced(false);
            _app = GameApp.Create(new MemoryStore(), false);
            _app.StartForTest("lathe", SafeVoice);
            Assert.IsTrue(Click("door:"));
            Dictionary<string, object> Entry(string uid, string id, int loops) => new Dictionary<string, object> { ["uid"] = uid, ["cardId"] = id, ["loops"] = loops, ["target"] = null };
            IReadOnlyDictionary<string, object> Machine(params Dictionary<string, object>[] e) => new Dictionary<string, object> { ["id"] = "lathe", ["slots"] = 4, ["machine"] = e.ToList() };
            _app.PreviewChampion(Machine(Entry("a", "hit", 8), Entry("b", "cover", 1)));
            var notches = _app.Content.GetComponentsInChildren<RectTransform>(false).Count(r => r.name == "Notch");
            Assert.AreEqual(7, notches, "6 crans au plus pour 8 boucles, 1 pour l'autre");
            Assert.IsTrue(_app.Content.GetComponentsInChildren<Text>().Any(t => t.text == "x8"), "le nombre exact de boucles reste écrit");
            Assert.AreEqual(0, _app.Content.GetComponentsInChildren<RectTransform>(false).Count(r => r.name == "Ghost"));
            _app.PreviewChampion(Machine(Entry("b", "cover", 1)));
            var ghost = _app.Content.GetComponentsInChildren<RectTransform>(false).Single(r => r.name == "Ghost");
            Assert.Less(ghost.GetComponent<CanvasGroup>().alpha, 1f);
            Assert.AreEqual(4, _app.Content.GetComponentsInChildren<RectTransform>(false).Count(r => r.name == "Slot" || r.name == "Ghost"), "le fantôme tient la place d'une case vide : la rangée garde ses 4 cases");
        }

        [Test]
        public void KeenaChoirIsNotesOnAStaffWithBurnedOnesStruckThrough()
        {
            _app = GameApp.Create(new MemoryStore(), false);
            _app.StartForTest("keena", SafeVoice);
            Assert.IsTrue(Click("door:"));
            _app.PreviewChampion(new Dictionary<string, object> { ["id"] = "keena", ["choir"] = 11, ["burnedCount"] = 2 });
            var all = _app.Content.GetComponentsInChildren<RectTransform>(false);
            Assert.AreEqual(5, all.Count(r => r.name == "Line"), "une portée de cinq lignes");
            Assert.AreEqual(8, all.Count(r => r.name == "Voice"), "huit notes dessinées au plus");
            Assert.AreEqual(2, all.Count(r => r.name == "Burnt"));
            Assert.AreEqual(2, all.Count(r => r.name == "Strike"), "chaque voix brûlée est barrée");
            var texts = _app.Content.GetComponentsInChildren<Text>().Select(t => t.text).ToList();
            Assert.Contains("Choir 11", texts);
            Assert.Contains("Burned 2", texts);
        }

        [Test]
        public void KeenaActiveNoteHeadsNeverOverlap()
        {
            _app = GameApp.Create(new MemoryStore(), false);
            _app.StartForTest("keena", SafeVoice);
            Assert.IsTrue(Click("door:"));
            for (int voices = 1; voices <= 8; voices++)
            {
                _app.PreviewChampion(new Dictionary<string, object> { ["id"] = "keena", ["choir"] = voices, ["burnedCount"] = 0 });
                var heads = _app.Content.GetComponentsInChildren<RectTransform>(false).Where(r => r.name == "Voice").ToList();
                Assert.AreEqual(voices, heads.Count);
                var rects = heads.Select(r => new Rect(r.anchoredPosition - r.sizeDelta / 2f, r.sizeDelta)).ToList();
                for (int i = 0; i < rects.Count; i++)
                    for (int j = i + 1; j < rects.Count; j++)
                        Assert.IsFalse(rects[i].Overlaps(rects[j]), $"{voices} voix : les têtes {i} et {j} se recouvrent");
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
