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
    }

    public sealed class PlayerPrefsStore : ISaveStore
    {
        private const string SaveKey = "lullbreakers.save";
        private const string RunsKey = "lullbreakers.runs";
        private const string WinsKey = "lullbreakers.wins";

        public string Load() => PlayerPrefs.GetString(SaveKey, "");
        public void Save(string save) => PlayerPrefs.SetString(SaveKey, save);
        public void Clear() => PlayerPrefs.DeleteKey(SaveKey);
        public int Runs { get => PlayerPrefs.GetInt(RunsKey, 0); set => PlayerPrefs.SetInt(RunsKey, value); }
        public int Wins { get => PlayerPrefs.GetInt(WinsKey, 0); set => PlayerPrefs.SetInt(WinsKey, value); }
    }

    public sealed class MemoryStore : ISaveStore
    {
        private string _save = "";
        public string Load() => _save;
        public void Save(string save) => _save = save;
        public void Clear() => _save = "";
        public int Runs { get; set; }
        public int Wins { get; set; }
    }
}
