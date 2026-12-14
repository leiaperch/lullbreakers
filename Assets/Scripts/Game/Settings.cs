using System;
using UnityEngine;
using UnityEngine.UI;

namespace Lullbreakers.Game
{
    /// <summary>Réglages appliqués tout de suite : lus par BandPlayer, SelectSfx, la musique d'intro et Motion.</summary>
    public static class Levels
    {
        public static float Music = 1f;
        public static float Effects = 1f;
        public static float Voice = 1f;
        public static bool Vibration = true;
        public static bool ReduceMotion;

        public static void Apply(ISaveStore store)
        {
            Music = store.MusicVolume;
            Effects = store.EffectsVolume;
            Voice = store.VoiceVolume;
            Vibration = store.Vibration;
            ReduceMotion = store.ReduceMotion;
        }
    }

    /// <summary>Vibration courte aux moments forts, coupée par le réglage.</summary>
    public static class Haptics
    {
        /// <summary>Nombre d'impulsions demandées (les tests le lisent, l'éditeur ne vibre pas).</summary>
        public static int Pulses;

        public static void Pulse()
        {
            if (!Levels.Vibration) return;
            Pulses++;
#if UNITY_ANDROID && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }

    public sealed partial class GameApp
    {
        private const string OverlaySettings = "settings";
        private const float SettingsRow = 44f;
        private const float ToggleWidth = 80f;
        private const float RowGap = 10f;
        private const float NameMinWidth = 104f;
        private const float ValueWidth = 48f;
        private const float ControlGap = 12f;
        private const float MaskBleed = 8f;
        private string _settingsNote;
        private bool _eraseArmed;
        private bool _debugMenuForTest;

        /// <summary>Menu de test (pub récompensée) : visible en build de développement seulement.</summary>
        public bool DebugMenuVisible => Debug.isDebugBuild || _debugMenuForTest;

        public void OpenSettings()
        {
            _eraseArmed = false;
            _settingsNote = null;
            OpenOverlay(OverlaySettings);
        }

        /// <summary>Test seulement : montre le menu de test comme en build de développement.</summary>
        public void ShowDebugMenuForTest() => _debugMenuForTest = true;

        /// <summary>Page de la politique de confidentialité de l'application.</summary>
        public const string PrivacyPolicyUrl = "https://lullbreaker.com/legal/#app";

        private void SettingsOverlay()
        {
            var window = Window("Settings");
            var list = Ui.Scroll(window, "Items", true, RowGap * K, 0);
            Ui.Size(list.parent.parent, flexH: 1f);
            float bleed = -MaskBleed * K;
            list.parent.GetComponent<RectMask2D>().padding = new Vector4(bleed, 0f, bleed, bleed);
            if (!string.IsNullOrEmpty(_settingsNote))
            {
                var note = Ui.Label(list, _settingsNote, Ui.Small, Pal.AccentInk, TextAnchor.MiddleLeft, FontStyle.Bold);
                note.name = "note";
            }
            ToggleRow(list, "sound", "Sound", _sound, () =>
            {
                _sound = !_sound;
                _store.SoundOff = !_sound;
                AudioListener.volume = _sound ? 1f : 0f;
            });
            SliderRow(list, "music", "Music", _store.MusicVolume, v => { _store.MusicVolume = v; Levels.Music = v; if (_music != null) _music.volume = MusicVolume * v; });
            SliderRow(list, "effects", "Effects", _store.EffectsVolume, v => { _store.EffectsVolume = v; Levels.Effects = v; });
            SliderRow(list, "voice", "Voice", _store.VoiceVolume, v => { _store.VoiceVolume = v; Levels.Voice = v; });
            ToggleRow(list, "vibration", "Vibration", _store.Vibration, () => { _store.Vibration = !_store.Vibration; Levels.Vibration = _store.Vibration; });
            ToggleRow(list, "reduce-motion", "Reduce animations", _store.ReduceMotion, () => { _store.ReduceMotion = !_store.ReduceMotion; Levels.ReduceMotion = _store.ReduceMotion; });
            ActionButton(list, "privacy", "Privacy options", () => GameServices.Consent.ShowPrivacyOptions(error => Note(error ?? "Privacy choices saved.")));
            ActionButton(list, "privacy-policy", "Privacy policy", () => Application.OpenURL(PrivacyPolicyUrl));
            ActionButton(list, "restore", "Restore purchases", () => GameServices.Purchases.Restore((count, error) => Note(error ?? (count == 0 ? "No purchase to restore." : $"{count} purchase(s) restored."))));
            EraseRows(list);
            if (DebugMenuVisible) DebugRows(list);
            var credits = Ui.Label(list, "Credits: placeholder, to be written.", Ui.Small, Pal.Ink, TextAnchor.MiddleLeft);
            credits.name = "credits";
            var version = Ui.Label(list, BuildLabel, Ui.Small, Pal.Ink, TextAnchor.MiddleLeft);
            version.name = "version";
            CloseButton(window);
        }

        private void Note(string text)
        {
            _settingsNote = text;
            Render();
        }

        private RectTransform LabeledRow(Transform parent, string name, string label)
        {
            var row = Ui.Row(parent, name + "-row", ControlGap * K, 0);
            Ui.Size(row, h: SettingsRow * K, flexH: 0f);
            var text = Ui.Label(row, label, Mathf.RoundToInt(HelpTextPx * K), Pal.Ink, TextAnchor.MiddleLeft);
            var width = text.gameObject.GetComponent<LayoutElement>() ?? text.gameObject.AddComponent<LayoutElement>();
            width.minWidth = NameMinWidth * K;
            width.flexibleWidth = 0f;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            return row;
        }

        private void ToggleRow(Transform parent, string name, string label, bool on, Action flip)
        {
            var row = LabeledRow(parent, name, label);
            var button = HelpButton(row, name, on ? "On" : "Off", () => { flip(); Render(); }, ToggleWidth, on);
            Ui.Size((RectTransform)button.transform.parent, w: ToggleWidth * K, flexW: 0f);
        }

        private void ActionButton(Transform parent, string name, string text, Action click)
        {
            var button = HelpButton(parent, name, text, click, 0f, false);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        /// <summary>Curseur de 0 à 1 : la valeur s'applique pendant le glissé, sans reconstruire l'écran.</summary>
        private Slider SliderRow(Transform parent, string name, string label, float value, Action<float> changed)
        {
            var row = LabeledRow(parent, name, label);
            var node = Ui.Node(row, name);
            Ui.Size(node, h: SettingsRow * K, flexW: 1f);
            var hit = node.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var track = Ui.Node(node, "Track");
            track.anchorMin = new Vector2(0f, 0.5f);
            track.anchorMax = new Vector2(1f, 0.5f);
            track.sizeDelta = new Vector2(0f, 18f);
            track.gameObject.AddComponent<Image>().color = Pal.Ink;
            var fillArea = Ui.Node(node, "Fill Area");
            fillArea.anchorMin = new Vector2(0f, 0.5f);
            fillArea.anchorMax = new Vector2(1f, 0.5f);
            fillArea.sizeDelta = new Vector2(-40f, 18f);
            var fill = Ui.Node(fillArea, "Fill");
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = Vector2.one;
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            fill.gameObject.AddComponent<Image>().color = Pal.Accent;
            var handleArea = Ui.Node(node, "Handle Slide Area");
            handleArea.anchorMin = new Vector2(0f, 0.5f);
            handleArea.anchorMax = new Vector2(1f, 0.5f);
            handleArea.pivot = new Vector2(0.5f, 0.5f);
            handleArea.anchoredPosition = Vector2.zero;
            handleArea.sizeDelta = new Vector2(-40f, 84f);
            var handle = Ui.Node(handleArea, "Handle");
            handle.anchorMin = handle.anchorMax = new Vector2(0f, 0.5f);
            handle.pivot = new Vector2(0.5f, 0.5f);
            handle.sizeDelta = new Vector2(44f, 0f);
            handle.anchoredPosition = Vector2.zero;
            var handleImage = handle.gameObject.AddComponent<Image>();
            handleImage.color = Pal.Paper;
            Ui.Hard(handle.gameObject, 3f, 0f);
            var slider = node.gameObject.AddComponent<Slider>();
            slider.fillRect = fill;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.direction = Slider.Direction.LeftToRight;
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;
            var percent = Ui.Label(row, Mathf.RoundToInt(value * 100f) + "%", Mathf.RoundToInt(HelpTextPx * K), Pal.Ink, TextAnchor.MiddleRight);
            percent.name = name + "-value";
            Ui.Size(percent, w: ValueWidth * K, flexW: 0f);
            slider.onValueChanged.AddListener(v => { percent.text = Mathf.RoundToInt(v * 100f) + "%"; changed(v); });
            return slider;
        }

        private void EraseRows(Transform list)
        {
            if (!_eraseArmed)
            {
                ActionButton(list, "erase", "Erase progress", () => { _eraseArmed = true; Render(); });
                return;
            }
            var warn = Ui.Label(list, "This deletes your run, your wins and your stats. It cannot be undone.", Ui.Small, Pal.Danger, TextAnchor.MiddleLeft, FontStyle.Bold);
            warn.name = "erase-warning";
            var confirm = Ui.Button(list, "erase-confirm", "Yes, erase everything", EraseProgress, primary: true, size: Ui.Small, height: SettingsRow * K);
            Ui.Size(confirm, flexW: 1f);
            ActionButton(list, "erase-cancel", "Keep my progress", () => { _eraseArmed = false; Render(); });
        }

        /// <summary>Efface la partie en cours et les compteurs ; les réglages restent.</summary>
        private void EraseProgress()
        {
            _store.Clear();
            _store.Runs = 0;
            _store.Wins = 0;
            _store.LastChampion = "";
            _eraseArmed = false;
            _champion = DefaultChampion;
            ToMenu();
        }

        private void DebugRows(Transform list)
        {
            var title = Ui.Label(list, "Debug (development build)", Ui.Small, Pal.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            title.name = "debug-title";
            ActionButton(list, "watch-ad", "Watch ad (test)", WatchTestAd);
            ActionButton(list, "win-cosmetics", "Win every poster and card back", WinAllCosmetics);
        }

        private void WinAllCosmetics()
        {
            Mutate(Lullbreakers.Engine.ProfileRules.WinAllCosmetics);
            Note("Every alternate poster and card back is won.");
        }

        private void WatchTestAd()
        {
            var ads = GameServices.Ads;
            if (ads.IsLoaded) { ShowTestAd(); return; }
            ads.Load(loaded =>
            {
                if (loaded) ShowTestAd();
                else Note("Ad not available.");
            });
        }

        private void ShowTestAd() => GameServices.Ads.ShowRewarded(() => Note("Ad watched: reward granted (test)."), error => Note("Ad failed: " + error));
    }
}
