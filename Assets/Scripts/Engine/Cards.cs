using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>
    /// Cartes communes (Hit, Cover, Static) et registre des cartes de chaque champion.
    /// Rasp, Keena, Lathe, Bodge, Mend et Rally sont enregistrés dans `Champions` ; Fray, Tarry, Crank et Pager dans `BenchChampions`.
    /// </summary>
    public static class Cards
    {
        private const int HitDamage = 6;
        private const int CoverBrace = 5;

        private static readonly CardDef[] Common =
        {
            new CardDef
            {
                Id = "hit", Name = "Hit", Cost = 1, Type = CardType.Attack, Rarity = Rarity.Starter, Target = TargetMode.Always,
                Text = "Deal 6 damage.",
                Play = fx => fx.Hit(HitDamage),
            },
            new CardDef
            {
                Id = "cover", Name = "Cover", Cost = 1, Type = CardType.Guard, Rarity = Rarity.Starter, Target = TargetMode.Never,
                Text = "Gain 5 Brace.",
                Play = fx => fx.Guard(CoverBrace),
            },
        };

        private static readonly CardDef[] StatusCards =
        {
            new CardDef
            {
                Id = "static", Name = "Static", Cost = 0, Type = CardType.Status, Rarity = Rarity.Status, Target = TargetMode.Never,
                Unplayable = true, Text = "Unplayable. Clogs your hand until the fight ends.",
            },
        };

        public static readonly IReadOnlyDictionary<string, ChampionDef> Champions = new Dictionary<string, ChampionDef>
        {
            { "rasp", RaspChampion.Def },
            { "keena", KeenaChampion.Def },
            { "lathe", LatheChampion.Def },
            { "bodge", BodgeChampion.Def },
            { "mend", MendChampion.Def },
            { "rally", RallyChampion.Def },
        };

        /// <summary>Champions que le moteur et le simulateur connaissent, absents de l'interface tant que leurs écrans n'existent pas.</summary>
        public static readonly IReadOnlyDictionary<string, ChampionDef> BenchChampions = new Dictionary<string, ChampionDef>
        {
            { "fray", FrayChampion.Def },
            { "tarry", TarryChampion.Def },
            { "crank", CrankChampion.Def },
            { "pager", PagerChampion.Def },
        };

        public static readonly IReadOnlyDictionary<string, CardDef> ById = Build();

        private static IReadOnlyDictionary<string, CardDef> Build()
        {
            var defs = Common.Concat(Champions.Values.Concat(BenchChampions.Values).SelectMany(c => c.Cards)).Concat(StatusCards).ToList();
            var byId = new Dictionary<string, CardDef>();
            foreach (var def in defs)
            {
                if (!byId.TryAdd(def.Id, def)) throw new InvalidOperationException("Card ids must be unique across champions");
            }
            return byId;
        }

        /// <summary>La définition d'un champion ; tout autre id est une ArgumentOutOfRangeException.</summary>
        public static ChampionDef ChampionOf(string id)
        {
            if (!Champions.TryGetValue(id, out var champion) && !BenchChampions.TryGetValue(id, out champion)) throw new ArgumentOutOfRangeException(nameof(id), $"Unknown champion: {id}");
            return champion;
        }

        public static bool NeedsTarget(CardDef def, bool loud)
        {
            if (def.Target == TargetMode.Always) return true;
            return def.Target == TargetMode.Quiet && !loud;
        }
    }
}
