namespace BastionDuel.Core.Simulation;

/// <summary>
/// Optional symmetric match mutators chosen on the main menu (or locked by a
/// Daily Challenge). All flags default to false so baseline rules and existing
/// test expectations remain unchanged.
/// </summary>
public sealed record MatchMutators(
    bool DoubleEconomy = false,
    bool HighPopulation = false,
    bool BlitzEndgame = false,
    bool TacticalBarrage = false)
{
    public const int HighPopulationMinCap = 24;
    public const double BlitzEndgameStartSeconds = 180.0;
    public const double BlitzEndgameStepMultiplier = 1.25;
    public const int TacticalBarrageExtraCharges = 2;
    public const double TacticalBarrageUnlockSeconds = 45.0;

    public static MatchMutators None { get; } = new();

    public bool HasAny => DoubleEconomy || HighPopulation || BlitzEndgame || TacticalBarrage;

    public int ActiveCount =>
        (DoubleEconomy ? 1 : 0) +
        (HighPopulation ? 1 : 0) +
        (BlitzEndgame ? 1 : 0) +
        (TacticalBarrage ? 1 : 0);

    public string FormatShortTags()
    {
        if (!HasAny)
        {
            return "标准";
        }

        var tags = new List<string>(4);
        if (DoubleEconomy) tags.Add("双倍财政");
        if (HighPopulation) tags.Add("大军压境");
        if (BlitzEndgame) tags.Add("极速终盘");
        if (TacticalBarrage) tags.Add("战术齐射");
        return string.Join("·", tags);
    }
}

/// <summary>
/// Deterministic daily skirmish generated solely from a calendar date so any
/// player on the same day gets the same matchup, seed, and rotating mutator.
/// </summary>
public sealed record DailyChallengeSpec(
    string DateKey,
    int Seed,
    string PlayerRace,
    string EnemyRace,
    AiDifficulty Difficulty,
    MatchMutators Mutators)
{
    public static readonly IReadOnlyList<string> TenRaces = new[]
    {
        "人類", "夜精靈", "機械", "獸人", "北方", "精靈", "納迦", "混亂", "不死", "墮落",
    };

    public static DailyChallengeSpec ForToday() => ForDate(DateOnly.FromDateTime(DateTime.Now));

    public static DailyChallengeSpec ForDate(DateOnly date)
    {
        var seed = date.Year * 10000 + date.Month * 100 + date.Day;
        var hash = unchecked((uint)seed * 2654435761u);
        var hash2 = unchecked((hash ^ (hash >> 13)) * 2246822519u);
        var raceCount = TenRaces.Count;
        var playerIndex = (int)(hash % (uint)raceCount);
        var enemyOffset = 1 + (int)((hash2 % (uint)(raceCount - 1)));
        var enemyIndex = (playerIndex + enemyOffset) % raceCount;

        var mutatorSlot = (int)((hash ^ (hash2 >> 7)) % 4u);
        var mutators = mutatorSlot switch
        {
            0 => new MatchMutators(DoubleEconomy: true),
            1 => new MatchMutators(HighPopulation: true),
            2 => new MatchMutators(BlitzEndgame: true),
            _ => new MatchMutators(TacticalBarrage: true),
        };

        return new DailyChallengeSpec(
            $"{date.Year:0000}-{date.Month:00}-{date.Day:00}",
            seed,
            TenRaces[playerIndex],
            TenRaces[enemyIndex],
            AiDifficulty.Hard,
            mutators);
    }
}
