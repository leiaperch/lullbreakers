using System;
using System.Collections.Generic;

namespace Lullbreakers.Engine
{
    /// <summary>Un lot de la route de compte : cassettes, champion ou bonus de run.</summary>
    public sealed class TierReward
    {
        public const string Cassettes = "cassettes";
        public const string Champion = "champion";
        public const string Bonus = "bonus";

        public string Kind;
        public int Amount;
        public string Id;
        public string BonusKind;

        public static TierReward OfCassettes(int amount) => new TierReward { Kind = Cassettes, Amount = amount };
        public static TierReward OfChampion(string id) => new TierReward { Kind = Champion, Id = id };
        public static TierReward OfBonus(string bonus) => new TierReward { Kind = Bonus, BonusKind = bonus };

        public bool SameAs(TierReward other) => other != null && Kind == other.Kind && Amount == other.Amount && Id == other.Id && BonusKind == other.BonusKind;
    }

    /// <summary>Valeurs de l'économie du compte (planque-boutique.md du proto). Chaque nombre marqué à confirmer vit ici et nulle part ailleurs.</summary>
    public static class ProfileConstants
    {
        public const string RareCard = "rareCard";
        public const string ExtraLife = "extraLife";
        public const string StartGoldBonus = "startGold";

        public static readonly IReadOnlyList<string> StarterChampions = new[] { "rasp", "keena" };

        /// <summary>Champions que le receleur seul vend : ils n'ont aucun palier de la route.</summary>
        public static readonly IReadOnlyList<string> PurchaseOnlyChampions = new[] { "silt" };

        public const int XpPerFight = 20;
        public const int XpWinBonus = 20;
        public const int CassettesPerFightWon = 10;
        public const int CassettesWinBonus = 20;

        public static readonly IReadOnlyList<string> BonusKinds = new[] { RareCard, ExtraLife, StartGoldBonus };

        /// <summary>Lot de chaque palier, dans l'ordre : le palier 1 est la première entrée.</summary>
        public static readonly IReadOnlyList<TierReward> TierRewards = new[]
        {
            TierReward.OfCassettes(50), TierReward.OfChampion("lathe"), TierReward.OfBonus(RareCard), TierReward.OfChampion("bodge"),
            TierReward.OfCassettes(100), TierReward.OfChampion("rally"), TierReward.OfBonus(ExtraLife), TierReward.OfChampion("mend"),
            TierReward.OfCassettes(150), TierReward.OfChampion("fray"), TierReward.OfBonus(StartGoldBonus), TierReward.OfChampion("tarry"),
            TierReward.OfCassettes(200), TierReward.OfChampion("crank"), TierReward.OfBonus(RareCard), TierReward.OfChampion("pager"),
        };
        public static int TierCount => TierRewards.Count;

        public const int TierXpFirst = 200;
        public const int TierXpLast = 1500;
        public const int TierXpRounding = 10;

        /// <summary>XP que coûte chaque palier, le palier 1 en tête : de 200 à 1500, croissant, arrondi à 10 ; 13 600 au total, environ 50 runs pour toute la Setlist.</summary>
        public static readonly IReadOnlyList<int> TierXpCosts = BuildTierXpCosts();

        private static int[] BuildTierXpCosts()
        {
            var costs = new int[TierRewards.Count];
            for (int i = 0; i < costs.Length; i++)
            {
                double raw = TierXpFirst + i * (double)(TierXpLast - TierXpFirst) / (costs.Length - 1);
                costs[i] = (int)Math.Round(raw / TierXpRounding, MidpointRounding.AwayFromZero) * TierXpRounding;
            }
            return costs;
        }

        public const int DuplicateChampionRefund = 150;
        public const int ChampionPrice = 500;

        public static readonly IReadOnlyDictionary<string, int> BonusPrices = new Dictionary<string, int> { [RareCard] = 60, [ExtraLife] = 80, [StartGoldBonus] = 40 };
        public const int StartGold = 40;

        public sealed class CassettePack
        {
            public string Id;
            public int Cassettes;
            public string Price;
        }

        public static readonly IReadOnlyList<CassettePack> CassettePacks = new[]
        {
            new CassettePack { Id = "pack-small", Cassettes = 120, Price = "€0.99" },
            new CassettePack { Id = "pack-medium", Cassettes = 650, Price = "€4.99" },
            new CassettePack { Id = "pack-large", Cassettes = 1400, Price = "€9.99" },
        };
        public const string PacksNote = "Payments arrive with the store version";

        public const int FreeOfferCassettes = 30;

        public const int MaxReserveLives = 3;
        public const long LifeRechargeMs = 30L * 60L * 1000L;
        public const int ReserveLivesPerRun = 1;
    }
}
