using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;
using Lullbreakers.Game;

namespace Lullbreakers.EditorTools
{
    /// <summary>
    /// Captures de l'interface : <c>Unity -batchmode -projectPath . -executeMethod Lullbreakers.EditorTools.Screenshots.Capture </c>
    /// (sans -nographics ni -quit). Chaque écran est joué par clics, rendu dans une texture 1080 x 1920 et écrit dans Builds/Screens.
    /// </summary>
    public static class Screenshots
    {
        private static int Width = 1080;
        private static int Height = 1920;
        private static string _suffix = "";
        private const string OutDir = "Builds/Screens";
        private const int MaxSteps = 40;

        private sealed class MemoryStore : ISaveStore
        {
            private string _save;
            public string Load() => _save;
            public void Save(string save) => _save = save;
            public void Clear() => _save = null;
            public int Runs { get; set; }
            public int Wins { get; set; }
            public bool IntroSeen { get; set; }
            public bool SoundOff { get; set; }
            public string LastChampion { get; set; } = "";
            public string ProfileJson { get; set; } = "";
            public float MusicVolume { get; set; } = 1f;
            public float EffectsVolume { get; set; } = 1f;
            public float VoiceVolume { get; set; } = 1f;
            public bool Vibration { get; set; } = true;
            public bool ReduceMotion { get; set; }
        }

        /// <summary>La planque : accueil, Setlist, Dealer, galerie, fiche, sélection verrouillée et ligne Bring. Taille : -size 1200x1600.</summary>
        public static void CaptureHideout()
        {
            Directory.CreateDirectory(OutDir);
            string size = ArgValue("-size");
            if (size != null)
            {
                var parts = size.Split('x');
                Width = int.Parse(parts[0]);
                Height = int.Parse(parts[1]);
                _suffix = "-" + size;
            }
            var store = new MemoryStore();
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var profile = ProfileRules.NewProfile(now);
            profile.Xp = 250;
            profile.Cassettes = 640;
            profile.Lives = 2;
            profile.LivesAt = now - 5 * 60000;
            profile.Bonuses["rareCard"] = 2;
            profile.Bonuses["extraLife"] = 1;
            profile.SeenCards.AddRange(Cards.Champions["rasp"].RewardPool.Take(5));
            store.ProfileJson = ProfileRules.ToJson(profile);
            store.IntroSeen = true;
            var app = GameApp.Create(store);
            try
            {
                Lullbreakers.Game.Motion.ForceReduced(true);
                app.ShowForTest("hub");
                Write(app, "planque-hub");
                app.ShowForTest("setlist");
                Write(app, "planque-setlist");
                app.ShowForTest("dealer");
                Write(app, "planque-dealer");
                app.ShowForTest("champions");
                Write(app, "planque-galerie");
                app.ShowForTest("champions", "rasp");
                Write(app, "planque-fiche");
                app.ShowForTest("champions", "pager");
                Write(app, "planque-fiche-verrouillee");
                app.ShowForTest("hub");
                Click(app, "play");
                Click(app, "champion:rasp");
                SettleSelect(app);
                Write(app, "planque-selection-haut");
                Click(app, "bring:rareCard");
                SettleSelect(app);
                ScrollToBottom(app);
                Write(app, "planque-selection");
                app.SelectForTest("silt");
                SettleSelect(app);
                ScrollToBottom(app);
                Write(app, "planque-selection-verrouillee");
                foreach (string id in new[] { "rudie", "knell", "veil" })
                {
                    app.SelectForTest(id);
                    SettleSelect(app);
                    Write(app, "planque-carrousel-" + id);
                    ScrollToBottom(app);
                    Write(app, "planque-carrousel-" + id + "-bas");
                }
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e) { Debug.LogError("[Screenshots] echec : " + e); }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        /// <summary>
        /// Le mur des trophées, comme le proto lancé avec ?unlock=all : tous les champions ouverts, tous les trophées gagnés, Rasp au centre.
        /// Écrit trophees-mur, -flyers, -retourne, -tiroir, -apercu, -verrouille, -vide dans Builds/Screens.
        /// </summary>
        public static void CaptureTrophies()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(TrophyStore());
            try
            {
                Lullbreakers.Game.Motion.ForceReduced(true);
                WriteTrophies(app);
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e) { Debug.LogError("[Screenshots] echec : " + e); }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        /// <summary>L'écran de choix du champion, tous ouverts, avec Silt, Lathe et Rasp au centre (choix-id.png).</summary>
        public static void CaptureChoice()
        {
            Directory.CreateDirectory(OutDir);
            try
            {
                Lullbreakers.Game.Motion.ForceReduced(true);
                foreach (string id in new[] { "silt", "pager", "lathe", "rasp" })
                {
                    var app = GameApp.Create(TrophyStore());
                    try
                    {
                        var column = app.Content.GetComponentsInChildren<PosterColumn>(true).FirstOrDefault();
                        if (column == null) throw new System.InvalidOperationException("colonne d'affiches introuvable");
                        column.Scrub(-1f);
                        column.GoToFace(Lullbreakers.Game.GameText.Champions.ToList().FindIndex(c => c.Id == id));
                        Write(app, "choix-" + id);
                    }
                    finally { Object.DestroyImmediate(app.gameObject); }
                }
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e) { Debug.LogError("[Screenshots] echec : " + e); }
            finally { EditorApplication.Exit(0); }
        }

        private static MemoryStore TrophyStore()
        {
            var p = Lullbreakers.Engine.ProfileRules.NewProfile(0);
            foreach (string id in Lullbreakers.Engine.Cards.Champions.Keys)
            {
                if (!p.Unlocked.Contains(id)) p.Unlocked.Add(id);
                p = Lullbreakers.Engine.ProfileRules.WinPoster2(Lullbreakers.Engine.ProfileRules.WinBack(Lullbreakers.Engine.ProfileRules.WinPoster(p, id), id), id);
            }
            return new MemoryStore { ProfileJson = Lullbreakers.Engine.ProfileRules.ToJson(p), IntroSeen = true };
        }

        private static void ScrollTo(GameApp app, float normalized)
        {
            Canvas.ForceUpdateCanvases();
            foreach (var scroll in app.Content.GetComponentsInChildren<ScrollRect>(true)) scroll.verticalNormalizedPosition = normalized;
        }

        private static void WriteTrophies(GameApp app)
        {
            app.ShowForTest("trophies", "rasp");
            Write(app, "trophees-mur");
            ScrollTo(app, 0.45f);
            Write(app, "trophees-flyers");
            ScrollTo(app, 1f);
            if (Click(app, "Poster")) Write(app, "trophees-retourne");
            Click(app, "Poster");
            Click(app, "equipment");
            ScrollTo(app, 0.2f);
            Write(app, "trophees-tiroir");
            Click(app, "option:pose:alt");
            Write(app, "trophees-apercu");
            app.ShowForTest("trophies", "rasp");
            app.ShowForTest("trophies", "mend");
            Write(app, "trophees-mend");
        }

        public static void CaptureMend()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore());
            try
            {
                app.StartForTest("mend", 400);
                Click(app, "door:");
                Write(app, "mend-hand");
            }
            catch (System.Exception e) { Debug.LogError("[Screenshots] echec : " + e); }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        /// <summary>Écrit dans Builds/Screens/dump-*.txt les cotes (px CSS, page entière) des rectangles du combat d'essai et de Settings.</summary>
        public static void DumpRects()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore { IntroSeen = true });
            try
            {
                app.StartForTest("rasp", 400);
                Click(app, "door:");
                Write(app, "dump-combat");
                File.WriteAllText(Path.Combine(OutDir, "dump-combat.txt"), Rects(app));
                app.OpenSettings();
                Write(app, "dump-settings");
                File.WriteAllText(Path.Combine(OutDir, "dump-settings.txt"), Rects(app));
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Screenshots] echec : " + e);
            }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        private static string Rects(GameApp app)
        {
            var corners = new Vector3[4];
            app.Content.GetWorldCorners(corners);
            float k = (corners[2].x - corners[0].x) / 390f;
            float top = corners[1].y, left = corners[0].x;
            var sb = new System.Text.StringBuilder();
            var root = app.GetComponentInChildren<Canvas>().transform;
            foreach (var r in root.GetComponentsInChildren<RectTransform>(false))
            {
                r.GetWorldCorners(corners);
                float w = (corners[2].x - corners[0].x) / k, h = (corners[1].y - corners[0].y) / k;
                if (w < 20f || h < 14f) continue;
                int depth = 0;
                for (var t = r.parent; t != null && t != root; t = t.parent) depth++;
                sb.AppendLine($"{new string(' ', depth)}{r.name}:{Mathf.Round((corners[1].x - left) / k)},{Mathf.Round((top - corners[1].y) / k + 50f)},{Mathf.Round(w)},{Mathf.Round(h)}");
            }
            return sb.ToString();
        }

        /// <summary>Captures finales du point 2 : combat avec tampon d'intention, Settings, aperçu des trophées en fondu, bulle de BD en fondu.</summary>
        public static void CaptureFinal()
        {
            Directory.CreateDirectory(OutDir);
            VoicePlayer.Muted = true;
            var app = GameApp.Create(new MemoryStore { IntroSeen = true });
            try
            {
                app.StartForTest("rasp", 400);
                Click(app, "door:");
                var stamp = app.Content.GetComponentsInChildren<Stamp>(true).FirstOrDefault();
                stamp?.Scrub(0.12f);
                Write(app, "fin-tampon");
                stamp?.Scrub(1f);
                Write(app, "fin-combat");
                app.OpenSettings();
                Write(app, "fin-settings");
                app.ShowForTest("trophies", "rasp");
                Click(app, "equipment");
                ScrollTo(app, 0.2f);
                Click(app, "option:pose:alt");
                foreach (var enter in app.GetComponentsInChildren<Entrance>(true)) enter.Scrub(0.08f);
                Write(app, "fin-trophees-apercu");
                Object.DestroyImmediate(app.gameObject);
                app = GameApp.Create(new MemoryStore());
                app.StartStoryForTest("rasp", 100000);
                var run = app.Session.Run;
                void Fight() { Lullbreakers.Engine.Simulation.Simulator.PlayFight(run.Combat, Lullbreakers.Engine.Simulation.Simulator.NewContext(run.Champion), new Lullbreakers.Engine.Simulation.SimStats()); run.FinishCombat(); }
                for (int guard = 0; guard < 100 && run.Stage != MapStage.Scene; guard++)
                    if (run.Stage == MapStage.Combat) Fight(); else if (run.Stage == MapStage.Reward) run.ClaimReward(run.RewardChoices.FirstOrDefault()); else run.LeaveStep();
                app.RefreshForTest();
                foreach (var enter in app.GetComponentsInChildren<Entrance>(true)) enter.Scrub(0.08f);
                Write(app, "fin-bd");
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Screenshots] echec : " + e);
            }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        public static void CaptureSettings()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore());
            try
            {
                Click(app, "champion:rasp");
                app.ShowDebugMenuForTest();
                app.OpenSettings();
                Write(app, "settings");
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Screenshots] echec : " + e);
            }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        public static void Capture()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore());
            try
            {
                string champion = ArgValue("-champion") ?? "rasp";
                app.PreviewLoading(0.6f);
                Write(app, "chargement");
                foreach (int panel in new[] { 0, 3, 8 })
                {
                    app.ShowIntroPanel(panel);
                    Write(app, "intro-" + (panel + 1));
                }
                Click(app, "skip");
                Click(app, "champion:" + champion);
                WriteCarousel(app);
                Write(app, "menu");
                if (Click(app, "help")) { Write(app, "help"); Click(app, "back"); }
                WriteTrophies(app);
                app.StartForTest(champion, 400);
                PlayAndCapture(app);
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Screenshots] echec : " + e);
            }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        /// <summary>Un combat par champion : le panneau de mécanique de chacun (combat-panneau-id.png).</summary>
        public static void CapturePanels()
        {
            Directory.CreateDirectory(OutDir);
            try
            {
                foreach (string champion in Lullbreakers.Engine.Cards.Champions.Keys)
                {
                    var app = GameApp.Create(new MemoryStore());
                    app.StartForTest(champion, 400);
                    Click(app, "door:");
                    Write(app, "combat-panneau-" + champion);
                    Object.DestroyImmediate(app.gameObject);
                }
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Screenshots] echec : " + e);
            }
            finally
            {
                EditorApplication.Exit(0);
            }
        }

        /// <summary>Keena avec 5 voix et 2 brûlées (keena-choir.png).</summary>
        public static void CaptureKeena()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore());
            try
            {
                app.StartForTest("keena", 400);
                Click(app, "door:");
                app.PreviewChampion(new System.Collections.Generic.Dictionary<string, object> { ["id"] = "keena", ["choir"] = 5, ["burnedCount"] = 2 });
                Write(app, "keena-choir");
                app.PreviewChampion(new System.Collections.Generic.Dictionary<string, object> { ["id"] = "keena", ["choir"] = 8, ["burnedCount"] = 2 });
                Write(app, "keena-choir-8");
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Screenshots] echec : " + e);
            }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        /// <summary>Tarry avec quatre étoiles en attente (tarry-ciel.png).</summary>
        public static void CaptureTarry()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore());
            try
            {
                app.StartForTest("tarry", 400);
                Click(app, "door:");
                var sky = new System.Collections.Generic.List<System.Collections.Generic.Dictionary<string, object>>
                {
                    new System.Collections.Generic.Dictionary<string, object> { ["slot"] = 1, ["kind"] = "hit", ["amount"] = 7, ["starlight"] = 2 },
                    new System.Collections.Generic.Dictionary<string, object> { ["slot"] = 2, ["kind"] = "guard", ["amount"] = 4, ["starlight"] = 0 },
                    new System.Collections.Generic.Dictionary<string, object> { ["slot"] = 3, ["kind"] = "draw", ["amount"] = 1, ["starlight"] = 0 },
                };
                app.PreviewChampion(new System.Collections.Generic.Dictionary<string, object> { ["id"] = "tarry", ["sky"] = sky, ["capacity"] = 4 });
                Write(app, "tarry-ciel");
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e) { Debug.LogError("[Screenshots] echec : " + e); }
            finally { Object.DestroyImmediate(app.gameObject); EditorApplication.Exit(0); }
        }

        /// <summary>Lathe avec deux cartes en Machine dont une à quatre boucles (lathe-machine.png).</summary>
        public static void CaptureLathe()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore());
            try
            {
                app.StartForTest("lathe", 400);
                Click(app, "door:");
                app.PreviewChampion(LatheDemo(2));
                Write(app, "lathe-machine");
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Screenshots] echec : " + e);
            }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        private static System.Collections.Generic.Dictionary<string, object> LatheDemo(int cards)
        {
            var machine = new System.Collections.Generic.List<System.Collections.Generic.Dictionary<string, object>>
            {
                new System.Collections.Generic.Dictionary<string, object> { ["uid"] = "a", ["cardId"] = "hit", ["loops"] = 4, ["target"] = null },
                new System.Collections.Generic.Dictionary<string, object> { ["uid"] = "b", ["cardId"] = "cover", ["loops"] = 1, ["target"] = null },
            };
            return new System.Collections.Generic.Dictionary<string, object> { ["id"] = "lathe", ["slots"] = 4, ["machine"] = machine.GetRange(0, cards) };
        }

        /// <summary>Rally à 6 en Crowd, 2 tombées et 1 relevée (rally-crowd.png).</summary>
        public static void CaptureRally()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore());
            try
            {
                app.StartForTest("rally", 400);
                Click(app, "door:");
                Lullbreakers.Game.Motion.ForceReduced(true);
                app.PreviewChampion(new System.Collections.Generic.Dictionary<string, object>
                {
                    ["id"] = "rally", ["crowd"] = 6, ["fallen"] = 2, ["lifts"] = 1, ["max"] = 10, ["singalong"] = false,
                });
                Write(app, "rally-crowd");
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Screenshots] echec : " + e);
            }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        /// <summary>Bulles de réplique en combat (speech-rasp, speech-enemy, speech-ally) et grille du deck (deck.png).</summary>
        public static void CaptureStory()
        {
            Directory.CreateDirectory(OutDir);
            VoicePlayer.Muted = true;
            var app = GameApp.Create(new MemoryStore());
            try
            {
                string champion = System.Environment.GetEnvironmentVariable("STORY_CHAMPION") ?? "rasp";
                app.StartStoryForTest(champion, 100000);
                Lullbreakers.Game.Motion.ForceReduced(true);
                var run = app.Session.Run;
                void Fight() { Lullbreakers.Engine.Simulation.Simulator.PlayFight(run.Combat, Lullbreakers.Engine.Simulation.Simulator.NewContext(run.Champion), new Lullbreakers.Engine.Simulation.SimStats()); run.FinishCombat(); }
                for (int guard = 0; guard < 100 && run.Stage != MapStage.Scene; guard++)
                    if (run.Stage == MapStage.Combat) Fight(); else if (run.Stage == MapStage.Reward) run.ClaimReward(run.RewardChoices.FirstOrDefault()); else run.LeaveStep();
                app.RefreshForTest();
                Write(app, "story-scene-1");
                for (int i = 0; i < 3; i++) Click(app, "scene-next");
                Write(app, "story-scene-3");
                for (int i = 0; i < 30 && Click(app, "scene-next"); i++) { }
                Write(app, "story-choices");
                for (int guard = 0; guard < 100 && !(run.Stage == MapStage.Combat && run.Combat.Snapshot().Enemies.Any(e => e.Rule != null)); guard++)
                {
                    if (run.Stage == MapStage.Scene) app.Session.ChooseScene("gold");
                    else if (run.Stage == MapStage.Combat) Fight();
                    else if (run.Stage == MapStage.Reward) run.ClaimReward(run.RewardChoices.FirstOrDefault());
                    else run.LeaveStep();
                }
                app.RefreshForTest();
                Write(app, "story-boss");
                Fight();
                app.RefreshForTest();
                Write(app, "story-end");
                Debug.Log("[Screenshots] fait story " + champion);
            }
            catch (System.Exception e) { Debug.LogError("[Screenshots] echec : " + e); }
            finally { Object.DestroyImmediate(app.gameObject); EditorApplication.Exit(0); }
        }

        /// <summary>Lot 11 en 1080x2400 : fenêtre Keep (guide-keep), guide de Crank à l'étape 5 (guide-crank-5), planche de scène (guide-scene).</summary>
        public static void CaptureGuides()
        {
            Directory.CreateDirectory(OutDir);
            VoicePlayer.Muted = true;
            Height = 2400;
            var store = new MemoryStore();
            long now = System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var profile = ProfileRules.NewProfile(now);
            profile.Cassettes = 640;
            store.ProfileJson = ProfileRules.ToJson(profile);
            store.IntroSeen = true;
            var app = GameApp.Create(store);
            try
            {
                Lullbreakers.Game.Motion.ForceReduced(true);
                app.SelectForTest("lathe");
                Click(app, "try-fight");
                Click(app, "guide-skip");
                Write(app, "guide-keep");
                Click(app, "keep-later");

                app.SelectForTest("crank");
                Click(app, "try-fight");
                var s = app.Session;
                s.Guide.Ack();
                s.Guide.Ack();
                var snap = s.Run.Combat.Snapshot();
                s.PlayCard(snap.Hand.First(c => c.Id == "needleDrop").Uid, snap.Enemies[0].Uid);
                snap = s.Run.Combat.Snapshot();
                s.PlayCard(snap.Hand.First(c => c.Id == "sampled").Uid, snap.Enemies[0].Uid);
                app.RefreshForTest();
                Write(app, "guide-crank-5");
                s.Guide.Ack();
                app.RefreshForTest();
                Write(app, "guide-crank-6");
                Debug.Log("[Screenshots] fait guides");
            }
            catch (System.Exception e) { Debug.LogError("[Screenshots] echec : " + e); }
            finally { Object.DestroyImmediate(app.gameObject); EditorApplication.Exit(0); }
        }

        /// <summary>Silt : sélecteur verrouillé, combat d'essai guidé, panneau Sludge et pastilles d'ennemis (silt-*.png).</summary>
        /// <summary>Écrans à comparer au proto à 450 x 800 : sélection, aide, réglages, combat (cmp-*.png), intro passée, carrousel posé.</summary>
        public static void CaptureCompare()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore { IntroSeen = true });
            try
            {
                Click(app, "champion:rasp");
                var column = app.Content.GetComponentsInChildren<PosterColumn>(true).FirstOrDefault();
                column?.Scrub(1f);
                Write(app, "cmp-menu");
                if (Click(app, "help"))
                {
                    Write(app, "cmp-help");
                    if (Click(app, "practice")) { Write(app, "cmp-practice"); }
                }
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Screenshots] echec : " + e);
            }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        public static void CaptureSilt()
        {
            Directory.CreateDirectory(OutDir);
            VoicePlayer.Muted = true;
            Height = 2400;
            var store = new MemoryStore();
            var profile = ProfileRules.NewProfile(System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            profile.Cassettes = 640;
            store.ProfileJson = ProfileRules.ToJson(profile);
            store.IntroSeen = true;
            var app = GameApp.Create(store);
            try
            {
                Lullbreakers.Game.Motion.ForceReduced(true);
                app.SelectForTest("silt");
                Write(app, "silt-selection");
                Click(app, "try-fight");
                Write(app, "silt-essai-1");
                var s = app.Session;
                s.Guide.Ack();
                s.Guide.Ack();
                app.RefreshForTest();
                for (int i = 0; i < 2; i++)
                {
                    var snap = s.Run.Combat.Snapshot();
                    var card = snap.Hand.FirstOrDefault(c => c.Id == "tarPit" && c.Playable);
                    if (card != null) s.PlayCard(card.Uid, snap.Enemies[0].Uid);
                }
                app.RefreshForTest();
                Write(app, "silt-sludge");
                Debug.Log("[Screenshots] fait silt");
            }
            catch (System.Exception e) { Debug.LogError("[Screenshots] echec : " + e); }
            finally { Object.DestroyImmediate(app.gameObject); EditorApplication.Exit(0); }
        }

        /// <summary>Feu de camp (decor-campfire) et comptoir de Hock (decor-hock) en 1080x2400.</summary>
        public static void CaptureBackdrops()
        {
            Directory.CreateDirectory(OutDir);
            VoicePlayer.Muted = true;
            Height = 2400;
            var app = GameApp.Create(new MemoryStore());
            try
            {
                app.StartForTest("rasp", 100000);
                Lullbreakers.Game.Motion.ForceReduced(true);
                var run = app.Session.Run;
                string shown = null;
                for (int guard = 0; guard < 400 && shown != "done"; guard++)
                {
                    string screen = app.ScreenName;
                    if (screen == "campfire" && shown == null) { Write(app, "decor-campfire"); shown = "camp"; run.Rest(); run.LeaveCampfire(); }
                    else if (screen == "fence" && shown == "camp") { Click(app, "skip-intro"); app.RefreshForTest(); Write(app, "decor-hock"); shown = "done"; }
                    else if (run.Stage == MapStage.Crossroad)
                    {
                        var type = shown == null ? StepType.Campfire : StepType.Fence;
                        int pick = 0;
                        for (int d = 0; d < run.Doors.Count; d++) if (run.Doors[d].Type == type) { pick = d; break; }
                        run.ChooseDoor(pick);
                    }
                    else if (run.Stage == MapStage.Combat) { Lullbreakers.Engine.Simulation.Simulator.PlayFight(run.Combat, Lullbreakers.Engine.Simulation.Simulator.NewContext(run.Champion), new Lullbreakers.Engine.Simulation.SimStats()); run.FinishCombat(); }
                    else if (run.Stage == MapStage.Reward) run.ClaimReward(run.RewardChoices.FirstOrDefault());
                    else if (run.Stage == MapStage.Campfire) { run.Rest(); run.LeaveCampfire(); }
                    else if (run.Stage == MapStage.Halt) run.LeaveHalt();
                    else run.LeaveStep();
                    app.RefreshForTest();
                }
                Debug.Log("[Screenshots] fait decors " + shown);
            }
            catch (System.Exception e) { Debug.LogError("[Screenshots] echec : " + e); }
            finally { Object.DestroyImmediate(app.gameObject); EditorApplication.Exit(0); }
        }

        /// <summary>Planche de scène d'histoire en 1080x2400 (guide-scene), sans liseré blanc, avec la case active cernée.</summary>
        public static void CaptureStoryPlank()
        {
            Directory.CreateDirectory(OutDir);
            VoicePlayer.Muted = true;
            Height = 2400;
            var app = GameApp.Create(new MemoryStore());
            try
            {
                app.StartStoryForTest("rasp", 100000);
                Lullbreakers.Game.Motion.ForceReduced(true);
                var run = app.Session.Run;
                for (int guard = 0; guard < 100 && run.Stage != MapStage.Scene; guard++)
                {
                    if (run.Stage == MapStage.Combat) { Lullbreakers.Engine.Simulation.Simulator.PlayFight(run.Combat, Lullbreakers.Engine.Simulation.Simulator.NewContext(run.Champion), new Lullbreakers.Engine.Simulation.SimStats()); run.FinishCombat(); }
                    else if (run.Stage == MapStage.Reward) run.ClaimReward(run.RewardChoices.FirstOrDefault());
                    else run.LeaveStep();
                }
                app.RefreshForTest();
                Click(app, "scene-next");
                Write(app, "guide-scene");
                Debug.Log("[Screenshots] fait planche");
            }
            catch (System.Exception e) { Debug.LogError("[Screenshots] echec : " + e); }
            finally { Object.DestroyImmediate(app.gameObject); EditorApplication.Exit(0); }
        }

        /// <summary>Mur des trophées (trophies-hub, trophies-wall, trophies-sheet), combat de défi avec pioche retournée et mélange (challenge-deal, challenge-shuffle), fin de défi (challenge-end).</summary>
        public static void CaptureChallenge()
        {
            Directory.CreateDirectory(OutDir);
            VoicePlayer.Muted = true;
            var store = new MemoryStore();
            var p = Lullbreakers.Engine.ProfileRules.NewProfile(0);
            foreach (string id in new[] { "rasp", "keena" }) p = Lullbreakers.Engine.ProfileRules.WinPoster(p, id);
            p = Lullbreakers.Engine.ProfileRules.WinBack(p, "rasp");
            p = Lullbreakers.Engine.ProfileRules.RecordChallengeScore(p, "rasp", Lullbreakers.Engine.ChallengeScore.Defeat(2, 6));
            p = Lullbreakers.Engine.ProfileRules.Equip(p, "keena", "back", "rasp");
            store.ProfileJson = Lullbreakers.Engine.ProfileRules.ToJson(p);
            var app = GameApp.Create(store);
            try
            {
                Lullbreakers.Game.Motion.ForceReduced(true);
                app.ShowForTest("hub");
                Write(app, "trophies-hub");
                app.ShowForTest("trophies");
                Write(app, "trophies-wall");
                app.ShowForTest("trophies", "keena");
                Write(app, "trophies-sheet");
                var second = Lullbreakers.Engine.ProfileRules.WinPoster2(Lullbreakers.Engine.ProfileRules.Load(store.ProfileJson, 0), "rasp");
                second = Lullbreakers.Engine.ProfileRules.Equip(Lullbreakers.Engine.ProfileRules.Equip(second, "rasp", "backdrop", Lullbreakers.Engine.Equipment.Alt2), "rasp", "pose", Lullbreakers.Engine.Equipment.Alt2);
                store.ProfileJson = Lullbreakers.Engine.ProfileRules.ToJson(second);
                app.ShowForTest("trophies", "rasp");
                Write(app, "trophies-sheet2");
                Click(app, "option:pose:alt");
                Write(app, "trophies-preview");
                app.StartChallengeForTest("keena", 100000);
                Lullbreakers.Game.Motion.ForceReduced(false);
                app.Session.ChooseDoor(0);
                app.RefreshForTest();
                foreach (var d in app.Content.GetComponentsInChildren<DealFlip>(true)) d.Scrub(DealFlip.Seconds * 0.64f + d.Delay);
                Write(app, "challenge-deal");
                var shuffle = app.Content.GetComponentsInChildren<ShuffleFx>(true).FirstOrDefault()
                    ?? ShuffleFx.Spawn(app.Content, new Vector2(195f * 1080f / 390f, -470f * 1080f / 390f), new Vector2(-150f * 1080f / 390f, -150f * 1080f / 390f), Art.Back("rasp"));
                shuffle.Scrub(0.4f);
                Write(app, "challenge-shuffle");
                Lullbreakers.Game.Motion.ForceReduced(true);
                app.StartChallengeForTest("keena", 1);
                var run = app.Session.Run;
                for (int guard = 0; guard < 20 && run.Stage != MapStage.End; guard++)
                {
                    if (run.Stage == MapStage.Crossroad) run.ChooseDoor(0);
                    else if (run.Stage == MapStage.Combat) { Lullbreakers.Engine.Simulation.Simulator.PlayFight(run.Combat, Lullbreakers.Engine.Simulation.Simulator.NewContext(run.Champion), new Lullbreakers.Engine.Simulation.SimStats()); run.FinishCombat(); }
                    else run.LeaveStep();
                }
                app.SettleForTest();
                app.RefreshForTest();
                Write(app, "challenge-end");
                Debug.Log("[Screenshots] fait challenge " + run.Result);
            }
            catch (System.Exception e) { Debug.LogError("[Screenshots] echec : " + e); }
            finally { Object.DestroyImmediate(app.gameObject); EditorApplication.Exit(0); }
        }

        public static void CaptureHalt()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore());
            try
            {
                app.StartForTest("rasp", 400);
                Lullbreakers.Game.Motion.ForceReduced(true);
                var run = app.Session.Run;
                for (int guard = 0; guard < 600 && run.Stage != MapStage.Halt; guard++)
                {
                    switch (run.Stage)
                    {
                        case MapStage.Crossroad: run.ChooseDoor(0); break;
                        case MapStage.Combat:
                            Lullbreakers.Engine.Simulation.Simulator.PlayFight(run.Combat, Lullbreakers.Engine.Simulation.Simulator.NewContext(run.Champion), new Lullbreakers.Engine.Simulation.SimStats());
                            run.FinishCombat();
                            break;
                        case MapStage.Reward: run.ClaimReward(run.RewardChoices.FirstOrDefault()); break;
                        case MapStage.Campfire: run.Rest(); run.LeaveCampfire(); break;
                        default: run.LeaveStep(); break;
                    }
                }
                app.RefreshForTest();
                Write(app, "halte");
                Click(app, "gift:rare");
                Write(app, "halte-carte");
                Debug.Log("[Screenshots] fait " + run.HaltVisitor);
            }
            catch (System.Exception e) { Debug.LogError("[Screenshots] echec : " + e); }
            finally { Object.DestroyImmediate(app.gameObject); EditorApplication.Exit(0); }
        }

        public static void CaptureHock()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore());
            try
            {
                app.StartForTest("rasp", 400);
                var run = app.Session.Run;
                for (int guard = 0; guard < 600 && run.Stage != MapStage.Fence; guard++)
                {
                    switch (run.Stage)
                    {
                        case MapStage.Crossroad:
                            int fence = run.Doors.ToList().FindIndex(d => d.Type == StepType.Fence);
                            run.ChooseDoor(fence >= 0 ? fence : 0);
                            break;
                        case MapStage.Combat:
                            Lullbreakers.Engine.Simulation.Simulator.PlayFight(run.Combat, Lullbreakers.Engine.Simulation.Simulator.NewContext(run.Champion), new Lullbreakers.Engine.Simulation.SimStats());
                            run.FinishCombat();
                            break;
                        case MapStage.Reward: run.ClaimReward(run.RewardChoices.FirstOrDefault()); break;
                        case MapStage.Campfire: run.Rest(); run.LeaveCampfire(); break;
                        default: run.LeaveStep(); break;
                    }
                }
                app.RefreshForTest();
                Write(app, "hock-manteau");
                Lullbreakers.Game.Motion.ForceReduced(true);
                app.RefreshForTest();
                Write(app, "hock-stock");
                Click(app, "buy:0");
                Write(app, "hock-achat");
                Debug.Log("[Screenshots] fait " + run.Stage);
            }
            catch (System.Exception e) { Debug.LogError("[Screenshots] echec : " + e); }
            finally { Object.DestroyImmediate(app.gameObject); EditorApplication.Exit(0); }
        }

        public static void CaptureSpeech()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore());
            try
            {
                app.StartForTest("rasp", 400);
                Lullbreakers.Game.Motion.ForceReduced(true);
                app.OpenDeckForTest();
                Write(app, "deck");
                Click(app, "close");
                Click(app, "door:");
                app.SayForTest("rasp_start");
                Write(app, "speech-rasp");
                var enemy = app.Session.Run.Combat.Snapshot().Enemies[0];
                app.SayForTest("recruit_attack", enemy.Uid);
                Write(app, "speech-enemy");
                Debug.Log("[Screenshots] fait");
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Screenshots] echec : " + e);
            }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        /// <summary>Joue une run et capture le premier combat à 1, 2 puis 3 ennemis (combat-N-ennemis.png).</summary>
        public static void CaptureEnemies()
        {
            Directory.CreateDirectory(OutDir);
            var app = GameApp.Create(new MemoryStore());
            try
            {
                app.StartForTest("rasp", 400);
                var seen = new System.Collections.Generic.Dictionary<string, int>();
                var done = new System.Collections.Generic.HashSet<int>();
                int plays = 0;
                for (int i = 0; i < 1200 && done.Count < 3 && app.ScreenName != "end"; i++)
                {
                    string screen = app.ScreenName;
                    if (screen == "combat")
                    {
                        var snap = app.Session.Run.Combat.Snapshot();
                        int n = snap.Enemies.Count;
                        if (snap.State == "player" && plays == 0 && done.Add(n)) Write(app, "combat-" + n + "-ennemis");
                        CombatStep(app, seen, ref plays);
                        continue;
                    }
                    switch (screen)
                    {
                        case "map": Click(app, "door:"); break;
                        case "reward": _ = Click(app, "claim:") || Click(app, "take") || Click(app, "skip"); break;
                        case "campfire": _ = Click(app, "continue") || Click(app, "rest"); break;
                        case "fence": _ = Click(app, "pick:") || Click(app, "leave"); break;
                        case "event": _ = Click(app, "pick:") || Click(app, "remove:") || Click(app, "event:") || Click(app, "skip"); break;
                        default: i = 1200; break;
                    }
                }
                Debug.Log("[Screenshots] fait " + string.Join(",", done));
            }
            catch (System.Exception e)
            {
                Debug.LogError("[Screenshots] echec : " + e);
            }
            finally
            {
                Object.DestroyImmediate(app.gameObject);
                EditorApplication.Exit(0);
            }
        }

        private static void PlayAndCapture(GameApp app)
        {
            var seen = new System.Collections.Generic.Dictionary<string, int>();
            int plays = 0;
            for (int i = 0; i < 400 && app.ScreenName != "end"; i++)
            {
                string screen = app.ScreenName;
                seen.TryGetValue(screen, out int n);
                if (screen == "menu") { Click(app, "start"); continue; }
                if (screen == "map" && n == 1) WriteInking(app);
                if (screen == "map" && n < 3) { Write(app, "map-" + (n + 1)); if (n == 0 && Click(app, "deck")) { Write(app, "deck"); Click(app, "close"); } }
                else if (screen == "combat" && n == 0) Write(app, "combat");
                else if (screen != "combat" && screen != "map" && n == 0) Write(app, screen);
                if (screen != "combat" || plays == 0) seen[screen] = n + 1;
                switch (screen)
                {
                    case "map": Click(app, "door:" + PreferredDoor(app, seen)); break;
                    case "combat": CombatStep(app, seen, ref plays); break;
                    case "reward": _ = Click(app, "claim:") || Click(app, "take") || Click(app, "skip"); break;
                    case "campfire": _ = Click(app, "continue") || Click(app, "rest"); break;
                    case "fence": _ = Click(app, "pick:") || Click(app, "leave"); break;
                    case "event": _ = Click(app, "pick:") || Click(app, "remove:") || Click(app, "event:") || Click(app, "skip"); break;
                    default: return;
                }
            }
            Write(app, "end");
        }

        private static int PreferredDoor(GameApp app, System.Collections.Generic.Dictionary<string, int> seen)
        {
            var doors = app.Session.Run.Doors;
            for (int i = 0; i < doors.Count; i++)
            {
                string screen = doors[i].Type == StepType.Fence ? "fence" : doors[i].Type == StepType.Event ? "event" : doors[i].Type == StepType.Campfire ? "campfire" : null;
                if (screen != null && !seen.ContainsKey(screen)) return i;
            }
            return 0;
        }

        private static void CombatStep(GameApp app, System.Collections.Generic.Dictionary<string, int> seen, ref int plays)
        {
            if (Click(app, "choice:")) return;
            var snap = app.Session.Run.Combat.Snapshot();
            var card = plays >= 4 ? null : snap.Hand.FirstOrDefault(c => c.Playable);
            if (card == null) { plays = 0; Click(app, "end"); return; }
            plays++;
            Click(app, "card:" + card.Uid);
            if (plays == 1 && !seen.ContainsKey("combat-lift")) { seen["combat-lift"] = 1; WriteLift(app); Write(app, "combat-lift"); }
            Click(app, "card:" + card.Uid);
            if (card.NeedsTarget && snap.Enemies.Count > 1) Click(app, "enemy:" + snap.Enemies[0].Uid);
        }

        /// <summary>Colonne d'affiches : intacte, déchirure en cours, découpe sortie, puis glissement à mi-chemin vers la face suivante.</summary>
        private static void WriteCarousel(GameApp app)
        {
            var column = app.Content.GetComponentsInChildren<PosterColumn>(true).FirstOrDefault();
            if (column == null) return;
            column.Scrub(-1f);
            Write(app, "carousel-avant");
            column.Scrub(0.12f);
            Write(app, "carousel-dechire");
            column.Scrub(0.3f);
            Write(app, "carousel-sort");
            column.Scrub(0.9f);
            float goal = column.TargetIndex * PosterColumn.FaceAngle;
            column.Preview(goal + PosterColumn.FaceAngle * 0.5f);
            Write(app, "carousel-glisse");
            column.Preview(goal);
            column.Scrub(0.9f);
        }

        /// <summary>Carte soulevée : avant (éventail), au milieu de la transition de 0,15 s, puis posée (la capture « combat-lift » qui suit).</summary>
        private static void WriteLift(GameApp app)
        {
            var move = app.Content.GetComponentsInChildren<CardMove>(true).FirstOrDefault();
            if (move == null) return;
            move.Scrub(0f);
            Write(app, "anim-lift-avant");
            move.Scrub(CardMove.Seconds * 0.4f);
            Write(app, "anim-lift-milieu");
            move.Scrub(CardMove.Seconds);
        }

        /// <summary>Encrage de la route : avant (trait arrêté au point précédent), à mi-tracé, tampon du nouveau point, puis fini.</summary>
        private static void WriteInking(GameApp app)
        {
            var inking = app.Content.GetComponentsInChildren<Inking>(true).FirstOrDefault();
            var stamp = app.Content.GetComponentsInChildren<Stamp>(true).FirstOrDefault();
            if (inking == null || stamp == null) return;
            inking.Scrub(0f);
            stamp.Scrub(0f);
            Write(app, "anim-ink-avant");
            inking.Scrub(Inking.TraceSeconds * 0.4f);
            Write(app, "anim-ink-milieu");
            inking.Scrub(Inking.TraceSeconds);
            stamp.Scrub(Inking.TraceSeconds + 0.2f);
            Write(app, "anim-ink-tampon");
            stamp.Scrub(Inking.TraceSeconds + 0.35f);
        }

        private static void SettleSelect(GameApp app)
        {
            var column = app.Content.GetComponentsInChildren<PosterColumn>(true).FirstOrDefault();
            if (column == null) return;
            column.Scrub(0.9f);
            column.Preview(column.TargetIndex * PosterColumn.FaceAngle);
        }

        private static void ScrollToBottom(GameApp app)
        {
            foreach (var scroll in app.Content.GetComponentsInChildren<ScrollRect>(true)) scroll.verticalNormalizedPosition = 0f;
        }

        private static string ArgValue(string name)
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private static bool Click(GameApp app, string prefix)
        {
            var b = app.Content.GetComponentsInChildren<Button>(false).FirstOrDefault(x => x.name.StartsWith(prefix) && x.interactable);
            if (b == null) return false;
            b.onClick.Invoke();
            return true;
        }

        private static void Write(GameApp app, string name)
        {
            var canvas = app.GetComponentInChildren<Canvas>();
            var cam = app.GetComponentInChildren<Camera>();
            var rt = new RenderTexture(Width, Height, 24);
            cam.targetTexture = rt;
            cam.orthographic = true;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            scaler.scaleFactor = 1f;
            Canvas.ForceUpdateCanvases();
            foreach (var share in app.GetComponentsInChildren<ScreenShareHeight>(true)) share.Apply();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(OutDir, name + _suffix + ".png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(tex);
        }
    }
}
