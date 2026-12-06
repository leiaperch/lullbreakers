using System.Linq;
using NUnit.Framework;
using Lullbreakers.Engine.Simulation;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Le bot traverse la carte : déterminisme, fin de run, comptage des combats et des tours.</summary>
    public class MapSimulatorTests
    {
        private const int FullLengthVoice = 100000;
        private const int SeriesSize = 12;

        private static readonly string[] Champions = { "rasp", "keena", "lathe", "bodge", "mend", "rally" };

        private static MapBotPolicy FullLength(int crossroads, int eliteFirst, int eliteLast) => new MapBotPolicy
        {
            StartVoice = FullLengthVoice,
            Config = new MapConfig { CrossroadsPerDistrict = crossroads, EliteWindowFirst = eliteFirst, EliteWindowLast = eliteLast },
        };

        [Test]
        public void TheSameSeedGivesTheSameSummary()
        {
            var ctx = Simulator.NewContext("rasp");
            var a = MapSimulator.PlayRun(1000, ctx);
            var b = MapSimulator.PlayRun(1000, ctx);
            Assert.AreEqual((a.Win, a.Combats, a.Turns, a.Gold), (b.Win, b.Combats, b.Turns, b.Gold));
        }

        [Test]
        public void EveryChampionEndsEveryRun()
        {
            foreach (var champion in Champions)
                foreach (var run in MapSimulator.Series(Simulator.NewContext(champion), SeriesSize))
                {
                    Assert.Greater(run.Combats, 0, champion);
                    Assert.AreEqual(run.Fights.Count, run.Combats);
                    Assert.AreEqual(run.Fights.Sum(f => f.Turns), run.Turns);
                }
        }

        [Test]
        public void AFullLengthRunFightsEveryBossAndEveryOrdinaryCombatItMeets()
        {
            var runs = MapSimulator.Series(Simulator.NewContext("rasp"), SeriesSize, FullLength(8, 4, 7));
            foreach (var run in runs.Where(r => r.Win))
            {
                Assert.AreEqual(3, run.District);
                Assert.GreaterOrEqual(run.Combats, 3 + 3, "au moins les trois boss et un combat par quartier");
            }
            Assert.IsTrue(runs.Any(r => r.Win), "au moins une run pleine longueur gagnée");
        }

        [Test]
        public void ShorterDistrictsGiveShorterRuns()
        {
            var long8 = MapSimulator.Duration(MapSimulator.Series(Simulator.NewContext("rasp"), SeriesSize, FullLength(8, 4, 7)));
            var short5 = MapSimulator.Duration(MapSimulator.Series(Simulator.NewContext("rasp"), SeriesSize, FullLength(5, 3, 4)));
            Assert.Less(short5.CombatsWon, long8.CombatsWon);
        }

        [Test]
        public void PreferringEliteMeetsMoreElites()
        {
            var ctx = Simulator.NewContext("rasp");
            var shy = MapSimulator.Series(ctx, SeriesSize, new MapBotPolicy { StartVoice = FullLengthVoice });
            var bold = MapSimulator.Series(ctx, SeriesSize, new MapBotPolicy { StartVoice = FullLengthVoice, PreferElite = true });
            Assert.Greater(bold.Sum(r => r.Elites), shy.Sum(r => r.Elites));
        }

        [Test]
        public void TheBotShopsAndTakesEventsOnThePlayableMap()
        {
            var playable = new MapBotPolicy { Config = MapConfig.Playable(), StartVoice = FullLengthVoice };
            var runs = MapSimulator.Series(Simulator.NewContext("rasp"), SeriesSize, playable);
            Assert.IsTrue(runs.All(r => r.Combats > 0));
            var idle = new MapBotPolicy { Config = MapConfig.Playable(), StartVoice = FullLengthVoice, UseShopAndEvents = false };
            var skipped = MapSimulator.Series(Simulator.NewContext("rasp"), SeriesSize, idle);
            Assert.AreNotEqual(runs.Sum(r => r.Gold), skipped.Sum(r => r.Gold), "acheter et trancher doit changer l'or final");
        }
    }
}
