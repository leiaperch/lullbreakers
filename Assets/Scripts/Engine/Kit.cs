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
        /// <summary>Comme Strike, avec un plafond de dégâts après modificateurs et avant le Brace (Limiter) ; `Capped` dit qu'il a coupé.</summary>
        (int Amount, int Absorbed, bool Capped) StrikeCapped(Enemy e, int baseDamage, bool playerCard, double muffle, int ceiling);
        int Turn();
        List<Card> LastHandInDiscard();
        void TakeFromDiscard(Card card);
        /// <summary>La carte revient en main, ou en défausse quand la main est pleine ; renvoie "hand" ou "discard".</summary>
        string GiveToHand(Card card);
        /// <summary>Une carte hors de toute pile brûle pour ce combat, son Requiem compris.</summary>
        void BurnAway(Card card, string text);
        int GoLoudCap();
        double StarFactor();
        bool IntentHidden(Enemy e);
        bool MediatorActive();
        bool MediatorBreaksChain(int changes);
        /// <summary>Le défi du champion est actif dans ce combat.</summary>
        bool Challenge { get; }
        /// <summary>Générateur à part de celui de la run : un tirage de défi ne déplace aucun autre tirage.</summary>
        Rng ChallengeRng { get; }
        /// <summary>Le second défi du champion est actif dans ce combat (jamais avec le premier).</summary>
        bool Challenge2 { get; }
        /// <summary>Feedback portée d'un combat à l'autre par Rasp sous le second défi.</summary>
        int StartFeedback { get; }
        /// <summary>Un coup ordinaire sur le champion hors d'une attaque ennemie : le Brace absorbe d'abord ; la fin du combat est vérifiée par l'action en cours.</summary>
        void HitPlayer(int amount);
        /// <summary>La carte vient du deck de la run (ni Scrap, ni copie, ni Static).</summary>
        bool IsDeckCard(Card card);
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
        /// <summary>Une fois par combat, après le plan des premières intentions et avant le premier tour.</summary>
        void StartFight() { }
        /// <summary>Vrai défausse toute la main en fin de tour, Requiems compris.</summary>
        bool SweepsHand() => false;
        /// <summary>Cartes ajoutées à la pioche de début de tour (négatif : moins de cartes).</summary>
        int DrawDelta() => 0;
        /// <summary>Taille du deck de la run à laquelle une carte cassée brûle seulement.</summary>
        int SmashFloor => Constants.SmashFloor;
        void OnRequiem(Card card) { }
        void OnAllyChange() { }
        /// <summary>Un sort autre que 'discard' pour la carte jouée (par exemple 'machine'), ou null.</summary>
        string FateOf(CardDef def, Card card) => null;
        /// <summary>Vrai garde la carte jouée hors de la défausse ; doit s'accorder avec FateOf.</summary>
        bool TakeSettled(Card card, CardDef def, Enemy target) => false;
        /// <summary>Un coup d'ennemi a pris de la Voice au-delà du Brace.</summary>
        void OnVoiceLost(int amount) { }
        /// <summary>Fin du tour du joueur, après EndTurn et avant les ennemis ; peut finir le combat.</summary>
        void BeforeEnemies() { }
        void BeforePlay(CardDef def, PlayRecord record, bool wasLoud, Card card, Enemy target) { }
        /// <summary>Silt : vrai retient l'action de l'ennemi ; rien ne se passe, son intention reste et peut être réécrite avant.</summary>
        bool BeforeEnemyAct(Enemy enemy) => false;
        /// <summary>Silt : actions que l'ennemi reprend juste après la sienne ; appelé une fois par phase ennemie.</summary>
        int ExtraActions(Enemy enemy) => 0;
        /// <summary>Silt : champs ajoutés à la vue de l'ennemi (Sludge, enlisement) ; null sans extra.</summary>
        Dictionary<string, object> EnemyExtras(Enemy enemy) => null;
        /// <summary>Silt, boss d'histoire (Double Time) : l'ennemi lâche toute sa Sludge.</summary>
        void ShedSludge(Enemy enemy) { }
        /// <summary>Vrai garde la carte en main à la fin du tour au lieu de la défausser.</summary>
        bool KeepsInHand(Card card) => false;
        /// <summary>Dégâts ajoutés à un coup de 1 ou plus avant Crack et Mute ; `playerCard` est faux pour un allié ou un Requiem.</summary>
        int DamageBonus(Enemy enemy, bool playerCard) => 0;
        /// <summary>La valeur d'un coup d'ennemi (aussi celle de son intention affichée), après Cadence et Mute.</summary>
        int EnemyHit(Enemy enemy, int value) => value;
        /// <summary>Second défi (Crank) : vrai quand le kit choisit lui-même la cible de la carte, par PickTarget.</summary>
        bool PicksTarget(Card card) => false;
        /// <summary>La cible tirée par le kit pour une carte dont PicksTarget est vrai ; null quand plus aucun ennemi ne vit.</summary>
        Enemy PickTarget(Card card) => null;
        /// <summary>Boss d'histoire (Noise Gate) : la Feedback au-dessus de `max` est perdue ; renvoie combien.</summary>
        int CapFeedback(int max) => 0;
        /// <summary>Boss d'histoire (Smelter) : la plus ancienne carte de la Machine en sort, sans défausse ; null si elle est vide.</summary>
        Card TakeOldestFromMachine() => null;
        /// <summary>Boss d'histoire (Riot Line) : `n` personnes rejoignent la Foule ; renvoie combien tiennent.</summary>
        int JoinCrowd(int n) => 0;
        /// <summary>Boss d'histoire (Jammer) : l'effet le plus récemment branché quitte le Rack ; null si le Rack est vide.</summary>
        (string Name, int Level)? UnplugNewest() => null;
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
