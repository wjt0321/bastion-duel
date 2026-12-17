namespace BastionDuel.Probe;

public sealed record MatrixScript(string Name, string[] Plan);

public sealed record MatrixGameRecord(
    string Script,
    int ScriptIndex,
    int Seed,
    string Outcome,
    long Ticks,
    double ElapsedSeconds,
    int PeakAliveUnits,
    long PeakAliveTick,
    int PlanCompleted,
    int PlanLength,
    string? Error = null);

public sealed record MatrixPeak(
    string Script,
    int ScriptIndex,
    int Seed,
    int PeakAliveUnits,
    long PeakAliveTick,
    string[] Plan,
    string PlanCsv);

/// <summary>
/// The 20 player scripts from the historical M2-E matrix probe, kept in the
/// same catalog order. Order is part of the deterministic peak tie-break.
/// </summary>
public static class MatrixCatalog
{
    public const int SeedFirst = 1;
    public const int SeedLast = 20;
    public const long TickLimit = 15000;
    public const string Schema = "bastionduel.mvp-matrix.v1";

    public static IReadOnlyList<MatrixScript> Scripts { get; } = new MatrixScript[]
    {
        new("passive", Array.Empty<string>()),
        new("4melee", S("h000,h000,h000,h000,h039,h039,h039,h036")),
        new("FFAA", S("h006,h006,h000,h000,h039,h039,h039,h036")),
        new("2gryphon2melee", S("h015,h000,h015,h000,h039,h039")),
        new("4fire", S("h006,h006,h006,h006")),
        new("4gryphon", S("h015,h015,h015,h015")),
        new("2gryphon2fire", S("h015,h006,h015,h006")),
        new("4mortar", S("h004,h004,h004,h004")),
        new("4rifle->h05D", S("h003,h003,h003,h003,h05D,h05D,h05D,h05D")),
        new("4rifle->h0A1", S("h003,h003,h003,h003,h0A1,h0A1,h0A1,h0A1")),
        new("rifle+fire", S("h003,h003,h006,h006")),
        new("M1 trio", S("h003,h015,h006")),
        new("mixed4 A", S("h015,h003,h006,h003")),
        new("mixed+upgrade", S("h015,h003,h015,h000,h039,h05D")),
        new("2gryph+foot+rifle", S("h015,h015,h000,h003")),
        new("h039+h0A1+2foot", S("h000,h039,h000,h003,h000,h0A1")),
        new("mixed upgrades", S("h003,h05D,h003,h015,h003,h0A1,h05D,h015")),
        new("gryph+rifle+rifle+mortar", S("h015,h003,h003,h05D")),
        new("gryph+rifle+fire", S("h006,h003,h015")),
        new("fire+rifle+gryph+mortar", S("h006,h003,h015,h004")),
    };

    public static bool IsSettled(string outcome) => outcome is "PlayerWin" or "EnemyWin";

    public static string[] ParsePlan(string value) =>
        value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static string[] S(string value) => ParsePlan(value);
}

public static class MatrixPeakSelector
{
    /// <summary>
    /// Highest peak alive unit count wins. Ties resolve by catalog order
    /// (lowest ScriptIndex) and then by the lowest seed.
    /// </summary>
    public static MatrixPeak Select(
        IReadOnlyList<MatrixGameRecord> games,
        IReadOnlyList<MatrixScript> scripts)
    {
        ArgumentNullException.ThrowIfNull(games);
        ArgumentNullException.ThrowIfNull(scripts);
        var best = games
            .Where(game => MatrixCatalog.IsSettled(game.Outcome))
            .OrderByDescending(game => game.PeakAliveUnits)
            .ThenBy(game => game.ScriptIndex)
            .ThenBy(game => game.Seed)
            .FirstOrDefault();
        if (best is null)
        {
            throw new InvalidOperationException("No settled game is available to choose a peak target.");
        }

        if (best.ScriptIndex < 0 || best.ScriptIndex >= scripts.Count ||
            scripts[best.ScriptIndex].Name != best.Script)
        {
            throw new InvalidOperationException(
                $"Game record references unknown script index/name: {best.ScriptIndex}/{best.Script}.");
        }

        var script = scripts[best.ScriptIndex];
        return new MatrixPeak(
            best.Script,
            best.ScriptIndex,
            best.Seed,
            best.PeakAliveUnits,
            best.PeakAliveTick,
            script.Plan.ToArray(),
            string.Join(",", script.Plan));
    }
}
