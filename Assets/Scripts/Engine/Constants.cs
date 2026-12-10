using System.Collections.Generic;

namespace Lullbreakers.Engine
{
    /// <summary>Valeurs de réglage lues par le moteur, l'interface ou l'audio. Portées telles quelles de constants.js.</summary>
    public static class Constants
    {
        public const int StartVoice = 60;
        public const int MaxVoice = 60;
        private static readonly Dictionary<string, int> ChampionVoice = new Dictionary<string, int> { { "mend", 78 }, { "pager", 69 }, { "rasp", 69 }, { "fray", 78 } };

        /// <summary>Voice de départ et maximale d'un champion : sa valeur propre, sinon <see cref="MaxVoice"/>.</summary>
        public static int VoiceOf(string champion) => ChampionVoice.TryGetValue(champion, out int voice) ? voice : MaxVoice;
        public const int BeatsPerTurn = 4;
        public const int HandSize = 5;
        public const int FullBarMinSpend = 4;
        public const int AccentDraw = 1;

        public const int FeedbackMax = 10;
        public const int GoLoudMultiplier = 2;
        public const int OverloadFactor = 2;
        public const int EverySpeakerReleases = 2;
        public const int QuietPlayFeedback = 1;

        public const double CrackFactor = 1.5;
        public const double MuteFactor = 0.75;
        public const double MuffleFactor = 0.5;
        public const int LullMaxPerTurn = 2;

        public const int AllyTargetOneIn = 3;
        public const int WhistleMaxCalls = 2;
        public const int EvictionStaticCount = 2;
        public const int BailiffEvictionBelow = 60;

        public const int RestHeal = 18;
        /// <summary>Part de la Voice max avec laquelle une vie en plus relève le champion, arrondie au-dessus.</summary>
        public const double ReviveShare = 0.25;
        public const int RewardChoices = 3;
        public const int StartGold = 40;
        public const int GoldPerFight = 30;
        public const int ShopStockSize = 5;
        public const double ShopAllyChance = 0.5;
        public const int ShopAllyPrice = 120;
        public const int ShopPiecePrice = 50;
        /// <summary>Taille du deck en dessous de laquelle Hock refuse de racheter une carte (plancher à 6, comme Bodge).</summary>
        public const int ShopPieceMinDeck = 6;
        public static readonly IReadOnlyDictionary<Rarity, int> ShopPrices = new Dictionary<Rarity, int>
        {
            { Rarity.Common, 40 }, { Rarity.Uncommon, 70 }, { Rarity.Rare, 110 },
        };

        public const int LogLimit = 80;

        /// <summary>Taille maximale d'une main quand un effet y ajoute une carte ; le surplus part à la défausse.</summary>
        public const int MaxHand = 10;
        /// <summary>Un Smash qui ramènerait le deck de la run à cette taille ou moins brûle la carte au lieu de la retirer.</summary>
        public const int SmashFloor = 5;

        /// <summary>Foule de Rally : les gens debout et les tombés se partagent ce plafond.</summary>
        public const int CrowdMax = 10;
        /// <summary>Plafond de la Chain de Mend.</summary>
        public const int ChainMax = 6;
        /// <summary>Une carte `Dismissable` ne prend qu'un ennemi non boss ayant cette Voice ou moins.</summary>
        public const int DismissMaxVoice = 15;

        public static readonly IReadOnlyList<(Rarity Rarity, int Weight)> RarityWeights = new[]
        {
            (Rarity.Common, 60),
            (Rarity.Uncommon, 30),
            (Rarity.Rare, 10),
        };
    }

    /// <summary>Natures du choix laissé au joueur par un effet de carte (`snapshot.Choice.Kind`).</summary>
    public static class ChoiceKinds
    {
        public const string Discard = "discard";
        public const string BurnHand = "burnHand";
        public const string ReturnBurned = "returnBurned";
        public const string Machine = "machine";
        public const string DrawTop = "drawTop";
        public const string DrawPile = "drawPile";
        public const string SmashHand = "smashHand";
        public const string Remix = "remix";
        public const string Rack = "rack";
    }
}
