using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Lullbreakers.Engine.Tests
{
    [Serializable]
    public class RunScenario
    {
        public string name;
        public uint seed;
        public string champion;
        public string mode;
        public uint botSeed;
        public int voice;
        public string result;
        public string[] lines;
    }

    [Serializable]
    public class RunGoldenFile
    {
        public RunScenario[] scenarios;
    }

    /// <summary>
    /// Rejoue les runs complètes exportées par tools/golden/golden-runs.mjs et compare chaque ligne à celle du moteur JS.
    /// Le bot (combat, récompense, feu de camp) et le format des lignes doivent rester identiques au script.
    /// </summary>
    public class RunGoldenTests
    {
        private const int MaxSteps = 400;
        private const int MaxTurns = 60;
        private const int EarlyEndOneIn = 6;
        private const int RewardSkipOneIn = 4;
        private const int BuyOneIn = 2;
        private const int PieceOneIn = 4;
        private const int PieceMinDeck = 7;
        private const int RestOneIn = 2;
        private const int MinScenarios = 72;

        private static string GoldenPath([CallerFilePath] string here = "") =>
            Path.Combine(Path.GetDirectoryName(here), "Golden", "run-traces.json");

        private static RunScenario[] Load()
        {
            string json = File.ReadAllText(GoldenPath());
#if UNITY_2018_1_OR_NEWER
            return UnityEngine.JsonUtility.FromJson<RunGoldenFile>(json).scenarios;
#else
            return System.Text.Json.JsonSerializer.Deserialize<RunGoldenFile>(json, new System.Text.Json.JsonSerializerOptions { IncludeFields = true }).scenarios;
#endif
        }

        public static IEnumerable<TestCaseData> ScenarioNames() => Load().Select(s => new TestCaseData(s.name));

        [Test]
        public void TheGoldenFileHoldsEveryRun()
        {
            var scenarios = Load();
            Assert.GreaterOrEqual(scenarios.Length, MinScenarios);
            Assert.IsTrue(scenarios.Any(s => s.result == "victory") && scenarios.Any(s => s.result == "defeat"));
        }

        [TestCaseSource(nameof(ScenarioNames))]
        public void ReplayMatchesTheJsEngine(string name)
        {
            if (name.StartsWith("crank")) Assert.Ignore("Traces JS écrites avant la part d'échantillon de Crank à 0,5 (12 déc.) : à régénérer quand le moteur du proto et le jeu partageront les mêmes cartes.");
            var scenario = Load().First(s => s.name == name);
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

        private static string Bool(bool value) => value ? "true" : "false";

        private static string DeckText(Run run) => string.Join(",", run.Deck.Select(c => $"{c.Uid}:{c.Id}"));

        private static List<string> Replay(RunScenario scenario, out string result)
        {
            var run = new Run(new RunOptions { Seed = scenario.seed, Champion = scenario.champion, StartVoice = scenario.voice });
            var botRng = new Rng(scenario.botSeed);
            var lines = new List<string> { $"encounters {string.Join(" / ", run.Encounters.Select(f => string.Join(",", f)))}" };
            bool finished = true;
            while (run.Stage != RunStage.End && finished)
            {
                if (run.Stage == RunStage.Combat) finished = PlayFight(run, scenario.mode, botRng, lines);
                else if (run.Stage == RunStage.Reward) PlayReward(run, botRng, lines);
                else if (run.Stage == RunStage.Shop) PlayShop(run, botRng, lines);
                else PlayCampfire(run, botRng, lines);
            }
            result = finished ? run.Result : "unfinished";
            lines.Add($"end {result} v{run.Voice} deck {DeckText(run)} smashed {string.Join(",", run.SmashedIds)} bars {run.BarCount}");
            lines.Add($"track {string.Join(",", run.Track.Select(t => $"{t.Fight}:{t.Kind}"))}");
            return lines;
        }

        private static bool PlayFight(Run run, string mode, Rng botRng, List<string> lines)
        {
            var combat = run.Combat;
            lines.Add($"fight {run.Fight} {string.Join(",", run.Encounters[run.Fight.Value])} v{run.Voice} deck {DeckText(run)}");
            lines.Add($"open -> {EventsText(combat.OpeningEvents)}");
            for (int step = 0; step < MaxSteps && combat.Result == null && combat.Turn <= MaxTurns; step++)
                Step(combat, mode, botRng, lines);
            if (combat.Result == null) return false;
            run.FinishCombat();
            lines.Add($"finish {combat.Result} v{run.Voice} stage {run.Stage} smashed {string.Join(",", run.SmashedIds)}");
            return true;
        }

        private static void PlayReward(Run run, Rng botRng, List<string> lines)
        {
            lines.Add($"rewards {string.Join(",", run.Rewards)}");
            int count = run.Rewards.Count;
            string cardId = null;
            if (botRng.Int(count + RewardSkipOneIn) < count) cardId = run.Rewards[botRng.Int(count)];
            lines.Add($"pick {cardId ?? "-"} -> {Bool(run.PickReward(cardId))}");
        }

        private static void PlayShop(Run run, Rng botRng, List<string> lines)
        {
            lines.Add($"shop gold {run.Gold} stock {string.Join(",", run.ShopStock.Select(s => $"{s.Id}:{s.Price}{(s.Ally ? ":ally" : "")}"))}");
            foreach (var item in run.ShopStock)
            {
                if (botRng.Int(BuyOneIn) == 0) lines.Add($"buy {item.Id} -> {Bool(run.Buy(item.Id))} gold {run.Gold}");
            }
            if (run.Deck.Count >= PieceMinDeck && botRng.Int(PieceOneIn) == 0)
            {
                string uid = run.Deck[botRng.Int(run.Deck.Count)].Uid;
                lines.Add($"piece {uid} -> {Bool(run.SellPiece(uid))} gold {run.Gold} deck {run.Deck.Count}");
            }
            lines.Add($"leaveShop -> {Bool(run.LeaveShop())}");
        }

        private static void PlayCampfire(Run run, Rng botRng, List<string> lines)
        {
            if (botRng.Int(RestOneIn) == 0) lines.Add($"rest -> {Bool(run.Rest())} v{run.Voice}");
            else
            {
                string uid = run.Deck[botRng.Int(run.Deck.Count)].Uid;
                lines.Add($"rehearse {uid} -> {Bool(run.Rehearse(uid))} deck {run.Deck.Count}");
            }
            lines.Add($"leave -> {Bool(run.LeaveCampfire())}");
        }

        private static void Step(Combat combat, string mode, Rng botRng, List<string> lines)
        {
            var snap = combat.Snapshot();
            if (snap.State == "choosing")
            {
                var options = snap.Choice.Options;
                string uid = options[mode == "greedy" ? 0 : botRng.Int(options.Count)];
                lines.Add(Brief($"choose {uid}", combat.Choose(uid), combat));
                return;
            }
            var playable = snap.Hand.Where(c => c.Playable).ToList();
            if (playable.Count == 0 || (mode != "greedy" && botRng.Int(EarlyEndOneIn) == 0))
            {
                lines.Add(Brief("end", combat.EndTurn(), combat));
                if (combat.Result != null) return;
                lines.Add(Brief("enemies", combat.EnemyPhase(), combat));
                if (combat.Result != null) return;
                lines.Add(Brief("start", combat.StartTurn(), combat));
                return;
            }
            var card = mode == "greedy" ? playable[0] : playable[botRng.Int(playable.Count)];
            var enemy = mode == "greedy" ? snap.Enemies[0] : snap.Enemies[botRng.Int(snap.Enemies.Count)];
            lines.Add(Brief($"play {card.Uid} {enemy.Uid}", combat.PlayCard(card.Uid, enemy.Uid), combat));
        }

        private static string EventsText(IEnumerable<GameEvent> events) => string.Join(";", events.Select(e => $"{e.Type}|{e.Text ?? ""}"));

        private static string Brief(string action, ActionResult result, Combat combat)
        {
            string status = result.Ok ? "ok" : $"fail:{result.Reason}";
            return $"{action} -> {status} | {EventsText(result.Events)} | {combat.State} t{combat.Turn} v{combat.Voice}";
        }
    }
}
