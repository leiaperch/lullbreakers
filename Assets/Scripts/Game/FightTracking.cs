using Lullbreakers.Engine;

namespace Lullbreakers.Game
{
    /// <summary>Mesure des premiers combats d'une run : un événement au début, un à la fin. Un combat quitté n'envoie que le début.</summary>
    public sealed partial class GameApp
    {
        /// <summary>Nombre de combats mesurés par run ; la suite est couverte par <see cref="AnalyticsEvents.RunEnd"/>.</summary>
        public const int TrackedFights = 5;

        private int _fightsStarted;
        private int _fightsEnded;

        private static int FightsEnded(MapRun run) => run.Stage == MapStage.Combat ? run.CombatsPlayed - 1 : run.CombatsPlayed;

        /// <summary>Aligne les compteurs sur la run ouverte : une run reprise ne renvoie pas les combats déjà mesurés.</summary>
        private void SkipTrackedFights()
        {
            _fightsStarted = _s.Run.CombatsPlayed;
            _fightsEnded = FightsEnded(_s.Run);
        }

        private void TrackFirstFights()
        {
            var run = _s.Run;
            if (run.Practice) return;
            if (run.CombatsPlayed > _fightsStarted)
            {
                _fightsStarted = run.CombatsPlayed;
                if (_fightsStarted <= TrackedFights) TrackFightStart(_fightsStarted);
            }
            int ended = FightsEnded(run);
            if (ended <= _fightsEnded) return;
            _fightsEnded = ended;
            if (ended <= TrackedFights) TrackFightEnd(ended, run.Combat);
        }

        private void TrackFightStart(int fight) => GameServices.Track(AnalyticsEvents.FightStart,
            new AnalyticsParam(AnalyticsEvents.Champion, _s.Champion),
            new AnalyticsParam(AnalyticsEvents.Mode, ModeOf(_s)),
            new AnalyticsParam(AnalyticsEvents.Fight, fight));

        private void TrackFightEnd(int fight, Combat combat) => GameServices.Track(AnalyticsEvents.FightEnd,
            new AnalyticsParam(AnalyticsEvents.Champion, _s.Champion),
            new AnalyticsParam(AnalyticsEvents.Mode, ModeOf(_s)),
            new AnalyticsParam(AnalyticsEvents.Fight, fight),
            new AnalyticsParam(AnalyticsEvents.Result, combat.Result == "lost" ? AnalyticsEvents.ResultDefeat : AnalyticsEvents.ResultVictory),
            new AnalyticsParam(AnalyticsEvents.Turns, combat.Turn));
    }
}
