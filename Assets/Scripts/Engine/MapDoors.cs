using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>Une porte : son type et ce qu'on y gagne, rien sur la suite.</summary>
    public sealed class Door
    {
        public StepType Type;
        public RewardKind Reward;
        /// <summary>Montant de la récompense quand c'est de l'or ou de la Voice ; 0 sinon.</summary>
        public int Amount;

        public bool SameAs(Door other) => Type == other.Type && Reward == other.Reward;

        public override string ToString() => $"{Type}/{Reward}";
    }

    /// <summary>Tirage des portes d'un carrefour, avec les règles de la spec : jamais deux portes identiques, pas de receleur deux carrefours de suite, élite garantie dans la fenêtre.</summary>
    public static class MapDoors
    {
        private const int MaxRedraws = 200;

        /// <summary>Choisit la position (à partir de 1) du carrefour où l'élite est garantie, dans la fenêtre bornée au quartier.</summary>
        public static int PickEliteCrossroad(MapConfig config, Rng rng)
        {
            int first = Math.Max(1, config.EliteWindowFirst);
            int last = Math.Min(config.CrossroadsPerDistrict, config.EliteWindowLast);
            if (last < first) throw new InvalidOperationException($"fenêtre d'élite vide : {config.EliteWindowFirst} à {config.EliteWindowLast} pour {config.CrossroadsPerDistrict} carrefours");
            return first + rng.Int(last - first + 1);
        }

        /// <summary>Tire les portes du carrefour `position` (à partir de 1). `previousHadFence` interdit le receleur ici.</summary>
        public static List<Door> Draw(MapConfig config, Rng rng, int position, bool previousHadFence, int eliteCrossroad)
        {
            int count = rng.Weighted(config.DoorCountWeights);
            var doors = new List<Door>();
            for (int tries = 0; doors.Count < count; tries++)
            {
                if (tries > MaxRedraws) throw new InvalidOperationException("tirage des portes : trop de portes identiques");
                var door = DrawOne(config, rng, position, previousHadFence);
                if (!doors.Any(d => d.SameAs(door))) doors.Add(door);
            }
            if (position == eliteCrossroad && !doors.Any(d => d.Type == StepType.Elite))
                doors[rng.Int(doors.Count)] = Describe(config, rng, StepType.Elite);
            return doors;
        }

        private static Door DrawOne(MapConfig config, Rng rng, int position, bool previousHadFence)
        {
            StepType type = StepType.Combat;
            if (position > config.CombatOnlyCrossroads)
            {
                var weights = config.DoorTypeWeights.Where(w => !(previousHadFence && w.Value == StepType.Fence)).ToList();
                type = rng.Weighted(weights);
            }
            return Describe(config, rng, type);
        }

        private static Door Describe(MapConfig config, Rng rng, StepType type)
        {
            switch (type)
            {
                case StepType.Combat:
                    var kind = rng.Weighted(config.CombatRewardWeights);
                    return new Door { Type = type, Reward = kind, Amount = AmountOf(config, kind) };
                case StepType.Elite:
                    var eliteKind = rng.Weighted(config.EliteRewardWeights);
                    return new Door { Type = type, Reward = eliteKind, Amount = AmountOf(config, eliteKind) };
                default:
                    return new Door { Type = type, Reward = RewardKind.None };
            }
        }

        private static int AmountOf(MapConfig config, RewardKind kind)
        {
            switch (kind)
            {
                case RewardKind.Gold: return config.CombatGold;
                case RewardKind.Voice: return config.VoiceHeal;
                default: return 0;
            }
        }
    }
}
