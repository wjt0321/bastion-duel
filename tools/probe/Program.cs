using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using BastionDuel.Probe;

return Run(args);

static int Run(string[] args)
{
    if (args.Length == 0 || args[0] != "matrix")
    {
        Console.Error.WriteLine(
            "usage: dotnet run --project tools/probe/BastionDuel.Probe.csproj -c Release -- " +
            "matrix <data-dir> [--output <report.txt>]");
        return 2;
    }

    string? dataDirectory = null;
    string? outputPath = null;
    for (var index = 1; index < args.Length; index++)
    {
        var arg = args[index];
        if (arg == "--output")
        {
            if (++index >= args.Length)
            {
                Console.Error.WriteLine("--output requires a path.");
                return 2;
            }

            outputPath = args[index];
        }
        else if (arg.StartsWith("--output=", StringComparison.Ordinal))
        {
            outputPath = arg["--output=".Length..];
        }
        else if (!arg.StartsWith("--", StringComparison.Ordinal) && dataDirectory is null)
        {
            dataDirectory = arg;
        }
        else
        {
            Console.Error.WriteLine($"unexpected argument: {arg}");
            return 2;
        }
    }

    dataDirectory ??= "data";
    outputPath ??= Path.Combine("artifacts", "mvp-matrix.txt");
    var dataDirectoryFull = Path.GetFullPath(dataDirectory);
    outputPath = Path.GetFullPath(outputPath);
    var outputDirectory = Path.GetDirectoryName(outputPath)!;
    Directory.CreateDirectory(outputDirectory);
    var stem = Path.Combine(outputDirectory, Path.GetFileNameWithoutExtension(outputPath));
    var csvPath = stem + ".csv";
    var jsonPath = stem + ".json";

    GameData data;
    try
    {
        data = GameDataLoader.LoadFromDirectory(dataDirectoryFull);
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"matrix failed to load data from '{dataDirectoryFull}': {exception}");
        return 1;
    }

    var missing = MatrixCatalog.Scripts
        .SelectMany(script => script.Plan)
        .Distinct(StringComparer.Ordinal)
        .Where(id => !data.Slice.Buildings.Contains(id, StringComparer.Ordinal))
        .ToArray();
    if (missing.Length > 0)
    {
        Console.Error.WriteLine(
            $"matrix scripts reference ids outside the current slice: {string.Join(",", missing)}");
        return 1;
    }

    var generatedAt = DateTimeOffset.UtcNow;
    var presetPath = Path.Combine(dataDirectoryFull, "m1", "human_mirror.json");
    var presetSha256 = File.Exists(presetPath)
        ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(presetPath))).ToLowerInvariant()
        : null;
    var scripts = MatrixCatalog.Scripts;
    var games = new List<MatrixGameRecord>(scripts.Count * (MatrixCatalog.SeedLast - MatrixCatalog.SeedFirst + 1));
    var runStopwatch = Stopwatch.StartNew();

    Console.WriteLine(
        $"schema={data.Slice.Schema} buildings={data.Slice.Buildings.Count} " +
        $"scripts={scripts.Count} seeds={MatrixCatalog.SeedFirst}..{MatrixCatalog.SeedLast} " +
        $"tick_limit={MatrixCatalog.TickLimit} ({MatrixCatalog.TickLimit * SimConstants.SecondsPerTick:0.0}s)");

    for (var scriptIndex = 0; scriptIndex < scripts.Count; scriptIndex++)
    {
        var script = scripts[scriptIndex];
        for (var seed = MatrixCatalog.SeedFirst; seed <= MatrixCatalog.SeedLast; seed++)
        {
            MatrixGameRecord record;
            try
            {
                var gameStopwatch = Stopwatch.StartNew();
                var sim = new BattleSimulation(data, (ulong)seed, enableAi: true);
                var planIndex = 0;
                var peakAlive = 0;
                long peakTick = 0;
                while (sim.Outcome == BattleOutcome.Ongoing && sim.Tick < MatrixCatalog.TickLimit)
                {
                    sim.Step();
                    if (planIndex < script.Plan.Length &&
                        sim.TryPlayerAction(script.Plan[planIndex], out _))
                    {
                        planIndex++;
                    }

                    var alive = 0;
                    foreach (var unit in sim.Units)
                    {
                        if (unit.IsAlive)
                        {
                            alive++;
                        }
                    }

                    if (alive > peakAlive)
                    {
                        peakAlive = alive;
                        peakTick = sim.Tick;
                    }
                }

                gameStopwatch.Stop();
                var outcome = sim.Outcome == BattleOutcome.Ongoing
                    ? "Timeout"
                    : sim.Outcome.ToString();
                record = new MatrixGameRecord(
                    script.Name,
                    scriptIndex,
                    seed,
                    outcome,
                    sim.Tick,
                    sim.ElapsedSeconds,
                    peakAlive,
                    peakTick,
                    planIndex,
                    script.Plan.Length);
            }
            catch (Exception exception)
            {
                record = new MatrixGameRecord(
                    script.Name,
                    scriptIndex,
                    seed,
                    "Exception",
                    0,
                    0,
                    0,
                    0,
                    0,
                    script.Plan.Length,
                    $"{exception.GetType().Name}: {exception.Message}");
            }

            games.Add(record);
        }

        Console.WriteLine(
            $"  [{scriptIndex + 1,2}/{scripts.Count}] {script.Name}: " +
            string.Join(" ", games.Where(game => game.ScriptIndex == scriptIndex)
                .GroupBy(game => game.Outcome)
                .OrderBy(group => group.Key, StringComparer.Ordinal)
                .Select(group => $"{group.Key}={group.Count()}")));
    }

    runStopwatch.Stop();
    var expectedGames = scripts.Count * (MatrixCatalog.SeedLast - MatrixCatalog.SeedFirst + 1);
    var settled = games.Count(game => MatrixCatalog.IsSettled(game.Outcome));
    var playerWins = games.Count(game => game.Outcome == "PlayerWin");
    var enemyWins = games.Count(game => game.Outcome == "EnemyWin");
    var timeouts = games.Count(game => game.Outcome == "Timeout");
    var exceptions = games.Count(game => game.Outcome == "Exception");
    var allSettled = games.Count == expectedGames && settled == expectedGames && timeouts == 0 && exceptions == 0;

    MatrixPeak? peak = null;
    try
    {
        peak = MatrixPeakSelector.Select(games, scripts);
    }
    catch (Exception exception)
    {
        Console.Error.WriteLine($"could not select a peak target: {exception.Message}");
    }

    var summaries = Enumerable.Range(0, scripts.Count).Select(scriptIndex =>
    {
        var rows = games.Where(game => game.ScriptIndex == scriptIndex).ToArray();
        var best = rows.OrderByDescending(row => row.PeakAliveUnits).ThenBy(row => row.Seed).First();
        return new
        {
            scriptIndex,
            script = scripts[scriptIndex].Name,
            plan = scripts[scriptIndex].Plan,
            games = rows.Length,
            playerWins = rows.Count(row => row.Outcome == "PlayerWin"),
            enemyWins = rows.Count(row => row.Outcome == "EnemyWin"),
            timeouts = rows.Count(row => row.Outcome == "Timeout"),
            exceptions = rows.Count(row => row.Outcome == "Exception"),
            minTicks = rows.Min(row => row.Ticks),
            maxTicks = rows.Max(row => row.Ticks),
            meanTicks = Math.Round(rows.Average(row => (double)row.Ticks), 3),
            meanElapsedSeconds = Math.Round(rows.Average(row => row.ElapsedSeconds), 3),
            maxPeakAliveUnits = rows.Max(row => row.PeakAliveUnits),
            peakSeed = best.Seed,
            peakAliveTick = best.PeakAliveTick,
        };
    }).ToArray();

    var report = new
    {
        schema = MatrixCatalog.Schema,
        generatedAtUtc = generatedAt.ToString("o", CultureInfo.InvariantCulture),
        dataDirectory = dataDirectoryFull,
        presetSha256,
        sliceSchema = data.Slice.Schema,
        buildingCount = data.Slice.Buildings.Count,
        secondsPerTick = SimConstants.SecondsPerTick,
        seedFirst = MatrixCatalog.SeedFirst,
        seedLast = MatrixCatalog.SeedLast,
        tickLimit = MatrixCatalog.TickLimit,
        tickLimitSeconds = MatrixCatalog.TickLimit * SimConstants.SecondsPerTick,
        tieBreak = "highest peakAliveUnits; then lowest scriptIndex (catalog order); then lowest seed",
        elapsedWallSeconds = Math.Round(runStopwatch.Elapsed.TotalSeconds, 3),
        expectedGames,
        totals = new
        {
            games = games.Count,
            settled,
            playerWins,
            enemyWins,
            timeouts,
            exceptions,
            allSettled,
        },
        peak,
        scripts = scripts.Select((script, index) => new { scriptIndex = index, script.Name, script.Plan }),
        scriptSummaries = summaries,
        games,
    };

    var jsonOptions = new JsonSerializerOptions
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };
    File.WriteAllText(jsonPath, JsonSerializer.Serialize(report, jsonOptions) + "\n", new UTF8Encoding(false));

    var csv = new StringBuilder();
    csv.AppendLine("script,script_index,seed,outcome,ticks,elapsed_seconds,peak_alive_units,peak_alive_tick,plan_completed,plan_length,error");
    foreach (var game in games)
    {
        csv.Append(Csv(game.Script)).Append(',')
            .Append(game.ScriptIndex).Append(',')
            .Append(game.Seed).Append(',')
            .Append(game.Outcome).Append(',')
            .Append(game.Ticks).Append(',')
            .Append(game.ElapsedSeconds.ToString("0.###", CultureInfo.InvariantCulture)).Append(',')
            .Append(game.PeakAliveUnits).Append(',')
            .Append(game.PeakAliveTick).Append(',')
            .Append(game.PlanCompleted).Append(',')
            .Append(game.PlanLength).Append(',')
            .Append(Csv(game.Error ?? string.Empty)).AppendLine();
    }

    File.WriteAllText(csvPath, csv.ToString(), new UTF8Encoding(false));

    var text = new StringBuilder();
    text.AppendLine("BastionDuel MVP matrix — 20 scripts × seeds 1..20, single-game tick limit 15000 (600s at 25Hz)");
    text.AppendLine($"schema={MatrixCatalog.Schema}");
    text.AppendLine($"generated_at_utc={generatedAt:o}");
    text.AppendLine($"data_directory={dataDirectoryFull}");
    text.AppendLine($"slice_schema={data.Slice.Schema} buildings={data.Slice.Buildings.Count} preset_sha256={presetSha256 ?? "missing"}");
    text.AppendLine($"games={games.Count} expected={expectedGames} settled={settled} player_wins={playerWins} enemy_wins={enemyWins} timeouts={timeouts} exceptions={exceptions} all_settled={allSettled}");
    text.AppendLine($"tie_break=highest peakAliveUnits; then lowest scriptIndex (catalog order); then lowest seed");
    if (peak is not null)
    {
        text.AppendLine($"peak_script={peak.Script}");
        text.AppendLine($"peak_script_index={peak.ScriptIndex}");
        text.AppendLine($"peak_seed={peak.Seed}");
        text.AppendLine($"peak_alive_units={peak.PeakAliveUnits}");
        text.AppendLine($"peak_alive_tick={peak.PeakAliveTick}");
        text.AppendLine($"peak_plan={string.Join(" ", peak.Plan)}");
        text.AppendLine($"peak_plan_csv={peak.PlanCsv}");
    }

    text.AppendLine();
    text.AppendLine("[per-script summary]");
    text.AppendLine("script_index\tgames\tP\tE\tS\terr\tmin_ticks\tmax_ticks\tmean_ticks\tmax_peak_units\tpeak_seed\tscript");
    foreach (var summary in summaries)
    {
        text.AppendLine(string.Join('\t',
            summary.scriptIndex,
            summary.games,
            summary.playerWins,
            summary.enemyWins,
            summary.timeouts,
            summary.exceptions,
            summary.minTicks,
            summary.maxTicks,
            summary.meanTicks.ToString("0.0", CultureInfo.InvariantCulture),
            summary.maxPeakAliveUnits,
            summary.peakSeed,
            summary.script));
    }

    text.AppendLine();
    text.AppendLine("[games]");
    text.AppendLine("script_index\tseed\tscript\toutcome\tticks\tseconds\tpeak_alive_units\tpeak_tick\tplan_completed\tplan_length\terror");
    foreach (var game in games)
    {
        text.AppendLine(string.Join('\t',
            game.ScriptIndex,
            game.Seed,
            game.Script,
            game.Outcome,
            game.Ticks,
            game.ElapsedSeconds.ToString("0.00", CultureInfo.InvariantCulture),
            game.PeakAliveUnits,
            game.PeakAliveTick,
            game.PlanCompleted,
            game.PlanLength,
            game.Error ?? string.Empty));
    }

    File.WriteAllText(outputPath, text.ToString(), new UTF8Encoding(false));
    Console.WriteLine(
        $"matrix complete | games={games.Count} settled={settled} player_wins={playerWins} enemy_wins={enemyWins} " +
        $"timeouts={timeouts} exceptions={exceptions} wall_s={runStopwatch.Elapsed.TotalSeconds:0.0}");
    if (peak is not null)
    {
        Console.WriteLine(
            $"matrix peak | script={peak.Script} script_index={peak.ScriptIndex} seed={peak.Seed} " +
            $"peak_alive_units={peak.PeakAliveUnits} peak_tick={peak.PeakAliveTick} plan={peak.PlanCsv}");
    }

    Console.WriteLine($"reports: {outputPath} | {csvPath} | {jsonPath}");
    if (!allSettled)
    {
        Console.Error.WriteLine(
            $"matrix failed: {games.Count - settled} of {games.Count} games did not settle normally " +
            $"(timeouts={timeouts}, exceptions={exceptions}).");
        return 1;
    }

    return peak is null ? 1 : 0;
}

static string Csv(string value)
{
    if (value.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0)
    {
        return value;
    }

    return "\"" + value.Replace("\"", "\"\"") + "\"";
}
