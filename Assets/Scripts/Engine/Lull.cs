using System;
using System.Collections.Generic;

namespace Lullbreakers.Engine
{
    public enum LullStage { Announcements, Silence, Switch }

    /// <summary>
    /// Mise en scène du combat final, lue sur la Voice de The Lull (docs/ennemis.md) : annonces au-dessus de 200, silence de 200 à 91,
    /// bascule à 90 et en dessous. Aucun son ni dessin ici.
    /// </summary>
    public static class LullStaging
    {
        public const string EnemyId = "theLull";
        public const int AnnouncementsAbove = 200;
        public const int SwitchAtOrBelow = 90;
        /// <summary>Silence d'une seconde entre la coupure du son et la foule, à la victoire.</summary>
        public const float VictorySilenceSeconds = 1f;

        /// <summary>Phrases de la bannière qui défile sous la tour pendant les annonces.</summary>
        public static readonly IReadOnlyList<string> Slogans = new[]
        {
            "YOUR ATTENTION, PLEASE", "QUIET HOURS HAVE BEGUN", "CURFEW IS NOW IN EFFECT", "THANK YOU FOR YOUR COOPERATION", "PLEASE LOWER YOUR VOICES",
        };

        /// <summary>Voix de la Sirène : la première à l'ouverture du combat, la seconde quand le silence commence.</summary>
        public const string OpeningVoice = "siren_lull_01", SilenceVoice = "siren_lull_02";

        public static LullStage StageOf(int voice) =>
            voice > AnnouncementsAbove ? LullStage.Announcements : voice > SwitchAtOrBelow ? LullStage.Silence : LullStage.Switch;

        /// <summary>Avancée du silence : 0 aux annonces, 1 à la bascule. Les couleurs d'accent se délavent et la couche du joueur s'efface avec elle.</summary>
        public static float Silence(int voice)
        {
            if (voice > AnnouncementsAbove) return 0f;
            if (voice <= SwitchAtOrBelow) return 1f;
            return (AnnouncementsAbove - voice) / (float)(AnnouncementsAbove - SwitchAtOrBelow);
        }

        /// <summary>Part du son du joueur qu'on entend : pleine aux annonces, qui s'efface pendant le silence, rendue par la tour à la bascule.</summary>
        public static float PlayerSound(int voice) => StageOf(voice) == LullStage.Switch ? 1f : 1f - Silence(voice);

        /// <summary>Haut-parleurs allumés, un par un à mesure que la Voice descend sous le seuil de bascule.</summary>
        public static int LitSpeakers(int voice, int total)
        {
            if (voice > SwitchAtOrBelow || total <= 0) return 0;
            int lit = (int)Math.Ceiling((SwitchAtOrBelow - Math.Max(0, voice)) / (double)SwitchAtOrBelow * total);
            return Math.Min(total, Math.Max(1, lit));
        }
    }
}
