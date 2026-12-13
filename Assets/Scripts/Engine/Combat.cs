using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>
    /// Un combat. Machine à états : player -> bar -> enemy -> player, qui finit en won ou lost.
    /// `choosing` interrompt l'état player tant qu'un effet de carte attend `Choose(uid)`.
    /// Le kit du champion (IKit) porte les règles propres à lui ; voir IKit pour les crochets requis et facultatifs.
    /// Une carte `Taunt` est un allié que toute attaque ennemie vise. `Dismissable` : jouable seulement sur un ennemi non boss
    /// ayant DismissMaxVoice ou moins. Instances de carte : Uid, Id, Temp (une carte Temp brûle au lieu de rejoindre la défausse).
    /// Smash (`Smash` sur la carte, ou le choix smashHand) : la carte brûle ; une carte du deck rejoint aussi `Smashed`,
    /// sauf quand le deck de la run (RunDeckSize moins Smashed) est à SmashFloor.
    /// Les méthodes qui modifient l'état renvoient un ActionResult ; l'interface lit l'état par Snapshot().
    /// Ni DOM, ni audio : les événements portent un `Text` anglais pour le journal et des données pour le son.
    /// </summary>
    public sealed partial class Combat
    {
        /// <summary>Cartes montrées par un choix drawTop.</summary>
        private const int DrawTopCount = 3;
        private const string UnnamedAlly = "the ally";
        private const string NotDismissable = "This enemy cannot leave the fight";
        private static readonly string NoDismissable = $"No enemy can leave: needs a non-boss with {Constants.DismissMaxVoice} Voice or less";
        private static readonly Intent IdleIntent = Intent.Of(IntentKind.Idle);

        private static readonly Dictionary<string, string> ChoicePrompts = new Dictionary<string, string>
        {
            { ChoiceKinds.Discard, "Choose a card to discard" },
            { ChoiceKinds.BurnHand, "Choose a card to burn" },
            { ChoiceKinds.ReturnBurned, "Choose a burned card to return" },
            { ChoiceKinds.Machine, "Choose a card in the Machine to discard" },
            { ChoiceKinds.DrawTop, "Choose a card to put in your hand" },
            { ChoiceKinds.DrawPile, "Choose a card to put on top of your draw pile" },
            { ChoiceKinds.SmashHand, "Choose a card to smash" },
            { ChoiceKinds.Remix, "Choose a Sampled card to remix" },
            { ChoiceKinds.Rack, "Choose a plugged effect" },
        };

        private static readonly CardType[] SeizeSpared = { CardType.Anthem, CardType.Ally, CardType.Status };

        private sealed class ChoiceState
        {
            public string Kind;
            public string Prompt;
            public List<string> Options;
            public List<Card> Cards;
            public Action<string> Then;
            public Action Settle;
        }

        private sealed class AllyState
        {
            public Card Card;
            public int Voice;
            public int MaxVoice;
        }

        private sealed class PlayerState
        {
            public int Voice;
            public int MaxVoice;
            public int Brace;
            public int Mute;
        }

        private readonly Rng _rng;
        private readonly Action<TrackEvent> _onTrack;
        private string _state = "player";
        private int _turn;
        private readonly ChampionDef _champion;
        private readonly IKit _kit;
        private readonly StoryBossRules _story;
        private readonly PlayerState _player;
        private List<Card> _hand = new List<Card>();
        private List<Card> _drawPile = new List<Card>();
        private List<Card> _discard = new List<Card>();
        private List<Card> _burned = new List<Card>();
        private List<Card> _lastHand = new List<Card>();
        private readonly List<Card> _anthems = new List<Card>();
        private AllyState _ally;
        private string _fallenAllyName = UnnamedAlly;
        private readonly List<Enemy> _enemies = new List<Enemy>();
        private List<Enemy> _enemyQueue;
        private int _enemySeq;
        private int _staticSeq;
        private int _accent;
        private int _extraDraw;
        private int _lullNext;
        private int _lullNow;
        private int _bonusBeats;
        private int _nextBeats;
        private int _beats;
        private int _spent;
        private int _burnedCount;
        private ChoiceState _choice;
        private List<PlayRecord> _plays = new List<PlayRecord>();
        /// <summary>Vrai une fois la mesure du tour envoyée à la piste (EndTurn), pour qu'une victoire pendant la phase ennemie ne l'envoie pas deux fois.</summary>
        private bool _barEmitted;
        private List<GameEvent> _events = new List<GameEvent>();
        private int _summons;
        private int _totalMaxVoice;
        private readonly List<GameEvent> _opening;
        private int _createdSeq;
        private int _lives;
        private readonly int _runDeckSize;
        private readonly List<string> _smashedBefore;
        private readonly HashSet<string> _deckUids;
        private readonly bool _challenge;
        private readonly Rng _challengeRng;
        private readonly bool _challenge2;
        private readonly int _startFeedback;
        /// <summary>Cartes du deck cassées dans ce combat, dans l'ordre.</summary>
        private readonly List<Card> _smashed = new List<Card>();

        public Combat(CombatOptions options)
        {
            _rng = options.Rng;
            _onTrack = options.OnTrack;
            _lives = options.Lives;
            _challenge = options.Challenge;
            _challengeRng = options.ChallengeRng ?? options.Rng;
            if (options.Challenge && options.Challenge2) throw new ArgumentException("a fight follows one challenge rule at most");
            _challenge2 = options.Challenge2;
            _startFeedback = options.StartFeedback;
            _runDeckSize = options.RunDeckSize ?? options.Deck.Count;
            _smashedBefore = new List<string>(options.SmashedBefore);
            _champion = Cards.ChampionOf(options.Champion);
            _kit = _champion.CreateKit(new Host(this));
            _story = new StoryBossRules(new Host(this), _kit, options.Champion);
            int full = Constants.VoiceOf(options.Champion);
            _player = new PlayerState { Voice = options.Voice ?? full, MaxVoice = options.MaxVoice ?? full };
            var cards = options.Deck
                .Select((entry, i) => new Card { Uid = entry.Uid ?? $"d{i}", Id = entry.Id })
                .ToList();
            _deckUids = new HashSet<string>(cards.Select(c => c.Uid));
            _drawPile = options.ShuffleDeck ? _rng.Shuffle(cards) : cards;
            foreach (var spec in options.Enemies) Spawn(spec.Id, spec.Voice);
            foreach (var e in _enemies.ToList()) PlanIntent(e);
            _kit.StartFight();
            StartTurnInternal();
            _opening = Flush();
        }

        public string State => _state;
        public int Turn => _turn;
        /// <summary>"won" ou "lost" une fois le combat fini, sinon null.</summary>
        public string Result => _state == "won" || _state == "lost" ? _state : null;
        public int Voice => _player.Voice;
        public int LivesLeft => _lives;
        public IReadOnlyList<GameEvent> OpeningEvents => _opening;
        /// <summary>Uids des cartes du deck cassées dans ce combat.</summary>
        public IReadOnlyList<string> Smashed => _smashed.Select(c => c.Uid).ToList();

        private static ActionResult Fail(string reason) => new ActionResult { Ok = false, Reason = reason };

        private static Dictionary<string, object> D(params (string Key, object Value)[] pairs)
        {
            var data = new Dictionary<string, object>();
            foreach (var (key, value) in pairs) data[key] = value;
            return data;
        }

        // ---- actions publiques ----------------------------------------------

        public Playability CanPlay(string uid)
        {
            var card = _hand.Find(c => c.Uid == uid);
            if (card == null) return new Playability { Ok = false, Reason = "Card not in hand" };
            return Playable(card);
        }

        public bool NeedsTarget(string uid)
        {
            var card = _hand.Find(c => c.Uid == uid);
            return card != null && Cards.NeedsTarget(Cards.ById[card.Id], _kit.IsLoud()) && !_kit.PicksTarget(card);
        }

        public ActionResult PlayCard(string uid, string targetUid = null)
        {
            var card = _hand.Find(c => c.Uid == uid);
            if (card == null) return Fail("Card not in hand");
            var check = Playable(card);
            if (!check.Ok) return Fail(check.Reason);
            var def = Cards.ById[card.Id];
            bool loud = _kit.IsLoud();
            Enemy target = null;
            if (_kit.PicksTarget(card))
            {
                target = _kit.PickTarget(card);
            }
            else if (Cards.NeedsTarget(def, loud))
            {
                target = ResolveTarget(targetUid);
                if (target == null) return Fail("Choose a target");
                if (def.Dismissable && !IsDismissable(target)) return Fail(NotDismissable);
            }
            ResolvePlay(card, def, loud, target);
            CheckEnd();
            return new ActionResult { Ok = true, Events = Flush() };
        }

        public ActionResult EndTurn()
        {
            if (_state == "choosing") return Fail("Choose a card first");
            if (_state != "player") return Fail("Not your turn");
            bool fullBar = _beats == 0 && _spent >= Constants.FullBarMinSpend;
            if (fullBar)
            {
                _accent += Constants.AccentDraw;
                Emit("fullBar", $"FULL BAR: {_champion.Name} earns an Accent, one more card next turn");
                foreach (var hot in Alive().Where(x => x.Def.Heats && x.Heat > 0))
                {
                    hot.Heat = Math.Max(0, hot.Heat - Enemies.HeatPerFullBar);
                    Emit("heat", $"{hot.Def.Name} cools down: Heat {hot.Heat}", D(("enemy", hot.Uid), ("heat", hot.Heat)));
                }
            }
            var bar = MakeBar(fullBar);
            _barEmitted = true;
            _onTrack(new TrackEvent { Kind = "bar", Bar = bar });
            ClearHand();
            _kit.EndTurn();
            WatchPlayer();
            _player.Mute = Math.Max(0, _player.Mute - 1);
            _state = "bar";
            Emit("endTurn", $"Turn {_turn} ends", D(("bar", bar)));
            _kit.BeforeEnemies();
            CheckEnd();
            return new ActionResult { Ok = true, Bar = bar, FullBar = fullBar, Events = Flush() };
        }

        /// <summary>Joue toute la phase ennemie d'un coup ; `EnemyStep()` la joue un ennemi à la fois.</summary>
        public ActionResult EnemyPhase()
        {
            var events = new List<GameEvent>();
            ActionResult step;
            do
            {
                step = EnemyStep();
                events.AddRange(step.Events);
            } while (step.Ok && !step.Done);
            return step.Ok ? new ActionResult { Ok = true, Events = events } : step;
        }

        /// <summary>Un ennemi agit. `Done` est vrai une fois le dernier ennemi passé ou le combat fini.</summary>
        public ActionResult EnemyStep()
        {
            if (_state == "bar")
            {
                _state = "enemy";
                _enemyQueue = Alive();
                foreach (var e in _enemyQueue)
                {
                    e.Brace = 0;
                    if (e.Def.Heats)
                    {
                        e.Heat += 1;
                        Emit("heat", $"{e.Def.Name} heats up: Heat {e.Heat}", D(("enemy", e.Uid), ("heat", e.Heat)));
                    }
                }
            }
            else if (_state != "enemy" || _enemyQueue == null)
            {
                return Fail("Not the enemy phase");
            }
            Enemy enemy = null;
            if (_enemyQueue.Count > 0)
            {
                enemy = _enemyQueue[0];
                _enemyQueue.RemoveAt(0);
            }
            if (enemy != null && !enemy.Dead)
            {
                ActEnemy(enemy);
                CheckEnd();
            }
            bool done = _enemyQueue.Count == 0 || _state != "enemy";
            if (done) _enemyQueue = null;
            return new ActionResult { Ok = true, Done = done, Events = Flush() };
        }

        public ActionResult StartTurn()
        {
            if (_state != "enemy") return Fail("Not between turns");
            StartTurnInternal();
            return new ActionResult { Ok = true, Events = Flush() };
        }

        /// <summary>Répond au choix ouvert par un uid de `Snapshot().Choice.Options`.</summary>
        public ActionResult Choose(string uid)
        {
            if (_state != "choosing") return Fail("Nothing to choose");
            var choice = _choice;
            if (!choice.Options.Contains(uid)) return Fail("Not a valid choice");
            _choice = null;
            _state = "player";
            ApplyChoice(choice.Kind, uid);
            choice.Then?.Invoke(uid);
            choice.Settle?.Invoke();
            CheckEnd();
            return new ActionResult { Ok = true, Events = Flush() };
        }

        // ---- vues en lecture seule ------------------------------------------

        public Snapshot Snapshot()
        {
            var p = _player;
            return new Snapshot
            {
                State = _state,
                Turn = _turn,
                Player = new PlayerView
                {
                    Voice = p.Voice, MaxVoice = p.MaxVoice, Brace = p.Brace, Mute = p.Mute, Extras = _kit.PlayerView(),
                    Beats = _beats, Spent = _spent, Slots = Constants.BeatsPerTurn + _bonusBeats, Lull = _lullNow,
                    AccentNext = _accent,
                },
                Champion = _kit.ChampionView(),
                Choice = ChoiceViewOf(),
                Hand = _hand.Select(CardViewOf).ToList(),
                Piles = new PilesView { Draw = _drawPile.Count, Discard = _discard.Count, Burn = _burned.Count },
                Anthems = _anthems.Select(CardViewOf).ToList(),
                Ally = _ally == null ? null : new AllyView
                {
                    Id = _ally.Card.Id, Name = Cards.ById[_ally.Card.Id].Name, Text = Cards.ById[_ally.Card.Id].Text,
                    Image = Cards.ById[_ally.Card.Id].Image, Voice = _ally.Voice, MaxVoice = _ally.MaxVoice, Taunt = AllyTaunts(),
                },
                Enemies = Alive().Select(EnemyViewOf).ToList(),
            };
        }

        /// <summary>Cartes d'une pile ("draw", "discard", "burn"), triées par nom pour cacher l'ordre de la pioche.</summary>
        public IReadOnlyList<CardView> Pile(string name)
        {
            List<Card> source;
            switch (name)
            {
                case "draw": source = _drawPile; break;
                case "discard": source = _discard; break;
                case "burn": source = _burned; break;
                default: source = new List<Card>(); break;
            }
            return source.Select(CardViewOf).OrderBy(v => v.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        // ---- vues -----------------------------------------------------------

        private CardView CardViewOf(Card card)
        {
            if (!Cards.ById.TryGetValue(card.Id, out var def))
            {
                return new CardView
                {
                    Uid = card.Uid, Id = card.Id, Name = card.Label ?? card.Id, Type = CardType.Trick, Rarity = Rarity.Token, Text = card.Detail ?? "",
                    Playable = false, Reason = "",
                };
            }
            var check = _hand.Contains(card) ? Playable(card) : new Playability { Ok = false, Reason = "" };
            return new CardView
            {
                Uid = card.Uid, Id = card.Id, Name = def.Name, Type = def.Type, Rarity = def.Rarity, Text = def.Text,
                Temp = card.Temp, AllyVoice = def.AllyVoice,
                Cost = def.Unplayable ? (int?)null : _kit.Cost(def, card), BaseCost = def.Cost,
                Playable = check.Ok, Reason = check.Reason ?? "", NeedsTarget = Cards.NeedsTarget(def, _kit.IsLoud()) && !_kit.PicksTarget(card),
            };
        }

        private static bool IsAttack(Enemy e) => e.Intent.Kind == IntentKind.Attack || e.Intent.Kind == IntentKind.AttackBrace;

        private EnemyView EnemyViewOf(Enemy e)
        {
            bool attacking = IsAttack(e);
            int damage = attacking ? AttackValue(e, e.Intent.Amount) : 0;
            string ally = e.Target == "ally" && _ally != null ? Cards.ById[_ally.Card.Id].Name : null;
            bool hidden = _story.IntentHidden(e);
            var shown = hidden ? HiddenIntent : ShownIntent(e);
            return new EnemyView
            {
                Uid = e.Uid, Id = e.Def.Id, Name = e.Def.Name, Image = e.Def.Image, Voice = e.Voice, MaxVoice = e.MaxVoice,
                Brace = e.Brace, Crack = e.Crack, Mute = e.Mute, Cadence = e.Cadence, Muffles = e.Def.Muffles,
                Dismissable = IsDismissable(e),
                Heat = e.Def.Heats ? e.Heat + (_state == "enemy" ? 0 : 1) : 0,
                Phase = e.Def.Phases != null ? e.Def.Phases[e.Phase].Name : null,
                SecondTarget = e.Def.SecondTarget,
                Rule = _story.View(e),
                Extras = _kit.EnemyExtras(e),
                Intent = new IntentView
                {
                    Kind = shown.Kind, Text = hidden ? Enemies.IntentText(HiddenIntent) : IntentLabel(e, e.Intent, damage),
                    Target = attacking && !hidden ? ally : null,
                },
            };
        }

        private static readonly Intent HiddenIntent = Intent.Of(IntentKind.Hidden);

        /// <summary>L'intention telle qu'affichée : un Brace visé sur "les autres" est inactif quand aucun autre ennemi ne reste.</summary>
        private Intent ShownIntent(Enemy e)
        {
            var intent = e.Intent;
            bool aloneBrace = intent.Kind == IntentKind.Brace && intent.To == "others" && Alive().All(x => x == e);
            return aloneBrace ? IdleIntent : intent;
        }

        /// <summary>Vrai quand une attaque annoncée sur l'allié n'a plus d'allié à frapper.</summary>
        private bool AttackIsLost(Enemy e) => IsAttack(e) && e.Target == "ally" && _ally == null;

        private string IntentLabel(Enemy e, Intent intent, int damage)
        {
            if (AttackIsLost(e))
            {
                return Enemies.IntentText(new Intent { Kind = IntentKind.AttackLost, Brace = intent.Brace, Ally = _fallenAllyName });
            }
            string text = Enemies.IntentText(ShownIntent(e), damage);
            return e.Def.WatchCards > 0 ? $"{text} · Watching: {e.Def.WatchCards} cards" : text;
        }

        /// <summary>Fin du tour du joueur : un ennemi qui compte les cartes gagne Cadence si le joueur en a joué trop peu.</summary>
        private void WatchPlayer()
        {
            foreach (var e in Alive().Where(x => x.Def.WatchCards > 0 && _plays.Count < x.Def.WatchCards))
            {
                e.Cadence += e.Def.WatchCadence;
                Emit("cadence", $"{e.Def.Name} saw fewer than {e.Def.WatchCards} cards: Cadence {e.Def.WatchCadence}", D(("enemy", e.Uid)));
            }
        }

        private Playability Playable(Card card)
        {
            var def = Cards.ById[card.Id];
            if (_state == "choosing") return new Playability { Ok = false, Reason = "Choose a card first" };
            if (_state != "player") return new Playability { Ok = false, Reason = "Enemies are acting" };
            if (def.Unplayable) return new Playability { Ok = false, Reason = "Unplayable" };
            if (def.Dismissable && !Alive().Any(IsDismissable)) return new Playability { Ok = false, Reason = NoDismissable };
            int cost = _kit.Cost(def, card);
            if (cost > _beats)
            {
                return new Playability { Ok = false, Reason = $"Needs {cost} Beat{(cost == 1 ? "" : "s")}, you have {_beats}" };
            }
            return new Playability { Ok = true };
        }

        // ---- déroulé du tour -------------------------------------------------

        private void StartTurnInternal()
        {
            _turn += 1;
            _state = "player";
            _player.Brace = 0;
            _plays = new List<PlayRecord>();
            _barEmitted = false;
            _spent = 0;
            _lullNow = _lullNext;
            _lullNext = 0;
            _bonusBeats = _kit.BeatBonus();
            _beats = Constants.BeatsPerTurn - _lullNow + _bonusBeats + _nextBeats;
            _nextBeats = 0;
            Emit("turn", $"Turn {_turn}: {_beats} Beats");
            _story.StartTurn();
            _kit.StartTurn();
            if (CheckEnd()) return;
            int count = Math.Max(0, Constants.HandSize + _accent + _extraDraw + _kit.DrawDelta());
            _accent = 0;
            _extraDraw = 0;
            Draw(count);
            _lastHand = new List<Card>(_hand);
            Emit("draw", $"{_champion.Name} draws {_hand.Count} cards", D(("count", _hand.Count)));
            _kit.AfterDraw();
        }

        private void Draw(int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (_drawPile.Count == 0 && !Reshuffle()) return;
                _hand.Add(_drawPile[0]);
                _drawPile.RemoveAt(0);
            }
        }

        /// <summary>Mélange la défausse derrière la pioche. Faux quand la défausse est vide.</summary>
        private bool Reshuffle()
        {
            if (_discard.Count == 0) return false;
            int shuffled = _discard.Count;
            _drawPile.AddRange(_rng.Shuffle(_discard));
            _discard = new List<Card>();
            Emit("reshuffle", "The discard pile is shuffled into the draw pile", D(("count", shuffled)));
            return true;
        }

        // ---- jouer une carte -------------------------------------------------

        private Enemy ResolveTarget(string targetUid)
        {
            var alive = Alive();
            if (targetUid == null && alive.Count == 1) return alive[0];
            return alive.Find(e => e.Uid == targetUid);
        }

        private void ResolvePlay(Card card, CardDef def, bool wasLoud, Enemy target)
        {
            int cost = _kit.Cost(def, card);
            _beats -= cost;
            _spent += cost;
            _hand = _hand.Where(c => c != card).ToList();
            var record = new PlayRecord
            {
                CardId = card.Id, Cost = cost, Paid = cost, Index = 0, Posture = wasLoud ? "loud" : "quiet", Release = 0, GoLoud = false,
            };
            _plays.Add(record);
            record.Index = _plays.Count;
            Emit("play", $"{_champion.Name} plays {def.Name}", D(
                ("cardId", card.Id), ("posture", record.Posture), ("uid", card.Uid), ("fate", FateOf(def, card))));
            _kit.BeforePlay(def, record, wasLoud, card, target);
            def.Play(BuildFx(record, target, wasLoud, InTurn(), card));
            _kit.AfterPlay(def, record, wasLoud, card, target);
            Action settle = () => Settle(card, def, target);
            if (_choice != null) _choice.Settle = settle;
            else settle();
        }

        /// <summary>Où finit une carte jouée : 'anthem', 'ally', 'burn', 'smash', le sort propre au kit ('machine') ou 'discard'. Une carte Temp brûle.</summary>
        private string FateOf(CardDef def, Card card)
        {
            if (def.Type == CardType.Anthem) return "anthem";
            if (def.Type == CardType.Ally) return "ally";
            if (def.Burn || card.Temp) return "burn";
            if (def.Smash) return "smash";
            return _kit.FateOf(def, card) ?? "discard";
        }

        private void Settle(Card card, CardDef def, Enemy target)
        {
            string fate = FateOf(def, card);
            if (fate == "anthem") _anthems.Add(card);
            else if (fate == "ally") EnterAlly(card, def);
            else if (fate == "smash") Smash(card);
            else if (fate == "burn")
            {
                BurnCard(card);
                Requiem(card);
            }
            else if (!_kit.TakeSettled(card, def, target)) _discard.Add(card);
        }

        private void EnterAlly(Card card, CardDef def)
        {
            bool wasTaunting = AllyTaunts();
            if (_ally != null)
            {
                _discard.Add(_ally.Card);
                Emit("allyLeave", $"{Cards.ById[_ally.Card.Id].Name} leaves the stage");
            }
            _ally = new AllyState { Card = card, Voice = def.AllyVoice ?? 0, MaxVoice = def.AllyVoice ?? 0 };
            _kit.OnAllyChange();
            Emit("allyEnter", $"{def.Name} takes the stage (Voice {def.AllyVoice})", D(("cardId", card.Id)));
            Func<Enemy, bool> retarget = e => !e.TargetDrawn || wasTaunting || AllyTaunts();
            foreach (var e in Alive().Where(x => IsAttack(x) && retarget(x)).ToList()) AssignTarget(e);
        }

        /// <summary>
        /// L'API d'effets d'une carte ou d'un Requiem : les verbes de Combat plus ceux du kit.
        /// `playerCard` est faux pour un Requiem, que Mute ne réduit jamais.
        /// </summary>
        private Fx BuildFx(PlayRecord record, Enemy target, bool loud, bool playerCard, Card card)
        {
            var fx = _kit.MakeFx(record, target, loud, card);
            fx.Bind(new Verbs(this, target, playerCard), loud);
            return fx;
        }

        private sealed class Verbs : IFxVerbs
        {
            private readonly Combat _c;
            private readonly Enemy _target;
            private readonly bool _playerCard;

            public Verbs(Combat combat, Enemy target, bool playerCard)
            {
                _c = combat;
                _target = target;
                _playerCard = playerCard;
            }

            public void Hit(int amount)
            {
                if (_target != null) _c.DamageEnemy(_target, amount, _playerCard);
            }

            public void HitAll(int amount)
            {
                double muffle = _c.MuffleFactor();
                foreach (var e in _c.Alive()) _c.DamageEnemy(e, amount, _playerCard, muffle);
            }

            public void HitRandom(int amount) => _c.HitRandom(amount, _playerCard);
            public void Guard(int amount) => _c.GainBrace(amount);
            public void Draw(int count) => _c.DrawInTurn(count);
            public void DrawNextTurn(int count) => _c._extraDraw += count;
            public void GainBeats(int count) => _c.GainBeats(count);
            public void Crack(int amount, bool all) => _c.ApplyStatus("crack", amount, all ? _c.Alive() : new List<Enemy> { _target });
            public void Mute(int amount, bool all) => _c.ApplyStatus("mute", amount, all ? _c.Alive() : new List<Enemy> { _target });
            public void Discard(Action<string> then) => _c.OpenChoice(ChoiceKinds.Discard, then);
            public void BurnFromHand() => _c.OpenChoice(ChoiceKinds.BurnHand, null);
            public void ReturnBurned() => _c.OpenChoice(ChoiceKinds.ReturnBurned, null);
            public int DiscardHand() => _c.DiscardHand();
            public void SmashFromHand(Action<string> then) => _c.OpenChoice(ChoiceKinds.SmashHand, then);
            public int BurnedCount => _c._burnedCount;
            public int PlayedBefore => Math.Max(0, _c._plays.Count - 1);
        }

        private bool IsDismissable(Enemy e) => !e.Def.Boss && e.Voice <= Constants.DismissMaxVoice;

        /// <summary>L'ennemi quitte le combat vivant ; il compte comme battu pour la fin du combat.</summary>
        private void Dismiss(Enemy e)
        {
            if (e.Dead) return;
            e.Dead = true;
            Emit("dismiss", $"{e.Def.Name} joins the crowd", D(("enemy", e.Uid), ("name", e.Def.Name)));
            RefreshDynamicIntents();
        }

        /// <summary>Dégâts de foule sur un ennemi au hasard, ou sur tous : comme ceux d'un allié, Mute ne les réduit pas et le Brace ennemi les absorbe.</summary>
        private void CrowdHit(int amount, bool all)
        {
            var alive = Alive();
            if (alive.Count == 0) return;
            var targets = all ? alive : new List<Enemy> { _rng.Pick(alive) };
            string names = string.Join(", ", targets.Select(e => e.Def.Name));
            Emit("chant", $"The crowd chants: {amount} damage to {names}", D(("amount", amount), ("targets", targets.Select(e => e.Uid).ToList())));
            double muffle = MuffleFactor();
            foreach (var e in targets) DamageEnemy(e, amount, false, muffle);
        }

        private bool InTurn() => _state == "player" || _state == "choosing";

        /// <summary>
        /// Rejoue l'effet d'une carte : sans coût, hors de `_plays`. Une carte qui demande une cible garde `targetUid`, sinon le premier ennemi vivant.
        /// Faux quand plus aucun ennemi ne vit. Une carte rejouée ne doit pas ouvrir de choix (personne pour répondre) : elle lève une exception.
        /// </summary>
        private bool Replay(Card card, string targetUid, int loops, int slot)
        {
            var alive = Alive();
            if (alive.Count == 0) return false;
            var def = Cards.ById[card.Id];
            bool loud = _kit.IsLoud();
            Enemy target = null;
            if (Cards.NeedsTarget(def, loud)) target = alive.Find(e => e.Uid == targetUid) ?? alive[0];
            Emit("replay", $"{def.Name} replays", D(("cardId", card.Id), ("uid", card.Uid), ("loops", loops), ("slot", slot)));
            def.Play(BuildFx(null, target, loud, InTurn(), card));
            if (_choice != null) throw new InvalidOperationException($"{def.Name} opened a choice while replaying");
            return true;
        }

        /// <summary>Une nouvelle carte (uid x1, x2...) rejoint la main, ou la défausse quand la main compte MaxHand cartes. `temp` vaut vrai par défaut pour un jeton.</summary>
        private (Card Card, bool ToDiscard) AddToHand(string id, bool? temp)
        {
            _createdSeq += 1;
            var card = new Card { Uid = $"x{_createdSeq}", Id = id, Temp = temp ?? Cards.ById[id].Rarity == Rarity.Token };
            string name = Cards.ById[id].Name;
            bool toDiscard = _hand.Count >= Constants.MaxHand;
            if (toDiscard) _discard.Add(card);
            else _hand.Add(card);
            string text = toDiscard ? $"Hand full: {name} goes to the discard pile" : $"{name} joins your hand";
            Emit("created", text, D(("cardId", id), ("uid", card.Uid), ("temp", card.Temp), ("toDiscard", toDiscard)));
            return (card, toDiscard);
        }

        /// <summary>Brûle chaque carte de la main que `matches` accepte ; renvoie combien.</summary>
        private int BurnHand(Func<Card, bool> matches)
        {
            var burning = _hand.Where(matches).ToList();
            _hand = _hand.Where(c => !burning.Contains(c)).ToList();
            foreach (var c in burning)
            {
                BurnCard(c, $"{Cards.ById[c.Id].Name} is burned");
                Requiem(c);
            }
            return burning.Count;
        }

        /// <summary>Une carte revient en main, ou en défausse quand la main est pleine ; renvoie laquelle.</summary>
        private string GiveToHand(Card card)
        {
            if (_hand.Count >= Constants.MaxHand)
            {
                _discard.Add(card);
                return "discard";
            }
            _hand.Add(card);
            return "hand";
        }

        /// <summary>Une carte hors de toute pile brûle pour ce combat, son Requiem compris.</summary>
        private void BurnAway(Card card, string text)
        {
            BurnCard(card, text);
            Requiem(card);
        }

        /// <summary>Une carte de la défausse passe en main ; faux (et elle reste) quand la main est pleine ou que la carte n'y est pas.</summary>
        private bool MoveToHand(Card card)
        {
            if (_hand.Count >= Constants.MaxHand || !_discard.Contains(card)) return false;
            _discard = _discard.Where(c => c != card).ToList();
            _hand.Add(card);
            Emit("fetch", $"{Cards.ById[card.Id].Name} returns to your hand", D(("cardId", card.Id), ("uid", card.Uid)));
            return true;
        }

        /// <summary>La défausse rejoint la pioche et le tout est mélangé.</summary>
        private void ReshuffleAll()
        {
            int count = _discard.Count;
            _drawPile = _rng.Shuffle(_drawPile.Concat(_discard).ToList());
            _discard = new List<Card>();
            Emit("reshuffle", "The discard pile is shuffled into the draw pile", D(("count", count)));
        }

        private int DeckSize() => _runDeckSize - _smashed.Count;

        /// <summary>
        /// Une carte casse. Une carte du deck quitte la run, sauf quand le deck est à SmashFloor : elle brûle seulement.
        /// Toute autre carte (Scrap, copie, Static) brûle. `OnSmash` du kit s'exécute dans tous les cas.
        /// </summary>
        private void Smash(Card card)
        {
            string name = Cards.ById[card.Id].Name;
            bool inDeck = _deckUids.Contains(card.Uid);
            int smashFloor = _kit.SmashFloor;
            bool floor = inDeck && DeckSize() <= smashFloor;
            if (inDeck && !floor) _smashed.Add(card);
            string text = floor ? $"deck at {smashFloor} cards, {name} burns instead" : $"{name} is smashed";
            Emit("smash", text, D(("cardId", card.Id), ("uid", card.Uid), ("floor", floor)));
            BurnCard(card);
            Requiem(card);
            _kit.OnSmash(card);
        }

        /// <summary>Une carte quitte une zone du kit (la Machine) pour la défausse.</summary>
        private void ToDiscard(Card card)
        {
            _discard.Add(card);
            Emit("machineOut", $"{Cards.ById[card.Id].Name} leaves the Machine", D(("cardId", card.Id), ("uid", card.Uid)));
        }

        /// <summary>Hors du tour du joueur (un Requiem déclenché par Seize), les cartes attendent la prochaine pioche.</summary>
        private void DrawInTurn(int n)
        {
            if (InTurn()) Draw(n);
            else _extraDraw += n;
        }

        private void GainBeats(int n)
        {
            if (InTurn()) _beats += n;
            else _nextBeats += n;
        }

        private void HitRandom(int n, bool playerCard)
        {
            var alive = Alive();
            if (alive.Count > 0) DamageEnemy(_rng.Pick(alive), n, playerCard);
        }

        // ---- défausse, brûlure, Requiem, choix -------------------------------

        /// <summary>Une carte quitte la main par un effet Discard : compteurs et anthems réagissent, puis son Requiem.</summary>
        private void DiscardCard(Card card)
        {
            _hand = _hand.Where(c => c != card).ToList();
            _discard.Add(card);
            Emit("discard", $"{_champion.Name} discards {Cards.ById[card.Id].Name}", D(("cardId", card.Id), ("uid", card.Uid)));
            _kit.OnDiscard(card);
            Requiem(card);
        }

        /// <summary>La main quitte le tour : les cartes gardées restent, un kit qui balaie défausse le reste avec ses Requiems, sinon défausse simple.</summary>
        private void ClearHand()
        {
            if (_kit.SweepsHand())
            {
                _state = "bar";
                DiscardHand();
                return;
            }
            var kept = _hand.Where(_kit.KeepsInHand).ToList();
            _discard.AddRange(_hand.Where(c => !kept.Contains(c)));
            _hand = kept;
        }

        private int DiscardHand()
        {
            var cards = _hand;
            _hand = new List<Card>();
            foreach (var card in cards)
            {
                _discard.Add(card);
                Emit("discard", $"{_champion.Name} discards {Cards.ById[card.Id].Name}", D(("cardId", card.Id), ("uid", card.Uid)));
                _kit.OnDiscard(card);
                Requiem(card);
            }
            return cards.Count;
        }

        /// <summary>La carte est déjà sortie de sa zone ; elle rejoint la pile des brûlées et le compteur. `text` seulement quand l'appelant ne journalise rien lui-même.</summary>
        private void BurnCard(Card card, string text = null)
        {
            _burned.Add(card);
            _burnedCount += 1;
            Emit("burn", text, D(("cardId", card.Id), ("uid", card.Uid)));
            _kit.OnBurn(card);
        }

        private void Requiem(Card card)
        {
            var def = Cards.ById[card.Id];
            if (def.Requiem == null) return;
            int times = _kit.RequiemTimes();
            for (int i = 0; i < times; i++)
            {
                Emit("requiem", $"Requiem: {def.Name}", D(("cardId", card.Id), ("uid", card.Uid)));
                _kit.OnRequiem(card);
                def.Requiem(BuildFx(null, null, false, false, null));
            }
        }

        /// <summary>Les cartes qu'un choix propose ; la pioche est listée par nom pour cacher son ordre.</summary>
        private List<Card> ChoiceCards(string kind)
        {
            if (kind == ChoiceKinds.ReturnBurned) return _burned;
            if (kind == ChoiceKinds.DrawTop)
            {
                if (_drawPile.Count < DrawTopCount) Reshuffle();
                return _drawPile.Take(DrawTopCount).ToList();
            }
            if (kind == ChoiceKinds.DrawPile)
            {
                if (_drawPile.Count == 0) Reshuffle();
                return _drawPile.OrderBy(c => Cards.ById[c.Id].Name, StringComparer.OrdinalIgnoreCase).ToList();
            }
            return _hand;
        }

        /// <summary>
        /// Ouvre un choix, ou l'esquive quand il n'y a rien à choisir ; `then(uid)` s'exécute une fois réglé (sans uid si esquivé).
        /// `cards` remplace la source par défaut (une zone du kit comme la Machine).
        /// </summary>
        private void OpenChoice(string kind, Action<string> then, List<Card> cards = null)
        {
            var list = cards ?? ChoiceCards(kind);
            var options = list.Select(c => c.Uid).ToList();
            if (options.Count == 0)
            {
                Emit("choiceSkipped", $"{ChoicePrompts[kind]}: no card to pick", D(("kind", kind)));
                then?.Invoke(null);
                return;
            }
            _choice = new ChoiceState { Kind = kind, Prompt = ChoicePrompts[kind], Options = options, Cards = list, Then = then };
            _state = "choosing";
            Emit("choice", ChoicePrompts[kind], D(("kind", kind), ("options", options)));
        }

        private ChoiceView ChoiceViewOf()
        {
            if (_state != "choosing") return null;
            return new ChoiceView
            {
                Kind = _choice.Kind, Prompt = _choice.Prompt, Options = new List<string>(_choice.Options),
                Cards = _choice.Cards.Select(CardViewOf).ToList(),
            };
        }

        private void ApplyChoice(string kind, string uid)
        {
            if (kind == ChoiceKinds.ReturnBurned)
            {
                ReturnBurnedCard(_burned.Find(c => c.Uid == uid));
                return;
            }
            if (kind == ChoiceKinds.Machine || kind == ChoiceKinds.Remix || kind == ChoiceKinds.Rack) return;
            if (kind == ChoiceKinds.DrawTop || kind == ChoiceKinds.DrawPile)
            {
                TakeFromDrawPile(kind, uid);
                return;
            }
            var card = _hand.Find(c => c.Uid == uid);
            if (kind == ChoiceKinds.Discard)
            {
                DiscardCard(card);
            }
            else if (kind == ChoiceKinds.SmashHand)
            {
                _hand = _hand.Where(c => c != card).ToList();
                Smash(card);
            }
            else
            {
                _hand = _hand.Where(c => c != card).ToList();
                BurnCard(card, $"{Cards.ById[card.Id].Name} is burned");
                Requiem(card);
            }
        }

        /// <summary>drawTop : la carte passe en main ; drawPile : elle retourne sur le dessus. Le reste de la pile garde son ordre.</summary>
        private void TakeFromDrawPile(string kind, string uid)
        {
            var card = _drawPile.Find(c => c.Uid == uid);
            _drawPile = _drawPile.Where(c => c != card).ToList();
            string name = Cards.ById[card.Id].Name;
            if (kind == ChoiceKinds.DrawTop)
            {
                _hand.Add(card);
                Emit("draw", $"{_champion.Name} puts {name} in hand", D(("count", 1), ("cardId", card.Id), ("uid", card.Uid)));
            }
            else
            {
                _drawPile.Insert(0, card);
                Emit("topdeck", $"{name} goes on top of the draw pile", D(("cardId", card.Id), ("uid", card.Uid)));
            }
        }

        private void ReturnBurnedCard(Card card)
        {
            _burned = _burned.Where(c => c != card).ToList();
            _hand.Add(card);
            Emit("return", $"{Cards.ById[card.Id].Name} returns to the hand", D(("cardId", card.Id), ("uid", card.Uid)));
            _kit.OnReturn(card);
        }

        private void GainBrace(int n)
        {
            _player.Brace += n;
            Emit("brace", $"{_champion.Name} gains {n} Brace");
        }

        private void ApplyStatus(string kind, int amount, List<Enemy> targets)
        {
            foreach (var e in targets.Where(t => t != null).ToList())
            {
                if (kind == "crack") e.Crack += amount;
                else e.Mute += amount;
                Emit("status", $"{e.Def.Name} gets {(kind == "crack" ? "Crack" : "Mute")} {amount}");
            }
        }

        // ---- dégâts ----------------------------------------------------------

        /// <summary>MuffleFactor tant qu'un Muffler tient debout, sinon 1. Un effet de zone le lit une fois et le passe à chaque Strike.</summary>
        private double MuffleFactor()
        {
            return _enemies.Any(x => x.Def.Muffles && !x.Dead && x.Voice > 0) ? Constants.MuffleFactor : 1;
        }

        /// <summary>
        /// Crack sur la cible, Mute sur le joueur et un Muffler vivant modulent les dégâts ; un seul arrondi vers le bas à la fin.
        /// Mute ne touche que les cartes du joueur (`playerCard`) ; alliés, anthems et tout Requiem frappent plein pot.
        /// </summary>
        private (int Amount, int Absorbed) Strike(Enemy e, int baseDamage, bool playerCard, double muffle)
        {
            var (amount, absorbed, _) = StrikeCapped(e, baseDamage, playerCard, muffle, int.MaxValue);
            return (amount, absorbed);
        }

        /// <summary>Comme Strike ; `ceiling` (le Limiter) plafonne les dégâts après les modificateurs et avant le Brace.</summary>
        private (int Amount, int Absorbed, bool Capped) StrikeCapped(Enemy e, int baseDamage, bool playerCard, double muffle, int ceiling)
        {
            int raw = baseDamage > 0 ? baseDamage + _kit.DamageBonus(e, playerCard) : baseDamage;
            double crack = e.Crack > 0 ? Constants.CrackFactor : 1;
            double mute = playerCard && _player.Mute > 0 ? Constants.MuteFactor : 1;
            int full = (int)Math.Floor(raw * crack * mute * muffle);
            int amount = Math.Min(full, ceiling);
            int absorbed = Math.Min(e.Brace, amount);
            e.Brace -= absorbed;
            e.Voice -= amount - absorbed;
            return (amount, absorbed, full > amount);
        }

        private void DamageEnemy(Enemy e, int baseDamage, bool playerCard, double? muffle = null)
        {
            if (e.Dead) return;
            var (amount, absorbed) = Strike(e, baseDamage, playerCard, muffle ?? MuffleFactor());
            string note = absorbed > 0 ? $" ({absorbed} absorbed by Brace)" : "";
            Emit("damage", $"{e.Def.Name} takes {amount} damage{note}", D(("target", e.Uid), ("amount", amount), ("absorbed", absorbed)));
            SettleEnemy(e);
        }

        private void SettleEnemy(Enemy e)
        {
            if (e.Dead) return;
            if (e.Voice <= 0) EnemyDown(e);
            else
            {
                CheckEviction(e);
                CheckPhase(e);
            }
        }

        /// <summary>Un boss à phases change d'intention dès que sa Voice passe sous le seuil d'une phase.</summary>
        private void CheckPhase(Enemy e)
        {
            if (e.Def.Phases == null || Enemies.PhaseOf(e.Def, e.Voice) == e.Phase) return;
            e.Phase = Enemies.PhaseOf(e.Def, e.Voice);
            e.Cursor = 0;
            e.Planned -= 1;
            PlanIntent(e);
            Emit("phase", $"{e.Def.Name}: {e.Def.Phases[e.Phase].Name}", D(("enemy", e.Uid), ("phase", e.Phase)));
        }

        private void EnemyDown(Enemy e)
        {
            e.Dead = true;
            e.Voice = 0;
            Emit("enemyDown", $"{e.Def.Name} falls", D(("target", e.Uid)));
            _story.OnDown(e);
            if (e.Def.Unison)
            {
                var mates = Alive().Where(x => x.Def.Unison).ToList();
                if (mates.Count == 1)
                {
                    mates[0].Cadence += Enemies.SpokespeopleCadence;
                    Emit("cadence", $"{mates[0].Def.Name} speaks alone: Cadence {Enemies.SpokespeopleCadence}", D(("enemy", mates[0].Uid)));
                }
            }
            RefreshDynamicIntents();
        }

        private void CheckEviction(Enemy e)
        {
            int limit = e.Def.EvictionBelow;
            if (limit == 0 || e.EvictionDone || e.Voice >= limit) return;
            e.EvictionDone = true;
            e.Cursor = (e.Cursor - 1 + e.Def.Loop.Count) % e.Def.Loop.Count;
            e.Intent = Enemies.EvictionIntent;
            e.Target = "player";
            e.TargetDrawn = false;
            Emit("intent", $"{e.Def.Name} changes plan: Eviction Notice");
        }

        private int AttackValue(Enemy e, int baseDamage)
        {
            int heat = e.Def.Heats ? e.Heat + (_state == "enemy" ? 0 : 1) : 0;
            int value = (int)Math.Floor((baseDamage + e.Cadence + heat) * (e.Mute > 0 ? Constants.MuteFactor : 1));
            if (e.Def.Unison && Alive().Count(x => x.Def.Unison) >= 2) value *= 2;
            return Math.Max(0, _kit.EnemyHit(e, value));
        }

        private void HealPlayer(int amount)
        {
            int healed = Math.Min(amount, _player.MaxVoice - _player.Voice);
            _player.Voice += healed;
            Emit("heal", $"{_champion.Name} recovers {healed} Voice", D(("amount", healed)));
        }

        private void LoseVoice(int amount)
        {
            _player.Voice = Math.Max(0, _player.Voice - amount);
            Emit("selfDamage", $"{_champion.Name} loses {amount} Voice", D(("amount", amount)));
        }

        /// <summary>Coup ordinaire sur le champion hors d'une attaque ennemie (Brace d'abord) ; prévient le kit de la Voice perdue.</summary>
        private void HitPlayerFor(int amount)
        {
            int before = _player.Voice;
            int absorbed = HitPlayer(amount);
            string note = absorbed > 0 ? $" ({absorbed} absorbed by Brace)" : "";
            Emit("selfHit", $"{_champion.Name} takes {amount} damage{note}", D(("amount", amount), ("absorbed", absorbed)));
            int lost = before - _player.Voice;
            if (lost > 0) _kit.OnVoiceLost(lost);
        }

        private int HitPlayer(int amount)
        {
            var p = _player;
            int absorbed = Math.Min(p.Brace, amount);
            p.Brace -= absorbed;
            p.Voice = Math.Max(0, p.Voice - (amount - absorbed));
            return absorbed;
        }

        // ---- ennemis ---------------------------------------------------------

        private List<Enemy> Alive() => _enemies.Where(e => !e.Dead).ToList();

        private Enemy Spawn(string id, int? voiceOverride)
        {
            var def = Enemies.ById[id];
            int voice = voiceOverride ?? def.Voice;
            _enemySeq += 1;
            var enemy = new Enemy { Uid = $"e{_enemySeq}", Def = def, Voice = voice, MaxVoice = voice };
            if (def.Phases != null) enemy.Phase = Enemies.PhaseOf(def, voice);
            _enemies.Add(enemy);
            _totalMaxVoice += voice;
            return enemy;
        }

        private bool WantsWhistle(Enemy e)
        {
            bool alone = Alive().All(other => other == e);
            return e.Def.CallsAllies && alone && _summons < Constants.WhistleMaxCalls;
        }

        private void PlanIntent(Enemy e)
        {
            e.Planned += 1;
            if (WantsWhistle(e))
            {
                e.Intent = Enemies.WhistleIntent;
            }
            else if (e.Def.SlagEvery > 0 && e.Planned % e.Def.SlagEvery == 0)
            {
                e.Intent = Enemies.SlagIntent;
            }
            else if (e.Def.Phases != null)
            {
                var loop = e.Def.Phases[e.Phase].Loop;
                e.Intent = loop[e.Cursor % loop.Count];
                e.Cursor += 1;
            }
            else
            {
                e.Intent = e.Def.Loop[e.Cursor];
                e.Cursor = (e.Cursor + 1) % e.Def.Loop.Count;
            }
            AssignTarget(e);
        }

        private void AssignTarget(Enemy e)
        {
            bool attacking = IsAttack(e);
            e.TargetDrawn = attacking && _ally != null;
            e.Target = e.TargetDrawn && (AllyTaunts() || _rng.Int(Constants.AllyTargetOneIn) == 0) ? "ally" : "player";
        }

        private bool AllyTaunts() => _ally != null && Cards.ById[_ally.Card.Id].Taunt;

        private void RefreshDynamicIntents()
        {
            foreach (var e in Alive().Where(x => x.Def.CallsAllies).ToList())
            {
                var wants = WantsWhistle(e) ? Enemies.WhistleIntent : e.Def.Loop[0];
                if (e.Intent.Kind != wants.Kind)
                {
                    e.Intent = wants;
                    AssignTarget(e);
                }
            }
        }

        /// <summary>L'ennemi agit une fois, puis une fois de plus pour chaque action que le kit et le boss d'histoire lui accordent.</summary>
        private void ActEnemy(Enemy e)
        {
            ActOnce(e);
            if (e.Dead || e.Def.SecondTarget || _state != "enemy") return;
            int extra = _kit.ExtraActions(e) + _story.ExtraActions(e);
            for (int i = 0; i < extra && !e.Dead && _state == "enemy"; i++) ActOnce(e);
        }

        private void ActOnce(Enemy e)
        {
            if (e.Def.SecondTarget || _kit.BeforeEnemyAct(e)) return;
            var intent = e.Intent;
            string label = IntentLabel(e, intent, AttackValue(e, intent.Amount));
            string shownKind = ShownIntent(e).Kind;
            _story.BeforeAct(e);
            Perform(e, intent);
            if (e.Dead) return;
            e.Crack = Math.Max(0, e.Crack - 1);
            e.Mute = Math.Max(0, e.Mute - 1);
            double covered = 1 - (double)Alive().Sum(x => x.Voice) / _totalMaxVoice;
            _onTrack(new TrackEvent { Kind = "city", Sound = e.Def.Sound, Coverage = covered });
            Emit("enemyAct", $"{e.Def.Name}: {label}", D(("enemy", e.Uid), ("sound", e.Def.Sound), ("kind", shownKind), ("coverage", covered)));
            PlanIntent(e);
        }

        private void Perform(Enemy e, Intent intent)
        {
            if (intent.Also != null) Perform(e, intent.Also);
            switch (intent.Kind)
            {
                case IntentKind.Attack: EnemyAttacks(e, intent.Amount, intent.Times); break;
                case IntentKind.AttackBrace:
                    EnemyAttacks(e, intent.Amount, 1);
                    e.Brace += intent.Brace;
                    break;
                case IntentKind.TotalLull:
                case IntentKind.Lull: _lullNext = Math.Min(Constants.LullMaxPerTurn, _lullNext + intent.Amount); break;
                case IntentKind.Sweep: _player.Brace = 0; break;
                case IntentKind.Cadence: Cadence(e, intent); break;
                case IntentKind.Brace: BraceEnemies(e, intent); break;
                case IntentKind.Static: AddStatic(e, intent.Amount, "static"); break;
                case IntentKind.Slag: AddStatic(e, intent.Amount, "static"); break;
                case IntentKind.Mute: MuteChampion(e, intent.Amount); break;
                case IntentKind.Whistle: CallRecruit(e); break;
                case IntentKind.Seize: Seize(); break;
                case IntentKind.Eviction: AddStatic(e, Constants.EvictionStaticCount, "eviction"); break;
            }
        }

        /// <summary>Une attaque annoncée sur l'allié est perdue entièrement une fois l'allié tombé, avant ou pendant ses coups ; elle ne se retourne jamais contre le champion.</summary>
        private void EnemyAttacks(Enemy e, int baseDamage, int times)
        {
            if (AttackIsLost(e))
            {
                // Pas de texte : la ligne enemyAct qui suit nomme déjà l'attaque perdue dans le journal.
                Emit("attackLost", "", D(("enemy", e.Uid), ("ally", _fallenAllyName)));
                return;
            }
            int sent = 0;
            for (int i = 0; i < times && _player.Voice > 0; i++)
            {
                if (e.Target == "ally" && _ally == null) break;
                EnemyAttack(e, baseDamage);
                sent += 1;
            }
            if (sent > 0) _kit.OnEnemyAttack();
        }

        private void EnemyAttack(Enemy e, int baseDamage)
        {
            int amount = AttackValue(e, baseDamage);
            if (e.Target == "ally" && _ally != null)
            {
                HitAlly(e, amount);
                return;
            }
            int before = _player.Voice;
            int absorbed = HitPlayer(amount);
            string note = absorbed > 0 ? $" ({absorbed} absorbed by Brace)" : "";
            Emit("hit", $"{e.Def.Name} hits {_champion.Name} for {amount}{note}", D(("amount", amount), ("absorbed", absorbed)));
            int lost = before - _player.Voice;
            if (lost > 0) _kit.OnVoiceLost(lost);
        }

        private void HitAlly(Enemy e, int amount)
        {
            string name = Cards.ById[_ally.Card.Id].Name;
            _ally.Voice -= amount;
            Emit("hit", $"{e.Def.Name} hits {name} for {amount}", D(("amount", amount), ("ally", true)));
            if (_ally.Voice > 0) return;
            _discard.Add(_ally.Card);
            _fallenAllyName = name;
            _ally = null;
            Emit("allyDown", $"{name} is down and returns to the discard pile");
            _kit.OnAllyChange();
        }

        private void CallRecruit(Enemy e)
        {
            _summons += 1;
            var recruit = Spawn(e.Def.CallId, null);
            PlanIntent(recruit);
            Emit("summon", $"{e.Def.Name} calls a {recruit.Def.Name}");
        }

        private void Seize()
        {
            var pool = _lastHand.Where(c => _discard.Contains(c) && !SeizeSpared.Contains(Cards.ById[c.Id].Type)).ToList();
            if (pool.Count == 0)
            {
                Emit("seize", "Seize finds nothing to burn");
                return;
            }
            var card = _rng.Pick(pool);
            _discard = _discard.Where(c => c != card).ToList();
            Emit("seize", $"Seize: {Cards.ById[card.Id].Name} is burned for this fight", D(("cardId", card.Id)));
            BurnCard(card);
            Requiem(card);
        }

        /// <summary>Ajoute `count` Static à la défausse ; `type` est le type d'événement ('eviction' garde sa formulation).</summary>
        private void AddStatic(Enemy e, int count, string type)
        {
            for (int i = 0; i < count; i++)
            {
                _staticSeq += 1;
                _discard.Add(new Card { Uid = $"s{_staticSeq}", Id = "static" });
            }
            string label = type == "eviction" ? "Eviction Notice" : e.Def.Name;
            Emit(type, $"{label}: {count} Static join your discard pile", D(("enemy", e.Uid), ("count", count)));
        }

        private void Cadence(Enemy e, Intent intent)
        {
            var targets = intent.All ? Alive() : new List<Enemy> { e };
            foreach (var x in targets) x.Cadence += intent.Amount;
            if (intent.All) Emit("cadence", $"{e.Def.Name} gives Cadence {intent.Amount} to all enemies", D(("enemy", e.Uid)));
        }

        /// <summary>Brace pour `self`, `all` les ennemis vivants (le donneur compris) ou `others` (le donneur exclu).</summary>
        private void BraceEnemies(Enemy e, Intent intent)
        {
            var alive = Alive();
            string to = intent.To ?? "self";
            List<Enemy> targets;
            switch (to)
            {
                case "all": targets = alive; break;
                case "others": targets = alive.Where(x => x != e).ToList(); break;
                default: targets = new List<Enemy> { e }; break;
            }
            if (targets.Count == 0) return;
            foreach (var x in targets) x.Brace += intent.Amount;
            string who = to == "all" ? "all enemies" : to == "others" ? "the others" : "itself";
            Emit("enemyBrace", $"{e.Def.Name} gives {intent.Amount} Brace to {who}",
                D(("enemy", e.Uid), ("amount", intent.Amount), ("targets", targets.Select(x => x.Uid).ToList())));
        }

        private void MuteChampion(Enemy e, int amount)
        {
            _player.Mute += amount;
            Emit("status", $"{e.Def.Name} gives {_champion.Name} Mute {amount}");
        }

        // ---- fin du combat et mesure -----------------------------------------

        private Bar MakeBar(bool fullBar)
        {
            return BarBuilder.Build(
                _plays,
                Constants.BeatsPerTurn + _bonusBeats - _lullNow,
                _lullNow,
                _ally?.Card.Id,
                FeedbackOf(_kit.PlayerView()),
                fullBar);
        }

        private static int? FeedbackOf(Dictionary<string, object> view)
        {
            return view.TryGetValue("feedback", out var value) ? (int?)Convert.ToInt32(value) : null;
        }

        private bool CheckEnd()
        {
            if (_state == "won" || _state == "lost") return true;
            if (Alive().Count == 0)
            {
                _state = "won";
                Bar bar = _plays.Count > 0 && !_barEmitted ? MakeBar(false) : null;
                if (bar != null) _onTrack(new TrackEvent { Kind = "bar", Bar = bar });
                _onTrack(new TrackEvent { Kind = "cut" });
                Emit("victory", "Victory: the city falls silent, then loud", D(("bar", bar)));
                return true;
            }
            if (_player.Voice <= 0 && _lives > 0)
            {
                Revive();
                return false;
            }
            if (_player.Voice <= 0)
            {
                _state = "lost";
                Emit("defeat", $"{_champion.Name} is out of Voice");
                return true;
            }
            return false;
        }

        /// <summary>Une vie relève le champion là où il est tombé : un quart de sa Voice max (ReviveShare), sans Brace.</summary>
        private void Revive()
        {
            _lives -= 1;
            _player.Voice = (int)Math.Ceiling(_player.MaxVoice * Constants.ReviveShare);
            _player.Brace = 0;
            Emit("revive", $"{_champion.Name} gets back up with {_player.Voice} Voice", D(("lives", _lives)));
        }

        private void Emit(string type, string text, Dictionary<string, object> data = null)
        {
            _events.Add(new GameEvent { Type = type, Text = string.IsNullOrEmpty(text) ? null : text, Data = data ?? new Dictionary<string, object>() });
        }

        private List<GameEvent> Flush()
        {
            var events = _events;
            _events = new List<GameEvent>();
            return events;
        }
    }
}
