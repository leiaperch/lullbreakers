using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>Les dix défis de champion (docs/mur-et-defis-spec.md, section 3.2). Valeurs [PLACEHOLDER] jusqu'à la mesure.</summary>
    public static class ChallengeRules
    {
        public const int FeedbackMax = 20;
        public const int GoLoudPerFight = 1;
        public const string RaspBannedCard = "unplugged";
        public const int KeenaDrawPenalty = 1;
        public const int LatheSlots = 1;
        public const int LatheExtraReplays = 1;
        public const int BodgeSmashFloor = 6;
        public const int BodgeRewardRounds = 2;
        public const int CrowdMax = 20;
        public const int CrowdFallPerHit = 2;
        public const int ChainMax = 5;
        public const int BreakdownFactor = 2;
        public const int ScreamExtra = 1;
        public const int TarryDelay = 1;
        public const double TarryFallFactor = 1.5;
        public const double CrankSampleShare = 1.0;
        public const int PagerPlugs = 2;
        public const int PagerTries = 10;
        /// <summary>Mélangé à la graine : les tirages de défi (les branchements de Pager) ne déplacent aucun autre tirage.</summary>
        public const uint Salt = 0x3c0a17;

        /// <summary>Nom du défi de chaque champion ; son dos de cartes est la récompense.</summary>
        public static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<string, string>
        {
            ["rasp"] = "Hunger Strike", ["keena"] = "Cities in Dust", ["lathe"] = "Head Like a Hole", ["bodge"] = "Smash It Up",
            ["rally"] = "Out of Step", ["mend"] = "My Curse", ["fray"] = "Misery Business", ["tarry"] = "Teardrop",
            ["crank"] = "Break Stuff", ["pager"] = "Firestarter",
        };

        /// <summary>Règle de chaque défi, en une phrase.</summary>
        public static readonly IReadOnlyDictionary<string, string> Texts = new Dictionary<string, string>
        {
            ["rasp"] = "One Go Loud per fight, but Feedback goes up to 20.",
            ["keena"] = "Discard your whole hand at the end of each turn, and draw one card fewer.",
            ["lathe"] = "The Machine has one slot, but its card plays twice each turn.",
            ["bodge"] = "Every card you play is smashed for the run (down to 6 cards), but each fight gives two rewards.",
            ["rally"] = "The Crowd goes up to 20, but each hit you take knocks 2 people down.",
            ["mend"] = "The Chain stops at 5, but Breakdown counts it double.",
            ["fray"] = "Your only attack rewards are Scream cards, and each Scream spends 1 more Heartache.",
            ["tarry"] = "Every card gets 1 more Delay, but everything that falls hits 50% harder.",
            ["crank"] = "Sampled cards don't stay past your turn, but they copy all of the damage.",
            ["pager"] = "At the start of each fight, 2 random effects plug in, on you or on the enemy.",
        };

        /// <summary>Accroches de la run d'histoire de chaque champion.</summary>
        public static readonly IReadOnlyDictionary<string, string> Hooks = new Dictionary<string, string>
        {
            ["rasp"] = "The city seized the pirate station. Nightjar is still inside.",
            ["keena"] = "Someone sings at the city's funerals in secret. Keena wants to find her before the guard does.",
            ["lathe"] = "A kid from Lathe's old line still works the foundry. Lathe goes back for him.",
            ["bodge"] = "The city will flatten the dump. Bodge's half-built instruments are still in there.",
            ["rally"] = "Her old unit is sent against a show. Rally wants them to lay down arms first.",
            ["mend"] = "Mend looks for the raided camp, and whoever found her there.",
            ["fray"] = "His little sister smiles for a living at Happy Plaza. Fray wants her to know she can stop.",
            ["tarry"] = "Ebbe picked up another sleepless voice calling from the city. Tarry goes to find them.",
            ["crank"] = "Crank just wants to take the parade apart and win the city over.",
            ["pager"] = "Lag found where one of the jailed pirates is kept. Pager goes for the first of many.",
        };

        /// <summary>`pool` sans les cartes que le défi du champion retire : Rasp perd Unplugged, Fray ne garde que ses attaques Scream.</summary>
        public static List<string> Pool(string champion, IEnumerable<string> pool)
        {
            Func<string, bool> removed = champion == "rasp" ? (Func<string, bool>)(id => id == RaspBannedCard)
                : champion == "fray" ? id => Cards.ById[id].Type == CardType.Attack && !Cards.ById[id].Scream
                : null;
            return removed == null ? pool.ToList() : pool.Where(id => !removed(id)).ToList();
        }
    }
}
