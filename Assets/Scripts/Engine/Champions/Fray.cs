using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>API d'effets de Fray : les verbes communs plus le Heartache, le Scream, la perte de Voice et le soin.</summary>
    public interface IFrayApi
    {
        int Heartache { get; }
        void Gain(int n, string source);
        int Scream();
        bool ScreamX(int x);
        void LoseVoice(int n);
        void Heal(int n);
    }

    public sealed class FrayFx : Fx
    {
        private readonly IFrayApi _kit;
        private readonly FxTarget _target;

        internal FrayFx(IFrayApi kit, FxTarget target)
        {
            _kit = kit;
            _target = target;
        }

        public int Heartache => _kit.Heartache;
        public bool TargetAttacks => _target != null && _target.Attacks;
        public void GainHeartache(int n) => _kit.Gain(n, null);
        /// <summary>Dépense tout le Heartache (la moitié, arrondie au-dessus, sous Perfectly Fine) ; rend le montant dépensé.</summary>
        public int Scream() => _kit.Scream();
        /// <summary>Dépense exactement x (la moitié de x sous Perfectly Fine) ; faux, rien de dépensé, quand il en manque.</summary>
        public bool ScreamX(int x) => _kit.ScreamX(x);
        public void LoseVoice(int n) => _kit.LoseVoice(n);
        public void Heal(int n) => _kit.Heal(n);
    }

    /// <summary>Le kit de Fray : Heartache, Hurt, Scream, Detention, Kit et Moth.</summary>
    public sealed class FrayKit : IKit, IFrayApi
    {
        private readonly ICombatHost _host;
        private int _heartache;
        private bool _hurt;
        private readonly int _screamExtra;

        public FrayKit(ICombatHost host)
        {
            _host = host;
            _screamExtra = host.Challenge ? ChallengeRules.ScreamExtra : 0;
        }

        public int Heartache => _heartache;

        public bool IsLoud() => false;

        public Dictionary<string, object> PlayerView() => new Dictionary<string, object>
        {
            { "feedback", 0 }, { "feedbackMax", 0 }, { "posture", "quiet" },
        };

        public Dictionary<string, object> ChampionView() => new Dictionary<string, object>
        {
            { "id", "fray" }, { "heartache", _heartache }, { "heartacheMax", Max() },
        };

        public int BeatBonus() => 0;

        public int Cost(CardDef def, Card card) => def.Cost;

        /// <summary>Kit, puis chaque Detention : la Voice d'abord, qu'un Detention qui l'amène à 0 finisse le combat.</summary>
        public void StartTurn()
        {
            if (_host.AllyId() == FrayChampion.KitDrummer) Gain(FrayChampion.KitGain, "Kit keeps the beat");
            int detentions = _host.AnthemCount(FrayChampion.Detention);
            for (int i = 0; i < detentions; i++)
            {
                _host.LoseVoice(FrayChampion.DetentionLoss);
                Gain(FrayChampion.DetentionGain, "Detention");
            }
        }

        public void EndTurn() { }

        /// <summary>Second défi : chaque carte Scream jouée soigne Challenge2Rules.FrayScreamHeal Voice, en plus de ce que le Heartache dépensé soigne.</summary>
        public void AfterPlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target)
        {
            if (_host.Challenge2 && def.Scream) _host.HealPlayer(Challenge2Rules.FrayScreamHeal);
        }

        /// <summary>Hurt : un Heartache par attaque ennemie qui a pris de la Voice, quel que soit son nombre de coups.</summary>
        public void OnVoiceLost(int amount) => _hurt = true;

        public void OnEnemyAttack()
        {
            if (!_hurt) return;
            _hurt = false;
            Gain(FrayChampion.HurtGain, "Hurt");
        }

        public Fx MakeFx(PlayRecord record, Enemy target, bool loud, Card card) => new FrayFx(this, FxTarget.Of(target));

        private int Max() => _host.AnthemCount(FrayChampion.Truancy) > 0 ? FrayChampion.TruancyMax : FrayChampion.HeartacheMax;

        private bool Halved() => _host.AnthemCount(FrayChampion.PerfectlyFine) > 0;

        public void LoseVoice(int n) => _host.LoseVoice(n);

        public void Heal(int n) => _host.HealPlayer(n);

        public void Gain(int n, string source)
        {
            int before = _heartache;
            _heartache = Math.Min(Max(), _heartache + n);
            string text = source != null ? $"{source}: Heartache {_heartache}" : null;
            _host.Emit("heartache", text, new Dictionary<string, object> { { "gained", _heartache - before }, { "heartache", _heartache } });
        }

        public int Scream()
        {
            int spent = WithExtra(Halved() ? (_heartache + 1) / 2 : _heartache);
            Spend(spent);
            if (spent > 0) _host.HealPlayer(spent / FrayChampion.ScreamHealDivisor);
            return spent;
        }

        public bool ScreamX(int x)
        {
            int cost = Halved() ? (x + 1) / 2 : x;
            if (_heartache < cost) return false;
            Spend(WithExtra(cost));
            return true;
        }

        /// <summary>Défi : chaque Scream dépense du Heartache en plus, jamais plus que ce qu'on a.</summary>
        private int WithExtra(int cost) => Math.Min(_heartache, cost + _screamExtra);

        private void Spend(int n)
        {
            if (n == 0) return;
            _heartache -= n;
            _host.Emit("scream", $"{FrayChampion.Name} screams: {n} Heartache spent", new Dictionary<string, object> { { "spent", n }, { "heartache", _heartache } });
            if (_host.AllyId() != FrayChampion.Moth) return;
            _host.Emit("allyAct", $"Moth's flash: {n} damage");
            _host.HitRandom(n, false);
        }
    }

    public static class FrayChampion
    {
        public const string Name = "Fray";

        private const int AllowedToCryBrace = 5;
        private const int AllowedToCryHealPerPoint = 1;
        internal const string Truancy = "truancy";
        internal const string Detention = "detention";
        internal const string PerfectlyFine = "perfectlyFine";
        internal const string KitDrummer = "kitDrummer";
        internal const string Moth = "moth";

        internal const int HeartacheMax = 10;
        internal const int TruancyMax = 15;
        internal const int HurtGain = 3;
        internal const int DetentionLoss = 2;
        internal const int DetentionGain = 2;
        internal const int KitGain = 1;

        private const int SleeveHeartBrace = 5;
        private const int PrizeSpeechDamage = 4;
        private const int PrizeSpeechPerPoint = 3;
        internal const int ScreamHealDivisor = 2;
        private const int TwinkleDamage = 6;
        private const int OvershareLoss = 3;
        private const int OvershareGain = 2;
        private const int OpenTuningBrace = 7;
        private const int SpokenWordDamage = 3;
        private const int SpokenWordScream = 2;
        private const int SpokenWordCrack = 2;
        private const int TornSleeveBrace = 3;
        private const int TornSleeveScream = 2;
        private const int TornSleeveMore = 9;
        private const int StageDiveDamage = 9;
        private const int StageDiveLoss = 2;
        private const int FringeBrace = 5;
        private const int FringeAt = 5;
        private const int PoliteSmileDamage = 5;
        private const int WailDamage = 3;
        private const int WailPerPoint = 1;
        private const int EyelinerScream = 3;
        private const int EyelinerHeal = 6;
        private const int CrescendoDamage = 8;
        private const int CrescendoPerPoint = 3;
        private const int AwayMessageGain = 2;
        private const int RooftopBrace = 8;
        private const int RooftopScream = 2;
        private const int RooftopDraw = 2;
        private const int RippedTieDamage = 4;
        private const int RippedTieHits = 2;
        private const int RippedTieScream = 2;
        private const int CatharsisDamagePerPoint = 2;
        private const int CatharsisHealPerPoint = 1;
        private const int NightPatrolDamage = 5;
        private const int NightPatrolPerPoint = 3;

        private static readonly HashSet<string> ScreamAttacks = new HashSet<string> { "prizeSpeech", "spokenWord", "wail", "crescendo", "rippedTie", "catharsis", "nightPatrol", "allowedToCry" };

        private static CardDef Card(
            string id, string name, int cost, CardType type, Rarity rarity, TargetMode target, string text,
            Action<FrayFx> play, bool burn = false, bool choice = false, int? allyVoice = null, string image = null)
        {
            return new CardDef
            {
                Id = id, Name = name, Cost = cost, Type = type, Rarity = rarity, Target = target, Text = text,
                Burn = burn, Choice = choice, AllyVoice = allyVoice, Image = image, Scream = ScreamAttacks.Contains(id),
                Play = fx => play((FrayFx)fx),
            };
        }

        private static readonly CardDef[] CardList =
        {
            Card("sleeveHeart", "Sleeve Heart", 1, CardType.Guard, Rarity.Starter, TargetMode.Never, "Gain 5 Brace. Gain 1 Heartache.",
                fx =>
                {
                    fx.Guard(SleeveHeartBrace);
                    fx.GainHeartache(1);
                }),
            Card("prizeSpeech", "Prize Speech", 1, CardType.Attack, Rarity.Starter, TargetMode.Always, "Deal 4 damage. Scream: +3 damage per Heartache spent.",
                fx => fx.Hit(PrizeSpeechDamage + PrizeSpeechPerPoint * fx.Scream())),
            Card("twinkle", "Twinkle", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 6 damage.",
                fx => fx.Hit(TwinkleDamage)),
            Card("overshare", "Overshare", 0, CardType.Trick, Rarity.Common, TargetMode.Never, "Lose 3 Voice. Gain 2 Heartache. Draw a card.",
                fx =>
                {
                    fx.LoseVoice(OvershareLoss);
                    fx.GainHeartache(OvershareGain);
                    fx.Draw(1);
                }),
            Card("openTuning", "Open Tuning", 1, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 7 Brace.",
                fx => fx.Guard(OpenTuningBrace)),
            Card("sourCandy", "Sour Candy", 0, CardType.Trick, Rarity.Common, TargetMode.Never, "Gain 1 Heartache. Draw a card.",
                fx =>
                {
                    fx.GainHeartache(1);
                    fx.Draw(1);
                }),
            Card("spokenWord", "Spoken Word", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 3 damage. Scream 2: apply 2 Crack.",
                fx =>
                {
                    fx.Hit(SpokenWordDamage);
                    if (fx.ScreamX(SpokenWordScream)) fx.Crack(SpokenWordCrack, false);
                }),
            Card("tornSleeve", "Torn Sleeve", 1, CardType.Guard, Rarity.Common, TargetMode.Never, "Gain 3 Brace. Scream 2: gain 9 more Brace.",
                fx =>
                {
                    fx.Guard(TornSleeveBrace);
                    if (fx.ScreamX(TornSleeveScream)) fx.Guard(TornSleeveMore);
                }),
            Card("frayStageDive", "Stage Dive", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 9 damage. Lose 2 Voice. Gain 1 Heartache.",
                fx =>
                {
                    fx.Hit(StageDiveDamage);
                    fx.LoseVoice(StageDiveLoss);
                    fx.GainHeartache(1);
                }),
            Card("fringe", "Fringe", 1, CardType.Guard, Rarity.Common, TargetMode.Always, "Gain 5 Brace. If your Heartache is 5 or more, apply 1 Mute.",
                fx =>
                {
                    fx.Guard(FringeBrace);
                    if (fx.Heartache >= FringeAt) fx.Mute(1, false);
                }),
            Card("politeSmile", "Polite Smile", 1, CardType.Attack, Rarity.Common, TargetMode.Always, "Deal 5 damage. If the enemy intends to attack, gain 1 Heartache.",
                fx =>
                {
                    bool attacking = fx.TargetAttacks;
                    fx.Hit(PoliteSmileDamage);
                    if (attacking) fx.GainHeartache(1);
                }),
            Card("wail", "Wail", 2, CardType.Attack, Rarity.Common, TargetMode.Never, "Deal 3 damage to all enemies. Scream: +1 damage per Heartache spent.",
                fx => fx.HitAll(WailDamage + WailPerPoint * fx.Scream())),
            Card("eyelinerTears", "Eyeliner Tears", 1, CardType.Trick, Rarity.Uncommon, TargetMode.Never, "Scream 3: heal 6 Voice. Burn.",
                fx =>
                {
                    if (fx.ScreamX(EyelinerScream)) fx.Heal(EyelinerHeal);
                }, burn: true),
            Card("crescendo", "Crescendo", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Always, "Deal 8 damage. Scream: +3 damage per Heartache spent.",
                fx => fx.Hit(CrescendoDamage + CrescendoPerPoint * fx.Scream())),
            Card("awayMessage", "Away Message", 0, CardType.Trick, Rarity.Uncommon, TargetMode.Never, "Discard a card. Gain 2 Heartache.",
                fx => fx.Discard(_ => fx.GainHeartache(AwayMessageGain)), choice: true),
            Card("rooftopSleepover", "Rooftop Sleepover", 1, CardType.Guard, Rarity.Uncommon, TargetMode.Never, "Gain 8 Brace. Scream 2: draw 2 cards.",
                fx =>
                {
                    fx.Guard(RooftopBrace);
                    if (fx.ScreamX(RooftopScream)) fx.Draw(RooftopDraw);
                }),
            Card("rippedTie", "Ripped Tie", 1, CardType.Attack, Rarity.Uncommon, TargetMode.Always, "Deal 4 damage twice. Scream 2: twice more.",
                fx =>
                {
                    int hits = RippedTieHits * (fx.ScreamX(RippedTieScream) ? 2 : 1);
                    for (int i = 0; i < hits; i++) fx.Hit(RippedTieDamage);
                }),
            Card(Truancy, "Truancy", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never, "Your Heartache can go up to 15.", fx => { }),
            Card(Detention, "Detention", 2, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "At the start of your turn, lose 2 Voice and gain 2 Heartache.", fx => { }),
            Card(KitDrummer, "Kit, Silent Drummer", 1, CardType.Ally, Rarity.Uncommon, TargetMode.Never,
                "At the start of your turn, gain 1 Heartache.", fx => { }, allyVoice: 10, image: "kit_zine_b"),
            Card("catharsis", "Catharsis", 2, CardType.Attack, Rarity.Rare, TargetMode.Never,
                "Scream: deal 2 damage to all enemies and heal 1 Voice per Heartache spent. Burn.",
                fx =>
                {
                    int spent = fx.Scream();
                    if (spent == 0) return;
                    fx.HitAll(CatharsisDamagePerPoint * spent);
                    fx.Heal(CatharsisHealPerPoint * spent);
                }, burn: true),
            Card("nightPatrol", "Welcome to the Night Patrol", 3, CardType.Attack, Rarity.Rare, TargetMode.Never,
                "Deal 5 damage to all enemies. Scream: +3 damage to all enemies per Heartache spent. Burn.",
                fx => fx.HitAll(NightPatrolDamage + NightPatrolPerPoint * fx.Scream()), burn: true),
            Card(PerfectlyFine, "Perfectly Fine (I Promise)", 1, CardType.Anthem, Rarity.Rare, TargetMode.Never,
                "Scream cards spend only half your Heartache, rounded up.", fx => { }),
            Card(Moth, "Moth, Rooftop Photographer", 2, CardType.Ally, Rarity.Rare, TargetMode.Never,
                "Whenever you spend Heartache, deal that much damage to a random enemy.", fx => { }, allyVoice: 14, image: "moth_zine_a"),
            Card("allowedToCry", "Allowed to Cry", 1, CardType.Guard, Rarity.Rare, TargetMode.Never,
                "Gain 5 Brace. Scream: heal 1 Voice per Heartache spent.",
                fx =>
                {
                    fx.Guard(AllowedToCryBrace);
                    fx.Heal(AllowedToCryHealPerPoint * fx.Scream());
                }).AsStory(),
        };

        public static readonly ChampionDef Def = new ChampionDef
        {
            Id = "fray",
            Name = Name,
            Pronoun = "he",
            StarterDeck = new[] { "hit", "hit", "cover", "cover", "sleeveHeart", "sleeveHeart", "prizeSpeech", "prizeSpeech", "politeSmile", "tornSleeve" },
            // Les 22 cartes de Fray hors départ qu'une récompense peut proposer.
            RewardPool = CardList
                .Where(d => !d.Story && (d.Rarity == Rarity.Common || d.Rarity == Rarity.Uncommon || d.Rarity == Rarity.Rare))
                .Select(d => d.Id).ToList(),
            Cards = CardList,
            CreateKit = host => new FrayKit(host),
        };
    }
}
