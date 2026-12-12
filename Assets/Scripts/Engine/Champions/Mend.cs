using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>Les trois voix d'une carte de Mend.</summary>
    public static class MendVoice
    {
        public const string Clean = "clean";
        public const string Scream = "scream";
        public const string Any = "any";
    }

    /// <summary>Ce que la carte ferait à la Chain : "none", "start", "up", "break" ou "breakdown".</summary>
    public sealed class ChainPreview
    {
        public string Kind;
        public int Chain;
        public int Multiplier;
        public int Damage;
        public bool All;
    }

    /// <summary>API d'effets de Mend : les verbes communs plus la Chain, le Breakdown, Side Bet et All Clans Sign.</summary>
    public sealed class MendFx : Fx
    {
        private readonly MendKit _kit;
        private readonly Enemy _target;

        internal MendFx(MendKit kit, Enemy target)
        {
            _kit = kit;
            _target = target;
        }

        public int Chain => _kit.Chain;
        public bool TargetAttacks => _target != null && (_target.Intent.Kind == IntentKind.Attack || _target.Intent.Kind == IntentKind.AttackBrace);
        public void RaiseChain(int n) => _kit.Raise(n);
        public void Breakdown(int baseDamage, bool all) => _kit.Breakdown(baseDamage, all, _target);
        public void PlaceBet() => _kit.PlaceBet();
        public void Sign() => _kit.Sign();
    }

    /// <summary>Le kit de Mend : Chain, voix gardée, Breakdown, Side Bet, All Clans Sign, Ottilie et Brask.</summary>
    public sealed class MendKit : IKit
    {
        private const int SideBetDraw = 2;
        private const int PatchworkBrace = 2;
        private const int BraskDamage = 6;

        private readonly ICombatHost _host;
        private int _chain;
        /// <summary>Boss d'histoire (Médiateur) : changements entre voix Clean et Scream ce tour, et la dernière des deux entendue.</summary>
        private int _voiceChanges;
        private string _lastSpecific;
        private string _lastVoice;
        private bool _breakdownThisTurn;
        private int _bets;
        private int _signs;
        /// <summary>Voix de la carte en cours de jeu (second défi : elle dit comment la Chain se dépense).</summary>
        private string _playing;

        private readonly int _max;
        private readonly int _breakdownFactor;

        /// <summary>Défi : la Chain s'arrête à ChallengeRules.ChainMax et un Breakdown la compte ChallengeRules.BreakdownFactor fois de plus.</summary>
        public MendKit(ICombatHost host)
        {
            _host = host;
            _max = host.Challenge ? ChallengeRules.ChainMax : Constants.ChainMax;
            _breakdownFactor = host.Challenge ? ChallengeRules.BreakdownFactor : 1;
        }

        internal int Chain => _chain;

        public bool IsLoud() => false;

        public Dictionary<string, object> PlayerView() => new Dictionary<string, object>
        {
            { "feedback", 0 }, { "feedbackMax", 0 }, { "posture", "quiet" },
        };

        public Dictionary<string, object> ChampionView()
        {
            var view = new Dictionary<string, object>
            {
                { "id", "mend" },
                { "chain", _chain },
                { "lastVoice", _lastVoice },
                { "max", _max },
                { "keeps", _host.AnthemCount(MendChampion.OpenCouncil) > 0 },
                { "feud", Feud() },
                { "signs", _signs },
            };
            if (_host.Challenge) view["breakdownFactor"] = _breakdownFactor;
            if (_host.Challenge2) view["spendAt"] = Challenge2Rules.MendSpendAt;
            return view.WithMediator(_host.MediatorActive(), _voiceChanges);
        }

        public int BeatBonus() => 0;

        public int Cost(CardDef def, Card card) => def.Cost;

        /// <summary>Ottilie ouvre une Chain vide comme si une carte Clean avait été jouée.</summary>
        public void StartTurn()
        {
            _breakdownThisTurn = false;
            _voiceChanges = 0;
            _bets = 0;
            _signs = 0;
            if (_host.AllyId() != MendChampion.Ottilie || _chain > 0) return;
            _host.Emit("allyAct", "Ottilie sings the first line");
            _lastVoice = MendVoice.Clean;
            SetChain(1, "start");
        }

        /// <summary>Side Bet paie, les Sign inutilisés sont perdus, la Chain retombe sauf si Open Council la garde.</summary>
        public void EndTurn()
        {
            int cardsOwed = _breakdownThisTurn ? SideBetDraw * _bets : 0;
            if (cardsOwed > 0)
            {
                _host.DrawNextTurn(cardsOwed);
                _host.Emit("bet", $"Side Bet pays: {cardsOwed} more cards next turn", new Dictionary<string, object> { { "cards", cardsOwed } });
            }
            _bets = 0;
            _signs = 0;
            _breakdownThisTurn = false;
            bool kept = _host.MediatorActive() || _host.AnthemCount(MendChampion.OpenCouncil) > 0;
            if (kept && !MediatorBreaks()) return;
            if (_chain > 0) _host.Emit("chain", "Chain resets", ChainData(0, null, "reset"));
            ClearChain();
        }

        /// <summary>Une carte à voix met la Chain à jour avant son effet.</summary>
        public void BeforePlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target)
        {
            _playing = def.Voice;
            if (def.Voice != null) HearVoice(def.Voice);
        }

        /// <summary>Brask frappe tous les ennemis après les dégâts propres du Breakdown.</summary>
        public void AfterPlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target)
        {
            _playing = null;
            if (!def.Breakdown || _host.AllyId() != MendChampion.Brask) return;
            _host.Emit("allyAct", "Brask roars along");
            double muffle = _host.MuffleFactor();
            foreach (var e in _host.Alive()) _host.DamageEnemy(e, BraskDamage, false, muffle);
        }

        public void OnEnemyAttack() { }

        public Fx MakeFx(PlayRecord record, Enemy target, bool loud, Card card) => new MendFx(this, target);

        internal void PlaceBet() => _bets += 1;

        internal void Sign() => _signs += 1;

        /// <summary>La Chain monte de n, plafonnée à ChainMax ; une montée perdue au plafond ne déclenche rien.</summary>
        internal void Raise(int n)
        {
            int before = _chain;
            _chain = Math.Min(before + n, _max);
            bool full = _chain == before;
            _host.Emit("chain", full ? $"Chain stays at {_chain}" : $"Chain {_chain}", ChainData(_chain, _lastVoice, full ? "full" : "up"));
            Patchwork(before);
            if (_host.Challenge2 && _chain >= Challenge2Rules.MendSpendAt) SpendChain();
        }

        /// <summary>
        /// Second défi : la Chain se dépense sur la voix de la carte qui l'a montée : Clean soigne MendHealPerLink Voice par maillon, Scream donne
        /// MendBracePerLink Brace par maillon, une carte des deux voix fait les deux. Puis la Chain est vide.
        /// </summary>
        private void SpendChain()
        {
            int links = _chain;
            bool clean = _playing == MendVoice.Clean || _playing == MendVoice.Any;
            bool scream = _playing == MendVoice.Scream || _playing == MendVoice.Any;
            _host.Emit("chainSpend", $"Chain {links} spends itself", new Dictionary<string, object> { { "chain", links }, { "clean", clean }, { "scream", scream } });
            if (clean) _host.HealPlayer(Challenge2Rules.MendHealPerLink * links);
            if (scream) _host.GainBrace(Challenge2Rules.MendBracePerLink * links);
            ClearChain();
        }

        /// <summary>Dégâts = base x max(Chain, 1) x 2 par All Clans Sign ; puis la Chain et la voix gardée s'effacent.</summary>
        internal void Breakdown(int baseDamage, bool all, Enemy target)
        {
            int multiplier = MendChampion.Multiplier(_chain, _signs) * _breakdownFactor;
            int amount = baseDamage * multiplier;
            _host.Emit("breakdown", $"Breakdown x{multiplier}", new Dictionary<string, object> { { "chain", _chain }, { "multiplier", multiplier } });
            if (all)
            {
                double muffle = _host.MuffleFactor();
                foreach (var e in _host.Alive()) _host.DamageEnemy(e, amount, _host.InTurn(), muffle);
            }
            else if (target != null)
            {
                _host.DamageEnemy(target, amount, _host.InTurn());
            }
            _breakdownThisTurn = true;
            _signs = 0;
            ClearChain();
        }

        private bool Feud() => _host.AnthemCount(MendChampion.EndOfTheFeud) > 0;

        private static Dictionary<string, object> ChainData(int chain, string voice, string kind) =>
            new Dictionary<string, object> { { "chain", chain }, { "voice", voice }, { "kind", kind } };

        private void HearVoice(string voice)
        {
            string kind = MendChampion.VoiceKind(_lastVoice, voice, Feud());
            CountVoiceChange(voice);
            _lastVoice = voice;
            if (kind == "up") Raise(1);
            else SetChain(1, kind);
        }

        /// <summary>Fixe la Chain (départ ou cassure) ; Patchwork se déclenche si elle a monté.</summary>
        private void SetChain(int value, string kind)
        {
            int before = _chain;
            _chain = value;
            _host.Emit("chain", $"Chain {value}", ChainData(value, _lastVoice, kind));
            Patchwork(before);
        }

        private void Patchwork(int before)
        {
            if (_chain <= before) return;
            int brace = PatchworkBrace * _host.AnthemCount(MendChampion.Patchwork);
            if (brace > 0) _host.GainBrace(brace);
        }

        private void ClearChain()
        {
            _chain = 0;
            _lastVoice = null;
            _lastSpecific = null;
        }

        /// <summary>Le Médiateur casse une Chain que Mend n'a pas portée sur assez de changements de voix ce tour.</summary>
        private bool MediatorBreaks() => _chain > 0 && _host.MediatorBreaksChain(_voiceChanges);

        private void CountVoiceChange(string voice)
        {
            if (voice == MendVoice.Any) return;
            if (_lastSpecific != null && voice != _lastSpecific) _voiceChanges += 1;
            _lastSpecific = voice;
        }
    }

    public static class MendChampion
    {
        public const string Name = "Mend";
        internal const string OpenCouncil = "openCouncil";
        internal const string EndOfTheFeud = "endOfTheFeud";
        internal const string Patchwork = "patchwork";
        internal const string Ottilie = "ottilie";
        internal const string Brask = "brask";

        public const int SignFactor = 2;
        private const int MinMultiplier = 1;

        private const int HandshakeBrace = 6;
        private const int WarCryDamage = 5;
        private const int CleanVocalsDamage = 6;
        private const int FryScreamDamage = 4;
        private const int HarmonyBrace = 6;
        private const int GutturalsBrace = 4;
        private const int ArmWrestleDamage = 8;
        private const int ArmWrestleBonus = 4;
        private const int DropBase = 8;
        private const int ChugDamage = 3;
        private const int SewnPatchBrace = 2;
        private const int PinchHarmonicDamage = 5;
        private const int PinchHarmonicHits = 2;
        private const int TruceBrace = 10;
        private const int BloodFeudDamage = 12;
        private const int BloodFeudChain = 3;
        private const int SlamBase = 4;
        private const int UnisonBase = 6;

        private static CardDef Card(
            string id, string name, int cost, CardType type, Rarity rarity, TargetMode target, string text,
            Action<MendFx> play, string voice = null, bool burn = false, int? allyVoice = null, string image = null,
            int breakdownBase = 0, bool breakdownAll = false, int chainBonus = 0)
        {
            return new CardDef
            {
                Id = id, Name = name, Cost = cost, Type = type, Rarity = rarity, Target = target, Text = text,
                Burn = burn, AllyVoice = allyVoice, Image = image, Voice = voice,
                Breakdown = breakdownBase > 0, BreakdownBase = breakdownBase, BreakdownAll = breakdownAll, ChainBonus = chainBonus,
                Play = fx => play((MendFx)fx),
            };
        }

        internal static int Multiplier(int chain, int signs) => Math.Max(chain, MinMultiplier) * (int)Math.Pow(SignFactor, signs);

        /// <summary>Ce qu'une voix fait à une Chain : "start" (rien gardé), "up" ou "break".</summary>
        internal static string VoiceKind(string last, string voice, bool feud)
        {
            if (last == null) return "start";
            if (feud || last == MendVoice.Any || voice == MendVoice.Any || voice != last) return "up";
            return "break";
        }

        /// <summary>Aperçu pur pour l'interface et le bot, d'après `Snapshot.Champion` ; null pour une carte inconnue.</summary>
        public static ChainPreview PreviewChain(IReadOnlyDictionary<string, object> view, string cardId)
        {
            Lullbreakers.Engine.Cards.ById.TryGetValue(cardId, out var def);
            int chain = Convert.ToInt32(view["chain"]);
            if (def != null && def.Breakdown)
            {
                int multiplier = Multiplier(chain, Convert.ToInt32(view["signs"])) * (view.TryGetValue("breakdownFactor", out var factor) ? Convert.ToInt32(factor) : 1);
                return new ChainPreview { Kind = "breakdown", Chain = chain, Multiplier = multiplier, Damage = def.BreakdownBase * multiplier, All = def.BreakdownAll };
            }
            if (def == null || def.Voice == null) return new ChainPreview { Kind = "none", Chain = chain };
            string kind = VoiceKind((string)view["lastVoice"], def.Voice, (bool)view["feud"]);
            int next = (kind == "up" ? chain + 1 : 1) + def.ChainBonus;
            return new ChainPreview { Kind = kind, Chain = Math.Min(next, view.TryGetValue("max", out var max) ? Convert.ToInt32(max) : Constants.ChainMax) };
        }

        private static readonly CardDef[] CardList =
        {
            Card("handshake", "Handshake", 1, CardType.Guard, Rarity.Starter, TargetMode.Never, "Gain 6 Brace.",
                fx => fx.Guard(HandshakeBrace), MendVoice.Clean),
            Card("warCry", "War Cry", 1, CardType.Attack, Rarity.Starter, TargetMode.Always, "Deal 5 damage.",
                fx => fx.Hit(WarCryDamage), MendVoice.Scream),
            Card("cleanVocals", "Clean Vocals", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 6 damage.",
                fx => fx.Hit(CleanVocalsDamage), MendVoice.Clean),
            Card("fryScream", "Fry Scream", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 4 damage. Apply 1 Crack.",
                fx =>
                {
                    fx.Hit(FryScreamDamage);
                    fx.Crack(1, false);
                }, MendVoice.Scream),
            Card("harmony", "Harmony", 1, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 6 Brace.",
                fx => fx.Guard(HarmonyBrace), MendVoice.Clean),
            Card("gutturals", "Gutturals", 1, CardType.Guard, Rarity.Common, TargetMode.Always, "Gain 4 Brace. Apply 1 Mute.",
                fx =>
                {
                    fx.Guard(GutturalsBrace);
                    fx.Mute(1, false);
                }, MendVoice.Scream),
            Card("patois", "Patois", 0, CardType.Trick, Rarity.Common, TargetMode.Never, "Draw a card.",
                fx => fx.Draw(1), MendVoice.Any),
            Card("armWrestle", "Arm Wrestle", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 8 damage. Deal 4 more if the enemy intends to attack.",
                fx => fx.Hit(ArmWrestleDamage + (fx.TargetAttacks ? ArmWrestleBonus : 0)), MendVoice.Scream),
            Card("sideBet", "Side Bet", 0, CardType.Trick, Rarity.Common, TargetMode.Never,
                "If you play a Breakdown this turn, draw 2 more cards next turn.",
                fx => fx.PlaceBet(), MendVoice.Clean),
            Card("drop", "Drop", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Breakdown: deal 8 damage times your Chain.",
                fx => fx.Breakdown(DropBase, false), breakdownBase: DropBase),
            Card("chug", "Chug", 0, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 3 damage.",
                fx => fx.Hit(ChugDamage), MendVoice.Scream),
            Card("sewnPatch", "Sewn Patch", 0, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 2 Brace.",
                fx => fx.Guard(SewnPatchBrace), MendVoice.Clean),
            Card("bridge", "Bridge", 1, CardType.Trick, Rarity.Uncommon, TargetMode.Never, "Chain +1. Draw a card.",
                fx =>
                {
                    fx.RaiseChain(1);
                    fx.Draw(1);
                }, MendVoice.Any, chainBonus: 1),
            Card("pinchHarmonic", "Pinch Harmonic", 1, CardType.Attack, Rarity.Uncommon, TargetMode.Always, "Deal 5 damage twice.",
                fx =>
                {
                    for (int i = 0; i < PinchHarmonicHits; i++) fx.Hit(PinchHarmonicDamage);
                }, MendVoice.Scream),
            Card(OpenCouncil, "Open Council", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "Your Chain no longer resets at the end of your turn. It still resets after a Breakdown.",
                fx => { }),
            Card("truce", "Truce", 2, CardType.Guard, Rarity.Uncommon, TargetMode.Never, "Gain 10 Brace. Apply 1 Mute to all enemies.",
                fx =>
                {
                    fx.Guard(TruceBrace);
                    fx.Mute(1, true);
                }, MendVoice.Clean),
            Card("bloodFeud", "Blood Feud", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Always,
                "Deal 12 damage. If your Chain is 3 or more, deal it to all enemies instead.",
                fx =>
                {
                    if (fx.Chain >= BloodFeudChain) fx.HitAll(BloodFeudDamage);
                    else fx.Hit(BloodFeudDamage);
                }, MendVoice.Scream),
            Card("slam", "Slam", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Never,
                "Breakdown: deal 4 damage times your Chain to all enemies.",
                fx => fx.Breakdown(SlamBase, true), breakdownBase: SlamBase, breakdownAll: true),
            Card(Patchwork, "Patchwork", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "Whenever your Chain goes up, gain 2 Brace.", fx => { }),
            Card(Ottilie, "Ottilie, Clean Voice", 1, CardType.Ally, Rarity.Uncommon, TargetMode.Never,
                "At the start of your turn, your Chain starts at 1, as if you had played a Clean card.",
                fx => { }, allyVoice: 10, image: "ottilie_zine_a"),
            Card("unison", "Unison", 3, CardType.Attack, Rarity.Rare, TargetMode.Always, "Breakdown: deal 6 damage times your Chain. Burn.",
                fx => fx.Breakdown(UnisonBase, false), burn: true, breakdownBase: UnisonBase),
            Card(EndOfTheFeud, "The End of the Feud", 2, CardType.Anthem, Rarity.Rare, TargetMode.Never,
                "Clean and Scream cards always raise your Chain, in any order.", fx => { }),
            Card("allClansSign", "All Clans Sign", 1, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Your next Breakdown this turn counts your Chain twice. Burn.",
                fx => fx.Sign(), MendVoice.Clean, burn: true),
            Card(Brask, "Brask, Scream of the Rust Clan", 2, CardType.Ally, Rarity.Rare, TargetMode.Never,
                "Whenever you play a Breakdown, deal 6 damage to all enemies.",
                fx => { }, allyVoice: 16, image: "brask_zine_a"),
            Card("twoVoices", "Two Voices", 0, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Counts as both voices: the Chain gains 2.",
                fx => fx.RaiseChain(1), MendVoice.Any, chainBonus: 1).AsStory(),
        };

        public static readonly ChampionDef Def = new ChampionDef
        {
            Id = "mend",
            Name = Name,
            Pronoun = "she",
            StarterDeck = new[] { "hit", "hit", "cover", "handshake", "handshake", "warCry", "warCry", "chug", "sewnPatch", "drop" },
            // Les 22 cartes de Mend hors départ qu'une récompense peut proposer.
            RewardPool = CardList
                .Where(d => !d.Story && (d.Rarity == Rarity.Common || d.Rarity == Rarity.Uncommon || d.Rarity == Rarity.Rare))
                .Select(d => d.Id).ToList(),
            Cards = CardList,
            CreateKit = host => new MendKit(host),
        };
    }
}
