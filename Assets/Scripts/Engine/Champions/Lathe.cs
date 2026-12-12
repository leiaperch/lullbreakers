using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>API d'effets de Lathe : les verbes communs plus la Machine ; Dorsey ajoute des dégâts aux Hit d'un rejeu.</summary>
    public sealed class LatheFx : Fx
    {
        private readonly LatheKit _kit;
        private readonly ICombatHost _host;
        private readonly Enemy _target;
        private readonly Card _card;
        private readonly int _bonus;

        internal LatheFx(LatheKit kit, ICombatHost host, Enemy target, Card card, int bonus)
        {
            _kit = kit;
            _host = host;
            _target = target;
            _card = card;
            _bonus = bonus;
        }

        public int MachineCount => _kit.MachineCount;
        public int ReplaysOfCard => _kit.ReplaysOf(_card);

        public override void Hit(int n)
        {
            if (_bonus == 0) base.Hit(n);
            else if (_target != null) _host.DamageEnemy(_target, n + _bonus, _host.InTurn());
        }

        public override void HitAll(int n)
        {
            if (_bonus == 0)
            {
                base.HitAll(n);
                return;
            }
            double muffle = _host.MuffleFactor();
            foreach (var e in _host.Alive()) _host.DamageEnemy(e, n + _bonus, _host.InTurn(), muffle);
        }

        public void RunMachine() => _kit.RunMachine();
        public void ReplayMachine() => _kit.ReplayMachine();
        public int EmptyMachine() => _kit.EmptyMachine();
        public void DiscardFromMachine(Action then) => _kit.DiscardFromMachine(then);
        public void LookAtTop() => _host.OpenChoice(ChoiceKinds.DrawTop, null, null);
        public void SearchDrawPile() => _host.OpenChoice(ChoiceKinds.DrawPile, null, null);
    }

    /// <summary>Le kit de Lathe : la Machine (cartes à Loop rejouées chaque tour), ses emplacements, Fen et Dorsey.</summary>
    public sealed class LatheKit : IKit
    {
        private const int BaseSlots = 3;
        private const int MaxSlots = 5;
        private const int FenDamage = 8;
        private const int DorseyReplayBonus = 5;
        private const int BodyMusicBrace = 4;

        private sealed class Entry
        {
            public Card Card;
            public int Loops;
            public string Target;
        }

        private readonly ICombatHost _host;
        private readonly List<Entry> _machine = new List<Entry>();
        private readonly Dictionary<string, int> _replays = new Dictionary<string, int>();
        private bool _replayingNow;
        private int _replaysThisTurn;
        /// <summary>Second défi : les ennemis qui tiennent un emplacement bloqué (celui d'un ennemi tombé se libère).</summary>
        private readonly HashSet<string> _blockers = new HashSet<string>();
        /// <summary>Emplacements bloqués au dernier message : `machineBlocked` ne part que quand le nombre bouge.</summary>
        private int _announcedBlocked;

        public LatheKit(ICombatHost host)
        {
            _host = host;
        }

        internal int MachineCount => _machine.Count;

        internal int ReplaysOf(Card card) => card != null && _replays.TryGetValue(card.Uid, out int n) ? n : 0;

        public bool IsLoud() => false;

        public Dictionary<string, object> PlayerView() => new Dictionary<string, object>
        {
            { "feedback", 0 }, { "feedbackMax", 0 }, { "posture", "quiet" },
        };

        public Dictionary<string, object> ChampionView()
        {
            var view = new Dictionary<string, object>
            {
                { "id", "lathe" },
                { "machine", _machine.Select(MachineEntryView).ToList() },
                { "slots", Slots() },
                { "replaysThisTurn", _replaysThisTurn },
            };
            if (_host.Challenge2) view["blocked"] = Blocked();
            return view;
        }

        private static Dictionary<string, object> MachineEntryView(Entry e) => new Dictionary<string, object>
        {
            { "uid", e.Card.Uid }, { "cardId", e.Card.Id }, { "loops", e.Loops }, { "target", e.Target },
        };

        public int BeatBonus() => 0;

        public int Cost(CardDef def, Card card) => def.Cost;

        /// <summary>Fen frappe, puis la Machine tourne : avec March of the Presses, une première passe qui garde chaque Loop, puis la passe normale.</summary>
        public void StartTurn()
        {
            _replaysThisTurn = 0;
            BlockSlots();
            RunStartOfTurn();
            AnnounceBlocked();
        }

        private void RunStartOfTurn()
        {
            if (_host.AllyId() == "fen")
            {
                _host.Emit("allyAct", "Fen strikes with the torch");
                _host.HitRandom(FenDamage, false);
            }
            for (int i = 0; i < FreePasses(); i++) if (!Pass(false)) return;
            Pass(true);
        }

        public void EndTurn() => AnnounceBlocked();

        public void AfterPlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target) => AnnounceBlocked();

        public void OnEnemyAttack() { }

        /// <summary>Une carte à Loop va dans la Machine au lieu de la défausse.</summary>
        public string FateOf(CardDef def, Card card) => def.Loop > 0 && Capacity() > 0 ? "machine" : null;

        /// <summary>Une carte à Loop jouée entre dans la Machine ; quand elle est pleine, la plus ancienne sort d'abord.</summary>
        public bool TakeSettled(Card card, CardDef def, Enemy target)
        {
            if (def.Loop <= 0 || Capacity() <= 0) return false;
            int slots = Slots();
            bool displaced = _machine.Count >= Capacity();
            while (_machine.Count >= Capacity()) DropOldest();
            int loops = def.Loop + _host.AnthemCount("theOldBreaker");
            _machine.Add(new Entry { Card = card, Loops = loops, Target = target?.Uid });
            _host.Emit("machineIn", $"{def.Name} enters the Machine", new Dictionary<string, object>
            {
                { "cardId", card.Id }, { "uid", card.Uid }, { "loops", loops }, { "slot", _machine.Count }, { "slots", slots }, { "displaced", displaced },
            });
            return true;
        }

        /// <summary>Dorsey a quitté la scène : les plus anciennes cartes au-delà du nouveau nombre d'emplacements partent à la défausse.</summary>
        public void OnAllyChange()
        {
            while (_machine.Count > Capacity()) DropOldest();
        }

        public Fx MakeFx(PlayRecord record, Enemy target, bool loud, Card card)
        {
            int bonus = _replayingNow && _host.AllyId() == "dorsey" ? DorseyReplayBonus : 0;
            return new LatheFx(this, _host, target, card, bonus);
        }

        internal void RunMachine() => Pass(true);

        /// <summary>Chaque carte de la Machine rejoue une fois, sans perdre de Loop.</summary>
        internal void ReplayMachine() => Pass(false);

        /// <summary>Boss d'histoire (Smelter) : la plus ancienne carte de la Machine en sort, sans défausse ; null si elle est vide.</summary>
        public Card TakeOldestFromMachine()
        {
            if (_machine.Count == 0) return null;
            var card = _machine[0].Card;
            _machine.RemoveAt(0);
            return card;
        }

        internal int EmptyMachine()
        {
            int removed = _machine.Count;
            var leaving = _machine.ToList();
            _machine.Clear();
            foreach (var e in leaving) _host.ToDiscard(e.Card);
            return removed;
        }

        internal void DiscardFromMachine(Action then)
        {
            _host.OpenChoice(ChoiceKinds.Machine, uid =>
            {
                if (uid != null) Remove(uid);
                then();
            }, _machine.Select(e => e.Card).ToList());
        }

        /// <summary>Passes qui gardent chaque Loop : une avec March of the Presses, une de plus en défi.</summary>
        private int FreePasses() => (_host.AnthemCount("marchOfThePresses") > 0 ? 1 : 0) + (_host.Challenge ? ChallengeRules.LatheExtraReplays : 0);

        private int Slots()
        {
            int dorsey = _host.AllyId() == "dorsey" ? 1 : 0;
            int baseSlots = _host.Challenge ? ChallengeRules.LatheSlots : BaseSlots;
            return Math.Min(MaxSlots, baseSlots + _host.AnthemCount("sequencer") + dorsey);
        }

        /// <summary>Emplacements que tient un ennemi vivant : ceux du second défi, jamais plus que la Machine n'en a.</summary>
        private int Blocked() => Math.Min(Slots(), _host.Alive().Count(e => _blockers.Contains(e.Uid)) * Challenge2Rules.LatheSlotsPerEnemy);

        /// <summary>Emplacements où une carte peut se poser : ceux de la Machine moins les bloqués.</summary>
        private int Capacity() => Slots() - Blocked();

        /// <summary>
        /// Second défi : chaque ennemi vivant qui ne tient pas d'emplacement en bloque un tant qu'il en reste un libre. Les plus récentes
        /// cartes au-delà de la nouvelle capacité repartent à la défausse.
        /// </summary>
        private void BlockSlots()
        {
            if (!_host.Challenge2) return;
            foreach (var e in _host.Alive())
                if (!_blockers.Contains(e.Uid) && Capacity() > 0) _blockers.Add(e.Uid);
            while (_machine.Count > Capacity())
            {
                var newest = _machine[_machine.Count - 1];
                _machine.RemoveAt(_machine.Count - 1);
                _host.ToDiscard(newest.Card);
            }
            AnnounceBlocked();
        }

        /// <summary>Dit combien d'emplacements sont bloqués quand ce nombre a bougé ; muet quand plus aucun ennemi ne vit.</summary>
        private void AnnounceBlocked()
        {
            if (!_host.Challenge2) return;
            int blocked = Blocked();
            if (blocked == _announcedBlocked || _host.Alive().Count == 0) return;
            _announcedBlocked = blocked;
            _host.Emit("machineBlocked", null, new Dictionary<string, object> { { "blocked", blocked } });
        }

        private void DropOldest()
        {
            var oldest = _machine[0];
            _machine.RemoveAt(0);
            _host.ToDiscard(oldest.Card);
        }

        private void Remove(string uid)
        {
            int index = _machine.FindIndex(e => e.Card.Uid == uid);
            if (index < 0) return;
            var entry = _machine[index];
            _machine.RemoveAt(index);
            _host.ToDiscard(entry.Card);
        }

        /// <summary>Une passe sur la Machine, la plus ancienne d'abord. `consume` : chaque carte perd 1 Loop et sort à 0. Faux quand plus aucun ennemi ne vit.</summary>
        private bool Pass(bool consume)
        {
            var entries = _machine.ToList();
            for (int i = 0; i < entries.Count; i++)
            {
                if (_host.Alive().Count == 0) return false;
                ReplayEntry(entries[i], i + 1, consume);
            }
            return _host.Alive().Count > 0;
        }

        private void ReplayEntry(Entry entry, int slot, bool consume)
        {
            if (consume) entry.Loops -= 1;
            _replayingNow = true;
            try
            {
                _host.Replay(entry.Card, entry.Target, entry.Loops, slot);
            }
            finally
            {
                _replayingNow = false;
            }
            _replays[entry.Card.Uid] = ReplaysOf(entry.Card) + 1;
            _replaysThisTurn += 1;
            for (int i = 0; i < _host.AnthemCount("bodyMusic"); i++) _host.GainBrace(BodyMusicBrace);
            if (consume && entry.Loops <= 0) Remove(entry.Card.Uid);
        }
    }

    public static class LatheChampion
    {
        public const string Name = "Lathe";

        private const int PressDamage = 4;
        private const int ConveyorBrace = 3;
        private const int StampDamage = 6;
        private const int HammerDamage = 9;
        private const int RivetDamage = 2;
        private const int SheetMetalBrace = 4;
        private const int NightShiftBracePerCard = 4;
        private const int ClockInDraw = 1;
        private const int NoiseWallDamage = 3;
        private const int OvertimeBase = 5;
        private const int OvertimePerCard = 5;
        private const int SpannerMute = 2;
        private const int ClockworkBrace = 14;
        private const int OffTheClockBeats = 2;
        private const int MetronomeBase = 3;
        private const int MetronomePerReplay = 2;
        private const int WalkoutPerCard = 8;

        private static CardDef Card(
            string id, string name, int cost, CardType type, Rarity rarity, TargetMode target, string text,
            Action<LatheFx> play, int loop = 0, bool burn = false, int? allyVoice = null, string image = null)
        {
            return new CardDef
            {
                Id = id, Name = name, Cost = cost, Type = type, Rarity = rarity, Target = target, Text = text,
                Loop = loop, Burn = burn, AllyVoice = allyVoice, Image = image,
                Play = fx => play((LatheFx)fx),
            };
        }

        private static readonly CardDef[] CardList =
        {
            Card("press", "Press", 1, CardType.Attack, Rarity.Starter, TargetMode.Always,
                "Deal 4 damage. Loop 2.",
                fx => fx.Hit(PressDamage), loop: 2),
            Card("conveyor", "Conveyor", 1, CardType.Guard, Rarity.Starter, TargetMode.Never,
                "Gain 3 Brace. Loop 2.",
                fx => fx.Guard(ConveyorBrace), loop: 2),
            Card("stamp", "Stamp", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 6 damage. Loop 1.",
                fx => fx.Hit(StampDamage), loop: 1),
            Card("handLikeAHammer", "Hand Like a Hammer", 2, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 9 damage. Loop 1.",
                fx => fx.Hit(HammerDamage), loop: 1),
            Card("rivet", "Rivet", 0, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 2 damage. Loop 3.",
                fx => fx.Hit(RivetDamage), loop: 3),
            Card("sheetMetal", "Sheet Metal", 1, CardType.Guard, Rarity.Common, TargetMode.Never,
                "Gain 4 Brace. Loop 1.",
                fx => fx.Guard(SheetMetalBrace), loop: 1),
            Card("nightShift", "Night Shift", 1, CardType.Guard, Rarity.Common, TargetMode.Never,
                "Gain 4 Brace for each card in the Machine.",
                fx => fx.Guard(NightShiftBracePerCard * fx.MachineCount)),
            Card("clockIn", "Clock In", 0, CardType.Trick, Rarity.Common, TargetMode.Never,
                "Draw a card. Loop 1.",
                fx => fx.Draw(ClockInDraw), loop: 1),
            Card("markedDeck", "Marked Deck", 1, CardType.Trick, Rarity.Common, TargetMode.Never,
                "Look at the top 3 cards of your draw pile. Put one in your hand and the rest back on top.",
                fx => fx.LookAtTop()),
            Card("blueprint", "Blueprint", 0, CardType.Trick, Rarity.Common, TargetMode.Never,
                "Choose a card in your draw pile and put it on top.",
                fx => fx.SearchDrawPile()),
            Card("noiseWall", "Noise Wall", 1, CardType.Attack, Rarity.Common, TargetMode.Never,
                "Deal 3 damage to all enemies. Loop 1.",
                fx => fx.HitAll(NoiseWallDamage), loop: 1),
            Card("overtime", "Overtime", 1, CardType.Attack, Rarity.Common, TargetMode.Always,
                "Deal 5 damage, +5 for each card in the Machine.",
                fx => fx.Hit(OvertimeBase + OvertimePerCard * fx.MachineCount)),
            Card("sequencer", "Sequencer", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "Your Machine gains 1 slot.",
                fx => { }),
            Card("pullTheLever", "Pull the Lever", 1, CardType.Trick, Rarity.Uncommon, TargetMode.Never,
                "Run the Machine.",
                fx => fx.RunMachine()),
            Card("spannerInTheWorks", "Spanner in the Works", 1, CardType.Trick, Rarity.Uncommon, TargetMode.Always,
                "Apply 2 Mute to an enemy. Loop 1.",
                fx => fx.Mute(SpannerMute, false), loop: 1),
            Card("bodyMusic", "Body Music", 1, CardType.Anthem, Rarity.Uncommon, TargetMode.Never,
                "Whenever a card replays from the Machine, gain 4 Brace.",
                fx => { }),
            Card("clockworkGuard", "Clockwork Guard", 2, CardType.Guard, Rarity.Uncommon, TargetMode.Never,
                "Gain 14 Brace. Loop 2.",
                fx => fx.Guard(ClockworkBrace), loop: 2),
            Card("offTheClock", "Off the Clock", 0, CardType.Trick, Rarity.Uncommon, TargetMode.Never,
                "Discard a card from the Machine. Gain 2 Beats.",
                fx => fx.DiscardFromMachine(() => fx.GainBeats(OffTheClockBeats))),
            Card("metronome", "Metronome", 1, CardType.Attack, Rarity.Uncommon, TargetMode.Always,
                "Deal 3 damage, +2 for each time this card has replayed this combat. Loop 3.",
                fx => fx.Hit(MetronomeBase + MetronomePerReplay * fx.ReplaysOfCard), loop: 3),
            Card("marchOfThePresses", "March of the Presses", 3, CardType.Anthem, Rarity.Rare, TargetMode.Never,
                "Cards in the Machine replay one extra time each turn without losing Loop.",
                fx => { }),
            Card("theOldBreaker", "The Old Breaker", 2, CardType.Anthem, Rarity.Rare, TargetMode.Never,
                "Your Loop cards get Loop +1.",
                fx => { }),
            Card("walkout", "Walkout", 2, CardType.Attack, Rarity.Rare, TargetMode.Always,
                "Empty the Machine. Deal 8 damage for each card removed. Burn.",
                fx =>
                {
                    int removed = fx.EmptyMachine();
                    if (removed > 0) fx.Hit(WalkoutPerCard * removed);
                }, burn: true),
            Card("fen", "Fen, Freed Welder", 2, CardType.Ally, Rarity.Uncommon, TargetMode.Never,
                "At the start of your turn, deal 8 damage to a random enemy.",
                fx => { }, allyVoice: 12, image: "fen_zine_a"),
            Card("dorsey", "Dorsey, Turned Foreman", 2, CardType.Ally, Rarity.Rare, TargetMode.Never,
                "Your Machine gains 1 slot. Cards replaying from the Machine deal 5 more damage.",
                fx => { }, allyVoice: 14, image: "dorsey_zine_a"),
            Card("mentorsMetronome", "Mentor's Metronome", 1, CardType.Trick, Rarity.Rare, TargetMode.Never,
                "Every card in the Machine plays once more now. Burn.",
                fx => fx.ReplayMachine(), burn: true).AsStory(),
        };

        public static readonly ChampionDef Def = new ChampionDef
        {
            Id = "lathe",
            Name = Name,
            Pronoun = "he",
            StarterDeck = new[] { "hit", "hit", "cover", "press", "press", "conveyor", "conveyor", "stamp", "sheetMetal", "rivet" },
            // Les 22 cartes de Lathe hors départ qu'une récompense peut proposer.
            RewardPool = CardList
                .Where(d => !d.Story && (d.Rarity == Rarity.Common || d.Rarity == Rarity.Uncommon || d.Rarity == Rarity.Rare))
                .Select(d => d.Id).ToList(),
            Cards = CardList,
            CreateKit = host => new LatheKit(host),
        };
    }
}
