using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Lullbreakers.Engine.Simulation
{
    /// <summary>Un ennemi de substitution que le bot abîme sans toucher au combat ; Voice et Brace en double pour le coup « infini » de HitRandom.</summary>
    internal sealed class SimEnemy
    {
        public string Uid;
        public double Voice;
        public double Brace;
        public int Crack;
        public int Mute;
        public double Attack;
        /// <summary>Sludge de l'ennemi (Silt) ; fractionnaire pour la part d'un tirage au hasard.</summary>
        public double Sludge;
        public string IntentKind;
        public string IntentText;

        public SimEnemy Copy() => (SimEnemy)MemberwiseClone();

        public FxTarget Target() => new FxTarget
        {
            Uid = Uid, Attacks = IntentKind == Lullbreakers.Engine.IntentKind.Attack || IntentKind == Lullbreakers.Engine.IntentKind.AttackBrace,
        };
    }

    /// <summary>L'état d'une évaluation : l'ennemi simulé, la valeur cumulée de la carte et l'état propre au champion.</summary>
    internal sealed class BenchLocal
    {
        public Snapshot Snap;
        public SimContext Ctx;
        public List<SimEnemy> Enemies;
        public double Value;
        public double Need;
        public double Voice;
        public double MaxVoice;
        public double Scale;
        public double Muffle;
        public object Champ;

        public List<SimEnemy> Alive() => Enemies.Where(e => e.Voice > 0).ToList();

        public SimEnemy Find(string uid) => uid == null ? null : Enemies.FirstOrDefault(e => e.Uid == uid);
    }

    /// <summary>Ce qu'un champion ajoute au bot à enregistrement : son état, ses verbes simulés, ses scores et ses réponses aux choix.</summary>
    internal abstract class BenchPlugin
    {
        public IReadOnlyList<string> Priority;
        public ISet<string> Skip;

        public abstract object State(Snapshot snap);

        public virtual double DamageBonus(BenchLocal local, SimEnemy enemy, bool playerCard) => 0;

        /// <summary>L'effet d'une carte du champion, lié aux verbes simulés de `rec`.</summary>
        public abstract Fx CreateFx(BenchRecorder rec, BenchLocal local, SimEnemy target, CardView card);

        public virtual double CardScore(CardView card, Snapshot snap, SimContext ctx, BenchLocal local) => 0;

        public virtual string PickChoice(Snapshot snap, SimContext ctx) => null;

        protected static double AnthemAndAlly(CardView card, Snapshot snap)
        {
            if (card.Type == CardType.Anthem) return BenchBot.AnthemScore;
            if (card.Type == CardType.Ally) return snap.Ally != null ? BenchBot.AllyReplaceScore : BenchBot.AllyScore;
            return 0;
        }

        protected static int Count(Snapshot snap, string id) => snap.Anthems.Count(a => a.Id == id);

        protected static IEnumerable<IDictionary<string, object>> Maps(object value) =>
            ((System.Collections.IEnumerable)value).Cast<IDictionary<string, object>>();

        protected static int Int(IDictionary<string, object> map, string key) => Convert.ToInt32(map[key]);
    }

    /// <summary>Les verbes communs de Combat vus par le bot : au lieu de jouer, chacun ajoute sa valeur à `Value`. Miroir de baseVerbs dans simBots.js.</summary>
    internal sealed class BenchRecorder : IFxVerbs
    {
        private readonly BenchPlugin _plugin;
        private readonly BenchLocal _local;
        private readonly SimEnemy _target;

        public BenchRecorder(BenchPlugin plugin, BenchLocal local, SimEnemy target)
        {
            _plugin = plugin;
            _local = local;
            _target = target;
        }

        public int BurnedCount => 0;
        public int PlayedBefore => _local.Ctx.PlayedThisTurn;

        /// <summary>Un coup sur un ennemi simulé ; `playerCard` faux pour un allié ou un hymne (le Mute ne s'y applique pas).</summary>
        public double Strike(SimEnemy e, double n, bool playerCard = true)
        {
            if (e == null || e.Voice <= 0 || n <= 0) return 0;
            double bonus = _plugin.DamageBonus(_local, e, playerCard);
            double scale = playerCard ? _local.Scale : _local.Muffle;
            double dmg = Math.Floor((n + bonus) * (e.Crack > 0 ? Constants.CrackFactor : 1) * scale);
            double absorbed = Math.Min(e.Brace, dmg);
            e.Brace -= absorbed;
            double dealt = Math.Min(e.Voice, dmg - absorbed);
            e.Voice -= dealt;
            _local.Value += dealt;
            if (e.Voice <= 0) _local.Value += BotKit.KillBonus + Math.Min(e.Attack, _local.Need) * _local.Ctx.DefWeight;
            return dealt;
        }

        public void Hit(int amount) => Strike(_target, amount);

        public void HitAll(int amount)
        {
            foreach (var e in _local.Alive()) Strike(e, amount);
        }

        public void HitRandom(int amount)
        {
            var list = _local.Alive();
            if (list.Count == 0) return;
            if (list.Count == 1) { Strike(list[0], amount); return; }
            var stand = list[0].Copy();
            stand.Voice = double.PositiveInfinity;
            stand.Brace = 0;
            Strike(stand, (double)amount / list.Count);
        }

        public void Guard(int amount)
        {
            double useful = Math.Min(amount, _local.Need);
            _local.Need -= useful;
            _local.Value += useful * _local.Ctx.DefWeight + (amount - useful) * BotKit.SurplusBraceValue;
        }

        public void Draw(int count) => _local.Value += BenchBot.DrawValue * count;
        public void DrawNextTurn(int count) => _local.Value += BenchBot.NextDrawValue * count;
        public void GainBeats(int count) => _local.Value += BenchBot.BeatValue * count;

        public void Crack(int amount, bool all) => Status(amount, all, true);
        public void Mute(int amount, bool all) => Status(amount, all, false);

        private void Status(int amount, bool all, bool crack)
        {
            var list = all ? _local.Alive() : new List<SimEnemy> { _target };
            foreach (var e in list.Where(x => x != null && x.Voice > 0))
            {
                if (crack) _local.Value += e.Crack > 0 ? 1 : BenchBot.CrackValue;
                else _local.Value += e.Mute > 0 ? 1 : e.Attack * (1 - Constants.MuteFactor) * _local.Ctx.DefWeight + 1;
                if (crack) e.Crack += amount; else e.Mute += amount;
            }
        }

        public void Discard(Action<string> then)
        {
            _local.Value -= BenchBot.DiscardCost;
            then?.Invoke("x");
        }

        public void BurnFromHand() => _local.Value -= BenchBot.DiscardCost;
        public void ReturnBurned() { }
        public int DiscardHand() => 0;

        public void SmashFromHand(Action<string> then)
        {
            _local.Value -= BenchBot.DiscardCost;
            then?.Invoke("x");
        }

        public void Heal(int n)
        {
            _local.Value += Math.Min(n, _local.MaxVoice - _local.Voice) * BenchBot.HealValue;
            _local.Voice += n;
        }

        public void LoseVoice(int n)
        {
            _local.Voice -= n;
            _local.Value -= n * (_local.Voice < BenchBot.LowVoice ? BenchBot.LowVoiceLossValue : BenchBot.SelfLossValue);
        }
    }

    /// <summary>
    /// Le bot de Fray, Tarry, Crank, Pager et Silt (port de makeRecorderBot dans simBots.js) : chaque carte jouable est notée en
    /// lançant son `Play` sur des verbes qui enregistrent ce qu'elle ferait, de sorte que le bot lit les chiffres du moteur.
    /// </summary>
    public sealed class BenchBot : IChampionBot
    {
        internal const double DrawValue = 1.5;
        internal const double NextDrawValue = 1.2;
        internal const double BeatValue = 2.5;
        internal const double CrackValue = 3;
        internal const double HealValue = 0.7;
        internal const double SelfLossValue = 0.8;
        internal const double LowVoiceLossValue = 1.6;
        internal const double LowVoice = 25;
        internal const double DiscardCost = 1;
        internal const double AnthemScore = 15;
        internal const double AllyScore = 14;
        internal const double AllyReplaceScore = 2;
        private const string StaticId = "static";
        private const double StaticDiscardValue = -100;

        private static readonly Regex AttackText = new Regex(@"^Attack (\d+)(?:×(\d+))?");

        private readonly BenchPlugin _plugin;

        internal BenchBot(BenchPlugin plugin)
        {
            _plugin = plugin;
        }

        public IReadOnlyList<string> RewardPriority => _plugin.Priority;
        public ISet<string> RewardSkip => _plugin.Skip;
        public IReadOnlyList<string> DraftPriority => null;

        /// <summary>Les dégâts d'une attaque annoncée, 0 quand elle vise l'allié.</summary>
        internal static double AttackOf(EnemyView enemy)
        {
            if (enemy.Intent.Target != null) return 0;
            var m = AttackText.Match(enemy.Intent.Text);
            return m.Success ? double.Parse(m.Groups[1].Value) * (m.Groups[2].Success ? double.Parse(m.Groups[2].Value) : 1) : 0;
        }

        internal static Match ParseAttack(string text) => AttackText.Match(text ?? "");

        private BenchLocal LocalOf(Snapshot snap, SimContext ctx)
        {
            var enemies = snap.Enemies.Select(e => new SimEnemy
            {
                Uid = e.Uid, Voice = e.Voice, Brace = e.Brace, Crack = e.Crack, Mute = e.Mute, Attack = AttackOf(e),
                Sludge = e.Extras != null && e.Extras.TryGetValue("sludge", out object sludge) ? Convert.ToDouble(sludge) : 0,
                IntentKind = e.Intent.Kind, IntentText = e.Intent.Text,
            }).ToList();
            double incoming = enemies.Sum(e => e.Attack);
            var p = snap.Player;
            double muffle = snap.Enemies.Any(e => e.Muffles && e.Voice > 0) ? Constants.MuffleFactor : 1;
            return new BenchLocal
            {
                Snap = snap, Ctx = ctx, Enemies = enemies, Value = 0,
                Need = Math.Max(0, incoming - p.Brace), Voice = p.Voice, MaxVoice = p.MaxVoice,
                Scale = (p.Mute > 0 ? Constants.MuteFactor : 1) * muffle, Muffle = muffle,
                Champ = _plugin.State(snap),
            };
        }

        /// <summary>Valeur d'une carte sur une cible, plus le supplément du champion (ressource restante, hymne, allié).</summary>
        internal double Score(CardView card, Snapshot snap, SimContext ctx, EnemyView target)
        {
            var def = Cards.ById[card.Id];
            var local = LocalOf(snap, ctx);
            var t = target == null ? null : local.Enemies.First(e => e.Uid == target.Uid);
            var rec = new BenchRecorder(_plugin, local, t);
            var fx = _plugin.CreateFx(rec, local, t, card);
            fx.Bind(rec, false);
            def.Play(fx);
            return local.Value + _plugin.CardScore(card, snap, ctx, local);
        }

        private (CardView Card, EnemyView Target, double PerBeat)? BestPlay(Snapshot snap, SimContext ctx)
        {
            (CardView Card, EnemyView Target, double PerBeat)? best = null;
            foreach (var card in snap.Hand.Where(c => c.Playable))
            {
                var targets = card.NeedsTarget ? snap.Enemies.ToList() : new List<EnemyView> { null };
                foreach (var target in targets)
                {
                    double s = Score(card, snap, ctx, target);
                    double perBeat = (card.Cost ?? 0) > 0 ? s / card.Cost.Value : s + BotKit.ZeroCostPerBeatBonus;
                    if (s > 0 && (best == null || perBeat > best.Value.PerBeat)) best = (card, target, perBeat);
                }
            }
            return best;
        }

        /// <summary>Joue la meilleure carte par Beat jusqu'à ce que plus rien ne vaille plus de 0 ; répond aux choix qu'une carte ouvre.</summary>
        public void PlayTurn(Combat combat, SimContext ctx, SimStats stats)
        {
            ctx.PlayedThisTurn = 0;
            for (int guard = 0; guard < BotKit.TurnGuard && combat.Result == null; guard++)
            {
                BotKit.ResolveChoices(combat, ctx, stats);
                var snap = combat.Snapshot();
                if (snap.State != "player") break;
                var best = BestPlay(snap, ctx);
                if (best == null) break;
                ctx.LastCard = best.Value.Card.Id;
                var res = combat.PlayCard(best.Value.Card.Uid, best.Value.Target?.Uid);
                if (!res.Ok) break;
                ctx.PlayedThisTurn += 1;
                stats.CountPlay(best.Value.Card.Id);
            }
            BotKit.ResolveChoices(combat, ctx, stats);
        }

        /// <summary>La carte la moins chère de la main (Static d'abord) pour une défausse.</summary>
        private string WorstCard(Snapshot snap, SimContext ctx, IReadOnlyList<string> options)
        {
            double Value(CardView c) => c.Id == StaticId ? StaticDiscardValue : Score(c, snap, ctx, snap.Enemies.Count > 0 ? snap.Enemies[0] : null);
            return snap.Hand.Where(c => options.Contains(c.Uid)).OrderBy(Value).First().Uid;
        }

        public string PickChoice(Combat combat, Snapshot snap, SimContext ctx)
        {
            var own = _plugin.PickChoice(snap, ctx);
            if (own != null) return own;
            string kind = snap.Choice.Kind;
            if (kind == ChoiceKinds.Discard || kind == ChoiceKinds.BurnHand || kind == ChoiceKinds.SmashHand) return WorstCard(snap, ctx, snap.Choice.Options);
            return snap.Choice.Options[0];
        }
    }

    public static class BenchBots
    {
        public static IChampionBot For(string champion)
        {
            switch (champion)
            {
                case "fray": return new BenchBot(new FrayPlugin());
                case "tarry": return new BenchBot(new TarryPlugin());
                case "crank": return new BenchBot(new CrankPlugin());
                case "pager": return new BenchBot(new PagerPlugin());
                case "silt": return new BenchBot(new SiltPlugin());
                default: return null;
            }
        }
    }
}
