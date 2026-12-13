using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>Constantes des runs d'histoire (docs/runs-histoire-spec.md du proto) ; toutes [PLACEHOLDER] hors règles décidées.</summary>
    public static class StoryConstants
    {
        public const int HealPercent = 20;
        public const int Gold = 30;
        public const int BossVoice = 150;
        public const int FightCount = 4;
        /// <summary>Un tour sur deux, les règles alternées sont actives.</summary>
        public const int BossPeriod = 2;
        public const int NoiseGateFeedback = 5;
        public const int LimiterGoLoudCap = 20;
        public const int SoundConsoleVoice = 40;
        public const int ExhumerBracePerCard = 1;
        public const int SmelterBurnsPerTurn = 1;
        public const int RepoManSeizesPerTurn = 1;
        public const int RepoTruckVoice = 40;
        public const int RiotGuardCount = 3;
        public const int RiotGuardVoice = 50;
        public const int RiotGuardAttack = 10;
        public const int RiotGuardBrace = 8;
        public const int RiotGuardCrowd = 1;
        public const int MediatorVoiceChanges = 2;
        public const int MascotBracePerHeartache = 1;
        public const double LightsOutFactor = 0.5;
        public const int JammerUnplugsPerTurn = 1;
        public const int DoubleTimeExtraActions = 1;

        /// <summary>Appliqué à la graine : le tirage de l'élite laisse intacts les autres tirages.</summary>
        public const uint EliteSalt = 0x1e117e;
        /// <summary>Appliqué à la graine : la carte rare d'une scène laisse intacts les autres tirages.</summary>
        public const uint RareSalt = 0x7a4e11;

        public static readonly IReadOnlyList<string> SceneEffects = new[] { "card", "rare", "heal", "gold" };

        /// <summary>Nom affiché de la carte d'histoire de chaque champion.</summary>
        public static readonly IReadOnlyDictionary<string, string> CardNames = new Dictionary<string, string>
        {
            ["rasp"] = "Pirate Signal", ["keena"] = "Her Name Again", ["lathe"] = "Mentor's Metronome", ["bodge"] = "Car Stereo Tape",
            ["rally"] = "Lay Down Arms", ["mend"] = "Two Voices", ["fray"] = "Allowed to Cry", ["tarry"] = "Wake Call",
            ["crank"] = "Siren Bank", ["pager"] = "Jailbreak", ["silt"] = "Back Door",
        };

        /// <summary>Carte d'histoire de chaque champion.</summary>
        public static readonly IReadOnlyDictionary<string, string> CardIds = new Dictionary<string, string>
        {
            ["rasp"] = "pirateSignal", ["keena"] = "herNameAgain", ["lathe"] = "mentorsMetronome", ["bodge"] = "carStereoTape",
            ["rally"] = "layDownArms", ["mend"] = "twoVoices", ["fray"] = "allowedToCry", ["tarry"] = "wakeCall",
            ["crank"] = "sirenBank", ["pager"] = "jailbreak", ["silt"] = "backDoor",
        };
    }

    /// <summary>Une règle de boss telle que l'intention du boss l'affiche : nom, texte, et si elle est active ce tour.</summary>
    public sealed class RuleView
    {
        public string Name;
        public string Text;
        public bool Active;
    }

    /// <summary>
    /// Règles des dix boss d'histoire, chacune appliquée seulement contre le champion pour qui son boss est fait.
    /// Combat appelle StartTurn(), BeforeAct(e), OnDown(e) et View(e) ; les kits lisent GoLoudCap, StarFactor, IntentHidden et Mediator*.
    /// </summary>
    public sealed class StoryBossRules
    {
        private const string RiotGuard = "riotGuard";
        private const string Event = "bossRule";

        private sealed class Rule
        {
            public string Name;
            public string Text;
            public bool Alternating;
        }

        private static readonly IReadOnlyDictionary<string, Rule> RuleTexts = new Dictionary<string, Rule>
        {
            ["soundEngineer"] = new Rule { Name = "Noise Gate", Alternating = true, Text = $"Every other turn, Feedback above {StoryConstants.NoiseGateFeedback} falls to {StoryConstants.NoiseGateFeedback}." },
            ["soundConsole"] = new Rule { Name = "Limiter", Text = $"While the console stands, a Go Loud deals at most {StoryConstants.LimiterGoLoudCap} damage." },
            ["exhumer"] = new Rule { Name = "Exhumed", Text = $"Gains {StoryConstants.ExhumerBracePerCard} Brace per card in your discard pile at the start of its turn." },
            ["smelter"] = new Rule { Name = "Melt Down", Text = "Each turn, burns the oldest card of your Machine." },
            ["repoMan"] = new Rule { Name = "Repossession", Text = "Each turn, takes a card of your last hand into its truck. Breaking the truck gives them back." },
            ["repoTruck"] = new Rule { Name = "Truck", Text = "Holds the cards the Repo Man took. Break it to get them back." },
            [RiotGuard] = new Rule { Name = "Shield Line", Text = $"A fallen guard lays down the shield and joins the Crowd (+{StoryConstants.RiotGuardCrowd}). All three must fall." },
            ["mediator"] = new Rule { Name = "Mediation", Text = $"Your Chain carries over between turns, but breaks at the end of a turn with fewer than {StoryConstants.MediatorVoiceChanges} voice changes." },
            ["mascot"] = new Rule { Name = "Pep Rally", Text = $"Gains {StoryConstants.MascotBracePerHeartache} Brace per Heartache you have at the start of its turn." },
            ["curfewWarden"] = new Rule { Name = "Lights Out", Alternating = true, Text = "Every other turn, the stars that fall deal half their damage and give half their Brace." },
            ["paradeMarshal"] = new Rule { Name = "Crank It", Alternating = true, Text = "Every other turn, its intent is hidden and cannot be Sampled." },
            ["drillInstructor"] = new Rule { Name = "Double Time", Alternating = true, Text = "Every other turn, sheds all its Sludge and acts twice. Bogging down delays only one of the two actions." },
            ["jammer"] = new Rule { Name = "Jamming", Text = "Each turn, unplugs your most recent effect from the Rack." },
        };

        private readonly ICombatHost _host;
        private readonly IKit _kit;
        private readonly string _champion;
        /// <summary>Cartes que le Repo Man a prises, dans le camion.</summary>
        private readonly List<Card> _truck = new List<Card>();
        /// <summary>Tour du joueur où le Drill Instructor a déjà pris sa seconde action.</summary>
        private int _doubledTurn;

        public StoryBossRules(ICombatHost host, IKit kit, string championId)
        {
            _host = host;
            _kit = kit;
            _champion = championId;
        }

        /// <summary>Nombre de cartes dans le camion (lu par l'écran).</summary>
        public int TruckCount => _truck.Count;

        private bool Applies(Enemy e)
        {
            if (e.Def.Id == RiotGuard) return _champion == "rally";
            return (Enemies.StoryBosses.TryGetValue(_champion, out var boss) && boss == e.Def.Id)
                || (Enemies.SecondTargets.TryGetValue(_champion, out var seconds) && seconds.Contains(e.Def.Id));
        }

        private Enemy Standing(string id) => _host.Alive().FirstOrDefault(e => e.Def.Id == id && Applies(e));

        private bool AlternateOn() => _host.Turn() % StoryConstants.BossPeriod == 0;

        private void Say(string text, Dictionary<string, object> data = null) => _host.Emit(Event, text, data);

        // ---- requêtes des kits ----------------------------------------------

        /// <summary>Rasp : dégâts maximums d'un Go Loud sur un ennemi tant que la console tient.</summary>
        public int GoLoudCap() => Standing("soundConsole") != null ? StoryConstants.LimiterGoLoudCap : int.MaxValue;

        /// <summary>Tarry : facteur sur l'effet d'une étoile qui tombe.</summary>
        public double StarFactor() => Standing("curfewWarden") != null && AlternateOn() ? StoryConstants.LightsOutFactor : 1;

        /// <summary>Crank : l'intention de cet ennemi est masquée ce tour.</summary>
        public bool IntentHidden(Enemy e) => e.Def.Id == "paradeMarshal" && Applies(e) && AlternateOn();

        public bool MediatorActive() => Standing("mediator") != null;

        /// <summary>Mend : vrai (avec une ligne de journal) quand le Médiateur casse une Chain tenue sur `changes` changements de voix.</summary>
        public bool MediatorBreaksChain(int changes)
        {
            if (!MediatorActive() || changes >= StoryConstants.MediatorVoiceChanges) return false;
            Say($"The Mediator breaks your Chain: {changes} voice change{(changes == 1 ? "" : "s")} this turn, {StoryConstants.MediatorVoiceChanges} needed");
            return true;
        }

        // ---- vues -------------------------------------------------------------

        /// <summary>La règle à afficher sur la fiche d'intention, ou null quand l'ennemi n'en a pas contre ce champion.</summary>
        public RuleView View(Enemy e)
        {
            if (!RuleTexts.TryGetValue(e.Def.Id, out var rule) || !Applies(e)) return null;
            return new RuleView { Name = rule.Name, Text = rule.Text, Active = !rule.Alternating || AlternateOn() };
        }

        // ---- crochets de Combat ---------------------------------------------

        /// <summary>Une ligne par règle alternée active ce tour.</summary>
        public void StartTurn()
        {
            if (!AlternateOn()) return;
            if (Standing("curfewWarden") != null) Say("Lights Out: the stars that fall this turn deal half their damage and give half their Brace");
            if (Standing("paradeMarshal") != null) Say("The Parade Marshal hides its intent this turn: it cannot be Sampled");
            if (Standing("drillInstructor") != null) Say("Double Time: the Drill Instructor sheds its Sludge and acts twice this turn");
        }

        /// <summary>Actions que l'ennemi reprend après la sienne : le Drill Instructor lâche sa Sludge et agit encore un tour de Double Time.</summary>
        public int ExtraActions(Enemy e)
        {
            int turn = _host.Turn();
            if (e.Def.Id != "drillInstructor" || !Applies(e) || !AlternateOn() || _doubledTurn == turn) return 0;
            _doubledTurn = turn;
            _kit.ShedSludge(e);
            return StoryConstants.DoubleTimeExtraActions;
        }

        /// <summary>L'ennemi va agir.</summary>
        public void BeforeAct(Enemy e)
        {
            if (!Applies(e)) return;
            switch (e.Def.Id)
            {
                case "soundEngineer": NoiseGate(); break;
                case "exhumer": Exhume(e); break;
                case "smelter": Melt(); break;
                case "repoMan": Repossess(); break;
                case "mascot": Cheer(e); break;
                case "jammer": Jam(); break;
            }
        }

        /// <summary>L'ennemi est tombé.</summary>
        public void OnDown(Enemy e)
        {
            if (!Applies(e)) return;
            if (e.Def.Id == "soundConsole") ConsoleDown();
            else if (e.Def.Id == "repoTruck") ReleaseTruck(e);
            else if (e.Def.Id == RiotGuard) GuardJoins();
            if (e.Def.Boss) RetireCompanions();
        }

        // ---- règles -------------------------------------------------------------

        private void NoiseGate()
        {
            if (!AlternateOn()) return;
            int lost = _kit.CapFeedback(StoryConstants.NoiseGateFeedback);
            if (lost > 0) Say($"Noise Gate: {lost} Feedback lost, back to {StoryConstants.NoiseGateFeedback}", new Dictionary<string, object> { { "lost", lost } });
        }

        private void Exhume(Enemy e)
        {
            int brace = _host.DiscardPile().Count * StoryConstants.ExhumerBracePerCard;
            if (brace <= 0) return;
            e.Brace += brace;
            Say($"The Exhumer digs through your discard pile: {brace} Brace", new Dictionary<string, object> { { "brace", brace } });
        }

        private void Melt()
        {
            for (int i = 0; i < StoryConstants.SmelterBurnsPerTurn; i++)
            {
                var card = _kit.TakeOldestFromMachine();
                if (card == null) return;
                _host.BurnAway(card, $"The Smelter melts down the oldest card of your Machine: {Cards.ById[card.Id].Name} is burned");
            }
        }

        /// <summary>Le camion prend des cartes de la dernière main, déjà en défausse ; sans camion, pas de saisie.</summary>
        private void Repossess()
        {
            if (Standing("repoTruck") == null) return;
            for (int i = 0; i < StoryConstants.RepoManSeizesPerTurn; i++)
            {
                var pool = _host.LastHandInDiscard();
                if (pool.Count == 0) return;
                var card = _host.Rng.Pick(pool);
                _host.TakeFromDiscard(card);
                _truck.Add(card);
                Say($"The Repo Man loads {Cards.ById[card.Id].Name} into the truck ({_truck.Count} aboard)", new Dictionary<string, object> { { "aboard", _truck.Count } });
            }
        }

        /// <summary>Un camion cassé rend ses cartes à la main, tant que le Repo Man tient.</summary>
        private void ReleaseTruck(Enemy truck)
        {
            if (Standing("repoMan") == null) return;
            var cards = _truck.ToList();
            _truck.Clear();
            Say($"The truck breaks open: {cards.Count} card{(cards.Count == 1 ? "" : "s")} back in your hand", new Dictionary<string, object> { { "count", cards.Count } });
            foreach (var card in cards)
            {
                string to = _host.GiveToHand(card);
                _host.Emit("truckOut", "", new Dictionary<string, object> { { "uid", card.Uid }, { "enemy", truck.Uid }, { "to", to } });
            }
        }

        private void ConsoleDown()
        {
            if (Standing("soundEngineer") != null) Say("The console goes dark: the Limiter is lifted");
        }

        private void GuardJoins()
        {
            int gained = _kit.JoinCrowd(StoryConstants.RiotGuardCrowd);
            Say(gained > 0 ? $"A Riot guard lays down the shield and joins the Crowd (+{gained})" : "A Riot guard lays down the shield");
        }

        private void Cheer(Enemy e)
        {
            int heartache = _kit.ChampionView().TryGetValue("heartache", out var h) ? Convert.ToInt32(h) : 0;
            int brace = heartache * StoryConstants.MascotBracePerHeartache;
            if (brace <= 0) return;
            e.Brace += brace;
            Say($"The Mascot feeds on your Heartache: {brace} Brace", new Dictionary<string, object> { { "brace", brace } });
        }

        private void Jam()
        {
            for (int i = 0; i < StoryConstants.JammerUnplugsPerTurn; i++)
            {
                var entry = _kit.UnplugNewest();
                if (entry == null) return;
                Say($"The Jammer unplugs your {entry.Value.Name} (level {entry.Value.Level})",
                    new Dictionary<string, object> { { "effect", entry.Value.Name }, { "level", entry.Value.Level } });
            }
        }

        /// <summary>Le boss est tombé : ses secondes cibles partent avec lui.</summary>
        private void RetireCompanions()
        {
            foreach (var e in _host.Alive().Where(x => x.Def.SecondTarget).ToList())
            {
                e.Voice = 0;
                _host.SettleEnemy(e);
            }
        }
    }

    public static class MendViewExtensions
    {
        /// <summary>Ajoute à la vue de Mend les clés du Médiateur, seulement quand il est en jeu (les traces dorées n'en ont pas).</summary>
        public static Dictionary<string, object> WithMediator(this Dictionary<string, object> view, bool active, int voiceChanges)
        {
            if (!active) return view;
            view["mediator"] = true;
            view["voiceChanges"] = voiceChanges;
            return view;
        }
    }

    public static class CardDefExtensions
    {
        /// <summary>Marque une carte d'histoire : hors du pool de récompenses tant que l'affiche de l'histoire n'est pas gagnée.</summary>
        public static CardDef AsStory(this CardDef def)
        {
            def.Story = true;
            return def;
        }
    }
}
