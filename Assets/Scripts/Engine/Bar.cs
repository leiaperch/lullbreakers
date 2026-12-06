using System.Collections.Generic;

namespace Lullbreakers.Engine
{
    /// <summary>Une carte jouée dans le tour, telle que la piste la lit.</summary>
    public sealed class PlayRecord
    {
        public string CardId;
        public int Cost;
        public int Paid;
        /// <summary>Rang dans le tour, à partir de 1.</summary>
        public int Index;
        public string Posture;
        public int Release;
        public bool GoLoud;
    }

    public sealed class BarNote
    {
        public string CardId;
        public int Cost;
        public string Posture;
        public int Release;
        /// <summary>Position en temps depuis le début de la mesure.</summary>
        public double At;
        public int Span;
        public bool Ornament;
    }

    public sealed class Bar
    {
        public int Length;
        public List<BarNote> Notes = new List<BarNote>();
        public List<int> Silences = new List<int>();
        public List<int> Hums = new List<int>();
        public string Ally;
        /// <summary>Feedback en fin de tour ; null quand le champion n'en a pas.</summary>
        public int? FeedbackEnd;
        public bool FullBar;
    }

    /// <summary>
    /// Pose un tour comme une mesure musicale. Une carte prend autant de temps que son coût,
    /// une carte à 0 est un ornement sur le contretemps, les Beats non dépensés sont des silences
    /// et ceux retirés par Lull viennent en dernier comme bourdonnement de haut-parleur.
    /// </summary>
    public static class BarBuilder
    {
        private const double Offbeat = 0.5;

        public static Bar Build(IReadOnlyList<PlayRecord> plays, int available, int lull, string ally, int? feedbackEnd, bool fullBar)
        {
            var bar = new Bar { Length = available + lull, Ally = ally, FeedbackEnd = feedbackEnd, FullBar = fullBar };
            int cursor = 0;
            foreach (var play in plays)
            {
                bool ornament = play.Cost == 0;
                bar.Notes.Add(new BarNote
                {
                    CardId = play.CardId,
                    Cost = play.Cost,
                    Posture = play.Posture,
                    Release = play.Release,
                    At = ornament ? (cursor > 0 ? cursor - Offbeat : Offbeat) : cursor,
                    Span = ornament ? 0 : play.Cost,
                    Ornament = ornament,
                });
                if (!ornament) cursor += play.Cost;
            }
            for (int beat = cursor; beat < available; beat++) bar.Silences.Add(beat);
            for (int beat = available; beat < available + lull; beat++) bar.Hums.Add(beat);
            return bar;
        }
    }
}
