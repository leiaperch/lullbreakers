using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>API d'effets de Pager : les verbes communs (dont Hit, qui déborde avec Stereo) plus le Rack d'effets branchés.</summary>
    public interface IPagerApi
    {
        int RackCount { get; }
        int RackCapacity { get; }
        bool IsPlugged(FxTarget target);
        void Hit(FxTarget target, int n);
        void Plug(string effect, string targetUid);
        void TweakChoice();
        void TweakAll();
        void PullThePlug(Action<int> then);
        void HotSwap(FxTarget target);
        int UnplugAll();
        int UnplugFilters();
    }

    public sealed class PagerFx : Fx
    {
        private readonly IPagerApi _kit;
        private readonly FxTarget _target;

        internal PagerFx(IPagerApi kit, FxTarget target)
        {
            _kit = kit;
            _target = target;
        }

        public bool TargetAttacks => _target != null && _target.Attacks;
        public bool TargetPlugged => _kit.IsPlugged(_target);
        public int RackCount => _kit.RackCount;
        public bool RackFull => _kit.RackCount >= _kit.RackCapacity;
        public override void Hit(int n) => _kit.Hit(_target, n);
        public void PlugIn(string effect) => _kit.Plug(effect, PagerChampion.EnemyEffects.Contains(effect) ? _target.Uid : null);
        public void TweakChoice() => _kit.TweakChoice();
        public void TweakAll() => _kit.TweakAll();
        public void PullThePlug(Action<int> then) => _kit.PullThePlug(then);
        public void HotSwap() => _kit.HotSwap(_target);
        public int UnplugAll() => _kit.UnplugAll();
        public int UnplugFilters() => _kit.UnplugFilters();
    }

    /// <summary>Le kit de Pager : le Rack, ses niveaux, Tweak, Stereo, Compressor et les alliés qui le branchent.</summary>
    public sealed class PagerKit : IKit, IPagerApi
    {
        private sealed class Entry
        {
            public string Uid;
            public string Effect;
            public string TargetUid;
            public int Level;
        }

        private readonly ICombatHost _host;
        private List<Entry> _rack = new List<Entry>();
        private int _counter;
        private readonly int _rackSize;
        private readonly int _levelMax;

        public PagerKit(ICombatHost host)
        {
            _host = host;
            _rackSize = host.Challenge2 ? Challenge2Rules.PagerRackSize : PagerChampion.RackSize;
            _levelMax = host.Challenge2 ? Challenge2Rules.PagerLevelMax : PagerChampion.LevelMax;
        }

        public int RackCapacity => _rackSize;

        public int RackCount => Entries().Count;

        public bool IsLoud() => false;

        public Dictionary<string, object> PlayerView() => new Dictionary<string, object>
        {
            { "feedback", 0 }, { "feedbackMax", 0 }, { "posture", "quiet" },
        };

        public Dictionary<string, object> ChampionView()
        {
            var rack = Entries().Select(e => new Dictionary<string, object>
            {
                { "uid", e.Uid }, { "effect", e.Effect }, { "target", e.TargetUid ?? PagerChampion.SelfTarget }, { "level", e.Level },
            }).ToList();
            return new Dictionary<string, object>
            {
                { "id", "pager" }, { "rack", rack }, { "capacity", _rackSize }, { "maxLevel", _levelMax },
            };
        }

        public int BeatBonus() => 0;

        public int Cost(CardDef def, Card card) => def.Cost;

        /// <summary>Shunt, Lag et We Got the Plugs d'abord, puis Compressor, pour qu'un effet branché ce tour compte aussitôt.</summary>
        /// <summary>Défi : ChallengeRules.PagerPlugs effets sont branchés au niveau 1, tirés sur le générateur du défi pour ne déplacer aucun autre tirage.</summary>
        public void StartFight()
        {
            if (!_host.Challenge) return;
            for (int i = 0; i < ChallengeRules.PagerPlugs; i++) PlugRandom(_host.ChallengeRng);
        }

        /// <summary>Un effet au hasard, sur un ennemi au hasard si c'est un filtre ; une combinaison déjà branchée est retirée de nouveau.</summary>
        private void PlugRandom(Rng rng)
        {
            var alive = _host.Alive();
            for (int i = 0; i < ChallengeRules.PagerTries; i++)
            {
                string effect = rng.Pick(PagerChampion.AllEffects);
                string targetUid = PagerChampion.EnemyEffects.Contains(effect) ? rng.Pick(alive).Uid : null;
                if (Find(effect, targetUid) != null) continue;
                Plug(effect, targetUid);
                return;
            }
        }

        public void StartTurn()
        {
            Shunt();
            Lag();
            Plugs();
            Compress();
        }

        public void EndTurn() { }

        public void AfterPlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target) { }

        public void OnEnemyAttack() { }

        /// <summary>Low-pass rogne le coup, puis Gate l'annule quand il ne dépasse pas le seuil.</summary>
        public int EnemyHit(Enemy e, int amount)
        {
            int cut = Math.Max(0, amount - PagerChampion.LowPassCutPerLevel * Level("lowPass", e.Uid));
            int gate = Level("gate", e.Uid);
            return gate > 0 && cut <= PagerChampion.GateThresholds[gate - 1] ? 0 : cut;
        }

        /// <summary>Bitcrush sur l'ennemi s'applique toujours ; Boost seulement aux cartes du joueur.</summary>
        public int DamageBonus(Enemy e, bool playerCard)
        {
            int boost = playerCard ? PagerChampion.BoostBonusPerLevel * Level("boost", null) : 0;
            return PagerChampion.BitcrushBonusPerLevel * Level("bitcrush", e.Uid) + boost;
        }

        public Fx MakeFx(PlayRecord record, Enemy target, bool loud, Card card) => new PagerFx(this, FxTarget.Of(target));

        // ---- rack ------------------------------------------------------------

        /// <summary>Le Rack sans les effets des ennemis tombés.</summary>
        private List<Entry> Entries()
        {
            var live = new HashSet<string>(_host.Alive().Select(e => e.Uid));
            _rack = _rack.Where(e => e.TargetUid == null || live.Contains(e.TargetUid)).ToList();
            return new List<Entry>(_rack);
        }

        private Entry Find(string effect, string targetUid) => Entries().Find(e => e.Effect == effect && e.TargetUid == targetUid);

        private int Level(string effect, string targetUid) => Find(effect, targetUid)?.Level ?? 0;

        public bool IsPlugged(FxTarget target) => target != null && Entries().Any(e => e.TargetUid == target.Uid);

        /// <summary>Le même effet sur la même cible monte d'un niveau (sans être un Tweak) ; un Rack plein lâche d'abord son entrée la plus ancienne.</summary>
        public void Plug(string effect, string targetUid)
        {
            var existing = Find(effect, targetUid);
            if (existing != null)
            {
                existing.Level = Math.Min(_levelMax, existing.Level + 1);
                Announce("plug", existing);
                return;
            }
            var entries = Entries();
            if (entries.Count >= _rackSize) Remove(entries[0]);
            _counter += 1;
            var entry = new Entry { Uid = $"r{_counter}", Effect = effect, TargetUid = targetUid, Level = 1 };
            _rack.Add(entry);
            Announce("plug", entry);
            if (Entries().Count >= _rackSize) _host.Emit("rackFull", null);
        }

        private void Remove(Entry entry) => _rack = _rack.Where(e => e != entry).ToList();

        private int Unplug(Entry entry)
        {
            Remove(entry);
            _host.Emit("unplug", $"{PagerChampion.Name} unplugs {PagerChampion.EffectNames[entry.Effect]} (level {entry.Level})",
                new Dictionary<string, object> { { "effect", entry.Effect }, { "level", entry.Level } });
            return entry.Level;
        }

        public int UnplugAll() => Entries().Sum(Unplug);

        /// <summary>Débranche les effets visés sur un ennemi (ni Boost, Stereo ni Compressor) ; renvoie les niveaux débranchés.</summary>
        public int UnplugFilters() => Entries().Where(e => e.TargetUid != null).Sum(Unplug);

        /// <summary>Boss d'histoire (Jammer) : l'effet le plus récemment branché quitte le Rack ; null si le Rack est vide.</summary>
        public (string Name, int Level)? UnplugNewest()
        {
            var entries = Entries();
            if (entries.Count == 0) return null;
            var entry = entries[entries.Count - 1];
            Remove(entry);
            return (PagerChampion.EffectNames[entry.Effect], entry.Level);
        }

        /// <summary>Un niveau de plus ; Overclock se déclenche une fois par exemplaire, seulement quand le niveau a vraiment monté.</summary>
        private bool Tweak(Entry entry)
        {
            if (entry.Level >= _levelMax) return false;
            entry.Level += 1;
            Announce("tweak", entry);
            int overclocks = _host.AnthemCount(PagerChampion.Overclock);
            for (int i = 0; i < overclocks; i++)
            {
                _host.Emit("anthem", "Overclock: 3 damage", new Dictionary<string, object> { { "cardId", PagerChampion.Overclock } });
                _host.HitRandom(PagerChampion.OverclockDamage, false);
            }
            return true;
        }

        public void TweakAll()
        {
            foreach (var entry in Entries()) Tweak(entry);
        }

        public void TweakChoice() => Choose(_ => true, entry => Tweak(entry));

        public void PullThePlug(Action<int> then) => Choose(_ => true, entry => then(Unplug(entry)));

        public void HotSwap(FxTarget target) => Choose(entry => entry.TargetUid != null && entry.TargetUid != target.Uid, entry => Swap(entry, target.Uid));

        /// <summary>L'effet passe sur `targetUid` (les niveaux s'additionnent, plafonnés), puis monte d'un niveau.</summary>
        private void Swap(Entry entry, string targetUid)
        {
            var existing = Find(entry.Effect, targetUid);
            var kept = entry;
            if (existing != null)
            {
                existing.Level = Math.Min(_levelMax, existing.Level + entry.Level);
                Remove(entry);
                kept = existing;
            }
            else
            {
                entry.TargetUid = targetUid;
            }
            Announce("swap", kept);
            Tweak(kept);
        }

        private void Announce(string type, Entry entry)
        {
            _host.Emit(type, $"{PagerChampion.Name}: {PagerChampion.EffectNames[entry.Effect]} level {entry.Level}",
                new Dictionary<string, object> { { "effect", entry.Effect }, { "level", entry.Level } });
        }

        /// <summary>Ouvre un choix de Rack parmi les entrées que `keep` accepte ; `then` reçoit l'entrée choisie.</summary>
        private void Choose(Func<Entry, bool> keep, Action<Entry> then)
        {
            var list = Entries().Where(keep).Select(e => new Card
            {
                Uid = e.Uid, Id = $"rack:{e.Effect}", Label = PagerChampion.EffectNames[e.Effect],
                Detail = $"Level {e.Level}, on {e.TargetUid ?? PagerChampion.SelfTarget}",
            }).ToList();
            _host.OpenChoice(ChoiceKinds.Rack, uid =>
            {
                var entry = Entries().Find(e => e.Uid == uid);
                if (entry != null) then(entry);
            }, list);
        }

        // ---- dégâts et début de tour -------------------------------------------

        /// <summary>La cible prend `n` ; avec Stereo chaque autre ennemi vivant prend `n` moins la pénalité de son niveau.</summary>
        public void Hit(FxTarget fxTarget, int n)
        {
            var target = fxTarget?.Enemy;
            if (target == null) return;
            bool playerCard = _host.InTurn();
            double muffle = _host.MuffleFactor();
            _host.DamageEnemy(target, n, playerCard, muffle);
            int level = Level("stereo", null);
            int spill = level > 0 ? Math.Max(0, n - PagerChampion.StereoPenalty[level - 1]) : 0;
            if (spill == 0) return;
            foreach (var e in _host.Alive().Where(x => x != target).ToList()) _host.DamageEnemy(e, spill, playerCard, muffle);
        }

        private void Shunt()
        {
            if (_host.AllyId() != PagerChampion.Shunt) return;
            var entries = Entries();
            if (entries.Count == 0) return;
            _host.Emit("allyAct", "Shunt reroutes the oldest effect");
            Tweak(entries[0]);
        }

        private void Lag()
        {
            if (_host.AllyId() != PagerChampion.Lag) return;
            var alive = _host.Alive();
            if (alive.Count == 0) return;
            _host.Emit("allyAct", "Lag glitches a screen");
            Plug("bitcrush", _host.Rng.Pick(alive).Uid);
        }

        private void Plugs()
        {
            int count = _host.AnthemCount(PagerChampion.WeGotThePlugs);
            for (int i = 0; i < count; i++)
            {
                string effect = _host.Rng.Pick(PagerChampion.AllEffects);
                var alive = _host.Alive();
                bool onEnemy = PagerChampion.EnemyEffects.Contains(effect);
                if (onEnemy && alive.Count == 0) continue;
                Plug(effect, onEnemy ? _host.Rng.Pick(alive).Uid : null);
            }
        }

        private void Compress()
        {
            int level = Level("compressor", null);
            if (level > 0) _host.GainBrace(PagerChampion.CompressorBracePerLevel * level);
        }
    }

    public static class PagerChampion
    {
        public const string Name = "Pager";

        private const int JailbreakDamagePerLevel = 6;
        internal const string SelfTarget = "self";
        internal const string Overclock = "overclock";
        internal const string Shunt = "shunt";
        internal const string Lag = "lag";
        internal const string WeGotThePlugs = "weGotThePlugs";

        internal const int RackSize = 4;
        internal const int LevelMax = 2;
        internal const int LowPassCutPerLevel = 1;
        internal const int BitcrushBonusPerLevel = 2;
        internal const int BoostBonusPerLevel = 2;
        internal const int CompressorBracePerLevel = 3;
        internal const int OverclockDamage = 3;
        internal static readonly int[] GateThresholds = { 3, 5, 7, 9 };
        internal static readonly int[] StereoPenalty = { 2, 1, 0, 0 };
        internal static readonly IReadOnlyList<string> EnemyEffects = new[] { "lowPass", "bitcrush", "gate" };
        internal static readonly IReadOnlyList<string> AllEffects = new[] { "lowPass", "bitcrush", "gate", "boost", "stereo", "compressor" };
        internal static readonly IReadOnlyDictionary<string, string> EffectNames = new Dictionary<string, string>
        {
            { "lowPass", "Low-pass" }, { "bitcrush", "Bitcrush" }, { "gate", "Gate" }, { "boost", "Boost" }, { "stereo", "Stereo" }, { "compressor", "Compressor" },
        };

        private const int PingDamage = 6;
        private const int LowPassBrace = 3;
        private const int BitcrushDamage = 3;
        private const int BoostDraw = 1;
        private const int CompressorBrace = 4;
        private const int ArpeggiatorDamage = 2;
        private const int ArpeggiatorHits = 4;
        private const int BlipDamage = 3;
        private const int WarmSodaDraw = 1;
        private const int WarmSodaDrawFull = 2;
        private const int PatchCableBrace = 5;
        private const int SmileyHackDamage = 6;
        private const int SmileyHackMore = 3;
        private const int WowScaryBrace = 6;
        private const int PullDamagePerLevel = 8;
        private const int BreakcoreDamage = 2;
        private const int BreakcoreHits = 6;
        private const int TramDamage = 3;
        private const int TramPerEffect = 3;
        private const int DeadAirDamagePerLevel = 5;

        private static CardDef Card(
            string id, string name, int cost, CardType type, Rarity rarity, TargetMode target, string text,
            Action<PagerFx> play, bool burn = false, bool choice = false, int? allyVoice = null, string image = null)
        {
            return new CardDef
            {
                Id = id, Name = name, Cost = cost, Type = type, Rarity = rarity, Target = target, Text = text,
                Burn = burn, Choice = choice, AllyVoice = allyVoice, Image = image,
                Play = fx => play((PagerFx)fx),
            };
        }

        private static readonly CardDef[] CardList =
        {
            Card("ping", "Ping", 1, CardType.Attack, Rarity.Starter, TargetMode.Always, "Deal 6 damage.", fx => fx.Hit(PingDamage)),
            Card("lowPass", "Low-pass", 1, CardType.Trick, Rarity.Starter, TargetMode.Always, "Plug in Low-pass on an enemy. Gain 3 Brace.",
                fx =>
                {
                    fx.PlugIn("lowPass");
                    fx.Guard(LowPassBrace);
                }),
            Card("bitcrush", "Bitcrush", 1, CardType.Trick, Rarity.Common, TargetMode.Always, "Plug in Bitcrush on an enemy. Deal 3 damage to it.",
                fx =>
                {
                    fx.PlugIn("bitcrush");
                    fx.Hit(BitcrushDamage);
                }),
            Card("boost", "Boost", 1, CardType.Trick, Rarity.Common, TargetMode.Never, "Plug in Boost. Draw a card.",
                fx =>
                {
                    fx.PlugIn("boost");
                    fx.Draw(BoostDraw);
                }),
            Card("compressor", "Compressor", 1, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 4 Brace. Plug in Compressor.",
                fx =>
                {
                    fx.Guard(CompressorBrace);
                    fx.PlugIn("compressor");
                }),
            Card("tweak", "Tweak", 0, CardType.Trick, Rarity.Common, TargetMode.Never, "Tweak a plugged effect.",
                fx => fx.TweakChoice(), choice: true),
            Card("arpeggiator", "Arpeggiator", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 2 damage 4 times.",
                fx =>
                {
                    for (int i = 0; i < ArpeggiatorHits; i++) fx.Hit(ArpeggiatorDamage);
                }),
            Card("blip", "Blip", 0, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 3 damage.", fx => fx.Hit(BlipDamage)),
            Card("warmSoda", "Warm Soda", 0, CardType.Trick, Rarity.Common, TargetMode.Never, "Draw a card. If your rack is full, draw 2 instead.",
                fx => fx.Draw(fx.RackFull ? WarmSodaDrawFull : WarmSodaDraw)),
            Card("patchCable", "Patch Cable", 1, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 5 Brace. Tweak a plugged effect.",
                fx =>
                {
                    fx.Guard(PatchCableBrace);
                    fx.TweakChoice();
                }, choice: true),
            Card("smileyHack", "Smiley Hack", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 6 damage. If the target has a plugged effect, deal 3 more.",
                fx => fx.Hit(SmileyHackDamage + (fx.TargetPlugged ? SmileyHackMore : 0))),
            Card("wowScary", "Wow. Scary.", 1, CardType.Guard, Rarity.Common, TargetMode.Always,
                "Gain 6 Brace. If the enemy intends to attack, plug in Low-pass on it.",
                fx =>
                {
                    fx.Guard(WowScaryBrace);
                    if (fx.TargetAttacks) fx.PlugIn("lowPass");
                }),
            Card("stereo", "Stereo", 2, CardType.Trick, Rarity.Uncommon, TargetMode.Never, "Plug in Stereo.", fx => fx.PlugIn("stereo")),
            Card("gate", "Gate", 1, CardType.Trick, Rarity.Uncommon, TargetMode.Always, "Plug in Gate on an enemy.", fx => fx.PlugIn("gate")),
            Card("pullThePlug", "Pull the Plug", 1, CardType.Attack, Rarity.Uncommon, TargetMode.Always,
                "Unplug an effect. Deal 8 damage for each level it had.",
                fx => fx.PullThePlug(levels => fx.Hit(PullDamagePerLevel * levels)), choice: true),
            Card("hotSwap", "Hot Swap", 0, CardType.Trick, Rarity.Uncommon, TargetMode.Always, "Move an effect from one enemy to another. Tweak it.",
                fx => fx.HotSwap(), choice: true),
            Card("breakcore", "Breakcore", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Never, "Deal 2 damage 6 times, split among random enemies.",
                fx =>
                {
                    for (int i = 0; i < BreakcoreHits; i++) fx.HitRandom(BreakcoreDamage);
                }),
            Card(Overclock, "Overclock", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "Whenever you Tweak an effect, deal 3 damage to a random enemy.", fx => { }),
            Card("squatTape", "Squat Tape", 1, CardType.Trick, Rarity.Uncommon, TargetMode.Never, "Tweak every plugged effect. Burn.",
                fx => fx.TweakAll(), burn: true),
            Card(Shunt, "Shunt, Turned Technician", 1, CardType.Ally, Rarity.Uncommon, TargetMode.Never,
                "At the start of your turn, Tweak your oldest plugged effect.", fx => { }, allyVoice: 10, image: "shunt_zine_a"),
            Card(Lag, "Lag, Screen Kid", 2, CardType.Ally, Rarity.Rare, TargetMode.Never,
                "At the start of your turn, plug in Bitcrush on a random enemy.", fx => { }, allyVoice: 14, image: "lag_zine_b"),
            Card("tekknoTram", "Tekkno Tram", 2, CardType.Attack, Rarity.Rare, TargetMode.Never, "Deal 3 damage to all enemies, +3 for each effect in your rack.",
                fx => fx.HitAll(TramDamage + TramPerEffect * fx.RackCount)),
            Card(WeGotThePlugs, "We Got the Plugs", 2, CardType.Anthem, Rarity.Rare, TargetMode.Never,
                "At the start of your turn, plug in a random effect.", fx => { }),
            Card("deadAir", "Dead Air", 1, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Unplug every effect. Deal 5 damage to all enemies for each level unplugged. Burn.",
                fx =>
                {
                    int levels = fx.UnplugAll();
                    if (levels > 0) fx.HitAll(DeadAirDamagePerLevel * levels);
                }, burn: true),
            Card("jailbreak", "Jailbreak", 1, CardType.Attack, Rarity.Rare, TargetMode.Always,
                "Unplug every filter on enemies. Deal 6 damage per level unplugged.",
                fx =>
                {
                    int levels = fx.UnplugFilters();
                    if (levels > 0) fx.Hit(JailbreakDamagePerLevel * levels);
                }).AsStory(),
        };

        public static readonly ChampionDef Def = new ChampionDef
        {
            Id = "pager",
            Name = Name,
            Pronoun = "they",
            StarterDeck = new[] { "hit", "hit", "cover", "cover", "ping", "ping", "lowPass", "lowPass", "bitcrush", "compressor" },
            // Les 22 cartes de Pager hors départ qu'une récompense peut proposer.
            RewardPool = CardList
                .Where(d => !d.Story && (d.Rarity == Rarity.Common || d.Rarity == Rarity.Uncommon || d.Rarity == Rarity.Rare))
                .Select(d => d.Id).ToList(),
            Cards = CardList,
            CreateKit = host => new PagerKit(host),
        };
    }
}
