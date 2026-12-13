using System.Collections.Generic;
using System.Linq;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    public sealed class SceneBubble { public string Who, Line; }
    public sealed class ScenePanel { public int Number; public SceneBubble[] Bubbles; }
    public sealed class SceneChoice { public string Line, Effect; }
    public sealed class SceneData { public ScenePanel[] Panels; public SceneChoice[] Choices; }

    /// <summary>Une réplique à jouer : le dossier de l'orateur sous Resources/Voix et l'id du clip.</summary>
    public readonly struct SceneClip
    {
        public readonly string Speaker, Id;
        public SceneClip(string speaker, string id) { Speaker = speaker; Id = id; }
    }

    /// <summary>Un phylactère : sa case, qui parle, ce qu'il dit.</summary>
    public readonly struct SceneBeat
    {
        public readonly int Panel;
        public readonly string Who, Line;
        public SceneBeat(int panel, string who, string line) { Panel = panel; Who = who; Line = line; }
        /// <summary>Une réplique entre parenthèses est une didascalie : en italique, sans guillemets, sans voix.</summary>
        public bool IsDirection => Line.Trim().StartsWith("(") && Line.Trim().EndsWith(")");
    }

    /// <summary>Les scènes de BD des histoires (proto : storyScenes.data.js, storyLogic.js, storyVoice.js).</summary>
    public static partial class StoryScenes
    {
        public const int PauseBetweenBubblesMs = 450;

        private static readonly Dictionary<string, string> SpeakerFolders = new Dictionary<string, string>
        {
            ["nightjar"] = "nightjar", ["the sound engineer"] = "sound_engineer", ["the exhumer"] = "exhumer", ["the smelter"] = "smelter",
            ["the repo man"] = "repo_man", ["the sergeant"] = "riot_sergeant", ["the mediator"] = "mediator", ["the mascot"] = "mascot",
            ["the curfew warden"] = "curfew_warden", ["the parade marshal"] = "parade_marshal", ["the jammer"] = "jammer",
            ["sorrel"] = "sorrel", ["marta"] = "marta", ["nuala"] = "nuala", ["the girl"] = "girl", ["dorsey"] = "dorsey", ["fen"] = "fen",
            ["coby"] = "coby", ["rattle"] = "rattle", ["old gasket"] = "gasket", ["hollis"] = "hollis", ["tamsin"] = "tamsin",
            ["young guard"] = "young_guard", ["brask"] = "brask", ["ottilie"] = "ottilie", ["old trader"] = "trader", ["moth"] = "moth",
            ["his sister"] = "sister", ["ebbe"] = "ebbe", ["wenna"] = "wenna", ["voice from block seven"] = "block7", ["hobb"] = "hobb",
            ["nib"] = "nib", ["lag"] = "lag", ["shunt"] = "shunt", ["reed"] = "reed", ["the drill instructor"] = "drill_instructor",
        };

        /// <summary>La scène 1 ou 2 d'un champion, ou null.</summary>
        public static SceneData Of(string champion, int number) =>
            Data.TryGetValue(champion, out var list) && number >= 1 && number <= list.Length ? list[number - 1] : null;

        public static List<SceneBeat> Beats(SceneData scene) =>
            scene.Panels.SelectMany(p => p.Bubbles.Select(b => new SceneBeat(p.Number, b.Who, b.Line))).ToList();

        /// <summary>Ce que la réponse donne, en mots simples.</summary>
        public static string EffectLabel(string effect)
        {
            switch (effect)
            {
                case "card": return "+ a card";
                case "rare": return "+ a rare card";
                case "heal": return $"heal {StoryConstants.HealPercent}%";
                case "gold": return $"+ {StoryConstants.Gold} gold";
                default: return "";
            }
        }

        private static string ClipId(string champion, int scene, int n) => $"story_{champion}_s{scene}_{n:00}";

        /// <summary>Le clip d'une réplique, null pour une didascalie ou un personnage muet.</summary>
        public static SceneClip? Clip(string champion, int scene, int n, SceneBeat beat)
        {
            if (beat.IsDirection) return null;
            string key = beat.Who.Trim().ToLowerInvariant();
            if (key == champion) return new SceneClip(champion, ClipId(champion, scene, n));
            return SpeakerFolders.TryGetValue(key, out var folder) ? new SceneClip(folder, ClipId(champion, scene, n)) : (SceneClip?)null;
        }

        /// <summary>Clip d'une réponse : doublée par le champion, numérotée après les phylactères.</summary>
        public static SceneClip AnswerClip(string champion, int scene, int beatCount, int choice) =>
            new SceneClip(champion, ClipId(champion, scene, beatCount + choice + 1));
    }
}
