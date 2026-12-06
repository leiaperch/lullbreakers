using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lullbreakers.Engine.Simulation
{
    /// <summary>Une carte jouable avec son score et sa cible, comme les entrées de `bestXPlay` dans simulate.js.</summary>
    public sealed class PlayEntry
    {
        public CardView Card;
        public double Score;
        public EnemyView Target;
        public double PerBeat;
    }

    /// <summary>Les fonctions que tous les bots partagent dans simulate.js : dégâts entrants, valeur d'un coup, cible, tri des choix.</summary>
    public static class BotKit
    {
        public const int TurnGuard = 20;
        public const int ChoiceGuard = 10;
        public const double KillBonus = 6;
        public const double SurplusBraceValue = 0.15;
        public const double ZeroCostPerBeatBonus = 100;

        private static readonly Regex AttackText = new Regex(@"^Attack (\d+)(?:×(\d+))?");

        public static double Num(IReadOnlyDictionary<string, object> fields, string key) =>
            fields != null && fields.TryGetValue(key, out var value) && value != null ? Convert.ToDouble(value) : 0;

        public static double Feedback(Snapshot snap) => Num(snap.Player.Extras, "feedback");

        public static string Posture(Snapshot snap) => (string)snap.Player.Extras["posture"];

        public static double IncomingDamage(Snapshot snap)
        {
            double sum = 0;
            foreach (var e in snap.Enemies)
            {
                if (e.Intent.Target != null) continue;
                var m = AttackText.Match(e.Intent.Text);
                if (m.Success) sum += double.Parse(m.Groups[1].Value) * (m.Groups[2].Success ? double.Parse(m.Groups[2].Value) : 1);
            }
            return sum;
        }

        /// <summary>Facteur du Mute du joueur et d'un Sound Baffle vivant sur chaque coup d'une carte.</summary>
        public static double DamageScale(Snapshot snap)
        {
            double mute = snap.Player.Mute > 0 ? Constants.MuteFactor : 1;
            double muffle = snap.Enemies.Any(e => e.Muffles && e.Voice > 0) ? Constants.MuffleFactor : 1;
            return mute * muffle;
        }

        public static double HitValue(EnemyView enemy, double dmg, double scale)
        {
            double real = Math.Floor(dmg * (enemy.Crack > 0 ? 1.5 : 1) * scale);
            double through = Math.Max(0, real - enemy.Brace);
            return Math.Min(through, enemy.Voice) + (through >= enemy.Voice ? KillBonus : 0);
        }

        /// <summary>Meilleure cible d'un coup unique : un ennemi qui étouffe d'abord, puis un kill, sinon le plus faible.</summary>
        public static EnemyView PickTarget(IReadOnlyList<EnemyView> enemies, double dmg, double scale)
        {
            var muffler = enemies.FirstOrDefault(e => e.Muffles);
            if (muffler != null) return muffler;
            EnemyView best = null;
            double bestScore = double.NegativeInfinity;
            foreach (var e in enemies)
            {
                double score = HitValue(e, dmg, scale) * 100 - e.Voice;
                if (score > bestScore) { best = e; bestScore = score; }
            }
            return best;
        }

        public static double BraceScore(double gain, Snapshot snap, SimContext ctx)
        {
            double need = Math.Max(0, ctx.Incoming - snap.Player.Brace);
            double useful = Math.Min(gain, need);
            return useful * ctx.DefWeight + (gain - useful) * SurplusBraceValue;
        }

        public static int RankIn(IReadOnlyList<string> order, string id)
        {
            int index = IndexOf(order, id);
            return index >= 0 ? index : order.Count;
        }

        /// <summary>Équivalent de `Array.prototype.indexOf` : -1 quand l'id est absent.</summary>
        public static int IndexOf(IReadOnlyList<string> list, string id)
        {
            for (int i = 0; i < list.Count; i++) if (list[i] == id) return i;
            return -1;
        }

        /// <summary>Meilleur score par Beat ; le premier gagne à égalité, une carte gratuite compte +100.</summary>
        public static PlayEntry PickBest(IEnumerable<PlayEntry> entries)
        {
            PlayEntry best = null;
            foreach (var e in entries)
            {
                e.PerBeat = (e.Card.Cost ?? 0) > 0 ? e.Score / e.Card.Cost.Value : e.Score + ZeroCostPerBeatBonus;
                if (e.Score > 0 && (best == null || e.PerBeat > best.PerBeat)) best = e;
            }
            return best;
        }

        public static void TallyRequiems(IEnumerable<GameEvent> events, FightTally fight)
        {
            string last = null;
            foreach (var e in events)
            {
                if (e.Type != "requiem") continue;
                fight.Triggers += 1;
                string uid = e.Get<string>("uid");
                if (uid != last) fight.Cards += 1;
                last = uid;
            }
        }

        public static void TallyRally(IEnumerable<GameEvent> events, FightTally fight, double turn)
        {
            foreach (var e in events)
            {
                if (e.Type == "fall") { fight.Falls += 1; fight.LastFallTurn = turn; }
                if (e.Type == "lift") fight.Lifted += Convert.ToInt32(e.Data["amount"]);
                if (e.Type == "chant") fight.Chants += 1;
            }
        }

        public static void TallyEvents(IEnumerable<GameEvent> events, FightTally fight, double turn)
        {
            TallyRequiems(events, fight);
            TallyRally(events, fight, turn);
        }

        /// <summary>Répond à chaque choix ouvert (Wake, Gossip, Dry Flowers, Grave Gossip, Sorrel...).</summary>
        public static void ResolveChoices(Combat combat, SimContext ctx, SimStats stats)
        {
            for (int guard = 0; guard < ChoiceGuard && combat.Result == null; guard++)
            {
                var snap = combat.Snapshot();
                if (snap.Choice == null) return;
                var res = combat.Choose(PickChoice(combat, snap, ctx));
                if (!res.Ok) return;
                TallyRequiems(res.Events, stats.Fight);
            }
        }

        private static string PickChoice(Combat combat, Snapshot snap, SimContext ctx)
        {
            if (ctx.Play == "random") return snap.Choice.Options[ctx.Rng.Int(snap.Choice.Options.Count)];
            return ctx.Bot.PickChoice(combat, snap, ctx);
        }

        /// <summary>Joue la carte choisie ; renvoie faux quand le moteur la refuse.</summary>
        public static ActionResult Play(Combat combat, PlayEntry best) => combat.PlayCard(best.Card.Uid, best.Target?.Uid);
    }
}
