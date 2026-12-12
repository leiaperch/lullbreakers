using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game.Tests
{
    /// <summary>La tour de The Lull : points de haut-parleurs, cadrage, bannière, délavage des accents.</summary>
    public class LullArtTests
    {
        private GameObject _root;

        [SetUp]
        public void SetUp() => Motion.ForceReduced(true);

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            Motion.ForceReduced(false);
            Pal.SetGrey(0f);
        }

        private Image MakeArt()
        {
            _root = new GameObject("Root", typeof(RectTransform));
            var art = Ui.Picture(_root.transform, Ui.DiscSprite, 100f, 150f, "Art");
            art.rectTransform.sizeDelta = new Vector2(100f, 150f);
            return art;
        }

        [Test]
        public void TheSpeakerPointsAreInsideTheImageAndSortedFromTheTop()
        {
            for (int i = 0; i < LullArt.Speakers.Length; i++)
            {
                Assert.That(LullArt.Speakers[i].x, Is.InRange(0f, 1f));
                Assert.That(LullArt.Speakers[i].y, Is.InRange(0.1f, 0.45f));
                if (i > 0) Assert.GreaterOrEqual(LullArt.Speakers[i].y, LullArt.Speakers[i - 1].y);
            }
        }

        [Test]
        public void NothingLightsBeforeTheSwitchAndEveryDotBelowIt()
        {
            var art = MakeArt();
            Assert.AreEqual(0, LullArt.Light(art, 150, Color.cyan, 8f));
            Assert.AreEqual(0, art.transform.childCount);
            Assert.AreEqual(LullArt.Speakers.Length, LullArt.Light(art, 0, Color.cyan, 8f));
            Assert.AreEqual(LullArt.Speakers.Length, art.transform.childCount);
        }

        [Test]
        public void TheLitDotsTakeTheChampionColour()
        {
            var art = MakeArt();
            LullArt.Light(art, 40, Pal.Vivid("mend"), 8f);
            foreach (Transform dot in art.transform) Assert.AreEqual(Pal.Vivid("mend"), dot.GetComponent<Image>().color);
        }

        [Test]
        public void TheFrameMovesTheArtDownToShowTheUpperTower()
        {
            var art = MakeArt();
            LullArt.Frame(art);
            Assert.AreEqual(-(0.5f - LullArt.FocusY) * 150f, art.rectTransform.anchoredPosition.y, 0.001f);
        }

        [Test]
        public void TheBannerShowsTheFirstSloganWithoutAnimation()
        {
            var art = MakeArt();
            var text = Ui.Label(art.transform, "PHASE", 20, Color.white);
            var banner = LullArt.Banner(text);
            Assert.IsFalse(banner.Scrolling);
            Assert.AreEqual(LullStaging.Slogans[0], text.text);
        }

        [Test]
        public void TheBannerScrollsWithAnimation()
        {
            Motion.ForceReduced(false);
            var art = MakeArt();
            var text = Ui.Label(art.transform, "PHASE", 20, Color.white);
            var banner = LullArt.Banner(text);
            Assert.IsTrue(banner.Scrolling);
            StringAssert.Contains(LullStaging.Slogans[1], text.text);
        }

        [Test]
        public void TheGreyWashesTheAccentsButNotTheVividOne()
        {
            Pal.SetGrey(1f);
            var grey = Pal.AccentOf("mend");
            Assert.AreEqual(grey.r, grey.g, 0.001f);
            Assert.AreEqual(grey.g, grey.b, 0.001f);
            Assert.AreNotEqual(grey, Pal.Vivid("mend"));
            Pal.SetGrey(0f);
            Assert.AreEqual(Pal.Vivid("mend"), Pal.AccentOf("mend"));
        }
    }
}
