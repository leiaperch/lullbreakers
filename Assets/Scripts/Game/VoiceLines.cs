using System;
using System.Collections.Generic;
using System.Linq;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>Contexte d'un événement de combat pour choisir une réplique (le port de `ctx` de voiceLines.js).</summary>
    public sealed class SpeechContext
    {
        public string Champion = "rasp";
        public Dictionary<string, string> Enemies = new Dictionary<string, string>();
        public string Ally;
        public int Voice = 99, Choir, Crowd, Played, Turn;
        public bool LowSaid;
        public double Now;
        public double? ChoirSaidAt;
        public int ScrapSaidTurn = -1, FallSaidTurn = -1;
    }

    /// <summary>Quelle réplique appelle un événement de combat : groupes, priorités et rythme du proto (src/audio/voiceLines.js). Sans son : le texte seul s'affiche en bulle.</summary>
    public static partial class VoiceLines
    {
        public const int LowVoice = 15, ChoirLineMin = 5, RallyChantMinCrowd = 5, BodgeChainAt = 4;
        public const double ChoirRepeatSeconds = 20.0;

        private static readonly string[] Champions = { "rasp", "keena", "lathe", "bodge", "rally", "fray", "tarry", "crank", "pager", "silt" };

        /// <summary>Niveau minimal d'un Unplug de Pager, Starlight minimale d'une chute de Tarry, Heartache du Cri et de la jauge pleine de Fray.</summary>
        public const int PagerUnplugMinLevel = 2, TarryFallMin = 6, FrayFullAt = 10, FrayScreamMin = 5;

        private static readonly Dictionary<string, string> FrayCards = new Dictionary<string, string> { { "catharsis", "fray_catharsis" }, { "kitDrummer", "fray_kit" }, { "moth", "fray_moth" } };
        private static readonly Dictionary<string, string> TarryCards = new Dictionary<string, string> { { "ebbe", "tarry_ebbe" }, { "wenna", "tarry_wenna" } };
        private static readonly Dictionary<string, string> CrankCards = new Dictionary<string, string> { { "sampled", "crank_sampled" }, { "nib", "crank_nib" }, { "hobbDriver", "crank_hobb" } };
        private static readonly Dictionary<string, string> PagerCards = new Dictionary<string, string> { { "shunt", "pager_shunt" }, { "lag", "pager_lag" } };
        private static readonly string[] PagerEnemyEffects = { "lowPass", "bitcrush", "gate" };
        private static readonly Dictionary<string, string> SiltCards = new Dictionary<string, string> { { "lowTide", "silt_lowtide" }, { "backDoor", "silt_backdoor" } };

        private static readonly Dictionary<string, string> EnemySpeaker = new Dictionary<string, string>
        {
            { "patrolRecruit", "recruit" }, { "curfewSiren", "siren" }, { "whistleSergeant", "sergeant" }, { "bailiff", "bailiff" },
        };

        private static readonly Dictionary<string, string> ActSuffix = new Dictionary<string, string>
        {
            { "attack", "attack" }, { "attackBrace", "brace" }, { "lull", "lull" }, { "whistle", "whistle" }, { "seize", "seize" }, { "eviction", "eviction" },
        };

        private static readonly Dictionary<string, string> LatheCards = new Dictionary<string, string>
        {
            { "fen", "lathe_fen" }, { "dorsey", "lathe_dorsey" }, { "pullTheLever", "lathe_run" }, { "walkout", "lathe_walkout" },
        };

        /// <summary>Variantes qui nomment leur champion : seul celui-là peut les tirer.</summary>
        private static readonly Dictionary<string, string> ChampionOnly = new Dictionary<string, string>
        {
            { "nightjar_play_01", "rasp" }, { "nightjar_win_01", "rasp" },
        };

        public static readonly Dictionary<string, string> SpeakerNames = new Dictionary<string, string>
        {
            { "rasp", "Rasp" }, { "keena", "Keena" }, { "lathe", "Lathe" }, { "bodge", "Bodge" }, { "rally", "Rally" }, { "nightjar", "Nightjar" },
            { "recruit", "Patrol Recruit" }, { "siren", "Curfew Siren" }, { "sergeant", "Whistle Sergeant" }, { "bailiff", "The Bailiff" },
            { "hock", "Hock" }, { "fray", "Fray" }, { "tarry", "Tarry" }, { "crank", "Crank" }, { "pager", "Pager" }, { "silt", "Silt" }, { "reed", "Reed" }, { "drill_instructor", "Drill Instructor" },
        };

        public static string SpeakerOf(string id) => id.Substring(0, id.IndexOf('_'));

        public static bool IsChampion(string speaker) => Array.IndexOf(Champions, speaker) >= 0;

        /// <summary>Défini de l'ennemi (id) qui parle sous ce nom, ou null.</summary>
        public static string EnemyOf(string speaker) => EnemySpeaker.FirstOrDefault(p => p.Value == speaker).Key;

        private static T Dat<T>(GameEvent e, string key)
        {
            try { return e.Get<T>(key); }
            catch (InvalidCastException) { return default; }
        }

        private static string Foe(GameEvent e, string key, string suffix, SpeechContext c)
        {
            string uid = Dat<string>(e, key);
            return uid != null && c.Enemies.TryGetValue(uid, out string def) && EnemySpeaker.TryGetValue(def, out string who) ? $"{who}_{suffix}" : null;
        }

        /// <summary>Groupe de répliques d'un événement, ou null. `combatStart` est fabriqué par l'interface.</summary>
        public static string GroupFor(GameEvent e, SpeechContext c)
        {
            string ch = c.Champion;
            string group = Common(e, c, ch) ?? (Array.IndexOf(Champions, ch) >= 0 ? Own(e, c, ch) : null);
            if (group == null) return null;
            foreach (string other in Champions)
                if (other != ch && group.StartsWith(other + "_", StringComparison.Ordinal)) return null;
            return Rules.ContainsKey(group) ? group : null;
        }

        private static string Common(GameEvent e, SpeechContext c, string ch)
        {
            switch (e.Type)
            {
                case "combatStart":
                    var ids = c.Enemies.Values;
                    return ids.Contains("whistleSergeant") ? $"{ch}_vs_sergeant" : ids.Contains("bailiff") ? $"{ch}_vs_bailiff" : $"{ch}_start";
                case "hit":
                    if (Dat<bool>(e, "ally")) return c.Ally == "nightjar" ? "nightjar_hurt" : null;
                    if (Dat<int>(e, "amount") - Dat<int>(e, "absorbed") <= 0) return null;
                    return c.Voice < LowVoice && !c.LowSaid ? $"{ch}_low" : $"{ch}_hurt";
                case "damage": return Dat<int>(e, "amount") - Dat<int>(e, "absorbed") > 0 ? Foe(e, "target", "hurt", c) : null;
                case "enemyDown": return Foe(e, "target", "down", c);
                case "enemyAct":
                    return ActSuffix.TryGetValue(Dat<string>(e, "kind") ?? "", out string suffix) ? Foe(e, "enemy", suffix, c) : null;
                case "summon": return "recruit_called";
                case "allyEnter": return Dat<string>(e, "cardId") == "nightjar" ? "nightjar_play" : null;
                case "allyAct": return c.Ally == "nightjar" ? "nightjar_turn" : null;
                case "allyDown": return c.Ally == "nightjar" ? "nightjar_down" : null;
                case "victory": return $"{ch}_win";
                case "defeat": return c.Enemies.Values.Contains("bailiff") ? "bailiff_player_down" : $"{ch}_lose";
                default: return null;
            }
        }

        private static string Own(GameEvent e, SpeechContext c, string ch)
        {
            string card = Dat<string>(e, "cardId");
            switch (ch)
            {
                case "rasp":
                    if (e.Type == "goLoud") return "rasp_go_loud";
                    if (e.Type == "fullBar") return "rasp_full_bar";
                    if (e.Type != "play") return null;
                    return card == "gravy" ? "rasp_gravy" : card == "nightjar" ? "rasp_nightjar" : Dat<string>(e, "posture") == "quiet" ? "rasp_quiet" : null;
                case "keena":
                    if (e.Type == "fullBar") return "keena_full_bar";
                    if (e.Type == "play") return card == "sorrel" ? "keena_sorrel" : card == "nuala" ? "keena_nuala" : "keena_play";
                    if (e.Type != "requiem") return null;
                    bool recent = c.ChoirSaidAt.HasValue && c.Now - c.ChoirSaidAt.Value < ChoirRepeatSeconds;
                    return c.Choir >= ChoirLineMin && !recent ? "keena_choir" : "keena_requiem";
                case "lathe":
                    if (e.Type == "play") return LatheCards.TryGetValue(card ?? "", out string g) ? g : Dat<string>(e, "fate") == "machine" ? "lathe_play" : null;
                    return e.Type == "machineIn" && Dat<int>(e, "slot") >= Dat<int>(e, "slots") && !Dat<bool>(e, "displaced") ? "lathe_machine_full" : null;
                case "bodge":
                    if (e.Type == "play") return card == "rattle" ? "bodge_rattle" : card == "oldGasket" ? "bodge_gasket" : c.Played == BodgeChainAt ? "bodge_chain" : null;
                    if (e.Type == "smash") return Dat<bool>(e, "floor") ? "bodge_floor" : "bodge_smash";
                    return e.Type == "scrap" && c.ScrapSaidTurn != c.Turn ? "bodge_scrap" : null;
                case "fray":
                    switch (e.Type)
                    {
                        case "play": return Pick(FrayCards, card);
                        case "heartache":
                            int gained = Dat<int>(e, "gained"), heartache = Dat<int>(e, "heartache");
                            return gained > 0 && heartache - gained < FrayFullAt && heartache >= FrayFullAt ? "fray_full" : null;
                        case "scream": return Dat<int>(e, "spent") >= FrayScreamMin ? "fray_scream" : null;
                        default: return null;
                    }
                case "tarry":
                    switch (e.Type)
                    {
                        case "play": return Pick(TarryCards, card);
                        case "starFall": return Dat<int>(e, "starlight") >= TarryFallMin ? "tarry_fall" : null;
                        case "skyShift": return Dat<int>(e, "moved") > 0 ? (Dat<string>(e, "dir") == "rewind" ? "tarry_rewind" : Dat<string>(e, "dir") == "slow" ? "tarry_slow" : null) : null;
                        case "skyFull": return "tarry_skyfull";
                        default: return null;
                    }
                case "crank":
                    switch (e.Type)
                    {
                        case "play": return Pick(CrankCards, card);
                        case "sample": return "crank_sample";
                        case "remix": return Dat<string>(e, "source") == "nib" ? null : "crank_remix";
                        default: return null;
                    }
                case "pager":
                    switch (e.Type)
                    {
                        case "play": return Pick(PagerCards, card);
                        case "plug": return Array.IndexOf(PagerEnemyEffects, Dat<string>(e, "effect")) >= 0 ? "pager_plug" : null;
                        case "unplug": return Dat<int>(e, "level") >= PagerUnplugMinLevel ? "pager_unplug" : null;
                        case "rackFull": return "pager_rackfull";
                        default: return null;
                    }
                case "silt":
                    switch (e.Type)
                    {
                        case "play": return Pick(SiltCards, card) ?? (card != null && Cards.ById.TryGetValue(card, out CardDef def) && def.Heavy ? "silt_heavy" : null);
                        case "bog": return "silt_bog";
                        default: return null;
                    }
                default:
                    switch (e.Type)
                    {
                        case "play": return card == "tamsin" ? "rally_tamsin" : card == "hollis" ? "rally_hollis" : null;
                        case "dismiss": return "rally_join";
                        case "fall": return c.FallSaidTurn == c.Turn ? null : "rally_fall";
                        case "lift": return "rally_lift";
                        case "chant": return c.Crowd >= RallyChantMinCrowd ? "rally_chant" : null;
                        default: return null;
                    }
            }
        }

        private static string Pick(Dictionary<string, string> groups, string card) => card != null && groups.TryGetValue(card, out string group) ? group : null;

        /// <summary>Réplique de la suite, dite quand la première s'efface.</summary>
        public static string FollowUp(string group, SpeechContext c)
        {
            if (group == "rasp_win") return c.Ally == "nightjar" ? "nightjar_win" : null;
            if (group == "rasp_nightjar") return "nightjar_play";
            if (group == "sergeant_whistle") return "recruit_called";
            if (group.EndsWith("_vs_sergeant", StringComparison.Ordinal)) return "sergeant_start";
            if (!group.EndsWith("_vs_bailiff", StringComparison.Ordinal)) return null;
            string next = $"bailiff_start_{group.Substring(0, group.IndexOf('_'))}";
            return Rules.ContainsKey(next) ? next : null;
        }

        /// <summary>Variantes jouables d'un groupe pour ce champion.</summary>
        public static List<(string Id, string Text)> Variants(string group, string champion) =>
            Rows.Where(r => r.Id.Substring(0, r.Id.Length - 3) == group || r.Id == group)
                .Where(r => !ChampionOnly.TryGetValue(r.Id, out string owner) || owner == champion).ToList();
    }
}
