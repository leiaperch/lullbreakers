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
        public const int SiltFuryActions = 1;
        public const int SiltFuryMalus = 17;
        /// <summary>Mélangé à la graine : les tirages de défi (les branchements de Pager) ne déplacent aucun autre tirage.</summary>
        public const uint Salt = 0x3c0a17;

        /// <summary>Nom du défi de chaque champion ; son dos de cartes est la récompense.</summary>
        public static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<string, string>
        {
            ["rasp"] = "Hunger Strike", ["keena"] = "Cities in Dust", ["lathe"] = "Head Like a Hole", ["bodge"] = "Smash It Up",
            ["rally"] = "Out of Step", ["mend"] = "My Curse", ["fray"] = "Misery Business", ["tarry"] = "Teardrop",
            ["crank"] = "Break Stuff", ["pager"] = "Firestarter", ["silt"] = "Death Penalty",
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
            ["silt"] = $"An enemy that was bogged down breaks free furious, and acts twice on the next turn. Its second attack deals {SiltFuryMalus} less.",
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
            ["silt"] = "The patrol caught up with him. Silt is locked in the barracks and has to walk back out.",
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

    /// <summary>Les dix seconds défis de champion (proto : CHALLENGE2_RULES et constantes *_C2_*). Chiffres validés par Léïa le 12 décembre 2026.</summary>
    public static class Challenge2Rules
    {
        public const int RaspBlastAt = 7;
        public const int RaspBlastDamage = 8;
        public const int KeenaCorrosionStep = 3;
        public const int KeenaCorrosionDamage = 1;
        public const int KeenaChoirPerGain = 2;
        public const int LatheSlotsPerEnemy = 1;
        public const int BodgeDeadlineTurn = 4;
        public const int BodgeVoiceLoss = 10;
        public const int RallyStartCrowd = 1;
        public const int MendSpendAt = 5;
        public const int MendHealPerLink = 2;
        public const int MendBracePerLink = 3;
        public const int FrayMaxVoiceLoss = 1;
        public const int FrayMaxVoiceFloor = 1;
        public const int FrayScreamHeal = 2;
        public const int TarryDelay = 1;
        public const int TarryEnemyBrace = 3;
        public const double CrankSampleShare = 0.1;
        public const int PagerRackSize = 2;
        public const int PagerLevelMax = 4;
        public const int SiltLoneWear = 2;
        public const double SiltDriftShare = 0.5;
        public static readonly IReadOnlyDictionary<string, string> Names = new Dictionary<string, string>
        {
            ["rasp"] = "Black Hole Sun", ["keena"] = "This Corrosion", ["lathe"] = "The Hand That Feeds", ["bodge"] = "Blitzkrieg Bop",
            ["rally"] = "Bulls on Parade", ["mend"] = "Shadow Moses", ["fray"] = "Sugar, We're Goin Down", ["tarry"] = "Angel",
            ["crank"] = "Freak on a Leash", ["pager"] = "Breathe", ["silt"] = "Planet Caravan",
        };

        /// <summary>Règle de chaque second défi, en une phrase ; les chiffres viennent des constantes.</summary>
        public static readonly IReadOnlyDictionary<string, string> Texts = new Dictionary<string, string>
        {
            ["rasp"] = $"Feedback carries over between fights, and at {RaspBlastAt} without a Go Loud this turn it blasts you for {RaspBlastDamage}.",
            ["keena"] = $"At the end of each turn, the discard pile hurts you for {KeenaCorrosionDamage} Voice per {KeenaCorrosionStep} cards, but every Choir you gain counts twice.",
            ["lathe"] = "Each living enemy blocks a slot of the Machine, and a fallen enemy frees it.",
            ["bodge"] = $"From the end of turn {BodgeDeadlineTurn}, you lose {BodgeVoiceLoss} Voice at the end of every turn.",
            ["rally"] = $"The Crowd starts every fight at {RallyStartCrowd}, and nobody gets back up.",
            ["mend"] = $"No Breakdowns, and at Chain {MendSpendAt} it spends itself: Clean heals {MendHealPerLink} per link, Scream gives {MendBracePerLink} Brace per link.",
            ["fray"] = $"You lose {FrayMaxVoiceLoss} max Voice after each won fight, and each Scream card heals {FrayScreamHeal} Voice.",
            ["tarry"] = $"Every star falls {TarryDelay} turn later, and each star set gives every enemy {TarryEnemyBrace} Brace.",
            ["crank"] = $"Sample costs no Beat, but each Sampled card hits a random enemy for {(int)Math.Round(CrankSampleShare * 100)}% of the copied attack.",
            ["pager"] = $"The Rack has {PagerRackSize} slots, but every effect and filter can reach level {PagerLevelMax}.",
            ["silt"] = $"Each turn, {(int)Math.Round(SiltDriftShare * 100)}% of the Sludge of every enemy drifts onto the next one and the rest is lost, while a lone enemy loses {SiltLoneWear} Sludge instead of 1.",
        };

        /// <summary>Le second défi retire de la réserve et du deck de départ les cartes Breakdown de Mend.</summary>
        public static List<string> Pool(string champion, IEnumerable<string> pool) =>
            champion == "mend" ? pool.Where(id => !Cards.ById[id].Breakdown).ToList() : pool.ToList();
    }
}
