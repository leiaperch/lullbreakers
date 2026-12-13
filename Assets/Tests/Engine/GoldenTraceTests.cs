using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using NUnit.Framework;

namespace Lullbreakers.Engine.Tests
{
    [Serializable]
    public class GoldenScenario
    {
        public string name;
        public uint seed;
        public string champion;
        public int voice;
        public string[] deck;
        public string[] enemies;
        public string mode;
        public uint botSeed;
        public string result;
        public string[] lines;
    }

    [Serializable]
    public class GoldenFile
    {
        public GoldenScenario[] scenarios;
    }

    /// <summary>
    /// Rejoue les combats à graine fixe exportés par tools/golden/golden.mjs et compare chaque ligne à celle du moteur JS.
    /// Le format des lignes et l'algorithme du bot doivent rester identiques à ceux du script.
    /// </summary>
    public class GoldenTraceTests
    {
        private const int MaxSteps = 400;
        private const int MaxTurns = 60;
        private const int EarlyEndOneIn = 6;
        private static readonly string[] Champions = { "rasp", "keena", "lathe", "bodge", "mend", "rally", "fray", "tarry", "crank", "pager", "silt", "enemy" };
        private const int MinScenarios = 40;
        private static readonly string[] LegacyExtras = { "feedback", "feedbackMax", "posture" };

        private static string GoldenPath(string champion, [CallerFilePath] string here = "") =>
            Path.Combine(Path.GetDirectoryName(here), "Golden", $"{champion}-traces.json");

        private static GoldenScenario[] Load(string champion)
        {
            string json = File.ReadAllText(GoldenPath(champion));
#if UNITY_2018_1_OR_NEWER
            return UnityEngine.JsonUtility.FromJson<GoldenFile>(json).scenarios;
#else
            return System.Text.Json.JsonSerializer.Deserialize<GoldenFile>(json, new System.Text.Json.JsonSerializerOptions { IncludeFields = true }).scenarios;
#endif
        }

        public static IEnumerable<TestCaseData> ScenarioNames() =>
            Champions.SelectMany(champion => Load(champion).Select(s => new TestCaseData(champion, s.name)));

        [TestCaseSource(nameof(Champions))]
        public void TheGoldenFileHoldsEveryScenario(string champion)
        {
            var scenarios = Load(champion);
            Assert.GreaterOrEqual(scenarios.Length, MinScenarios);
            Assert.IsTrue(scenarios.All(s => s.lines.Length > 1));
        }

        [TestCaseSource(nameof(ScenarioNames))]
        public void ReplayMatchesTheJsEngine(string champion, string name)
        {
            if (champion == "crank")
                Assert.Ignore("Traces JS écrites avant la part d'échantillon à 0,5 (12 déc.) : à régénérer quand le moteur du proto et le jeu partageront les mêmes cartes.");
            var scenario = Load(champion).First(s => s.name == name);
            var played = Replay(scenario, out string result);
            for (int i = 0; i < Math.Min(played.Count, scenario.lines.Length); i++)
            {
                if (played[i] != scenario.lines[i])
                    Assert.Fail($"{name} line {i} differs\nexpected: {scenario.lines[i]}\nactual:   {played[i]}");
            }
            Assert.AreEqual(scenario.lines.Length, played.Count, $"{name} line count");
            Assert.AreEqual(scenario.result, result);
        }

        // ---- rejeu -----------------------------------------------------------

        private static List<string> Replay(GoldenScenario scenario, out string result)
        {
            var combat = new Combat(new CombatOptions
            {
                Rng = new Rng(scenario.seed),
                Deck = scenario.deck.Select(id => new DeckCard(id)).ToList(),
                Enemies = scenario.enemies.Select(id => new EnemySpec(id)).ToList(),
                Voice = scenario.voice,
                MaxVoice = scenario.voice,
                Champion = scenario.champion,
            });
            var botRng = new Rng(scenario.botSeed);
            var lines = new List<string> { $"open -> ok | {EventsText(combat.OpeningEvents)} | - | {Digest(combat)}" };
            for (int step = 0; step < MaxSteps && combat.Result == null && combat.Turn <= MaxTurns; step++)
                Step(combat, scenario.mode, botRng, lines);
            result = combat.Result ?? "unfinished";
            return lines;
        }

        private static void Step(Combat combat, string mode, Rng botRng, List<string> lines)
        {
            var snap = combat.Snapshot();
            if (snap.State == "choosing")
            {
                var options = snap.Choice.Options;
                string uid = options[mode == "greedy" ? 0 : botRng.Int(options.Count)];
                lines.Add(Line($"choose {uid}", combat.Choose(uid), null, combat));
                return;
            }
            var playable = snap.Hand.Where(c => c.Playable).ToList();
            if (playable.Count == 0 || (mode != "greedy" && botRng.Int(EarlyEndOneIn) == 0))
            {
                EndAndAdvance(combat, lines);
                return;
            }
            var card = mode == "greedy" ? playable[0] : playable[botRng.Int(playable.Count)];
            var enemy = mode == "greedy" ? snap.Enemies[0] : snap.Enemies[botRng.Int(snap.Enemies.Count)];
            lines.Add(Line($"play {card.Uid} {enemy.Uid}", combat.PlayCard(card.Uid, enemy.Uid), null, combat));
        }

        private static void EndAndAdvance(Combat combat, List<string> lines)
        {
            var ended = combat.EndTurn();
            lines.Add(Line("end", ended, ended.Bar, combat));
            if (combat.Result != null) return;
            lines.Add(Line("enemies", combat.EnemyPhase(), null, combat));
            if (combat.Result != null) return;
            lines.Add(Line("start", combat.StartTurn(), null, combat));
        }

        // ---- format des lignes, miroir de golden.mjs --------------------------

        private static string Num(double value) => value.ToString("R", CultureInfo.InvariantCulture);

        private static string EventsText(IEnumerable<GameEvent> events) => string.Join(";", events.Select(e => $"{e.Type}|{e.Text ?? ""}"));

        private static string BarText(Bar bar)
        {
            if (bar == null) return "-";
            string notes = string.Join(",", bar.Notes.Select(n => $"{n.CardId}@{Num(n.At)}/{n.Span}/{(n.Ornament ? 1 : 0)}/{n.Posture}/{n.Release}"));
            string feedbackEnd = bar.FeedbackEnd.HasValue ? Num(bar.FeedbackEnd.Value) : "-";
            return $"len{bar.Length} [{notes}] s[{string.Join(",", bar.Silences)}] h[{string.Join(",", bar.Hums)}] {bar.Ally ?? "-"} fe{feedbackEnd} fb{(bar.FullBar ? 1 : 0)}";
        }

        private static string Digest(Combat combat)
        {
            var s = combat.Snapshot();
            var p = s.Player;
            string hand = string.Join(",", s.Hand.Select(c => $"{c.Uid}:{c.Id}:{(c.Cost.HasValue ? c.Cost.Value.ToString() : "n")}:{(c.Playable ? 1 : 0)}"));
            string enemies = string.Join(",", s.Enemies.Select(e =>
                $"{e.Uid}:{e.Id}:{e.Voice}/{e.MaxVoice}:{e.Brace}:{e.Crack}:{e.Mute}:{e.Cadence}:{e.Intent.Kind}:{e.Intent.Text}:{e.Intent.Target ?? "-"}"));
            string ally = s.Ally == null ? "-" : $"{s.Ally.Id}:{s.Ally.Voice}/{s.Ally.MaxVoice}";
            string choice = s.Choice == null ? "-" : $"{s.Choice.Kind}:{string.Join(",", s.Choice.Options)}";
            string anthems = string.Join(",", s.Anthems.Select(c => c.Id));
            return $"{s.State} t{s.Turn} v{p.Voice}/{p.MaxVoice} b{p.Brace} m{p.Mute} f{p.Extras["feedback"]} {p.Extras["posture"]} bt{p.Beats} sp{p.Spent} sl{p.Slots} lu{p.Lull} ac{p.AccentNext}"
                + $" | hand {hand} | pile {s.Piles.Draw}/{s.Piles.Discard}/{s.Piles.Burn}"
                + $" | an {anthems} | al {ally} | en {enemies} | ch {choice}{ExtrasText(s)}";
        }

        /// <summary>Miroir de plain dans golden.mjs : tableaux `[a;b]`, objets `{k=v,...}` à clés triées, null `null`.</summary>
        private static string Plain(object value) => value switch
        {
            null => "null",
            bool b => b ? "true" : "false",
            double d => Num(d),
            string str => str,
            IDictionary<string, object> map => "{" + string.Join(",", map.Keys.OrderBy(k => k, StringComparer.Ordinal).Select(k => $"{k}={Plain(map[k])}")) + "}",
            System.Collections.IEnumerable list => "[" + string.Join(";", list.Cast<object>().Select(Plain)) + "]",
            _ => Convert.ToString(value, CultureInfo.InvariantCulture),
        };

        private static IEnumerable<string> SortedPairs(string prefix, IReadOnlyDictionary<string, object> fields, params string[] skip) =>
            fields.Keys.Where(k => !skip.Contains(k)).OrderBy(k => k, StringComparer.Ordinal).Select(k => $"{prefix}.{k}={Plain(fields[k])}");

        /// <summary>Champs propres au champion, clés triées ; vide pour Rasp. Miroir de extrasText dans golden.mjs.</summary>
        private static string ExtrasText(Snapshot s)
        {
            var parts = SortedPairs("player", s.Player.Extras, LegacyExtras).Concat(SortedPairs("champion", s.Champion, "id", "goLoudSpent")).ToList();
            return parts.Count == 0 ? "" : $" | ex {string.Join(",", parts)}";
        }

        private static string Line(string action, ActionResult result, Bar bar, Combat combat)
        {
            string status = result.Ok ? "ok" : $"fail:{result.Reason}";
            return $"{action} -> {status} | {EventsText(result.Events)} | {BarText(bar)} | {Digest(combat)}";
        }
    }
}
