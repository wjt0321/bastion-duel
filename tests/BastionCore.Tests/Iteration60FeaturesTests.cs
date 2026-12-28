using System.Reflection;
using System.Text.RegularExpressions;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public sealed class Iteration60FeaturesTests
{
    private static readonly GameData Data =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static BattleSimulation CreateSim(
        string playerRace = "人類",
        string enemyRace = "人類",
        AiDifficulty difficulty = AiDifficulty.Standard,
        bool enableAi = false,
        ulong seed = 101) =>
        new(Data, seed, enableAi: enableAi, enableTechMode: true, playerRace: playerRace, enemyRace: enemyRace, aiDifficulty: difficulty);

    [Fact]
    public void AttackFxCatalog_RoutesNonStarterUnitsByTraitInsteadOfArrowFallback()
    {
        // Existing starter mappings stay intact.
        Assert.Equal(AttackFxKind.Arrow, AttackFxCatalog.Resolve(Data.GetUnit("hrif")).Kind);
        Assert.Equal(AttackFxKind.Fireball, AttackFxCatalog.Resolve(Data.GetUnit("h013")).Kind);
        Assert.Equal(AttackFxKind.MortarShell, AttackFxCatalog.Resolve(Data.GetUnit("hmtm")).Kind);
        Assert.Equal(AttackFxKind.Rocket, AttackFxCatalog.Resolve(Data.GetUnit("h0A2")).Kind);
        Assert.Equal(AttackFxKind.RifleShot, AttackFxCatalog.Resolve(Data.GetUnit("h05C")).Kind);

        // Mechanical ranged unit (M1A2 tank) should no longer fire green arrows.
        var m1a2 = Data.GetUnit("h002");
        Assert.NotEqual(AttackFxKind.Arrow, AttackFxCatalog.Resolve(m1a2).Kind);

        // Verify siege units resolve to MortarShell.
        var siege = Data.Units.Values.FirstOrDefault(u => u.PrimaryAttack.Range > 150 && u.PrimaryAttack.Type == AttackType.Siege);
        if (siege is not null)
        {
            Assert.Equal(AttackFxKind.MortarShell, AttackFxCatalog.Resolve(siege).Kind);
        }

        // Verify ranged magic units of North / Undead / Chaos / Fallen / Elf.
        var northMage = Data.Units.Values.FirstOrDefault(u => u.Race == "北方" && u.PrimaryAttack.Range > 150 && u.PrimaryAttack.Type == AttackType.Magic);
        if (northMage is not null)
        {
            Assert.Equal(AttackFxKind.FrostBolt, AttackFxCatalog.Resolve(northMage).Kind);
        }

        var undeadMage = Data.Units.Values.FirstOrDefault(u => u.Race == "不死" && u.PrimaryAttack.Range > 150 && u.PrimaryAttack.Type == AttackType.Magic);
        if (undeadMage is not null)
        {
            Assert.Equal(AttackFxKind.ShadowOrb, AttackFxCatalog.Resolve(undeadMage).Kind);
        }

        var elfMage = Data.Units.Values.FirstOrDefault(u => u.Race == "精靈" && u.PrimaryAttack.Range > 150 && u.PrimaryAttack.Type == AttackType.Magic && !u.IsMechanical);
        if (elfMage is not null)
        {
            Assert.Equal(AttackFxKind.EnergyBeam, AttackFxCatalog.Resolve(elfMage).Kind);
        }
    }

    [Fact]
    public void AiDifficulty_DefaultsToStandardAndAcceptsAllTiers()
    {
        var defaultSim = new BattleSimulation(Data, seed: 5, enableAi: true);
        Assert.Equal(AiDifficulty.Standard, defaultSim.Difficulty);

        var intervalField = typeof(BattleSimulation).GetField("_aiIntervalTicks", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var delayField = typeof(BattleSimulation).GetField("_aiDelayTicks", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var casualSim = CreateSim(difficulty: AiDifficulty.Casual, enableAi: true);
        var stdSim = CreateSim(difficulty: AiDifficulty.Standard, enableAi: true);
        var hardSim = CreateSim(difficulty: AiDifficulty.Hard, enableAi: true);

        Assert.True((int)intervalField.GetValue(casualSim)! > (int)intervalField.GetValue(stdSim)!);
        Assert.True((int)intervalField.GetValue(hardSim)! < (int)intervalField.GetValue(stdSim)!);
        Assert.True((int)delayField.GetValue(casualSim)! > (int)delayField.GetValue(stdSim)!);
    }

    [Fact]
    public void TacticalStrike_UnlocksAt90sDamagesOnlyEnemyUnitsAndConsumesSingleCharge()
    {
        var sim = CreateSim("人類", "人類", enableAi: false);
        Assert.False(sim.CanPlayerUseTacticalStrike(out var lockedReason));
        Assert.False(sim.TryPlayerTacticalStrike(2400.0, out _));
        Assert.DoesNotMatch(new Regex(@"\b[A-Za-z][0-9][0-9A-Za-z]{2}\b"), lockedReason);

        // Advance past 90s unlock window.
        SimHarness.StepTicks(sim, (int)(BattleSimulation.TacticalStrikeUnlockSeconds * SimConstants.TicksPerSecond) + 2);
        Assert.True(sim.CanPlayerUseTacticalStrike(out _));

        // Spawn an enemy unit inside radius, an enemy far outside, and an ally inside
        // (staggered far enough that they don't melee each other before checking strike impact).
        var spawnMethod = typeof(BattleSimulation).GetMethod("SpawnSummonedUnitAt", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var footman = Data.GetUnit("hfoo");
        var inRange = (UnitState)spawnMethod.Invoke(sim, new object?[] { FactionId.Enemy, footman, 2400.0, BattleGeometry.SingleLaneCenterY, null, false, null })!;
        var outRange = (UnitState)spawnMethod.Invoke(sim, new object?[] { FactionId.Enemy, footman, 3800.0, BattleGeometry.SingleLaneCenterY, null, false, null })!;
        var allyInRange = (UnitState)spawnMethod.Invoke(sim, new object?[] { FactionId.Player, footman, 2000.0, BattleGeometry.SingleLaneCenterY, null, false, null })!;
        var enemyCastleHpBefore = sim.Enemy.CastleHp;
        var outRangeHpBefore = outRange.Hp;

        Assert.True(sim.TryPlayerTacticalStrike(2400.0, out var fireMsg), fireMsg);
        Assert.Equal(0, sim.Player.TacticalStrikeCharges);
        Assert.Single(sim.TacticalStrikes);
        Assert.DoesNotMatch(new Regex(@"\b[A-Za-z][0-9][0-9A-Za-z]{2}\b"), fireMsg);
        Assert.False(sim.TryPlayerTacticalStrike(2400.0, out _));

        // Check right after impact: enemy in range is dead, out-of-range enemy and ally in range are unharmed by strike.
        SimHarness.StepTicks(sim, BattleSimulation.TacticalStrikeDelayTicks);
        Assert.Empty(sim.TacticalStrikes);
        Assert.False(inRange.IsAlive);
        Assert.Equal(outRangeHpBefore, outRange.Hp, 3);
        Assert.True(allyInRange.IsAlive);
        Assert.True(allyInRange.Hp > 200.0);
        Assert.Equal(enemyCastleHpBefore, sim.Enemy.CastleHp, 3);
    }
}
