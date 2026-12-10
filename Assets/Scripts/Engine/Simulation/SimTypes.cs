using System.Collections.Generic;

namespace Lullbreakers.Engine.Simulation
{
    /// <summary>Compteurs d'un combat que le bot met à jour en jouant.</summary>
    public sealed class FightTally
    {
        public int Triggers;
        public int Cards;
        public int Falls;
        public int Lifted;
        public int Chants;
        public int CrowdSum;
        public int EndTurns;
        public double LastFallTurn = double.NegativeInfinity;
    }

    public sealed class SimStats
    {
        public int Turns;
        public int FullBars;
        public List<int> Releases = new List<int>();
        public Dictionary<string, int> Plays = new Dictionary<string, int>();
        public FightTally Fight = new FightTally();

        public void CountPlay(string id)
        {
            Plays.TryGetValue(id, out int n);
            Plays[id] = n + 1;
        }
    }

    /// <summary>Réglages d'une série de runs ; mêmes champs que le `ctx` de simulate.js.</summary>
    public sealed class SimContext
    {
        public string Champion = "rasp";
        public IChampionBot Bot;
        /// <summary>"bot" ou "random".</summary>
        public string Play = "bot";
        /// <summary>"tier", "random" ou "skip".</summary>
        public string Reward = "tier";
        /// <summary>"smart", "rehearse" ou "rest".</summary>
        public string Camp = "smart";
        public string Victim;
        public bool Draft;
        public int Threshold = 6;
        public double DefWeight = 1.1;
        public bool Classic;
        public Rng Rng;
        public int Fight;
        public int SmashedBefore;
        public double Incoming;
        /// <summary>Cartes déjà jouées ce tour, et l'id de la dernière ; lus par le bot à enregistrement.</summary>
        public int PlayedThisTurn;
        public string LastCard;

        public SimContext Clone() => (SimContext)MemberwiseClone();
    }

    public sealed class FightResult
    {
        public int Turns;
        public int Lost;
        public int? FirstLost;
        public string Result;
        public int Choir;
        public int Requiems;
        public int RequiemCards;
        public int Falls;
        public int Lifted;
        public int Chants;
        public int CrowdSum;
        public int EndTurns;
        public int VoiceIn;
        public bool Both;
        public string Comp;
    }

    public sealed class RunSummary
    {
        public bool Win;
        public List<FightResult> Fights = new List<FightResult>();
        public List<string> Picks = new List<string>();
        public SimStats Stats;
        public int Voice;
    }

    /// <summary>Ce qu'un champion ajoute au bot commun : sa manière de jouer un tour, de répondre à un choix et de choisir ses récompenses.</summary>
    public interface IChampionBot
    {
        void PlayTurn(Combat combat, SimContext ctx, SimStats stats);
        string PickChoice(Combat combat, Snapshot snap, SimContext ctx);
        IReadOnlyList<string> RewardPriority { get; }
        ISet<string> RewardSkip { get; }
        /// <summary>Priorité provisoire de Rally ; null pour les autres.</summary>
        IReadOnlyList<string> DraftPriority { get; }
    }
}
