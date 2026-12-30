using System.Globalization;
using BastionDuel.Core.Simulation;

namespace BastionDuel.Game;

public enum LaneFlagKind
{
    EmptySocket,
    PlayerTriangle,
    EnemySwallowtail,
}

/// <summary>
/// Pure view model for top-bar bridge badge, bridge world flag/steles, minimap bridge icon
/// and income delta text. Ownership and payouts come from BattleSimulation; contest icons
/// use ONLY player-visible ground units so hidden units are never leaked. Fresh flip pulse
/// lasts 0.6s (15 ticks), repeated flips never queue sound here.
/// </summary>
public readonly record struct LanePresentationSnapshot(
    FactionId? Owner,
    bool PlayerVisibleGroundInBand,
    bool EnemyVisibleGroundInBand,
    double TicksUntilNextIncomeSeconds,
    double IncomeIntervalSeconds,
    double BonusPercent,
    int NextLaneBonusPreviewGold,
    int? LastPlayerLaneBonusGold,
    long LastPlayerPayoutTick,
    bool HasPlayerSettlement,
    long CurrentTick,
    int TotalLaneBonusGold,
    long LastFlipTick,
    FactionId? LastFlipNewOwner)
{
    public const int FreshFlipTicks = 15; // 0.6s at 25 Hz
    public const int DeltaLineShowTicks = 100; // 4s transient suffix on income strip

    public bool ContestedVisible => PlayerVisibleGroundInBand && EnemyVisibleGroundInBand;
    public bool ShowClashSymbol => ContestedVisible;
    public bool ShowEmptySocket => Owner is null;
    public bool ShowConvergePulse => IsFreshFlip && LastFlipNewOwner == FactionId.Player;

    public bool IsFreshFlip =>
        CurrentTick - LastFlipTick >= 0 && CurrentTick - LastFlipTick < FreshFlipTicks;

    public LaneFlagKind FlagKind => Owner switch
    {
        FactionId.Player => LaneFlagKind.PlayerTriangle,
        FactionId.Enemy => LaneFlagKind.EnemySwallowtail,
        _ => LaneFlagKind.EmptySocket,
    };

    private string Pct => BonusPercent.ToString("0.#", CultureInfo.InvariantCulture);
    private string Countdown => TicksUntilNextIncomeSeconds.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>Core phrase per doc 83 section 05 (without payout countdown).</summary>
    public string StatusPhrase
    {
        get
        {
            if (IsFreshFlip && LastFlipNewOwner == FactionId.Enemy)
            {
                return $"中场失守 · 敌方金币 +{Pct}%";
            }

            if (ContestedVisible)
            {
                return Owner switch
                {
                    FactionId.Player => $"双方争夺 · 我方仍享 +{Pct}%",
                    FactionId.Enemy => $"双方争夺 · 敌方仍享 +{Pct}%",
                    _ => "双方争夺 · 暂无归属",
                };
            }

            return Owner switch
            {
                FactionId.Player => $"我方占领 · 周期金币 +{Pct}%",
                FactionId.Enemy => $"敌方占领 · 敌方金币 +{Pct}%",
                // Reports public ownership, never claims band is empty (stealth-safe).
                _ => $"中场无主 · 地面兵独占可得 +{Pct}%",
            };
        }
    }

    public string TopBarText => $"{StatusPhrase} · {Countdown}s 后发钱";
    public string BridgeLabelText => $"古桥 · {StatusPhrase}";

    /// <summary>Gold-strip suffix for actual settled lane bonus; empty when delta is zero or stale.</summary>
    public string SettledDeltaSuffix
    {
        get
        {
            if (!HasPlayerSettlement || LastPlayerLaneBonusGold is not > 0)
            {
                return string.Empty;
            }

            return CurrentTick - LastPlayerPayoutTick is >= 0 and < DeltaLineShowTicks
                ? $" · 本次中场 +{LastPlayerLaneBonusGold} 金"
                : string.Empty;
        }
    }

    /// <summary>Short line for hover card payout summary (explains zero delta by truncation).</summary>
    public string LastSettlementLine
    {
        get
        {
            if (!HasPlayerSettlement)
            {
                return $"尚未发钱 · 按当前归属预计下次多发 {NextLaneBonusPreviewGold} 金（预计，以实际结算为准）";
            }

            return LastPlayerLaneBonusGold is > 0
                ? $"本次中场 +{LastPlayerLaneBonusGold} 金"
                : "上次发钱中场额外 +0 金（周期基数乘以倍率后整数截断，未产生额外整数金）";
        }
    }
}

public static class LaneStatusViewLogic
{
    public static LanePresentationSnapshot Create(BattleSimulation sim)
    {
        ArgumentNullException.ThrowIfNull(sim);
        var left = sim.LaneClaimLeft;
        var right = sim.LaneClaimRight;
        var pGround = false;
        var eGround = false;
        foreach (var u in sim.Units)
        {
            if (!u.IsAlive || u.Lane != BattleLane.Single || u.Definition.IsFlying)
            {
                continue;
            }

            if (u.X < left || u.X > right)
            {
                continue;
            }

            if (!sim.IsUnitVisibleToFaction(FactionId.Player, u))
            {
                continue;
            }

            if (u.Owner == FactionId.Player) pGround = true;
            else eGround = true;
        }

        LaneIncomeSettledEvent? lastPlayerIncome = null;
        for (var i = sim.RecentLaneIncomeSettledEvents.Count - 1; i >= 0; i--)
        {
            if (sim.RecentLaneIncomeSettledEvents[i].Faction == FactionId.Player)
            {
                lastPlayerIncome = sim.RecentLaneIncomeSettledEvents[i];
                break;
            }
        }

        long lastFlipTick = -100000;
        FactionId? lastFlipOwner = null;
        foreach (var ev in sim.RecentLaneOwnerChangedEvents)
        {
            if (ev.Tick >= lastFlipTick)
            {
                lastFlipTick = ev.Tick;
                lastFlipOwner = ev.NewOwner;
            }
        }

        return new LanePresentationSnapshot(
            sim.GetLaneOwner(),
            pGround,
            eGround,
            sim.TimeUntilNextIncomeSeconds,
            sim.IncomeIntervalTicks * SimConstants.SecondsPerTick,
            sim.GetLaneDominanceBonusRatio(FactionId.Player) * 100.0,
            sim.GetNextLaneBonusPreviewGold(FactionId.Player),
            lastPlayerIncome?.LaneBonusGold,
            lastPlayerIncome?.Tick ?? 0,
            lastPlayerIncome is not null,
            sim.Tick,
            sim.GetTotalLaneBonusGold(FactionId.Player),
            lastFlipTick,
            lastFlipOwner);
    }
}
