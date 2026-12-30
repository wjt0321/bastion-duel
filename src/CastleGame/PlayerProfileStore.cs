using Godot;

namespace BastionDuel.Game;

/// <summary>Lightweight local career record stored separately from display/audio settings.</summary>
public sealed class PlayerProfile
{
    public int TotalWins { get; set; }
    public int TotalLosses { get; set; }
    public int ExpeditionClears { get; set; }
    public int DailyChallengeClears { get; set; }
    public double BestDailySeconds { get; set; }
    public string LastDailyDateCleared { get; set; } = string.Empty;
    public HashSet<string> ClearedRaces { get; } = new(StringComparer.Ordinal);
    public HashSet<string> ClearedDailyDates { get; } = new(StringComparer.Ordinal);
    public bool HasClearedDailyDate(string dateKey) => ClearedDailyDates.Contains(dateKey);
    public bool OnboardingDone { get; set; }
    public int OnboardingCompletedMask { get; set; }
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
        // Veterans with prior finished matches default to counter-summary only (guide off)
        // unless they explicitly reopen it from Help.
        var hasSavedOnboarding = config.HasSectionKey(Section, "onboarding_done");
        profile.OnboardingDone = hasSavedOnboarding
            ? config.GetValue(Section, "onboarding_done", false).AsBool()
            : profile.TotalWins + profile.TotalLosses > 0;
        profile.OnboardingCompletedMask = Math.Max(0, config.GetValue(Section, "onboarding_completed_mask", 0).AsInt32());
        profile.ExpeditionClears = Math.Max(0, config.GetValue(Section, "expedition_clears", 0).AsInt32());
        profile.DailyChallengeClears = Math.Max(0, config.GetValue(Section, "daily_clears", 0).AsInt32());
        profile.BestDailySeconds = Math.Max(0.0, config.GetValue(Section, "best_daily_seconds", 0.0).AsDouble());
        profile.LastDailyDateCleared = config.GetValue(Section, "last_daily_date_cleared", string.Empty).AsString();
        var racesCsv = config.GetValue(Section, "cleared_races", string.Empty).AsString();
        if (!string.IsNullOrWhiteSpace(racesCsv))
        {
            foreach (var token in racesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                profile.ClearedRaces.Add(token);
            }
        }

        var dailyDatesCsv = config.GetValue(Section, "cleared_daily_dates", string.Empty).AsString();
        if (!string.IsNullOrWhiteSpace(dailyDatesCsv))
        {
            foreach (var token in dailyDatesCsv.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                profile.ClearedDailyDates.Add(token);
            }
        }

        return profile;
    }

    public static void RecordMatch(
        bool playerWon,
        bool isExpeditionClear,
        string playerRace,
        bool isDailyChallenge = false,
        string? dailyDateKey = null,
        double elapsedSeconds = 0.0)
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

        if (playerWon && isDailyChallenge)
        {
            profile.DailyChallengeClears++;
            if (!string.IsNullOrWhiteSpace(dailyDateKey))
            {
                profile.LastDailyDateCleared = dailyDateKey;
                profile.ClearedDailyDates.Add(dailyDateKey);
            }

            if (elapsedSeconds > 0.0 &&
                (profile.BestDailySeconds <= 0.0 || elapsedSeconds < profile.BestDailySeconds))
            {
                profile.BestDailySeconds = elapsedSeconds;
            }
        }

        var recentDailyDates = profile.ClearedDailyDates
            .OrderByDescending(d => d, StringComparer.Ordinal)
            .Take(14)
            .OrderBy(d => d, StringComparer.Ordinal);

        var config = new ConfigFile();
        _ = config.Load(DefaultProfilePath); // preserve onboarding preference keys
        config.SetValue(Section, "onboarding_done", profile.OnboardingDone);
        config.SetValue(Section, "onboarding_completed_mask", profile.OnboardingCompletedMask);
        config.SetValue(Section, "total_wins", profile.TotalWins);
        config.SetValue(Section, "total_losses", profile.TotalLosses);
        config.SetValue(Section, "expedition_clears", profile.ExpeditionClears);
        config.SetValue(Section, "daily_clears", profile.DailyChallengeClears);
        config.SetValue(Section, "best_daily_seconds", profile.BestDailySeconds);
        config.SetValue(Section, "last_daily_date_cleared", profile.LastDailyDateCleared);
        config.SetValue(Section, "cleared_daily_dates", string.Join(",", recentDailyDates));
        config.SetValue(Section, "cleared_races", string.Join(",", profile.ClearedRaces.OrderBy(r => r, StringComparer.Ordinal)));
        _ = config.Save(DefaultProfilePath);
    }

    public static void SaveOnboarding(int completedMask, bool done)
    {
        if (WritesDisabled)
        {
            return;
        }

        var config = new ConfigFile();
        _ = config.Load(DefaultProfilePath);
        config.SetValue(Section, "onboarding_done", done);
        config.SetValue(Section, "onboarding_completed_mask", completedMask);
        _ = config.Save(DefaultProfilePath);
    }

    public static string FormatSummary()
    {
        var p = Load();
        if (p.TotalWins == 0 && p.TotalLosses == 0)
        {
            return "生涯战绩：尚未开局 · 支持自由遭遇战、每日挑战与 5 关十族远征";
        }

        var summary = $"生涯战绩：胜 {p.TotalWins} 负 {p.TotalLosses} · 远征通关 {p.ExpeditionClears} 次（{p.ClearedRaces.Count}/10 族）";
        if (p.DailyChallengeClears > 0)
        {
            var whole = Math.Max(0, (int)Math.Floor(p.BestDailySeconds));
            var bestText = whole > 0 ? $"，最快 {whole / 60:00}:{whole % 60:00}" : string.Empty;
            summary += $" · 每日挑战 {p.DailyChallengeClears} 胜{bestText}";
        }

        return summary;
    }
}
