using System.Globalization;
using System.Text.RegularExpressions;
using BastionDuel.Core.Simulation;

namespace BastionDuel.Game;

/// <summary>
/// Pure text helpers keeping card mechanism descriptions, placed-building timers and
/// onboarding copy on the exact per-match effective training interval (ticks / 25 Hz).
/// Never hand-fill spawn seconds.
/// </summary>
public static partial class HudMechanismText
{
    // Matches spawn cadence phrasing only ("每 10 秒产出" / "每20秒一次训练"), never
    // functional building cooldowns like "每 4 秒 50%" or "每 12 秒向...发射".
    [GeneratedRegex(@"(?:(建成后)|(基础))?每\s*\d+(?:\.\d+)?\s*秒\s*(?:一次)?(训练|产出)", RegexOptions.CultureInvariant)]
    private static partial Regex SpawnCadenceRegex();

    [GeneratedRegex(@"且周期缩短至\s*\d+(?:\.\d+)?\s*秒", RegexOptions.CultureInvariant)]
    private static partial Regex StaleTechShortenRegex();

    /// <summary>Strip hand-filled spawn seconds from MechanismFor copy so the live tick line owns the number.</summary>
    public static string CleanCycleText(string raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        var cleaned = SpawnCadenceRegex().Replace(raw, m =>
        {
            var prefix = m.Groups[1].Success ? "建成后" : string.Empty;
            return prefix + "定期" + m.Groups[3].Value;
        });
        return StaleTechShortenRegex().Replace(cleaned, "且周期按本局科技模式调整");
    }

    public static string FormatSecondsFromTicks(int ticks) =>
        (Math.Max(0, ticks) * SimConstants.SecondsPerTick).ToString("0.##", CultureInfo.InvariantCulture);

    public static string FormatSeconds(double seconds) =>
        seconds.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Real pause/construct/training reason for a placed producer (never claims 8.5s unconditionally).</summary>
    public static string ProducerStateText(ProducerTrainingState state, BuildingState building, int intervalTicks)
    {
        var remainingSeconds = Math.Max(
            0,
            (int)Math.Ceiling(Math.Max(0, building.SpawnRemainingTicks) * SimConstants.SecondsPerTick));
        return state switch
        {
            ProducerTrainingState.Destroyed => "已摧毁",
            ProducerTrainingState.NotProducer => "功能建筑（不产兵）",
            ProducerTrainingState.UnderConstruction =>
                $"施工中 · 还需 {Math.Max(1, (int)Math.Ceiling(Math.Max(0, building.ConstructionRemainingTicks) * SimConstants.SecondsPerTick))} 秒",
            ProducerTrainingState.PausedByPlayer => "已暂停出兵 · 训练计时暂停",
            ProducerTrainingState.PopulationFull => "场上单位名额已满 · 训练计时暂停",
            ProducerTrainingState.GateWaveHolding => "守门波蓄势中 · 出兵暂缓",
            ProducerTrainingState.Frozen => "建筑被冻结 · 训练计时暂停",
            _ => $"训练中 · 下兵还需约 {Math.Max(1, remainingSeconds)} 秒（周期 {FormatSecondsFromTicks(intervalTicks)} 秒）",
        };
    }
}
