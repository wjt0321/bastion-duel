using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 74 regression suite covering fluid continuous secondary motion,
/// high-altitude flight curves, 5-tier unit visual scale, and air/ground + stealth fixes.
/// </summary>
public sealed class Iteration74MotionAirScaleTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    [Fact]
    public void VisualScale_SeparatesFiveTiersAndBoostsSquatHeavySilhouettes()
    {
        var tinyHydra = UnitAnimationTiming.ComputeVisualScale("n01R", false, false, false, 350, 128, 0.51f, 0.64f);
        var footman = UnitAnimationTiming.ComputeVisualScale("hfoo", false, false, false, 250, 90, 0.74f, 0.57f);
        var paladin = UnitAnimationTiming.ComputeVisualScale("h03C", false, false, false, 850, 100, 0.75f, 0.80f);
        var mammoth = UnitAnimationTiming.ComputeVisualScale("n02B", false, false, false, 1000, 128, 0.49f, 0.68f);
        var m1a2 = UnitAnimationTiming.ComputeVisualScale("h002", false, true, true, 1000, 750, 0.3125f, 0.83f);
        var frostDragon = UnitAnimationTiming.ComputeVisualScale("n02M", true, false, true, 1200, 500, 0.56f, 0.50f);
        var guardian = UnitAnimationTiming.ComputeVisualScale("h027", false, false, true, 1500, 90, 0.73f, 0.55f);
        var demonLord = UnitAnimationTiming.ComputeVisualScale("n000", false, false, false, 1500, 100, 0.75f, 0.59f);
        var skelGen = UnitAnimationTiming.ComputeVisualScale("n01M", false, false, false, 750, 100, 0.75f, 0.69f);

        Assert.True(tinyHydra < footman, $"tinyHydra={tinyHydra} should be < footman={footman}");
        Assert.True(footman < paladin, $"footman={footman} should be < paladin={paladin}");
        Assert.True(paladin < mammoth, $"paladin={paladin} should be < mammoth={mammoth}");
        Assert.True(skelGen < guardian, $"skelGen={skelGen} should be < guardian={guardian}");
        Assert.True(skelGen < demonLord, $"skelGen={skelGen} should be < demonLord={demonLord}");
        Assert.True(m1a2 >= 1.50f && m1a2 <= 1.62f, $"m1a2={m1a2} should receive squat heavy boost");
        Assert.True(frostDragon >= 1.50f && frostDragon <= 1.62f, $"frostDragon={frostDragon} should stand out");
    }

    [Fact]
    public void MotionArchetype_ClassifiesInfantryCavalryBruteRangedSiegeAndFlying()
    {
        Assert.Equal(UnitAnimationTiming.UnitMotionArchetype.Flying,
            UnitAnimationTiming.ResolveMotionArchetype("n02M", true, false, true, 1200, 320, 500));
        Assert.Equal(UnitAnimationTiming.UnitMotionArchetype.SiegeMachine,
            UnitAnimationTiming.ResolveMotionArchetype("h002", false, true, true, 1000, 240, 750));
        Assert.Equal(UnitAnimationTiming.UnitMotionArchetype.RangedCaster,
            UnitAnimationTiming.ResolveMotionArchetype("hrif", false, false, false, 270, 290, 500));
        Assert.Equal(UnitAnimationTiming.UnitMotionArchetype.CavalryFast,
            UnitAnimationTiming.ResolveMotionArchetype("h03C", false, false, false, 850, 405, 100));
        Assert.Equal(UnitAnimationTiming.UnitMotionArchetype.HeavyBrute,
            UnitAnimationTiming.ResolveMotionArchetype("h027", false, false, true, 1500, 260, 90));
        Assert.Equal(UnitAnimationTiming.UnitMotionArchetype.LightInfantry,
            UnitAnimationTiming.ResolveMotionArchetype("hfoo", false, false, false, 250, 290, 90));
    }

    [Fact]
    public void WalkMotionFluid_SmoothContinuousCurvesDifferentiateArchetypes()
    {
        UnitAnimationTiming.ComputeWalkMotionFluid(
            16f, 32f, 1f, UnitAnimationTiming.UnitMotionArchetype.CavalryFast,
            out var cavBob, out var cavLean, out _, out _, out _);
        UnitAnimationTiming.ComputeWalkMotionFluid(
            16f, 32f, 1f, UnitAnimationTiming.UnitMotionArchetype.RangedCaster,
            out var rngBob, out var rngLean, out _, out _, out _);
        Assert.True(cavBob < rngBob, "cavalry should hop higher (more negative Y) than ranged caster");
        Assert.True(cavLean > rngLean, "cavalry should lean further forward");

        // Heavy brute squashes slightly on foot contact (phase = 0 at 1.5 * stride).
        UnitAnimationTiming.ComputeWalkMotionFluid(
            48f, 32f, 1f, UnitAnimationTiming.UnitMotionArchetype.HeavyBrute,
            out _, out _, out _, out var sx, out var sy);
        Assert.True(sy < 0.96f && sx > 1.03f, $"expected contact squash, got sx={sx}, sy={sy}");
    }

    [Fact]
    public void AttackMotionFluid_FlyingSwoopsAndSiegeRecoilsHarderThanRanged()
    {
        UnitAnimationTiming.ComputeAttackMotionFluid(
            2.4f, 12, UnitAnimationTiming.AttackMotionStyle.Ranged, UnitAnimationTiming.UnitMotionArchetype.Flying,
            out var flyFwd, out var flyLift, out _, out _, out var flyRot);
        Assert.True(flyFwd > 5f && flyLift > 5f && flyRot > 0.08f,
            $"flying unit should swoop forward & downward: fwd={flyFwd}, lift={flyLift}, rot={flyRot}");

        UnitAnimationTiming.ComputeAttackMotionFluid(
            2.4f, 12, UnitAnimationTiming.AttackMotionStyle.Ranged, UnitAnimationTiming.UnitMotionArchetype.RangedCaster,
            out var rngFwd, out _, out _, out _, out _);
        UnitAnimationTiming.ComputeAttackMotionFluid(
            2.4f, 12, UnitAnimationTiming.AttackMotionStyle.Siege, UnitAnimationTiming.UnitMotionArchetype.SiegeMachine,
            out var siegeFwd, out _, out _, out _, out _);
        Assert.True(siegeFwd < rngFwd && rngFwd < 0f, $"siege ({siegeFwd}) should recoil harder than ranged ({rngFwd})");
    }

    [Fact]
    public void FlyingAltitude_HighClearanceAndDropsSmoothlyWhenGrounded()
    {
        var altAir = UnitAnimationTiming.ComputeFlyingAltitudePx(
            1.35f, 1.0, 42, groundedBlend: 0f, moveBlend: 1f,
            out _, out _, out var pitchAir);
        var altMid = UnitAnimationTiming.ComputeFlyingAltitudePx(
            1.35f, 1.0, 42, groundedBlend: 0.5f, moveBlend: 1f,
            out _, out _, out _);
        var altGround = UnitAnimationTiming.ComputeFlyingAltitudePx(
            1.35f, 1.0, 42, groundedBlend: 1f, moveBlend: 1f,
            out var wingGround, out _, out var pitchGround);

        Assert.InRange(altAir, 112f, 165f);
        Assert.True(altMid > 10f && altMid < altAir);
        Assert.Equal(0f, altGround, 4);
        Assert.Equal(1f, wingGround, 4);
        Assert.Equal(0f, pitchGround, 4);
        Assert.True(pitchAir > 0.05f);
    }

    [Fact]
    public void DeathPhysicsFluid_AirbornePlummetsFromAltitudeToGround()
    {
        UnitAnimationTiming.ComputeDeathPhysicsFluid(0f, true, 64f, out _, out var yStart, out var rotStart);
        var landTicks = (float)UnitAnimationTiming.DeathAnimTicks;
        UnitAnimationTiming.ComputeDeathPhysicsFluid(landTicks * 0.5f, true, 64f, out _, out var yMid, out _);
        UnitAnimationTiming.ComputeDeathPhysicsFluid(landTicks, true, 64f, out var slideEnd, out var yLand, out _);

        Assert.Equal(-64f, yStart, 3);
        Assert.True(yMid > yStart && yMid < 0f);
        Assert.Equal(0f, yLand, 2);
        Assert.True(slideEnd > 10f && rotStart > 0.25f);
    }

    [Fact]
    public void CombatTargeting_GroundMeleeCannotHitAir_FixesDemonLordAnomaly()
    {
        var demonLord = Production.GetUnit("n000");
        Assert.False(demonLord.IsFlying);
        Assert.Null(CombatTargeting.SelectAttack(demonLord, "air", 80));
        Assert.Null(CombatTargeting.FirstAttackAgainstType(demonLord, "air"));
        Assert.NotNull(CombatTargeting.SelectAttack(demonLord, "ground", 80));

        // Ranged anti-air units keep full air targeting capability.
        var rifle = Production.GetUnit("hrif");
        var sniper = Production.GetUnit("h05C");
        Assert.NotNull(CombatTargeting.SelectAttack(rifle, "air", 400));
        Assert.NotNull(CombatTargeting.SelectAttack(sniper, "air", 600));
        Assert.Null(CombatTargeting.SelectAttack(sniper, "ground", 400));
    }

    [Fact]
    public void GuardTowerAndWarlockBurst_IgnoreStealthedEnemies()
    {
        var sim = new BattleSimulation(Production, seed: 7401, enableAi: false, enableTechMode: false, playerRace: "人類", enemyRace: "人類");
        sim.Player.Gold = 5000;
        sim.Player.Lumber = 500;

        // Place and finish a Human guard tower (h008) in player zone.
        var placed = sim.TryIssueAction(FactionId.Player, "h008", out var reason);
        Assert.True(placed, reason);
        var tower = sim.Player.Slots.First(b => b is not null && b.Definition.Id == "h008")!;
        SimHarness.StepTicks(sim, 400);
        Assert.False(tower.IsUnderConstruction);
        tower.AttackCooldownTicksRemaining = 0;

        var units = (List<UnitState>)typeof(BattleSimulation).GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sim)!;
        var laneY = BattleGeometry.LaneCenterY(BattleLane.Single);

        var warlockDef = Production.GetUnit("n005") with { MoveSpeed = 0 };
        var warlock = new UnitState(9401, FactionId.Player, warlockDef, BattleLane.Single, tower.CenterX, laneY);
        warlock.SpawnProtectionTicksRemaining = 0;
        warlock.Mana = warlock.MaxMana;
        units.Add(warlock);

        var stealthedDef = Production.GetUnit("hfoo") with { MaxHp = 5000, MoveSpeed = 0, Attacks = Array.Empty<AttackProfile>() };
        var stealthedEnemy = new UnitState(9402, FactionId.Enemy, stealthedDef, BattleLane.Single, tower.CenterX + 120, laneY);
        stealthedEnemy.SpawnProtectionTicksRemaining = 0;
        stealthedEnemy.IsStealthed = true;
        stealthedEnemy.StealthExpiresAtTick = sim.Tick + 200;
        units.Add(stealthedEnemy);

        var initialHp = stealthedEnemy.Hp;
        var initialWarlockMana = warlock.Mana;

        SimHarness.StepTicks(sim, 45);

        Assert.Equal(initialHp, stealthedEnemy.Hp, 3);
        Assert.True(warlock.Mana >= initialWarlockMana - 0.1, "Warlock should not waste mana bursting on a stealthed enemy");
    }
}
