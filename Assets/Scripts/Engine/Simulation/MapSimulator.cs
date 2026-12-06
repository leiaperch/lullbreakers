using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine.Simulation
{
    /// <summary>Réglages du bot sur la carte, en plus du SimContext du champion.</summary>
    public sealed class MapBotPolicy
    {
        /// <summary>Choisit les portes d'élite quand elles sont offertes (variante gourmande) ; par défaut les évite.</summary>
        public bool PreferElite;
        /// <summary>Voix de départ, pour estimer la durée « pleine longueur » sans que la défaite coupe la run ; null = départ normal.</summary>
        public int? StartVoice;
        public MapConfig Config = MapConfig.Default;
    }

    public sealed class MapRunSummary
    {
        public bool Win;
        public int Combats;
        public int Elites;
        public int Turns;
        public int District;
        public int Crossroad;
        public int Gold;
        public int Voice;
        public List<FightResult> Fights = new List<FightResult>();
    }

    /// <summary>Durée moyenne d'une série de runs sur la carte, en combats et en tours.</summary>
    public sealed class MapDuration
    {
        public int Runs;
        public double WinRate;
        public double CombatsAll;
        public double TurnsAll;
        public double CombatsWon;
        public double TurnsWon;
    }

    /// <summary>
    /// Le bot traverse la carte de run. Règle de porte, par ordre : feu de camp si la Voix est à 50 % du maximum ou moins ;
    /// sinon combat à carte, puis combat à or, puis combat à Voix, puis événement, receleur, feu de camp ; l'élite en dernier (ou en premier avec PreferElite).
    /// Feu de camp : repos complet si l'or le paie et Voix à 40 % ou moins, repos si Voix sous 75 %, sinon coupe de « cover » (repos s'il n'y en a plus).
    /// Pour les bots des champions, `ctx.Fight` vaut 0 (ordinaire), 1 (élite) ou 2 (boss), comme les trois combats de la run historique.
    /// </summary>
    public static class MapSimulator
    {
        private const double CampfireDoorVoiceRatio = 0.5;
        private const double FullRestVoiceRatio = 0.4;
        private const double RestVoiceRatio = 0.75;
        private const string CutVictim = "cover";
        private const int FightOrdinary = 0;
        private const int FightElite = 1;
        private const int FightBoss = 2;
        private const int GuardSteps = 2000;

        public static MapRunSummary PlayRun(uint seed, SimContext baseContext, MapBotPolicy policy = null)
        {
            policy = policy ?? new MapBotPolicy();
            var run = new MapRun(seed, baseContext.Champion, policy.Config, startVoice: policy.StartVoice);
            var ctx = baseContext.Clone();
            ctx.Rng = new Rng(seed ^ Simulator.BotSeedMask);
            var summary = new MapRunSummary();
            for (int guard = 0; guard < GuardSteps && run.Stage != MapStage.End; guard++)
            {
                if (!Step(run, ctx, policy, summary)) break;
            }
            summary.Win = run.Result == "victory";
            summary.District = System.Math.Min(run.District + 1, policy.Config.DistrictCount);
            summary.Crossroad = run.Crossroad;
            summary.Gold = run.Gold;
            summary.Voice = run.Voice;
            return summary;
        }

        private static bool Step(MapRun run, SimContext ctx, MapBotPolicy policy, MapRunSummary summary)
        {
            switch (run.Stage)
            {
                case MapStage.Crossroad: return run.ChooseDoor(ChooseDoor(run, policy));
                case MapStage.Combat: return Fight(run, ctx, summary);
                case MapStage.Reward: Claim(run, ctx); return true;
                case MapStage.Campfire: Camp(run); return true;
                default: return run.LeaveStep();
            }
        }

        private static bool Fight(MapRun run, SimContext ctx, MapRunSummary summary)
        {
            ctx.Fight = run.StepType == StepType.Boss ? FightBoss : run.StepType == StepType.Elite ? FightElite : FightOrdinary;
            ctx.SmashedBefore = run.SmashedIds.Count;
            int voiceIn = run.Combat.Voice;
            var result = Simulator.PlayFight(run.Combat, ctx, new SimStats());
            result.VoiceIn = voiceIn;
            summary.Fights.Add(result);
            summary.Combats += 1;
            summary.Turns += result.Turns;
            if (run.StepType == StepType.Elite) summary.Elites += 1;
            if (run.Combat.Result == null) return false;
            return run.FinishCombat();
        }

        private static void Claim(MapRun run, SimContext ctx)
        {
            var kind = run.PendingReward.Reward;
            if (kind == RewardKind.Card || kind == RewardKind.Ally)
                run.ClaimReward(Simulator.ChooseReward(run.RewardChoices, ctx, ctx.Rng));
            else run.ClaimReward();
        }

        private static int ChooseDoor(MapRun run, MapBotPolicy policy)
        {
            var doors = run.Doors;
            double ratio = (double)run.Voice / run.MaxVoice;
            int best = 0, bestRank = int.MaxValue;
            for (int i = 0; i < doors.Count; i++)
            {
                int rank = DoorRank(doors[i], ratio, policy);
                if (rank < bestRank) { best = i; bestRank = rank; }
            }
            return best;
        }

        private static int DoorRank(Door door, double voiceRatio, MapBotPolicy policy)
        {
            if (door.Type == StepType.Campfire && voiceRatio <= CampfireDoorVoiceRatio) return -2;
            if (door.Type == StepType.Elite) return policy.PreferElite ? -1 : 90;
            switch (door.Type)
            {
                case StepType.Combat: return door.Reward == RewardKind.Card ? 0 : door.Reward == RewardKind.Gold ? 1 : 2;
                case StepType.Event: return 3;
                case StepType.Fence: return 4;
                default: return 5;
            }
        }

        private static void Camp(MapRun run)
        {
            double ratio = (double)run.Voice / run.MaxVoice;
            bool done = false;
            if (ratio <= FullRestVoiceRatio && run.Gold >= run.FullRestCost) done = run.FullRest();
            else if (ratio >= RestVoiceRatio) done = run.Cut(CutVictim);
            if (!done) run.Rest();
            run.LeaveCampfire();
        }

        public static List<MapRunSummary> Series(SimContext ctx, int count, MapBotPolicy policy = null) =>
            Enumerable.Range(0, count).Select(i => PlayRun((uint)(Simulator.FirstSeed + i), ctx, policy)).ToList();

        public static MapDuration Duration(IReadOnlyList<MapRunSummary> runs)
        {
            var won = runs.Where(r => r.Win).ToList();
            return new MapDuration
            {
                Runs = runs.Count,
                WinRate = runs.Count == 0 ? 0 : (double)won.Count / runs.Count,
                CombatsAll = Mean(runs, r => r.Combats),
                TurnsAll = Mean(runs, r => r.Turns),
                CombatsWon = Mean(won, r => r.Combats),
                TurnsWon = Mean(won, r => r.Turns),
            };
        }

        private static double Mean(IReadOnlyList<MapRunSummary> runs, System.Func<MapRunSummary, int> pick) =>
            runs.Count == 0 ? 0 : runs.Average(r => (double)pick(r));
    }
}
