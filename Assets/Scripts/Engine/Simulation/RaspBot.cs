using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine.Simulation
{
    /// <summary>Le bot de Rasp : score par carte, seuil de Go Loud, valeur des Brace utiles.</summary>
    public sealed class RaspBot : IChampionBot
    {
        private static readonly string[] ReleaseCards = { "kickThePedal", "turnItUp", "overload" };
        private const double FeedbackValue = 0.6;
        private const int KickDamage = 4;
        private const double ReleaseExtra = 2;
        private const double AnthemScore = 15;
        private const double AllyFreeScore = 14;
        private const double AllyBusyScore = 2;
        private const double CrackBonus = 3;
        private const double MuteBonus = 2;
        private const int FlannelLoudGain = 6;
        private const double DefaultScore = 0.5;

        private static readonly Dictionary<string, double> Brace = new Dictionary<string, double>
        {
            { "cover", 5 }, { "hum", 5 }, { "flannelLayers", 9 }, { "dustDay", 2 }, { "touchMeImStatic", 8 },
        };

        private static readonly string[] Priority =
        {
            "gravy", "flannelLayers", "touchMeImStatic", "quietLoud", "nightjar", "blackStaticSun", "slacker",
            "attentionCitizens", "meh", "sludge", "loFi", "everySpeaker", "overload", "detune", "forcedSmile", "fuzz",
            "dropD", "dustDay", "unplugged", "snooze", "pirateBroadcast", "turnItUp",
        };

        private static readonly HashSet<string> Skip = new HashSet<string>
        {
            "detune", "forcedSmile", "fuzz", "dropD", "dustDay", "unplugged", "snooze", "pirateBroadcast", "turnItUp",
        };

        public IReadOnlyList<string> RewardPriority => Priority;
        public ISet<string> RewardSkip => Skip;
        public IReadOnlyList<string> DraftPriority => null;

        public string PickChoice(Combat combat, Snapshot snap, SimContext ctx) =>
            throw new InvalidOperationException($"Rasp n'a pas de choix à faire : {snap.Choice.Kind}");

        private struct Damage
        {
            public double Dmg;
            public bool All;
        }

        /// <summary>Dégâts bruts d'un coup, avant Crack ; `All` marque un coup de zone.</summary>
        private static Damage? DamageOf(string id, bool loud, double feedback)
        {
            switch (id)
            {
                case "hit": return new Damage { Dmg = 6 };
                case "kickThePedal": return new Damage { Dmg = 4 };
                case "dropD": return new Damage { Dmg = loud ? 8 : 6 };
                case "fuzz": return new Damage { Dmg = loud ? 9 : 6 };
                case "attentionCitizens": return new Damage { Dmg = 5, All = loud };
                case "detune": return new Damage { Dmg = 5 };
                case "sludge": return new Damage { Dmg = 12 };
                case "forcedSmile": return new Damage { Dmg = 4 + feedback };
                case "pirateBroadcast": return new Damage { Dmg = 6, All = true };
                case "blackStaticSun": return new Damage { Dmg = 20, All = loud };
                default: return null;
            }
        }

        private static double ReleaseValue(Snapshot snap, string id, List<string> anthems)
        {
            double fb = BotKit.Feedback(snap);
            int times = anthems.Contains("everySpeaker") ? 2 : 1;
            double per = Math.Floor(fb * 2 * (id == "overload" ? 2 : 1) * BotKit.DamageScale(snap));
            return snap.Enemies.Sum(e => Math.Min(e.Voice, per * times) + (per * times >= e.Voice ? BotKit.KillBonus : 0));
        }

        private static PlayEntry Scored(CardView card, double score, EnemyView target = null) =>
            new PlayEntry { Card = card, Score = score, Target = target };

        private static PlayEntry ScoreRelease(CardView card, Snapshot snap, SimContext ctx, List<string> anthems)
        {
            string id = card.Id;
            double release = ReleaseValue(snap, id, anthems);
            double scale = BotKit.DamageScale(snap);
            double fb = BotKit.Feedback(snap);
            double reach = Math.Floor(fb * 2 * (id == "overload" ? 2 : 1) * scale);
            bool killsAll = snap.Enemies.All(e => e.Voice <= reach);
            if (fb < ctx.Threshold && !killsAll) return Scored(card, -1);
            var kickTarget = id == "kickThePedal" ? BotKit.PickTarget(snap.Enemies, KickDamage, scale) : null;
            double extra = id == "kickThePedal" ? BotKit.HitValue(kickTarget, KickDamage, scale) : ReleaseExtra;
            return Scored(card, release + extra, kickTarget);
        }

        private static PlayEntry ScoreBrace(CardView card, Snapshot snap, SimContext ctx, bool loud, double quietBonus)
        {
            string id = card.Id;
            double need = Math.Max(0, ctx.Incoming - snap.Player.Brace);
            double gain = id == "flannelLayers" && loud ? FlannelLoudGain : Brace[id];
            double useful = Math.Min(gain, need);
            double fb = (id == "hum" && !loud ? 1 : 0) + (id == "dustDay" ? 1 : 0);
            return Scored(card, useful * ctx.DefWeight + (gain - useful) * BotKit.SurplusBraceValue + fb * FeedbackValue + quietBonus);
        }

        private static PlayEntry ScoreCard(CardView card, Snapshot snap, SimContext ctx)
        {
            double feedback = BotKit.Feedback(snap);
            bool loud = BotKit.Posture(snap) == "loud";
            double quietBonus = loud ? 0 : FeedbackValue * (feedback < Constants.FeedbackMax ? 1 : 0);
            string id = card.Id;
            var anthems = snap.Anthems.Select(a => a.Id).ToList();

            if (ReleaseCards.Contains(id)) return ScoreRelease(card, snap, ctx, anthems);
            if (card.Type == CardType.Anthem) return Scored(card, AnthemScore);
            if (card.Type == CardType.Ally) return Scored(card, snap.Ally != null ? AllyBusyScore : AllyFreeScore);
            if (Brace.ContainsKey(id)) return ScoreBrace(card, snap, ctx, loud, quietBonus);
            var d = DamageOf(id, loud, feedback);
            if (d.HasValue) return ScoreDamage(card, d.Value, snap, quietBonus);
            switch (id)
            {
                case "meh": return Scored(card, 4 + quietBonus);
                case "loFi": return Scored(card, 3 * FeedbackValue * 2);
                case "snooze": return Scored(card, 4 + quietBonus);
                case "unplugged": return Scored(card, loud ? 8 : 4 * FeedbackValue + 1);
                default: return Scored(card, DefaultScore + quietBonus);
            }
        }

        private static PlayEntry ScoreDamage(CardView card, Damage d, Snapshot snap, double quietBonus)
        {
            double scale = BotKit.DamageScale(snap);
            if (d.All) return Scored(card, snap.Enemies.Sum(e => BotKit.HitValue(e, d.Dmg, scale)) + quietBonus);
            var target = BotKit.PickTarget(snap.Enemies, d.Dmg, scale);
            double crack = card.Id == "detune" ? CrackBonus : 0;
            double mute = card.Id == "attentionCitizens" ? MuteBonus : 0;
            return Scored(card, BotKit.HitValue(target, d.Dmg, scale) + crack + mute + quietBonus, target);
        }

        /// <summary>Un tour du bot : la meilleure carte par Beat jusqu'à ce que plus rien ne vaille la peine.</summary>
        public void PlayTurn(Combat combat, SimContext ctx, SimStats stats)
        {
            for (int guard = 0; guard < BotKit.TurnGuard && combat.Result == null; guard++)
            {
                var snap = combat.Snapshot();
                ctx.Incoming = BotKit.IncomingDamage(snap);
                var best = BotKit.PickBest(snap.Hand.Where(c => c.Playable).Select(c => ScoreCard(c, snap, ctx)));
                if (best == null) break;
                if (ReleaseCards.Contains(best.Card.Id)) stats.Releases.Add((int)BotKit.Feedback(snap));
                if (!BotKit.Play(combat, best).Ok) break;
                stats.CountPlay(best.Card.Id);
            }
        }
    }
}
