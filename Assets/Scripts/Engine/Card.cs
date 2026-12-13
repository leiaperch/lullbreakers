using System;

namespace Lullbreakers.Engine
{
    public enum CardType { Attack, Guard, Trick, Anthem, Ally, Status }

    public enum Rarity { Starter, Common, Uncommon, Rare, Status, Token }

    /// <summary>Quand la carte demande une cible : toujours, jamais, ou seulement jouée en Quiet.</summary>
    public enum TargetMode { Always, Never, Quiet }

    /// <summary>Instance d'une carte dans un combat. Une carte `Temp` brûle au lieu de rejoindre la défausse ou de casser.</summary>
    public sealed class Card
    {
        public string Uid;
        public string Id;
        public bool Temp;
        /// <summary>Pour un élément de choix qui n'est pas une carte du registre (une entrée du Rack de Pager) : son nom et son détail affichés.</summary>
        public string Label;
        public string Detail;
    }

    /// <summary>Définition d'une carte. `Play` reçoit l'API d'effets construite par Combat.</summary>
    public sealed class CardDef
    {
        public string Id;
        public string Name;
        public int Cost;
        /// <summary>Coût quand le champion est en Loud, s'il diffère.</summary>
        public int? LoudCost;
        /// <summary>Remise de coût par carte défaussée ce tour (Coldwave).</summary>
        public int DiscountPerDiscard;
        public CardType Type;
        public Rarity Rarity;
        public TargetMode Target;
        public string Text;
        public string Image;
        public bool Unplayable;
        public bool Burn;
        /// <summary>Carte Heavy de Silt : ses dégâts montent avec la Sludge de la cible et Let It Ring.</summary>
        public bool Heavy;
        /// <summary>Carte de Fray qui dépense du Heartache en Scream ; le défi de Fray ne garde que celles-là parmi ses attaques.</summary>
        public bool Scream;
        public bool Smash;
        /// <summary>Carte d'histoire : elle n'entre dans le pool d'un champion que si son affiche de run d'histoire est gagnée.</summary>
        public bool Story;
        /// <summary>La carte peut ouvrir un choix en jouant ; Faster! ne la rejoue pas.</summary>
        public bool Choice;
        public bool Taunt;
        /// <summary>`Dismissable` : jouable seulement sur un ennemi non boss ayant DismissMaxVoice ou moins.</summary>
        public bool Dismissable;
        /// <summary>Nombre de rejeux depuis la Machine de Lathe ; 0 pour une carte sans Loop.</summary>
        public int Loop;
        /// <summary>Voice de l'allié ; null pour une carte qui n'est pas un Ally.</summary>
        public int? AllyVoice;
        /// <summary>Voix d'une carte de Mend ("clean", "scream", "any") ; null sans voix.</summary>
        public string Voice;
        /// <summary>Carte Breakdown de Mend : son effet compte la Chain.</summary>
        public bool Breakdown;
        public int BreakdownBase;
        /// <summary>Le Breakdown touche tous les ennemis.</summary>
        public bool BreakdownAll;
        /// <summary>Rang de Chain gagné en plus par la carte (Bridge).</summary>
        public int ChainBonus;
        public Action<Fx> Play = _ => { };
        public Action<Fx> Requiem;
    }
}
