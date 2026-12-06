using System.Collections.Generic;

namespace Lullbreakers.Engine
{
    public enum StepType { Combat, Elite, Campfire, Fence, Event, Boss }

    public enum RewardKind { None, Card, Ally, Voice, Gold }

    /// <summary>
    /// Table de config unique de la carte de run (docs/carte-de-run.md du prototype).
    /// Décidé : carrefours par quartier (8 aujourd'hui), 3 quartiers, 2 ou 3 portes, fenêtre de l'élite, Rest 25 %, Full Rest contre de l'or.
    /// Tout le reste vient de la section « Propositions du 2026-12-06, à valider » et reste un [PLACEHOLDER].
    /// </summary>
    public sealed class MapConfig
    {
        /// <summary>Décidé : N carrefours par quartier, 8 aujourd'hui ; la spec propose 5 après chronométrage, à trancher.</summary>
        public int CrossroadsPerDistrict = 8;
        /// <summary>Décidé : The Outskirts, The Works, The Core.</summary>
        public int DistrictCount = 3;
        /// <summary>Décidé : première et dernière position (1 pour le premier carrefour) de la fenêtre où une porte d'élite est garantie.</summary>
        public int EliteWindowFirst = 4;
        public int EliteWindowLast = 7;

        /// <summary>[PLACEHOLDER] Poids du nombre de portes ; la spec décide seulement « 2 ou 3 ».</summary>
        public IReadOnlyList<(int Value, int Weight)> DoorCountWeights = new[] { (2, 50), (3, 50) };
        /// <summary>[PLACEHOLDER] Les premiers carrefours d'un quartier ne proposent que des combats.</summary>
        public int CombatOnlyCrossroads = 2;
        /// <summary>[PLACEHOLDER] Poids des types de porte aux autres carrefours ; l'élite n'y vient que par la garantie de la fenêtre.</summary>
        public IReadOnlyList<(StepType Value, int Weight)> DoorTypeWeights = new[]
        {
            (StepType.Combat, 50), (StepType.Event, 25), (StepType.Fence, 15), (StepType.Campfire, 10),
        };
        /// <summary>[PLACEHOLDER] Récompense affichée d'une porte de combat ordinaire.</summary>
        public IReadOnlyList<(RewardKind Value, int Weight)> CombatRewardWeights = new[]
        {
            (RewardKind.Card, 50), (RewardKind.Gold, 30), (RewardKind.Voice, 20),
        };
        /// <summary>[PLACEHOLDER] Récompense affichée d'une porte d'élite.</summary>
        public IReadOnlyList<(RewardKind Value, int Weight)> EliteRewardWeights = new[]
        {
            (RewardKind.Ally, 40), (RewardKind.Card, 60),
        };

        /// <summary>[PLACEHOLDER] Or au départ d'une run.</summary>
        public int StartGold = 0;
        /// <summary>[PLACEHOLDER] Or d'une porte de combat dont la récompense est de l'or.</summary>
        public int CombatGold = 30;
        /// <summary>[PLACEHOLDER] Or ajouté à toute victoire d'élite, en plus de sa récompense.</summary>
        public int EliteGold = 50;
        /// <summary>[PLACEHOLDER] Or versé par la victoire d'un boss de quartier.</summary>
        public int BossGold = 80;
        /// <summary>[PLACEHOLDER] Soins d'une porte de Voice.</summary>
        public int VoiceHeal = 6;
        /// <summary>[PLACEHOLDER] Voice maximale gagnée avec une porte de Voice.</summary>
        public int VoiceMaxBonus = 6;

        /// <summary>Rest rend ce pourcentage de la Voice maximale (25 % dans la spec, marqué [PLACEHOLDER]).</summary>
        public int RestPercent = 25;
        /// <summary>Full Rest coûte Voice maximale × ce facteur en or (5 dans la spec, marqué [PLACEHOLDER] ; la proposition du 2026-12-06 suggère 2).</summary>
        public int FullRestCostFactor = 5;

        public static MapConfig Default => new MapConfig();
    }
}
