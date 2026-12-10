using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Lullbreakers.Engine.Simulation;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Relevé de la run complète (MapConfig.Playable) par champion : victoire, quartiers franchis, morts par ennemi, tours contre The Lull. Lancé à la main, il écrit simulation-ennemis.md.</summary>
    public class MapEnemyReport
    {
        private const int Runs = 300;
        private static readonly string[] Struggling = { "fray", "mend", "pager", "crank" };
        private const int TopDeaths = 3;
        private static readonly string[] Champions = { "rasp", "keena", "lathe", "bodge", "rally", "mend", "fray", "tarry", "crank", "pager" };

        [Test, Explicit("Relevé de simulation, plusieurs minutes")]
        public void WriteTheReport()
        {
            var policy = new MapBotPolicy { Config = MapConfig.Playable() };
            var sb = new StringBuilder();
            sb.AppendLine($"# Run complète, {Runs} runs par champion (MapConfig.Playable)\n");
            sb.AppendLine("| Champion | Victoires | Quartier 1 franchi | Quartier 2 franchi | Combats contre The Lull | Tours moyens contre The Lull |");
            sb.AppendLine("|---|---|---|---|---|---|");
            var deaths = new Dictionary<string, int>();
            var all = new List<MapRunSummary>();
            var perChampion = new Dictionary<string, List<MapRunSummary>>();
            foreach (var champion in Champions)
            {
                var runs = MapSimulator.Series(Simulator.NewContext(champion), Runs, policy);
                all.AddRange(runs);
                perChampion[champion] = runs;
                var lull = runs.Where(r => r.Win || r.DefeatEnemies == "The Lull").Select(r => r.Fights.Last().Turns).ToList();
                sb.AppendLine($"| {champion} | {Pct(runs.Count(r => r.Win), Runs)} | {Pct(runs.Count(r => r.Win || r.District > 1), Runs)} | {Pct(runs.Count(r => r.Win || r.District > 2), Runs)} | {lull.Count} | {(lull.Count == 0 ? "-" : lull.Average().ToString("0.0"))} |");
                foreach (var lost in runs.Where(r => !r.Win))
                {
                    deaths.TryGetValue(lost.DefeatEnemies, out int n);
                    deaths[lost.DefeatEnemies] = n + 1;
                }
            }
            sb.AppendLine($"\nTous champions : {Pct(all.Count(r => r.Win), all.Count)} de victoires sur {all.Count} runs.\n");
            sb.AppendLine("## Morts par ennemi (tous champions)\n");
            foreach (var d in deaths.OrderByDescending(d => d.Value)) sb.AppendLine($"- {d.Key} : {d.Value}");
            sb.AppendLine($"\n## Les {TopDeaths} rencontres les plus meurtrières, champions en difficulté\n");
            foreach (var champion in Struggling)
            {
                var top = perChampion[champion].Where(r => !r.Win).GroupBy(r => r.DefeatEnemies).OrderByDescending(g => g.Count()).Take(TopDeaths);
                sb.AppendLine($"- {champion} : " + string.Join(" ; ", top.Select(g => $"{g.Key} ({g.Count()} morts, quartier {g.First().District})")));
            }
            File.WriteAllText(Path.Combine(Directory.GetCurrentDirectory(), "simulation-ennemis.md"), sb.ToString());
            Assert.Pass();
        }

        private static string Pct(int n, int total) => $"{100.0 * n / total:0.0} %";
    }
}
