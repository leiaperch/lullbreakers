using System;
using System.Collections.Generic;

namespace Lullbreakers.Engine
{
    /// <summary>Un événement de combat : un texte anglais pour le journal et des données pour le son. `Text` est vide quand l'événement n'a rien à dire.</summary>
    public sealed class GameEvent
    {
        public string Type;
        public string Text;
        public Dictionary<string, object> Data;

        public T Get<T>(string key)
        {
            return Data != null && Data.TryGetValue(key, out var value) ? (T)value : default;
        }
    }

    /// <summary>Résultat d'une action de Combat. Un échec porte sa raison, un succès ses événements.</summary>
    public sealed class ActionResult
    {
        public bool Ok;
        public string Reason;
        public List<GameEvent> Events = new List<GameEvent>();
        /// <summary>Renseigné par EndTurn.</summary>
        public Bar Bar;
        public bool FullBar;
        /// <summary>Renseigné par EnemyStep : vrai quand le dernier ennemi a agi ou que le combat est fini.</summary>
        public bool Done;
    }

    public sealed class Playability
    {
        public bool Ok;
        public string Reason = "";
    }

    /// <summary>Ce que Combat envoie à la piste : 'bar' (une mesure), 'city' (un ennemi agit) ou 'cut' (la victoire).</summary>
    public sealed class TrackEvent
    {
        public string Kind;
        public Bar Bar;
        public string Sound;
        public double Coverage;
        /// <summary>Numéro du combat de la run ; renseigné par Run.</summary>
        public int Fight;
    }

    public sealed class DeckCard
    {
        public readonly string Id;
        public readonly string Uid;

        public DeckCard(string id, string uid = null)
        {
            Id = id;
            Uid = uid;
        }

        public static implicit operator DeckCard(string id) => new DeckCard(id);
    }

    public sealed class CombatOptions
    {
        public Rng Rng;
        public IReadOnlyList<DeckCard> Deck;
        public IReadOnlyList<EnemySpec> Enemies;
        /// <summary>Null prend la Voice du champion (<see cref="Constants.VoiceOf"/>).</summary>
        public int? Voice;
        public int? MaxVoice;
        public bool ShuffleDeck = true;
        public Action<TrackEvent> OnTrack = _ => { };
        public string Champion = "rasp";
        /// <summary>Taille du deck de la run ; par défaut, celle de `Deck`.</summary>
        public int? RunDeckSize;
        /// <summary>Ids des cartes cassées dans les combats précédents, lus par les kits.</summary>
        public IReadOnlyList<string> SmashedBefore = new string[0];
        /// <summary>Vies en plus pour ce combat : chacune relève le champion à ReviveShare de sa Voice max.</summary>
        public int Lives;
        /// <summary>La règle de défi du champion s'applique (docs/mur-et-defis-spec.md).</summary>
        public bool Challenge;
        /// <summary>Générateur des tirages de défi ; par défaut celui du combat.</summary>
        public Rng ChallengeRng;
        /// <summary>La règle du second défi du champion s'applique ; refusée avec `Challenge`.</summary>
        public bool Challenge2;
        /// <summary>Feedback de Rasp en début de combat (second défi).</summary>
        public int StartFeedback;
    }

    // ---- vues en lecture seule ----------------------------------------------

    public sealed class CardView
    {
        public string Uid;
        public string Id;
        public string Name;
        public CardType Type;
        public Rarity Rarity;
        public string Text;
        public bool Temp;
        public int? AllyVoice;
        /// <summary>Coût à payer ; null pour une carte injouable.</summary>
        public int? Cost;
        public int BaseCost;
        public bool Playable;
        public string Reason;
        public bool NeedsTarget;
    }

    public sealed class IntentView
    {
        public string Kind;
        public string Text;
        public string Target;
    }

    public sealed class EnemyView
    {
        public string Uid;
        public string Id;
        public string Name;
        public string Image;
        public int Voice;
        public int MaxVoice;
        public int Brace;
        public int Crack;
        public int Mute;
        public int Cadence;
        public bool Muffles;
        public bool Dismissable;
        /// <summary>Heat annoncé pour sa prochaine attaque (Furnace Warden) ; 0 pour les autres.</summary>
        public int Heat;
        /// <summary>Nom de la phase en cours d'un boss à phases (The Lull), sinon null.</summary>
        public string Phase;
        /// <summary>Seconde cible d'un boss d'histoire (console, camion) : ciblable, sans intention d'attaque.</summary>
        public bool SecondTarget;
        /// <summary>Règle du boss contre ce champion, ou null.</summary>
        public RuleView Rule;
        /// <summary>Champs du kit propres à cet ennemi (Silt : sludge, bogging, delayed, furious), ou null.</summary>
        public Dictionary<string, object> Extras;
        public IntentView Intent;
    }

    public sealed class PlayerView
    {
        public int Voice;
        public int MaxVoice;
        public int Brace;
        public int Mute;
        public int Beats;
        public int Spent;
        public int Slots;
        public int Lull;
        public int AccentNext;
        /// <summary>Les champs propres au champion (Rasp : feedback, feedbackMax, posture).</summary>
        public IReadOnlyDictionary<string, object> Extras;
    }

    public sealed class AllyView
    {
        public string Id;
        public string Name;
        public string Text;
        public string Image;
        public int Voice;
        public int MaxVoice;
        public bool Taunt;
    }

    public sealed class ChoiceView
    {
        public string Kind;
        public string Prompt;
        public IReadOnlyList<string> Options;
        public IReadOnlyList<CardView> Cards;
    }

    public sealed class PilesView
    {
        public int Draw;
        public int Discard;
        public int Burn;
    }

    public sealed class Snapshot
    {
        public string State;
        public int Turn;
        public PlayerView Player;
        public IReadOnlyDictionary<string, object> Champion;
        public ChoiceView Choice;
        public IReadOnlyList<CardView> Hand;
        public PilesView Piles;
        public IReadOnlyList<CardView> Anthems;
        public AllyView Ally;
        public IReadOnlyList<EnemyView> Enemies;
    }
}
