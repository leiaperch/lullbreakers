using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>Ce que les cartes de Silt demandent au kit ; le bot de simulation en donne une version qui enregistre sans jouer.</summary>
    public interface ISiltApi
    {
        int SludgeOn(FxTarget target);
        void Sludge(FxTarget target, int n);
        void SludgeAll(int n);
        void SludgeRandom(int n);
        void DoubleSludge(FxTarget target);
        void HoldSludge(FxTarget target);
        void ArmHeavy(int n);
        void HeavyHit(FxTarget target, int n, int counted);
        void HeavyHitAll(int n);
        int EnemiesWithSludge();
        int TotalSludge();
        bool BoggedThisTurn();
        void LowTide();
        void MoveSludge(FxTarget target);
    }

    /// <summary>API d'effets de Silt : les verbes communs plus la Sludge et les coups Heavy.</summary>
    public sealed class SiltFx : Fx
    {
        private readonly ISiltApi _kit;
        private readonly FxTarget _target;

        internal SiltFx(ISiltApi kit, FxTarget target)
        {
            _kit = kit;
            _target = target;
        }

        public int SludgeOn() => _kit.SludgeOn(_target);
        public void Sludge(int n) => _kit.Sludge(_target, n);
        public void SludgeAll(int n) => _kit.SludgeAll(n);
        public void SludgeRandom(int n) => _kit.SludgeRandom(n);
        public void DoubleSludge() => _kit.DoubleSludge(_target);
        public void HoldSludge() => _kit.HoldSludge(_target);
        public void ArmHeavy(int n) => _kit.ArmHeavy(n);
        public void HeavyHit(int n, int counted = 1) => _kit.HeavyHit(_target, n, counted);
        public void HeavyHitAll(int n) => _kit.HeavyHitAll(n);
        public int EnemiesWithSludge() => _kit.EnemiesWithSludge();
        public int TotalSludge() => _kit.TotalSludge();
        public bool BoggedThisTurn() => _kit.BoggedThisTurn();
        public void LowTide() => _kit.LowTide();
        public void MoveSludge() => _kit.MoveSludge(_target);
    }

    /// <summary>
    /// Le kit de Silt : la Sludge de chaque ennemi, l'enlisement qui retient son action et les cartes Heavy.
    /// L'enlisement passe par BeforeEnemyAct, l'usure de la Sludge par StartTurn (juste après la phase ennemie).
    /// </summary>
    public sealed class SiltKit : IKit, ISiltApi
    {
        private readonly ICombatHost _host;
        private readonly Dictionary<string, int> _sludge = new Dictionary<string, int>();
        /// <summary>Ennemis enlisés par Low Tide : ils sautent leur prochaine action sans payer de Sludge.</summary>
        private readonly HashSet<string> _stalled = new HashSet<string>();
        /// <summary>Ennemis dont l'action a été retenue dans cette phase : une seconde action de la même phase passe.</summary>
        private readonly HashSet<string> _heldBack = new HashSet<string>();
        /// <summary>Ennemis retardés, par uid : l'intention affaiblie qu'ils joueront, valable tant que c'est encore leur intention.</summary>
        private readonly Dictionary<string, Intent> _delayed = new Dictionary<string, Intent>();
        private HashSet<string> _slowed = new HashSet<string>();
        /// <summary>Death Penalty : les ennemis enlisés dans cette phase (_furious) sont armés au tour suivant et agissent encore (_raging).</summary>
        private HashSet<string> _furious = new HashSet<string>();
        private HashSet<string> _raging = new HashSet<string>();
        private int _ring;
        private int _cardBonus;
        private bool _skipWear;

        public SiltKit(ICombatHost host)
        {
            _host = host;
        }

        private static bool IsAttack(Intent intent) => intent.Kind == IntentKind.Attack || intent.Kind == IntentKind.AttackBrace;

        public bool IsLoud() => false;

        public Dictionary<string, object> PlayerView() => new Dictionary<string, object>
        {
            { "feedback", 0 }, { "feedbackMax", 0 }, { "posture", "quiet" },
        };

        public Dictionary<string, object> ChampionView() => new Dictionary<string, object>
        {
            { "id", "silt" },
            { "bogAt", SiltChampion.BogAt },
            { "bogCost", SiltChampion.BogCost },
            { "bogMalus", SiltChampion.BogDamageMalus },
            { "heavyPerSludge", SiltChampion.HeavyPerSludge },
            { "everyOtherTurn", _host.AnthemCount(SiltChampion.StagnantCard) > 0 },
        };

        /// <summary>Par ennemi : sa Sludge, s'il s'enlise à sa prochaine action, si son intention est retardée et s'il agit deux fois.</summary>
        public Dictionary<string, object> EnemyExtras(Enemy e) => new Dictionary<string, object>
        {
            { "sludge", SludgeOf(e) }, { "bogging", WillBog(e) }, { "delayed", IsDelayed(e) }, { "furious", _raging.Contains(e.Uid) },
        };

        public int BeatBonus() => 0;

        public int Cost(CardDef def, Card card) => def.Cost;

        /// <summary>La phase ennemie est finie : la Sludge s'use et la liste des actions retenues se vide.</summary>
        public void StartTurn()
        {
            _heldBack.Clear();
            _stalled.Clear();
            _raging = _furious;
            _furious = new HashSet<string>();
            Wear();
        }

        /// <summary>Death Penalty : un ennemi libéré de la boue agit encore, une fois par phase ; sa seconde attaque perd SiltFuryMalus par coup.</summary>
        public int ExtraActions(Enemy e)
        {
            if (!_raging.Remove(e.Uid)) return 0;
            if (IsAttack(e.Intent)) e.Intent = e.Intent.WithAmount(Math.Max(0, e.Intent.Amount - ChallengeRules.SiltFuryMalus));
            return ChallengeRules.SiltFuryActions;
        }

        /// <summary>Double Time : le Drill Instructor lâche toute sa Sludge.</summary>
        public void ShedSludge(Enemy e) => _sludge[e.Uid] = 0;

        public void EndTurn() => _ring = 0;

        /// <summary>Une carte Heavy prend le bonus de Let It Ring ; le bonus est dépensé même si la carte ne touche pas.</summary>
        public void BeforePlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target)
        {
            if (!def.Heavy) return;
            _cardBonus = _ring;
            _ring = 0;
        }

        public void AfterPlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target) => _cardBonus = 0;

        public void OnEnemyAttack() { }

        /// <summary>Vrai quand l'action de l'ennemi est retenue : sa Sludge est payée, son intention attend et perd des dégâts.</summary>
        public bool BeforeEnemyAct(Enemy e)
        {
            if (_stalled.Remove(e.Uid))
            {
                HoldBack(e);
                return true;
            }
            if (_heldBack.Contains(e.Uid) || !WillBog(e)) return false;
            _sludge[e.Uid] = SludgeOf(e) - SiltChampion.BogCost;
            Bog(e);
            HoldBack(e);
            return true;
        }

        private void HoldBack(Enemy e)
        {
            _heldBack.Add(e.Uid);
            if (_host.Challenge) _furious.Add(e.Uid);
        }

        public Fx MakeFx(PlayRecord record, Enemy target, bool loud, Card card) => new SiltFx(this, FxTarget.Of(target));

        /// <summary>La cible, même tombée pendant la carte : le proto applique la Sludge à l'ennemi que le coup vient d'abattre.</summary>
        private Enemy Find(FxTarget target) => target?.Enemy;

        internal int SludgeOf(Enemy e) => e != null && _sludge.TryGetValue(e.Uid, out int n) ? n : 0;

        private bool WillBog(Enemy e) => _stalled.Contains(e.Uid) || SludgeOf(e) >= SiltChampion.BogAt;

        private bool IsDelayed(Enemy e) => _delayed.TryGetValue(e.Uid, out var intent) && ReferenceEquals(intent, e.Intent);

        private void Add(Enemy e, int n)
        {
            if (e == null || n <= 0) return;
            _sludge[e.Uid] = SludgeOf(e) + n;
            _host.Emit("status", $"{e.Def.Name} gets Sludge {n}");
        }

        public int SludgeOn(FxTarget target) => SludgeOf(Find(target));

        public void Sludge(FxTarget target, int n) => Add(Find(target), n);

        public void SludgeAll(int n)
        {
            foreach (var e in _host.Alive()) Add(e, n);
        }

        public void SludgeRandom(int n)
        {
            var alive = _host.Alive();
            if (alive.Count > 0) Add(_host.Rng.Pick(alive), n);
        }

        public void DoubleSludge(FxTarget target)
        {
            var e = Find(target);
            Add(e, SludgeOf(e));
        }

        public void HoldSludge(FxTarget target)
        {
            var e = Find(target);
            if (e != null) _slowed.Add(e.Uid);
        }

        public void ArmHeavy(int n) => _ring += n;

        public int EnemiesWithSludge() => _host.Alive().Count(e => SludgeOf(e) > 0);

        public int TotalSludge() => _host.Alive().Sum(SludgeOf);

        public bool BoggedThisTurn() => _host.Alive().Any(WillBog);

        private int HeavyBonus(Enemy e, int counted) => SiltChampion.HeavyPerSludge * counted * SludgeOf(e) + _cardBonus;

        public void HeavyHit(FxTarget fxTarget, int n, int counted)
        {
            var target = Find(fxTarget);
            if (target != null) _host.DamageEnemy(target, n + HeavyBonus(target, counted), true);
        }

        public void HeavyHitAll(int n)
        {
            double muffle = _host.MuffleFactor();
            foreach (var e in _host.Alive()) _host.DamageEnemy(e, n + HeavyBonus(e, 1), true, muffle);
        }

        /// <summary>Back Door : toute la Sludge de `from` passe à l'autre ennemi qui en porte le plus (le premier à égalité).</summary>
        public void MoveSludge(FxTarget fxTarget)
        {
            var from = Find(fxTarget);
            int amount = SludgeOf(from);
            var others = _host.Alive().Where(e => e != from).ToList();
            if (from == null || amount <= 0 || others.Count == 0) return;
            var to = others.Aggregate((best, e) => SludgeOf(e) > SludgeOf(best) ? e : best);
            _sludge[from.Uid] = 0;
            Add(to, amount);
        }

        /// <summary>L'intention reste et passe au tour suivant ; une attaque perd BogDamageMalus par coup, une seule fois même retardée plusieurs fois.</summary>
        private void Bog(Enemy e)
        {
            if (!IsDelayed(e))
            {
                var intent = e.Intent;
                var weakened = IsAttack(intent) ? intent.WithAmount(Math.Max(0, intent.Amount - SiltChampion.BogDamageMalus)) : intent;
                _delayed[e.Uid] = weakened;
                e.Intent = weakened;
            }
            _host.Emit("bog", $"{e.Def.Name} is bogged down: its intent waits a turn", new Dictionary<string, object> { { "enemy", e.Uid } });
            int feeders = _host.AnthemCount(SiltChampion.FeederCard);
            if (feeders > 0) DrawFor(SiltChampion.BogDraw * feeders);
        }

        private void DrawFor(int n)
        {
            if (_host.InTurn()) _host.Draw(n);
            else _host.DrawNextTurn(n);
        }

        /// <summary>Chaque ennemi qui porte de la Sludge est retenu à sa prochaine action, perd toute sa Sludge et voit son intention affaiblie tout de suite.</summary>
        public void LowTide()
        {
            foreach (var e in _host.Alive().Where(x => SludgeOf(x) > 0 && !_stalled.Contains(x.Uid)).ToList())
            {
                _sludge[e.Uid] = 0;
                _stalled.Add(e.Uid);
                Bog(e);
            }
        }

        /// <summary>
        /// Chaque ennemi perd son usure de Sludge ; Stagnant Water saute un tour sur deux, Slow Hand protège sa cible un tour.
        /// Planet Caravan : un ennemi seul s'use deux fois plus vite, et la Sludge de chacun dérive ensuite vers le suivant.
        /// </summary>
        private void Wear()
        {
            bool everyOther = _host.AnthemCount(SiltChampion.StagnantCard) > 0;
            _skipWear = everyOther && !_skipWear;
            var held = _slowed;
            _slowed = new HashSet<string>();
            if (!_skipWear) WearAway(held);
            if (_host.Challenge2) Drift();
        }

        private void WearAway(HashSet<string> held)
        {
            var alive = _host.Alive();
            int wear = _host.Challenge2 && alive.Count == 1 ? Challenge2Rules.SiltLoneWear : SiltChampion.Wear;
            foreach (var e in alive.Where(x => !held.Contains(x.Uid)))
            {
                if (SludgeOf(e) > 0) _sludge[e.Uid] = Math.Max(0, SludgeOf(e) - wear);
            }
        }

        /// <summary>Une part de la Sludge de chaque ennemi (arrondie au-dessous) passe à l'ennemi suivant, le dernier au premier ; le reste est perdu.</summary>
        private void Drift()
        {
            var alive = _host.Alive();
            if (alive.Count < 2) return;
            var moved = alive.Select(e => (int)Math.Floor(SludgeOf(e) * Challenge2Rules.SiltDriftShare)).ToList();
            for (int i = 0; i < alive.Count; i++) _sludge[alive[(i + 1) % alive.Count].Uid] = moved[i];
        }
    }

    public static class SiltChampion
    {
        public const string Name = "Silt";

        /// <summary>Sludge qu'un ennemi doit porter pour s'enliser quand il va agir, et ce que l'enlisement lui coûte.</summary>
        internal const int BogAt = 4;
        internal const int BogCost = 3;
        /// <summary>Dégâts que l'attaque retardée perd par coup.</summary>
        internal const int BogDamageMalus = 5;
        internal const int HeavyPerSludge = 3;
        internal const int Wear = 1;
        internal const int BogDraw = 1;
        internal const string StagnantCard = "stagnantWater";
        internal const string FeederCard = "bottomFeeder";

        private const int TenTonStep = 3;
        private const int DeadCalmPerSludge = 2;
        private const int TarPitDamage = 3;
        private const int TarPitSludge = 2;
        private const int DowntunedDamage = 6;
        private const int WadeInDamage = 4;
        private const int WadeInSludge = 1;
        private const int WadeInSludgeBogged = 2;
        private const int LowEDamage = 3;
        private const int GreatcoatBrace = 7;
        private const int PatientBrace = 4;
        private const int PatientPerEnemy = 2;
        private const int MurkSludge = 3;
        private const int CastTheLineSludge = 1;
        private const int SlowHandDamage = 5;
        private const int WallOfAmpsBrace = 12;
        private const int LetItRingBonus = 4;
        private const int BogDownDamage = 2;
        private const int BogDownSludge = 1;
        private const int RiptideDamage = 8;
        private const int RiptideSludge = 1;
        private const int WaitItOutBrace = 6;
        private const int WaitItOutMore = 6;
        private const int SinkingDamage = 10;
        private const int SinkingSludge = 2;
        private const int PatrolBootsBrace = 5;
        private const int PatrolBootsSludge = 2;
        private const int WarBogsDamage = 5;
        private const int IronMudDamage = 12;
        private const int IronMudCounted = 2;
        private const int TenTonDamage = 4;

        private static CardDef Card(
            string id, string name, int cost, CardType type, Rarity rarity, TargetMode target, string text,
            Action<SiltFx> play, bool burn = false, bool heavy = false, bool story = false)
        {
            return new CardDef
            {
                Id = id, Name = name, Cost = cost, Type = type, Rarity = rarity, Target = target, Text = text,
                Burn = burn, Heavy = heavy, Story = story, Play = fx => play((SiltFx)fx),
            };
        }

        private static readonly CardDef[] CardList =
        {
            Card("tarPit", "Tar Pit", 1, CardType.Attack, Rarity.Starter, TargetMode.Always, "Deal 3 damage. Apply 2 Sludge.",
                fx =>
                {
                    fx.Hit(TarPitDamage);
                    fx.Sludge(TarPitSludge);
                }),
            Card("downtuned", "Downtuned", 2, CardType.Attack, Rarity.Starter, TargetMode.Always, "Heavy. Deal 6 damage.",
                fx => fx.HeavyHit(DowntunedDamage), heavy: true),
            Card("wadeIn", "Wade In", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 4 damage. Apply 1 Sludge, or 2 if the target already has Sludge.",
                fx =>
                {
                    bool had = fx.SludgeOn() > 0;
                    fx.Hit(WadeInDamage);
                    fx.Sludge(had ? WadeInSludgeBogged : WadeInSludge);
                }),
            Card("lowE", "Low E", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Heavy. Deal 3 damage.",
                fx => fx.HeavyHit(LowEDamage), heavy: true),
            Card("greatcoat", "Greatcoat", 1, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 7 Brace.",
                fx => fx.Guard(GreatcoatBrace)),
            Card("patient", "Patient", 1, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 4 Brace, plus 2 for each enemy with Sludge.",
                fx => fx.Guard(PatientBrace + PatientPerEnemy * fx.EnemiesWithSludge())),
            Card("murk", "Murk", 1, CardType.Trick, Rarity.Common, TargetMode.Always, "Apply 3 Sludge.",
                fx => fx.Sludge(MurkSludge)),
            Card("castTheLine", "Cast the Line", 0, CardType.Trick, Rarity.Common, TargetMode.Never,
                "Draw a card. Apply 1 Sludge to a random enemy.",
                fx =>
                {
                    fx.Draw(1);
                    fx.SludgeRandom(CastTheLineSludge);
                }),
            Card("slowHand", "Slow Hand", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 5 damage. The target's Sludge doesn't wear off this turn.",
                fx =>
                {
                    fx.Hit(SlowHandDamage);
                    fx.HoldSludge();
                }),
            Card("wallOfAmps", "Wall of Amps", 2, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 12 Brace.",
                fx => fx.Guard(WallOfAmpsBrace)),
            Card("letItRing", "Let It Ring", 1, CardType.Trick, Rarity.Common, TargetMode.Never,
                "Your next Heavy card this turn deals 4 more damage. Draw a card.",
                fx =>
                {
                    fx.ArmHeavy(LetItRingBonus);
                    fx.Draw(1);
                }),
            Card("bogDown", "Bog Down", 1, CardType.Attack, Rarity.Common, TargetMode.Never,
                "Deal 2 damage and apply 1 Sludge to all enemies.",
                fx =>
                {
                    fx.HitAll(BogDownDamage);
                    fx.SludgeAll(BogDownSludge);
                }),
            Card("riptide", "Riptide", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Always, "Heavy. Deal 8 damage. Apply 1 Sludge.",
                fx =>
                {
                    fx.HeavyHit(RiptideDamage);
                    fx.Sludge(RiptideSludge);
                }, heavy: true),
            Card(StagnantCard, "Stagnant Water", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "Sludge wears off every other turn instead of every turn.", fx => { }),
            Card("undertow", "Undertow", 1, CardType.Trick, Rarity.Uncommon, TargetMode.Always, "Double the Sludge on an enemy. Burn.",
                fx => fx.DoubleSludge(), burn: true),
            Card("waitItOut", "Wait It Out", 1, CardType.Guard, Rarity.Uncommon, TargetMode.Never,
                "Gain 6 Brace. If an enemy is bogged down this turn, gain 6 more.",
                fx => fx.Guard(WaitItOutBrace + (fx.BoggedThisTurn() ? WaitItOutMore : 0))),
            Card("siltLine", "Silt Line", 0, CardType.Attack, Rarity.Uncommon, TargetMode.Always, "Deal 1 damage for each Sludge on the target.",
                fx =>
                {
                    int sludge = fx.SludgeOn();
                    if (sludge > 0) fx.Hit(sludge);
                }),
            Card("sinking", "Sinking", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Always, "Deal 10 damage. Apply 2 Sludge.",
                fx =>
                {
                    fx.Hit(SinkingDamage);
                    fx.Sludge(SinkingSludge);
                }),
            Card("patrolBoots", "Patrol Boots", 1, CardType.Guard, Rarity.Uncommon, TargetMode.Always, "Gain 5 Brace. Apply 2 Sludge.",
                fx =>
                {
                    fx.Guard(PatrolBootsBrace);
                    fx.Sludge(PatrolBootsSludge);
                }),
            Card("warBogs", "War Bogs", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Never, "Heavy. Deal 5 damage to all enemies.",
                fx => fx.HeavyHitAll(WarBogsDamage), heavy: true),
            Card("ironMud", "Iron Mud", 3, CardType.Attack, Rarity.Rare, TargetMode.Always, "Heavy, counted twice. Deal 12 damage.",
                fx => fx.HeavyHit(IronMudDamage, IronMudCounted), heavy: true),
            Card("tenTonRiff", "Ten Ton Riff", 2, CardType.Attack, Rarity.Rare, TargetMode.Always,
                "Heavy. Deal 4 damage, once more for every 3 Sludge on the target.",
                fx =>
                {
                    int hits = 1 + fx.SludgeOn() / TenTonStep;
                    for (int i = 0; i < hits; i++) fx.HeavyHit(TenTonDamage);
                }, heavy: true),
            Card("deadCalm", "Dead Calm", 2, CardType.Guard, Rarity.Rare, TargetMode.Never, "Gain 2 Brace for each Sludge on all enemies.",
                fx => fx.Guard(DeadCalmPerSludge * fx.TotalSludge())),
            Card(FeederCard, "Bottom Feeder", 1, CardType.Anthem, Rarity.Rare, TargetMode.Never,
                "Whenever an enemy is bogged down, draw a card.", fx => { }),
            Card("backDoor", "Back Door", 0, CardType.Trick, Rarity.Rare, TargetMode.Always, "Move all Sludge from one enemy onto another. Burn.",
                fx => fx.MoveSludge(), burn: true, story: true),
            Card("lowTide", "Low Tide", 1, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Every enemy with Sludge is bogged down at once, whatever its Sludge. Remove their Sludge. Burn.",
                fx => fx.LowTide(), burn: true),
        };

        public static readonly ChampionDef Def = new ChampionDef
        {
            Id = "silt",
            Name = Name,
            Pronoun = "he",
            StarterDeck = new[] { "hit", "hit", "cover", "cover", "tarPit", "tarPit", "downtuned", "wadeIn", "greatcoat", "murk" },
            RewardPool = CardList
                .Where(d => !d.Story && (d.Rarity == Rarity.Common || d.Rarity == Rarity.Uncommon || d.Rarity == Rarity.Rare))
                .Select(d => d.Id).ToList(),
            Cards = CardList,
            CreateKit = host => new SiltKit(host),
        };
    }
}
