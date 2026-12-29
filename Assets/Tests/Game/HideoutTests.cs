using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Lullbreakers.Engine;

namespace Lullbreakers.Game.Tests
{
    /// <summary>La planque jouée au clic : navigation, Setlist, Dealer, verrous du choix de champion, ligne Bring.</summary>
    public class HideoutTests
    {
        private GameApp _app;
        private MemoryStore _store;

        [SetUp]
        public void SetUp()
        {
            GameServices.UseFakes();
            ((FakeAdsService)GameServices.Ads).Initialize(null);
            _store = new MemoryStore();
        }

        [TearDown]
        public void TearDown()
        {
            Motion.ForceReduced(false);
            if (_app != null) Object.DestroyImmediate(_app.gameObject);
            GameServices.UseFakes();
        }

        private static long Now => System.DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        private Profile Account() => ProfileRules.Load(_store.ProfileJson, Now);

        private void Give(System.Action<Profile> set)
        {
            var p = ProfileRules.NewProfile(Now);
            set(p);
            _store.ProfileJson = ProfileRules.ToJson(p);
        }

        private void Open()
        {
            _app = GameApp.Create(_store, false);
        }

        private List<Button> Buttons(string prefix) =>
            _app.Content.GetComponentsInChildren<Button>(false).Where(b => b.name.StartsWith(prefix) && b.interactable).ToList();

        private bool Click(string prefix)
        {
            var b = Buttons(prefix).FirstOrDefault();
            if (b == null) return false;
            b.onClick.Invoke();
            return true;
        }

        private Button Named(string name) => _app.Content.GetComponentsInChildren<Button>(true).FirstOrDefault(b => b.name == name);

        [Test]
        public void HubLeadsToEveryPageAndBack()
        {
            Open();
            Assert.IsTrue(Click("hub"));
            Assert.AreEqual("hub", _app.ScreenName);
            foreach (string page in new[] { "setlist", "dealer", "champions" })
            {
                Assert.IsTrue(Click(page), page);
                Assert.AreEqual(page, _app.ScreenName);
                Assert.IsTrue(Click("hub"));
                Assert.AreEqual("hub", _app.ScreenName);
            }
            Assert.IsTrue(Click("play"));
            Assert.AreEqual("menu", _app.ScreenName);
        }

        [Test]
        public void SetlistClaimsReachedTiersOnce()
        {
            Give(p => p.Xp = ProfileRules.XpToReach(2) + 10);
            Open();
            _app.ShowForTest("setlist");
            Assert.IsTrue(Click("claim:1"));
            Assert.AreEqual(50, Account().Cassettes);
            Assert.IsTrue(Click("claim:2"));
            CollectionAssert.Contains(Account().Unlocked, "lathe");
            Assert.IsFalse(Click("claim:1"), "un palier pris ne se reprend pas");
            Assert.IsTrue(_app.Content.GetComponentsInChildren<Text>(false).Any(t => t.name == "claimed:1"), "le palier 1 est marqué pris");
            Assert.IsNull(Named("claim:4"), "le palier 4 n'est pas atteint");
        }

        [Test]
        public void DealerSellsBonusesAndChampions()
        {
            Give(p => p.Cassettes = 700);
            Open();
            _app.ShowForTest("dealer");
            Assert.IsTrue(Click("buy:rareCard"));
            Assert.AreEqual(640, Account().Cassettes);
            Assert.AreEqual(1, Account().Bonuses["rareCard"]);
            Assert.IsTrue(Click("buy:pager"), "le Dealer vend un champion en un appui, comme le proto");
            CollectionAssert.Contains(Account().Unlocked, "pager");
            Assert.AreEqual(140, Account().Cassettes);
            Assert.IsFalse(Named("buy:" + CoinPacks.Small).interactable, "magasin pas prêt, paquet fermé");
        }

        [Test]
        public void DealerSellsCassettePacksThroughTheStore()
        {
            GameServices.Purchases.Initialize(null);
            Open();
            _app.ShowForTest("dealer");
            Assert.IsTrue(Click("buy:" + CoinPacks.Medium));
            Assert.AreEqual(550, Account().Cassettes);
            Assert.IsTrue(_app.Content.GetComponentsInChildren<Text>(false).Any(t => t.text == "550 CASSETTES ADDED."), "la note en gras passe en capitales");
        }

        [Test]
        public void PurchaseReturnedBeforeTheAppOpensIsCredited()
        {
            GameServices.Deliver(100);
            Open();
            Assert.AreEqual(100, Account().Cassettes, "achat rendu par Play au démarrage");
        }

        [Test]
        public void DailyOfferComesOncePerDay()
        {
            Open();
            _app.ShowForTest("dealer");
            Assert.IsTrue(Click("daily"));
            Assert.AreEqual(ProfileConstants.FreeOfferCassettes, Account().Cassettes);
            Assert.IsFalse(Click("daily"));
        }

        [Test]
        public void LockedChampionCannotStartAndUnlocksAfterTwoPresses()
        {
            Give(p => p.Cassettes = ProfileConstants.ChampionPrice);
            Open();
            _app.SelectForTest("lathe");
            Assert.AreEqual(0, Buttons("start").Count);
            Assert.IsTrue(Click("unlock"));
            Assert.IsTrue(Click("unlock"));
            CollectionAssert.Contains(Account().Unlocked, "lathe");
            Assert.AreEqual(1, Buttons("start").Count);
        }

        [Test]
        public void LockedChampionShowsItsTierWhenTooPoor()
        {
            Open();
            _app.SelectForTest("pager");
            Assert.AreEqual(0, Buttons("start").Count);
            var locked = Named("locked");
            Assert.IsNotNull(locked);
            Assert.IsFalse(locked.interactable);
            StringAssert.Contains("tier 16", locked.GetComponentInChildren<Text>().text);
        }

        [Test]
        public void BringTakesTheBonusAndOneReserveLife()
        {
            Give(p => p.Bonuses["rareCard"] = 1);
            Open();
            _app.SelectForTest("rasp");
            Assert.IsTrue(Click("bring:rareCard"));
            Assert.IsTrue(Click("start"));
            Assert.IsTrue(_app.Session.Loadout.RareCard);
            Assert.AreEqual(1, _app.Session.Loadout.Lives);
            Assert.AreEqual(0, Account().Bonuses["rareCard"]);
        }

        [Test]
        public void ChampionDetailListsTheDeckAndGreysUnmetCards()
        {
            Open();
            _app.ShowForTest("champions");
            Assert.IsTrue(Click("champion:rasp"));
            Assert.AreEqual("champions", _app.ScreenName);
            var texts = _app.Content.GetComponentsInChildren<Text>(false).Select(t => t.text).ToList();
            Assert.IsTrue(texts.Any(t => t.StartsWith("\u00d72")), "le deck de départ montre ses cartes avec leur nombre");
            Assert.IsTrue(texts.Any(t => t.Contains("Not met yet")), "une carte jamais croisée le dit");
            Assert.IsTrue(texts.Any(t => t.Contains(" of ") && t.EndsWith("cards met")));
            Assert.AreEqual(1, _app.Content.GetComponentsInChildren<Button>(false).Count(b => b.name == "back"));
            Assert.IsTrue(Click("back"));
        }

        [Test]
        public void ComingChampionsHaveALockedPosterInTheColumn()
        {
            Open();
            foreach (var (id, name) in new[] { ("rudie", "RUDIE"), ("knell", "KNELL"), ("veil", "VEIL") })
            {
                _app.SelectForTest(id);
                Assert.IsFalse(GameText.Champions.Any(c => c.Id == id), id + " n'est pas jouable");
                var face = _app.Content.GetComponentsInChildren<RectTransform>(true).Single(t => t.name == "Face:" + id);
                var texts = face.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();
                CollectionAssert.IsSubsetOf(new[] { "COMING SOON", name }, texts);
                CollectionAssert.DoesNotContain(texts, "LOCKED");
                Assert.IsNotNull(face.GetComponentsInChildren<Image>(true).Single(i => i.name == "Cutout").sprite, id + " a son visage");
                var buttons = _app.Content.GetComponentsInChildren<Button>(false);
                Assert.IsFalse(buttons.Single(b => b.name == "soon").interactable);
                Assert.IsFalse(buttons.Any(b => b.name == "start" || b.name == "unlock" || b.name == "locked" || b.name == "try-fight"), id);
            }
        }

        [Test]
        public void HelpFromAComingPosterOffersAPlayableChampion()
        {
            Open();
            _app.SelectForTest("rasp");
            _app.SelectForTest("knell");
            Assert.IsTrue(Click("help"));
            Assert.IsTrue(_app.Content.GetComponentsInChildren<Text>(false).Any(t => t.text.ToLowerInvariant().Contains("practice fight with rasp")));
        }

        [Test]
        public void ChampionDetailAsksTwicePressesToUnlock()
        {
            Give(p => p.Cassettes = ProfileConstants.ChampionPrice);
            Open();
            _app.ShowForTest("champions", "lathe");
            Assert.IsTrue(Click("unlock:lathe"));
            CollectionAssert.DoesNotContain(Account().Unlocked, "lathe");
            Assert.IsTrue(Click("unlock:lathe"));
            CollectionAssert.Contains(Account().Unlocked, "lathe");
        }

        [Test]
        public void LostLifeComesBackWithTime()
        {
            Give(p => { p.Lives = 1; p.LivesAt = Now - ProfileConstants.LifeRechargeMs - 1000; });
            Open();
            _app.ShowForTest("hub");
            Assert.AreEqual(2, ProfileRules.RefreshLives(Account(), Now).Lives);
        }
    }
}
