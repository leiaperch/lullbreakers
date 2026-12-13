using System.Collections.Generic;
using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>Textes anglais de l'interface : champions, quartiers, portes, événements, aide.</summary>
    public static class GameText
    {
        public static readonly string[] Districts = { "The Outskirts", "The Works", "The Core" };

        public sealed class ChampionInfo
        {
            public string Id;
            public string Slogan;
            public string Keywords;
        }

        /// <summary>Slogans de l'affiche (posterData.js du prototype) et mots-clés du guide de combat.</summary>
        public static readonly IReadOnlyList<ChampionInfo> Champions = new[]
        {
            new ChampionInfo { Id = "rasp", Slogan = "QUIET IS SAFETY", Keywords = "Quiet, Feedback, Go Loud" },
            new ChampionInfo { Id = "keena", Slogan = "NO SINGING IN THE STREET", Keywords = "Discard, Requiem" },
            new ChampionInfo { Id = "lathe", Slogan = "SHIFT NEVER ENDS", Keywords = "Machine, Loop" },
            new ChampionInfo { Id = "bodge", Slogan = "REPAIR, DO NOT BUILD", Keywords = "Scrap, cards played this turn" },
            new ChampionInfo { Id = "rally", Slogan = "CROWDS ARE A RISK", Keywords = "Crowd, Fall, Lift" },
            new ChampionInfo { Id = "mend", Slogan = "ONE CITY, ONE VOICE", Keywords = "Voices, Chain, Breakdown" },
            new ChampionInfo { Id = "fray", Slogan = "SMILE, YOU ARE SEEN", Keywords = "Heartache, Lost Voice, Scream" },
            new ChampionInfo { Id = "tarry", Slogan = "SLEEP IS A DUTY", Keywords = "Night Sky, Starlight" },
            new ChampionInfo { Id = "crank", Slogan = "SIRENS PROTECT YOU", Keywords = "Sample, Remix" },
            new ChampionInfo { Id = "pager", Slogan = "TUNE TO CITY RADIO", Keywords = "Rack, Plug, Level" },
            new ChampionInfo { Id = "silt", Slogan = "KEEP MOVING, CITIZEN", Keywords = "Sludge, Bog, Heavy" },
        };

        public static string District(int index) => Districts[System.Math.Min(index, Districts.Length - 1)];

        public static string DoorTitle(StepType type)
        {
            switch (type)
            {
                case StepType.Combat: return "COMBAT";
                case StepType.Elite: return "ELITE";
                case StepType.Campfire: return "CAMPFIRE";
                case StepType.Fence: return "FENCE";
                case StepType.Event: return "EVENT";
                default: return "BOSS";
            }
        }

        public static string DoorHint(Door door, MapConfig config)
        {
            switch (door.Type)
            {
                case StepType.Campfire: return "Rest, cut a card, or pay for a full rest";
                case StepType.Fence: return "Buy cards and allies, remove a card";
                case StepType.Event: return "Something happens on the road";
                default: return RewardText(door, config) + (door.Type == StepType.Elite ? $" and {config.EliteGold} gold" : "");
            }
        }

        public static string RewardText(Door door, MapConfig config)
        {
            switch (door.Reward)
            {
                case RewardKind.Card: return "Reward: a card";
                case RewardKind.Ally: return "Reward: an ally";
                case RewardKind.Gold: return $"Reward: {door.Amount} gold";
                case RewardKind.Voice: return $"Reward: +{config.VoiceMaxBonus} max Voice, heal {door.Amount}";
                default: return "";
            }
        }

        public static string StepName(StepType type)
        {
            switch (type)
            {
                case StepType.Combat: return "Combat";
                case StepType.Elite: return "Elite";
                case StepType.Campfire: return "Campfire";
                case StepType.Fence: return "Fence";
                case StepType.Event: return "Event";
                default: return "Boss";
            }
        }

        public static (string Title, string Text) EventText(string id)
        {
            switch (id)
            {
                case EventIds.Radio: return ("Abandoned radio", "A dead radio hums in a ditch. A tape is stuck inside, and the static on it sounds alive.");
                case EventIds.Jam: return ("Jam with a stranger", "A stranger with a battered guitar nods at you. You trade verses until your throat gives out.");
                case EventIds.Control: return ("Identity check", "A patrol blocks the road. Papers, or the whole block hears about it.");
                case EventIds.Speaker: return ("Sabotage the loudspeaker", "A city speaker on a pole, still droning. You could cut its cable.");
                case EventIds.Cassette: return ("Forgotten cassette", "A cassette sits in a coat pocket on a bench. Nobody is coming back for it.");
                default: return ("Shared meal", "Someone ladles soup for you and asks nothing. It is still warm.");
            }
        }

        public const string HowToPlay =
            "Each run crosses three districts: five crossroads, a campfire, then a boss.\n\n" +
            "At a crossroad you pick one of two or three doors. A door shows its place and its reward, nothing about what follows.\n\n" +
            "In a fight you get 4 Beats each turn. Every card costs Beats. Spend all 4 for a Full Bar: you draw one more card next turn.\n\n" +
            "Above each enemy is what it will do when you end your turn. Brace soaks up damage and resets every turn.\n\n" +
            "Attacks need a target: tap the card, then the enemy. If you run out of Voice, the run is over.\n\n" +
            "Between fights you win cards, allies, Voice and gold. Gold pays for cards at the Fence and for a full rest at the campfire.";
    }
}
