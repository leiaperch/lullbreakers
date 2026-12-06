using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lullbreakers.Engine.Simulation
{
    /// <summary>Le bot de Lathe : remplit la Machine, joue la meilleure carte par Beat, choisit dans la Machine et la pioche.</summary>
    public sealed class LatheBot : IChampionBot
    {
        private const double LoopFillValue = 2.5;
        private const int NearlyFullGap = 1;
        private const int LeverMinCards = 3;
        private const int WalkoutMinCards = 3;
        private const int LowEnemyVoice = 12;
        private const double FallbackScore = 0.4;
        private const double OffTheClockScore = 4;
        private const int OffTheClockMaxLoops = 1;
        private const double ClockInScore = 3;
        private const double MarkedDeckScore = 2;
        private const double AnthemScore = 15;
        private const double AllyFreeScore = 14;
        private const double AllyBusyScore = 2;
        private const double SpannerScore = 2;
        private const double NoMachineScore = -1;
        private const int NoisewallDamage = 3;
        private const int OvertimeBase = 5;
        private const int OvertimePerCard = 3;
        private const int NightShiftPerCard = 2;
        private const int WalkoutPerCard = 8;

        private static readonly Regex AttackText = new Regex(@"^Attack (\d+)(?:×(\d+))?");

        private static readonly Dictionary<string, int> Hits = new Dictionary<string, int>
        {
            { "hit", 6 }, { "press", 4 }, { "stamp", 6 }, { "handLikeAHammer", 9 }, { "rivet", 2 }, { "metronome", 3 },
            { "spannerInTheWorks", 0 },
        };

        private static readonly Dictionary<string, int> LatheBrace = new Dictionary<string, int>
        {
            { "cover", 5 }, { "conveyor", 3 }, { "sheetMetal", 4 }, { "clockworkGuard", 8 },
        };

        private static readonly string[] Priority =
        {
            "bodyMusic", "dorsey", "fen", "clockworkGuard", "overtime", "nightShift", "spannerInTheWorks", "sequencer",
            "sheetMetal", "pullTheLever", "marchOfThePresses", "noiseWall", "clockIn", "rivet", "walkout", "stamp",
            "handLikeAHammer", "markedDeck", "metronome", "offTheClock", "blueprint", "theOldBreaker",
        };

        private static readonly HashSet<string> Skip = new HashSet<string>
        {
            "pullTheLever", "marchOfThePresses", "noiseWall", "clockIn", "rivet", "walkout", "stamp", "handLikeAHammer",
            "markedDeck", "metronome", "offTheClock", "blueprint", "theOldBreaker",
        };

        private static readonly string[] BlueprintOrder =
        {
            "handLikeAHammer", "stamp", "clockworkGuard", "metronome", "sheetMetal", "press", "conveyor", "noiseWall",
            "rivet", "spannerInTheWorks", "clockIn",
        };

        public IReadOnlyList<string> RewardPriority => Priority;
        public ISet<string> RewardSkip => Skip;
        public IReadOnlyList<string> DraftPriority => null;

        private sealed class MachineEntry
        {
            public string Uid;
            public string CardId;
            public int Loops;
        }

        private static bool IsLoopCard(string id) => Cards.ById[id].Loop > 0;

        private static List<MachineEntry> MachineOf(Snapshot snap) =>
            ((IEnumerable<IReadOnlyDictionary<string, object>>)snap.Champion["machine"])
                .Select(e => new MachineEntry { Uid = (string)e["uid"], CardId = (string)e["cardId"], Loops = Convert.ToInt32(e["loops"]) })
                .ToList();

        private static double EnemyThreat(EnemyView e)
        {
            var m = AttackText.Match(e.Intent.Text);
            return m.Success ? double.Parse(m.Groups[1].Value) * (m.Groups[2].Success ? double.Parse(m.Groups[2].Value) : 1) : 0;
        }

        /// <summary>Un ennemi qui étouffe d'abord, puis celui qui frappe le plus fort, puis le plus faible.</summary>
        private static EnemyView Target(IReadOnlyList<EnemyView> enemies)
        {
            var muffler = enemies.FirstOrDefault(e => e.Muffles);
            if (muffler != null) return muffler;
            return enemies.OrderByDescending(EnemyThreat).ThenBy(e => e.Voice).First();
        }

        /// <summary>Dégâts d'une attaque de Lathe avec `n` cartes dans la Machine.</summary>
        private static double Damage(string id, int n)
        {
            if (id == "overtime") return OvertimeBase + OvertimePerCard * n;
            if (id == "walkout") return WalkoutPerCard * n;
            return Hits.TryGetValue(id, out int dmg) ? dmg : 0;
        }

        /// <summary>Valeur de l'effet d'une carte jouée maintenant, sans son Loop.</summary>
        private static double Effect(string id, Snapshot snap, SimContext ctx, int n)
        {
            double scale = BotKit.DamageScale(snap);
            if (id == "noiseWall") return snap.Enemies.Sum(e => BotKit.HitValue(e, NoisewallDamage, scale));
            if (id == "nightShift") return BotKit.BraceScore(NightShiftPerCard * n, snap, ctx);
            if (LatheBrace.TryGetValue(id, out int gain)) return BotKit.BraceScore(gain, snap, ctx);
            double dmg = Damage(id, n);
            return dmg > 0 ? BotKit.HitValue(Target(snap.Enemies), dmg, scale) : 0;
        }

        private static double MachineValue(Snapshot snap, SimContext ctx)
        {
            var machine = MachineOf(snap);
            int n = machine.Count;
            return machine.Sum(e => Effect(e.CardId, snap, ctx, n));
        }

        private static PlayEntry Scored(CardView card, double score, EnemyView target = null) =>
            new PlayEntry { Card = card, Score = score, Target = target };

        private static PlayEntry ScoreCard(CardView card, Snapshot snap, SimContext ctx)
        {
            string id = card.Id;
            var machine = MachineOf(snap);
            int slots = Convert.ToInt32(snap.Champion["slots"]);
            int n = machine.Count;
            var target = Target(snap.Enemies);
            bool nearlyFull = n >= slots - NearlyFullGap;
            if (card.Type == CardType.Anthem) return Scored(card, AnthemScore);
            if (card.Type == CardType.Ally) return Scored(card, snap.Ally != null ? AllyBusyScore : AllyFreeScore);
            switch (id)
            {
                case "overtime":
                case "nightShift":
                    return Scored(card, nearlyFull ? Effect(id, snap, ctx, n) : FallbackScore, target);
                case "pullTheLever": return Scored(card, n >= LeverMinCards ? MachineValue(snap, ctx) : NoMachineScore);
                case "walkout": return Scored(card, n >= WalkoutMinCards ? Effect(id, snap, ctx, n) : NoMachineScore, target);
                case "offTheClock":
                    bool worn = n > 0 && machine.Min(e => e.Loops) <= OffTheClockMaxLoops;
                    return Scored(card, worn ? OffTheClockScore : FallbackScore);
                case "clockIn": return Scored(card, ClockInScore + (n < slots ? LoopFillValue : 0));
                case "markedDeck": return Scored(card, MarkedDeckScore);
                case "blueprint": return Scored(card, FallbackScore);
                case "spannerInTheWorks": return Scored(card, SpannerScore + (n < slots ? LoopFillValue : 0), target);
                default:
                    double fill = IsLoopCard(id) && n < slots ? LoopFillValue * Cards.ById[id].Loop : 0;
                    return Scored(card, Effect(id, snap, ctx, n) + fill, target);
            }
        }

        /// <summary>Un tour de Lathe : la meilleure carte par Beat jusqu'à ce que plus rien ne vaille la peine.</summary>
        public void PlayTurn(Combat combat, SimContext ctx, SimStats stats)
        {
            for (int guard = 0; guard < BotKit.TurnGuard && combat.Result == null; guard++)
            {
                BotKit.ResolveChoices(combat, ctx, stats);
                if (combat.Result != null) break;
                var snap = combat.Snapshot();
                ctx.Incoming = BotKit.IncomingDamage(snap);
                var best = BotKit.PickBest(snap.Hand.Where(c => c.Playable).Select(c => ScoreCard(c, snap, ctx)));
                if (best == null) break;
                if (!BotKit.Play(combat, best).Ok) break;
                stats.CountPlay(best.Card.Id);
            }
            BotKit.ResolveChoices(combat, ctx, stats);
        }

        /// <summary>Off the Clock : la carte qui a le moins de Loop restant.</summary>
        private static string PickMachineCard(Snapshot snap) => MachineOf(snap).OrderBy(e => e.Loops).First().Uid;

        /// <summary>Marked Deck : une Attaque quand un ennemi est bas, sinon la carte la plus chère encore payable.</summary>
        private static string PickDrawTop(Snapshot snap)
        {
            var cards = snap.Choice.Cards;
            bool lowEnemy = snap.Enemies.Any(e => e.Voice <= LowEnemyVoice);
            var attacks = cards.Where(c => c.Type == CardType.Attack).ToList();
            if (lowEnemy && attacks.Count > 0) return attacks.OrderByDescending(c => Damage(c.Id, 0)).First().Uid;
            var affordable = cards.Where(c => (c.Cost ?? 0) <= snap.Player.Beats).ToList();
            return (affordable.Count > 0 ? affordable : cards.ToList()).OrderByDescending(c => c.Cost ?? 0).First().Uid;
        }

        /// <summary>Blueprint : la meilleure carte à Loop de la pioche.</summary>
        private static string PickDrawPile(Snapshot snap) =>
            snap.Choice.Cards.OrderBy(c => BotKit.RankIn(BlueprintOrder, c.Id)).First().Uid;

        public string PickChoice(Combat combat, Snapshot snap, SimContext ctx)
        {
            switch (snap.Choice.Kind)
            {
                case ChoiceKinds.Machine: return PickMachineCard(snap);
                case ChoiceKinds.DrawTop: return PickDrawTop(snap);
                default: return PickDrawPile(snap);
            }
        }
    }
}
