using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>
    /// Plan pur du groupe en direct : noms des fichiers de boucles, arrangement sur 16 mesures et couches qui jouent pendant un tour.
    /// Aucun son ici ; le lecteur Unity (BandPlayer) lit ce plan. Les mesures et les temps se comptent à partir de 1, sur la grille à 96 BPM.
    /// </summary>
    public static class BandGrid
    {
        public const double Bpm = 96.0;
        public const double BeatSeconds = 60.0 / Bpm;
        public const int BeatsPerBar = 4;
        public const double BarSeconds = BeatsPerBar * BeatSeconds;
        public const int CycleBars = 16;
        /// <summary>Un fichier de boucle dure 2 ou 4 mesures : il est de retour sur son premier temps à chaque début de tranche.</summary>
        public const int SpanBars = 4;
        public const int RiseBar = 12;
        public const int DropBar = 16;
        public const int CutFirstBeat = 3;
        private const int SparseFirstBar = 9;
        private const int SparseLastBar = 12;
        private static readonly int[] CutBars = { 8, 16 };
        private static readonly string[] VariantBySpan = { "a", "b", "a", "c" };

        public static int BarInCycle(int bar) => (((bar - 1) % CycleBars) + CycleBars) % CycleBars + 1;

        /// <summary>Variante jouée à une mesure : 1-4 A, 5-8 B, 9-12 A, 13-16 C.</summary>
        public static string VariantAt(int bar) => VariantBySpan[(BarInCycle(bar) - 1) / SpanBars];

        /// <summary>Première mesure après <paramref name="bar"/> qui peut changer de variante.</summary>
        public static int NextSpanBar(int bar) => ((bar - 1) / SpanBars + 1) * SpanBars + 1;

        public static bool IsCut(int bar, int beat) => Array.IndexOf(CutBars, BarInCycle(bar)) >= 0 && beat >= CutFirstBeat;

        public static bool DrumsOut(int bar)
        {
            int inCycle = BarInCycle(bar);
            return inCycle >= SparseFirstBar && inCycle <= SparseLastBar;
        }

        /// <summary>One-shot qui mène hors de la mesure : "drop" quand la section C se termine, "rise" à la mesure 12 quand la suivante est C, sinon null.</summary>
        public static string TransitionAt(int bar)
        {
            string current = VariantAt(bar);
            string next = VariantAt(bar + 1);
            if (current == "c" && next != "c") return "drop";
            if (current != "c" && next == "c" && BarInCycle(bar) == RiseBar) return "rise";
            return null;
        }

        /// <summary>La coupure de la mesure 16 laisse la place au drop.</summary>
        public static bool CutActive(int bar, int beat, bool hasDrop)
        {
            if (!IsCut(bar, beat)) return false;
            return !(BarInCycle(bar) == DropBar && hasDrop && TransitionAt(bar) == "drop");
        }

        public static double BarStart(int bar, double gridStart) => gridStart + (bar - 1) * BarSeconds;

        /// <summary>Mesure et temps (à partir de 1) de l'instant <paramref name="t"/> ; avant la grille, mesure 1 temps 1.</summary>
        public static (int bar, int beat) Position(double t, double gridStart)
        {
            const double epsilon = 1e-6;
            long beats = (long)Math.Max(0.0, Math.Floor((t - gridStart) / BeatSeconds + epsilon));
            return ((int)(beats / BeatsPerBar) + 1, (int)(beats % BeatsPerBar) + 1);
        }

        /// <summary>Premier temps de la grille à l'instant donné ou après.</summary>
        public static double NextBeat(double t, double gridStart)
        {
            double beats = (t - gridStart) / BeatSeconds;
            if (beats <= 1e-6) return gridStart;
            return gridStart + Math.Ceiling(beats - 1e-6) * BeatSeconds;
        }
    }

    /// <summary>Noms des fichiers de boucles d'un champion (sous Resources/Loops, sans extension).</summary>
    public static class BandNames
    {
        public const string Rasp = "rasp";
        private static readonly string[] Types = { "attack", "guard", "trick", "anthem" };

        private static readonly Dictionary<string, (string prefix, Dictionary<string, string> allies)> Single = new Dictionary<string, (string, Dictionary<string, string>)>
        {
            ["keena"] = ("keena_", new Dictionary<string, string> { ["sorrel"] = "sorrel", ["nuala"] = "nuala" }),
            ["lathe"] = ("lathe_", new Dictionary<string, string> { ["fen"] = "fen", ["dorsey"] = "dorsey" }),
            ["rally"] = ("rally_", new Dictionary<string, string> { ["tamsin"] = "tamsin", ["hollis"] = "hollis" }),
            ["bodge"] = ("bodge_", new Dictionary<string, string> { ["rattle"] = "rattle", ["oldGasket"] = "gasket" }),
            ["mend"] = ("mend_", new Dictionary<string, string> { ["ottilie"] = "ottilie", ["brask"] = "brask" }),
            ["fray"] = ("fray_", new Dictionary<string, string> { ["kitDrummer"] = "kit", ["moth"] = "moth" }),
            ["tarry"] = ("tarry_", new Dictionary<string, string> { ["ebbe"] = "ebbe", ["wenna"] = "wenna" }),
            ["crank"] = ("crank_", new Dictionary<string, string> { ["nib"] = "nib", ["hobbDriver"] = "hobb" }),
            ["pager"] = ("pager_", new Dictionary<string, string> { ["shunt"] = "shunt", ["lag"] = "lag" }),
            ["silt"] = ("silt_", new Dictionary<string, string>()),
        };

        public static string Layer(string champion, string type, bool loud = false) =>
            Single.TryGetValue(champion, out var s) ? s.prefix + type : $"{type}_{(loud ? "loud" : "quiet")}";

        /// <summary>Couche d'allié d'une carte, ou null si la carte n'en a pas.</summary>
        public static string Ally(string champion, string cardId)
        {
            if (cardId == null) return null;
            if (Single.TryGetValue(champion, out var s)) return s.allies.TryGetValue(cardId, out var suffix) ? s.prefix + suffix : null;
            return cardId == "gravy" || cardId == "nightjar" ? cardId : null;
        }

        /// <summary>Type de couche d'un nom : attack_quiet et keena_attack donnent attack ; une couche d'allié est son propre type.</summary>
        public static string TypeOf(string layer)
        {
            var parts = layer.Split('_');
            bool single = Single.Values.Any(s => layer.StartsWith(s.prefix, StringComparison.Ordinal));
            return single ? parts[1] : parts[0];
        }

        /// <summary>Fichiers de la variante A que le champion joue en direct.</summary>
        public static IReadOnlyList<string> Base(string champion)
        {
            var names = Types.Select(t => Layer(champion, t)).ToList();
            if (Single.TryGetValue(champion, out var s)) names.AddRange(s.allies.Values.Select(v => s.prefix + v));
            else
            {
                names.AddRange(Types.Select(t => Layer(champion, t, true)));
                names.Add("gravy");
                names.Add("nightjar");
            }
            return names;
        }

        public static string Variant(string name, string variant) => variant == "a" ? name : $"{name}_{variant}";
        public static string Fill(string champion) => $"{champion}_fill";
        public static string Crash(string champion) => $"{champion}_fill_crash";
        public static string Rise(string champion) => $"{champion}_rise";
        public static string Drop(string champion) => $"{champion}_drop";

        /// <summary>Champions dont le fill, la montée et la chute portent leur batterie : la couche Attack de base s'efface pendant.</summary>
        public static bool OneShotDrums(string champion) => Array.IndexOf(DrumOneShotChampions, champion) >= 0;

        private static readonly string[] DrumOneShotChampions = { "keena", "lathe", "rally", "mend", "fray", "tarry", "crank", "pager", "silt" };
    }

    /// <summary>Couches du groupe pendant un tour du joueur et leur gain.</summary>
    public sealed class LivePlan
    {
        public const double LoudGain = 1.4125375446227544; // +3 dB
        public const double GravyGain = 0.8710; // -1,2 dB
        public const double SocleGain = 0.5011872336272722; // -6 dB
        private readonly string _champion;
        private readonly Dictionary<string, bool> _played = new Dictionary<string, bool>();
        private string _ally;

        public LivePlan(string champion) { _champion = champion; }

        public readonly struct Target
        {
            public readonly string Name;
            public readonly double Gain;
            public Target(string name, double gain) { Name = name; Gain = gain; }
        }

        public void ResetTurn(string allyCardId)
        {
            _ally = BandNames.Ally(_champion, allyCardId);
            _played.Clear();
        }

        /// <summary>Note une carte jouée. Les types Status et inconnus ne changent rien.</summary>
        public void PlayCard(CardType type, bool loud, string cardId)
        {
            if (type == CardType.Ally)
            {
                _ally = BandNames.Ally(_champion, cardId) ?? _ally;
                return;
            }
            string prefix = PrefixOf(type);
            if (prefix == null) return;
            _played[prefix] = (_played.TryGetValue(prefix, out bool before) && before) || loud;
        }

        private static string PrefixOf(CardType type)
        {
            switch (type)
            {
                case CardType.Attack: return "attack";
                case CardType.Guard: return "guard";
                case CardType.Trick: return "trick";
                case CardType.Anthem: return "anthem";
                default: return null;
            }
        }

        public static double LayerGain(string name)
        {
            if (name == "gravy") return GravyGain;
            return name.EndsWith("_loud", StringComparison.Ordinal) ? LoudGain : 1.0;
        }

        public static double Scale(int count) => 1.0 / Math.Sqrt(Math.Max(1, count));

        /// <summary>Couches à jouer. En <paramref name="sparse"/>, la couche Attack de base se tait tant qu'aucune carte Attack n'est jouée.</summary>
        public List<Target> Targets(bool sparse = false)
        {
            double scale = Scale(_played.Count + (_ally != null ? 1 : 0));
            var layers = new List<Target>();
            foreach (var prefix in new[] { "attack", "guard", "trick", "anthem" })
            {
                if (_played.TryGetValue(prefix, out bool loud))
                {
                    string name = BandNames.Layer(_champion, prefix, loud);
                    layers.Add(new Target(name, LayerGain(name) * scale));
                }
                else if ((prefix == "attack" || prefix == "guard") && !(sparse && prefix == "attack"))
                {
                    layers.Add(new Target(BandNames.Layer(_champion, prefix), SocleGain));
                }
            }
            if (_ally != null) layers.Add(new Target(_ally, LayerGain(_ally) * scale));
            return layers;
        }
    }
}
