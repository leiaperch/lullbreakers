using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    public enum ShopKind { Card, Ally }

    public sealed class ShopItem
    {
        public ShopKind Kind;
        public string CardId;
        public int Price;
        public bool Sold;
    }

    /// <summary>Un choix d'événement : son libellé anglais et s'il est possible maintenant.</summary>
    public sealed class EventOption
    {
        public string Label;
        public bool Enabled;
    }

    public static class EventPhases
    {
        public const string Choose = "choose";
        /// <summary>Choisir une carte parmi `RewardChoices` (ou refuser).</summary>
        public const string PickCard = "pickCard";
        /// <summary>Choisir une carte du deck à retirer.</summary>
        public const string RemoveCard = "removeCard";
    }

    public static class EventIds
    {
        public const string Radio = "radio";
        public const string Jam = "jam";
        public const string Control = "control";
        public const string Speaker = "speaker";
        public const string Cassette = "cassette";
        public const string Meal = "meal";
        public static readonly string[] All = { Radio, Jam, Control, Speaker, Cassette, Meal };
    }

    /// <summary>Receleur et événements de la carte. Valeurs de la section « Propositions » de la spec, non validées.</summary>
    public sealed partial class MapRun
    {
        private const string StaticCardId = "static";
        private const string ControlEnemyId = "patrolRecruit";
        private const int ControlEnemies = 2;
        private const int AllyShopSlots = 1;

        private List<ShopItem> _shop = new List<ShopItem>();
        private bool _rehearseUsed;
        private string _eventId;
        private string _eventPhase = EventPhases.Choose;
        private bool _eventFight;

        public IReadOnlyList<ShopItem> Shop => _shop;
        public bool RehearseUsed => _rehearseUsed;
        public int RehearsePrice => _config.RehearsePrice;
        public string EventId => _eventId;
        public string EventPhase => _eventPhase;

        // ---- receleur -------------------------------------------------------

        private void OpenShop()
        {
            _stage = MapStage.Fence;
            _rehearseUsed = false;
            _shop = DrawShopCards().Select(id => new ShopItem { Kind = ShopKind.Card, CardId = id, Price = PriceOf(id) }).ToList();
            if (_rng.Int(100) < _config.ShopAllyPercent)
                _shop.AddRange(DrawAllies().Take(AllyShopSlots).Select(id => new ShopItem { Kind = ShopKind.Ally, CardId = id, Price = _config.PriceAlly }));
        }

        private List<string> DrawShopCards()
        {
            var cards = new List<string>();
            for (int guard = 0; cards.Count < _config.ShopCards && guard < _config.ShopCards * 4; guard++)
                foreach (string id in Run.DrawCards(CardPool(), _rng))
                    if (cards.Count < _config.ShopCards && !cards.Contains(id)) cards.Add(id);
            return cards;
        }

        private int PriceOf(string cardId)
        {
            switch (Cards.ById[cardId].Rarity)
            {
                case Rarity.Rare: return _config.PriceRare;
                case Rarity.Uncommon: return _config.PriceUncommon;
                default: return _config.PriceCommon;
            }
        }

        public bool Buy(int index)
        {
            if (_stage != MapStage.Fence || index < 0 || index >= _shop.Count) return false;
            var item = _shop[index];
            if (item.Sold || _gold < item.Price) return false;
            _gold -= item.Price;
            item.Sold = true;
            _deck.Add(Entry(item.CardId));
            return true;
        }

        /// <summary>Service du receleur : retire une carte du deck (le Rehearse du prototype), une fois par visite.</summary>
        public bool BuyRehearse(string uid)
        {
            if (_stage != MapStage.Fence || _rehearseUsed || _gold < _config.RehearsePrice || !_deck.Any(c => c.Uid == uid)) return false;
            _gold -= _config.RehearsePrice;
            _rehearseUsed = true;
            return Rehearse(uid);
        }

        // ---- événements -----------------------------------------------------

        private void OpenEvent()
        {
            _stage = MapStage.Event;
            _eventPhase = EventPhases.Choose;
            _eventId = _rng.Pick(EventIds.All);
            _rewardChoices = new List<string>();
        }

        public IReadOnlyList<EventOption> EventOptions()
        {
            if (_stage != MapStage.Event || _eventPhase != EventPhases.Choose) return new List<EventOption>();
            switch (_eventId)
            {
                case EventIds.Radio: return Options(("Take a rare card, add a Static to the deck", true), ("Walk away", true));
                case EventIds.Jam: return Options(($"Lose {_config.JamVoiceLoss} Voice, gain {_config.JamGold} gold", _voice > _config.JamVoiceLoss), ("Walk away", true));
                case EventIds.Control: return Options(($"Pay {_config.ControlFee} gold", _gold >= _config.ControlFee), ("Fight two Recruits, no reward", true));
                case EventIds.Speaker: return Options(($"Gain {_config.SpeakerMaxVoice} max Voice", true), ("Walk away", true));
                case EventIds.Cassette: return Options(("Take an uncommon card", true), ("Walk away", true));
                default: return Options(($"Heal {_config.MealHeal} Voice", true), ("Remove a card from the deck", _deck.Count > 1));
            }
        }

        private static List<EventOption> Options(params (string Label, bool Enabled)[] items) =>
            items.Select(i => new EventOption { Label = i.Label, Enabled = i.Enabled }).ToList();

        public bool ChooseEventOption(int index)
        {
            var options = EventOptions();
            if (index < 0 || index >= options.Count || !options[index].Enabled) return false;
            if (index == 1 && _eventId != EventIds.Control && _eventId != EventIds.Meal)
            {
                Advance();
                return true;
            }
            ApplyEventOption(index);
            return true;
        }

        private void ApplyEventOption(int index)
        {
            switch (_eventId)
            {
                case EventIds.Radio: _deck.Add(Entry(StaticCardId)); OpenEventPick(Rarity.Rare); break;
                case EventIds.Jam: _voice -= _config.JamVoiceLoss; _gold += _config.JamGold; Advance(); break;
                case EventIds.Control: ResolveControl(index); break;
                case EventIds.Speaker:
                    _maxVoice += _config.SpeakerMaxVoice;
                    _voice = Math.Min(_maxVoice, _voice + _config.SpeakerMaxVoice);
                    Advance();
                    break;
                case EventIds.Cassette: OpenEventPick(Rarity.Uncommon); break;
                default: ResolveMeal(index); break;
            }
        }

        private void ResolveControl(int index)
        {
            if (index == 0)
            {
                _gold -= _config.ControlFee;
                Advance();
                return;
            }
            _eventFight = true;
            _stepType = StepType.Combat;
            StartCombat(Enumerable.Repeat(ControlEnemyId, ControlEnemies).ToList());
        }

        private void ResolveMeal(int index)
        {
            if (index == 0)
            {
                _voice = Math.Min(_maxVoice, _voice + _config.MealHeal);
                Advance();
            }
            else _eventPhase = EventPhases.RemoveCard;
        }

        private void OpenEventPick(Rarity rarity)
        {
            var pool = _champion.RewardPool.Where(id => Cards.ById[id].Rarity == rarity && Cards.ById[id].Type != CardType.Ally).ToList();
            _rewardChoices = new List<string>();
            while (_rewardChoices.Count < Constants.RewardChoices && pool.Count > 0)
            {
                string pick = _rng.Pick(pool);
                _rewardChoices.Add(pick);
                pool.Remove(pick);
            }
            _eventPhase = EventPhases.PickCard;
        }

        /// <summary>Prend la carte choisie (ou aucune avec null) puis termine l'événement.</summary>
        public bool PickEventCard(string cardId)
        {
            if (_stage != MapStage.Event || _eventPhase != EventPhases.PickCard) return false;
            if (cardId != null)
            {
                if (!_rewardChoices.Contains(cardId)) return false;
                _deck.Add(Entry(cardId));
            }
            Advance();
            return true;
        }

        public bool EventRemoveCard(string uid)
        {
            if (_stage != MapStage.Event || _eventPhase != EventPhases.RemoveCard || !_deck.Any(c => c.Uid == uid)) return false;
            _deck = _deck.Where(c => c.Uid != uid).ToList();
            Advance();
            return true;
        }
    }
}
