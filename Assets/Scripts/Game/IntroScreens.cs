using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    /// <summary>Écran de chargement (affiche grise, scotch qui se remplit à l'encre) et BD d'intro.</summary>
    public sealed partial class GameApp
    {
        private static readonly string[] IntroCaptions =
        {
            "The speakers on every lamppost haven't stopped talking in years.",
            "Music is banned. Nobody can say who banned it.",
            "Bodge builds basses from whatever the city throws out.",
            "Rasp buries the city's broadcasts under feedback.",
            "Rally wore the guard's helmet once. Now she hauls people back onto their feet in the pit.",
            "Lathe walks into a factory on the beat, and the workers follow him out.",
            "Mend gets two clans that hate each other to sing the same song.",
            "Keena sings for the dead, and they sing back.",
            "Three fights, one track. Pick who plays.",
        };

        private const string MusicPath = "Audio/intro";
        private const float MusicVolume = 0.6f, MusicFadeSeconds = 0.5f;
        private static readonly Color PaleInk = new Color32(0xC9, 0xC5, 0xBB, 255);

        private RectTransform _loadFill;
        private AudioSource _music;
        private AudioClip _musicClip;
        private IntroPlayer _intro;

        // ---- chargement -----------------------------------------------------

        private void BuildLoading()
        {
            var root = Ui.Node(_overlay, "Loading");
            Ui.Stretch(root);
            var poster = Sheet(root, "Poster", 28f, 90f, 334f, 560f, new Color32(0xB8, 0xB4, 0xAA, 255), -1.2f, true, true, 3f, 21);
            Ink(poster.gameObject, 1.6f, 0f);
            Txt(poster, "OFFICE OF QUIET / NOTICE 00-A", 7f, Ui.Font, Pal.Ink, TextAnchor.MiddleCenter, 8f, 14f, 318f, 12f);
            Fill(poster, "Rule", 14f, 32f, 306f, 2f, Pal.Ink);
            var slogan = Txt(poster, "QUIET IS SAFETY.", 54f, Ui.Display, Pal.Ink, TextAnchor.UpperLeft, 18f, 60f, 300f, 220f);
            slogan.horizontalOverflow = HorizontalWrapMode.Wrap;
            Txt(poster, "NOISE IS A CRIME. REPORT IT.", 8f, Ui.Font, Pal.Ink, TextAnchor.MiddleCenter, 8f, 530f, 318f, 12f);
            var band = Fill(root, "Band", 6f, 330f, 378f, 56f, Zine.Tape, -3f);
            Ink(band.gameObject, 1.2f, 0f);
            var accent = _store.IntroSeen ? Pal.AccentOf(_champion) : PaleInk;
            var fill = Ui.Node(band, "Ink");
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(0f, 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.color = accent;
            fillImage.raycastTarget = false;
            _loadFill = fill;
            Txt(band, "LOADING", 26f, Zine.Marker, Pal.Ink, TextAnchor.MiddleCenter, 0f, 0f, 378f, 56f);
            Txt(root, BuildLabel, 10f, Ui.Font, Cream, TextAnchor.MiddleCenter, 20f, 660f, 350f, 14f);
        }

        /// <summary>Version et date du build, écrites par BuildApk dans Resources/BuildInfo.txt ; « dev build » dans l'éditeur.</summary>
        public static string BuildLabel
        {
            get
            {
                var info = Resources.Load<TextAsset>("BuildInfo");
                return info != null ? info.text.Trim() : "dev build";
            }
        }

        private const float LoadMinSeconds = 1.8f;

        private void SetLoadProgress(float progress)
        {
            if (_loadFill == null) return;
            _loadFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
            _loadFill.offsetMax = Vector2.zero;
        }

        /// <summary>Capture ou essai : montre l'écran de chargement figé à ce taux.</summary>
        public void PreviewLoading(float progress)
        {
            _view = View.Loading;
            Render();
            SetLoadProgress(progress);
        }

        private void StartLoading() => StartCoroutine(LoadRoutine());

        /// <summary>Charge les images en tâche de fond ; la barre suit le nombre d'éléments réellement chargés.</summary>
        private IEnumerator LoadRoutine()
        {
            var paths = new System.Collections.Generic.List<string>(Art.WarmupPaths());
            var music = Resources.LoadAsync<AudioClip>(MusicPath);
            int total = paths.Count + 1, done = 0;
            float started = Time.realtimeSinceStartup;
            yield return music;
            _musicClip = music.asset as AudioClip;
            StartMusic();
            SetLoadProgress(Mathf.Min(++done / (float)total, (Time.realtimeSinceStartup - started) / LoadMinSeconds));
            foreach (string path in paths)
            {
                yield return Resources.LoadAsync<Sprite>(path);
                SetLoadProgress(Mathf.Min(++done / (float)total, (Time.realtimeSinceStartup - started) / LoadMinSeconds));
            }
            while (Time.realtimeSinceStartup - started < LoadMinSeconds)
            {
                SetLoadProgress((Time.realtimeSinceStartup - started) / LoadMinSeconds);
                yield return null;
            }
            SetLoadProgress(1f);
            yield return null;
            if (_store.IntroSeen) { StopMusic(); _view = View.Menu; Render(); }
            else { _view = View.Intro; Render(); }
        }

        // ---- musique --------------------------------------------------------

        private void StartMusic()
        {
            if (_musicClip == null) return;
            if (_music == null)
            {
                _music = gameObject.AddComponent<AudioSource>();
                _music.playOnAwake = false;
                _music.spatialBlend = 0f;
            }
            _music.clip = _musicClip;
            _music.loop = false;
            _music.volume = MusicVolume * Levels.Music;
            _music.time = 0f;
            _music.Play();
        }

        private void StopMusic()
        {
            if (_music != null && _music.isPlaying) StartCoroutine(FadeOut(_music));
        }

        private static IEnumerator FadeOut(AudioSource source)
        {
            float from = source.volume, t = 0f;
            while (t < MusicFadeSeconds && source != null)
            {
                t += Time.unscaledDeltaTime;
                source.volume = Mathf.Lerp(from, 0f, t / MusicFadeSeconds);
                yield return null;
            }
            if (source != null) source.Stop();
        }

        // ---- BD d'intro -----------------------------------------------------

        private void OpenIntro()
        {
            _view = View.Intro;
            if (_musicClip == null) _musicClip = Resources.Load<AudioClip>(MusicPath);
            if (Application.isPlaying) StartMusic();
            Render();
        }

        /// <summary>Capture ou essai : ouvre la BD sur la case donnée (0 à 8), sans minuterie ni musique.</summary>
        public void ShowIntroPanel(int index)
        {
            _view = View.Intro;
            Render();
            if (_intro != null) _intro.Show(index);
        }

        private void FinishIntro()
        {
            _store.IntroSeen = true;
            StopMusic();
            _view = View.Menu;
            Render();
        }

        private void BuildIntro()
        {
            var root = Ui.Node(_overlay, "Intro");
            Ui.Stretch(root);
            var frame = Ui.Node(root, "Frame");
            Ui.Stretch(frame);
            frame.gameObject.AddComponent<RectMask2D>();
            var art = Ui.Cover(frame, Art.Intro(1), Color.white);
            var backdrop = Ui.Block(frame, "Backdrop", Color.black);
            Ui.Stretch(backdrop.rectTransform);
            backdrop.transform.SetAsFirstSibling();
            var tap = Ui.Node(root, "intro-next");
            Ui.Stretch(tap);
            var tapImage = tap.gameObject.AddComponent<Image>();
            tapImage.color = new Color(0f, 0f, 0f, 0f);
            var next = tap.gameObject.AddComponent<Button>();
            next.transition = Selectable.Transition.None;
            var cartouche = Ui.Node(root, "Cartouche");
            cartouche.anchorMin = cartouche.anchorMax = new Vector2(0.5f, 0f);
            cartouche.pivot = new Vector2(0.5f, 0f);
            cartouche.sizeDelta = new Vector2(338f * K, 104f * K);
            cartouche.anchoredPosition = new Vector2(0f, 70f * K);
            var paper = cartouche.gameObject.AddComponent<PaperGraphic>();
            paper.color = Cream;
            paper.raycastTarget = false;
            paper.Configure(true, true, 3f * K, 22f, 31);
            Ink(cartouche.gameObject, 1.6f, 0f);
            var caption = Txt(cartouche, IntroCaptions[0], 16f, Ui.Font, Pal.Ink, TextAnchor.MiddleCenter, 14f, 12f, 310f, 80f);
            caption.horizontalOverflow = HorizontalWrapMode.Wrap;
            var skip = MenuButton(root, "skip", "Skip", 296f, 14f, 78f, 40f, 14.4f, false, FinishIntro);
            var pick = MenuButton(root, "intro-pick", "Pick who plays", 0f, 0f, 220f, 52f, 16f, true, FinishIntro);
            var pr = (RectTransform)pick.transform;
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0f);
            pr.anchoredPosition = new Vector2(0f, 214f * K);
            pick.gameObject.SetActive(false);
            _intro = root.gameObject.AddComponent<IntroPlayer>();
            _intro.Init(art.rectTransform, caption, pick.gameObject, IntroCaptions, Art.Intro, FinishIntro);
            next.onClick.AddListener(_intro.Next);
            _intro.Show(0);
            skip.transform.SetAsLastSibling();
        }
    }

    /// <summary>Fait défiler les neuf cases : panoramique lent, six secondes par case, un appui passe à la suivante.</summary>
    public sealed class IntroPlayer : MonoBehaviour
    {
        public const float PanelSeconds = 6f;
        private const float ZoomStart = 1.06f, ZoomEnd = 1.14f, DriftShare = 0.9f;

        private RectTransform _art;
        private Image _image;
        private Text _caption;
        private GameObject _pick;
        private string[] _captions;
        private System.Func<int, Sprite> _sprites;
        private System.Action _finish;
        private int _index;
        private float _t0;
        private float _width;

        public int Index => _index;

        public void Init(RectTransform art, Text caption, GameObject pick, string[] captions, System.Func<int, Sprite> sprites, System.Action finish)
        {
            _art = art;
            _image = art.GetComponent<Image>();
            _caption = caption;
            _pick = pick;
            _captions = captions;
            _sprites = sprites;
            _finish = finish;
        }

        public void Show(int index)
        {
            _index = Mathf.Clamp(index, 0, _captions.Length - 1);
            _t0 = Time.unscaledTime;
            _image.sprite = _sprites(_index + 1);
            var fit = _art.GetComponent<AspectRatioFitter>();
            if (fit != null && _image.sprite != null) fit.aspectRatio = _image.sprite.rect.width / _image.sprite.rect.height;
            _caption.text = _captions[_index];
            _pick.SetActive(_index == _captions.Length - 1);
            Pan(0f);
        }

        public void Next()
        {
            if (_index >= _captions.Length - 1) { _finish(); return; }
            Show(_index + 1);
        }

        private void Update()
        {
            if (Motion.Reduced) return;
            float t = (Time.unscaledTime - _t0) / PanelSeconds;
            Pan(Mathf.Clamp01(t));
            if (t >= 1f && _index < _captions.Length - 1) Next();
        }

        private void Pan(float t)
        {
            if (Motion.Reduced) { _art.localScale = Vector3.one * ZoomStart; _art.anchoredPosition = Vector2.zero; return; }
            float scale = Mathf.Lerp(ZoomStart, ZoomEnd, t);
            float width = ((RectTransform)_art.parent).rect.width;
            float dir = _index % 2 == 0 ? 1f : -1f;
            _art.localScale = Vector3.one * scale;
            _art.anchoredPosition = new Vector2(dir * 0.5f * (scale - 1f) * width * DriftShare * (1f - 2f * t), 0f);
        }
    }
}
