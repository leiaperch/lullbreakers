using UnityEngine;

namespace Lullbreakers.Game
{
    /// <summary>Où la partie en cours et les compteurs sont gardés entre deux ouvertures de l'appli.</summary>
    public interface ISaveStore
    {
        string Load();
        void Save(string save);
        void Clear();
        int Runs { get; set; }
        int Wins { get; set; }
        bool IntroSeen { get; set; }
        /// <summary>Faux par défaut : le son est allumé au premier lancement.</summary>
        bool SoundOff { get; set; }
        string LastChampion { get; set; }
        /// <summary>Le compte (cassettes, XP, Setlist, champions ouverts) en JSON ; vide tant que rien n'est enregistré.</summary>
        string ProfileJson { get; set; }
        /// <summary>Volume de la musique, de 0 à 1 (1 par défaut).</summary>
        float MusicVolume { get; set; }
        /// <summary>Volume des effets, de 0 à 1 (1 par défaut).</summary>
        float EffectsVolume { get; set; }
        float VoiceVolume { get; set; }
        /// <summary>Vrai par défaut.</summary>
        bool Vibration { get; set; }
        /// <summary>Réduire les animations, en plus du réglage du système.</summary>
        bool ReduceMotion { get; set; }
    }

    public sealed class PlayerPrefsStore : ISaveStore
    {
        private const string SaveKey = "lullbreakers.save";
        private const string RunsKey = "lullbreakers.runs";
        private const string WinsKey = "lullbreakers.wins";
        private const string IntroKey = "lullbreakers.intro";
        private const string SoundKey = "lullbreakers.soundoff";
        private const string LastChampionKey = "lullbreakers.last";
        private const string ProfileKey = "lullbreakers.profile.v1";
        private const string MusicKey = "lullbreakers.music";
        private const string EffectsKey = "lullbreakers.effects";
        private const string VoiceKey = "lullbreakers.voice";
        private const string VibrationOffKey = "lullbreakers.vibrationoff";
        private const string ReduceMotionKey = "lullbreakers.reducemotion";

        public string Load() => PlayerPrefs.GetString(SaveKey, "");
        public void Save(string save) => PlayerPrefs.SetString(SaveKey, save);
        public void Clear() => PlayerPrefs.DeleteKey(SaveKey);
        public int Runs { get => PlayerPrefs.GetInt(RunsKey, 0); set => PlayerPrefs.SetInt(RunsKey, value); }
        public int Wins { get => PlayerPrefs.GetInt(WinsKey, 0); set => PlayerPrefs.SetInt(WinsKey, value); }
        public bool IntroSeen { get => PlayerPrefs.GetInt(IntroKey, 0) == 1; set => PlayerPrefs.SetInt(IntroKey, value ? 1 : 0); }
        public bool SoundOff { get => PlayerPrefs.GetInt(SoundKey, 0) == 1; set => PlayerPrefs.SetInt(SoundKey, value ? 1 : 0); }
        public string LastChampion { get => PlayerPrefs.GetString(LastChampionKey, ""); set => PlayerPrefs.SetString(LastChampionKey, value); }
        public string ProfileJson { get => PlayerPrefs.GetString(ProfileKey, ""); set => PlayerPrefs.SetString(ProfileKey, value); }
        public float MusicVolume { get => PlayerPrefs.GetFloat(MusicKey, 1f); set => PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value)); }
        public float EffectsVolume { get => PlayerPrefs.GetFloat(EffectsKey, 1f); set => PlayerPrefs.SetFloat(EffectsKey, Mathf.Clamp01(value)); }
        public float VoiceVolume { get => PlayerPrefs.GetFloat(VoiceKey, 1f); set => PlayerPrefs.SetFloat(VoiceKey, Mathf.Clamp01(value)); }
        public bool Vibration { get => PlayerPrefs.GetInt(VibrationOffKey, 0) == 0; set => PlayerPrefs.SetInt(VibrationOffKey, value ? 0 : 1); }
        public bool ReduceMotion { get => PlayerPrefs.GetInt(ReduceMotionKey, 0) == 1; set => PlayerPrefs.SetInt(ReduceMotionKey, value ? 1 : 0); }
    }

    public sealed class MemoryStore : ISaveStore
    {
        private string _save = "";
        public string Load() => _save;
        public void Save(string save) => _save = save;
        public void Clear() => _save = "";
        public int Runs { get; set; }
        public int Wins { get; set; }
        public bool IntroSeen { get; set; }
        public bool SoundOff { get; set; }
        public string LastChampion { get; set; } = "";
        public string ProfileJson { get; set; } = "";
        private float _music = 1f, _effects = 1f, _voice = 1f;
        public float MusicVolume { get => _music; set => _music = Mathf.Clamp01(value); }
        public float EffectsVolume { get => _effects; set => _effects = Mathf.Clamp01(value); }
        public float VoiceVolume { get => _voice; set => _voice = Mathf.Clamp01(value); }
        public bool Vibration { get; set; } = true;
        public bool ReduceMotion { get; set; }
    }
}
