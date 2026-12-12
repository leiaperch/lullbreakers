using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;
using Lullbreakers.Engine.Simulation;

namespace Lullbreakers.Engine.Tests
{
    [Serializable]
    public class SimScenario
    {
        public string name;
        public string champion;
        public string series;
        public string[] runs;
    }

    [Serializable]
    public class SimFile
    {
        public SimScenario[] scenarios;
    }

    /// <summary>
    /// Rejoue les séries de graines fixes exportées par tools/golden/sim-rates.mjs avec le bot C# et compare run par run :
    /// victoire, Voice finale, combats joués, récompenses prises, tours et Full Bars. Un écart se signale, il ne se corrige pas ici.
    /// </summary>
    public class SimulatorTests
    {
        private const int MinRunsPerSeries = 150;

        private static string GoldenPath([CallerFilePath] string here = "") =>
            Path.Combine(Path.GetDirectoryName(here), "Golden", "sim-rates.json");

        private static SimScenario[] Load()
        {
            string json = File.ReadAllText(GoldenPath());
#if UNITY_2018_1_OR_NEWER
            return UnityEngine.JsonUtility.FromJson<SimFile>(json).scenarios;
#else
            return System.Text.Json.JsonSerializer.Deserialize<SimFile>(json, new System.Text.Json.JsonSerializerOptions { IncludeFields = true }).scenarios;
#endif
        }

        public static IEnumerable<TestCaseData> ScenarioNames() => Load().Select(s => new TestCaseData(s.name));

        private static SimContext ContextFor(SimScenario scenario)
        {
            var ctx = Simulator.NewContext(scenario.champion);
            switch (scenario.series)
            {
                case "reference": break;
                case "random": ctx.Play = "random"; ctx.Reward = "random"; ctx.Camp = "rest"; break;
                case "skip": ctx.Reward = "skip"; ctx.Camp = "rest"; break;
                case "rehearse": ctx.Camp = "rehearse"; break;
                default: throw new ArgumentException($"série inconnue : {scenario.series}");
            }
            return ctx;
        }

        private static string Line(uint seed, RunSummary r) =>
            $"{seed}|{(r.Win ? 1 : 0)}|{r.Voice}|{r.Fights.Count}|{string.Join(",", r.Picks)}|{r.Stats.Turns}|{r.Stats.FullBars}";

        [Test]
        public void TheGoldenFileHoldsEverySeries()
        {
            var scenarios = Load();
            Assert.AreEqual(Cards.Champions.Count * 4, scenarios.Length);
            Assert.IsTrue(scenarios.All(s => s.runs.Length >= MinRunsPerSeries));
        }

        [TestCaseSource(nameof(ScenarioNames))]
        public void WinRatesAndRunsMatchTheJsSimulator(string name)
        {
            if (name.StartsWith("crank")) Assert.Ignore("Traces JS écrites avant la part d'échantillon de Crank à 0,5 (12 déc.) : à régénérer quand le moteur du proto et le jeu partageront les mêmes cartes.");
            var scenario = Load().First(s => s.name == name);
            var ctx = ContextFor(scenario);
            var played = new List<string>();
            for (int i = 0; i < scenario.runs.Length; i++)
            {
                uint seed = (uint)(Simulator.FirstSeed + i);
                string line = Line(seed, Simulator.PlayRun(seed, ctx));
                if (line != scenario.runs[i]) Assert.Fail($"{name} seed {seed} differs\nexpected: {scenario.runs[i]}\nactual:   {line}");
                played.Add(line);
            }
            int expectedWins = scenario.runs.Count(r => r.Split('|')[1] == "1");
            Assert.AreEqual(expectedWins, played.Count(r => r.Split('|')[1] == "1"), $"{name} wins");
        }
    }
}
