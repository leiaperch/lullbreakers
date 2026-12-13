using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;
using Lullbreakers.Engine.Simulation;

namespace Lullbreakers.Game.Tests
{
    /// <summary>Décors illustrés du feu de camp (scène en haut, champion debout) et du comptoir de Hock.</summary>
    public class BackdropScreenTests
    {
        private const int Guard = 400;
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
            Motion.ForceReduced(false);
            if (_app != null) Object.DestroyImmediate(_app.gameObject);
            GameServices.UseFakes();
        }

        /// <summary>Joue la run jusqu'à une porte du type voulu, l'ouvre et affiche l'écran.</summary>
        private void Reach(string champion, StepType type, string screen)
        {
            _app = GameApp.Create(new MemoryStore(), false);
            _app.StartForTest(champion, 100000);
            var run = _app.Session.Run;
            for (int i = 0; i < Guard && _app.ScreenName != screen; i++)
            {
                switch (run.Stage)
                {
                    case MapStage.Crossroad:
                        int pick = 0;
                        for (int d = 0; d < run.Doors.Count; d++) if (run.Doors[d].Type == type) { pick = d; break; }
                        run.ChooseDoor(pick);
                        break;
                    case MapStage.Campfire: run.Rest(); run.LeaveCampfire(); break;
                    case MapStage.Halt: run.LeaveHalt(); break;
                    case MapStage.Combat: Simulator.PlayFight(run.Combat, Simulator.NewContext(run.Champion), new SimStats()); run.FinishCombat(); break;
                    case MapStage.Reward: run.ClaimReward(run.RewardChoices.FirstOrDefault()); break;
                    default: run.LeaveStep(); break;
                }
                _app.RefreshForTest();
            }
            Assert.AreEqual(screen, _app.ScreenName);
        }

        private RectTransform Node(string name) => _app.Content.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(r => r.name == name);

        private Button Button(string name) => _app.Content.GetComponentsInChildren<Button>(false).FirstOrDefault(b => b.name == name);

        [Test]
        public void TheCampfireOpensOnAnIllustratedSceneWithTheChampion()
        {
            Reach("rasp", StepType.Campfire, "campfire");
            var scene = Node("CampfireScene");
            Assert.IsNotNull(scene, "la scène est au-dessus du titre");
            var art = scene.GetComponentsInChildren<Image>(false).First(i => i.name == "Art");
            Assert.AreEqual("campfire_bg", art.sprite.name, "le décor du feu de camp en fond");
            Assert.AreEqual(768f / 1376f, art.sprite.rect.width / art.sprite.rect.height, 0.001f);
            Assert.AreEqual(1.05f, art.rectTransform.localScale.x, 0.0001f, "la marge blanche de la source est rognée");
            var figure = (RectTransform)scene.Find("CampfireChampion");
            Assert.IsNotNull(figure, "le champion courant est debout dans la scène");
            Assert.AreEqual(Art.Champion("rasp"), figure.GetComponent<Image>().sprite);
            Assert.AreEqual(0.5f, figure.anchorMin.x, 0.0001f, "centré");
            Assert.AreEqual(0f, figure.anchorMin.y, 0.0001f, "posé en bas");
            Assert.AreEqual(0.86f, figure.anchorMax.y, 0.0001f, "86 % de la hauteur de la scène");
            Assert.AreEqual(Art.Champion("rasp").rect.width / Art.Champion("rasp").rect.height, figure.GetComponent<AspectRatioFitter>().aspectRatio, 0.001f, "proportions du sprite");
            var share = scene.GetComponent<ScreenShareHeight>();
            Assert.AreEqual(0.40f, share.Share, 0.0001f, "environ 40 % de l'écran");
            Assert.AreEqual(Mathf.Round(share.Height), scene.GetComponent<LayoutElement>().minHeight, 0.5f, "la hauteur suit le canvas");
            Assert.Less(scene.GetSiblingIndex(), Node("VoicePanel").GetSiblingIndex(), "la scène passe avant le titre et la Voice");
            Assert.IsNotNull(Button("rest"));
            Assert.IsNotNull(Button("cut"));
            Assert.IsNotNull(scene.Find("Shade"), "dégradé sombre en bas");
        }

        [Test]
        public void TheCampfireKeepsItsChoicesInTheScreenAt2400()
        {
            Reach("rasp", StepType.Campfire, "campfire");
            Canvas.ForceUpdateCanvases();
            var content = _app.Content;
            foreach (string name in new[] { "rest", "cut" })
            {
                var corners = new Vector3[4];
                ((RectTransform)Button(name).transform).GetWorldCorners(corners);
                var area = new Vector3[4];
                content.GetWorldCorners(area);
                Assert.GreaterOrEqual(corners[0].y, area[0].y - 0.001f, name + " sous le bord bas");
                Assert.LessOrEqual(corners[1].y, area[1].y + 0.001f, name + " au-dessus du bord haut");
            }
        }

        [Test]
        public void ADoneCampfireAndTheRehearseListHaveNoScene()
        {
            Reach("rasp", StepType.Campfire, "campfire");
            Button("cut").onClick.Invoke();
            Assert.IsNotNull(_app.Overlay.GetComponentsInChildren<Button>(false).FirstOrDefault(), "la liste Rehearse est ouverte");
            Assert.IsNull(_app.Overlay.GetComponentsInChildren<RectTransform>(false).FirstOrDefault(r => r.name == "CampfireScene"), "la liste Rehearse reste sans scène");
            _app.Session.Rest();
            _app.RefreshForTest();
            Assert.IsTrue(_app.Session.Run.CampfireDone);
            Assert.IsNull(Node("CampfireScene"), "l'état fait reste sans scène");
            Assert.IsNotNull(Button("continue"));
        }

        [Test]
        public void HocksCounterSitsOnItsBackdropBehindTheirPoses()
        {
            Reach("rasp", StepType.Fence, "fence");
            var counter = Node("HockCounter");
            Assert.IsNotNull(counter);
            var art = (RectTransform)counter.Find("Art");
            Assert.IsNotNull(art, "le décor est dans le comptoir");
            Assert.AreEqual("hock_bg", art.GetComponent<Image>().sprite.name);
            Assert.AreEqual(0, art.GetSiblingIndex(), "au fond");
            var shade = counter.Find("Shade");
            Assert.IsNotNull(shade, "léger dégradé sombre en bas");
            Assert.AreEqual(1, shade.GetSiblingIndex(), "au-dessus du décor, sous les poses");
            Assert.Less(shade.GetSiblingIndex(), counter.Find("Hock").GetSiblingIndex());
            Assert.Less(shade.GetSiblingIndex(), counter.Find("HockSpeech").GetSiblingIndex());
            Assert.IsNotNull(Node("Hock").GetComponent<Image>().sprite, "la pose de Hock ne change pas");
        }

        [Test]
        public void TheBottomShadeFadesFromClearToDark()
        {
            var shade = Art.BottomShade().texture;
            Assert.AreEqual(0f, shade.GetPixel(0, shade.height - 1).a, 0.001f, "haut transparent");
            Assert.AreEqual(0f, shade.GetPixel(0, shade.height / 2).a, 0.08f, "transparent jusqu'à 55 %");
            Assert.AreEqual(0.55f, shade.GetPixel(0, 0).a, 0.02f, "bas à 55 % d'opacité");
        }
    }
}
