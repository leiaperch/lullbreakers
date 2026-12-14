using System.Linq;
using NUnit.Framework;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Port de proto/test/profile.test.js et profileFixes.test.js : économie du compte, paliers, achats, vies, lecture tolérante.</summary>
    public class ProfileTests
    {
        private static readonly long Now = new System.DateTimeOffset(2026, 12, 10, 12, 0, 0, System.TimeSpan.Zero).ToUnixTimeMilliseconds();
        private const long Recharge = ProfileConstants.LifeRechargeMs;

        private static Profile Rich(int cassettes)
        {
            var p = ProfileRules.NewProfile(Now);
            p.Cassettes = cassettes;
            return p;
        }

        private static Profile WithXp(int xp)
        {
            var p = ProfileRules.NewProfile(Now);
            p.Xp = xp;
            return p;
        }

        [Test]
        public void NewProfileStartsEmptyWithFullLives()
        {
            var p = ProfileRules.NewProfile(Now);
            Assert.AreEqual(0, p.Cassettes);
            Assert.AreEqual(0, p.Xp);
            Assert.AreEqual(ProfileConstants.MaxReserveLives, p.Lives);
            Assert.IsTrue(p.Bonuses.Values.All(n => n == 0));
            Assert.AreEqual(3, p.Bonuses.Count);
        }

        [Test]
        public void ProfileRoundTripsThroughJson()
        {
            var p = ProfileRules.NewProfile(Now);
            p.Cassettes = 77;
            p.Xp = 140;
            p.Claimed.Add(1);
            p.ClaimedRewards[1] = TierReward.OfCassettes(50);
            p.Unlocked.Add("lathe");
            p.Bonuses["rareCard"] = 2;
            p.FreeOfferDay = "2026-12-10";
            p.SeenCards.Add("hit");
            var back = ProfileRules.Load(ProfileRules.ToJson(p), Now);
            Assert.AreEqual(ProfileRules.ToJson(p), ProfileRules.ToJson(back));
            Assert.AreEqual(77, back.Cassettes);
            Assert.AreEqual(2, back.Bonuses["rareCard"]);
            Assert.IsTrue(back.ClaimedRewards[1].SameAs(TierReward.OfCassettes(50)));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("{not json")]
        [TestCase("42")]
        [TestCase("[1,2]")]
        [TestCase("{\"cassettes\": 5} trailing")]
        public void UnreadableProfileBecomesNew(string json)
        {
            Assert.AreEqual(ProfileRules.ToJson(ProfileRules.NewProfile(Now)), ProfileRules.ToJson(ProfileRules.Load(json, Now)));
        }

        [Test]
        public void FieldsOfStoredProfileAreCleanedOneByOne()
        {
            var p = ProfileRules.Load("{\"cassettes\":-5,\"xp\":\"many\",\"claimed\":[1,1,99,\"x\"],\"unlocked\":[\"lathe\",\"rasp\",\"ghost\"],\"bonuses\":{\"rareCard\":2,\"extraLife\":-1},\"lives\":9,\"livesAt\":\"soon\"}", Now);
            Assert.AreEqual(0, p.Cassettes);
            Assert.AreEqual(0, p.Xp);
            CollectionAssert.AreEqual(new[] { 1 }, p.Claimed);
            CollectionAssert.AreEqual(new[] { "lathe" }, p.Unlocked);
            Assert.AreEqual(2, p.Bonuses["rareCard"]);
            Assert.AreEqual(0, p.Bonuses["extraLife"]);
            Assert.AreEqual(0, p.Bonuses["startGold"]);
            Assert.AreEqual(ProfileConstants.MaxReserveLives, p.Lives);
            Assert.AreEqual(Now, p.LivesAt);
        }

        [Test]
        public void OlderProfileWithoutRewardsLoadsAndUnusableRecordsAreDropped()
        {
            var old = ProfileRules.Load("{\"cassettes\":5,\"xp\":300,\"claimed\":[1,2],\"unlocked\":[\"lathe\"]}", Now);
            Assert.AreEqual(0, old.ClaimedRewards.Count);
            var messy = ProfileRules.Load("{\"claimed\":[1,2],\"claimedRewards\":{\"1\":{\"kind\":\"cassettes\",\"amount\":50},\"2\":{\"kind\":\"champion\",\"id\":\"nobody\"},\"3\":{\"kind\":\"cassettes\",\"amount\":10},\"x\":\"junk\"}}", Now);
            Assert.AreEqual(1, messy.ClaimedRewards.Count);
            Assert.IsTrue(messy.ClaimedRewards[1].SameAs(TierReward.OfCassettes(50)));
            Assert.AreEqual(0, ProfileRules.Load("{\"claimed\":[1],\"claimedRewards\":\"junk\"}", Now).ClaimedRewards.Count);
        }

        [Test]
        public void LifeAnchorInTheFutureIsBroughtBackToNow()
        {
            Assert.AreEqual(Now, ProfileRules.Load($"{{\"lives\":1,\"livesAt\":{Now + 5 * Recharge}}}", Now).LivesAt);
            var p = ProfileRules.NewProfile(Now);
            p.Lives = 1;
            p.LivesAt = Now + 5 * Recharge;
            var fresh = ProfileRules.RefreshLives(p, Now);
            Assert.AreEqual(Now, fresh.LivesAt);
            Assert.AreEqual(1, fresh.Lives);
            Assert.AreEqual(Recharge, ProfileRules.NextLifeIn(fresh, Now));
        }

        [Test]
        public void RunGainsRangeFromTwentyToEightyXp()
        {
            Assert.AreEqual((20, 0), Gains(1, 0, false));
            Assert.AreEqual((40, 10), Gains(2, 1, false));
            Assert.AreEqual((80, 50), Gains(3, 3, true));
        }

        private static (int, int) Gains(int played, int won, bool victory)
        {
            var g = ProfileRules.GainsOf(new RunResult { Played = played, Won = won, Victory = victory });
            return (g.Xp, g.Cassettes);
        }

        [Test]
        public void TiersAreReachedByTheirCostAndClaimedOnce()
        {
            var p = WithXp(ProfileRules.XpToReach(2) + 30);
            Assert.AreEqual(2, ProfileRules.TierReached(p));
            Assert.AreEqual(30, ProfileRules.XpInTier(p));
            Assert.AreEqual(ProfileConstants.TierXpCosts[2], ProfileRules.NextTierCost(p));
            CollectionAssert.AreEqual(new[] { 1, 2 }, ProfileRules.ClaimableTiers(p));
            p = ProfileRules.ClaimTier(p, 1);
            Assert.AreEqual(50, p.Cassettes);
            Assert.IsNull(ProfileRules.ClaimTier(p, 1));
            Assert.IsNull(ProfileRules.ClaimTier(p, 3));
            p = ProfileRules.ClaimTier(p, 2);
            Assert.IsTrue(ProfileRules.IsUnlocked(p, "lathe"));
            Assert.AreEqual(0, ProfileRules.ClaimableTiers(p).Count);
        }

        [Test]
        public void TierCostsRiseFromTwoHundredToFifteenHundred()
        {
            var costs = ProfileConstants.TierXpCosts;
            Assert.AreEqual(16, costs.Count);
            Assert.AreEqual(200, costs[0]);
            Assert.AreEqual(1500, costs[15]);
            for (int i = 1; i < costs.Count; i++) Assert.Greater(costs[i], costs[i - 1], "palier " + (i + 1));
            CollectionAssert.AreEqual(new[] { 200, 290, 370, 460, 550, 630, 720, 810, 890, 980, 1070, 1150, 1240, 1330, 1410, 1500 }, costs);
            Assert.AreEqual(0, ProfileRules.XpToReach(0));
            Assert.AreEqual(13600, ProfileRules.XpToReach(16));
        }

        [Test]
        public void TierIsNotReachedOneXpBeforeItsThreshold()
        {
            for (int tier = 1; tier <= 16; tier++)
            {
                Assert.AreEqual(tier - 1, ProfileRules.TierReached(WithXp(ProfileRules.XpToReach(tier) - 1)), "palier " + tier);
                Assert.AreEqual(tier, ProfileRules.TierReached(WithXp(ProfileRules.XpToReach(tier))), "palier " + tier);
            }
        }

        [Test]
        public void RouteStopsAtTierSixteenAndGivesEveryReward()
        {
            var p = WithXp(99999);
            Assert.AreEqual(16, ProfileRules.TierReached(p));
            Assert.AreEqual(1500, ProfileRules.XpInTier(p));
            Assert.AreEqual(1500, ProfileRules.NextTierCost(p));
            foreach (int tier in ProfileRules.ClaimableTiers(p)) p = ProfileRules.ClaimTier(p, tier);
            Assert.AreEqual(2, p.Bonuses["rareCard"]);
            Assert.AreEqual(1, p.Bonuses["extraLife"]);
            Assert.AreEqual(1, p.Bonuses["startGold"]);
            Assert.AreEqual(50 + 100 + 150 + 200, p.Cassettes);
            Assert.AreEqual(8, p.Unlocked.Count);
        }

        [Test]
        public void ChampionBoughtEarlierPaysTheRefundAtItsTier()
        {
            var p = ProfileRules.BuyChampion(Rich(ProfileConstants.ChampionPrice), "lathe");
            Assert.AreEqual(0, p.Cassettes);
            p.Xp = ProfileRules.XpToReach(2);
            p = ProfileRules.ClaimTier(p, 2);
            Assert.AreEqual(ProfileConstants.DuplicateChampionRefund, p.Cassettes);
            CollectionAssert.AreEqual(new[] { "lathe" }, p.Unlocked);
            Assert.IsTrue(p.ClaimedRewards[2].SameAs(TierReward.OfCassettes(ProfileConstants.DuplicateChampionRefund)));
        }

        [Test]
        public void ClaimedChampionTierRecordsTheChampion()
        {
            var p = ProfileRules.ClaimTier(WithXp(ProfileRules.XpToReach(2)), 2);
            Assert.IsTrue(p.ClaimedRewards[2].SameAs(TierReward.OfChampion("lathe")));
        }

        [Test]
        public void ChampionsStartersOpenPurchasesNeedThePrice()
        {
            var p = ProfileRules.NewProfile(Now);
            Assert.IsTrue(ProfileRules.IsUnlocked(p, "rasp") && ProfileRules.IsUnlocked(p, "keena"));
            Assert.IsFalse(ProfileRules.IsUnlocked(p, "pager"));
            Assert.IsTrue(ProfileRules.IsUnlocked(p, "pager", true));
            Assert.IsNull(ProfileRules.BuyChampion(Rich(ProfileConstants.ChampionPrice - 1), "pager"));
            Assert.IsNull(ProfileRules.BuyChampion(Rich(ProfileConstants.ChampionPrice), "rasp"));
            Assert.IsNull(ProfileRules.BuyChampion(Rich(ProfileConstants.ChampionPrice), "nobody"));
            Assert.IsTrue(ProfileRules.IsUnlocked(ProfileRules.BuyChampion(Rich(ProfileConstants.ChampionPrice), "pager"), "pager"));
            Assert.AreEqual(16, ProfileRules.TierOfChampion("pager"));
            Assert.AreEqual(0, ProfileRules.TierOfChampion("rasp"));
        }

        [Test]
        public void BonusesAreBoughtIntoTheReserveAtTheirPrice()
        {
            Assert.IsNull(ProfileRules.BuyBonus(Rich(ProfileConstants.BonusPrices["rareCard"] - 1), "rareCard"));
            Assert.IsNull(ProfileRules.BuyBonus(Rich(500), "nothing"));
            var p = ProfileRules.BuyBonus(Rich(100), "extraLife");
            Assert.AreEqual(100 - ProfileConstants.BonusPrices["extraLife"], p.Cassettes);
            Assert.AreEqual(1, p.Bonuses["extraLife"]);
        }

        [Test]
        public void LivesComeBackOnePerThirtyMinutes()
        {
            var spent = ProfileRules.SpendReserveLife(ProfileRules.SpendReserveLife(ProfileRules.NewProfile(Now), Now), Now);
            Assert.AreEqual(1, spent.Lives);
            Assert.AreEqual(Recharge, ProfileRules.NextLifeIn(spent, Now));
            Assert.AreEqual(1, ProfileRules.RefreshLives(spent, Now + Recharge - 1).Lives);
            var one = ProfileRules.RefreshLives(spent, Now + Recharge);
            Assert.AreEqual(2, one.Lives);
            Assert.AreEqual(Recharge - 600000, ProfileRules.NextLifeIn(one, Now + Recharge + 600000));
            var full = ProfileRules.RefreshLives(spent, Now + 10 * Recharge);
            Assert.AreEqual(ProfileConstants.MaxReserveLives, full.Lives);
            Assert.AreEqual(0, ProfileRules.NextLifeIn(full, Now + 10 * Recharge));
        }

        [Test]
        public void ClockGoingBackwardsGivesNoLifeAndAnAdGivesOne()
        {
            var spent = ProfileRules.SpendReserveLife(ProfileRules.NewProfile(Now), Now);
            Assert.AreEqual(2, ProfileRules.RefreshLives(spent, Now - 99999).Lives);
            Assert.AreEqual(3, ProfileRules.AddReserveLife(spent, Now).Lives);
            Assert.AreEqual(3, ProfileRules.AddReserveLife(ProfileRules.NewProfile(Now), Now).Lives);
        }

        [Test]
        public void FreeOfferComesOncePerLocalDay()
        {
            var p = ProfileRules.NewProfile(Now);
            Assert.IsTrue(ProfileRules.FreeOfferAvailable(p, Now));
            p = ProfileRules.ClaimFreeOffer(p, Now);
            Assert.AreEqual(ProfileConstants.FreeOfferCassettes, p.Cassettes);
            Assert.AreEqual(ProfileRules.DayKey(Now), p.FreeOfferDay);
            Assert.IsNull(ProfileRules.ClaimFreeOffer(p, Now + 1000));
            Assert.IsNotNull(ProfileRules.ClaimFreeOffer(p, Now + 36L * 3600 * 1000));
        }

        [Test]
        public void RunTakesOneReserveLifeAndChosenBonusesLeaveTheReserve()
        {
            var owned = ProfileRules.NewProfile(Now);
            owned.Bonuses["rareCard"] = 1;
            owned.Bonuses["extraLife"] = 1;
            var bare = ProfileRules.PrepareRun(owned, new string[0], Now);
            Assert.AreEqual(1, bare.Loadout.Lives);
            Assert.IsFalse(bare.Loadout.RareCard);
            var full = ProfileRules.PrepareRun(owned, new[] { "rareCard", "extraLife", "startGold" }, Now);
            Assert.AreEqual(2, full.Loadout.Lives);
            Assert.IsTrue(full.Loadout.RareCard);
            Assert.AreEqual(0, full.Loadout.StartGold);
            Assert.IsTrue(full.Profile.Bonuses.Values.All(n => n == 0));
            owned.Bonuses["rareCard"] = 0;
            owned.Bonuses["extraLife"] = 0;
            owned.Bonuses["startGold"] = 1;
            Assert.AreEqual(ProfileConstants.StartGold, ProfileRules.PrepareRun(owned, new[] { "startGold" }, Now).Loadout.StartGold);
        }

        [Test]
        public void RunStartsWithoutAReserveLife()
        {
            var dry = ProfileRules.NewProfile(Now);
            dry.Lives = 0;
            Assert.AreEqual(0, ProfileRules.PrepareRun(dry, new string[0], Now).Loadout.Lives);
        }

        [Test]
        public void SettleBooksGainsAndRemovesTheReserveLifeOnlyIfUsed()
        {
            var (profile, loadout) = ProfileRules.PrepareRun(ProfileRules.NewProfile(Now), new string[0], Now);
            var unused = ProfileRules.SettleRun(profile, new RunResult { Played = 3, Won = 3, Victory = true, LivesLeft = 1 }, loadout, Now);
            Assert.AreEqual(3, unused.Profile.Lives);
            Assert.AreEqual(80, unused.Profile.Xp);
            Assert.AreEqual(50, unused.Profile.Cassettes);
            var used = ProfileRules.SettleRun(profile, new RunResult { Played = 2, Won = 1, Victory = false, LivesLeft = 0 }, loadout, Now);
            Assert.AreEqual(2, used.Profile.Lives);
            Assert.AreEqual((40, 10), (used.Gains.Xp, used.Gains.Cassettes));
        }

        [Test]
        public void BonusLifeIsUsedBeforeTheReserveLife()
        {
            var owned = ProfileRules.NewProfile(Now);
            owned.Bonuses["extraLife"] = 1;
            var (profile, loadout) = ProfileRules.PrepareRun(owned, new[] { "extraLife" }, Now);
            Assert.AreEqual(3, ProfileRules.SettleRun(profile, new RunResult { Played = 3, Won = 3, Victory = true, LivesLeft = 1 }, loadout, Now).Profile.Lives);
            Assert.AreEqual(2, ProfileRules.SettleRun(profile, new RunResult { Played = 3, Won = 3, Victory = true, LivesLeft = 0 }, loadout, Now).Profile.Lives);
        }

        [Test]
        public void MarkSeenAddsOnlyNewIdentifiers()
        {
            var p = ProfileRules.NewProfile(Now);
            var next = ProfileRules.MarkSeen(p, new[] { "hit", "hit", "", "cover" });
            CollectionAssert.AreEqual(new[] { "hit", "cover" }, next.SeenCards);
            Assert.AreSame(next, ProfileRules.MarkSeen(next, new[] { "hit" }));
            Assert.AreEqual(0, p.SeenCards.Count);
        }

        [Test]
        public void TinyJsonRejectsDamagedTextWithoutThrowing()
        {
            Assert.IsNull(TinyJson.Parse("{\"a\":"));
            Assert.IsNull(TinyJson.Parse("{\"a\" 1}"));
            Assert.IsNull(TinyJson.Parse("[1,"));
            Assert.IsNull(TinyJson.Parse("\"unterminated"));
            Assert.IsNull(TinyJson.Parse(new string('[', 500)));
            Assert.AreEqual("a\"b\n", TinyJson.Parse(TinyJson.Quote("a\"b\n")));
        }
    }
}
