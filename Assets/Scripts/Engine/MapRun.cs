using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    public static class MapStage
    {
        public const string Crossroad = "crossroad";
        public const string Combat = "combat";
        public const string Reward = "reward";
        public const string Campfire = "campfire";
        /// <summary>Receleur : boutique de cartes, d'alliés et de Rehearse (voir MapRunExtras.cs).</summary>
        public const string Fence = "fence";
        /// <summary>Événement : un des six événements, avec ses choix (voir MapRunExtras.cs).</summary>
        public const string Event = "event";
        /// <summary>Halte entre deux quartiers (voir MapRunHalt.cs).</summary>
        public const string Halt = "halt";
        /// <summary>Scène de BD d'une run d'histoire, avec ses deux réponses (voir MapRunStory.cs).</summary>
        public const string Scene = "scene";
        public const string End = "end";
    }

    /// <summary>Une étape traversée, dans l'ordre : la setlist de la run.</summary>
    public sealed class PathStep
    {
        public int District;
        public StepType Type;
    }

    /// <summary>
    /// La run en carte : par quartier, N carrefours à 2 ou 3 portes, un feu de camp imposé, le boss ; trois quartiers.
    /// Le moteur seul, sans écran. La run du prototype à trois combats reste dans `Run`.
    /// </summary>
    public sealed partial class MapRun
    {
        /// <summary>Appliqué à la graine : le tirage des portes laisse intact celui des récompenses et des combats.</summary>
        public const uint DoorSalt = 0x3a9c11;
        public const uint RareSalt = 0x7a4e11;
        /// <summary>Cartes d'un champion qu'un allié peut proposer : celles du pool de type Ally.</summary>
        private const int AllyChoices = Constants.RewardChoices;
        /// <summary>Type d'étape → pool de rencontres du quartier courant (`Enemies.DistrictPools`).</summary>
        private const Enemies.PoolKind OrdinaryPool = Enemies.PoolKind.Ordinary;
        private const Enemies.PoolKind ElitePool = Enemies.PoolKind.Elite;
        private const Enemies.PoolKind BossPool = Enemies.PoolKind.Boss;

        private readonly MapConfig _config;
        private readonly uint _seed;
        private readonly ChampionDef _champion;
        private readonly Rng _rng;
        private readonly Rng _doorRng;
        private readonly Rng _encounterRng;
        private List<DeckEntry> _deck;
        private int _deckSeq;
        private readonly List<string> _smashedIds = new List<string>();
        private readonly List<PathStep> _path = new List<PathStep>();
        private readonly List<TrackEvent> _track = new List<TrackEvent>();

        private string _stage;
        private readonly bool _challenge;
        private readonly bool _challenge2;
        private int _carriedFeedback;
        private readonly uint _challengeSeed;
        private int _rewardRound = 1;
        private int _district;
        private int _crossroad;
        private int _eliteCrossroad;
        private bool _previousHadFence;
        private List<Door> _doors = new List<Door>();
        private Door _door;
        private StepType _stepType;
        private bool _forcedCampfire;
        private bool _campfireDone;
        private Combat _combat;
        private int _combats;
        private int _combatsWon;
        private int _lives;
        private List<string> _rewardChoices = new List<string>();
        private int _gold;
        private int _voice;
        private int _maxVoice;
        private string _result;

        public MapRun(uint seed, string champion = "rasp", MapConfig config = null, IReadOnlyList<string> deck = null, int? startVoice = null, RunLoadout loadout = null, bool story = false, bool storyCard = false, bool challenge = false, bool challenge2 = false)
        {
            if (challenge2 && (story || challenge)) throw new ArgumentException("the second challenge runs alone");
            _challenge = challenge && !story;
            _challenge2 = challenge2;
            _story = story;
            _storyCard = storyCard;
            loadout ??= RunLoadout.None;
            _config = config ?? MapConfig.Default;
            _seed = seed;
            _champion = Cards.ChampionOf(champion);
            _rng = new Rng(seed);
            _challengeSeed = seed ^ ChallengeRules.Salt;
            _doorRng = new Rng(seed ^ DoorSalt);
            _encounterRng = new Rng(seed ^ Run.EncounterSalt);
            var starting = deck ?? _champion.StarterDeck;
            if (_challenge2) starting = Challenge2Rules.Pool(_champion.Id, starting);
            _deck = starting.Select(Entry).ToList();
            int full = Constants.VoiceOf(_champion.Id);
            _maxVoice = Math.Max(full, startVoice ?? 0);
            _voice = startVoice ?? full;
            _gold = _config.StartGold + loadout.StartGold;
            _lives = loadout.Lives;
            if (loadout.RareCard)
            {
                var rares = RarePool();
                if (rares.Count > 0) _deck.Add(Entry(new Rng(seed ^ RareSalt).Pick(rares)));
            }
            _district = 0;
            if (_story) BeginStory();
            else BeginDistrict();
        }

        public uint Seed => _seed;
        /// <summary>Run de défi : les règles de ChallengeRules s'appliquent à ce champion.</summary>
        public bool Challenge => _challenge;
        /// <summary>Run du second défi : les règles de Challenge2Rules s'appliquent à ce champion.</summary>
        public bool Challenge2 => _challenge2;
        /// <summary>Tour de récompense en cours, à partir de 1 ; le défi de Bodge en compte ChallengeRules.BodgeRewardRounds d'affilée.</summary>
        public int RewardRound => _rewardRound;
        public int RewardRounds => _challenge && _champion.Id == "bodge" ? ChallengeRules.BodgeRewardRounds : 1;

        /// <summary>Score de défi d'une run finie : victoire avec la Voice restante, défaite au quartier et au carrefour atteints (9 pour le boss) ; null tant que la run continue.</summary>
        public ChallengeScore ChallengeScoreOf()
        {
            if (!(_challenge || _challenge2) || _stage != MapStage.End) return null;
            if (_result == "victory") return ChallengeScore.Win(_voice);
            int node = _stepType == StepType.Boss ? ChallengeScore.BossNode : Math.Max(1, Math.Min(_crossroad, ChallengeScore.NodesPerDistrict));
            return ChallengeScore.Defeat(Math.Min(_district + 1, ChallengeScore.Districts), node);
        }
        public string Champion => _champion.Id;
        public MapConfig Config => _config;
        public string Stage => _stage;
        public int District => _district;
        /// <summary>Position du carrefour courant, à partir de 1 ; hors d'un carrefour, celle du dernier traversé.</summary>
        public int Crossroad => _crossroad;
        public IReadOnlyList<Door> Doors => _doors;
        public StepType StepType => _stepType;
        public Combat Combat => _combat;
        public int CombatsPlayed => _combats;
        /// <summary>Combats gagnés jusqu'ici.</summary>
        public int CombatsWon => _combatsWon;
        /// <summary>Vies pas encore utilisées, mises à jour à la fin de chaque combat.</summary>
        public int LivesLeft => _lives;
        public int Voice => _voice;
        public int MaxVoice => _maxVoice;
        public int Gold => _gold;
        public string Result => _result;
        public bool CampfireDone => _campfireDone;
        public bool ForcedCampfire => _forcedCampfire;
        /// <summary>Récompense de la porte à réclamer : null quand ce n'est pas l'étape Reward.</summary>
        public Door PendingReward => _stage == MapStage.Reward ? _door : null;
        public IReadOnlyList<string> RewardChoices => _rewardChoices;
        public IReadOnlyList<PathStep> Path => _path;
        public IReadOnlyList<TrackEvent> Track => _track;
        public IReadOnlyList<string> SmashedIds => _smashedIds.ToList();
        public IReadOnlyList<DeckEntry> Deck => _deck.Select(c => new DeckEntry { Uid = c.Uid, Id = c.Id, Name = Cards.ById[c.Id].Name }).ToList();
        /// <summary>Carrefour où l'élite est garantie dans le quartier courant.</summary>
        public int EliteCrossroad => _eliteCrossroad;

        // ---- carrefour ------------------------------------------------------

        /// <summary>Combat d'entraînement : le premier combat ordinaire, puis la partie s'arrête sans récompense (résultat « practice » ou « defeat »).</summary>
        public bool Practice { get; private set; }
        /// <summary>Le combat d'essai suit un script (<see cref="Guides"/>) : sa fin n'est pas réglée toute seule.</summary>
        public bool Guided { get; private set; }

        public bool StartPractice()
        {
            if (_stage != MapStage.Crossroad || _combats > 0 || _path.Count > 0) return false;
            int door = _doors.FindIndex(d => d.Type == StepType.Combat);
            if (door < 0) return false;
            Practice = true;
            return ChooseDoor(door);
        }

        /// <summary>Le combat d'essai guidé d'un champion : pioche fixe, un Recrue de patrouille, rien n'est compté ; <see cref="FinishCombat"/> ne s'en sert pas.</summary>
        public bool StartGuidedPractice(Guide guide)
        {
            if (guide == null || _stage != MapStage.Crossroad || _combats > 0 || _path.Count > 0) return false;
            Practice = true;
            Guided = true;
            _combat = new Combat(new CombatOptions
            {
                Rng = new Rng(Guides.PracticeSeed),
                Champion = _champion.Id,
                Deck = guide.Deck.Select(id => new DeckCard(id)).ToList(),
                Enemies = new[] { new EnemySpec(Guides.PracticeEnemy, guide.EnemyVoice) },
                Voice = _voice,
                MaxVoice = _maxVoice,
                ShuffleDeck = false,
            });
            _stage = MapStage.Combat;
            return true;
        }

        public bool ChooseDoor(int index)
        {
            if (_stage != MapStage.Crossroad || index < 0 || index >= _doors.Count) return false;
            _door = _doors[index];
            _stepType = _door.Type;
            _forcedCampfire = false;
            EnterStep(_door.Type);
            return true;
        }

        // ---- combat ---------------------------------------------------------

        /// <summary>À appeler une fois le combat fini : reporte la Voice, verse l'or, puis ouvre la récompense ou l'étape suivante.</summary>
        public bool FinishCombat()
        {
            if (_stage != MapStage.Combat || _combat.Result == null) return false;
            _voice = _combat.Voice;
            _lives = _combat.LivesLeft;
            if (_combat.Result != "lost") _combatsWon += 1;
            if (Practice)
            {
                _result = _combat.Result == "lost" ? "defeat" : "practice";
                _stage = MapStage.End;
                return true;
            }
            if (_combat.Result == "lost")
            {
                _result = "defeat";
                _stage = MapStage.End;
                return true;
            }
            RemoveSmashed(_combat.Smashed);
            CarryOver();
            if (_eventFight)
            {
                _eventFight = false;
                Advance();
            }
            else if (_stepType == StepType.Boss) FinishBoss();
            else
            {
                if (_stepType == StepType.Elite) _gold += _config.EliteGold;
                OpenReward();
            }
            return true;
        }

        private void FinishBoss()
        {
            _gold += _config.BossGold;
            if (_story)
            {
                _result = "victory";
                _stage = MapStage.End;
                return;
            }
            _district += 1;
            if (_district >= _config.DistrictCount)
            {
                _result = "victory";
                _stage = MapStage.End;
            }
            else if (_config.HaltEnabled) OpenHalt();
            else BeginDistrict();
        }

        // ---- récompense -----------------------------------------------------

        /// <summary>Réclame la récompense de la porte. Carte ou allié : `cardId` parmi les choix, ou null pour refuser. Or et Voice : sans argument.</summary>
        public bool ClaimReward(string cardId = null)
        {
            if (_stage != MapStage.Reward) return false;
            switch (_door.Reward)
            {
                case RewardKind.Gold: _gold += _door.Amount; break;
                case RewardKind.Voice:
                    _maxVoice += _config.VoiceMaxBonus;
                    _voice = Math.Min(_maxVoice, _voice + _door.Amount);
                    break;
                case RewardKind.Card:
                case RewardKind.Ally:
                    if (cardId != null)
                    {
                        if (!_rewardChoices.Contains(cardId)) return false;
                        _deck.Add(Entry(cardId));
                    }
                    if (_door.Reward == RewardKind.Card && _rewardRound < RewardRounds)
                    {
                        _rewardRound += 1;
                        _rewardChoices = Run.DrawCards(CardPool(), _rng);
                        return true;
                    }
                    break;
            }
            _rewardRound = 1;
            Advance();
            return true;
        }

        // ---- feu de camp ----------------------------------------------------

        /// <summary>Rest : rend RestPercent de la Voice maximale.</summary>
        public bool Rest()
        {
            if (!CanUseCampfire()) return false;
            _voice = Math.Min(_maxVoice, _voice + _maxVoice * _config.RestPercent / 100);
            _campfireDone = true;
            return true;
        }

        /// <summary>Cut : retire du deck toutes les copies d'une carte.</summary>
        public bool Cut(string cardId)
        {
            if (!CanUseCampfire() || !_deck.Any(c => c.Id == cardId)) return false;
            _deck = _deck.Where(c => c.Id != cardId).ToList();
            _campfireDone = true;
            return true;
        }

        public int FullRestCost => _maxVoice * _config.FullRestCostFactor;

        /// <summary>Full Rest : toute la Voice contre de l'or.</summary>
        public bool FullRest()
        {
            if (!CanUseCampfire() || _gold < FullRestCost) return false;
            _gold -= FullRestCost;
            _voice = _maxVoice;
            _campfireDone = true;
            return true;
        }

        /// <summary>
        /// Le Rehearse du prototype : retire une carte du deck. Il a quitté le feu de camp et n'est branché sur aucune étape,
        /// le code est gardé pour le receleur ou une autre étape qui le reprendra.
        /// </summary>
        public bool Rehearse(string uid)
        {
            int before = _deck.Count;
            _deck = _deck.Where(c => c.Uid != uid).ToList();
            return _deck.Count < before;
        }

        public bool LeaveCampfire()
        {
            if (_stage != MapStage.Campfire || !_campfireDone) return false;
            if (_forcedCampfire) StartBoss();
            else Advance();
            return true;
        }

        // ---- receleur et événement : sortie ---------------------------------

        /// <summary>Quitte un receleur ou un événement sans autre effet (achats et choix déjà faits restent acquis).</summary>
        public bool LeaveStep()
        {
            if (_stage != MapStage.Fence && _stage != MapStage.Event) return false;
            Advance();
            return true;
        }

        // ---- mécanique ------------------------------------------------------

        private void EnterStep(StepType type)
        {
            _path.Add(new PathStep { District = _district, Type = type });
            switch (type)
            {
                case StepType.Combat: StartCombat(OrdinaryPool); break;
                case StepType.Elite: StartCombat(ElitePool); break;
                case StepType.Campfire: _campfireDone = false; _stage = MapStage.Campfire; break;
                case StepType.Fence: OpenShop(); break;
                case StepType.Event: OpenEvent(); break;
            }
        }

        private bool CanUseCampfire() => _stage == MapStage.Campfire && !_campfireDone;

        private void OpenReward()
        {
            _rewardChoices = new List<string>();
            if (_door.Reward == RewardKind.Card) _rewardChoices = Run.DrawCards(CardPool(), _rng);
            if (_door.Reward == RewardKind.Ally) _rewardChoices = DrawAllies();
            _stage = MapStage.Reward;
        }

        /// <summary>Jusqu'à AllyChoices alliés distincts du pool du champion.</summary>
        private List<string> DrawAllies()
        {
            var pool = _champion.RewardPool.Where(id => Cards.ById[id].Type == CardType.Ally).ToList();
            var picks = new List<string>();
            while (picks.Count < AllyChoices && pool.Count > 0)
            {
                string pick = _rng.Pick(pool);
                picks.Add(pick);
                pool.Remove(pick);
            }
            return picks;
        }

        private void Advance()
        {
            if (_story)
            {
                StoryNext();
                return;
            }
            if (_crossroad >= _config.CrossroadsPerDistrict) StartForcedCampfire();
            else BeginCrossroad();
        }

        private void BeginDistrict()
        {
            _crossroad = 0;
            _previousHadFence = false;
            _eliteCrossroad = MapDoors.PickEliteCrossroad(_config, _doorRng);
            BeginCrossroad();
        }

        private void BeginCrossroad()
        {
            _crossroad += 1;
            _doors = MapDoors.Draw(_config, _doorRng, _crossroad, _previousHadFence, _eliteCrossroad);
            _previousHadFence = _doors.Any(d => d.Type == StepType.Fence);
            _stage = MapStage.Crossroad;
        }

        private void StartForcedCampfire()
        {
            _forcedCampfire = true;
            _campfireDone = false;
            _stepType = StepType.Campfire;
            _path.Add(new PathStep { District = _district, Type = StepType.Campfire });
            _stage = MapStage.Campfire;
        }

        private void StartBoss()
        {
            _forcedCampfire = false;
            _stepType = StepType.Boss;
            _path.Add(new PathStep { District = _district, Type = StepType.Boss });
            StartCombat(BossPool);
        }

        private void StartCombat(Enemies.PoolKind pool)
        {
            var districts = Enemies.DistrictPools;
            StartCombat(_encounterRng.Pick(districts[Math.Min(_district, districts.Count - 1)][pool]));
        }

        private void StartCombat(IReadOnlyList<string> enemies)
        {
            int fight = _combats;
            _combats += 1;
            _combat = new Combat(new CombatOptions
            {
                Rng = _rng,
                Challenge = _challenge,
                Challenge2 = _challenge2,
                StartFeedback = _carriedFeedback,
                ChallengeRng = _challenge || _challenge2 ? new Rng(_challengeSeed + (uint)fight) : null,
                Champion = _champion.Id,
                Deck = _deck.Select(c => new DeckCard(c.Id, c.Uid)).ToList(),
                RunDeckSize = _deck.Count,
                SmashedBefore = _smashedIds.ToList(),
                Enemies = enemies.Select(id => new EnemySpec(id)).ToList(),
                Voice = _voice,
                MaxVoice = _maxVoice,
                Lives = _lives,
                OnTrack = item => _track.Add(new TrackEvent { Kind = item.Kind, Bar = item.Bar, Sound = item.Sound, Coverage = item.Coverage, Fight = fight }),
            });
            _stage = MapStage.Combat;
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

        private DeckEntry Entry(string id)
        {
            _deckSeq += 1;
            return new DeckEntry { Uid = $"k{_deckSeq}", Id = id };
        }

        private void RemoveSmashed(IReadOnlyList<string> uids)
        {
            foreach (string uid in uids)
            {
                var card = _deck.FirstOrDefault(c => c.Uid == uid);
                if (card != null) _smashedIds.Add(card.Id);
            }
            _deck = _deck.Where(c => !uids.Contains(c.Uid)).ToList();
        }
    }
}
