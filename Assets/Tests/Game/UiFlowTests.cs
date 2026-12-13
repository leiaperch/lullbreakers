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
            Motion.ForceReduced(false);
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
            if (Click("pick:") || Click("skip-intro")) return;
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
                case "halt": Assert.IsTrue(Click("pick:") || Click("remove:") || Click("gift:")); break;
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

        private void ReachFence(bool reduced)
        {
            Motion.ForceReduced(reduced);
            _app = GameApp.Create(new MemoryStore(), false);
            _app.StartForTest("rasp", SafeVoice);
            int fence = 0;
            for (int i = 0; i < MaxClicks && _app.ScreenName != "fence" && _app.ScreenName != "end"; i++)
            {
                if (_app.ScreenName == "map")
                {
                    var doors = _app.Session.Run.Doors;
                    int pick = 0;
                    for (int d = 0; d < doors.Count; d++) if (doors[d].Type == StepType.Fence) { pick = d; break; }
                    Assert.IsTrue(ClickExact("door:" + pick));
                }
                else Step(ref fence);
            }
            Assert.AreEqual("fence", _app.ScreenName);
        }

        [Test]
        public void HockOpensHisCoatBeforeTheStockAndSkipGoesStraightToIt()
        {
            ReachFence(false);
            Assert.IsNotNull(Buttons("skip-intro").FirstOrDefault(), "le manteau d'abord");
            Assert.IsNull(Buttons("leave").FirstOrDefault(), "pas d'étal pendant le manteau");
            Assert.IsTrue(Click("skip-intro"));
            Assert.IsNull(Buttons("skip-intro").FirstOrDefault());
            Assert.IsNotNull(Buttons("leave").FirstOrDefault(), "l'étal après Skip");
            Motion.ForceReduced(false);
        }

        [Test]
        public void HockShowsTheStockAtOnceInReducedMotion()
        {
            ReachFence(true);
            Assert.IsNull(Buttons("skip-intro").FirstOrDefault(), "pas d'animation en mouvement réduit");
            Assert.IsNotNull(Buttons("leave").FirstOrDefault());
            Motion.ForceReduced(false);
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
            Assert.AreEqual("hub", _app.ScreenName);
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
        public void MendCardsInHandShowTheirVoiceAndWhatTheyDoToTheChain()
        {
            _app = GameApp.Create(new MemoryStore(), false);
            _app.StartForTest("mend", SafeVoice);
            Assert.IsTrue(Click("door:"));
            var tags = _app.Content.GetComponentsInChildren<RectTransform>(true).Where(r => r.name == "voice" || r.name == "chain-effect").ToList();
            Assert.IsTrue(tags.Any(t => t.name == "voice"), "une carte porte sa voix");
            Assert.IsTrue(tags.Any(t => t.name == "chain-effect"), "une carte annonce son effet sur la Chain");
            Assert.IsTrue(tags.All(t => t.GetComponentInChildren<Text>(true).text.Length > 0));
        }

        private Button Named(string name) => _app.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);

        private Slider SliderNamed(string name) => _app.GetComponentsInChildren<Slider>(true).First(s => s.name == name);

        [Test]
        public void SettingsOpenFromTheTitleAndAreAppliedAndSavedAtOnce()
        {
            var store = new MemoryStore();
            _app = GameApp.Create(store, false);
            Assert.IsNotNull(Named("settings"), "le bouton Settings est dans le bandeau");
            Named("settings").onClick.Invoke();
            SliderNamed("music").value = 0.3f;
            SliderNamed("effects").value = 0.6f;
            SliderNamed("voice").value = 0.45f;
            Assert.AreEqual(0.45f, store.VoiceVolume, 0.001f);
            Assert.AreEqual(0.45f, Levels.Voice, 0.001f);
            Assert.AreEqual(0.3f, store.MusicVolume, 0.001f);
            Assert.AreEqual(0.6f, store.EffectsVolume, 0.001f);
            Assert.AreEqual(0.3f, Levels.Music, 0.001f);
            Assert.AreEqual(0.6f, Levels.Effects, 0.001f);
            Named("vibration").onClick.Invoke();
            Assert.IsFalse(store.Vibration);
            int pulses = Haptics.Pulses;
            Haptics.Pulse();
            Assert.AreEqual(pulses, Haptics.Pulses, "vibration coupée");
            Named("reduce-motion").onClick.Invoke();
            Assert.IsTrue(store.ReduceMotion);
            Assert.IsTrue(Motion.Reduced, "Motion suit le réglage");
            var restored = new MemoryStore { MusicVolume = 0.25f, ReduceMotion = true };
            _app = GameApp.Create(restored, false);
            Assert.AreEqual(0.25f, Levels.Music, 0.001f, "réglages relus au lancement");
            Named("settings").onClick.Invoke();
            Named("reduce-motion").onClick.Invoke();
            Assert.IsFalse(Motion.Reduced);
        }

        [Test]
        public void ErasingProgressNeedsTwoTapsAndKeepsTheSettings()
        {
            var store = new MemoryStore { Runs = 4, Wins = 2, LastChampion = "keena", MusicVolume = 0.4f };
            store.Save("{\"run\":1}");
            _app = GameApp.Create(store, false);
            _app.OpenSettings();
            Named("erase").onClick.Invoke();
            Assert.AreEqual("{\"run\":1}", store.Load(), "un seul appui n'efface rien");
            Assert.IsNull(Named("erase"));
            Named("erase-cancel").onClick.Invoke();
            Assert.IsNotNull(Named("erase"), "annuler désarme");
            Named("erase").onClick.Invoke();
            Named("erase-confirm").onClick.Invoke();
            Assert.AreEqual("", store.Load());
            Assert.AreEqual(0, store.Runs);
            Assert.AreEqual(0, store.Wins);
            Assert.AreEqual("", store.LastChampion);
            Assert.AreEqual(0.4f, store.MusicVolume, 0.001f);
            Assert.AreEqual("hub", _app.ScreenName);
        }

        [Test]
        public void FakeServicesAnswerAndThePrivacyAndRestoreEntriesCallThem()
        {
            var consent = new FakeConsentService();
            var purchases = new FakePurchaseService();
            var ads = new FakeAdsService();
            GameServices.Install(consent, ads, purchases, new NullCrashReporter());
            try
            {
                _app = GameApp.Create(new MemoryStore(), false);
                _app.OpenSettings();
                Named("privacy").onClick.Invoke();
                Assert.AreEqual(1, consent.PrivacyCalls);
                Assert.IsNotNull(Named("privacy-policy"), "Le lien vers la politique de confidentialité manque.");
                Assert.AreEqual("https://lullbreaker.com/legal/#app", GameApp.PrivacyPolicyUrl);
                Named("restore").onClick.Invoke();
                Assert.AreEqual(1, purchases.Restores);
                _app.ShowDebugMenuForTest();
                _app.OpenSettings();
                purchases.Initialize(null);
                consent.Gather(null);
                ads.Initialize(null);
                Named("watch-ad").onClick.Invoke();
                Assert.AreEqual(1, ads.Shown);
                Assert.IsTrue(_app.Overlay.GetComponentsInChildren<Text>(true).Any(t => t.text.IndexOf("reward granted", System.StringComparison.OrdinalIgnoreCase) >= 0));
            }
            finally { GameServices.UseFakes(); }
        }

        [Test]
        public void FakeServicesFollowTheContractAdsOnlyAfterConsent()
        {
            var ads = new FakeAdsService();
            string failure = null;
            ads.ShowRewarded(() => Assert.Fail("pas de pub sans chargement"), e => failure = e);
            Assert.IsNotNull(failure);
            var consent = new FakeConsentService();
            GameServices.Install(consent, ads, new FakePurchaseService(), new NullCrashReporter());
            try
            {
                Assert.IsFalse(consent.CanRequestAds, "pas de consentement avant le premier lancement");
                GameServices.Start();
                Assert.AreEqual(1, consent.GatherCalls);
                Assert.IsTrue(ads.IsInitialized);
                Assert.IsTrue(ads.IsLoaded);
                bool rewarded = false;
                ads.ShowRewarded(() => rewarded = true, e => Assert.Fail(e));
                Assert.IsTrue(rewarded);
                var packs = new FakePurchaseService();
                packs.Initialize(null);
                int coins = 0;
                packs.Buy(CoinPacks.Medium, (c, e) => coins = c);
                Assert.Greater(coins, 0);
                string error = null;
                packs.Buy("nope", (c, e) => error = e);
                Assert.IsNotNull(error);
                Assert.IsTrue(packs.Packs.All(p => p.Price == ""), "aucun prix codé en dur");
            }
            finally { GameServices.UseFakes(); }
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
                ["fray"] = "Heartache", ["tarry"] = "Night Sky", ["crank"] = "Sampled", ["pager"] = "Rack", ["silt"] = "Bog at",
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
        public void FinishedRunPaysTheAccountOnceAndDoublesOnRequest()
        {
            GameServices.UseFakes();
            ((FakeAdsService)GameServices.Ads).Initialize(null);
            var store = new MemoryStore();
            _app = GameApp.Create(store, false);
            _app.StartForTest(ChampionIds().First(), SafeVoice);
            int fence = 0;
            for (int i = 0; i < MaxClicks && _app.ScreenName != "end"; i++) Step(ref fence);
            Assert.AreEqual("end", _app.ScreenName);
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var paid = ProfileRules.Load(store.ProfileJson, now);
            Assert.GreaterOrEqual(paid.Xp, ProfileConstants.XpPerFight);
            Assert.AreEqual(1, store.Runs);
            Assert.IsTrue(_app.Content.GetComponentsInChildren<Text>(false).Any(t => t.name == "gains"), "ligne de gains");
            int before = paid.Cassettes;
            if (Buttons("double").Count == 1)
            {
                Assert.IsTrue(Click("double"));
                Assert.AreEqual(before * 2, ProfileRules.Load(store.ProfileJson, now).Cassettes);
                Assert.AreEqual(0, Buttons("double").Count, "une seule fois par run");
            }
            Assert.AreEqual(paid.Xp, ProfileRules.Load(store.ProfileJson, now).Xp, "la run ne paie qu'une fois");
            GameServices.UseFakes();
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
            Assert.AreEqual("hub", _app.ScreenName);
            Assert.IsTrue(store.IntroSeen);
        }

        [Test]
        public void IntroCanBeSkippedFromTheFirstPanel()
        {
            var store = new MemoryStore();
            _app = GameApp.Create(store, false);
            _app.ShowIntroPanel(0);
            Assert.IsTrue(Click("skip"));
            Assert.AreEqual("hub", _app.ScreenName);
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
            for (int guard = 0; guard < 400 && _app.Session.Run.Combat.Result == null; guard++)
            {
                var cards = Buttons("card:");
                if (cards.Count > 0) { string card = cards[0].name; Click(card); Click(card); }
                if (_app.Session.Run.Combat.Result == null) Click("end");
            }
            Assert.IsNotNull(_app.Session.Run.Combat.Result);
            Assert.AreEqual("combat", _app.ScreenName, "le combat guidé reste à l'écran avec son mot de fin");
            Assert.IsTrue(Click("guide-skip"));
            Assert.AreEqual("menu", _app.ScreenName);
            Assert.AreEqual(0, store.Runs);
            Assert.IsEmpty(store.Load() ?? "");
        }
    }
}
