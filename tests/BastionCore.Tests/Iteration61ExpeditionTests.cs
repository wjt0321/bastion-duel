using System.Reflection;
using System.Text.RegularExpressions;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public sealed class Iteration61ExpeditionTests
{
    private static readonly GameData Data =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static readonly string[] AllRaces =
    {
        "人類", "夜精靈", "機械", "獸人", "北方", "精靈", "納迦", "混亂", "不死", "墮落",
    };

    [Fact]
    public void ExpeditionRunState_GeneratesFiveDistinctStagesAndUniqueBlessingChoices()
    {
        var run = ExpeditionRunState.CreateNew("人類", 12345, AllRaces);
        Assert.Equal(5, run.Stages.Count);
        Assert.Equal(5, run.Stages.Select(s => s.EnemyRace).Distinct().Count());
        Assert.DoesNotContain(run.Stages, s => s.EnemyRace == "人類");
        Assert.Equal(AiDifficulty.Casual, run.Stages[0].Difficulty);
        Assert.Equal(AiDifficulty.Standard, run.Stages[1].Difficulty);
        Assert.Equal(AiDifficulty.Hard, run.Stages[4].Difficulty);
        Assert.True(run.Stages[4].EnemyCastleHpMultiplier > 1.2);

        var rawCode = new Regex(@"\b[A-Za-z][0-9][0-9A-Za-z]{2}\b");
        foreach (var b in ExpeditionCatalog.All)
        {
            Assert.DoesNotMatch(rawCode, b.Title);
            Assert.DoesNotMatch(rawCode, b.Subtitle);
            Assert.DoesNotMatch(rawCode, b.Description);
        }

        var choices1 = run.RollBlessingChoices(3);
        Assert.Equal(3, choices1.Count);
        Assert.Equal(3, choices1.Select(c => c.Id).Distinct().Count());
        Assert.True(run.SelectBlessingAndAdvance(choices1[0].Id));
        Assert.Equal(1, run.CurrentStageIndex);

        var choices2 = run.RollBlessingChoices(3);
        Assert.DoesNotContain(choices2, c => c.Id == choices1[0].Id);
    }

    [Fact]
    public void ExpeditionModifiers_ApplyAcrossEconomyCombatTechStrikeAndCastle()
    {
        var mods = new ExpeditionModifiers(
            BonusPlayerGold: 200,
            BonusPlayerLumber: 80,
            PlayerIncomeMultiplier: 1.20,
            PlayerUnitHpMultiplier: 1.15,
            PlayerUnitDamageMultiplier: 1.15,
            PlayerTechCostFactor: 0.70,
            ExtraPlayerTacticalStrikes: 1,
            PlayerTacticalStrikeUnlockSeconds: 60.0,
            BonusPlayerCastleHp: 3000,
            PlayerCastleInvulnerableSeconds: 20.0,
            PlayerSpawnIntervalFactor: 0.88,
            EnemyCastleHpMultiplier: 1.25);

        var baseline = new BattleSimulation(Data, 77, enableAi: false, enableTechMode: true, playerRace: "人類", enemyRace: "獸人");
        var boosted = new BattleSimulation(Data, 77, enableAi: false, enableTechMode: true, playerRace: "人類", enemyRace: "獸人", expeditionModifiers: mods);

        Assert.Equal(baseline.Player.Gold + 200, boosted.Player.Gold);
        Assert.Equal(baseline.Player.Lumber + 80, boosted.Player.Lumber);
        Assert.Equal(baseline.Player.CastleMaxHp + 3000, boosted.Player.CastleMaxHp);
        Assert.Equal((int)Math.Round(baseline.Enemy.CastleMaxHp * 1.25), boosted.Enemy.CastleMaxHp);
        Assert.Equal(2, boosted.Player.TacticalStrikeCharges);
        Assert.Equal(60.0, boosted.GetTacticalStrikeUnlockRemainingSeconds(), 3);
        Assert.True(boosted.GetNextIncomeGold(boosted.Player) > baseline.GetNextIncomeGold(baseline.Player));

        var nextTech = boosted.GetNextTechUpgrade(boosted.Player)!;
        var (effG, effL) = boosted.GetEffectiveTechCost(boosted.Player, nextTech);
        Assert.Equal((int)Math.Floor(nextTech.GoldCost * 0.70), effG);
        Assert.Equal((int)Math.Floor(nextTech.LumberCost * 0.70), effL);

        // Verify player castle stays invulnerable at 15s while enemy castle does not.
        SimHarness.StepTicks(boosted, 15 * SimConstants.TicksPerSecond);
        Assert.True(boosted.IsCastleInvulnerable(FactionId.Player));
        Assert.False(boosted.IsCastleInvulnerable(FactionId.Enemy));

        // Verify spawned unit HP and weapon damage scale.
        var spawnMethod = typeof(BattleSimulation).GetMethod("SpawnSummonedUnitAt", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var footman = Data.GetUnit("hfoo");
        var baseUnit = (UnitState)spawnMethod.Invoke(baseline, new object?[] { FactionId.Player, footman, 1500.0, BattleGeometry.SingleLaneCenterY, null, false, null })!;
        var boostUnit = (UnitState)spawnMethod.Invoke(boosted, new object?[] { FactionId.Player, footman, 1500.0, BattleGeometry.SingleLaneCenterY, null, false, null })!;
        Assert.True(boostUnit.MaxHp > baseUnit.MaxHp * 1.14);
        Assert.True(boostUnit.TuningWeaponDamageScale > baseUnit.TuningWeaponDamageScale * 1.14);
    }

    [Fact]
    public void NightElfTechModeOverrides_AreNormalizedAboveNineSeconds()
    {
        var techData = Data.WithTechMode();
        var rules = techData.GetRaceSlice("夜精靈").ProductionRules!;
        Assert.Equal(13.0, rules.SpawnIntervalSecondsByBuildingId["h03D"], 6);
        Assert.Equal(13.0, rules.SpawnIntervalSecondsByBuildingId["h07L"], 6);
        Assert.Equal(14.0, rules.SpawnIntervalSecondsByBuildingId["h07D"], 6);
        Assert.Equal(15.0, rules.SpawnIntervalSecondsByBuildingId["h03E"], 6);
        Assert.Equal(15.0, rules.SpawnIntervalSecondsByBuildingId["h028"], 6);
        Assert.Equal(15.0, rules.SpawnIntervalSecondsByBuildingId["h07N"], 6);
        Assert.Equal(135, techData.GetBuilding("h03D").GoldCost);
        Assert.Equal(135, techData.GetBuilding("h07L").GoldCost);

        // Non-tech base values remain untouched.
        var baseRules = Data.GetRaceSlice("夜精靈").ProductionRules!;
        Assert.Equal(16.0, baseRules.SpawnIntervalSecondsByBuildingId["h03D"], 6);
        Assert.Equal(16.0, baseRules.SpawnIntervalSecondsByBuildingId["h07L"], 6);
    }
}
