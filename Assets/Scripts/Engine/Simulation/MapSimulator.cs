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
        /// <summary>Le bot achète au receleur et tranche les événements (règles dans <see cref="MapSimulator"/>) ; faux = il les quitte sans rien faire.</summary>
        public bool UseShopAndEvents = true;
        /// <summary>Carte retirée au feu de camp, au receleur et au Repas ; null = ne jamais retirer (le feu de camp soigne toujours).</summary>
        public string CutVictim = "cover";
        /// <summary>Prend la meilleure carte proposée même si la liste de refus du bot du champion la rejette (cette liste vient de la run de 3 combats).</summary>
        public bool TakeAnyReward;
        /// <summary>Remplace la liste de refus du bot du champion ; null = la sienne.</summary>
        public ISet<string> RewardSkip;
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
        /// <summary>Pour une défaite : type d'étape et ennemis du combat perdu (vides pour une victoire).</summary>
        public StepType? DefeatStep;
        public string DefeatEnemies = "";
        /// <summary>Cartes et alliés pris en récompense, dans l'ordre.</summary>
        public List<string> Picks = new List<string>();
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
    /// Receleur : Rehearse sur une « cover » s'il y en a une et que l'or le paie ; puis achète l'allié, sinon la carte la plus chère qu'il peut payer, jusqu'à épuisement de l'or.
    /// Événements : Radio, Speaker et Cassette acceptés ; Jam si la Voix dépasse 60 % ; Contrôle payé si l'or le permet, sinon combat ; Repas : soin si la Voix est sous 75 %, sinon retrait d'une « cover », sinon soin.
    /// Pour les bots des champions, `ctx.Fight` vaut 0 (ordinaire), 1 (élite) ou 2 (boss), comme les trois combats de la run historique.
    /// </summary>
    public static class MapSimulator
    {
        private const double CampfireDoorVoiceRatio = 0.5;
        private const double FullRestVoiceRatio = 0.4;
        private const double RestVoiceRatio = 0.75;
        private const double JamVoiceRatio = 0.6;
        private const int OptionTake = 0;
        private const int OptionDecline = 1;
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
            if (!summary.Win && run.Combat != null)
            {
                summary.DefeatStep = run.StepType;
                summary.DefeatEnemies = string.Join("+", run.Combat.Snapshot().Enemies.Select(e => e.Name));
            }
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
                case MapStage.Reward: Claim(run, ctx, policy, summary); return true;
                case MapStage.Campfire: Camp(run, policy); return true;
                case MapStage.Halt: return Halt(run, ctx, policy, summary);
                case MapStage.Fence: return policy.UseShopAndEvents ? Shop(run, policy) : run.LeaveStep();
                case MapStage.Event: return policy.UseShopAndEvents ? PlayEvent(run, ctx, policy) : run.LeaveStep();
                default: return run.LeaveStep();
            }
        }

        /// <summary>Halte : la meilleure carte rare, sinon un allié, sinon deux retraits de « cover » (ou des premières cartes).</summary>
        private static bool Halt(MapRun run, SimContext ctx, MapBotPolicy policy, MapRunSummary summary)
        {
            var gifts = run.HaltGifts();
            int index = gifts.ToList().FindIndex(g => g.Enabled);
            if (index < 0) return run.LeaveHalt();
            run.ChooseHaltGift(index);
            if (run.HaltPhase == HaltPhases.Pick)
            {
                string pick = Simulator.ChooseReward(run.RewardChoices, ctx, ctx.Rng, true) ?? run.RewardChoices[0];
                summary.Picks.Add(pick);
                return run.PickHaltCard(pick);
            }
            while (run.Stage == MapStage.Halt && run.HaltPhase == HaltPhases.Remove)
                if (!run.HaltRemoveCard(CardToRemove(run, policy))) break;
            return run.Stage != MapStage.Halt || run.LeaveHalt();
        }

        private static bool Shop(MapRun run, MapBotPolicy policy)
        {
            var cover = run.Deck.FirstOrDefault(c => c.Id == policy.CutVictim);
            if (cover != null) run.BuyRehearse(cover.Uid);
            while (true)
            {
                int pick = BestPurchase(run);
                if (pick < 0 || !run.Buy(pick)) break;
            }
            return run.LeaveStep();
        }

        private static int BestPurchase(MapRun run)
        {
            int best = -1;
            for (int i = 0; i < run.Shop.Count; i++)
            {
                var item = run.Shop[i];
                if (item.Sold || item.Price > run.Gold) continue;
                if (best < 0 || Score(item) > Score(run.Shop[best])) best = i;
            }
            return best;
        }

        private static int Score(ShopItem item) => item.Kind == ShopKind.Ally ? int.MaxValue : item.Price;

        private static bool PlayEvent(MapRun run, SimContext ctx, MapBotPolicy policy)
        {
            if (run.EventPhase == EventPhases.PickCard) return run.PickEventCard(Simulator.ChooseReward(run.RewardChoices, ctx, ctx.Rng));
            if (run.EventPhase == EventPhases.RemoveCard) return run.EventRemoveCard(CardToRemove(run, policy));
            return run.ChooseEventOption(EventOption(run, policy));
        }

        private static int EventOption(MapRun run, MapBotPolicy policy)
        {
            double ratio = (double)run.Voice / run.MaxVoice;
            switch (run.EventId)
            {
                case EventIds.Jam: return ratio > JamVoiceRatio ? OptionTake : OptionDecline;
                case EventIds.Control: return run.Gold >= run.Config.ControlFee ? OptionTake : OptionDecline;
                case EventIds.Meal: return ratio < RestVoiceRatio || !run.Deck.Any(c => c.Id == policy.CutVictim) ? OptionTake : OptionDecline;
                default: return OptionTake;
            }
        }

        private static string CardToRemove(MapRun run, MapBotPolicy policy) => (run.Deck.FirstOrDefault(c => c.Id == policy.CutVictim) ?? run.Deck[0]).Uid;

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

        private static void Claim(MapRun run, SimContext ctx, MapBotPolicy policy, MapRunSummary summary)
        {
            var kind = run.PendingReward.Reward;
            if (kind == RewardKind.Card || kind == RewardKind.Ally)
            {
                string pick = Simulator.ChooseReward(run.RewardChoices, ctx, ctx.Rng, policy.TakeAnyReward, policy.RewardSkip);
                if (pick != null) summary.Picks.Add(pick);
                run.ClaimReward(pick);
            }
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

        private static void Camp(MapRun run, MapBotPolicy policy)
        {
            double ratio = (double)run.Voice / run.MaxVoice;
            bool done = false;
            if (ratio <= FullRestVoiceRatio && run.Gold >= run.FullRestCost) done = run.FullRest();
            else if (ratio >= RestVoiceRatio && policy.CutVictim != null) done = run.Cut(policy.CutVictim);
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
