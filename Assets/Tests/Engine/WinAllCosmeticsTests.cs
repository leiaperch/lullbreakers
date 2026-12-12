using NUnit.Framework;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Interrupteur de debug des cosmétiques (proto : winAllCosmetics, test/profile.test.js).</summary>
    public class WinAllCosmeticsTests
    {
        [Test]
        public void EveryChampionGetsItsAlternatePosterAndItsBack()
        {
            var p = ProfileRules.WinAllCosmetics(ProfileRules.NewProfile(0));
            foreach (string id in Cards.Champions.Keys)
            {
                Assert.IsTrue(ProfileRules.OwnsPoster(p, id), id);
                Assert.IsTrue(ProfileRules.OwnsBack(p, id), id);
            }
        }

        [Test]
        public void ItReturnsTheSameProfileWhenNothingIsMissing()
        {
            var all = ProfileRules.WinAllCosmetics(ProfileRules.NewProfile(0));
            Assert.AreSame(all, ProfileRules.WinAllCosmetics(all));
        }

        [Test]
        public void ItLeavesTheGivenProfileUntouched()
        {
            var before = ProfileRules.NewProfile(0);
            ProfileRules.WinAllCosmetics(before);
            Assert.IsEmpty(before.Posters);
            Assert.IsEmpty(before.Backs);
        }
    }
}
