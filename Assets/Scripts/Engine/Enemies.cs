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
        public const string TotalLull = "totalLull";
        public const string Slag = "slag";
        public const string Hidden = "hidden";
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
        /// <summary>Effet joué juste avant l'attaque, dans le même tour (Static ou Lull du boss final).</summary>
        public Intent Also;

        public static Intent Of(string kind, int amount = 0, int times = 1, int brace = 0, string to = null, bool all = false)
        {
            return new Intent { Kind = kind, Amount = amount, Times = times, Brace = brace, To = to, All = all };
        }

        /// <summary>Une copie de cette intention avec un autre montant.</summary>
        public Intent WithAmount(int amount) => new Intent { Kind = Kind, Amount = amount, Times = Times, Brace = Brace, To = To, All = All, Ally = Ally, Also = Also };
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
        /// <summary>Deux ennemis qui parlent à l'unisson : leurs attaques comptent double tant que les deux vivent, le survivant gagne Cadence.</summary>
        public bool Unison;
        /// <summary>Nombre de cartes sous lequel l'ennemi gagne `WatchCadence` à la fin du tour du joueur ; 0 = ne regarde pas.</summary>
        public int WatchCards;
        public int WatchCadence;
        /// <summary>Gagne 1 Heat au début de chaque tour ennemi ; ses attaques font +1 par Heat.</summary>
        public bool Heats;
        /// <summary>Tous les N tours, Slag remplace l'intention ; 0 = jamais.</summary>
        public int SlagEvery;
        /// <summary>Phases d'un boss, de la plus haute Voice à la plus basse ; null = aucune.</summary>
        public IReadOnlyList<PhaseDef> Phases;
        /// <summary>Cible qui reste à côté de son boss : on la frappe, elle n'agit jamais et part avec lui.</summary>
        public bool SecondTarget;
    }

    /// <summary>Une phase : elle commence quand la Voice tombe sous la phase précédente (`FromVoice` : Voice minimale de la phase).</summary>
    public sealed class PhaseDef
    {
        public string Name;
        public int FromVoice;
        public IReadOnlyList<Intent> Loop;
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
        public int Heat;
        public int Phase;
        public int Planned;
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
        public static readonly Intent SlagIntent = Intent.Of(IntentKind.Slag, 2);
        public const int SpokespeopleCadence = 4;
        public const int HeatPerFullBar = 2;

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
                Id = "cleanUpA", Name = "Clean-Up Crew", Voice = 35, Image = "cleanup_crew_a_zine_a", Sound = "pressureWash",
                Loop = new[] { Intent.Of(IntentKind.Sweep), Intent.Of(IntentKind.Attack, 10) },
            },
            new EnemyDef
            {
                Id = "cleanUpB", Name = "Clean-Up Crew", Voice = 35, Image = "cleanup_crew_b_zine_a", Sound = "pressureWash",
                Loop = new[] { Intent.Of(IntentKind.Attack, 10), Intent.Of(IntentKind.Sweep) },
            },
            new EnemyDef
            {
                Id = "quotaForeman", Name = "Quota Foreman", Voice = 85, Image = "quota_foreman_zine_a", Sound = "stopwatch",
                WatchCards = 3, WatchCadence = 3,
                Loop = new[] { Intent.Of(IntentKind.Attack, 10) },
            },
            new EnemyDef
            {
                Id = "assemblyLine", Name = "Assembly Line", Voice = 90, Image = "assembly_line_zine_a", Sound = "conveyor",
                Loop = new[] { Intent.Of(IntentKind.Attack, 8), Intent.Of(IntentKind.Static, 1), Intent.Of(IntentKind.Sweep) },
            },
            new EnemyDef
            {
                Id = "spokespeopleA", Name = "Spokesperson", Voice = 70, Image = "spokespeople_a_zine_a", Sound = "unisonVoice", Unison = true,
                Loop = new[] { Intent.Of(IntentKind.Attack, 6), Intent.Of(IntentKind.Static, 1) },
            },
            new EnemyDef
            {
                Id = "spokespeopleB", Name = "Spokesperson", Voice = 70, Image = "spokespeople_b_zine_a", Sound = "unisonVoice", Unison = true,
                Loop = new[] { Intent.Of(IntentKind.Attack, 6), Intent.Of(IntentKind.Static, 1) },
            },
            new EnemyDef
            {
                Id = "silencer", Name = "The Silencer", Voice = 110, Image = "silencer_zine_a", Sound = "cutOut",
                Loop = new[] { Intent.Of(IntentKind.Attack, 12), Intent.Of(IntentKind.Attack, 12), Intent.Of(IntentKind.TotalLull, 2) },
            },
            new EnemyDef
            {
                Id = "furnaceWarden", Name = "The Furnace Warden", Voice = 180, Image = "furnace_warden_zine_a", Sound = "furnace",
                Boss = true, Heats = true, SlagEvery = 4,
                Loop = new[] { Intent.Of(IntentKind.Attack, 9), Intent.Of(IntentKind.AttackBrace, 6, brace: 10) },
            },
            new EnemyDef
            {
                Id = "theLull", Name = "The Lull", Voice = 300, Image = "the_lull_zine_a", Sound = "broadcast", Boss = true,
                Loop = new[] { Intent.Of(IntentKind.Idle) },
                Phases = new[]
                {
                    new PhaseDef
                    {
                        Name = "Announcements", FromVoice = 201,
                        Loop = new[] { Also(Intent.Of(IntentKind.Attack, 12), Intent.Of(IntentKind.Static, 1)) },
                    },
                    new PhaseDef
                    {
                        Name = "Silence", FromVoice = 91,
                        Loop = new[] { Also(Intent.Of(IntentKind.Attack, 18), Intent.Of(IntentKind.Lull, 1)) },
                    },
                    new PhaseDef
                    {
                        Name = "Switchover", FromVoice = 0,
                        Loop = new[] { Intent.Of(IntentKind.Attack, 18), Intent.Of(IntentKind.Idle) },
                    },
                },
            },
            new EnemyDef
            {
                Id = "guardCaptain", Name = "Guard Captain", Voice = 55, Image = "guard_captain_zine_a", Sound = "boots",
                Loop = new[] { Intent.Of(IntentKind.Attack, 18), Intent.Of(IntentKind.Brace, 10, to: "self") },
            },
        };

        private static Intent Also(Intent main, Intent before)
        {
            main.Also = before;
            return main;
        }

        private static readonly (string Champion, string Id, string Name)[] StoryBossList =
        {
            ("rasp", "soundEngineer", "The Sound Engineer"), ("keena", "exhumer", "The Exhumer"), ("lathe", "smelter", "The Smelter"),
            ("bodge", "repoMan", "The Repo Man"), ("rally", "riotLine", "The Riot Line"), ("mend", "mediator", "The Mediator"),
            ("fray", "mascot", "The Mascot"), ("tarry", "curfewWarden", "The Curfew Warden"), ("crank", "paradeMarshal", "The Parade Marshal"),
            ("pager", "jammer", "The Jammer"), ("silt", "drillInstructor", "The Drill Instructor"),
        };

        private const string RallyId = "rally";

        private static EnemyDef StoryBoss((string Champion, string Id, string Name) b) => new EnemyDef
        {
            Id = b.Id, Name = b.Name, Voice = StoryConstants.BossVoice, Image = $"stories/{b.Champion}_boss", Sound = "stamp", Boss = true,
            Loop = new[] { Intent.Of(IntentKind.Attack, 16), Intent.Of(IntentKind.Attack, 16), Intent.Of(IntentKind.Seize) },
        };

        private static EnemyDef SecondTarget(string id, string name, int voice) => new EnemyDef
        {
            Id = id, Name = name, Voice = voice, Image = null, Sound = "stamp", SecondTarget = true,
            Loop = new[] { Intent.Of(IntentKind.Idle) },
        };

        private static readonly EnemyDef[] StoryDefs = StoryBossList.Where(b => b.Champion != RallyId).Select(StoryBoss).Concat(new[]
        {
            new EnemyDef
            {
                Id = "riotGuard", Name = "Riot Guard", Voice = StoryConstants.RiotGuardVoice, Image = "stories/rally_boss", Sound = "shields", Boss = true,
                Loop = new[]
                {
                    Intent.Of(IntentKind.Attack, StoryConstants.RiotGuardAttack),
                    Intent.Of(IntentKind.Brace, StoryConstants.RiotGuardBrace, to: "self"),
                },
            },
            SecondTarget("soundConsole", "Mixing Console", StoryConstants.SoundConsoleVoice),
            SecondTarget("repoTruck", "Repo Truck", StoryConstants.RepoTruckVoice),
        }).ToArray();

        public static readonly IReadOnlyDictionary<string, EnemyDef> ById = Defs.Concat(StoryDefs).ToDictionary(d => d.Id);

        /// <summary>Id de l'ennemi boss de la run d'histoire de chaque champion.</summary>
        public static readonly IReadOnlyDictionary<string, string> StoryBosses = StoryBossList.ToDictionary(b => b.Champion, b => b.Id);

        /// <summary>Seconde cible qui tient à côté du boss de chaque champion.</summary>
        public static readonly IReadOnlyDictionary<string, string[]> SecondTargets = new Dictionary<string, string[]>
        {
            ["rasp"] = new[] { "soundConsole" }, ["bodge"] = new[] { "repoTruck" },
        };

        /// <summary>Les ennemis du combat de boss de chaque champion : le boss seul, avec sa seconde cible, ou les trois gardes de la Riot Line.</summary>
        public static readonly IReadOnlyDictionary<string, string[]> StoryEncounters = StoryBossList.ToDictionary(
            b => b.Champion,
            b => b.Champion == RallyId
                ? Enumerable.Repeat("riotGuard", StoryConstants.RiotGuardCount).ToArray()
                : new[] { b.Id }.Concat(SecondTargets.TryGetValue(b.Champion, out var seconds) ? seconds : new string[0]).ToArray());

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

        public enum PoolKind { Ordinary, Elite, Boss }

        /// <summary>Pools par quartier (The Outskirts, The Works, The Core) puis par type de porte, pour la run complète (MapRun).</summary>
        public static readonly IReadOnlyList<IReadOnlyDictionary<PoolKind, string[][]>> DistrictPools = new[]
        {
            new Dictionary<PoolKind, string[][]>
            {
                [PoolKind.Ordinary] = new[]
                {
                    new[] { "patrolRecruit", "curfewSiren" },
                    new[] { "leashedHound", "leashedHound" },
                    new[] { "loudspeakerPost", "patrolRecruit" },
                    new[] { "curfewSiren", "leashedHound", "leashedHound" },
                    new[] { "patrolRecruit", "patrolRecruit" },
                },
                [PoolKind.Elite] = new[] { new[] { "whistleSergeant", "patrolRecruit" }, new[] { "cleanUpA", "cleanUpB" } },
                [PoolKind.Boss] = new[] { new[] { "bailiff" } },
            },
            new Dictionary<PoolKind, string[][]>
            {
                [PoolKind.Ordinary] = new[]
                {
                    new[] { "lineOverseer", "stampingPress" },
                    new[] { "riotSquad", "shiftBell" },
                    new[] { "shiftBell", "patrolRecruit", "patrolRecruit" },
                    new[] { "lineOverseer", "shiftBell" },
                    new[] { "riotSquad", "leashedHound" },
                },
                [PoolKind.Elite] = new[] { new[] { "quotaForeman" }, new[] { "assemblyLine" } },
                [PoolKind.Boss] = new[] { new[] { "furnaceWarden" } },
            },
            new Dictionary<PoolKind, string[][]>
            {
                [PoolKind.Ordinary] = new[]
                {
                    new[] { "smileOfficer", "announcer" },
                    new[] { "guardCaptain", "loudspeakerPost" },
                    new[] { "soundBaffle", "guardCaptain" },
                    new[] { "announcer", "smileOfficer", "riotSquad" },
                    new[] { "guardCaptain", "leashedHound", "leashedHound" },
                },
                [PoolKind.Elite] = new[] { new[] { "spokespeopleA", "spokespeopleB" }, new[] { "silencer" } },
                [PoolKind.Boss] = new[] { new[] { "theLull" } },
            },
        };

        /// <summary>Phase d'un boss à `voice` : la première dont la Voice minimale est atteinte.</summary>
        public static int PhaseOf(EnemyDef def, int voice)
        {
            for (int i = 0; i < def.Phases.Count; i++) if (voice >= def.Phases[i].FromVoice) return i;
            return def.Phases.Count - 1;
        }

        /// <summary>Libellé en anglais d'une intention ; `damage` est la valeur d'attaque déjà modifiée.</summary>
        public static string IntentText(Intent intent, int damage = 0)
        {
            if (intent.Also != null) return $"{ShortText(intent.Also)} + {IntentText(new Intent { Kind = intent.Kind, Amount = intent.Amount, Times = intent.Times }, damage)}";
            switch (intent.Kind)
            {
                case IntentKind.Attack: return intent.Times > 1 ? $"Attack {damage}×{intent.Times}" : $"Attack {damage}";
                case IntentKind.TotalLull: return $"Total Lull: Lull {intent.Amount}";
                case IntentKind.Slag: return $"Slag: {intent.Amount} Static in your discard";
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
                case IntentKind.Hidden: return "???";
                default: return intent.Kind;
            }
        }

        private static string ShortText(Intent intent)
        {
            return intent.Kind == IntentKind.Static ? "Static" : IntentText(intent);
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
