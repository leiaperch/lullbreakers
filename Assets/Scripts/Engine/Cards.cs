using System;
using System.Collections.Generic;
using System.Linq;

namespace Lullbreakers.Engine
{
    /// <summary>
    /// Cartes communes (Hit, Cover, Static) et registre des cartes de chaque champion.
    /// Les dix champions sont enregistrés dans `Champions`, dans l'ordre de la colonne d'affiches.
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
            { "fray", FrayChampion.Def },
            { "tarry", TarryChampion.Def },
            { "crank", CrankChampion.Def },
            { "pager", PagerChampion.Def },
            { "silt", SiltChampion.Def },
        };

        public static readonly IReadOnlyDictionary<string, CardDef> ById = Build();

        private static IReadOnlyDictionary<string, CardDef> Build()
        {
            var defs = Common.Concat(Champions.Values.SelectMany(c => c.Cards)).Concat(StatusCards).ToList();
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
            if (!Champions.TryGetValue(id, out var champion)) throw new ArgumentOutOfRangeException(nameof(id), $"Unknown champion: {id}");
            return champion;
        }

        public static bool NeedsTarget(CardDef def, bool loud)
        {
            if (def.Target == TargetMode.Always) return true;
            return def.Target == TargetMode.Quiet && !loud;
        }
    }
}
