using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>API d'effets de Bodge : les verbes communs plus les Scrap, la défausse, la relance de pioche et les cartes cassées.</summary>
    public sealed class BodgeFx : Fx
    {
        private readonly BodgeKit _kit;

        internal BodgeFx(BodgeKit kit)
        {
            _kit = kit;
        }

        public int ScrapBonus => _kit.ScrapBonus;
        public void AddScraps(int n) => _kit.AddScraps(n);
        public int BurnScraps() => _kit.BurnScraps();
        public void FetchFromDiscard() => _kit.FetchFromDiscard();
        public void StartAgain() => _kit.StartAgain();
        public void Rebuild() => _kit.Rebuild();
    }

    /// <summary>Le kit de Bodge : Scrap, Smash, cartes jouées dans le tour, Faster!, Rattle et Old Gasket.</summary>
    public sealed class BodgeKit : IKit
    {
        internal const string ScrapId = "scrap";
        private const int ThreeChordsScrapBonus = 3;
        private const int FasterEvery = 4;
        private const int TwoMinutesAt = 4;
        private const int RattleDamage = 1;
        private const int WorkbenchScraps = 2;
        private const int StartAgainDraw = 2;

        private readonly ICombatHost _host;

        /// <summary>Taille du deck à laquelle un Smash brûle seulement : plus haute en défi.</summary>
        public int SmashFloor => _host.Challenge ? ChallengeRules.BodgeSmashFloor : Constants.SmashFloor;

        /// <summary>Défi : une carte du deck jouée est cassée tant que le deck de la run compte plus de ChallengeRules.BodgeSmashFloor cartes.</summary>
        public string FateOf(CardDef def, Card card) =>
            _host.Challenge && _host.IsDeckCard(card) && _host.DeckSize() > ChallengeRules.BodgeSmashFloor ? "smash" : null;

        public BodgeKit(ICombatHost host)
        {
            _host = host;
        }

        internal int ScrapBonus => ThreeChordsScrapBonus * _host.AnthemCount("threeChords");

        public bool IsLoud() => false;

        public Dictionary<string, object> PlayerView() => new Dictionary<string, object>
        {
            { "feedback", 0 }, { "feedbackMax", 0 }, { "posture", "quiet" },
        };

        public Dictionary<string, object> ChampionView() => new Dictionary<string, object>
        {
            { "id", "bodge" },
            { "playedThisTurn", _host.PlayedThisTurn() },
            { "scraps", _host.Hand().Count(c => c.Id == ScrapId) },
            { "smashedThisFight", _host.SmashedIds().Count },
            { "deckSize", _host.DeckSize() },
            { "floor", SmashFloor },
        };

        public int BeatBonus() => 0;

        public int Cost(CardDef def, Card card) => def.Cost;

        public void StartTurn() { }

        /// <summary>Three Chords ajoute un Scrap par exemplaire une fois la main piochée.</summary>
        public void AfterDraw() => AddScraps(_host.AnthemCount("threeChords"));

        /// <summary>Second défi : dès la fin du tour Challenge2Rules.BodgeDeadlineTurn, chaque fin de tour coûte BodgeVoiceLoss Voice.</summary>
        public void EndTurn()
        {
            if (_host.Challenge2 && _host.Turn() >= Challenge2Rules.BodgeDeadlineTurn) _host.LoseVoice(Challenge2Rules.BodgeVoiceLoss);
        }

        /// <summary>Rattle, Two Minutes Flat et Faster! réagissent à une carte jouée depuis la main.</summary>
        public void AfterPlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target)
        {
            Rattle(record);
            TwoMinutes(record);
            Faster(def, record, card, target);
        }

        public void OnEnemyAttack() { }

        /// <summary>Workbench ajoute des Scrap et Old Gasket ramène une copie temporaire.</summary>
        public void OnSmash(Card card)
        {
            AddScraps(WorkbenchScraps * _host.AnthemCount("workbench"));
            if (_host.AllyId() == "oldGasket") _host.AddToHand(card.Id, true);
        }

        public Fx MakeFx(PlayRecord record, Enemy target, bool loud, Card card) => new BodgeFx(this);

        internal void AddScraps(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var (_, toDiscard) = _host.AddToHand(ScrapId);
                _host.Emit("scrap", null, new Dictionary<string, object> { { "toDiscard", toDiscard } });
            }
        }

        internal int BurnScraps() => _host.BurnHand(c => c.Id == ScrapId);

        internal void FetchFromDiscard()
        {
            var pile = _host.DiscardPile();
            if (pile.Count > 0) _host.MoveToHand(_host.Rng.Pick(pile));
        }

        internal void StartAgain()
        {
            _host.ReshuffleAll();
            _host.Draw(StartAgainDraw);
        }

        /// <summary>Une copie temporaire de chaque carte cassée aux combats précédents, puis à celui-ci, jusqu'à ce que la main soit pleine.</summary>
        internal void Rebuild()
        {
            var ids = _host.SmashedBefore().Concat(_host.SmashedIds()).ToList();
            foreach (var id in ids)
            {
                if (_host.HandFull()) return;
                _host.AddToHand(id, true);
            }
        }

        private void Rattle(PlayRecord record)
        {
            if (_host.AllyId() != "rattle" || record.Paid != 0) return;
            _host.Emit("allyAct", "Rattle drums on a bucket");
            _host.HitRandom(RattleDamage, false);
        }

        private void TwoMinutes(PlayRecord record)
        {
            int copies = _host.AnthemCount("twoMinutesFlat");
            if (record.Index != TwoMinutesAt || copies == 0) return;
            _host.Emit("anthem", $"Two Minutes Flat: {copies} Beat{(copies == 1 ? "" : "s")}", new Dictionary<string, object> { { "cardId", "twoMinutesFlat" } });
            _host.GainBeats(copies);
        }

        /// <summary>Une relance de plus quel que soit le nombre d'exemplaires ; une carte qui ouvre un choix n'est pas rejouée.</summary>
        private void Faster(CardDef def, PlayRecord record, Card card, Enemy target)
        {
            if (_host.AnthemCount("faster") == 0 || record.Index % FasterEvery != 0 || def.Choice) return;
            _host.Replay(card, target?.Uid, 0, record.Index);
        }
    }

    public static class BodgeChampion
    {
        public const string Name = "Bodge";

        private const int CarStereoScraps = 3;

        private const int IceboxBase = 2;
        private const int IceboxPerCard = 2;
        private const int HoodDrumDamage = 3;
        private const int HoodDrumMinPlayed = 2;
        private const int DownstrokesDamage = 2;
        private const int DownstrokesHits = 3;
        private const int DuctTapeBrace = 3;
        private const int JunkWallBrace = 4;
        private const int SafetyPinBrace = 6;
        private const int TinSweetsBeats = 2;
        private const int PogoDamage = 2;
        private const int BustedAmpBase = 5;
        private const int DumpsterDiveScraps = 2;
        private const int SnappedStringDamage = 12;
        private const int BopDamagePerScrap = 5;
        private const int TowChainDamage = 6;
        private const int PatchJobBrace = 5;
        private const int PatchJobSmashBrace = 8;
        private const int GarageShowPerCard = 4;
        private const int ScrapDamage = 3;

        private static CardDef Card(
            string id, string name, int cost, CardType type, Rarity rarity, TargetMode target, string text,
            Action<BodgeFx> play, bool burn = false, bool smash = false, bool choice = false, int? allyVoice = null, string image = null)
        {
            return new CardDef
            {
                Id = id, Name = name, Cost = cost, Type = type, Rarity = rarity, Target = target, Text = text,
                Burn = burn, Smash = smash, Choice = choice, AllyVoice = allyVoice, Image = image,
                Play = fx => play((BodgeFx)fx),
            };
        }

        private static readonly CardDef[] CardList =
        {
            Card("icebox", "Icebox", 1, CardType.Attack, Rarity.Starter, TargetMode.Always,
                "Deal 2 damage, +2 for each other card you played this turn.",
                fx => fx.Hit(IceboxBase + IceboxPerCard * fx.PlayedBefore)),
            Card("spareParts", "Spare Parts", 0, CardType.Trick, Rarity.Starter, TargetMode.Never,
                "Add a Scrap to your hand.",
                fx => fx.AddScraps(1)),
            Card("hoodDrum", "Hood Drum", 0, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 3 damage. If you played 2 or more cards this turn, draw a card.",
                fx =>
                {
                    fx.Hit(HoodDrumDamage);
                    if (fx.PlayedBefore >= HoodDrumMinPlayed) fx.Draw(1);
                }),
            Card("downstrokes", "Downstrokes", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 2 damage 3 times.",
                fx =>
                {
                    for (int i = 0; i < DownstrokesHits; i++) fx.Hit(DownstrokesDamage);
                }),
            Card("ductTape", "Duct Tape", 0, CardType.Guard, Rarity.Common, TargetMode.Never,
                "Gain 3 Brace.",
                fx => fx.Guard(DuctTapeBrace)),
            Card("junkWall", "Junk Wall", 1, CardType.Guard, Rarity.Common, TargetMode.Never,
                "Gain 4 Brace. Add a Scrap to your hand.",
                fx =>
                {
                    fx.Guard(JunkWallBrace);
                    fx.AddScraps(1);
                }),
            Card("safetyPin", "Safety Pin", 0, CardType.Guard, Rarity.Common, TargetMode.Never,
                "Gain 6 Brace. Smash.",
                fx => fx.Guard(SafetyPinBrace), smash: true),
            Card("tinSweets", "Tin Sweets", 0, CardType.Trick, Rarity.Common, TargetMode.Never,
                "Gain 2 Beats. Smash.",
                fx => fx.GainBeats(TinSweetsBeats), smash: true),
            Card("pogo", "Pogo", 0, CardType.Attack, Rarity.Common, TargetMode.Never,
                "Deal 2 damage to all enemies.",
                fx => fx.HitAll(PogoDamage)),
            Card("bustedAmp", "Busted Amp", 1, CardType.Guard, Rarity.Common, TargetMode.Never,
                "Gain 5 Brace, +1 for each card you played this turn.",
                fx => fx.Guard(BustedAmpBase + fx.PlayedBefore)),
            Card("dumpsterDive", "Dumpster Dive", 1, CardType.Trick, Rarity.Common, TargetMode.Never,
                "Add 2 Scraps to your hand.",
                fx => fx.AddScraps(DumpsterDiveScraps)),
            Card("snappedString", "Snapped String", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 12 damage. Smash.",
                fx => fx.Hit(SnappedStringDamage), smash: true),
            Card("workbench", "Workbench", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "Whenever you Smash a card, add 2 Scraps to your hand.",
                fx => { }),
            Card("twoMinutesFlat", "Two Minutes Flat", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "Whenever you play your 4th card in a turn, gain 1 Beat.",
                fx => { }),
            Card("scrapyardBop", "Scrapyard Bop", 1, CardType.Attack, Rarity.Uncommon, TargetMode.Never,
                "Burn all Scraps in your hand. Deal 5 damage to all enemies for each.",
                fx =>
                {
                    int burned = fx.BurnScraps();
                    if (burned > 0) fx.HitAll(BopDamagePerScrap * burned);
                }),
            Card("towChain", "Tow Chain", 1, CardType.Attack, Rarity.Uncommon, TargetMode.Always,
                "Deal 6 damage. Put a random card from your discard pile into your hand.",
                fx =>
                {
                    fx.Hit(TowChainDamage);
                    fx.FetchFromDiscard();
                }),
            Card("patchJob", "Patch Job", 1, CardType.Guard, Rarity.Uncommon, TargetMode.Never,
                "Gain 5 Brace. Smash a card in your hand, then gain 8 Brace.",
                fx =>
                {
                    fx.Guard(PatchJobBrace);
                    fx.SmashFromHand(uid =>
                    {
                        if (uid != null) fx.Guard(PatchJobSmashBrace);
                    });
                }, choice: true),
            Card("startAgain", "Start Again", 0, CardType.Trick, Rarity.Uncommon, TargetMode.Never,
                "Shuffle your discard pile into your draw pile. Draw 2 cards.",
                fx => fx.StartAgain()),
            Card("garageShow", "Garage Show", 2, CardType.Attack, Rarity.Uncommon, TargetMode.Always,
                "Deal 4 damage for each card you played this turn.",
                fx => fx.Hit(GarageShowPerCard * fx.PlayedBefore)),
            Card("threeChords", "Three Chords", 2, CardType.Anthem, Rarity.Rare, TargetMode.Never,
                "At the start of your turn, add a Scrap to your hand. Your Scraps deal 3 more damage.",
                fx => { }),
            Card("rebuiltFromNothing", "Rebuilt from Nothing", 1, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Add a copy of each card you Smashed this run to your hand. They Burn. Burn.",
                fx => fx.Rebuild(), burn: true),
            Card("faster", "Faster!", 1, CardType.Anthem, Rarity.Rare, TargetMode.Never,
                "Every 4th card you play each turn is played twice.",
                fx => { }),
            Card("rattle", "Rattle, Bucket Drummer", 1, CardType.Ally, Rarity.Uncommon, TargetMode.Never,
                "Whenever you play a 0-cost card, deal 1 damage to a random enemy.",
                fx => { }, allyVoice: 8, image: "rattle_zine_a"),
            Card("oldGasket", "Old Gasket, Junkyard Elder", 2, CardType.Ally, Rarity.Rare, TargetMode.Never,
                "Whenever you Smash a card, add a copy of it to your hand. It Burns.",
                fx => { }, allyVoice: 14, image: "gasket_zine_a"),
            Card(BodgeKit.ScrapId, "Scrap", 0, CardType.Attack, Rarity.Token, TargetMode.Always,
                "Deal 3 damage. Burn.",
                fx => fx.Hit(ScrapDamage + fx.ScrapBonus), burn: true),
            Card("carStereoTape", "Car Stereo Tape", 0, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Create 3 Scrap. Smash.",
                fx => fx.AddScraps(CarStereoScraps), smash: true).AsStory(),
        };
        public static readonly ChampionDef Def = new ChampionDef
        {
            Id = "bodge",
            Name = Name,
            Pronoun = "he",
            StarterDeck = new[] { "hit", "cover", "icebox", "icebox", "spareParts", "ductTape", "hoodDrum", "junkWall", "safetyPin", "downstrokes" },
            // Les 22 cartes de Bodge hors départ qu'une récompense peut proposer.
            RewardPool = CardList
                .Where(d => !d.Story && (d.Rarity == Rarity.Common || d.Rarity == Rarity.Uncommon || d.Rarity == Rarity.Rare))
                .Select(d => d.Id).ToList(),
            Cards = CardList,
            CreateKit = host => new BodgeKit(host),
        };
    }
}
