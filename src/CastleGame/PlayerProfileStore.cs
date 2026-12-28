using Godot;

namespace BastionDuel.Game;

/// <summary>Lightweight local career record stored separately from display/audio settings.</summary>
public sealed class PlayerProfile
{
    public int TotalWins { get; set; }
    public int TotalLosses { get; set; }
    public int ExpeditionClears { get; set; }
    public HashSet<string> ClearedRaces { get; } = new(StringComparer.Ordinal);
}

public static class PlayerProfileStore
{
    public const string DefaultProfilePath = "user://profile.cfg";
    private const string Section = "career";

    public static bool WritesDisabled { get; set; }

    public static PlayerProfile Load()
    {
        var profile = new PlayerProfile();
        var config = new ConfigFile();
        if (config.Load(DefaultProfilePath) != Error.Ok)
        {
            return profile;
        }

        profile.TotalWins = Math.Max(0, config.GetValue(Section, "total_wins", 0).AsInt32());
        profile.TotalLosses = Math.Max(0, config.GetValue(Section, "total_losses", 0).AsInt32());
        profile.ExpeditionClears = Math.Max(0, config.GetValue(Section, "expedition_clears", 0).AsInt32());
        var racesCsv = config.GetValue(Section, "cleared_races", string.Empty).AsString();
        if (!string.IsNullOrWhiteSpace(racesCsv))
        {
            foreach (var token in racesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                profile.ClearedRaces.Add(token);
            }
        }

        return profile;
    }

    public static void RecordMatch(bool playerWon, bool isExpeditionClear, string playerRace)
    {
        if (WritesDisabled)
        {
            return;
        }

        var profile = Load();
        if (playerWon)
        {
            profile.TotalWins++;
        }
        else
        {
            profile.TotalLosses++;
        }

        if (isExpeditionClear)
        {
            profile.ExpeditionClears++;
            if (!string.IsNullOrWhiteSpace(playerRace))
            {
                profile.ClearedRaces.Add(playerRace);
            }
        }

        var config = new ConfigFile();
        config.SetValue(Section, "total_wins", profile.TotalWins);
        config.SetValue(Section, "total_losses", profile.TotalLosses);
        config.SetValue(Section, "expedition_clears", profile.ExpeditionClears);
        config.SetValue(Section, "cleared_races", string.Join(",", profile.ClearedRaces.OrderBy(r => r, StringComparer.Ordinal)));
        _ = config.Save(DefaultProfilePath);
    }

    public static string FormatSummary()
    {
        var p = Load();
        if (p.TotalWins == 0 && p.TotalLosses == 0)
        {
            return "生涯战绩：尚未开局 · 支持自由遭遇战与 5 关十族远征";
        }

        return $"生涯战绩：胜 {p.TotalWins} 负 {p.TotalLosses} · 远征通关 {p.ExpeditionClears} 次（{p.ClearedRaces.Count}/10 族）";
    }
}
