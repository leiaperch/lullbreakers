using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    public static class RunStage
    {
        public const string Combat = "combat";
        public const string Reward = "reward";
        public const string Shop = "shop";
        public const string Campfire = "campfire";
        /// <summary>Scène BD d'une run d'histoire (deux réponses, un effet chacune).</summary>
        public const string Scene = "scene";
        public const string End = "end";
    }

    /// <summary>Une carte du deck de la run, avec son identifiant propre.</summary>
    public sealed class DeckEntry
    {
        public string Uid;
        public string Id;
        public string Name;
    }

    public sealed class RunOptions
    {
        public uint Seed;
        public string Champion = "rasp";
        /// <summary>Remplace le deck de départ du champion.</summary>
        public IReadOnlyList<string> Deck;
        /// <summary>Null prend la Voice du champion (<see cref="Constants.VoiceOf"/>).</summary>
        public int? StartVoice;
        /// <summary>FightCount listes d'ids d'ennemis qui remplacent le tirage.</summary>
        public IReadOnlyList<IReadOnlyList<string>> Encounters;
        /// <summary>Relèvements restants pour toute la run, reportés d'un combat à l'autre.</summary>
        public int Lives;
        /// <summary>La run d'histoire : 4 combats, 2 scènes BD, le boss d'histoire du champion à la fin.</summary>
        public bool Story;
        /// <summary>La carte d'histoire du champion peut sortir en récompense et à l'étal.</summary>
        public bool StoryCard;
        /// <summary>La règle de défi du champion s'applique à chaque combat, récompense et étal ; refusé avec l'histoire.</summary>
        public bool Challenge;
        /// <summary>La règle du second défi du champion (Challenge2Rules) s'applique ; refusé avec l'histoire et le premier défi.</summary>
        public bool Challenge2;
    }

    /// <summary>Une carte à l'étal de Hock.</summary>
    public sealed class HockItem
    {
        public string Id;
        public int Price;
        public bool Ally;
        public bool Sold;
    }

    /// <summary>
    /// La run de trois combats : deck, Voix reportée d'un combat à l'autre, récompenses, feu de camp, piste enregistrée.
    /// Étapes : combat, reward, campfire, end. Les combats sont tirés de `Enemies.EncounterPools` à la construction.
    /// </summary>
    public sealed class Run
    {
        public const int FightCount = 3;
        /// <summary>Appliqué à la graine : le tirage des rencontres laisse intact celui des récompenses.</summary>
        public const uint EncounterSalt = 0x5eed51;
        /// <summary>Appliqué à la graine : l'étal de Hock laisse intacts les tirages de combats et de récompenses.</summary>
        public const uint ShopSalt = 0x40c4b7;

        private struct Step
        {
            public string Kind;
            public int? Fight;
            public int? Scene;
            /// <summary>Récompense offerte par le choix « card » d'une scène.</summary>
            public bool Bonus;
        }

        private static readonly Step[] Plan =
        {
            new Step { Kind = RunStage.Combat, Fight = 0 },
            new Step { Kind = RunStage.Reward },
            new Step { Kind = RunStage.Combat, Fight = 1 },
            new Step { Kind = RunStage.Reward },
            new Step { Kind = RunStage.Shop },
            new Step { Kind = RunStage.Campfire },
            new Step { Kind = RunStage.Combat, Fight = 2 },
            new Step { Kind = RunStage.End },
        };

        private static readonly Step[] StoryPlan =
        {
            new Step { Kind = RunStage.Combat, Fight = 0 },
            new Step { Kind = RunStage.Reward },
            new Step { Kind = RunStage.Scene, Scene = 1 },
            new Step { Kind = RunStage.Reward, Bonus = true },
            new Step { Kind = RunStage.Combat, Fight = 1 },
            new Step { Kind = RunStage.Reward },
            new Step { Kind = RunStage.Shop },
            new Step { Kind = RunStage.Combat, Fight = 2 },
            new Step { Kind = RunStage.Reward },
            new Step { Kind = RunStage.Scene, Scene = 2 },
            new Step { Kind = RunStage.Reward, Bonus = true },
            new Step { Kind = RunStage.Combat, Fight = 3 },
            new Step { Kind = RunStage.End },
        };

        private readonly Step[] _plan;
        private readonly bool _story;
        private readonly bool _storyCard;
        private readonly bool _challenge;
        private readonly bool _challenge2;
        private int _carriedFeedback;
        private int _rewardRound = 1;
        private int _played;
        private readonly uint _seed;
        private readonly ChampionDef _champion;
        private readonly Rng _rng;
        private readonly List<string[]> _encounters;
        private List<DeckEntry> _deck;
        private int _deckSeq;
        private readonly List<string> _smashedIds = new List<string>();
        private int _voice;
        private int _maxVoice;
        private int _index;
        private Combat _combat;
        private List<string> _rewards = new List<string>();
        private readonly List<TrackEvent> _track = new List<TrackEvent>();
        private string _result;
        private bool _campfireDone;
        private int _gold = Constants.StartGold;
        private int _lives;
        private List<HockItem> _stock = new List<HockItem>();
        private bool _pieceSold;

        public Run(RunOptions options)
        {
            _champion = Cards.ChampionOf(options.Champion);
            _story = options.Story;
            _storyCard = options.StoryCard;
            if (options.Story && options.Challenge) throw new ArgumentException("a run is either a story run or a challenge run");
            if (options.Challenge2 && (options.Story || options.Challenge)) throw new ArgumentException("the second challenge runs alone");
            _challenge = options.Challenge;
            _challenge2 = options.Challenge2;
            _plan = _story ? StoryPlan : Plan;
            _seed = options.Seed;
            _maxVoice = Constants.VoiceOf(_champion.Id);
            _voice = options.StartVoice ?? _maxVoice;
            _lives = options.Lives;
            _rng = new Rng(_seed);
            var encounterRng = new Rng(_seed ^ EncounterSalt);
            int fightCount = _story ? StoryConstants.FightCount : FightCount;
            if (options.Encounters != null) CheckEncounters(options.Encounters, fightCount);
            _encounters = options.Encounters != null
                ? options.Encounters.Select(ids => ids.ToArray()).ToList()
                : DrawEncounters(encounterRng);
            var starting = options.Deck ?? _champion.StarterDeck;
            if (_challenge2) starting = Challenge2Rules.Pool(_champion.Id, starting);
            _deck = starting.Select(Entry).ToList();
            EnterStage();
        }

        public uint Seed => _seed;
        public string Champion => _champion.Id;
        public string Stage => _plan[_index].Kind;
        public bool Story => _story;
        public bool Challenge => _challenge;
        /// <summary>Run du second défi : les règles de Challenge2Rules s'appliquent à ce champion.</summary>
        public bool Challenge2 => _challenge2;
        /// <summary>Tour de récompense en cours, à partir de 1 ; le défi de Bodge en compte ChallengeRules.BodgeRewardRounds d'affilée.</summary>
        public int RewardRound => _rewardRound;
        public int RewardRounds => _challenge && _champion.Id == "bodge" ? ChallengeRules.BodgeRewardRounds : 1;
        /// <summary>Combats entamés jusqu'ici.</summary>
        public int FightsPlayed => _played;

        /// <summary>Score du défi une fois la run finie : victoire avec la Voice restante, défaite au quartier atteint (combat f = fin du quartier f + 1) ; null sinon.</summary>
        public ChallengeScore ChallengeScoreOf()
        {
            if (!(_challenge || _challenge2) || Stage != RunStage.End) return null;
            if (_result == "victory") return ChallengeScore.Win(_voice);
            return ChallengeScore.Defeat(Math.Max(1, Math.Min(_played, ChallengeScore.Districts)), ChallengeScore.BossNode);
        }
        /// <summary>1 ou 2 pendant une scène d'histoire, sinon null.</summary>
        public int? Scene => _plan[_index].Scene;
        public IReadOnlyList<string[]> Encounters => _encounters.Select(ids => ids.ToArray()).ToList();
        public int? Fight => _plan[_index].Fight;
        public Combat Combat => _combat;
        public int Voice => _voice;
        public int MaxVoice => _maxVoice;
        public string Result => _result;
        public IReadOnlyList<string> Rewards => _rewards;
        public IReadOnlyList<DeckEntry> Deck => _deck.Select(c => new DeckEntry { Uid = c.Uid, Id = c.Id, Name = Cards.ById[c.Id].Name }).ToList();
        /// <summary>Ids des cartes cassées dans les combats gagnés, dans l'ordre ; ces cartes sont hors du deck.</summary>
        public IReadOnlyList<string> SmashedIds => _smashedIds.ToList();
        public IReadOnlyList<TrackEvent> Track => _track;
        public bool CampfireDone => _campfireDone;
        public int Gold => _gold;
        public int Lives => _lives;
        public bool PieceSold => _pieceSold;
        /// <summary>Vrai quand le deck est au plancher : Hock ne reprend plus de carte.</summary>
        public bool PieceFloor => _deck.Count <= Constants.ShopPieceMinDeck;
        public int PiecePrice => Constants.ShopPiecePrice;
        public IReadOnlyList<HockItem> ShopStock => _stock.Select(s => new HockItem { Id = s.Id, Price = s.Price, Ally = s.Ally, Sold = s.Sold }).ToList();
        public int BarCount => _track.Count(item => item.Kind == "bar");

        /// <summary>À appeler une fois le combat gagné ou perdu : reporte la Voix et passe à l'étape suivante.</summary>
        public bool FinishCombat()
        {
            if (Stage != RunStage.Combat || _combat.Result == null) return false;
            _voice = _combat.Voice;
            _lives = _combat.LivesLeft;
            if (_combat.Result == "lost") Finish("defeat");
            else
            {
                RemoveSmashed(_combat.Smashed);
                CarryOver();
                _gold += Constants.GoldPerFight;
                Advance();
            }
            return true;
        }

        public bool PickReward(string cardId)
        {
            if (Stage != RunStage.Reward) return false;
            if (cardId != null)
            {
                if (!_rewards.Contains(cardId)) return false;
                _deck.Add(Entry(cardId));
            }
            if (_rewardRound < RewardRounds) { _rewardRound += 1; _rewards = DrawRewards(); }
            else Advance();
            return true;
        }

        /// <summary>Ce qu'une run d'histoire gagnée débloque (l'affiche du champion et sa carte d'histoire) ; null sinon.</summary>
        public (string Poster, string StoryCard)? StoryRewards() =>
            _story && Stage == RunStage.End && _result == "victory" ? (_champion.Id, StoryConstants.CardIds[_champion.Id]) : ((string, string)?)null;

        /// <summary>Applique le choix d'une scène (un des SceneEffects) et passe à la suite ; faux, sans rien changer, pour tout autre effet.</summary>
        public bool ChooseScene(string effect)
        {
            if (Stage != RunStage.Scene || !StoryConstants.SceneEffects.Contains(effect)) return false;
            if (effect == "card") Advance();
            else
            {
                ApplySceneEffect(effect);
                _index += 1;
                Advance();
            }
            return true;
        }

        private void ApplySceneEffect(string effect)
        {
            if (effect == "rare") AddSceneRare();
            else if (effect == "heal") _voice = Math.Min(_maxVoice, _voice + (int)Math.Ceiling(_maxVoice * StoryConstants.HealPercent / 100.0));
            else if (effect == "gold") _gold += StoryConstants.Gold;
        }

        private void AddSceneRare()
        {
            var rares = Pool().Where(id => Cards.ById[id].Rarity == Rarity.Rare).ToList();
            if (rares.Count == 0) return;
            _deck.Add(Entry(new Rng((_seed ^ StoryConstants.RareSalt) + (uint)Scene.Value).Pick(rares)));
        }

        /// <summary>Un tirage par pool ; la run d'histoire ajoute une élite tirée à part, puis son combat de boss.</summary>
        private List<string[]> DrawEncounters(Rng rng) => _story ? DrawStoryEncounters(rng, _seed, _champion.Id) : Enemies.EncounterPools.Select(pool => rng.Pick(pool).ToArray()).ToList();

        /// <summary>Les quatre combats d'une run d'histoire : deux du tirage, une élite tirée à part, puis le boss du champion.</summary>
        public static List<string[]> DrawStoryEncounters(Rng rng, uint seed, string champion)
        {
            var drawn = Enemies.EncounterPools.Select(pool => rng.Pick(pool).ToArray()).ToList();
            var eliteRng = new Rng(seed ^ StoryConstants.EliteSalt);
            var others = Enemies.EncounterPools[1].Where(ids => string.Join(",", ids) != string.Join(",", drawn[1])).ToList();
            return new List<string[]> { drawn[0], drawn[1], eliteRng.Pick(others).ToArray(), Enemies.StoryEncounters[champion].ToArray() };
        }

        /// <summary>Le pool de récompenses du champion, plus sa carte d'histoire quand elle est ouverte.</summary>
        private IReadOnlyList<string> Pool()
        {
            IReadOnlyList<string> pool = _storyCard ? _champion.RewardPool.Concat(new[] { StoryConstants.CardIds[_champion.Id] }).ToList() : _champion.RewardPool;
            if (_challenge2) return Challenge2Rules.Pool(_champion.Id, pool);
            return _challenge ? ChallengeRules.Pool(_champion.Id, pool) : pool;
        }

        /// <summary>Second défi, après un combat gagné : Rasp garde sa Feedback, Fray perd un point de Voice max et sa Voice suit.</summary>
        private void CarryOver()
        {
            if (!_challenge2) return;
            if (_champion.Id == "rasp") _carriedFeedback = Convert.ToInt32(_combat.Snapshot().Player.Extras["feedback"]);
            if (_champion.Id == "fray")
            {
                _maxVoice = Math.Max(Challenge2Rules.FrayMaxVoiceFloor, _maxVoice - Challenge2Rules.FrayMaxVoiceLoss);
                _voice = Math.Min(_voice, _maxVoice);
            }
        }

        /// <summary>Achète une carte de l'étal : refusé si elle n'y est pas, déjà vendue ou trop chère.</summary>
        public bool Buy(string cardId)
        {
            var item = _stock.FirstOrDefault(s => s.Id == cardId);
            if (Stage != RunStage.Shop || item == null || item.Sold || _gold < item.Price) return false;
            _gold -= item.Price;
            item.Sold = true;
            _deck.Add(Entry(cardId));
            return true;
        }

        /// <summary>La pièce de Hock retire une carte du deck pour de bon, une fois par visite ; refusée sous le plancher du deck.</summary>
        public bool SellPiece(string uid)
        {
            if (Stage != RunStage.Shop || _pieceSold || _gold < Constants.ShopPiecePrice) return false;
            if (PieceFloor || _deck.All(c => c.Uid != uid)) return false;
            _deck = _deck.Where(c => c.Uid != uid).ToList();
            _gold -= Constants.ShopPiecePrice;
            _pieceSold = true;
            return true;
        }

        public bool LeaveShop()
        {
            if (Stage != RunStage.Shop) return false;
            Advance();
            return true;
        }

        public bool Rest()
        {
            if (Stage != RunStage.Campfire || _campfireDone) return false;
            _voice = Math.Min(_maxVoice, _voice + Constants.RestHeal);
            _campfireDone = true;
            return true;
        }

        public bool Rehearse(string uid)
        {
            if (Stage != RunStage.Campfire || _campfireDone) return false;
            int before = _deck.Count;
            _deck = _deck.Where(c => c.Uid != uid).ToList();
            _campfireDone = _deck.Count < before;
            return _campfireDone;
        }

        public bool LeaveCampfire()
        {
            if (Stage != RunStage.Campfire || !_campfireDone) return false;
            Advance();
            return true;
        }

        /// <summary>Tire RewardChoices cartes distinctes : une rareté au poids, puis une carte de cette rareté.</summary>
        public List<string> DrawRewards(Rng rng = null) => DrawCards(Pool(), rng ?? _rng);

        public static List<string> DrawCards(ChampionDef champion, Rng rng) => DrawCards(champion.RewardPool, rng);

        public static List<string> DrawCards(IReadOnlyList<string> pool, Rng rng)
        {
            var chosen = new List<string>();
            while (chosen.Count < Constants.RewardChoices)
            {
                var rarity = rng.Weighted(Constants.RarityWeights);
                var options = pool.Where(id => Cards.ById[id].Rarity == rarity && !chosen.Contains(id)).ToList();
                if (options.Count > 0) chosen.Add(rng.Pick(options));
            }
            return chosen;
        }

        /// <summary>Cinq cartes sans allié, tirées comme les récompenses, puis un allié une fois sur deux.</summary>
        private List<HockItem> DrawStock()
        {
            var rng = new Rng(_seed ^ ShopSalt);
            var pool = Pool();
            var cards = pool.Where(id => Cards.ById[id].Type != CardType.Ally).ToList();
            var chosen = new List<string>();
            int size = Math.Min(Constants.ShopStockSize, cards.Count);
            while (chosen.Count < size)
            {
                var rarity = rng.Weighted(Constants.RarityWeights);
                var options = cards.Where(id => Cards.ById[id].Rarity == rarity && !chosen.Contains(id)).ToList();
                if (options.Count > 0) chosen.Add(rng.Pick(options));
            }
            var items = chosen.Select(id => new HockItem { Id = id, Price = Constants.ShopPrices[Cards.ById[id].Rarity] }).ToList();
            var allies = pool.Where(id => Cards.ById[id].Type == CardType.Ally).ToList();
            if (rng.Next() < Constants.ShopAllyChance && allies.Count > 0)
                items.Add(new HockItem { Id = rng.Pick(allies), Price = Constants.ShopAllyPrice, Ally = true });
            return items;
        }

        private static void CheckEncounters(IReadOnlyList<IReadOnlyList<string>> encounters, int fightCount)
        {
            bool valid = encounters.Count == fightCount
                && encounters.All(ids => ids != null && ids.Count > 0 && ids.All(Enemies.ById.ContainsKey));
            if (!valid) throw new ArgumentException($"encounters: expected {fightCount} non-empty lists of known enemy ids");
        }

        private DeckEntry Entry(string id)
        {
            _deckSeq += 1;
            return new DeckEntry { Uid = $"k{_deckSeq}", Id = id };
        }

        /// <summary>Les cartes du deck cassées dans un combat gagné le quittent pour de bon ; leurs ids restent, dans l'ordre.</summary>
        private void RemoveSmashed(IReadOnlyList<string> uids)
        {
            foreach (string uid in uids)
            {
                var card = _deck.FirstOrDefault(c => c.Uid == uid);
                if (card != null) _smashedIds.Add(card.Id);
            }
            _deck = _deck.Where(c => !uids.Contains(c.Uid)).ToList();
        }

        private void Advance()
        {
            _index += 1;
            EnterStage();
        }

        private void EnterStage()
        {
            var step = _plan[_index];
            switch (step.Kind)
            {
                case RunStage.Combat: StartCombat(step.Fight.Value); break;
                case RunStage.Reward: _rewardRound = 1; _rewards = DrawRewards(); break;
                case RunStage.Shop: _stock = DrawStock(); _pieceSold = false; break;
                case RunStage.Campfire: _campfireDone = false; break;
                case RunStage.End: _result = "victory"; break;
            }
        }

        private void StartCombat(int fight)
        {
            _played += 1;
            _combat = new Combat(new CombatOptions
            {
                Challenge = _challenge,
                Challenge2 = _challenge2,
                StartFeedback = _carriedFeedback,
                ChallengeRng = new Rng((_seed ^ ChallengeRules.Salt) + (uint)fight),
                Rng = _rng,
                Champion = _champion.Id,
                Deck = _deck.Select(c => new DeckCard(c.Id, c.Uid)).ToList(),
                RunDeckSize = _deck.Count,
                SmashedBefore = _smashedIds.ToList(),
                Lives = _lives,
                Enemies = _encounters[fight].Select(id => new EnemySpec(id)).ToList(),
                Voice = _voice,
                MaxVoice = _maxVoice,
                OnTrack = item => _track.Add(WithFight(item, fight)),
            });
        }

        private static TrackEvent WithFight(TrackEvent item, int fight)
        {
            return new TrackEvent { Kind = item.Kind, Bar = item.Bar, Sound = item.Sound, Coverage = item.Coverage, Fight = fight };
        }

        private void Finish(string result)
        {
            _result = result;
            _index = _plan.Length - 1;
        }
    }
}
