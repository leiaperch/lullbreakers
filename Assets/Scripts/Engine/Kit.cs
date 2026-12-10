using System;
using System.Collections.Generic;

namespace Lullbreakers.Engine
{
    /// <summary>Ce qu'un kit de champion peut utiliser de Combat.</summary>
    public interface ICombatHost
    {
        Rng Rng { get; }
        void Emit(string type, string text, Dictionary<string, object> data = null);
        List<Enemy> Alive();
        (int Amount, int Absorbed) Strike(Enemy e, int baseDamage, bool playerCard, double muffle);
        double MuffleFactor();
        void SettleEnemy(Enemy e);
        void DamageEnemy(Enemy e, int amount, bool playerCard, double? muffle = null);
        bool Replay(Card card, string targetUid, int loops = 0, int slot = 0);
        void ToDiscard(Card card);
        void HitRandom(int amount, bool playerCard);
        void GainBrace(int amount);
        void Draw(int count);
        void DrawNextTurn(int count);
        string AllyId();
        int AnthemCount(string id);
        int BurnedCount();
        void OpenChoice(string kind, Action<string> then, List<Card> cards);
        bool InTurn();
        (Card Card, bool ToDiscard) AddToHand(string id, bool? temp = null);
        List<Card> Hand();
        bool HandFull();
        int BurnHand(Func<Card, bool> matches);
        List<Card> DiscardPile();
        bool MoveToHand(Card card);
        void ReshuffleAll();
        void GainBeats(int count);
        int PlayedThisTurn();
        int DeckSize();
        List<string> SmashedIds();
        List<string> SmashedBefore();
        void CrowdHit(int amount, bool all);
        void Dismiss(Enemy e);
        void HealPlayer(int amount);
        void LoseVoice(int amount);
        int AttackValue(Enemy e, int baseDamage);
    }

    /// <summary>
    /// Le kit d'un champion : les règles propres à lui. Les membres de la première partie sont requis, ceux de la seconde sont facultatifs
    /// (l'implémentation par défaut ne fait rien).
    /// </summary>
    public interface IKit
    {
        bool IsLoud();
        Dictionary<string, object> PlayerView();
        Dictionary<string, object> ChampionView();
        int BeatBonus();
        int Cost(CardDef def, Card card);
        void StartTurn();
        void EndTurn();
        void AfterPlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target);
        void OnEnemyAttack();
        /// <summary>Crée l'API d'effets de la carte : un Fx du champion, avec ses verbes en plus.</summary>
        Fx MakeFx(PlayRecord record, Enemy target, bool loud, Card card);

        void AfterDraw() { }
        void OnDiscard(Card card) { }
        void OnBurn(Card card) { }
        void OnReturn(Card card) { }
        void OnSmash(Card card) { }
        int RequiemTimes() => 1;
        void OnRequiem(Card card) { }
        void OnAllyChange() { }
        /// <summary>Un sort autre que 'discard' pour la carte jouée (par exemple 'machine'), ou null.</summary>
        string FateOf(CardDef def) => null;
        /// <summary>Vrai garde la carte jouée hors de la défausse ; doit s'accorder avec FateOf.</summary>
        bool TakeSettled(Card card, CardDef def, Enemy target) => false;
        /// <summary>Un coup d'ennemi a pris de la Voice au-delà du Brace.</summary>
        void OnVoiceLost(int amount) { }
        /// <summary>Fin du tour du joueur, après EndTurn et avant les ennemis ; peut finir le combat.</summary>
        void BeforeEnemies() { }
        void BeforePlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target) { }
        /// <summary>Vrai garde la carte en main à la fin du tour au lieu de la défausser.</summary>
        bool KeepsInHand(Card card) => false;
        /// <summary>Dégâts ajoutés à un coup de 1 ou plus avant Crack et Mute ; `playerCard` est faux pour un allié ou un Requiem.</summary>
        int DamageBonus(Enemy enemy, bool playerCard) => 0;
        /// <summary>La valeur d'un coup d'ennemi (aussi celle de son intention affichée), après Cadence et Mute.</summary>
        int EnemyHit(Enemy enemy, int value) => value;
    }

    public sealed class ChampionDef
    {
        public string Id;
        public string Name;
        public string Pronoun;
        public IReadOnlyList<string> StarterDeck;
        /// <summary>Les cartes non de départ qu'une récompense peut proposer.</summary>
        public IReadOnlyList<string> RewardPool;
        public IReadOnlyList<CardDef> Cards;
        public Func<ICombatHost, IKit> CreateKit;
    }
}
