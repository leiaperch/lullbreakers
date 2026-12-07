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
        private const float TopbarHeight = 120f;
        private static readonly Color ConcreteTint = new Color(0.62f, 0.62f, 0.62f, 1f);

        private enum View { Menu, Help, Run }

        private ISaveStore _store;
        private RectTransform _safe;
        private RectTransform _content;
        private RectTransform _top;
        private bool _sound = true;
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
            app.Build(withCamera);
            app.Render();
            return app;
        }

        private void Build(bool withCamera)
        {
            if (withCamera)
            {
                var cam = new GameObject("Camera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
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
            _content.offsetMax = new Vector2(0f, -TopbarHeight + 14f);
            _top = Ui.Node(_safe, "Topbar");
            _top.anchorMin = new Vector2(0f, 1f);
            _top.anchorMax = new Vector2(1f, 1f);
            _top.pivot = new Vector2(0.5f, 1f);
            _top.sizeDelta = new Vector2(0f, TopbarHeight);
            _overlay = Ui.Node(_safe, "Overlay");
            Ui.Stretch(_overlay);
        }

        private BandPlayer _band;
        private bool _bandDone;

        /// <summary>Le groupe joue pendant un combat de la run ; ailleurs il se tait. Sans lecture (tests en éditeur) rien ne démarre.</summary>
        private void SyncBand()
        {
            if (!Application.isPlaying) return;
            bool inCombat = _view == View.Run && _s != null && _s.Run.Stage == MapStage.Combat && _s.Run.Combat.Result == null;
            if (!inCombat)
            {
                _bandDone = false;
                if (_band != null && _band.Live) _band.Stop();
                return;
            }
            if (_bandDone || (_band != null && _band.Live)) return;
            _band ??= gameObject.AddComponent<BandPlayer>();
            _band.Begin(_s.Champion, _s.Run.Combat.Snapshot().Ally?.Id);
        }

        private void OnHeard(GameEvent e)
        {
            if (_band == null || !_band.Live) return;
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
            if (_s == null || _store == null) return;
            if (_s.Run.Stage == MapStage.End)
            {
                _store.Clear();
                if (!_recorded)
                {
                    _recorded = true;
                    _store.Runs += 1;
                    if (_s.Run.Result == "victory") _store.Wins += 1;
                }
            }
            else _store.Save(_s.Serialize());
        }

        private void StartRun(string champion, int? startVoice = null)
        {
            _s = new GameSession((uint)_seeds.Next(1, int.MaxValue), champion, startVoice);
            _s.Heard += OnHeard;
            _recorded = false;
            _view = View.Run;
            _overlayKind = null;
            Persist();
            Render();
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
            _view = View.Run;
            Render();
        }

        private void ToMenu()
        {
            _view = View.Menu;
            _overlayKind = null;
            Render();
        }

        /// <summary>Pour les tests : lance une partie avec une Voix de départ donnée.</summary>
        public void StartForTest(string champion, int voice) => StartRun(champion, voice);

        // ---- rendu ----------------------------------------------------------

        private static void Clear(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                if (!Application.isPlaying)
                {
                    DestroyImmediate(child);
                    continue;
                }
                child.name = "Destroyed";
                child.SetActive(false);
                Destroy(child);
            }
        }

        private void Render()
        {
            Pal.SetChampion(_view == View.Run && _s != null ? _s.Champion : _champion);
            Clear(_content);
            Clear(_overlay);
            Clear(_top);
            BuildTopbar();
            switch (ScreenName)
            {
                case "menu": BuildMenu(); break;
                case "help": BuildHelp(); break;
                case "map": BuildMap(); break;
                case "combat": BuildCombat(); break;
                case "reward": BuildReward(); break;
                case "campfire": BuildCampfire(); break;
                case "fence": BuildFence(); break;
                case "event": BuildEvent(); break;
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
            var run = _s.Run;
            return run.Stage == MapStage.End ? "" : GameText.District(run.District);
        }

        /// <summary>Ruban collant en haut : le nom en lettres découpées, le lieu au feutre, le bouton du son.</summary>
        private void BuildTopbar()
        {
            var bar = Ui.Row(_top, "Bar", 16, 0);
            Ui.Stretch(bar);
            var paper = bar.gameObject.AddComponent<PaperGraphic>();
            paper.color = Zine.Tape;
            paper.Configure(false, true, 12f, 24f, 11);
            var hard = bar.gameObject.AddComponent<Outline>();
            hard.effectColor = Pal.Ink;
            hard.effectDistance = new Vector2(3f, -3f);
            var group = bar.GetComponent<HorizontalLayoutGroup>();
            group.padding = new RectOffset(24, 24, 10, 26);
            group.childAlignment = TextAnchor.MiddleLeft;
            Ui.Size(Ui.Ransom(bar, "Lullbreaker", 40, 460f, 2f), w: 460f, flexW: 0f);
            var stage = Ui.Label(bar, StageText(), 30, Pal.Ink, TextAnchor.MiddleCenter, FontStyle.Italic);
            Ui.Size(stage, flexW: 1f);
            var toggle = Ui.Button(bar, "sound", _sound ? "Sound: on" : "Sound: off", () => { _sound = !_sound; AudioListener.volume = _sound ? 1f : 0f; Render(); }, size: 26, height: 72f);
            Ui.Size(toggle, w: 210f, flexW: 0f);
        }

        // ---- menu et aide ---------------------------------------------------

        private void BuildMenu()
        {
            var col = Ui.Sheet(_content, "Menu", Pal.Paper, true, true, 14, 36, 12f, 5);
            Ui.Stretch(col);
            col.offsetMin = new Vector2(16f, 10f);
            col.offsetMax = new Vector2(-16f, -6f);
            Ui.Tape(col, new Vector2(0.5f, 1f), new Vector2(0f, -8f), 240f, 44f, 2f);
            var brand = Ui.Ransom(col, "Lullbreaker", 76, 940f, 6f);
            Ui.Size(brand, h: 110f, flexH: 0f);
            Ui.Label(col, "Music is banned. Pick who plays anyway: three fights, one track.", Ui.Small, Pal.Ink, TextAnchor.MiddleCenter);
            Ui.Label(col, $"Runs {_store.Runs}   Wins {_store.Wins}", Ui.Small, Concrete, TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(_store.Load())) Ui.Button(col, "continue", "Continue run", ContinueRun, primary: true);
            var stage = Ui.Panel(col, "Select", Pal.Accent, Pal.Ink, 10f, 18);
            Ui.Size(stage, flexH: 1f);
            foreach (var info in GameText.Champions) ChampionRow(stage, info);
            var row = Ui.Row(col, "Actions", 16);
            Ui.Size(row, h: Ui.Touch);
            var start = Ui.Button(row, "start", "Start run", () => StartRun(_champion), primary: true);
            Ui.Size(start, flexW: 2f);
            var help = Ui.Button(row, "help", "How to play", () => { _view = View.Help; Render(); });
            Ui.Size(help, flexW: 1f);
        }

        private void ChampionRow(Transform parent, GameText.ChampionInfo info)
        {
            bool picked = info.Id == _champion;
            var name = Cards.Champions[info.Id].Name;
            var b = Ui.Button(parent, "champion:" + info.Id, "", () => { _champion = info.Id; Render(); }, primary: false, height: 150f);
            b.GetComponent<Graphic>().color = picked ? Pal.Paper : Pal.Paper2;
            var label = b.GetComponentInChildren<Text>();
            label.font = Zine.Marker;
            label.text = $"{name}\n<size=26>{info.Slogan}  |  {info.Keywords}</size>";
            label.supportRichText = true;
            label.color = Pal.Ink;
            label.fontSize = 44;
            if (picked) Ui.Tape(b.transform, new Vector2(0f, 1f), new Vector2(60f, -4f), 100f, 34f, -28f);
            var portrait = Art.Champion(info.Id);
            if (portrait != null)
            {
                var pic = Ui.Picture(b.transform, portrait, 110f, 190f, "Portrait");
                pic.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                var prt = pic.rectTransform;
                prt.anchorMin = prt.anchorMax = new Vector2(0f, 0.5f);
                prt.pivot = new Vector2(0f, 0.5f);
                prt.anchoredPosition = new Vector2(24f, 10f);
            }
        }

        private void BuildHelp()
        {
            var col = Ui.Sheet(_content, "Help", Pal.Paper, true, true, 18, 40, 12f, 9);
            Ui.Stretch(col);
            col.offsetMin = new Vector2(16f, 10f);
            col.offsetMax = new Vector2(-16f, -6f);
            Ui.Tape(col, new Vector2(0.5f, 1f), new Vector2(0f, -8f), 240f, 44f, -2f);
            var head = Ui.Ransom(col, "How to play", 60, 940f, 5f);
            Ui.Size(head, h: 90f, flexH: 0f);
            var scroll = Ui.Scroll(col, "HelpScroll", true);
            Ui.Size(scroll.parent.parent, flexH: 1f);
            Ui.Label(scroll, GameText.HowToPlay, Ui.Body, Pal.Ink);
            Ui.Button(col, "back", "Back", () => { _view = View.Menu; Render(); }, primary: true);
        }
    }
}
