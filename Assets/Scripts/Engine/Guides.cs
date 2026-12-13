using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>
    /// Une étape du combat guidé. `UntilType` nul : l'étape attend le bouton Next. Sinon elle attend cet événement du moteur,
    /// pour la carte `UntilCard` et/ou le `kind` ou la `chain` demandés. `Turn` : le tour du joueur auquel elle appartient.
    /// `Target` : ce que l'étape surligne (beats, intent, endTurn, meter, card:&lt;id&gt;).
    /// </summary>
    public sealed class GuideStep
    {
        public string Target;
        public string UntilType;
        public string UntilCard;
        public string UntilKind;
        public int? UntilChain;
        public int Turn = 1;
        public string Text;

        public bool IsNext => UntilType == null;
    }

    /// <summary>Le script guidé d'un champion : pioche dans l'ordre (jamais mélangée), Voice du Recrue de patrouille, étapes.</summary>
    public sealed class Guide
    {
        public string Champion;
        public int EnemyVoice;
        public string[] Deck;
        public GuideStep[] Steps;
    }

    public static class Guides
    {
        public const string PracticeEnemy = "patrolRecruit";
        public const string TryLabel = "Try a fight";
        public const string StartLabel = "Start my run";
        public const string AgainLabel = "Practice again";
        public const string SkipLabel = "Skip";
        public const string NextLabel = "Next";
        public const string FreeText = "Play on until the enemy falls.";
        public const string WaitingText = "Watch what the enemy does.";
        public const string WonText = "The enemy falls. Nothing here counted. Your real run is three fights and one track.";
        public const string LostText = "Your Voice ran out. Nothing here counted. Try again?";
        /// <summary>Un combat d'essai gagné montre sa victoire ce temps-là, puis la fenêtre Keep s'ouvre seule.</summary>
        public const float TrialWonHoldSeconds = 1.2f;
        /// <summary>Graine du combat guidé : la main de départ est connue.</summary>
        public const uint PracticeSeed = 1;

        public static Guide Of(string champion) => ById.TryGetValue(champion, out var guide) ? guide : null;
        public static bool Has(string champion) => ById.ContainsKey(champion);
        public static IEnumerable<string> Champions => ById.Keys;

        private static GuideStep Next(string target, string text, int turn = 1) => new GuideStep { Target = target, Text = text, Turn = turn };

        private static GuideStep Until(string target, string type, string text, string card = null, string kind = null, int? chain = null, int turn = 1) =>
            new GuideStep { Target = target, UntilType = type, UntilCard = card, UntilKind = kind, UntilChain = chain, Text = text, Turn = turn };

        private static GuideStep Play(string card, string text, int turn = 1) => Until("card:" + card, "play", text, card, turn: turn);

        private static GuideStep EndTurn(string text) => Until("endTurn", "endTurn", text);

        private static GuideStep Beats() =>
            Next("beats", "You get 4 Beats each turn. Every card costs Beats. Spend all 4 for a Full Bar: you draw one more card next turn.");

        private static GuideStep Intent() =>
            Next("intent", "This is what the enemy will do when you end your turn. Brace soaks up damage, but it resets every turn.");

        private static Guide Make(string champion, int enemyVoice, string deck, params GuideStep[] steps) =>
            new Guide { Champion = champion, EnemyVoice = enemyVoice, Deck = deck.Split(' '), Steps = steps };

        private static readonly Dictionary<string, Guide> ById = new[]
        {
            Make("rasp", 24, "hum hit kickThePedal cover hit hit hum cover hit cover",
                Beats(), Intent(),
                Play("hum", "You start Quiet. Every card you play while Quiet builds Feedback. Play Hum."),
                Play("hit", "Attacks need a target. Tap Hit, then the enemy (or drag the card onto it)."),
                Play("kickThePedal", "Go Loud releases all your Feedback as damage to every enemy, doubled, then resets it. Play Kick the Pedal."),
                Next("meter", "You stay Loud until your turn ends. Some cards change while Loud: read their Loud line."),
                Play("cover", "Cover gives 5 Brace. Brace blocks enemy damage this turn. Play it."),
                EndTurn("You spent all 4 Beats: that is a Full Bar. End your turn."),
                Next("meter", "You are Quiet again every turn. Build Feedback, then go Loud. Finish the enemy.", 2)),
            Make("keena", 24, "dirge lastRites wake keen hit cover hit cover cover cover",
                Beats(), Intent(),
                Play("dirge", "Dirge costs 0 Beats: discard a card, then draw one. Play it."),
                Until("card:lastRites", "discard", "Pick Last Rites to discard.", "lastRites"),
                Next("meter", "Requiem: when a card is discarded or burned, its Requiem line fires. Last Rites just hit for 9 without costing a Beat."),
                Play("keen", "Keen is a plain attack that also has a Requiem for later. Play it on the enemy."),
                Play("wake", "Wake gives 4 Brace, then asks you to discard a card. Throw away the card you need least."),
                EndTurn("You do not have to spend every Beat. End your turn."),
                Next("beats", "This turn, try to spend all 4 Beats for a Full Bar.", 2)),
            Make("lathe", 30, "press conveyor hit cover press conveyor cover hit cover conveyor",
                Beats(), Intent(),
                Play("press", "Press deals 4 damage and has Loop 2. Play it on the enemy."),
                Next("meter", "A card with Loop goes into the Machine instead of the discard pile."),
                Play("conveyor", "Conveyor gives 3 Brace and also has Loop 2. Both cards now wait in the Machine. Play it."),
                Play("hit", "Plain cards without Loop go to the discard pile as usual. Spend your last 2 Beats: play Hit."),
                Play("cover", "Now Cover."),
                EndTurn("Next turn, the Machine plays its cards again for free. End your turn."),
                Next("meter", "The Machine replayed Press and Conveyor on its own, and each lost 1 Loop. At 0 Loop a card leaves the Machine. Fill it with good cards.", 2)),
            Make("bodge", 36, "spareParts spareParts hit icebox cover icebox cover icebox hit cover",
                Beats(), Intent(),
                Play("spareParts", "Spare Parts costs 0 Beats and adds a Scrap to your hand. Play it."),
                Play("scrap", "A Scrap deals 3 damage and burns when played. It is a free card made out of nothing. Play it on the enemy."),
                Until("meter", "play", "Cheap cards fill your turn, and this counter tracks them. Play the second Spare Parts and its Scrap, then Hit and Cover.", "hit"),
                Play("cover", "Cover keeps you safe while you build the turn."),
                Play("icebox", "Icebox deals 2 damage, plus 2 for each other card you played this turn. Cheap cards make it huge. Play it."),
                EndTurn("Bodge wins with many small plays. Later, Smash cards break themselves out of your deck for big effects. End your turn.")),
            Make("rally", 30, "doorsAtSeven doorsAtSeven hit hit handUp doorsAtSeven hit cover handUp cover",
                Beats(), Intent(),
                Play("doorsAtSeven", "Doors at Seven gives 4 Brace and 1 Crowd. The Crowd stands behind you. Play it."),
                Until("meter", "crowd", "At the end of your turn, the Crowd chants: it deals damage equal to its size to a random enemy. Play the second Doors at Seven to build it."),
                Play("hit", "Spend the rest on attacks. You do not have to play Hand Up this turn. Play Hit twice."),
                EndTurn("You have 8 Brace and the enemy hits for 10. When a hit gets through your Brace, someone in the Crowd falls. End your turn."),
                Next("meter", "One person is down. A fallen person is not lost: Lift gets them back up.", 2),
                Until("card:handUp", "lift", "Hand Up gives 5 Brace and lifts 1 person. Good Brace keeps the Crowd on its feet. Play it.", turn: 2)),
            Make("mend", 36, "handshake warCry handshake drop cover warCry warCry handshake hit cover",
                Beats(), Intent(),
                Play("handshake", "Handshake is a clean voice. Playing a card with a voice starts your Chain at 1. Play it."),
                Play("warCry", "War Cry is a scream. Alternate clean and scream and the Chain grows by 1 each card. Play it on the enemy."),
                Until("card:handshake", "chain", "Clean again: play the second Handshake for Chain 3.", chain: 3),
                Until("card:drop", "breakdown", "Drop is a Breakdown: it deals 8 damage times your Chain, then the Chain resets. Play it on the enemy."),
                EndTurn("The Chain also resets when your turn ends. End your turn."),
                Until("card:warCry", "chain", "Play War Cry twice in a row: same voice, so the Chain breaks back to 1. Alternate voices to keep it.", kind: "break", turn: 2)),
            Make("fray", 40, "sleeveHeart politeSmile hit hit cover prizeSpeech tornSleeve sleeveHeart prizeSpeech cover",
                Beats(), Intent(),
                Play("sleeveHeart", "Sleeve Heart gives 5 Brace and 1 Heartache. Heartache is everything Fray keeps in. Play it."),
                Play("politeSmile", "Polite Smile deals 5. If the enemy is about to attack, she smiles anyway and gains 1 Heartache. Play it on the enemy."),
                Play("hit", "Spend your last 2 Beats on Hit, twice. Leave Cover in your hand this time."),
                EndTurn("Only 5 Brace against a hit of 10. That is on purpose. End your turn."),
                Next("meter", "Hurt: when an attack takes your Voice, you gain 3 Heartache. You are at 5.", 2),
                Play("prizeSpeech", "Scream cards spend all your Heartache at once. Prize Speech deals 4, plus 3 for each point spent, and you heal half of it. Play it on the enemy.", 2),
                Next("card:tornSleeve", "Your Heartache is back to 0, so Torn Sleeve's Scream 2 does nothing now. Build it up again before the next Scream.", 2)),
            Make("tarry", 34, "distantHum nightParka hit cover distantHum tapeDelay nightParka spareBatteries hit cover",
                Beats(), Intent(),
                Play("distantHum", "Delay cards hang a star in the Night Sky instead of acting now. Distant Hum's star falls next turn for 7. Play it on the enemy."),
                Next("meter", "The sky holds up to 4 stars. Each one shows when it falls."),
                Play("nightParka", "Night Parka gives 3 Brace now and hangs a star worth 4 Brace for next turn. Play it."),
                Play("hit", "Cover and Hit act right away, like any card. Play both."),
                EndTurn("End your turn. Your stars fall at the start of the next one."),
                Next("meter", "The stars fell: 7 damage and 4 Brace, before you played a single card. Tonight's cards pay off tomorrow.", 2),
                Play("tapeDelay", "Tape Delay hits for 3 now and hangs a star for 5 in two turns. Play it on the enemy.", 2)),
            Make("crank", 34, "needleDrop crankDropD hit cover crankDropD sirenTap needleDrop hoodieUp hit cover",
                Beats(), Intent(),
                Play("needleDrop", "Needle Drop samples an enemy: you copy what it is about to do. It also gives 3 Brace. Play it on the enemy."),
                Play("sampled", "The enemy's Attack 10 is now a card in your hand. It costs 0 Beats and hits for half the copy, rounded up. Play it back at them."),
                Next("meter", "A Sampled card burns when played, and you can hold up to 3 at a time."),
                Play("cover", "Drop D hits for 6. Finish with Drop D and Cover for a Full Bar."),
                EndTurn("End your turn."),
                Next("intent", "The enemy changes its move: Attack 7 and Brace 5. Whatever it plans, you can steal it, Brace included.", 2),
                Until("card:sirenTap", "play", "Siren Tap hits for 4 and samples the enemy in one card. Play it on the enemy, then play the copy.", "sampled", turn: 2)),
            Make("pager", 34, "lowPass bitcrush ping compressor ping lowPass hit cover hit cover",
                Beats(), Intent(),
                Play("lowPass", "Low-pass plugs a filter on the enemy: its hits lose 1 damage for as long as it stays plugged. It also gives 3 Brace. Play it on the enemy."),
                Next("meter", "Your Rack holds 4 effects. They stay plugged from turn to turn."),
                Play("bitcrush", "Bitcrush deals 3 and plugs in: from now on, your attacks deal 2 more to this enemy. Play it on the enemy."),
                Play("ping", "Ping deals 6, plus 2 from Bitcrush. Play it on the enemy."),
                Play("compressor", "Compressor gives 4 Brace and plugs into you: 3 more Brace at the start of every turn. Play it."),
                EndTurn("End your turn."),
                Play("lowPass", "Plugging an effect that is already in the Rack raises its level instead of taking a slot. A fifth new effect pushes out the oldest. Play Low-pass on the enemy again.", 2)),
            Make("silt", 34, "tarPit murk greatcoat hit cover downtuned tarPit wadeIn hit cover",
                Beats(), Intent(),
                Play("tarPit", "Tar Pit hits for 3 and puts 2 Sludge on the enemy. Play it on them."),
                Play("murk", "Murk adds 3 more Sludge. At 4, an enemy about to act gets bogged down: it loses that action."),
                Next("meter", "Watch the Sludge panel. Bogging costs the enemy 3 Sludge, and its delayed attack hits 5 weaker."),
                EndTurn("End your turn. The enemy tries to act, and sinks."),
                Play("downtuned", "Downtuned is Heavy: 3 more damage for each Sludge on the target, and it keeps the Sludge. Pose first, then hit.", 2)),
        }.ToDictionary(g => g.Champion);
    }

    /// <summary>Avancement dans un script guidé : l'étape à montrer, pilotée par les événements que le combat émet vraiment.</summary>
    public sealed class GuideFlow
    {
        /// <summary>L'étape à montrer, son rang (à partir de 1) et si elle attend un tour qui n'est pas encore venu.</summary>
        public readonly struct Now
        {
            public readonly GuideStep Step;
            public readonly int Number;
            public readonly bool Waiting;

            public Now(GuideStep step, int number, bool waiting)
            {
                Step = step;
                Number = number;
                Waiting = waiting;
            }
        }

        private readonly GuideStep[] _steps;
        private readonly List<(GameEvent Event, int Turn)> _seen = new List<(GameEvent, int)>();
        private readonly HashSet<int> _acked = new HashSet<int>();
        private int _index;

        public GuideFlow(GuideStep[] steps)
        {
            _steps = steps;
        }

        public int Total => _steps.Length;

        /// <summary>Enregistre un lot d'événements du tour `turn` du joueur.</summary>
        public void Feed(IEnumerable<GameEvent> events, int turn)
        {
            foreach (var e in events) _seen.Add((e, turn));
        }

        /// <summary>Le bouton Next de l'étape courante.</summary>
        public void Ack() => _acked.Add(_index);

        private bool Met(GuideStep step)
        {
            if (step.IsNext) return false;
            return _seen.Any(s => s.Turn >= step.Turn && s.Event.Type == step.UntilType
                && (step.UntilCard == null || s.Event.Get<string>("cardId") == step.UntilCard)
                && (step.UntilKind == null || s.Event.Get<string>("kind") == step.UntilKind)
                && (step.UntilChain == null || (s.Event.Data != null && s.Event.Data.TryGetValue("chain", out var c) && Convert.ToInt32(c) == step.UntilChain)));
        }

        /// <summary>Une étape Next finit aussi quand l'étape suivante a déjà eu lieu : un joueur qui prend de l'avance n'est pas retenu.</summary>
        private bool Done(int i)
        {
            var step = _steps[i];
            if (!step.IsNext) return Met(step);
            var next = i + 1 < _steps.Length ? _steps[i + 1] : null;
            return _acked.Contains(i) || (next != null && !next.IsNext && Met(next));
        }

        /// <summary>L'étape à montrer maintenant, ou null une fois le script fini.</summary>
        public Now? Current(int turn)
        {
            while (_index < _steps.Length && Done(_index)) _index++;
            if (_index >= _steps.Length) return null;
            var step = _steps[_index];
            return new Now(step, _index + 1, step.Turn > turn);
        }
    }
}
