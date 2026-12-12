using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game.Tests
{
    /// <summary>Icônes des portes : fichiers, portes de la carte, carrefours passés et marque du boss.</summary>
    public class DoorIconTests
    {
        private GameApp _app;

        [SetUp]
        public void SetUp()
        {
            GameServices.UseFakes();
            VoicePlayer.Muted = true;
            Motion.ForceReduced(true);
        }

        [TearDown]
        public void TearDown()
        {
            if (_app != null) Object.DestroyImmediate(_app.gameObject);
            Motion.ForceReduced(false);
            GameServices.UseFakes();
        }

        private bool Click(string prefix)
        {
            var b = _app.Content.GetComponentsInChildren<Button>(false).FirstOrDefault(x => x.name.StartsWith(prefix) && x.interactable);
            if (b == null) return false;
            b.onClick.Invoke();
            return true;
        }

        private Transform Find(string name) => _app.Content.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        private void ReachTheMap()
        {
            _app = GameApp.Create(new MemoryStore(), false);
            for (int i = 0; i < 12 && _app.ScreenName != "map"; i++)
                Assert.IsTrue(Click("start") || Click("pick:") || Click("skip-intro") || Click("rehearse"), _app.ScreenName);
            Assert.AreEqual("map", _app.ScreenName);
        }

        [Test]
        public void EveryDoorKindAndTheBossHaveAnIcon()
        {
            foreach (var type in new[] { StepType.Combat, StepType.Elite, StepType.Campfire, StepType.Fence, StepType.Event, StepType.Boss })
                Assert.IsNotNull(Art.DoorIcon(type), type.ToString());
            Assert.IsNotNull(Art.BossIcon());
        }

        [Test]
        public void EachDoorOfTheMapShowsItsIconNextToItsTitle()
        {
            ReachTheMap();
            var doors = _app.Content.GetComponentsInChildren<Button>(true).Where(b => b.name.StartsWith("door:")).ToList();
            Assert.GreaterOrEqual(doors.Count, 2);
            foreach (var door in doors)
            {
                var icon = door.GetComponentsInChildren<Image>(true).FirstOrDefault(i => i.name == "DoorIcon");
                Assert.IsNotNull(icon, door.name);
                Assert.IsNotNull(icon.sprite, door.name);
            }
        }

        [Test]
        public void TheBossMarkShowsTheCrownedMegaphone()
        {
            ReachTheMap();
            var boss = Find("BossIcon");
            Assert.IsNotNull(boss);
            Assert.AreSame(Art.BossIcon(), boss.GetComponent<Image>().sprite);
        }
    }
}
