using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lullbreakers.Engine.Simulation
{
    /// <summary>Le bot de Bodge : étapes de jeu (Bop, cartes gratuites, autres, différées), score par carte, casse de Patch Job.</summary>
    public sealed class BodgeBot : IChampionBot
    {
        private const double ScrapDamage = 3;
        private const double ThreeChordsBonus = 3;
        private const int BopMinScraps = 3;
        private const double BopPerScrap = 5;
        private const double IceboxPerCard = 2;
        private const double GarageShowPerCard = 4;
        private const int HoodDrumDrawAt = 2;
        private const double HoodDrumDrawScore = 1.5;
        private const double ScrapMakerScore = 2;
        private const double DumpsterDiveScore = 4;
        private const double StartAgainScore = 3;
        private const double RebuildScore = 8;
        private const double TowChainFetchScore = 1;
        private const double ZeroCostFloor = 0.1;
        private const int SafetyPinBraceGain = 6;
        private const int TinSweetsBeats = 2;
        private const double PogoDamage = 2;
        private const double AnthemScore = 15;
        private const double AllyFreeScore = 14;
        private const double AllyBusyScore = 2;
        private const double FallbackScore = 0.4;
        private const int StageBop = 0;
        private const int StageZeroCost = 1;
        private const int StageOther = 2;
        private const int StageDeferred = 3;

        private static readonly Regex AttackText = new Regex(@"^Attack (\d+)(?:×(\d+))?");

        private static readonly Dictionary<string, double> Hits = new Dictionary<string, double>
        {
            { "hit", 6 }, { "icebox", 4 }, { "hoodDrum", 3 }, { "downstrokes", 6 }, { "snappedString", 12 }, { "towChain", 6 },
        };

        private static readonly Dictionary<string, double> Brace = new Dictionary<string, double>
        {
            { "cover", 5 }, { "ductTape", 3 }, { "junkWall", 4 }, { "safetyPin", 6 }, { "bustedAmp", 5 }, { "patchJob", 13 },
        };

        private static readonly string[] Deferred = { "icebox", "bustedAmp", "garageShow" };
        private static readonly string[] ScrapMakers = { "spareParts", "dumpsterDive", "junkWall" };

        private static readonly string[] ZeroOrder =
        {
            "startAgain", "spareParts", "tinSweets", "safetyPin", "ductTape", "pogo", "scrap", "hoodDrum",
        };

        private static readonly string[] SmashOrder =
        {
            "cover", "hit", "ductTape", "pogo", "hoodDrum", "tinSweets", "spareParts", "dumpsterDive", "junkWall", "downstrokes",
            "safetyPin", "bustedAmp", "icebox",
        };

        private static readonly string[] Priority =
        {
            "startAgain", "threeChords", "faster", "towChain", "bustedAmp", "rattle", "junkWall", "oldGasket",
            "dumpsterDive", "hoodDrum", "workbench", "garageShow", "patchJob", "snappedString", "downstrokes", "ductTape",
            "pogo", "safetyPin", "twoMinutesFlat", "rebuiltFromNothing", "scrapyardBop", "tinSweets",
        };

        private static readonly HashSet<string> Skip = new HashSet<string>
        {
            "workbench", "garageShow", "patchJob", "snappedString", "downstrokes", "ductTape", "pogo", "safetyPin",
            "twoMinutesFlat", "rebuiltFromNothing", "scrapyardBop", "tinSweets",
        };

        public IReadOnlyList<string> RewardPriority => Priority;
        public ISet<string> RewardSkip => Skip;
        public IReadOnlyList<string> DraftPriority => null;

        private sealed class Entry
        {
            public CardView Card;
            public double Score;
            public EnemyView Target;
            public int Stage;
        }

        private static bool IsFreeToBreak(CardView c) => c.Id == "scrap" || c.Temp || c.Id == "static";

        private static double HitDamage(string id) => Hits.TryGetValue(id, out double dmg) ? dmg : ScrapDamage;

        private static double Cost(CardView c) => c.Cost ?? 0;

        private static double Threat(EnemyView e)
        {
            var m = AttackText.Match(e.Intent.Text);
            return m.Success ? double.Parse(m.Groups[1].Value) * (m.Groups[2].Success ? double.Parse(m.Groups[2].Value) : 1) : 0;
        }

        /// <summary>Un ennemi qui étouffe d'abord, puis celui qui frappe le plus fort, puis le plus faible.</summary>
        private static EnemyView ThreatTarget(IReadOnlyList<EnemyView> enemies)
        {
            var muffler = enemies.FirstOrDefault(e => e.Muffles);
            if (muffler != null) return muffler;
            return enemies.OrderByDescending(Threat).ThenBy(e => e.Voice).FirstOrDefault();
        }

        private static bool Kills(EnemyView enemy, double dmg, double scale)
        {
            double real = Math.Floor(dmg * (enemy.Crack > 0 ? 1.5 : 1) * scale);
            return Math.Max(0, real - enemy.Brace) >= enemy.Voice;
        }

        private static EnemyView BodgeTarget(Snapshot snap, double dmg)
        {
            double scale = BotKit.DamageScale(snap);
            var killable = snap.Enemies.Where(e => Kills(e, dmg, scale)).ToList();
            return ThreatTarget(killable.Count > 0 ? killable : snap.Enemies);
        }

        /// <summary>Snapped String et Safety Pin ne cassent une carte du deck qu'au dernier combat, pour un kill ou pour éviter la mort.</summary>
        private static bool BreakAllowed(string id, Snapshot snap, SimContext ctx)
        {
            if (ctx.Fight >= Run.FightCount - 1) return true;
            double need = Math.Max(0, ctx.Incoming - snap.Player.Brace);
            if (id == "safetyPin") return need >= snap.Player.Voice && need - SafetyPinBraceGain < snap.Player.Voice;
            double scale = BotKit.DamageScale(snap);
            return snap.Enemies.Any(e => Kills(e, Hits["snappedString"], scale));
        }

        private static int CardsThatFit(IEnumerable<double> costs, double beats)
        {
            double left = beats;
            int count = 0;
            foreach (double cost in costs.OrderBy(c => c))
            {
                if (cost > left) break;
                left -= cost;
                count += 1;
            }
            return count;
        }

        private static bool TinSweetsLetsPlayMore(CardView card, Snapshot snap, SimContext ctx)
        {
            var costs = snap.Hand
                .Where(c => c.Uid != card.Uid && Cost(c) > 0 && (c.Id != "snappedString" || BreakAllowed(c.Id, snap, ctx)))
                .Select(Cost).ToList();
            return CardsThatFit(costs, snap.Player.Beats + TinSweetsBeats) > CardsThatFit(costs, snap.Player.Beats);
        }

        private static bool ScrapsWaitForBop(Snapshot snap)
        {
            var playable = snap.Hand.Where(c => c.Playable).ToList();
            return BotKit.Num(snap.Champion, "scraps") < BopMinScraps
                && playable.Any(c => c.Id == "scrapyardBop") && playable.Any(c => ScrapMakers.Contains(c.Id));
        }

        private static double PatchJobScore(CardView card, Snapshot snap, SimContext ctx)
        {
            bool free = snap.Hand.Any(c => c.Uid != card.Uid && IsFreeToBreak(c));
            bool allowed = free || ctx.Fight >= Run.FightCount - 1;
            return allowed ? BotKit.BraceScore(Brace["patchJob"], snap, ctx) : -1;
        }

        private static int StageOf(CardView card, Snapshot snap)
        {
            if (card.Id == "scrapyardBop" && BotKit.Num(snap.Champion, "scraps") >= BopMinScraps) return StageBop;
            if (card.Cost == 0) return StageZeroCost;
            return Deferred.Contains(card.Id) ? StageDeferred : StageOther;
        }

        private static Entry Plain(double score) => new Entry { Score = score };

        private static Entry HitEntry(EnemyView target, double dmg, double scale) =>
            new Entry { Score = BotKit.HitValue(target, dmg, scale), Target = target };

        private static Entry HitAll(Snapshot snap, double dmg, double scale) =>
            Plain(snap.Enemies.Sum(e => BotKit.HitValue(e, dmg, scale)));

        private static Entry Plus(Entry entry, double extra)
        {
            entry.Score += extra;
            return entry;
        }

        private static Entry ScoreScrap(Snapshot snap, EnemyView target, double scale)
        {
            if (ScrapsWaitForBop(snap)) return Plain(-1);
            double bonus = ThreeChordsBonus * snap.Anthems.Count(a => a.Id == "threeChords");
            return HitEntry(target, ScrapDamage + bonus, scale);
        }

        private static Entry ScoreBodgeCard(CardView card, Snapshot snap, SimContext ctx)
        {
            string id = card.Id;
            double played = BotKit.Num(snap.Champion, "playedThisTurn");
            double scale = BotKit.DamageScale(snap);
            var target = BodgeTarget(snap, HitDamage(id));
            bool fasterTwice = id == "faster" && snap.Anthems.Any(a => a.Id == "faster");
            if (card.Type == CardType.Anthem) return Plain(fasterTwice ? -1 : AnthemScore);
            if (card.Type == CardType.Ally) return Plain(snap.Ally != null ? AllyBusyScore : AllyFreeScore);
            switch (id)
            {
                case "icebox": return HitEntry(target, Hits["icebox"] + IceboxPerCard * played, scale);
                case "garageShow": return HitEntry(target, GarageShowPerCard * played, scale);
                case "bustedAmp": return Plain(BotKit.BraceScore(Brace["bustedAmp"] + played, snap, ctx));
                case "scrap": return ScoreScrap(snap, target, scale);
                case "scrapyardBop": return HitAll(snap, BopPerScrap * BotKit.Num(snap.Champion, "scraps"), scale);
                case "snappedString":
                    return BreakAllowed(id, snap, ctx) ? HitEntry(target, Hits[id], scale) : Plain(-1);
                case "safetyPin":
                    return BreakAllowed(id, snap, ctx) ? Plain(BotKit.BraceScore(Brace[id], snap, ctx)) : Plain(-1);
                case "tinSweets": return Plain(TinSweetsLetsPlayMore(card, snap, ctx) ? 1 : -1);
                case "patchJob": return Plain(PatchJobScore(card, snap, ctx));
                case "hoodDrum":
                    return Plus(HitEntry(target, Hits[id], scale), played >= HoodDrumDrawAt ? HoodDrumDrawScore : 0);
                case "towChain": return Plus(HitEntry(target, Hits[id], scale), TowChainFetchScore);
                case "junkWall": return Plain(BotKit.BraceScore(Brace[id], snap, ctx) + ScrapMakerScore);
                case "spareParts": return Plain(ScrapMakerScore);
                case "dumpsterDive": return Plain(DumpsterDiveScore);
                case "pogo": return HitAll(snap, PogoDamage, scale);
                case "startAgain": return Plain(snap.Piles.Discard > 0 ? StartAgainScore : -1);
                case "rebuiltFromNothing":
                    return Plain(BotKit.Num(snap.Champion, "smashedThisFight") + ctx.SmashedBefore > 0 ? RebuildScore : -1);
                default:
                    if (Hits.ContainsKey(id)) return HitEntry(target, Hits[id], scale);
                    return Plain(Brace.ContainsKey(id) ? BotKit.BraceScore(Brace[id], snap, ctx) : FallbackScore);
            }
        }

        private static Entry Evaluate(CardView card, Snapshot snap, SimContext ctx)
        {
            var scored = ScoreBodgeCard(card, snap, ctx);
            double floor = card.Cost == 0 && scored.Score > 0 ? ZeroCostFloor : 0;
            scored.Card = card;
            scored.Score = Math.Max(scored.Score, floor);
            scored.Stage = StageOf(card, snap);
            return scored;
        }

        /// <summary>La carte à jouer : l'étape la plus basse d'abord, l'ordre des cartes gratuites à l'étape 1, sinon le meilleur score par Beat.</summary>
        private static Entry BestBodgePlay(Snapshot snap, SimContext ctx)
        {
            ctx.Incoming = BotKit.IncomingDamage(snap);
            var entries = snap.Hand.Where(c => c.Playable).Select(c => Evaluate(c, snap, ctx)).Where(e => e.Score > 0).ToList();
            if (entries.Count == 0) return null;
            int stage = entries.Min(e => e.Stage);
            var inStage = entries.Where(e => e.Stage == stage).ToList();
            if (stage == StageZeroCost) return inStage.OrderBy(e => BotKit.RankIn(ZeroOrder, e.Card.Id)).First();
            return inStage.OrderByDescending(e => e.Score / Math.Max(1, Cost(e.Card))).First();
        }

        /// <summary>Un tour du bot : la meilleure carte jusqu'à ce que plus rien ne vaille la peine, en répondant à chaque choix.</summary>
        public void PlayTurn(Combat combat, SimContext ctx, SimStats stats)
        {
            for (int guard = 0; guard < BotKit.TurnGuard && combat.Result == null; guard++)
            {
                BotKit.ResolveChoices(combat, ctx, stats);
                if (combat.Result != null) break;
                var best = BestBodgePlay(combat.Snapshot(), ctx);
                if (best == null) break;
                if (!combat.PlayCard(best.Card.Uid, best.Target?.Uid).Ok) break;
                stats.CountPlay(best.Card.Id);
            }
            BotKit.ResolveChoices(combat, ctx, stats);
        }

        /// <summary>Patch Job : un Scrap, une copie temporaire ou un Static d'abord, puis la carte réelle la moins utile.</summary>
        public string PickChoice(Combat combat, Snapshot snap, SimContext ctx)
        {
            var cards = snap.Choice.Cards;
            var free = cards.FirstOrDefault(IsFreeToBreak);
            if (free != null) return free.Uid;
            return cards.OrderBy(c => BotKit.RankIn(SmashOrder, c.Id)).First().Uid;
        }
    }
}
