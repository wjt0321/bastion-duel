namespace BastionDuel.Game;

/// <summary>
/// Pure routing rules shared by Esc/R restart, pause-panel restart and the result
/// panel's play-again button so match mode never silently resets to a normal match.
/// </summary>
public static class MatchRestartLogic
{
    public enum Kind
    {
        NormalMatch,
        DailyChallenge,
        ExpeditionCurrentStage,
    }

    public static Kind ResolveRestart(bool hasActiveDaily, bool hasActiveExpedition)
    {
        if (hasActiveDaily)
        {
            return Kind.DailyChallenge;
        }

        if (hasActiveExpedition)
        {
            return Kind.ExpeditionCurrentStage;
        }

        return Kind.NormalMatch;
    }

    /// <summary>
    /// A daily result may only be credited when the match actually being played
    /// still uses the daily challenge's race matchup (guards against stale flags).
    /// </summary>
    public static bool MatchesActivityRaces(
        string? expectedPlayerRace,
        string? expectedEnemyRace,
        string actualPlayerRace,
        string actualEnemyRace)
    {
        return !string.IsNullOrEmpty(expectedPlayerRace) &&
               !string.IsNullOrEmpty(expectedEnemyRace) &&
               string.Equals(expectedPlayerRace, actualPlayerRace, StringComparison.Ordinal) &&
               string.Equals(expectedEnemyRace, actualEnemyRace, StringComparison.Ordinal);
    }
}
