using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>Sections de la chanson de Mend et noms de leurs fichiers (proto : songNames.js, découpe `decouper_chanson.py`, prise S1).</summary>
    public static class SongNames
    {
        /// <summary>Sections dans l'ordre où le plan les liste : riffs, couplets et refrains pris à tour de rôle.</summary>
        public static readonly IReadOnlyList<string> Sections = new[]
        {
            "riff_1", "riff_2", "riff_3", "verse_1", "chorus_1", "chorus_2", "verse_2", "verse_3", "chorus_3", "chorus_4",
            "breakdown_1", "breakdown_2", "final_1", "final_2", "outro",
        };

        /// <summary>Première mesure de chaque section dans la prise, depuis son premier temps fort.</summary>
        public static readonly IReadOnlyDictionary<string, int> StartBar = new Dictionary<string, int>
        {
            ["riff_1"] = 0, ["riff_2"] = 4, ["riff_3"] = 6, ["verse_1"] = 11, ["chorus_1"] = 17, ["chorus_2"] = 21, ["verse_2"] = 30, ["verse_3"] = 44,
            ["chorus_3"] = 35, ["chorus_4"] = 39, ["breakdown_1"] = 25, ["breakdown_2"] = 47, ["final_1"] = 56, ["final_2"] = 52, ["outro"] = 56,
        };

        public const int SectionBars = 4;
        public const string FirstRiff = "riff_1";
        public const string VictorySection = "final_2";
        public const string Champion = "mend";
        /// <summary>Un Breakdown qui encaisse une Chain de cette longueur prend aussi la frontière suivante (proto : MEND_SURGE_CHAIN).</summary>
        public const int BigBreakdownChain = 3;
        private static readonly string[] Unplayed = { "final_1", "outro" };

        /// <summary>Nom du fichier de boucle (sous Resources/Loops, sans extension).</summary>
        public static string LoopName(string section) => "mend_song_" + section;

        /// <summary>Sections jouables : final_1 et outro ne sont jamais chargés (la prise les coupe à 8,5 s).</summary>
        public static IEnumerable<string> Playable() => Sections.Where(s => Array.IndexOf(Unplayed, s) < 0);
    }

    /// <summary>
    /// Plan pur de la chanson : à chaque frontière de 4 mesures, la section suivante se choisit sur les cartes jouées depuis la précédente
    /// (docs/chanson-mend.md). Aucun son ici.
    /// </summary>
    public sealed class SongPlan
    {
        private static readonly string[] Riffs = FamilyOf("riff");
        private static readonly string[] Verses = FamilyOf("verse");
        private static readonly string[] Choruses = FamilyOf("chorus");
        private static readonly string[] Breakdowns = { "breakdown_1", "breakdown_2" };

        private readonly Func<string, CardDef> _cards;
        private int _nextRiff, _nextVerse, _nextChorus;
        private string _family;
        private string _voice;
        private bool _breakdown, _big, _followUp;

        public SongPlan() : this(id => Cards.ById.TryGetValue(id, out var def) ? def : null) { }

        public SongPlan(Func<string, CardDef> cards)
        {
            _cards = cards;
            CurrentRiff = Riffs[0];
        }

        /// <summary>Dernier riff joué (riff_1 avant tout), remplaçant d'une section dont le fichier manque.</summary>
        public string CurrentRiff { get; private set; }

        private static string[] FamilyOf(string family) => SongNames.Sections.Where(s => s.StartsWith(family + "_", StringComparison.Ordinal)).ToArray();

        /// <summary>Une carte jouée : garde la voix de la dernière carte qui en a une, et si un Breakdown a été joué.</summary>
        public void PlayCard(string cardId)
        {
            var def = _cards(cardId);
            if (def == null) return;
            if (def.Breakdown) _breakdown = true;
            if (!string.IsNullOrEmpty(def.Voice)) _voice = def.Voice;
        }

        /// <summary>Un Breakdown qui encaisse une longue Chain prend aussi la frontière d'après.</summary>
        public void BigBreakdown()
        {
            _breakdown = true;
            _big = true;
        }

        /// <summary>Vrai quand <paramref name="next"/> suit directement <paramref name="prev"/> dans l'enregistrement.</summary>
        public bool IsJoined(string prev, string next) =>
            SongNames.StartBar.TryGetValue(prev, out int from) && SongNames.StartBar.TryGetValue(next, out int to) && to == from + SongNames.SectionBars;

        /// <summary>Section de la frontière qui vient ; les cartes jouées sont oubliées.</summary>
        public string Next()
        {
            string name = Choose();
            _voice = null;
            _breakdown = false;
            _big = false;
            return name;
        }

        public void Reset()
        {
            _nextRiff = _nextVerse = _nextChorus = 0;
            _family = null;
            CurrentRiff = Riffs[0];
            _voice = null;
            _breakdown = _big = _followUp = false;
        }

        private string Choose()
        {
            if (_followUp)
            {
                _followUp = false;
                return Enter("breakdown", Breakdowns[1]);
            }
            if (_breakdown)
            {
                _followUp = _big;
                return Enter("breakdown", Breakdowns[0]);
            }
            if (_voice == MendVoice.Scream) return Advance("verse");
            if (_voice == MendVoice.Clean) return Advance("chorus");
            if (_voice == MendVoice.Any) return Advance(_family == "verse" ? "verse" : "chorus");
            return Advance("riff");
        }

        private string Advance(string family)
        {
            string name;
            switch (family)
            {
                case "verse": name = Verses[_nextVerse]; _nextVerse = (_nextVerse + 1) % Verses.Length; break;
                case "chorus": name = Choruses[_nextChorus]; _nextChorus = (_nextChorus + 1) % Choruses.Length; break;
                default: name = Riffs[_nextRiff]; _nextRiff = (_nextRiff + 1) % Riffs.Length; CurrentRiff = name; break;
            }
            return Enter(family, name);
        }

        private string Enter(string family, string name)
        {
            _family = family;
            return name;
        }
    }
}
