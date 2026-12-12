using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>API d'effets de Keena : les verbes communs plus le Choir, les Discard du tour et l'Attack gratuite.</summary>
    public sealed class KeenaFx : Fx
    {
        private readonly KeenaKit _kit;

        internal KeenaFx(KeenaKit kit)
        {
            _kit = kit;
        }

        public int Choir => _kit.Choir;
        public int DiscardsThisTurn => _kit.Discards;
        public void FreeNextAttack() => _kit.FreeNextAttack();
    }

    /// <summary>Le kit de Keena : Choir, compteur de Discard, réductions de coût, Ethereal, Wire Lace, Temple of Loss, Sorrel et Nuala.</summary>
    public sealed class KeenaKit : IKit
    {
        private const int EtherealDamage = 2;
        private const int WireLaceBrace = 4;
        private const int NualaDamage = 3;
        private const int TempleTriggers = 2;
        private const int SorrelDraw = 1;

        private readonly ICombatHost _host;
        private int _choir;
        private int _discards;
        private bool _freeAttack;
        private bool _freeNext;
        private readonly HashSet<string> _freeCards = new HashSet<string>();

        /// <summary>Défi : toute la main est défaussée en fin de tour et la pioche suivante compte une carte de moins.</summary>
        public bool SweepsHand() => _host.Challenge;

        /// <summary>Second défi : la défausse (la main vient de la rejoindre) blesse Keena d'1 Voice par tranche de trois cartes.</summary>
        public void EndTurn()
        {
            if (!_host.Challenge2) return;
            int damage = _host.DiscardPile().Count / Challenge2Rules.KeenaCorrosionStep * Challenge2Rules.KeenaCorrosionDamage;
            if (damage <= 0) return;
            _host.Emit("corrosion", "The discard pile corrodes " + KeenaChampion.Name, new Dictionary<string, object> { { "amount", damage } });
            _host.HitPlayer(damage);
        }

        public int DrawDelta() => _host.Challenge ? -ChallengeRules.KeenaDrawPenalty : 0;

        public KeenaKit(ICombatHost host)
        {
            _host = host;
        }

        internal int Choir => _choir;
        internal int Discards => _discards;

        public bool IsLoud() => false;

        public Dictionary<string, object> PlayerView() => new Dictionary<string, object>
        {
            { "feedback", 0 }, { "feedbackMax", 0 }, { "posture", "quiet" },
        };

        public Dictionary<string, object> ChampionView() => new Dictionary<string, object>
        {
            { "id", "keena" }, { "choir", _choir }, { "burnedCount", _host.BurnedCount() }, { "discardsThisTurn", _discards },
        };

        public int BeatBonus() => 0;

        /// <summary>0 pour une carte que Grave Gossip a rendue ou une Attack après Candle Jar ; sinon la remise de Coldwave par Discard.</summary>
        public int Cost(CardDef def, Card card)
        {
            if (_freeCards.Contains(card.Uid)) return 0;
            if (_freeAttack && def.Type == CardType.Attack) return 0;
            return Math.Max(0, def.Cost - def.DiscountPerDiscard * _discards);
        }

        public void StartTurn()
        {
            _discards = 0;
            _freeAttack = _freeNext;
            _freeNext = false;
            _freeCards.Clear();
        }

        /// <summary>Sorrel : le joueur choisit une carte à défausser, puis pioche.</summary>
        public void AfterDraw()
        {
            if (_host.AllyId() != "sorrel") return;
            _host.Emit("allyAct", "Sorrel sings the first verse");
            _host.OpenChoice(ChoiceKinds.Discard, _ => _host.Draw(SorrelDraw), null);
        }


        public void AfterPlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target)
        {
            if (def.Type == CardType.Attack) _freeAttack = false;
        }

        public void OnEnemyAttack() { }

        public void OnDiscard(Card card)
        {
            _discards += 1;
            for (int i = 0; i < _host.AnthemCount("ethereal"); i++) _host.HitRandom(EtherealDamage, false);
        }

        public void OnBurn(Card card)
        {
            for (int i = 0; i < _host.AnthemCount("wireLace"); i++) _host.GainBrace(WireLaceBrace);
        }

        public void OnReturn(Card card) => _freeCards.Add(card.Uid);

        public int RequiemTimes() => _host.AnthemCount("templeOfLoss") > 0 ? TempleTriggers : 1;

        public void OnRequiem(Card card)
        {
            _choir += _host.Challenge2 ? Challenge2Rules.KeenaChoirPerGain : 1;
            if (_host.AllyId() == "nuala") _host.HitRandom(NualaDamage, false);
        }

        public Fx MakeFx(PlayRecord record, Enemy target, bool loud, Card card) => new KeenaFx(this);

        internal void FreeNextAttack()
        {
            if (_host.InTurn()) _freeAttack = true;
            else _freeNext = true;
        }
    }

    public static class KeenaChampion
    {
        public const string Name = "Keena";

        private const int HerNamePerChoir = 3;

        private const int LastRitesHit = 5;
        private const int LastRitesRequiem = 9;
        private const int WakeBrace = 4;
        private const int KeenHit = 7;
        private const int KeenRequiem = 4;
        private const int DirgeDraw = 1;
        private const int PallbearerBrace = 7;
        private const int AshesHit = 3;
        private const int AshesRequiem = 3;
        private const int GossipDraw = 2;
        private const int CandleJarBrace = 5;
        private const int DryFlowersBrace = 3;
        private const int ColdwaveCost = 2;
        private const int ColdwaveHit = 10;
        private const int TearLinesBrace = 6;
        private const int TearLinesMute = 1;
        private const int DesertHit = 8;
        private const int GallowsBase = 6;
        private const int GallowsCap = 10;
        private const int TapeWrapHit = 4;
        private const int TapeWrapBonus = 2;
        private const int ReverbBase = 4;
        private const int ReverbPerChoir = 2;
        private const int DeadAnswerPerCard = 3;
        private const int SongBeats = 2;
        private const int SongDraw = 3;

        private static CardDef Card(
            string id, string name, int cost, CardType type, Rarity rarity, TargetMode target, string text,
            Action<KeenaFx> play, Action<KeenaFx> requiem = null, bool burn = false, bool unplayable = false,
            int discountPerDiscard = 0, int? allyVoice = null, string image = null)
        {
            return new CardDef
            {
                Id = id, Name = name, Cost = cost, Type = type, Rarity = rarity, Target = target, Text = text,
                Burn = burn, Unplayable = unplayable, DiscountPerDiscard = discountPerDiscard, AllyVoice = allyVoice, Image = image,
                Play = fx => play((KeenaFx)fx),
                Requiem = requiem == null ? (Action<Fx>)null : fx => requiem((KeenaFx)fx),
            };
        }

        private static readonly CardDef[] CardList =
        {
            Card("lastRites", "Last Rites", 1, CardType.Attack, Rarity.Starter, TargetMode.Always,
                "Deal 5 damage. Requiem: deal 9 damage to a random enemy.",
                fx => fx.Hit(LastRitesHit),
                fx => fx.HitRandom(LastRitesRequiem)),
            Card("wake", "Wake", 1, CardType.Guard, Rarity.Starter, TargetMode.Never,
                "Gain 4 Brace. Discard a card.",
                fx =>
                {
                    fx.Guard(WakeBrace);
                    fx.Discard();
                }),
            Card("keen", "Keen", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 7 damage. Requiem: deal 4 damage to a random enemy.",
                fx => fx.Hit(KeenHit),
                fx => fx.HitRandom(KeenRequiem)),
            Card("dirge", "Dirge", 0, CardType.Trick, Rarity.Common, TargetMode.Never,
                "Discard a card. Draw a card.",
                fx => fx.Discard(_ => fx.Draw(DirgeDraw))),
            Card("pallbearer", "Pallbearer", 1, CardType.Guard, Rarity.Common, TargetMode.Never,
                "Gain 7 Brace. Requiem: gain 7 Brace.",
                fx => fx.Guard(PallbearerBrace),
                fx => fx.Guard(PallbearerBrace)),
            Card("tapeWrap", "Tape Wrap", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 4 damage twice. +2 damage per hit if you discarded a card this turn.",
                fx =>
                {
                    int hit = TapeWrapHit + (fx.DiscardsThisTurn > 0 ? TapeWrapBonus : 0);
                    fx.Hit(hit);
                    fx.Hit(hit);
                }),
            Card("ashes", "Ashes", 0, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 3 damage. Burn. Requiem: deal 3 damage to all enemies.",
                fx => fx.Hit(AshesHit),
                fx => fx.HitAll(AshesRequiem), burn: true),
            Card("gossip", "Gossip", 1, CardType.Trick, Rarity.Common, TargetMode.Never,
                "Draw 2 cards. Discard a card.",
                fx =>
                {
                    fx.Draw(GossipDraw);
                    fx.Discard();
                }),
            Card("candleJar", "Candle Jar", 1, CardType.Guard, Rarity.Common, TargetMode.Never,
                "Gain 5 Brace. Requiem: your next Attack this turn costs 0.",
                fx => fx.Guard(CandleJarBrace),
                fx => fx.FreeNextAttack()),
            Card("gallowsLaugh", "Gallows Laugh", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 6 damage, +1 for each card burned this combat (up to +10).",
                fx => fx.Hit(GallowsBase + Math.Min(GallowsCap, fx.BurnedCount))),
            Card("dryFlowers", "Dry Flowers", 1, CardType.Trick, Rarity.Common, TargetMode.Never,
                "Gain 3 Brace. Burn a card in your hand.",
                fx =>
                {
                    fx.Guard(DryFlowersBrace);
                    fx.BurnFromHand();
                }),
            Card("coldwave", "Coldwave", ColdwaveCost, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 10 damage. Costs 1 less for each card you discarded this turn.",
                fx => fx.Hit(ColdwaveHit), discountPerDiscard: 1),
            Card("tearLines", "Tear Lines", 1, CardType.Guard, Rarity.Uncommon, TargetMode.Never,
                "Gain 6 Brace. Requiem: apply 1 Mute to all enemies.",
                fx => fx.Guard(TearLinesBrace),
                fx => fx.Mute(TearLinesMute, true)),
            Card("ethereal", "Ethereal", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "Whenever you discard a card, deal 2 damage to a random enemy.",
                fx => { }),
            Card("graveGossip", "Grave Gossip", 1, CardType.Trick, Rarity.Uncommon, TargetMode.Never,
                "Return a burned card to your hand. It costs 0 this turn. Burn.",
                fx => fx.ReturnBurned(), burn: true),
            Card("reverbTail", "Reverb Tail", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Always,
                "Deal 4 damage, +2 for each Choir.",
                fx => fx.Hit(ReverbBase + ReverbPerChoir * fx.Choir)),
            Card("aDesert", "A Desert", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Never,
                "Deal 8 damage to all enemies. Requiem: deal 8 damage to all enemies.",
                fx => fx.HitAll(DesertHit),
                fx => fx.HitAll(DesertHit)),
            Card("burnTheLetters", "Burn the Letters", 0, CardType.Trick, Rarity.Uncommon, TargetMode.Never,
                "Discard your hand, then draw that many cards. Burn.",
                fx => fx.Draw(fx.DiscardHand()), burn: true),
            Card("wireLace", "Wire Lace", 2, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "Whenever a card is burned, gain 4 Brace.",
                fx => { }),
            Card("templeOfLoss", "Temple of Loss", 3, CardType.Anthem, Rarity.Rare, TargetMode.Never,
                "Your Requiems trigger twice.",
                fx => { }),
            Card("theDeadAnswer", "The Dead Answer", 2, CardType.Attack, Rarity.Rare, TargetMode.Never,
                "Deal 3 damage to a random enemy for each card burned this combat. Burn.",
                fx =>
                {
                    int burned = fx.BurnedCount;
                    for (int i = 0; i < burned; i++) fx.HitRandom(DeadAnswerPerCard);
                }, burn: true),
            Card("mothersSong", "Mother's Song", 1, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Unplayable. Requiem: gain 2 Beats and draw 3 cards.",
                fx => { },
                fx =>
                {
                    fx.GainBeats(SongBeats);
                    fx.Draw(SongDraw);
                }, unplayable: true),
            Card("sorrel", "Sorrel, Desert Mourner", 2, CardType.Ally, Rarity.Uncommon, TargetMode.Never,
                "At the start of your turn, discard a card, then draw a card.",
                fx => { }, allyVoice: 10, image: "sorrel_zine_a"),
            Card("nuala", "Nuala, Mother's Ghost", 3, CardType.Ally, Rarity.Rare, TargetMode.Never,
                "Whenever a Requiem triggers, deal 3 damage to a random enemy.",
                fx => { }, allyVoice: 15, image: "nuala_zine_b"),
            Card("herNameAgain", "Her Name Again", 2, CardType.Attack, Rarity.Rare, TargetMode.Never,
                "Deal 3 damage per Choir to all enemies. Burn.",
                fx =>
                {
                    if (fx.Choir > 0) fx.HitAll(HerNamePerChoir * fx.Choir);
                }, burn: true).AsStory(),
        };

        public static readonly ChampionDef Def = new ChampionDef
        {
            Id = "keena",
            Name = Name,
            Pronoun = "she",
            StarterDeck = new[] { "hit", "hit", "cover", "cover", "lastRites", "wake", "dirge", "keen", "tapeWrap", "candleJar" },
            // Les 22 cartes de Keena hors départ qu'une récompense peut proposer.
            RewardPool = CardList
                .Where(d => !d.Story && (d.Rarity == Rarity.Common || d.Rarity == Rarity.Uncommon || d.Rarity == Rarity.Rare))
                .Select(d => d.Id).ToList(),
            Cards = CardList,
            CreateKit = host => new KeenaKit(host),
        };
    }
}
