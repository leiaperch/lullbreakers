using System;
using System.Collections.Generic;

namespace Lullbreakers.Engine
{
    public sealed partial class Combat
    {
        /// <summary>Ce que les kits voient de Combat.</summary>
        private sealed class Host : ICombatHost
        {
            private readonly Combat _c;

            public Host(Combat combat)
            {
                _c = combat;
            }

            public Rng Rng => _c._rng;
            public void Emit(string type, string text, Dictionary<string, object> data = null) => _c.Emit(type, text, data);
            public List<Enemy> Alive() => _c.Alive();
            public (int Amount, int Absorbed) Strike(Enemy e, int baseDamage, bool playerCard, double muffle) => _c.Strike(e, baseDamage, playerCard, muffle);
            public double MuffleFactor() => _c.MuffleFactor();
            public void SettleEnemy(Enemy e) => _c.SettleEnemy(e);
            public void DamageEnemy(Enemy e, int amount, bool playerCard, double? muffle = null) => _c.DamageEnemy(e, amount, playerCard, muffle);
            public bool Replay(Card card, string targetUid, int loops = 0, int slot = 0) => _c.Replay(card, targetUid, loops, slot);
            public void ToDiscard(Card card) => _c.ToDiscard(card);
            public void HitRandom(int amount, bool playerCard) => _c.HitRandom(amount, playerCard);
            public void GainBrace(int amount) => _c.GainBrace(amount);
            public void Draw(int count) => _c.Draw(count);
            public void DrawNextTurn(int count) => _c._extraDraw += count;
            public string AllyId() => _c._ally?.Card.Id;
            public int AnthemCount(string id) => _c._anthems.FindAll(c => c.Id == id).Count;
            public int BurnedCount() => _c._burnedCount;
            public void OpenChoice(string kind, Action<string> then, List<Card> cards) => _c.OpenChoice(kind, then, cards);
            public bool InTurn() => _c.InTurn();
            public (Card Card, bool ToDiscard) AddToHand(string id, bool? temp = null) => _c.AddToHand(id, temp);
            public List<Card> Hand() => new List<Card>(_c._hand);
            public bool HandFull() => _c._hand.Count >= Constants.MaxHand;
            public int BurnHand(Func<Card, bool> matches) => _c.BurnHand(matches);
            public List<Card> DiscardPile() => new List<Card>(_c._discard);
            public bool MoveToHand(Card card) => _c.MoveToHand(card);
            public void ReshuffleAll() => _c.ReshuffleAll();
            public void GainBeats(int count) => _c.GainBeats(count);
            public int PlayedThisTurn() => _c._plays.Count;
            public int DeckSize() => _c.DeckSize();
            public List<string> SmashedIds() => _c._smashed.ConvertAll(c => c.Id);
            public List<string> SmashedBefore() => new List<string>(_c._smashedBefore);
            public void CrowdHit(int amount, bool all) => _c.CrowdHit(amount, all);
            public void Dismiss(Enemy e) => _c.Dismiss(e);
            public void HealPlayer(int amount) => _c.HealPlayer(amount);
            public void LoseVoice(int amount) => _c.LoseVoice(amount);
            public int AttackValue(Enemy e, int baseDamage) => _c.AttackValue(e, baseDamage);
        }
    }
}
