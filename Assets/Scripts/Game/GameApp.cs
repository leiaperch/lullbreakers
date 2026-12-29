using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>
    /// L'appli : un canevas, un écran à la fois reconstruit après chaque action. Toute la logique de partie est dans GameSession ;
    /// ici on ne fait que dessiner l'état et relayer les touches.
    /// </summary>
    public sealed partial class GameApp : MonoBehaviour
    {
        private const float ReferenceWidth = 1080f;
        private const float ReferenceHeight = 1920f;
        private const string DefaultChampion = "rasp";
        private const float TopbarHeight = 138f;
        private static readonly Color ConcreteTint = new Color(0.62f, 0.62f, 0.62f, 1f);

        private enum View { Loading, Intro, Hub, Setlist, Dealer, Champions, Trophies, Menu, Help, Run }

        private ISaveStore _store;
        private RectTransform _safe;
        private RectTransform _content;
        private RectTransform _top;
        private bool _sound;
        private RectTransform _overlay;
        private Rect _lastSafe;
        private GameSession _s;
        private View _view = View.Menu;
        private string _champion = DefaultChampion;
        private string _overlayKind;
        private string _pendingCard;
        private string _lifted;
        private string _toast;
        private bool _recorded;
        private System.Random _seeds = new System.Random();

        /// <summary>Nom de l'écran courant : menu, help, map, combat, reward, campfire, fence, event, end.</summary>
        public string ScreenName
        {
            get
            {
                if (_view == View.Loading) return "loading";
                if (_view == View.Intro) return "intro";
                if (_view == View.Hub) return "hub";
                if (_view == View.Setlist) return "setlist";
                if (_view == View.Dealer) return "dealer";
                if (_view == View.Champions) return "champions";
                if (_view == View.Trophies) return "trophies";
                if (_view == View.Menu) return "menu";
                if (_view == View.Help) return "help";
                switch (_s.Run.Stage)
                {
                    case MapStage.Crossroad: return "map";
                    default: return _s.Run.Stage;
                }
            }
        }

        public GameSession Session => _s;
        public RectTransform Content => _content;
        public RectTransform Overlay => _overlay;

        public static GameApp Create(ISaveStore store, bool withCamera = true)
        {
            var go = new GameObject("Lullbreakers");
            var app = go.AddComponent<GameApp>();
            app._store = store;
            app._profile = app.FreshProfile();
            Levels.Apply(store);
            app.Build(withCamera);
            app._clipsOn = withCamera && Application.isPlaying;
            if (withCamera && Application.isPlaying)
            {
                if (!string.IsNullOrEmpty(store.LastChampion) && Cards.Champions.ContainsKey(store.LastChampion)) app._champion = store.LastChampion;
                app._view = View.Loading;
            }
            app.Render();
            if (app._view == View.Loading) app.StartLoading();
            GameServices.SetDelivery(app.CreditPack);
            if (withCamera && Application.isPlaying) GameServices.Start();
            return app;
        }

        private void Build(bool withCamera)
        {
            if (withCamera)
            {
                var cam = new GameObject("Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
                _sound = !_store.SoundOff;
                AudioListener.volume = _sound ? 1f : 0f;
                cam.transform.SetParent(transform, false);
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Pal.Bg;
                cam.orthographic = true;
                if (FindFirstObjectByType<EventSystem>() == null)
                    new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)).transform.SetParent(transform, false);
            }
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.matchWidthOrHeight = 0f;
            var back = Ui.Node(canvasGo.transform, "Background");
            Ui.Stretch(back);
            var backImage = back.gameObject.AddComponent<Image>();
            backImage.color = Pal.Bg;
            var concrete = Resources.Load<Sprite>("Art/tex/concrete");
            if (concrete != null)
            {
                backImage.sprite = concrete;
                backImage.type = Image.Type.Tiled;
                backImage.color = ConcreteTint;
            }
            _safe = Ui.Node(canvasGo.transform, "Safe");
            Ui.Stretch(_safe);
            _content = Ui.Node(_safe, "Content");
            Ui.Stretch(_content);
            _content.offsetMax = new Vector2(0f, -TopbarHeight);
            _top = Ui.Node(_safe, "Topbar");
            _top.anchorMin = new Vector2(0f, 1f);
            _top.anchorMax = new Vector2(1f, 1f);
            _top.pivot = new Vector2(0.5f, 1f);
            _top.sizeDelta = new Vector2(0f, TopbarHeight);
            _overlay = Ui.Node(_safe, "Overlay");
            Ui.Stretch(_overlay);
        }

        private BandPlayer _band;
        private SongPlayer _song;
        private bool _bandDone;

        private bool SongMode => _s != null && _s.Champion == SongNames.Champion;
        private bool SoundLive => SongMode ? _song != null && _song.Live : _band != null && _band.Live;

        /// <summary>Le groupe joue pendant un combat de la run ; ailleurs il se tait. Sans lecture (tests en éditeur) rien ne démarre.</summary>
        private void SyncBand()
        {
            if (!Application.isPlaying) return;
            bool inCombat = _view == View.Run && _s != null && _s.Run.Stage == MapStage.Combat && _s.Run.Combat.Result == null;
            if (!inCombat)
            {
                _bandDone = false;
                if (_band != null && _band.Live) _band.Stop();
                if (_song != null && _song.Live) _song.Stop();
                return;
            }
            if (_bandDone || SoundLive) return;
            if (SongMode)
            {
                _song ??= gameObject.AddComponent<SongPlayer>();
                _song.Begin();
                return;
            }
            _band ??= gameObject.AddComponent<BandPlayer>();
            _band.Begin(_s.Champion, _s.Run.Combat.Snapshot().Ally?.Id);
        }

        private void OnHeard(GameEvent e)
        {
            Hear(e);
            if (e.Type == "victory" || e.Type == "defeat") Haptics.Pulse();
            if (!SoundLive) return;
            if (_lullOn && e.Type == "victory")
            {
                LullFinale();
                return;
            }
            if (SongMode)
            {
                HearSong(e);
                return;
            }
            switch (e.Type)
            {
                case "play":
                    string id = e.Get<string>("cardId");
                    if (Cards.ById.TryGetValue(id, out var def)) _band.Card(def.Type, e.Get<string>("posture") == "loud", id);
                    break;
                case "turn": _band.Turn(_s.Run.Combat.Snapshot().Ally?.Id); break;
                case "victory": _bandDone = true; _band.Victory(); break;
                case "defeat": _bandDone = true; _band.Stop(); break;
            }
        }

        /// <summary>Victoire sur The Lull : le son se coupe, une seconde de silence, puis la foule.</summary>
        private void LullFinale()
        {
            _bandDone = true;
            if (SongMode) _song.Stop();
            else _band.Stop();
            StartCoroutine(CrowdAfterSilence());
        }

        private System.Collections.IEnumerator CrowdAfterSilence()
        {
            yield return new WaitForSecondsRealtime(LullStaging.VictorySilenceSeconds);
            SelectSfx.Crowd();
        }

        /// <summary>Mend : les cartes jouées choisissent les sections ; un Breakdown à trois Chain ou plus prend aussi la frontière d'après.</summary>
        private void HearSong(GameEvent e)
        {
            switch (e.Type)
            {
                case "play": _song.Card(e.Get<string>("cardId")); break;
                case "breakdown": if (e.Get<int>("chain") >= SongNames.BigBreakdownChain) _song.BigBreakdown(); break;
                case "victory": _bandDone = true; _song.Victory(); break;
                case "defeat": _bandDone = true; _song.Stop(); break;
            }
        }

        private void Update()
        {
            if (Screen.safeArea != _lastSafe) ApplySafeArea();
            if (Input.GetKeyDown(KeyCode.Escape) && _overlayKind != null) CloseOverlay();
        }

        private void ApplySafeArea()
        {
            _lastSafe = Screen.safeArea;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            _safe.anchorMin = new Vector2(_lastSafe.xMin / Screen.width, _lastSafe.yMin / Screen.height);
            _safe.anchorMax = new Vector2(_lastSafe.xMax / Screen.width, _lastSafe.yMax / Screen.height);
            _safe.offsetMin = Vector2.zero;
            _safe.offsetMax = Vector2.zero;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) Persist();
        }

        // ---- état -----------------------------------------------------------

        private void Act(Func<bool> action)
        {
            _toast = null;
            _pendingCard = null;
            _lifted = null;
            _overlayKind = null;
            if (action()) Persist();
            Render();
        }

        private void Persist()
        {
            if (_s == null || _store == null || _fight != null) return;
            TrackFirstFights();
            if (_s.Run.Stage == MapStage.End)
            {
                _store.Clear();
                if (!_recorded)
                {
                    _recorded = true;
                    if (!_s.Run.Practice)
                    {
                        _store.Runs += 1;
                        if (_s.Run.Result == "victory") _store.Wins += 1;
                        TrackRunEnd();
                        SettleAccount();
                    }
                }
            }
            else _store.Save(_s.Serialize());
        }

        private void StartRun(string champion, int? startVoice = null, RunLoadout loadout = null, bool story = false, bool challenge = false, bool challenge2 = false)
        {
            _store.LastChampion = champion;
            bool card = story && ProfileRules.OwnsPoster(FreshProfile(), champion);
            _s = new GameSession((uint)_seeds.Next(1, int.MaxValue), champion, startVoice, loadout, story, card, challenge, challenge2);
            _gains = default;
            _doubled = false;
            _s.Heard += OnHeard;
            _recorded = false;
            SkipTrackedFights();
            _view = View.Run;
            _overlayKind = null;
            GameServices.Track(AnalyticsEvents.RunStart, new AnalyticsParam(AnalyticsEvents.Champion, champion), new AnalyticsParam(AnalyticsEvents.Mode, ModeOf(_s)));
            Persist();
            Render();
        }

        private static string ModeOf(GameSession s) => s.Story ? "story" : s.Challenge ? "challenge" : s.Challenge2 ? "challenge2" : "run";

        private void TrackRunEnd()
        {
            var run = _s.Run;
            GameServices.Track(AnalyticsEvents.RunEnd,
                new AnalyticsParam(AnalyticsEvents.Champion, run.Champion),
                new AnalyticsParam(AnalyticsEvents.Mode, ModeOf(_s)),
                new AnalyticsParam(AnalyticsEvents.Result, run.Result == "victory" ? AnalyticsEvents.ResultVictory : AnalyticsEvents.ResultDefeat),
                new AnalyticsParam(AnalyticsEvents.District, run.District + 1),
                new AnalyticsParam(AnalyticsEvents.Crossroad, run.Crossroad));
        }

        private void ContinueRun()
        {
            var restored = GameSession.Restore(_store.Load());
            if (restored == null)
            {
                _store.Clear();
                Render();
                return;
            }
            _s = restored;
            _s.Heard += OnHeard;
            _recorded = false;
            SkipTrackedFights();
            _view = View.Run;
            Render();
        }

        private void ToMenu()
        {
            _view = View.Hub;
            _detail = null;
            _confirm = null;
            _note = null;
            _overlayKind = null;
            Render();
        }

        /// <summary>Pour les tests : lance une partie avec une Voix de départ donnée.</summary>
        public void StartForTest(string champion, int voice) => StartRun(champion, voice);
        public void StartStoryForTest(string champion, int voice) => StartRun(champion, voice, null, true);
        public void StartChallengeForTest(string champion, int voice) => StartRun(champion, voice, null, false, true);
        public void StartChallenge2ForTest(string champion, int voice) => StartRun(champion, voice, null, false, false, true);
        /// <summary>Pour les tests : comptabilise la run comme à la fin d'une vraie partie.</summary>
        public void SettleForTest() => Persist();

        /// <summary>Pour les tests et les captures : ouvre l'écran de sélection sur ce champion, sans animation.</summary>
        public void SelectForTest(string champion) => ShowSelect(champion);

        /// <summary>Ouvre l'écran de sélection sur ce champion, sans animation d'entrée.</summary>
        private void ShowSelect(string champion)
        {
            ShowPoster(champion);
            _view = View.Menu;
            _columnReady = true;
            _column.Target = ChampionIndex(champion);
            _column.Goal = _column.Target * PosterColumn.FaceAngle;
            _column.Angle = _column.Goal;
            _column.NeedsEntry = false;
            Render();
        }

        /// <summary>Ouvre un écran de la planque (hub, setlist, dealer, champions) pour les tests et les captures.</summary>
        public void ShowForTest(string screen, string champion = null)
        {
            _detail = screen == "trophies" ? null : champion;
            _trophy = screen == "trophies" ? champion : null;
            _view = screen == "setlist" ? View.Setlist : screen == "dealer" ? View.Dealer : screen == "champions" ? View.Champions : screen == "trophies" ? View.Trophies : View.Hub;
            Render();
        }

        /// <summary>Redessine l'écran après un changement fait directement sur la run (captures).</summary>
        public void RefreshForTest() => Render();

        // ---- rendu ----------------------------------------------------------

        private static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--) Discard(parent.GetChild(i).gameObject);
        }

        /// <summary>Retire un objet de l'interface tout de suite (désactivé puis détruit en jeu, détruit net hors lecture).</summary>
        private static void Discard(GameObject go)
        {
            if (!Application.isPlaying)
            {
                DestroyImmediate(go);
                return;
            }
            go.name = "Destroyed";
            go.SetActive(false);
            Destroy(go);
        }

        private void Render()
        {
            Pal.SetChampion(_view == View.Run && _s != null ? _s.Champion : _view == View.Menu ? ShownPoster : _champion);
            if (ScreenName != "combat") ClearLull();
            if (_clip != null && ScreenName != "end") DisposeClip();
            Clear(_content);
            Clear(_overlay);
            Clear(_top);
            _profile = FreshProfile();
            SyncScene();
            if (_view != View.Loading && _view != View.Intro) BuildTopbar();
            switch (ScreenName)
            {
                case "loading": BuildLoading(); break;
                case "intro": BuildIntro(); break;
                case "hub": BuildHub(); break;
                case "setlist": BuildSetlist(); break;
                case "dealer": BuildDealer(); break;
                case "champions": BuildChampions(); break;
                case "trophies": BuildTrophies(); break;
                case "menu": BuildMenu(); break;
                case "help": BuildHelp(); break;
                case "map": BuildMap(); break;
                case "combat": BuildCombat(); break;
                case "reward": BuildReward(); break;
                case "campfire": BuildCampfire(); break;
                case "fence": BuildFence(); break;
                case "event": BuildEvent(); break;
                case "halt": BuildHalt(); break;
                case "scene": BuildScene(); break;
                default: BuildEnd(); break;
            }
            BuildOverlay();
            SyncBand();
        }

        private void CloseOverlay()
        {
            _overlayKind = null;
            Render();
        }

        private void OpenOverlay(string kind)
        {
            _overlayKind = kind;
            Render();
        }

        // ---- bandeau --------------------------------------------------------

        private string StageText()
        {
            if (_view != View.Run || _s == null) return "";
            if (_fight != null) return "Practice";
            var run = _s.Run;
            if (run.Story) return run.Stage == MapStage.End ? "" : "Story";
            if (run.Challenge && run.Stage != MapStage.End) return ChallengeRules.Names[run.Champion];
            if (run.Challenge2 && run.Stage != MapStage.End) return Challenge2Rules.Names[run.Champion];
            return run.Stage == MapStage.End ? "" : GameText.District(run.Stage == MapStage.Halt ? Mathf.Max(0, run.District - 1) : run.District);
        }

        /// <summary>Ruban collant en haut, aux cotes du proto à 390 px : le nom en lettres découpées, le lieu au feutre, le bouton du son.</summary>
        private void BuildTopbar()
        {
            var bar = Sheet(_top, "Bar", 0f, 0f, 390f, 50f, Zine.Tape, 0f, false, true, 3f, 11);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.sizeDelta = new Vector2(0f, 50f * K);
            bar.anchoredPosition = new Vector2(0f, -25f * K);
            Ui.Stretch(bar);
            bar.anchorMin = new Vector2(0f, 1f);
            bar.offsetMin = new Vector2(0f, -50f * K);
            bar.offsetMax = Vector2.zero;
            var brand = Ui.Ransom(bar, "Lullbreaker", Mathf.RoundToInt(20.8f * K), 175f * K, 2f);
            brand.anchorMin = brand.anchorMax = new Vector2(0f, 1f);
            brand.pivot = new Vector2(0f, 1f);
            brand.anchoredPosition = new Vector2(12f * K, -9f * K);
            var stageText = Txt(bar, StageText(), 13.6f, Zine.Marker, Pal.Ink, TextAnchor.MiddleLeft, 193f, 14f, 98f, 17f, -1f);
            stageText.horizontalOverflow = HorizontalWrapMode.Overflow;
            var toggle = Ui.Button(bar, "settings", "Settings", OpenSettings, size: 26, height: 44f * K);
            var tr = (RectTransform)toggle.transform;
            tr.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            tr.anchorMin = tr.anchorMax = new Vector2(0f, 1f);
            tr.pivot = new Vector2(0.5f, 0.5f);
            tr.sizeDelta = new Vector2(82f * K, 44f * K);
            tr.anchoredPosition = new Vector2((297f + 41f) * K, -22f * K);
            var tl = toggle.GetComponentInChildren<Text>();
            tl.font = Ui.Font;
            tl.fontStyle = FontStyle.Normal;
            tl.fontSize = Mathf.RoundToInt(12.48f * K);
            tl.text = "Settings";
        }

        // ---- menu et aide ---------------------------------------------------

        /// <summary>La fenêtre « How to play » du proto (359 px de large, ombre à l'accent) sur le menu assombri.</summary>
        private void BuildHelp()
        {
            BuildMenu();
            var dim = Ui.Block(_content, "Dim", new Color(0f, 0f, 0f, 0.6f));
            Ui.Stretch(dim.rectTransform);
            dim.raycastTarget = true;
            var dlg = Box(_content, "Dialog", 16f, (ViewportH - HelpDialogH) / 2f - TopPx, 359f, HelpDialogH);
            var bg = dlg.gameObject.AddComponent<Image>();
            bg.color = Cream;
            Ink(dlg.gameObject, 2.4f, 0f);
            var drop = dlg.gameObject.AddComponent<Shadow>();
            drop.effectColor = Pal.Accent;
            drop.effectDistance = new Vector2(6f * K, -6f * K);
            var col = Ui.Column(dlg, "Col", HelpGap * K, Mathf.RoundToInt(20f * K));
            Ui.Stretch(col);
            var head = Ui.Label(col, "How to play", Mathf.RoundToInt(32f * K / 1.12f), Pal.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Size(head, h: HelpHeadH * K, flexH: 0f);
            for (int i = 0; i < GameText.Rules.Length; i++)
            {
                string rule = GameText.Rules[i];
                float lines = Mathf.Ceil(rule.Length / HelpCharsPerLine);
                float height = lines * HelpTextPx * HelpLineHeight + (i == GameText.Rules.Length - 1 ? HelpListMargin : 0f);
                var item = Ui.Node(col, "rule");
                Ui.Size(item, h: height * K, flexH: 0f);
                var bullet = Ui.Label(item, "\u2022", Mathf.RoundToInt(HelpTextPx * K), Pal.Ink, TextAnchor.UpperLeft);
                bullet.rectTransform.anchorMin = new Vector2(0f, 1f);
                bullet.rectTransform.anchorMax = new Vector2(0f, 1f);
                bullet.rectTransform.pivot = new Vector2(0f, 1f);
                bullet.rectTransform.sizeDelta = new Vector2(HelpIndent * K, lines * HelpTextPx * HelpLineHeight * K);
                var text = Ui.Label(item, rule, Mathf.RoundToInt(HelpTextPx * K), Pal.Ink, TextAnchor.UpperLeft);
                Ui.Stretch(text.rectTransform);
                text.rectTransform.offsetMin = new Vector2(HelpIndent * K, 0f);
            }
            HelpButton(col, "back", "Got it", () => { _view = _helpFrom; Render(); }, 84f, true);
            string practiceText = $"Practice fight with {Cards.Champions[_champion].Name}";
            HelpButton(col, "practice", practiceText, () => StartGuided(_champion), Mathf.Min(317f, 24f + HelpCharPx * practiceText.Length), false);
            HelpButton(col, "replay-intro", "Replay intro", OpenIntro, 24f + HelpCharPx * "Replay intro".Length, false);
        }

        // Cotes de .rules-dialog du proto à 390 px : boîte 359 x 301 (+ 53 pour « Replay intro »), titre 32, puce hors texte (19), liste à 1,4 de interligne, boutons de 44.
        private const float ViewportH = 693f;
        private const float HelpDialogH = 351f;
        private const float HelpTextPx = 16.8f;
        private const float HelpLineHeight = 1.4f;
        private const float HelpCharsPerLine = 36f;
        private const float HelpCharPx = 9.6f;
        private const float HelpHeadH = 37f;
        private const float HelpGap = 8f;
        private const float HelpIndent = 19.2f;
        private const float HelpListMargin = 8f;
        private const float HelpButtonH = 44f;

        /// <summary>Bouton de la fenêtre d'aide : largeur de son texte, aligné à gauche comme les boutons de <c>.rules-dialog .row</c> du proto.</summary>
        private Button HelpButton(Transform parent, string name, string label, Action click, float widthPx, bool primary)
        {
            var holder = Ui.Node(parent, name + "-row");
            Ui.Size(holder, h: HelpButtonH * K, flexH: 0f);
            var button = Ui.Button(holder, name, label, click, primary: primary, size: Mathf.RoundToInt(HelpTextPx * K), height: HelpButtonH * K);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = new Vector2(0f, 0f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            rect.sizeDelta = new Vector2(widthPx * K, 0f);
            var text = button.GetComponentInChildren<Text>();
            text.font = Ui.Font;
            text.fontStyle = FontStyle.Normal;
            text.fontSize = Mathf.RoundToInt(HelpTextPx * K);
            text.text = label;
            text.color = primary ? Color.white : Pal.Ink;
            return button;
        }
    }
}
