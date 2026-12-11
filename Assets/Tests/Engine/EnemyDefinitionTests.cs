using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace Lullbreakers.Engine.Tests
{
    [Serializable]
    public class EnemyDefsFile
    {
        public string[] enemies;
        public string[] classic;
        public string[] pools;
        public string[] intentTexts;
    }

    /// <summary>
    /// Compare les définitions d'ennemis, les rencontres et les libellés d'intention du C# à l'export de enemies.js
    /// (tools/golden/golden.mjs). Le format canonique des lignes est celui de golden.mjs.
    /// </summary>
    public class EnemyDefinitionTests
    {
        private static string DefsPath([CallerFilePath] string here = "") => Path.Combine(Path.GetDirectoryName(here), "Golden", "enemy-defs.json");

        private static EnemyDefsFile Load()
        {
            string json = File.ReadAllText(DefsPath());
#if UNITY_2018_1_OR_NEWER
            return UnityEngine.JsonUtility.FromJson<EnemyDefsFile>(json);
#else
            return System.Text.Json.JsonSerializer.Deserialize<EnemyDefsFile>(json, new System.Text.Json.JsonSerializerOptions { IncludeFields = true });
#endif
        }

        private static string Dash(string value) => string.IsNullOrEmpty(value) ? "-" : value;

        private static string IntentLine(Intent i) => $"{i.Kind}/{i.Amount}/{i.Times}/{i.Brace}/{Dash(i.To)}/{(i.All ? 1 : 0)}";

        private static string EnemyLine(EnemyDef e) => string.Join("|", new object[]
        {
            e.Id, e.Name, e.Voice, Dash(e.Image), Dash(e.Sound), e.CallsAllies ? 1 : 0, Dash(e.CallId), e.EvictionBelow, e.Boss ? 1 : 0, e.Muffles ? 1 : 0,
            string.Join(";", e.Loop.Select(IntentLine)),
        });

        /// <summary>Ennemis ajoutés pour la run complète : absents du JS (cleanUpA/B, quotaForeman, assemblyLine, spokespeopleA/B, silencer, furnaceWarden, theLull) et les douze ennemis d'histoire (dix boss dont le garde de Rally, console et camion).</summary>
        private const int RunOnlyEnemies = 21;

        [Test]
        public void EveryEnemyMatchesTheJsDefinition()
        {
            var expected = Load().enemies;
            Assert.AreEqual(expected.Length + RunOnlyEnemies, Enemies.ById.Count, "same number of enemies");
            foreach (string line in expected)
            {
                string id = line.Split('|')[0];
                Assert.IsTrue(Enemies.ById.ContainsKey(id), $"{id} is missing");
                Assert.AreEqual(line, EnemyLine(Enemies.ById[id]), id);
            }
        }

        [Test]
        public void EncountersMatchTheJsLists()
        {
            var file = Load();
            CollectionAssert.AreEqual(file.classic, Enemies.ClassicEncounters.Select(f => string.Join(",", f)));
            CollectionAssert.AreEqual(file.pools, Enemies.EncounterPools.Select(p => string.Join("|", p.Select(f => string.Join(",", f)))));
        }

        [Test]
        public void IntentTextsMatchTheJsLabels()
        {
            foreach (string entry in Load().intentTexts)
            {
                string[] sides = entry.Split(new[] { '=' }, 2);
                string[] head = sides[0].Split(':');
                var intent = Enemies.ById[head[0]].Loop.First(i => IntentLine(i) == head[1]);
                Assert.AreEqual(sides[1], Enemies.IntentText(intent, intent.Amount), sides[0]);
            }
        }

        [Test]
        public void TheBailiffKeepsItsBossVoice()
        {
            Assert.AreEqual(160, Enemies.ById["bailiff"].Voice);
        }

        [Test]
        public void EveryPoolEnemyExists()
        {
            foreach (var id in Enemies.EncounterPools.SelectMany(p => p).SelectMany(f => f))
                Assert.IsTrue(Enemies.ById.ContainsKey(id), id);
        }
    }
}
