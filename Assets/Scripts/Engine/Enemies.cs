using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    public static class IntentKind
    {
        public const string Attack = "attack";
        public const string AttackBrace = "attackBrace";
        public const string Lull = "lull";
        public const string Sweep = "sweep";
        public const string Cadence = "cadence";
        public const string Brace = "brace";
        public const string Static = "static";
        public const string Mute = "mute";
        public const string Whistle = "whistle";
        public const string Seize = "seize";
        public const string Eviction = "eviction";
        public const string Windup = "windup";
        public const string Idle = "idle";
        public const string AttackLost = "attackLost";
    }

    /// <summary>L'intention d'un ennemi pour son prochain tour. `To` : "self", "all" ou "others" pour un Brace.</summary>
    public sealed class Intent
    {
        public string Kind;
        public int Amount;
        public int Times = 1;
        public int Brace;
        public string To;
        public bool All;
        public string Ally;

        public static Intent Of(string kind, int amount = 0, int times = 1, int brace = 0, string to = null, bool all = false)
        {
            return new Intent { Kind = kind, Amount = amount, Times = times, Brace = brace, To = to, All = all };
        }
    }

    /// <summary>Définition d'un ennemi : la boucle `Loop` se répète dans l'ordre.</summary>
    public sealed class EnemyDef
    {
        public string Id;
        public string Name;
        public int Voice;
        public string Image;
        public string Sound;
        public IReadOnlyList<Intent> Loop;
        public bool CallsAllies;
        public string CallId;
        public int EvictionBelow;
        public bool Muffles;
        public bool Boss;
    }

    /// <summary>Un ennemi en combat.</summary>
    public sealed class Enemy
    {
        public string Uid;
        public EnemyDef Def;
        public int Voice;
        public int MaxVoice;
        public int Brace;
        public int Crack;
        public int Mute;
        public int Cadence;
        public int Cursor;
        public Intent Intent;
        public string Target = "player";
        public bool TargetDrawn;
        public bool EvictionDone;
        public bool Dead;
    }

    public readonly struct EnemySpec
    {
        public readonly string Id;
        public readonly int? Voice;

        public EnemySpec(string id, int? voice = null)
        {
            Id = id;
            Voice = voice;
        }

        public static implicit operator EnemySpec(string id) => new EnemySpec(id);
    }

    public static class Enemies
    {
        public static readonly Intent WhistleIntent = Intent.Of(IntentKind.Whistle);
        public static readonly Intent EvictionIntent = Intent.Of(IntentKind.Eviction);

        private static readonly EnemyDef[] Defs =
        {
            new EnemyDef
            {
                Id = "patrolRecruit", Name = "Patrol Recruit", Voice = 22, Image = "patrol_recruit_zine_a", Sound = "whistle",
                Loop = new[] { Intent.Of(IntentKind.Attack, 10), Intent.Of(IntentKind.AttackBrace, 7, brace: 5) },
            },
            new EnemyDef
            {
                Id = "curfewSiren", Name = "Curfew Siren", Voice = 26, Image = "curfew_siren_zine_a", Sound = "siren",
                Loop = new[] { Intent.Of(IntentKind.Lull, 1), Intent.Of(IntentKind.Attack, 11) },
            },
            new EnemyDef
            {
                Id = "whistleSergeant", Name = "Whistle Sergeant", Voice = 60, Image = "whistle_sergeant_zine_a",
                Sound = "doubleWhistle", CallsAllies = true, CallId = "patrolRecruit",
                Loop = new[] { Intent.Of(IntentKind.Attack, 14) },
            },
            new EnemyDef
            {
                Id = "bailiff", Name = "The Bailiff", Voice = 160, Image = "bailiff_zine_b", Sound = "stamp",
                EvictionBelow = Constants.BailiffEvictionBelow, Boss = true,
                Loop = new[] { Intent.Of(IntentKind.Attack, 18), Intent.Of(IntentKind.Attack, 18), Intent.Of(IntentKind.Seize) },
            },
            new EnemyDef
            {
                Id = "loudspeakerPost", Name = "Loudspeaker Post", Voice = 30, Image = "loudspeaker_post_zine_a", Sound = "announce",
                Loop = new[] { Intent.Of(IntentKind.Static, 1), Intent.Of(IntentKind.Attack, 9) },
            },
            new EnemyDef
            {
                Id = "leashedHound", Name = "Leashed Hound", Voice = 16, Image = "leashed_hound_zine_a", Sound = "chain",
                Loop = new[] { Intent.Of(IntentKind.Attack, 4, times: 2) },
            },
            new EnemyDef
            {
                Id = "lineOverseer", Name = "Line Overseer", Voice = 40, Image = "line_overseer_zine_a", Sound = "punchClock",
                Loop = new[] { Intent.Of(IntentKind.Brace, 8, to: "all"), Intent.Of(IntentKind.Attack, 11) },
            },
            new EnemyDef
            {
                Id = "stampingPress", Name = "Stamping Press", Voice = 50, Image = "stamping_press_zine_a", Sound = "press",
                Loop = new[] { Intent.Of(IntentKind.Windup), Intent.Of(IntentKind.Windup), Intent.Of(IntentKind.Attack, 30) },
            },
            new EnemyDef
            {
                Id = "shiftBell", Name = "Shift Bell", Voice = 28, Image = "shift_bell_zine_a", Sound = "bell",
                Loop = new[] { Intent.Of(IntentKind.Lull, 1), Intent.Of(IntentKind.Cadence, 2, all: true) },
            },
            new EnemyDef
            {
                Id = "riotSquad", Name = "Riot Squad", Voice = 38, Image = "riot_squad_zine_a", Sound = "shields",
                Loop = new[] { Intent.Of(IntentKind.Brace, 8, to: "self"), Intent.Of(IntentKind.Attack, 15) },
            },
            new EnemyDef
            {
                Id = "smileOfficer", Name = "Smile Officer", Voice = 45, Image = "smile_officer_zine_b", Sound = "laugh",
                Loop = new[] { Intent.Of(IntentKind.Mute, 1), Intent.Of(IntentKind.Attack, 14) },
            },
            new EnemyDef
            {
                Id = "announcer", Name = "Announcer", Voice = 40, Image = "announcer_zine_a", Sound = "attention",
                Loop = new[] { Intent.Of(IntentKind.Static, 1), Intent.Of(IntentKind.Lull, 1) },
            },
            new EnemyDef
            {
                Id = "soundBaffle", Name = "Sound Baffle", Voice = 60, Image = "sound_baffle_zine_a", Sound = "muffled", Muffles = true,
                Loop = new[] { Intent.Of(IntentKind.Brace, 15, to: "others") },
            },
            new EnemyDef
            {
                Id = "guardCaptain", Name = "Guard Captain", Voice = 55, Image = "guard_captain_zine_a", Sound = "boots",
                Loop = new[] { Intent.Of(IntentKind.Attack, 18), Intent.Of(IntentKind.Brace, 10, to: "self") },
            },
        };

        public static readonly IReadOnlyDictionary<string, EnemyDef> ById = Defs.ToDictionary(d => d.Id);

        /// <summary>Les trois combats fixes du premier prototype, gardés pour les tests.</summary>
        public static readonly IReadOnlyList<string[]> ClassicEncounters = new[]
        {
            new[] { "patrolRecruit", "curfewSiren" },
            new[] { "whistleSergeant", "patrolRecruit" },
            new[] { "bailiff" },
        };

        /// <summary>Les combats entre lesquels une run tire : un lot par combat, dans l'ordre.</summary>
        public static readonly IReadOnlyList<string[][]> EncounterPools = new[]
        {
            new[]
            {
                new[] { "patrolRecruit", "curfewSiren" },
                new[] { "leashedHound", "leashedHound" },
                new[] { "loudspeakerPost", "patrolRecruit" },
                new[] { "smileOfficer", "leashedHound" },
                new[] { "stampingPress", "leashedHound" },
            },
            new[]
            {
                new[] { "whistleSergeant", "patrolRecruit" },
                new[] { "riotSquad", "shiftBell", "patrolRecruit" },
                new[] { "lineOverseer", "stampingPress" },
                new[] { "guardCaptain", "loudspeakerPost", "leashedHound" },
                new[] { "soundBaffle", "leashedHound", "leashedHound" },
                new[] { "announcer", "smileOfficer", "riotSquad" },
            },
            new[] { new[] { "bailiff" } },
        };

        /// <summary>Libellé en anglais d'une intention ; `damage` est la valeur d'attaque déjà modifiée.</summary>
        public static string IntentText(Intent intent, int damage = 0)
        {
            switch (intent.Kind)
            {
                case IntentKind.Attack: return intent.Times > 1 ? $"Attack {damage}×{intent.Times}" : $"Attack {damage}";
                case IntentKind.AttackBrace: return $"Attack {damage} and Brace {intent.Brace}";
                case IntentKind.Lull: return $"Lull {intent.Amount}";
                case IntentKind.Whistle: return "Whistle: calls a Patrol Recruit";
                case IntentKind.Seize: return "Seize: Burn a card from your last hand";
                case IntentKind.Eviction: return "Eviction Notice: 2 Static in your discard";
                case IntentKind.Sweep: return "Sweep: removes all your Brace";
                case IntentKind.Cadence: return intent.All ? $"Cadence {intent.Amount} to all enemies" : $"Cadence {intent.Amount}";
                case IntentKind.Brace: return $"Brace {intent.Amount}{BraceTargetText(intent.To)}";
                case IntentKind.Static: return $"Static: {intent.Amount} Static in your discard";
                case IntentKind.Windup: return "Winding up";
                case IntentKind.Idle: return "Holds still";
                case IntentKind.AttackLost:
                    return $"Attack lost: {intent.Ally ?? "the ally"} is down{(intent.Brace > 0 ? $" and Brace {intent.Brace}" : "")}";
                case IntentKind.Mute: return $"Mute {intent.Amount} on you";
                default: return intent.Kind;
            }
        }

        private static string BraceTargetText(string to)
        {
            switch (to)
            {
                case "all": return " to all enemies";
                case "others": return " to the others";
                default: return "";
            }
        }
    }
}
