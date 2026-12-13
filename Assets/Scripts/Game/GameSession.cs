using System;
using System.Collections.Generic;
using System.Linq;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>
    /// Une partie en cours : la run en carte, le déroulé automatique d'un combat (phase ennemie, tour suivant, fin de combat)
    /// et le journal des actions du joueur. La run étant déterministe, ce journal suffit à la reprendre après une fermeture de l'appli.
    /// </summary>
    public sealed class GameSession
    {
        public const int LogLimit = 8;
        private const string SaveVersion = "v3";
        private const string PreviousSaveVersion = "v2";
        private const string LegacySaveVersion = "v1";
        private const char LoadoutSeparator = ',';
        private const char FieldSeparator = '|';
        private const char ActionSeparator = ';';
        private const char ArgSeparator = ':';
        private const string NoTarget = "-";

        private readonly MapRun _run;
        private readonly string _champion;
        private readonly uint _seed;
        private readonly int? _startVoice;
        private readonly RunLoadout _loadout;
        private readonly bool _story;
        private readonly bool _storyCard;
        private readonly bool _challenge;
        private readonly bool _challenge2;
        private readonly HashSet<string> _offered = new HashSet<string>();
        private readonly List<string> _actions = new List<string>();
        private readonly List<string> _log = new List<string>();
        private bool _replaying;
        private GuideFlow _guide;

        public GameSession(uint seed, string champion, int? startVoice = null, RunLoadout loadout = null, bool story = false, bool storyCard = false, bool challenge = false, bool challenge2 = false)
        {
            _challenge2 = challenge2 && !story && !challenge;
            _challenge = challenge && !story;
            _story = story;
            _storyCard = storyCard;
            _seed = seed;
            _champion = champion;
            _startVoice = startVoice;
            _loadout = loadout ?? RunLoadout.None;
            _run = new MapRun(seed, champion, MapConfig.Playable(), startVoice: startVoice, loadout: _loadout, story: story, storyCard: storyCard, challenge: _challenge, challenge2: _challenge2);
        }

        /// <summary>Levé pour chaque événement de combat, hors reprise d'une sauvegarde ; le son s'y branche.</summary>
        public event Action<GameEvent> Heard;

        public MapRun Run => _run;
        /// <summary>Le fil du combat guidé en cours, ou null. Un combat guidé n'est ni rejoué ni sauvegardé.</summary>
        public GuideFlow Guide => _guide;
        public uint Seed => _seed;
        public string Champion => _champion;
        public bool Story => _story;
        public bool StoryCard => _storyCard;
        public bool Challenge => _challenge;
        public bool Challenge2 => _challenge2;
        /// <summary>Ce que la run a emporté du compte (vies, carte rare, or) ; reste le même après une reprise.</summary>
        public RunLoadout Loadout => _loadout;
        /// <summary>Cartes proposées pendant la run (récompenses, étal de Hock, cadeaux de halte) : elles comptent comme croisées.</summary>
        public IReadOnlyCollection<string> Offered => _offered;
        public IReadOnlyList<string> Log => _log;
        public int ActionCount => _actions.Count;

        // ---- sauvegarde -----------------------------------------------------

        public string Serialize() => string.Join(FieldSeparator.ToString(), SaveVersion, _seed, _champion, _startVoice?.ToString() ?? NoTarget, LoadoutText(_loadout), StoryText(), string.Join(ActionSeparator.ToString(), _actions));

        private static string LoadoutText(RunLoadout l) => string.Join(LoadoutSeparator.ToString(), l.Lives, l.ReserveLife, l.BonusLife, l.RareCard ? 1 : 0, l.StartGold);

        /// <summary>0 run normale, 1 run d'histoire, 2 run d'histoire avec la carte d'histoire du champion, 3 run de défi, 4 run du second défi.</summary>
        private string StoryText() => _challenge2 ? "4" : _challenge ? "3" : !_story ? "0" : _storyCard ? "2" : "1";

        private static RunLoadout ParseLoadout(string text)
        {
            var fields = text.Split(LoadoutSeparator);
            if (fields.Length != 5) return null;
            var n = new int[5];
            for (int i = 0; i < 5; i++) if (!int.TryParse(fields[i], out n[i]) || n[i] < 0) return null;
            return new RunLoadout { Lives = n[0], ReserveLife = n[1], BonusLife = n[2], RareCard = n[3] == 1, StartGold = n[4] };
        }

        /// <summary>Reprend une partie sauvegardée ; null si le texte est illisible ou ne se rejoue pas.</summary>
        public static GameSession Restore(string save)
        {
            if (string.IsNullOrEmpty(save)) return null;
            var parts = save.Split(FieldSeparator);
            bool legacy = parts.Length == 5 && parts[0] == LegacySaveVersion;
            bool previous = parts.Length == 6 && parts[0] == PreviousSaveVersion;
            if (!legacy && !previous && (parts.Length != 7 || parts[0] != SaveVersion)) return null;
            string mode = parts.Length == 7 ? parts[5] : "0";
            if (mode != "0" && mode != "1" && mode != "2" && mode != "3" && mode != "4") return null;
            if (!uint.TryParse(parts[1], out uint seed) || !Cards.Champions.ContainsKey(parts[2])) return null;
            var loadout = legacy ? RunLoadout.None : ParseLoadout(parts[4]);
            if (loadout == null) return null;
            int? voice = parts[3] == NoTarget ? (int?)null : int.Parse(parts[3]);
            var session = new GameSession(seed, parts[2], voice, loadout, mode == "1" || mode == "2", mode == "2", mode == "3", mode == "4");
            session._replaying = true;
            foreach (string action in parts[parts.Length - 1].Split(new[] { ActionSeparator }, StringSplitOptions.RemoveEmptyEntries))
                if (!session.Replay(action)) return null;
            session._replaying = false;
            session._log.Clear();
            return session;
        }

        private bool Replay(string action)
        {
            int cut = action.IndexOf(ArgSeparator);
            string name = cut < 0 ? action : action.Substring(0, cut);
            string arg = cut < 0 ? null : action.Substring(cut + 1);
            switch (name)
            {
                case "practice": return StartPractice();
                case "door": return ChooseDoor(int.Parse(arg));
                case "play": return Play(arg);
                case "end": return EndTurn();
                case "choose": return Choose(arg);
                case "claim": return ClaimReward(arg == NoTarget ? null : arg);
                case "rest": return Rest();
                case "cut": return Cut(arg);
                case "full": return FullRest();
                case "camp": return LeaveCampfire();
                case "buy": return Buy(int.Parse(arg));
                case "rehearse": return BuyRehearse(arg);
                case "leave": return LeaveStep();
                case "event": return ChooseEventOption(int.Parse(arg));
                case "pick": return PickEventCard(arg == NoTarget ? null : arg);
                case "remove": return EventRemoveCard(arg);
                case "hgift": return ChooseHaltGift(int.Parse(arg));
                case "hpick": return PickHaltCard(arg);
                case "hremove": return HaltRemoveCard(arg);
                case "hback": return BackToHaltGifts();
                case "hleave": return LeaveHalt();
                case "scene": return ChooseScene(arg);
                default: return false;
            }
        }

        private bool Play(string arg)
        {
            var parts = arg.Split(ArgSeparator);
            return PlayCard(parts[0], parts.Length > 1 && parts[1] != NoTarget ? parts[1] : null);
        }

        // ---- actions --------------------------------------------------------

        private bool Done(bool ok, string token)
        {
            if (!ok) return false;
            _actions.Add(token);
            SettleCombat();
            CollectOffered();
            return true;
        }

        private void CollectOffered()
        {
            foreach (string id in _run.RewardChoices) _offered.Add(id);
            foreach (var item in _run.Shop) _offered.Add(item.CardId);
        }

        private void SettleCombat()
        {
            if (_run.Stage == MapStage.Combat && _run.Combat.Result != null && !_run.Guided) _run.FinishCombat();
        }

        private void Say(IEnumerable<GameEvent> events)
        {
            if (_replaying) return;
            var list = events as IList<GameEvent> ?? events.ToList();
            if (_guide != null && _run.Stage == MapStage.Combat) _guide.Feed(list, _run.Combat.Snapshot().Turn);
            foreach (var e in list) Heard?.Invoke(e);
            foreach (var e in list.Where(e => !string.IsNullOrEmpty(e.Text)))
            {
                _log.Add(e.Text);
                if (_log.Count > LogLimit) _log.RemoveAt(0);
            }
        }

        public bool StartPractice()
        {
            bool ok = Done(_run.StartPractice(), "practice");
            if (ok && _run.Stage == MapStage.Combat) Say(_run.Combat.OpeningEvents);
            return ok;
        }

        /// <summary>Lance le combat guidé du champion, avec son script ; faux si le champion n'en a pas.</summary>
        public bool StartGuided()
        {
            var script = Guides.Of(_champion);
            if (script == null || !_run.StartGuidedPractice(script)) return false;
            _guide = new GuideFlow(script.Steps);
            Say(_run.Combat.OpeningEvents);
            return true;
        }

        public bool ChooseDoor(int index)
        {
            bool ok = Done(_run.ChooseDoor(index), $"door{ArgSeparator}{index}");
            if (ok && _run.Stage == MapStage.Combat) Say(_run.Combat.OpeningEvents);
            return ok;
        }

        public bool PlayCard(string uid, string targetUid = null)
        {
            if (_run.Stage != MapStage.Combat) return false;
            var result = _run.Combat.PlayCard(uid, targetUid);
            if (!result.Ok) return false;
            Say(result.Events);
            return Done(true, $"play{ArgSeparator}{uid}{ArgSeparator}{targetUid ?? NoTarget}");
        }

        /// <summary>Finit le tour : mesure, phase ennemie, tour suivant.</summary>
        public bool EndTurn()
        {
            if (_run.Stage != MapStage.Combat) return false;
            var combat = _run.Combat;
            var ended = combat.EndTurn();
            if (!ended.Ok) return false;
            Say(ended.Events);
            if (combat.Result == null)
            {
                var enemies = combat.EnemyPhase();
                Say(enemies.Events);
                if (combat.Result == null) Say(combat.StartTurn().Events);
            }
            return Done(true, "end");
        }

        public bool Choose(string uid)
        {
            if (_run.Stage != MapStage.Combat) return false;
            var result = _run.Combat.Choose(uid);
            if (!result.Ok) return false;
            Say(result.Events);
            return Done(true, $"choose{ArgSeparator}{uid}");
        }

        public bool ClaimReward(string cardId = null) => Done(_run.ClaimReward(cardId), $"claim{ArgSeparator}{cardId ?? NoTarget}");
        public bool Rest() => Done(_run.Rest(), "rest");
        public bool Cut(string cardId) => Done(_run.Cut(cardId), $"cut{ArgSeparator}{cardId}");
        public bool FullRest() => Done(_run.FullRest(), "full");
        public bool LeaveCampfire() => Done(_run.LeaveCampfire(), "camp");
        public bool Buy(int index) => Done(_run.Buy(index), $"buy{ArgSeparator}{index}");
        public bool BuyRehearse(string uid) => Done(_run.BuyRehearse(uid), $"rehearse{ArgSeparator}{uid}");
        public bool LeaveStep() => Done(_run.LeaveStep(), "leave");
        public bool ChooseEventOption(int index) => Done(_run.ChooseEventOption(index), $"event{ArgSeparator}{index}");
        public bool PickEventCard(string cardId) => Done(_run.PickEventCard(cardId), $"pick{ArgSeparator}{cardId ?? NoTarget}");
        public bool EventRemoveCard(string uid) => Done(_run.EventRemoveCard(uid), $"remove{ArgSeparator}{uid}");
        public bool ChooseHaltGift(int index) => Done(_run.ChooseHaltGift(index), $"hgift{ArgSeparator}{index}");
        public bool PickHaltCard(string cardId) => Done(_run.PickHaltCard(cardId), $"hpick{ArgSeparator}{cardId}");
        public bool HaltRemoveCard(string uid) => Done(_run.HaltRemoveCard(uid), $"hremove{ArgSeparator}{uid}");
        public bool BackToHaltGifts() => Done(_run.BackToHaltGifts(), "hback");
        public bool LeaveHalt() => Done(_run.LeaveHalt(), "hleave");
        public bool ChooseScene(string effect) => Done(_run.ChooseScene(effect), $"scene{ArgSeparator}{effect}");
    }
}
