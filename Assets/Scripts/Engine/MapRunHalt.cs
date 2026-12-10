using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    public static class HaltPhases
    {
        public const string Gift = "gift";
        /// <summary>Choisir une carte (rare) ou un allié parmi `RewardChoices`.</summary>
        public const string Pick = "pick";
        /// <summary>Retirer des cartes du deck, une à la fois.</summary>
        public const string Remove = "remove";
    }

    public static class HaltGiftIds
    {
        public const string Rare = "rare";
        public const string Ally = "ally";
        public const string Remove = "remove";
    }

    public sealed class HaltGift
    {
        public string Id;
        public string Label;
        public bool Enabled;
    }

    /// <summary>
    /// Halte entre deux quartiers (décision du 2026-12-10) : après le boss des Outskirts et celui des Works, la Voice remonte,
    /// un autre champion passe et offre un cadeau au choix. Pas après le dernier boss.
    /// </summary>
    public sealed partial class MapRun
    {
        /// <summary>Appliqué à la graine : le tirage du visiteur laisse intact celui des récompenses, des combats et des portes.</summary>
        public const uint HaltSalt = 0x7a1f03;
        private const int HaltRemovals = 2;

        private Rng _haltRng;
        private readonly List<string> _haltVisitors = new List<string>();
        private string _haltPhase = HaltPhases.Gift;
        private int _haltRemoved;
        private int _haltHealed;

        /// <summary>Le champion qui passe à la halte en cours ; null hors halte.</summary>
        public string HaltVisitor => _stage == MapStage.Halt ? _haltVisitors[_haltVisitors.Count - 1] : null;

        /// <summary>1 pour la halte après les Outskirts, 2 après les Works.</summary>
        public int HaltNumber => _haltVisitors.Count;

        public int HaltHealed => _haltHealed;

        public string HaltPhase => _haltPhase;

        public int HaltRemovalsLeft => HaltRemovals - _haltRemoved;

        public IReadOnlyList<string> HaltVisitors => _haltVisitors;

        private void OpenHalt()
        {
            _haltRng = _haltRng ?? new Rng(_seed ^ HaltSalt);
            string previous = _haltVisitors.Count > 0 ? _haltVisitors[_haltVisitors.Count - 1] : null;
            var candidates = Cards.Champions.Keys.Where(id => id != _champion.Id && id != previous).ToList();
            _haltVisitors.Add(_haltRng.Pick(candidates));
            int before = _voice;
            _voice = Math.Min(_maxVoice, _voice + _maxVoice * _config.HaltHealPercent / 100);
            _haltHealed = _voice - before;
            _haltPhase = HaltPhases.Gift;
            _haltRemoved = 0;
            _rewardChoices = new List<string>();
            _stage = MapStage.Halt;
        }

        public IReadOnlyList<HaltGift> HaltGifts()
        {
            if (_stage != MapStage.Halt || _haltPhase != HaltPhases.Gift) return new List<HaltGift>();
            return new List<HaltGift>
            {
                new HaltGift { Id = HaltGiftIds.Rare, Label = "A rare card, one of three", Enabled = RarePool().Count > 0 },
                new HaltGift { Id = HaltGiftIds.Ally, Label = "An ally", Enabled = AllyPool().Count > 0 },
                new HaltGift { Id = HaltGiftIds.Remove, Label = $"Remove {HaltRemovals} cards from the deck", Enabled = _deck.Count > HaltRemovals },
            };
        }

        private List<string> RarePool() =>
            _champion.RewardPool.Where(id => Cards.ById[id].Rarity == Rarity.Rare && Cards.ById[id].Type != CardType.Ally).ToList();

        private List<string> AllyPool() =>
            _champion.RewardPool.Where(id => Cards.ById[id].Type == CardType.Ally).ToList();

        /// <summary>Choisit un des trois cadeaux, par son index dans <see cref="HaltGifts"/>.</summary>
        public bool ChooseHaltGift(int index)
        {
            var gifts = HaltGifts();
            if (index < 0 || index >= gifts.Count || !gifts[index].Enabled) return false;
            switch (gifts[index].Id)
            {
                case HaltGiftIds.Rare: _rewardChoices = DrawFrom(RarePool()); _haltPhase = HaltPhases.Pick; break;
                case HaltGiftIds.Ally: _rewardChoices = DrawAllies(); _haltPhase = HaltPhases.Pick; break;
                default: _haltPhase = HaltPhases.Remove; _haltRemoved = 0; break;
            }
            return true;
        }

        private List<string> DrawFrom(List<string> pool)
        {
            var picks = new List<string>();
            while (picks.Count < Constants.RewardChoices && pool.Count > 0)
            {
                string pick = _rng.Pick(pool);
                picks.Add(pick);
                pool.Remove(pick);
            }
            return picks;
        }

        /// <summary>Prend la carte ou l'allié choisi, puis la halte se termine.</summary>
        public bool PickHaltCard(string cardId)
        {
            if (_stage != MapStage.Halt || _haltPhase != HaltPhases.Pick || !_rewardChoices.Contains(cardId)) return false;
            _deck.Add(Entry(cardId));
            LeaveHalt();
            return true;
        }

        /// <summary>Retire une carte ; la deuxième termine la halte.</summary>
        public bool HaltRemoveCard(string uid)
        {
            if (_stage != MapStage.Halt || _haltPhase != HaltPhases.Remove || !_deck.Any(c => c.Uid == uid)) return false;
            _deck = _deck.Where(c => c.Uid != uid).ToList();
            _haltRemoved += 1;
            if (_haltRemoved >= HaltRemovals || _deck.Count <= 1) LeaveHalt();
            return true;
        }

        /// <summary>Revient aux trois cadeaux depuis le choix d'une carte ou d'un allié (rien n'est encore pris).</summary>
        public bool BackToHaltGifts()
        {
            if (_stage != MapStage.Halt || _haltPhase != HaltPhases.Pick) return false;
            _rewardChoices = new List<string>();
            _haltPhase = HaltPhases.Gift;
            return true;
        }

        /// <summary>Quitte la halte vers le quartier suivant, avec ou sans cadeau.</summary>
        public bool LeaveHalt()
        {
            if (_stage != MapStage.Halt) return false;
            _rewardChoices = new List<string>();
            BeginDistrict();
            return true;
        }
    }
}
