using System;

namespace Lullbreakers.Engine
{
    /// <summary>Les verbes de Combat qu'un effet de carte peut appeler.</summary>
    public interface IFxVerbs
    {
        void Hit(int amount);
        void HitAll(int amount);
        void HitRandom(int amount);
        void Guard(int amount);
        void Draw(int count);
        void DrawNextTurn(int count);
        void GainBeats(int count);
        void Crack(int amount, bool all);
        void Mute(int amount, bool all);
        void Discard(Action<string> then);
        void BurnFromHand();
        void ReturnBurned();
        int DiscardHand();
        void SmashFromHand(Action<string> then);
        int BurnedCount { get; }
        int PlayedBefore { get; }
    }

    /// <summary>
    /// API d'effets d'une carte : les verbes communs de Combat, plus ceux que le kit du champion ajoute en dérivant cette classe.
    /// </summary>
    public class Fx
    {
        private IFxVerbs _verbs;

        public bool Loud { get; private set; }

        /// <summary>Cartes jouées depuis la main avant celle-ci.</summary>
        public int PlayedBefore => _verbs.PlayedBefore;
        public int BurnedCount => _verbs.BurnedCount;

        internal void Bind(IFxVerbs verbs, bool loud)
        {
            _verbs = verbs;
            Loud = loud;
        }

        public virtual void Hit(int n) => _verbs.Hit(n);
        public virtual void HitAll(int n) => _verbs.HitAll(n);
        public void HitRandom(int n) => _verbs.HitRandom(n);
        public virtual void Guard(int n) => _verbs.Guard(n);
        public virtual void Draw(int n) => _verbs.Draw(n);
        public void DrawNextTurn(int n) => _verbs.DrawNextTurn(n);
        public void GainBeats(int n) => _verbs.GainBeats(n);
        public void Crack(int n, bool all) => _verbs.Crack(n, all);
        public void Mute(int n, bool all) => _verbs.Mute(n, all);
        public void Discard(Action<string> then = null) => _verbs.Discard(then);
        public void BurnFromHand() => _verbs.BurnFromHand();
        public void ReturnBurned() => _verbs.ReturnBurned();
        public int DiscardHand() => _verbs.DiscardHand();
        public void SmashFromHand(Action<string> then = null) => _verbs.SmashFromHand(then);
    }
}
