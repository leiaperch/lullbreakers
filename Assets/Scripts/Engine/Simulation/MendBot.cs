using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lullbreakers.Engine.Simulation
{
    /// <summary>Le bot de Mend : joue d'abord les ouvreurs, garde la Chain, encaisse un Breakdown quand elle vaut le coup.</summary>
    public sealed class MendBot : IChampionBot
    {
        /// <summary>La Chain qu'un Breakdown attend tant que la main peut encore l'étendre.</summary>
        private const int BreakdownMinChain = 4;
        /// <summary>Plus petit multiplicateur qui vaut un Breakdown quand rien d'autre n'étend la Chain.</summary>
        private const int CashInMinChain = 2;
        /// <summary>Un Breakdown plus cher que ça (en Beats) ne se réserve pas.</summary>
        private const int ReserveMaxCost = 2;
        private const double ChainValue = 2.5;
        private const double CrackValue = 3;
        private const double SideBetScore = 1;
        private const double MuteValue = 2;
        private const double DrawValue = 1.5;
        private const double ZeroCostFloor = 0.1;
        private const double AnthemScore = 15;
        private const double AllyFreeScore = 14;
        private const double AllyBusyScore = 2;
        private const double RejectedScore = -1;
        private const double SignPlayScore = 1;
        private const string SignId = "allClansSign";
        private const string Brask = "brask";
        private const string SideBet = "sideBet";

        private static readonly Regex DamageText = new Regex(@"Deal (\d+) damage( twice)?");
        private static readonly Regex BonusText = new Regex(@"Deal (\d+) more if");
        private static readonly Regex BraskText = new Regex(@"deal (\d+) damage");
        private static readonly Regex ChainText = new Regex(@"Chain is (\d+) or more");
        private static readonly Regex CrackText = new Regex(@"Apply (\d+) Crack");
        private static readonly Regex MuteText = new Regex(@"Apply (\d+) Mute");
        private static readonly Regex BraceText = new Regex(@"Gain (\d+) Brace");
        private static readonly Regex AttackText = new Regex(@"^Attack (\d+)(?:×(\d+))?");

        /// <summary>Ordre des récompenses selon les combats gagnés après une première récompense tirée au hasard (`cardDeltas`, 12000 runs).</summary>
        private static readonly string[] Priority =
        {
            "patchwork", "brask", "gutturals", "truce", "ottilie", "patois", "harmony", "pinchHarmonic", "armWrestle",
            "fryScream", "bridge", "drop", "openCouncil", "bloodFeud", "cleanVocals", "chug", "sideBet", "sewnPatch",
            "endOfTheFeud", "slam", "allClansSign", "unison",
        };

        /// <summary>Récompenses refusées par la Référence : gain mesuré négatif dans la table Cartes.</summary>
        private static readonly HashSet<string> Skip = new HashSet<string>
        {
            "drop", "openCouncil", "bloodFeud", "cleanVocals", "chug", "sideBet", "sewnPatch", "endOfTheFeud", "slam",
            "allClansSign", "unison",
        };

        public IReadOnlyList<string> RewardPriority => Priority;
        public ISet<string> RewardSkip => Skip;
        public IReadOnlyList<string> DraftPriority => null;

        public string PickChoice(Combat combat, Snapshot snap, SimContext ctx) =>
            throw new InvalidOperationException($"Mend n'a pas de choix à faire : {snap.Choice.Kind}");

        /// <summary>Une carte jouable telle que le bot la voit : score, cible, aperçu de Chain et rôle.</summary>
        private sealed class Entry
        {
            public PlayEntry Play;
            public bool Breakdown;
            public bool Opener;
            public bool Sign;
            public bool Kills;
            public ChainPreview Preview;

            public CardView Card => Play.Card;
            public double Score => Play.Score;
            public EnemyView Target => Play.Target;
        }

        private static int NumberIn(Regex re, string text)
        {
            var m = re.Match(text);
            return m.Success ? int.Parse(m.Groups[1].Value) : 0;
        }

        private static CardDef DefOf(string id) => Cards.ById[id];

        private static int Chain(Snapshot snap) => Convert.ToInt32(snap.Champion["chain"]);

        private static bool Keeps(Snapshot snap) => (bool)snap.Champion["keeps"];

        private static int Signs(Snapshot snap) => Convert.ToInt32(snap.Champion["signs"]);

        private static int CostOf(CardView card) => card.Cost ?? 0;

        private static double EnemyThreat(EnemyView e)
        {
            var m = AttackText.Match(e.Intent.Text);
            if (!m.Success) return 0;
            return double.Parse(m.Groups[1].Value) * (m.Groups[2].Success ? double.Parse(m.Groups[2].Value) : 1);
        }

        /// <summary>Un ennemi qui étouffe d'abord, puis celui qui frappe le plus fort, puis le plus faible.</summary>
        private static EnemyView LatheTarget(IReadOnlyList<EnemyView> enemies)
        {
            var muffler = enemies.FirstOrDefault(e => e.Muffles);
            if (muffler != null) return muffler;
            return enemies.OrderByDescending(EnemyThreat).ThenBy(e => e.Voice).FirstOrDefault();
        }

        private static bool Kills(EnemyView enemy, double dmg, double scale)
        {
            double real = Math.Floor(dmg * (enemy.Crack > 0 ? 1.5 : 1) * scale);
            return Math.Max(0, real - enemy.Brace) >= enemy.Voice;
        }

        /// <summary>Le plus menaçant d'abord, parmi les ennemis qu'un coup tue quand il y en a.</summary>
        private static EnemyView KillTarget(Snapshot snap, double dmg)
        {
            double scale = BotKit.DamageScale(snap);
            var killable = snap.Enemies.Where(e => Kills(e, dmg, scale)).ToList();
            return LatheTarget(killable.Count > 0 ? killable : snap.Enemies);
        }

        /// <summary>Valeur d'une suite de coups sur un ennemi : le Brace et la Voice s'usent d'un coup à l'autre.</summary>
        private static double HitsValue(EnemyView enemy, IReadOnlyList<double> hits, double scale)
        {
            double brace = enemy.Brace;
            double voice = enemy.Voice;
            double sum = 0;
            foreach (double dmg in hits)
            {
                double real = Math.Floor(dmg * (enemy.Crack > 0 ? 1.5 : 1) * scale);
                double through = Math.Max(0, real - brace);
                sum += Math.Min(through, voice) + (through >= voice ? BotKit.KillBonus : 0);
                brace = Math.Max(0, brace - real);
                voice -= through;
            }
            return sum;
        }

        /// <summary>Dégâts de chaque coup d'une carte de Mend, lus dans son texte ; le bonus d'Arm Wrestle compte si la cible attaque.</summary>
        private static List<double> Hits(CardDef def, EnemyView target)
        {
            var m = DamageText.Match(def.Text);
            if (!m.Success || def.Breakdown) return new List<double>();
            bool attacks = target != null && (target.Intent.Kind == IntentKind.Attack || target.Intent.Kind == IntentKind.AttackBrace);
            int bonus = attacks ? NumberIn(BonusText, def.Text) : 0;
            return Enumerable.Repeat((double)(int.Parse(m.Groups[1].Value) + bonus), m.Groups[2].Success ? 2 : 1).ToList();
        }

        private static Entry BreakdownEntry(CardView card, CardDef def, Snapshot snap, ChainPreview preview)
        {
            double scale = BotKit.DamageScale(snap);
            int brask = snap.Ally?.Id == Brask ? NumberIn(BraskText, DefOf(Brask).Text) : 0;
            var target = def.BreakdownAll ? LatheTarget(snap.Enemies) : KillTarget(snap, preview.Damage);
            var victims = def.BreakdownAll ? snap.Enemies : new List<EnemyView> { target };
            double score = victims.Sum(e => BotKit.HitValue(e, preview.Damage, scale))
                + snap.Enemies.Sum(e => brask != 0 ? BotKit.HitValue(e, brask, scale) : 0);
            return new Entry
            {
                Play = new PlayEntry { Card = card, Score = score, Target = target },
                Breakdown = true,
                Kills = victims.Any(e => Kills(e, preview.Damage, scale)),
                Preview = preview,
            };
        }

        /// <summary>Score de l'effet simple d'une carte hors Breakdown (dégâts, Brace, statut, pioche) ; Kills vaut faux sans coup.</summary>
        private static Entry EffectEntry(CardView card, CardDef def, Snapshot snap, SimContext ctx, ChainPreview preview)
        {
            double scale = BotKit.DamageScale(snap);
            var hits = Hits(def, null);
            bool all = def.Text.Contains("to all enemies instead") && preview.Chain >= NumberIn(ChainText, def.Text);
            double crack = NumberIn(CrackText, def.Text) > 0 ? CrackValue : 0;
            double mute = NumberIn(MuteText, def.Text) > 0 ? MuteValue * (def.Text.Contains("Mute to all enemies") ? snap.Enemies.Count : 1) : 0;
            double draw = def.Text.Contains("Draw a card") ? DrawValue : 0;
            double brace = BotKit.BraceScore(NumberIn(BraceText, def.Text), snap, ctx);
            double extra = crack + mute + draw + brace;
            var entry = new Entry { Play = new PlayEntry { Card = card, Score = extra }, Preview = preview };
            if (hits.Count == 0) return entry;
            var target = all ? null : KillTarget(snap, hits.Sum() + NumberIn(BonusText, def.Text));
            var real = Hits(def, target);
            double value = all ? snap.Enemies.Sum(e => HitsValue(e, real, scale)) : HitsValue(target, real, scale);
            entry.Play.Score = value + extra;
            entry.Play.Target = target;
            entry.Kills = all ? snap.Enemies.Any(e => Kills(e, real[0], scale)) : Kills(target, real.Sum(), scale);
            return entry;
        }

        private static Entry PlainEntry(CardView card, double score, ChainPreview preview, bool opener = false, bool sign = false) =>
            new Entry { Play = new PlayEntry { Card = card, Score = score }, Opener = opener, Sign = sign, Preview = preview };

        private static Entry ChainEntry(CardView card, CardDef def, Snapshot snap, SimContext ctx, ChainPreview preview)
        {
            var entry = EffectEntry(card, def, snap, ctx, preview);
            if (def.Target == TargetMode.Always && entry.Play.Target == null) entry.Play.Target = LatheTarget(snap.Enemies);
            double chainGain = preview.Kind == "none" ? 0 : (preview.Chain - Chain(snap)) * ChainValue;
            double effect = entry.Play.Score;
            entry.Play.Score = Math.Max(effect + chainGain, effect > 0 || chainGain > 0 ? ZeroCostFloor : 0);
            return entry;
        }

        private static Entry MakeEntry(CardView card, Snapshot snap, SimContext ctx)
        {
            var def = DefOf(card.Id);
            var preview = MendChampion.PreviewChain(snap.Champion, card.Id);
            if (def.Breakdown) return BreakdownEntry(card, def, snap, preview);
            if (def.Type == CardType.Anthem)
            {
                bool owned = snap.Anthems.Any(a => a.Id == card.Id);
                return PlainEntry(card, owned ? RejectedScore : AnthemScore, preview, opener: true);
            }
            if (def.Type == CardType.Ally) return PlainEntry(card, snap.Ally != null ? AllyBusyScore : AllyFreeScore, preview, opener: true);
            if (card.Id == SideBet)
            {
                bool hasBreakdown = snap.Hand.Any(c => DefOf(c.Id).Breakdown);
                return PlainEntry(card, hasBreakdown ? SideBetScore : RejectedScore, preview);
            }
            if (card.Id == SignId) return PlainEntry(card, RejectedScore, preview, sign: true);
            return ChainEntry(card, def, snap, ctx, preview);
        }

        /// <summary>Beats que le Breakdown le moins cher de la main demande, ou 0 quand aucun ne vaut l'attente.</summary>
        private static int BreakdownReserve(List<Entry> entries)
        {
            var costs = entries.Where(e => e.Breakdown && CostOf(e.Card) <= ReserveMaxCost).Select(e => CostOf(e.Card)).ToList();
            return costs.Count > 0 ? costs.Min() : 0;
        }

        /// <summary>Vrai pour une carte qui casserait une Chain à garder, sauf si elle tue.</summary>
        private static bool BreaksChain(Entry e, Snapshot snap) =>
            e.Preview.Kind == "break" && Chain(snap) >= CashInMinChain && !e.Kills;

        private static bool IsPlain(Entry e) => !e.Breakdown && !e.Sign && e.Score > 0;

        /// <summary>Le Breakdown à jouer maintenant, ou null : Chain assez haute, un kill, ou plus rien qui l'étende.</summary>
        private static Entry CashIn(List<Entry> entries, Snapshot snap)
        {
            var breakdowns = entries.Where(e => e.Breakdown && e.Score > 0).OrderByDescending(e => e.Score).ToList();
            if (breakdowns.Count == 0) return null;
            var best = breakdowns[0];
            int chain = Chain(snap);
            int room = snap.Player.Beats - CostOf(best.Card);
            bool extended = entries.Any(e => IsPlain(e) && e.Preview.Kind != "none" && e.Preview.Kind != "break" && CostOf(e.Card) <= room);
            if (best.Kills || chain >= BreakdownMinChain) return best;
            if (Keeps(snap) || extended) return null;
            return chain >= CashInMinChain ? best : null;
        }

        private static PlayEntry PickBestOf(IEnumerable<Entry> entries) => BotKit.PickBest(entries.Select(e => e.Play));

        private static PlayEntry WithSign(Entry sign) =>
            new PlayEntry { Card = sign.Card, Score = SignPlayScore, Target = sign.Target };

        private static PlayEntry BestPlay(Snapshot snap, SimContext ctx)
        {
            ctx.Incoming = BotKit.IncomingDamage(snap);
            var entries = snap.Hand.Where(c => c.Playable).Select(card => MakeEntry(card, snap, ctx)).ToList();
            var openers = entries.Where(e => e.Opener && e.Score > 0).ToList();
            if (openers.Count > 0) return PickBestOf(openers);
            var cash = CashIn(entries, snap);
            if (cash != null)
            {
                var sign = entries.FirstOrDefault(e => e.Sign && e.Preview.Kind != "break" && Signs(snap) == 0
                    && snap.Player.Beats >= CostOf(e.Card) + CostOf(cash.Card));
                return sign != null ? WithSign(sign) : cash.Play;
            }
            int reserve = BreakdownReserve(entries);
            var pool = entries.Where(e => IsPlain(e) && !BreaksChain(e, snap)
                && (CostOf(e.Card) == 0 || snap.Player.Beats - CostOf(e.Card) >= reserve));
            var pick = PickBestOf(pool);
            if (pick != null) return pick;
            bool keepsChain = Keeps(snap) && Chain(snap) >= CashInMinChain;
            var lastResort = entries.Where(e => IsPlain(e) && !(keepsChain && e.Preview.Kind == "break"));
            return PickBestOf(lastResort)
                ?? PickBestOf(entries.Where(e => e.Breakdown && e.Score > 0 && e.Preview.Multiplier >= CashInMinChain && !Keeps(snap)));
        }

        /// <summary>Un tour de Mend : la meilleure carte par Beat, Chain d'abord, jusqu'à ce que plus rien ne vaille la peine.</summary>
        public void PlayTurn(Combat combat, SimContext ctx, SimStats stats)
        {
            for (int guard = 0; guard < BotKit.TurnGuard && combat.Result == null; guard++)
            {
                var best = BestPlay(combat.Snapshot(), ctx);
                if (best == null) break;
                bool aimed = DefOf(best.Card.Id).Target == TargetMode.Always;
                if (!combat.PlayCard(best.Card.Uid, aimed ? best.Target?.Uid : null).Ok) break;
                stats.CountPlay(best.Card.Id);
            }
        }
    }
}
