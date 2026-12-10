using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine.Simulation
{
    public static class SimBots
    {
        public static IChampionBot For(string champion)
        {
            switch (champion)
            {
                case "rasp": return new RaspBot();
                case "keena": return new KeenaBot();
                case "lathe": return new LatheBot();
                case "bodge": return new BodgeBot();
                case "rally": return new RallyBot();
                case "mend": return new MendBot();
                default: return BenchBots.For(champion) ?? throw new ArgumentException($"Champion inconnu : {champion}");
            }
        }
    }

    /// <summary>
    /// Port de tools/simulate.js (proto) : un bot à heuristiques joue des runs complètes sur le moteur.
    /// Seuls le bot, la boucle de run et le choix de récompense sont portés ; les tableaux de rapport restent côté JS.
    /// </summary>
    public static class Simulator
    {
        public const int MaxTurns = 60;
        public const uint BotSeedMask = 0x5bd1e995;
        public const int FirstSeed = 1000;
        public const int SmartRestBelowVoice = 45;
        private const string DefaultVictim = "cover";
        private static readonly string[] MachineCombo = { "marchOfThePresses", "theOldBreaker" };

        public static SimContext NewContext(string champion) => new SimContext { Champion = champion, Bot = SimBots.For(champion) };

        /// <summary>Un joueur qui joue toute carte légale sur n'importe quel ennemi et répond au hasard : le plancher de la difficulté.</summary>
        private static void PlayRandomTurn(Combat combat, SimContext ctx, SimStats stats)
        {
            for (int guard = 0; guard < BotKit.TurnGuard && combat.Result == null; guard++)
            {
                BotKit.ResolveChoices(combat, ctx, stats);
                if (combat.Result != null) break;
                var snap = combat.Snapshot();
                var playable = snap.Hand.Where(c => c.Playable).ToList();
                if (playable.Count == 0) break;
                var card = playable[ctx.Rng.Int(playable.Count)];
                var targets = card.Id == "joinUs" ? snap.Enemies.Where(e => e.Dismissable).ToList() : snap.Enemies.ToList();
                var target = targets.Count > 0 ? targets[ctx.Rng.Int(targets.Count)] : null;
                var res = combat.PlayCard(card.Uid, target?.Uid);
                if (!res.Ok) continue;
                BotKit.TallyRequiems(res.Events, stats.Fight);
                stats.CountPlay(card.Id);
            }
            BotKit.ResolveChoices(combat, ctx, stats);
        }

        private static void PlayTurn(Combat combat, SimContext ctx, SimStats stats)
        {
            if (ctx.Play == "random") PlayRandomTurn(combat, ctx, stats);
            else ctx.Bot.PlayTurn(combat, ctx, stats);
        }

        /// <summary>Joue un combat jusqu'au bout ; renvoie les tours, la Voice perdue et les compteurs.</summary>
        public static FightResult PlayFight(Combat combat, SimContext ctx, SimStats stats)
        {
            int start = combat.Voice;
            var fight = new FightTally();
            int? firstLost = null;
            stats.Fight = fight;
            while (combat.Result == null && combat.Turn < MaxTurns)
            {
                PlayTurn(combat, ctx, stats);
                if (combat.Result != null) break;
                if (ctx.Champion == "rally") fight.CrowdSum += Convert.ToInt32(combat.Snapshot().Champion["crowd"]);
                fight.EndTurns += 1;
                var end = combat.EndTurn();
                stats.Turns += 1;
                if (end.FullBar) stats.FullBars += 1;
                BotKit.TallyRally(end.Events, fight, combat.Turn);
                BotKit.TallyEvents(combat.EnemyPhase().Events, fight, combat.Turn);
                if (firstLost == null) firstLost = start - combat.Voice;
                if (combat.Result != null) break;
                BotKit.TallyEvents(combat.StartTurn().Events, fight, combat.Turn);
            }
            return new FightResult
            {
                Turns = combat.Turn, Lost = start - combat.Voice, FirstLost = firstLost, Result = combat.Result ?? "lost",
                Choir = (int)BotKit.Num(combat.Snapshot().Champion, "choir"), Requiems = fight.Triggers, RequiemCards = fight.Cards,
                Falls = fight.Falls, Lifted = fight.Lifted, Chants = fight.Chants, CrowdSum = fight.CrowdSum, EndTurns = fight.EndTurns,
            };
        }

        public static string ChooseReward(Run run, SimContext ctx, Rng rng) => ChooseReward(run.Rewards, ctx, rng);

        /// <summary>Choisit parmi `options` selon la politique de récompense du contexte ; null pour refuser.</summary>
        public static string ChooseReward(IReadOnlyList<string> options, SimContext ctx, Rng rng, bool ignoreSkip = false, ISet<string> skipOverride = null)
        {
            if (ctx.Reward == "skip") return null;
            if (ctx.Reward == "random") return options[rng.Int(options.Count)];
            var order = ctx.Draft ? ctx.Bot.DraftPriority : ctx.Bot.RewardPriority;
            var skip = ctx.Draft || ignoreSkip ? new HashSet<string>() : skipOverride ?? ctx.Bot.RewardSkip;
            var kept = options.Where(id => !skip.Contains(id)).ToList();
            if (kept.Count == 0) return null;
            return kept.OrderBy(id => BotKit.IndexOf(order, id)).First();
        }

        private static void Campfire(Run run, SimContext ctx)
        {
            bool rehearse = ctx.Camp == "rehearse" || (ctx.Camp == "smart" && run.Voice >= SmartRestBelowVoice);
            if (rehearse)
            {
                string victimId = ctx.Victim ?? DefaultVictim;
                var victim = run.Deck.FirstOrDefault(c => c.Id == victimId) ?? run.Deck[0];
                run.Rehearse(victim.Uid);
            }
            else run.Rest();
            run.LeaveCampfire();
        }

        private static bool HasMachineCombo(IReadOnlyList<DeckEntry> deck) => MachineCombo.All(id => deck.Any(c => c.Id == id));

        /// <summary>Joue une run complète ; une limite de tours atteinte compte comme une défaite.</summary>
        public static RunSummary PlayRun(uint seed, SimContext baseContext)
        {
            var run = new Run(new RunOptions
            {
                Seed = seed, Champion = baseContext.Champion,
                Encounters = baseContext.Classic ? Enemies.ClassicEncounters.Select(f => (IReadOnlyList<string>)f).ToList() : null,
            });
            var ctx = baseContext.Clone();
            ctx.Rng = new Rng(seed ^ BotSeedMask);
            var summary = new RunSummary { Stats = new SimStats() };
            while (run.Result == null)
            {
                if (run.Stage == RunStage.Combat)
                {
                    int voiceIn = run.Combat.Voice;
                    bool both = HasMachineCombo(run.Deck);
                    ctx.Fight = run.Fight.Value;
                    ctx.SmashedBefore = run.SmashedIds.Count;
                    var f = PlayFight(run.Combat, ctx, summary.Stats);
                    f.VoiceIn = voiceIn;
                    f.Both = both;
                    f.Comp = string.Join(" + ", run.Encounters[run.Fight.Value]);
                    summary.Fights.Add(f);
                    if (run.Combat.Result == null) break;
                    run.FinishCombat();
                }
                else if (run.Stage == RunStage.Reward)
                {
                    string pick = ChooseReward(run, ctx, ctx.Rng);
                    if (pick != null) summary.Picks.Add(pick);
                    run.PickReward(pick);
                }
                else if (run.Stage == RunStage.Shop) run.LeaveShop();
                else if (run.Stage == RunStage.Campfire) Campfire(run, ctx);
            }
            summary.Win = run.Result == "victory";
            summary.Voice = run.Voice;
            return summary;
        }

        public static List<RunSummary> Series(SimContext ctx, int count) =>
            Enumerable.Range(0, count).Select(i => PlayRun((uint)(FirstSeed + i), ctx)).ToList();
    }
}
