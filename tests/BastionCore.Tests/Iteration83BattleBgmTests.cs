using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

public sealed class Iteration83BattleBgmTests
{
    private static BgmStageInput BaseInput(BgmLogicStage stage, double t, double secondsSinceSwitch, double? lastAttack, bool consumed) =>
        new(
            stage,
            t,
            secondsSinceSwitch,
            lastAttack,
            UnitsCount: 3,
            PlayerCastleHpRatio: 1.0,
            EnemyCastleHpRatio: 1.0,
            EndgameAcceleration: false,
            FirstBattleFallbackConsumed: consumed);

    [Fact]
    public void SilentMatch_InitialFortySecondTriggerFiresOnlyOnceAndNeverLoopsBackToBattle()
    {
        // Cold start -> March, zero attacks anywhere in the match.
        Assert.Equal(BgmLogicStage.March, BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.March, 39.5, 39.5, null, false)).TargetStage);

        var first = BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.March, 40.0, 40.0, null, false));
        Assert.Equal(BgmLogicStage.Battle, first.TargetStage);
        Assert.True(first.NextFirstBattleFallbackConsumed);
        Assert.Equal("initial_march_trigger", first.Reason);

        // Inside dwell before 12s: stays Battle even with zero attacks.
        Assert.Equal(BgmLogicStage.Battle, BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.Battle, 48.0, 8.0, null, true)).TargetStage);

        // After 12s dwell and >=8s silence: retreats to March.
        var retreat = BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.Battle, 52.0, 12.0, null, true));
        Assert.Equal(BgmLogicStage.March, retreat.TargetStage);
        Assert.Equal("disengage_8s_silence", retreat.Reason);
        Assert.True(retreat.NextFirstBattleFallbackConsumed);

        // Simulate 10 minutes of continued silence with many units on field: must NEVER re-enter Battle.
        for (var t = 52.5; t <= 652.0; t += 0.5)
        {
            var d = BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.March, t, t - 52.0, null, true) with { UnitsCount = 24 });
            Assert.Equal(BgmLogicStage.March, d.TargetStage);
        }
    }

    [Fact]
    public void ReEngagementAfterRetreat_RequiresFreshAttackEvent_NotElapsedOrUnitCount()
    {
        // Retreated to March at t=52 after consuming initial trigger; elapsed=120, units=30, no attacks.
        Assert.Equal(BgmLogicStage.March, BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.March, 120.0, 68.0, null, true) with { UnitsCount = 30 }).TargetStage);

        // Null last-attack vs exact 0.0 timestamp are distinct: an attack timestamp of 0.0 IS valid activity.
        Assert.Equal(BgmLogicStage.Battle, BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.March, 0.5, 12.0, 0.0, true)).TargetStage);
        Assert.Equal(BgmLogicStage.March, BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.March, 12.6, 12.6, 0.0, true)).TargetStage);

        // Fresh attack at t=120 but still inside 12s dwell from the retreat switch -> waits for dwell; enters once dwell satisfied.
        var inDwell = BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.March, 120.0, 5.0, 119.0, true));
        Assert.Equal(BgmLogicStage.March, inDwell.TargetStage);
        var afterDwell = BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.March, 125.0, 12.5, 124.8, true));
        Assert.Equal(BgmLogicStage.Battle, afterDwell.TargetStage);
        Assert.Equal("engage_attack", afterDwell.Reason);

        // Battle retreats after 8s of no new attack events while castles are healthy.
        var stillFighting = BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.Battle, 130.0, 5.0, 123.0, true));
        Assert.Equal(BgmLogicStage.Battle, stillFighting.TargetStage);
        var cooled = BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.Battle, 140.0, 15.0, 131.0, true));
        Assert.Equal(BgmLogicStage.March, cooled.TargetStage);
    }

    [Fact]
    public void InitialUnitsThreshold_OnlyTriggersBeforeFirstBattleFallbackConsumed()
    {
        var unitsTrigger = BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.March, 22.0, 22.0, null, false) with { UnitsCount = 8 });
        Assert.Equal(BgmLogicStage.Battle, unitsTrigger.TargetStage);
        Assert.True(unitsTrigger.NextFirstBattleFallbackConsumed);

        var later = BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.March, 90.0, 30.0, null, true) with { UnitsCount = 40 });
        Assert.Equal(BgmLogicStage.March, later.TargetStage);
    }

    [Fact]
    public void Endgame_LatchesOverridesDwellAndNeverReturnsToMarchOrBattle()
    {
        var castleLow = BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.March, 5.0, 1.0, null, false) with { PlayerCastleHpRatio = 0.60 });
        Assert.Equal(BgmLogicStage.Endgame, castleLow.TargetStage);

        var hold = BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.Endgame, 600.0, 500.0, null, true));
        Assert.Equal(BgmLogicStage.Endgame, hold.TargetStage);

        var menuScene = BattleBgmLogic.EvaluateStage(BaseInput(BgmLogicStage.Menu, 120.0, 120.0, null, false));
        Assert.Equal(BgmLogicStage.Menu, menuScene.TargetStage);
    }

    [Fact]
    public void ResolveTrack_KeepsMenuAndEndgameAndSwapsOnlyMarchBattleForAlternateVariant()
    {
        Assert.Equal(BgmTrackChoice.March, BattleBgmLogic.ResolveTrack(BgmLogicStage.March, useAlternateMusic: false));
        Assert.Equal(BgmTrackChoice.Battle, BattleBgmLogic.ResolveTrack(BgmLogicStage.Battle, useAlternateMusic: false));
        Assert.Equal(BgmTrackChoice.MarchAlt, BattleBgmLogic.ResolveTrack(BgmLogicStage.March, useAlternateMusic: true));
        Assert.Equal(BgmTrackChoice.BattleAlt, BattleBgmLogic.ResolveTrack(BgmLogicStage.Battle, useAlternateMusic: true));
        Assert.Equal(BgmTrackChoice.Menu, BattleBgmLogic.ResolveTrack(BgmLogicStage.Menu, true));
        Assert.Equal(BgmTrackChoice.Endgame, BattleBgmLogic.ResolveTrack(BgmLogicStage.Endgame, true));
        Assert.Equal(BgmTrackChoice.None, BattleBgmLogic.ResolveTrack(BgmLogicStage.None, true));

        Assert.Equal(BattleBgmLogic.ClassicMusicKey, BattleBgmLogic.NormalizeMusicVariant("unexpected"));
        Assert.Equal(BattleBgmLogic.AlternateMusicKey, BattleBgmLogic.NormalizeMusicVariant("alternate"));
        Assert.Equal("原创备选", BattleBgmLogic.MusicVariantDisplayName("alternate"));
        Assert.Equal("经典配乐", BattleBgmLogic.MusicVariantDisplayName(null));
    }
}
