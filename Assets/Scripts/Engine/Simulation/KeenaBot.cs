using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine.Simulation
{
    /// <summary>Le bot de Keena : score par carte, valeur des Requiems et des Discard, ordres de choix.</summary>
    public sealed class KeenaBot : IChampionBot
    {
        private const double RequiemValue = 3;
        private const double EtherealValue = 2;
        private const double AnthemScore = 15;
        private const double AllyFreeScore = 14;
        private const double AllyBusyScore = 2;
        private const double GossipScore = 3;
        private const double DirgeScore = 0.5;
        private const double GraveGossipScore = 5;
        private const double BurnLoss = -4;
        private const double StaticDiscardValue = 1;
        private const double JunkDiscardValue = -1;
        private const double DeadAnswerPerBurned = 3;
        private const int GallowsBurnCap = 10;
        private const int ReverbBase = 4;
        private const int ReverbPerChoir = 2;
        private const int TapeWrapBase = 4;
        private const int TapeWrapDiscarded = 6;
        private const int AshesRequiem = 3;
        private const int LettersMinHand = 2;

        private static readonly Dictionary<string, double> Brace = new Dictionary<string, double>
        {
            { "cover", 5 }, { "pallbearer", 7 }, { "candleJar", 5 }, { "tearLines", 6 }, { "wake", 4 }, { "dryFlowers", 3 },
        };

        private static readonly string[] DiscardEnablers = { "wake", "dirge", "gossip" };
        private static readonly string[] Deferred = { "coldwave", "tapeWrap" };

        /// <summary>Cartes à défausser d'abord : les Requiem (Mother's Song en tête), puis le rebut, puis ce que le bot veut jouer.</summary>
        private static readonly string[] DiscardOrder =
        {
            "mothersSong", "lastRites", "aDesert", "pallbearer", "keen", "tearLines", "candleJar", "static", "ashes",
            "gossip", "dirge", "wake", "dryFlowers", "cover", "hit", "gallowsLaugh", "burnTheLetters", "graveGossip",
            "sorrel", "reverbTail", "theDeadAnswer", "wireLace", "ethereal", "coldwave", "tapeWrap", "nuala", "templeOfLoss",
        };

        private static readonly string[] BurnOrder = new[] { "static" }.Concat(DiscardOrder).ToArray();

        /// <summary>Ce que Grave Gossip va chercher dans la pile brûlée, le plus fort d'abord.</summary>
        private static readonly string[] ReturnOrder =
        {
            "theDeadAnswer", "aDesert", "ashes", "burnTheLetters", "lastRites", "keen", "coldwave", "reverbTail",
            "gallowsLaugh", "tapeWrap", "mothersSong",
        };

        /// <summary>Ordre des récompenses selon le gain de victoires d'une première récompense tirée au hasard.</summary>
        private static readonly string[] Priority =
        {
            "mothersSong", "sorrel", "tearLines", "pallbearer", "aDesert", "tapeWrap", "ethereal", "gossip", "coldwave",
            "candleJar", "ashes", "keen", "nuala", "dirge", "gallowsLaugh", "graveGossip", "reverbTail", "burnTheLetters",
            "dryFlowers", "templeOfLoss", "wireLace", "theDeadAnswer",
        };

        /// <summary>Récompenses refusées par la Référence : gain mesuré négatif.</summary>
        private static readonly HashSet<string> Skip = new HashSet<string>
        {
            "ashes", "keen", "nuala", "dirge", "gallowsLaugh", "graveGossip", "reverbTail", "burnTheLetters",
            "dryFlowers", "templeOfLoss", "wireLace", "theDeadAnswer",
        };

        public IReadOnlyList<string> RewardPriority => Priority;
        public ISet<string> RewardSkip => Skip;
        public IReadOnlyList<string> DraftPriority => null;

        private sealed class HitSpec
        {
            public double[] Hits;
            public double Requiem;
            public bool All;
        }

        private static bool HasRequiem(string id) => Cards.ById[id].Requiem != null;

        private static double ChampionNum(Snapshot snap, string key) => BotKit.Num(snap.Champion, key);

        /// <summary>Dégâts de chaque coup d'une attaque de Keena ; `Requiem` frappe chaque ennemi sans que le Mute le réduise.</summary>
        private static HitSpec HitsOf(string id, Snapshot snap)
        {
            switch (id)
            {
                case "hit": return new HitSpec { Hits = new double[] { 6 } };
                case "lastRites": return new HitSpec { Hits = new double[] { 5 } };
                case "keen": return new HitSpec { Hits = new double[] { 7 } };
                case "coldwave": return new HitSpec { Hits = new double[] { 10 } };
                case "gallowsLaugh": return new HitSpec { Hits = new[] { 6 + Math.Min(GallowsBurnCap, ChampionNum(snap, "burnedCount")) } };
                case "reverbTail": return new HitSpec { Hits = new[] { ReverbBase + ReverbPerChoir * ChampionNum(snap, "choir") } };
                case "tapeWrap":
                    double d = ChampionNum(snap, "discardsThisTurn") > 0 ? TapeWrapDiscarded : TapeWrapBase;
                    return new HitSpec { Hits = new[] { d, d } };
                case "ashes": return new HitSpec { Hits = new double[] { 3 }, Requiem = AshesRequiem };
                case "aDesert": return new HitSpec { Hits = new double[] { 8 }, All = true };
                default: return null;
            }
        }

        private static double DeadAnswerScore(Snapshot snap)
        {
            double total = DeadAnswerPerBurned * ChampionNum(snap, "burnedCount");
            double life = snap.Enemies.Sum(e => (double)e.Voice);
            return Math.Min(total, life) + (total >= life ? BotKit.KillBonus : 0);
        }

        /// <summary>Cartes de la main autres que `card` qu'un Discard ou un Burn pourrait prendre, la meilleure d'abord.</summary>
        private static CardView BestCandidate(CardView card, Snapshot snap, string[] order) =>
            snap.Hand.Where(c => c.Uid != card.Uid).OrderBy(c => BotKit.RankIn(order, c.Id)).FirstOrDefault();

        private static double DiscardGain(CardView card, Snapshot snap)
        {
            var best = BestCandidate(card, snap, DiscardOrder);
            if (best == null) return 0;
            double ethereal = snap.Anthems.Count(a => a.Id == "ethereal") * EtherealValue;
            double baseGain = HasRequiem(best.Id) ? RequiemValue : (best.Id == "static" ? StaticDiscardValue : JunkDiscardValue);
            return baseGain + ethereal;
        }

        private static double BurnGain(CardView card, Snapshot snap)
        {
            var best = BestCandidate(card, snap, BurnOrder);
            if (best == null) return 0;
            return best.Id == "static" || HasRequiem(best.Id) ? RequiemValue : BurnLoss;
        }

        private static PlayEntry Scored(CardView card, double score, EnemyView target = null) =>
            new PlayEntry { Card = card, Score = score, Target = target };

        private static PlayEntry AttackScore(CardView card, Snapshot snap)
        {
            var spec = HitsOf(card.Id, snap);
            double scale = BotKit.DamageScale(snap);
            var target = BotKit.PickTarget(snap.Enemies, spec.Hits[0], scale);
            var victims = spec.All ? snap.Enemies : new[] { target };
            double requiem = spec.Requiem > 0 ? snap.Enemies.Sum(e => BotKit.HitValue(e, spec.Requiem, 1)) : 0;
            double hits = victims.Sum(e => spec.Hits.Sum(d => BotKit.HitValue(e, d, scale)));
            return Scored(card, requiem + hits, target);
        }

        private static PlayEntry ScoreCard(CardView card, Snapshot snap, SimContext ctx)
        {
            string id = card.Id;
            if (card.Type == CardType.Anthem) return Scored(card, AnthemScore);
            if (card.Type == CardType.Ally) return Scored(card, snap.Ally != null ? AllyBusyScore : AllyFreeScore);
            if (HitsOf(id, snap) != null) return AttackScore(card, snap);
            double brace = BotKit.BraceScore(Brace.TryGetValue(id, out var gain) ? gain : 0, snap, ctx);
            switch (id)
            {
                case "theDeadAnswer": return Scored(card, DeadAnswerScore(snap));
                case "wake": return Scored(card, brace + DiscardGain(card, snap));
                case "dryFlowers": return Scored(card, brace + BurnGain(card, snap));
                case "gossip": return Scored(card, GossipScore + DiscardGain(card, snap));
                case "dirge": return Scored(card, DirgeScore + DiscardGain(card, snap));
                case "graveGossip": return Scored(card, snap.Piles.Burn > 0 ? GraveGossipScore : -1);
                case "burnTheLetters": return Scored(card, -1);
                default: return Scored(card, brace);
            }
        }

        /// <summary>Coldwave et Tape Wrap attendent tant qu'une carte à Discard vaut le coup et que rien n'a été défaussé.</summary>
        private static bool WaitsForDiscard(Snapshot snap, List<PlayEntry> entries) =>
            ChampionNum(snap, "discardsThisTurn") == 0 && entries.Any(e => DiscardEnablers.Contains(e.Card.Id) && e.Score > 0);

        /// <summary>Burn the Letters passe en dernier : il transforme le reste de la main injouable en Requiems et en pioche.</summary>
        private static PlayEntry LettersFallback(Snapshot snap)
        {
            var letters = snap.Hand.FirstOrDefault(c => c.Id == "burnTheLetters" && c.Playable);
            return letters != null && snap.Hand.Count > LettersMinHand ? Scored(letters, 0) : null;
        }

        private static PlayEntry BestPlay(Snapshot snap, SimContext ctx)
        {
            ctx.Incoming = BotKit.IncomingDamage(snap);
            var entries = snap.Hand.Where(c => c.Playable).Select(c => ScoreCard(c, snap, ctx)).ToList();
            bool wait = WaitsForDiscard(snap, entries);
            var open = entries.Where(e => !(wait && Deferred.Contains(e.Card.Id)));
            return BotKit.PickBest(open) ?? LettersFallback(snap);
        }

        /// <summary>Un tour de Keena : la meilleure carte par Beat, en répondant à chaque choix, jusqu'à ce que plus rien ne vaille la peine.</summary>
        public void PlayTurn(Combat combat, SimContext ctx, SimStats stats)
        {
            for (int guard = 0; guard < BotKit.TurnGuard && combat.Result == null; guard++)
            {
                BotKit.ResolveChoices(combat, ctx, stats);
                if (combat.Result != null) break;
                var best = BestPlay(combat.Snapshot(), ctx);
                if (best == null) break;
                var res = BotKit.Play(combat, best);
                if (!res.Ok) break;
                BotKit.TallyRequiems(res.Events, stats.Fight);
                stats.CountPlay(best.Card.Id);
            }
            BotKit.ResolveChoices(combat, ctx, stats);
        }

        public string PickChoice(Combat combat, Snapshot snap, SimContext ctx)
        {
            string kind = snap.Choice.Kind;
            var options = snap.Choice.Options;
            var cards = kind == ChoiceKinds.ReturnBurned ? combat.Pile("burn") : snap.Hand;
            var order = OrderFor(kind);
            return cards.Where(c => options.Contains(c.Uid)).OrderBy(c => BotKit.RankIn(order, c.Id)).First().Uid;
        }

        private static string[] OrderFor(string kind)
        {
            switch (kind)
            {
                case ChoiceKinds.Discard: return DiscardOrder;
                case ChoiceKinds.BurnHand: return BurnOrder;
                case ChoiceKinds.ReturnBurned: return ReturnOrder;
                default: throw new InvalidOperationException($"Keena n'a pas d'ordre pour le choix : {kind}");
            }
        }
    }
}
