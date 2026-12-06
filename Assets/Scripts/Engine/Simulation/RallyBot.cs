using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lullbreakers.Engine.Simulation
{
    /// <summary>Le bot de Rally : ouvreurs d'abord, puis meilleur score par Beat, avec Crowd, Lift et Brace valorisés.</summary>
    public sealed class RallyBot : IChampionBot
    {
        private const double CrowdValue = 3;
        private const double FallValue = 3;
        private const double MuteValue = 2;
        private const double BurnCost = 2;
        private const double DrawValue = 1.5;
        private const int RollCallMinFallen = 2;
        private const int EveryNameMinLifts = 3;
        private const double SingalongSoloScore = 4;
        private const double HoldTheLineScore = 12;
        private const double AnthemScore = 15;
        private const double FallbackScore = 0.4;
        private const int CrowdAttackMin = 5;
        private const double Rejected = -1;
        private const double AllyBusyScore = 2;
        private const double AllyFreeScore = 14;

        private static readonly Regex AttackText = new Regex(@"^Attack (\d+)(?:×(\d+))?");

        /// <summary>Cartes jouées avant toute autre.</summary>
        private static readonly string[] Openers = { "flyer", "doorsAtSeven" };

        private static readonly Dictionary<string, double> Brace = new Dictionary<string, double>
        {
            { "cover", 5 }, { "doorsAtSeven", 4 }, { "handUp", 5 }, { "barricade", 12 }, { "strongTea", 5 },
        };

        private static readonly Dictionary<string, double> CrowdGain = new Dictionary<string, double>
        {
            { "doorsAtSeven", 1 }, { "flyer", 1 }, { "circlePit", 1 }, { "moshCall", 1 }, { "joinUs", 3 },
        };

        private static readonly Dictionary<string, double> Lift = new Dictionary<string, double>
        {
            { "handUp", 1 }, { "strongTea", 2 }, { "youOkay", 1 },
        };

        private static readonly string[] Draft =
        {
            "bannedInTheCity", "joinUs", "tamsin", "hollis", "holdTheLine", "pileOn", "wallOfBodies", "strongTea",
            "everyName", "singalong", "xMarks", "gangVocals", "circlePit", "barricade", "shoulderPads", "moshCall",
            "flyer", "youOkay", "killTheWhistle", "whoDidThis", "rollCall", "stageDive",
        };

        private static readonly string[] Priority =
        {
            "holdTheLine", "wallOfBodies", "shoulderPads", "barricade", "killTheWhistle", "tamsin", "singalong", "pileOn",
            "moshCall", "circlePit", "whoDidThis", "strongTea", "youOkay", "flyer", "xMarks", "gangVocals", "joinUs",
            "everyName", "hollis", "bannedInTheCity", "stageDive", "rollCall",
        };

        private static readonly HashSet<string> Skip = new HashSet<string>
        {
            "whoDidThis", "strongTea", "youOkay", "flyer", "xMarks", "gangVocals", "joinUs", "everyName", "hollis",
            "bannedInTheCity", "stageDive", "rollCall",
        };

        public IReadOnlyList<string> RewardPriority => Priority;
        public ISet<string> RewardSkip => Skip;
        public IReadOnlyList<string> DraftPriority => Draft;

        public string PickChoice(Combat combat, Snapshot snap, SimContext ctx) =>
            throw new InvalidOperationException($"Rally n'a pas de choix à faire : {snap.Choice.Kind}");

        // ---- lecture de l'état -------------------------------------------------

        private static double Crowd(Snapshot snap) => BotKit.Num(snap.Champion, "crowd");
        private static double Fallen(Snapshot snap) => BotKit.Num(snap.Champion, "fallen");
        private static double Lifts(Snapshot snap) => BotKit.Num(snap.Champion, "lifts");

        private static double CrowdRoom(Snapshot snap) => Constants.CrowdMax - Crowd(snap) - Fallen(snap);
        private static double CrowdGainScore(double n, Snapshot snap) => Math.Min(n, CrowdRoom(snap)) * CrowdValue;
        private static double LiftScore(double n, Snapshot snap) => Math.Min(n, Fallen(snap)) * CrowdValue;

        private static PlayEntry Scored(CardView card, double score, EnemyView target = null) =>
            new PlayEntry { Card = card, Score = score, Target = target };

        // ---- Brace -------------------------------------------------------------

        /// <summary>Coups annoncés, dans l'ordre des ennemis, sans ceux visant un allié.</summary>
        private static List<double> IncomingHits(Snapshot snap)
        {
            var hits = new List<double>();
            foreach (var e in snap.Enemies)
            {
                if (e.Intent.Target != null) continue;
                var m = AttackText.Match(e.Intent.Text);
                if (!m.Success) continue;
                int count = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 1;
                for (int i = 0; i < count; i++) hits.Add(double.Parse(m.Groups[1].Value));
            }
            return hits;
        }

        /// <summary>Nombre de personnes qui tombent quand les coups annoncés rencontrent `brace`.</summary>
        private static double ExpectedFalls(Snapshot snap, double brace)
        {
            double left = brace;
            int falls = 0;
            foreach (var amount in IncomingHits(snap))
            {
                if (amount > left) { falls += 1; left = 0; }
                else left -= amount;
            }
            return Math.Min(falls, Crowd(snap));
        }

        /// <summary>Brace en phase ennemie : celui en jeu plus Hold the Line, un par Crowd et par copie.</summary>
        private static double EndBrace(Snapshot snap)
        {
            int copies = snap.Anthems.Count(a => a.Id == "holdTheLine");
            return snap.Player.Brace + Crowd(snap) * copies;
        }

        private static double RallyBraceScore(double gain, Snapshot snap, SimContext ctx)
        {
            double have = EndBrace(snap);
            double useful = Math.Min(gain, Math.Max(0, ctx.Incoming - have));
            double kept = ExpectedFalls(snap, have) - ExpectedFalls(snap, have + gain);
            return useful * ctx.DefWeight + kept * FallValue + (gain - useful) * BotKit.SurplusBraceValue;
        }

        // ---- attaques ----------------------------------------------------------

        private static double HitsValue(EnemyView enemy, List<double> hits, double scale)
        {
            double brace = enemy.Brace;
            double voice = enemy.Voice;
            double sum = 0;
            foreach (var dmg in hits)
            {
                double real = Math.Floor(dmg * (enemy.Crack > 0 ? 1.5 : 1) * scale);
                double through = Math.Max(0, real - brace);
                double value = Math.Min(through, voice) + (through >= voice ? BotKit.KillBonus : 0);
                brace = Math.Max(0, brace - real);
                voice -= through;
                sum += value;
            }
            return sum;
        }

        /// <summary>Dégâts de chaque coup d'une attaque de Rally ; null pour une carte qui ne vise pas un ennemi.</summary>
        private static List<double> RallyHits(string id, Snapshot snap, bool fellRecently)
        {
            double crowd = Crowd(snap);
            double lifts = Lifts(snap);
            switch (id)
            {
                case "hit": return new List<double> { 6 };
                case "gangVocals": return crowd >= CrowdAttackMin ? new List<double> { 4 + crowd } : new List<double>();
                case "stageDive": return new List<double> { 9 };
                case "moshCall": return new List<double> { 7 };
                case "killTheWhistle": return new List<double> { 8 };
                case "xMarks": return new List<double> { 4 + 2 * lifts };
                case "everyName": return lifts > 0 ? new List<double> { 3 * lifts } : new List<double>();
                case "pileOn": return crowd >= CrowdAttackMin ? new List<double> { 2 * crowd, 2 * crowd } : new List<double>();
                case "whoDidThis": return new List<double> { fellRecently ? 12 : 6 };
                default: return null;
            }
        }

        /// <summary>Valeur hors dégâts d'une attaque : Crowd gagné, Mute posé, une brûlure.</summary>
        private static double RallyAttackExtra(string id, Snapshot snap)
        {
            switch (id)
            {
                case "moshCall": return CrowdGainScore(1, snap);
                case "killTheWhistle": return MuteValue;
                case "everyName": return -BurnCost;
                default: return 0;
            }
        }

        private static bool Kills(EnemyView enemy, double dmg, double scale)
        {
            double real = Math.Floor(dmg * (enemy.Crack > 0 ? 1.5 : 1) * scale);
            return Math.Max(0, real - enemy.Brace) >= enemy.Voice;
        }

        private static double Threat(EnemyView e)
        {
            var m = AttackText.Match(e.Intent.Text);
            return m.Success ? double.Parse(m.Groups[1].Value) * (m.Groups[2].Success ? double.Parse(m.Groups[2].Value) : 1) : 0;
        }

        /// <summary>Un ennemi qui étouffe d'abord, puis le plus menaçant, puis le plus faible.</summary>
        private static EnemyView ThreatTarget(IReadOnlyList<EnemyView> enemies)
        {
            var muffler = enemies.FirstOrDefault(e => e.Muffles);
            if (muffler != null) return muffler;
            return enemies.OrderByDescending(Threat).ThenBy(e => e.Voice).FirstOrDefault();
        }

        /// <summary>Parmi les ennemis qu'un coup de `dmg` tue quand il y en a.</summary>
        private static EnemyView KillTarget(Snapshot snap, double dmg)
        {
            double scale = BotKit.DamageScale(snap);
            var killable = snap.Enemies.Where(e => Kills(e, dmg, scale)).ToList();
            return ThreatTarget(killable.Count > 0 ? killable : snap.Enemies);
        }

        private static PlayEntry ScoreAttack(CardView card, Snapshot snap, List<double> hits)
        {
            double scale = BotKit.DamageScale(snap);
            double total = hits.Sum();
            var target = KillTarget(snap, total);
            if (hits.Count == 0 || (card.Id == "everyName" && Lifts(snap) < EveryNameMinLifts && !Kills(target, total, scale)))
                return Scored(card, Rejected);
            bool kills = Kills(target, total, scale);
            if (card.Id == "stageDive" && snap.Ally?.Id != "tamsin" && !kills) return Scored(card, Rejected);
            return Scored(card, HitsValue(target, hits, scale) + RallyAttackExtra(card.Id, snap), target);
        }

        // ---- autres cartes -----------------------------------------------------

        private static PlayEntry ScoreAnthem(CardView card, Snapshot snap)
        {
            int owned = snap.Anthems.Count(a => a.Id == card.Id);
            if (card.Id == "singalong")
                return Scored(card, owned > 0 ? Rejected : (snap.Enemies.Count > 1 ? AnthemScore : SingalongSoloScore));
            return Scored(card, card.Id == "holdTheLine" ? HoldTheLineScore : AnthemScore);
        }

        /// <summary>Join Us va sur le premier ennemi qu'il peut prendre.</summary>
        private static PlayEntry ScoreJoinUs(CardView card, Snapshot snap)
        {
            var target = snap.Enemies.FirstOrDefault(e => e.Dismissable);
            if (target == null) return Scored(card, Rejected);
            return Scored(card, target.Voice + BotKit.KillBonus + CrowdGainScore(CrowdGain["joinUs"], snap), target);
        }

        private static double Get(Dictionary<string, double> table, string id) => table.TryGetValue(id, out double v) ? v : 0;

        private static PlayEntry ScoreRallyCard(CardView card, Snapshot snap, SimContext ctx, bool fellRecently)
        {
            string id = card.Id;
            double crowd = Crowd(snap);
            double fallen = Fallen(snap);
            if (card.Type == CardType.Anthem) return ScoreAnthem(card, snap);
            if (card.Type == CardType.Ally) return Scored(card, snap.Ally != null ? AllyBusyScore : AllyFreeScore);
            var hits = RallyHits(id, snap, fellRecently);
            if (hits != null) return ScoreAttack(card, snap, hits);
            double brace = Get(Brace, id);
            double baseGain = id == "shoulderPads" ? (crowd >= 5 ? 10 : 7) : (id == "wallOfBodies" ? 2 * crowd : brace);
            double scale = BotKit.DamageScale(snap);
            switch (id)
            {
                case "joinUs": return ScoreJoinUs(card, snap);
                case "wallOfBodies": return Scored(card, crowd > 0 ? RallyBraceScore(baseGain, snap, ctx) : Rejected);
                case "rollCall": return Scored(card, fallen >= RollCallMinFallen ? LiftScore(fallen, snap) - BurnCost : Rejected);
                case "youOkay": return Scored(card, LiftScore(Lift["youOkay"], snap) + DrawValue);
                case "circlePit": return Scored(card, snap.Enemies.Sum(e => BotKit.HitValue(e, 5, scale)) + CrowdGainScore(1, snap));
                case "flyer": return Scored(card, CrowdGainScore(1, snap));
                default:
                    double gain = RallyBraceScore(baseGain, snap, ctx) + CrowdGainScore(Get(CrowdGain, id), snap);
                    return Scored(card, baseGain > 0 || Lift.ContainsKey(id) ? gain + LiftScore(Get(Lift, id), snap) : FallbackScore);
            }
        }

        private static PlayEntry BestRallyPlay(Snapshot snap, SimContext ctx, bool fellRecently)
        {
            ctx.Incoming = BotKit.IncomingDamage(snap);
            var entries = snap.Hand.Where(c => c.Playable).Select(c => ScoreRallyCard(c, snap, ctx, fellRecently)).ToList();
            var openers = entries.Where(e => Openers.Contains(e.Card.Id) && e.Score > 0).ToList();
            return BotKit.PickBest(openers.Count > 0 ? openers : entries);
        }

        /// <summary>Un tour de Rally : la meilleure carte par Beat jusqu'à ce que plus rien ne vaille la peine.</summary>
        public void PlayTurn(Combat combat, SimContext ctx, SimStats stats)
        {
            for (int guard = 0; guard < BotKit.TurnGuard && combat.Result == null; guard++)
            {
                var snap = combat.Snapshot();
                bool fellRecently = stats.Fight.LastFallTurn >= snap.Turn - 1;
                var best = BestRallyPlay(snap, ctx, fellRecently);
                if (best == null) break;
                var res = BotKit.Play(combat, best);
                if (!res.Ok) break;
                BotKit.TallyEvents(res.Events, stats.Fight, combat.Turn);
                stats.CountPlay(best.Card.Id);
            }
        }
    }
}
