using System;
using System.Collections.Generic;
using System.Linq;
using Lullbreakers.Engine;

namespace Lullbreakers.Engine.Tests
{
    /// <summary>Équivalent de proto/test/helpers.js : un deck dans l'ordre de pioche, complété par des Cover.</summary>
    public static class TestHelpers
    {
        public const int Big = 500;
        private const string Filler = "cover";
        private const int DefaultPad = 12;
        private const int MaxTurns = 40;

        public static EnemySpec Recruit => new EnemySpec("patrolRecruit", Big);

        public static Combat MakeCombat(string[] deck, EnemySpec[] enemies = null, uint seed = 1, int? voice = null,
            int pad = DefaultPad, Action<TrackEvent> onTrack = null, string champion = "rasp")
        {
            var full = new List<DeckCard>(deck.Select(id => new DeckCard(id)));
            while (full.Count < pad) full.Add(Filler);
            var options = new CombatOptions
            {
                Rng = new Rng(seed), Deck = full, Enemies = enemies ?? new[] { Recruit }, ShuffleDeck = false, Champion = champion,
            };
            if (voice.HasValue)
            {
                options.Voice = voice.Value;
                options.MaxVoice = voice.Value;
            }
            if (onTrack != null) options.OnTrack = onTrack;
            return new Combat(options);
        }

        public static string[] Repeat(string id, int count) => Enumerable.Repeat(id, count).ToArray();

        public static CardView HandCard(Combat combat, string id) => combat.Snapshot().Hand.FirstOrDefault(c => c.Id == id);

        public static ActionResult Play(Combat combat, string id, string targetUid = null)
        {
            var card = HandCard(combat, id);
            if (card == null) throw new InvalidOperationException($"{id} is not in hand");
            return combat.PlayCard(card.Uid, targetUid);
        }

        public static EnemyView EnemyNamed(Combat combat, string name) => combat.Snapshot().Enemies.FirstOrDefault(e => e.Name == name);

        public static int VoiceOf(Combat combat, string name) => EnemyNamed(combat, name).Voice;

        public static int Feedback(Combat combat) => Convert.ToInt32(combat.Snapshot().Player.Extras["feedback"]);

        public static string Posture(Combat combat) => (string)combat.Snapshot().Player.Extras["posture"];

        /// <summary>Fin de tour, phase ennemie, tour suivant. Renvoie tous les événements.</summary>
        public static List<GameEvent> Cycle(Combat combat)
        {
            var events = new List<GameEvent>(combat.EndTurn().Events);
            events.AddRange(combat.EnemyPhase().Events);
            if (combat.Result == null) events.AddRange(combat.StartTurn().Events);
            return events;
        }

        /// <summary>Bot glouton : joue toute carte jouable sur le premier ennemi, puis finit le tour.</summary>
        public static void PlayOutFight(Combat combat, int maxTurns = MaxTurns)
        {
            for (int turn = 0; turn < maxTurns && combat.Result == null; turn++)
            {
                PlayAllCards(combat);
                if (combat.Result != null) break;
                Cycle(combat);
            }
        }

        private static void PlayAllCards(Combat combat)
        {
            for (; ; )
            {
                var snap = combat.Snapshot();
                var card = snap.Hand.FirstOrDefault(c => c.Playable);
                if (card == null || combat.Result != null) return;
                combat.PlayCard(card.Uid, snap.Enemies[0].Uid);
            }
        }

        public static int StaticCount(Combat combat)
        {
            var snap = combat.Snapshot();
            var inPiles = combat.Pile("draw").Concat(combat.Pile("discard")).Concat(combat.Pile("burn"));
            return snap.Hand.Concat(inPiles).Count(c => c.Id == "static");
        }
    }
}
