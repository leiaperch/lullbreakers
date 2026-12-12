using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>Run d'histoire sur le moteur de carte : quatre combats en ligne, deux scènes de BD et un receleur, sans portes (proto : STORY_PLAN).</summary>
    public sealed partial class MapRun
    {
        private enum StoryKind { Combat, Scene, Shop }

        private static readonly (StoryKind Kind, int Index)[] StoryPlan =
        {
            (StoryKind.Combat, 0), (StoryKind.Scene, 1), (StoryKind.Combat, 1), (StoryKind.Shop, 0),
            (StoryKind.Combat, 2), (StoryKind.Scene, 2), (StoryKind.Combat, 3),
        };

        private readonly bool _story;
        private readonly bool _storyCard;
        private List<string[]> _storyEncounters;
        private int _planIndex = -1;
        private int _scene;

        public bool Story => _story;
        /// <summary>La carte d'histoire du champion est ouverte pour cette run.</summary>
        public bool StoryCardOpen => _storyCard;
        /// <summary>Numéro (1 ou 2) de la scène en cours ou de la dernière jouée ; 0 avant la première.</summary>
        public int Scene => _scene;

        /// <summary>Le pool de cartes tiré en récompense ou chez le receleur, plus la carte d'histoire quand elle est ouverte.</summary>
        private IReadOnlyList<string> CardPool()
        {
            var pool = _storyCard ? _champion.RewardPool.Concat(new[] { StoryConstants.CardIds[_champion.Id] }).ToList() : _champion.RewardPool;
            if (_challenge2) return Challenge2Rules.Pool(_champion.Id, pool);
            return _challenge ? ChallengeRules.Pool(_champion.Id, pool) : pool;
        }

        /// <summary>Ce qu'une run d'histoire gagnée débloque (l'affiche du champion et sa carte d'histoire) ; null sinon.</summary>
        public (string Poster, string StoryCard)? StoryRewards() =>
            _story && _stage == MapStage.End && _result == "victory" ? (_champion.Id, StoryConstants.CardIds[_champion.Id]) : ((string, string)?)null;

        private void BeginStory()
        {
            _storyEncounters = Run.DrawStoryEncounters(_encounterRng, _seed, _champion.Id);
            StoryNext();
        }

        private void StoryNext()
        {
            _planIndex += 1;
            if (_planIndex >= StoryPlan.Length)
            {
                _result = "victory";
                _stage = MapStage.End;
                return;
            }
            var (kind, index) = StoryPlan[_planIndex];
            switch (kind)
            {
                case StoryKind.Combat: StartStoryFight(index); break;
                case StoryKind.Scene:
                    _scene = index;
                    _stage = MapStage.Scene;
                    break;
                default:
                    _stepType = StepType.Fence;
                    _path.Add(new PathStep { District = _district, Type = StepType.Fence });
                    OpenShop();
                    break;
            }
        }

        private void StartStoryFight(int index)
        {
            _stepType = index == 2 ? StepType.Elite : index == 3 ? StepType.Boss : StepType.Combat;
            _door = new Door { Type = _stepType, Reward = RewardKind.Card };
            _path.Add(new PathStep { District = _district, Type = _stepType });
            StartCombat(_storyEncounters[index]);
        }

        /// <summary>Applique la réponse choisie à la scène : « card » ouvre une récompense de plus, les autres effets jouent tout de suite. Faux, sans rien changer, hors d'une scène ou pour un effet inconnu.</summary>
        public bool ChooseScene(string effect)
        {
            if (_stage != MapStage.Scene || !StoryConstants.SceneEffects.Contains(effect)) return false;
            if (effect == "card")
            {
                _door = new Door { Type = StepType.Combat, Reward = RewardKind.Card };
                OpenReward();
                return true;
            }
            if (effect == "rare") AddSceneRare();
            else if (effect == "heal") _voice = Math.Min(_maxVoice, _voice + (int)Math.Ceiling(_maxVoice * StoryConstants.HealPercent / 100.0));
            else if (effect == "gold") _gold += StoryConstants.Gold;
            StoryNext();
            return true;
        }

        private void AddSceneRare()
        {
            var rares = CardPool().Where(id => Cards.ById[id].Rarity == Rarity.Rare).ToList();
            if (rares.Count == 0) return;
            _deck.Add(Entry(new Rng((_seed ^ StoryConstants.RareSalt) + (uint)_scene).Pick(rares)));
        }
    }
}
