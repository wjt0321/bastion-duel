using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

public class AttackPresentationTests
{
    [Theory]
    [InlineData("hfoo", AttackFxKind.MeleeSlash, 0.0, 0.0, true)]
    [InlineData("h03A", AttackFxKind.MeleeSlash, 0.0, 0.0, true)]
    [InlineData("h027", AttackFxKind.MeleeSlash, 0.0, 0.0, true)]
    [InlineData("hrif", AttackFxKind.Arrow, 1000.0, 0.20, false)]
    [InlineData("h013", AttackFxKind.Fireball, 1300.0, 0.15, false)]
    [InlineData("h016", AttackFxKind.GryphonBolt, 1100.0, 0.15, false)]
    [InlineData("hmtm", AttackFxKind.MortarShell, 900.0, 0.35, false)]
    [InlineData("h0A2", AttackFxKind.Rocket, 1800.0, 0.0, false)]
    [InlineData("h05C", AttackFxKind.RifleShot, 1900.0, 0.20, false)]
    public void Catalog_UsesExpectedMissileMetadata(
        string unitId,
        AttackFxKind kind,
        double speed,
        double arcFactor,
        bool isMelee)
    {
        var data = TestData.Load();

        var profile = AttackFxCatalog.Resolve(data.GetUnit(unitId));

        Assert.Equal(kind, profile.Kind);
        Assert.Equal(speed, profile.ProjectileSpeed, precision: 12);
        Assert.Equal(arcFactor, profile.ArcFactor, precision: 12);
        Assert.Equal(isMelee, profile.IsMelee);
    }

    [Fact]
    public void Rifleman_InstantGameplayWeaponStillHasRifleTracer()
    {
        var data = TestData.Load();
        var rifleman = data.GetUnit("h05C");

        Assert.Equal("instant", rifleman.PrimaryAttack.WeaponKind);
        var fx = AttackFxCatalog.Resolve(rifleman);
        Assert.False(fx.IsMelee);
        Assert.Equal(AttackFxKind.RifleShot, fx.Kind);
        Assert.Equal(1900.0, fx.ProjectileSpeed, precision: 12);
    }

    [Fact]
    public void MeleeStep_RecordsFiringUnitTargetAndPositions()
    {
        var data = TestData.Load();
        var sim = new BattleSimulation(data, seed: 7, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));

        SimHarness.StepUntil(
            sim,
            () => sim.RecentAttackFx.Any(attack => attack.Owner == FactionId.Player),
            800);

        var melee = sim.RecentAttackFx.First(attack => attack.Owner == FactionId.Player);
        Assert.Equal("hfoo", melee.UnitId);
        Assert.Equal(AttackFxKind.MeleeSlash, melee.Profile.Kind);
        Assert.True(melee.Profile.IsMelee);
        Assert.Equal(0.20, melee.Profile.TravelSeconds(100), precision: 12);
        Assert.NotNull(melee.TargetInstanceId);
        Assert.True(melee.FromX > 0 && melee.FromY > 0);
        Assert.True(melee.ToX > 0 && melee.ToY > 0);
        Assert.Contains(sim.RecentAttackFx, attack => attack.Owner == FactionId.Enemy && attack.Profile.IsMelee);
        Assert.All(sim.RecentAttackFx, attack =>
            Assert.InRange(sim.Tick - attack.Tick, 0, AttackFxCatalog.MaxEventAgeTicks));
    }

    [Fact]
    public void RangedStep_RecordsProjectileProfileAndTargetBeforeDamageResolves()
    {
        var data = TestData.Load();
        var sim = new BattleSimulation(data, seed: 11, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h003", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));

        SimHarness.StepUntil(
            sim,
            () => sim.RecentAttackFx.Any(attack => attack.Profile.Kind == AttackFxKind.Arrow),
            500);

        var arrow = sim.RecentAttackFx.First(attack => attack.Profile.Kind == AttackFxKind.Arrow);
        Assert.Equal(FactionId.Player, arrow.Owner);
        Assert.Equal("hrif", arrow.UnitId);
        Assert.False(arrow.Profile.IsMelee);
        Assert.Equal(1000.0, arrow.Profile.ProjectileSpeed, precision: 12);
        Assert.Equal(0.20, arrow.Profile.ArcFactor, precision: 12);
        Assert.NotNull(arrow.TargetInstanceId);
        Assert.NotEqual(arrow.AttackerInstanceId, arrow.TargetInstanceId);
        Assert.InRange(arrow.ToX - arrow.FromX, 90.0, 520.0);
        // Launch was recorded with the target at its live position on this tick.
        Assert.Contains(sim.Units, unit => unit.InstanceId == arrow.TargetInstanceId);
        Assert.DoesNotContain(sim.Projectiles, projectile => projectile.CasterInstanceId == arrow.AttackerInstanceId);
    }

    [Fact]
    public void CastleAttack_UsesThePaintedCastleInteriorAsImpactPoint()
    {
        var data = TestData.Load();
        var sim = new BattleSimulation(data, seed: 1, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));

        SimHarness.StepUntil(
            sim,
            () => sim.RecentAttackFx.Any(attack => attack.TargetInstanceId is null),
            1000);

        var hit = sim.RecentAttackFx.First(attack => attack.TargetInstanceId is null);
        Assert.Equal(FactionId.Player, hit.Owner);
        Assert.Equal("h013", hit.UnitId);
        Assert.Equal(AttackFxKind.Fireball, hit.Profile.Kind);
        Assert.Equal(BattleGeometry.EnemyCastleFrontX + 84.0, hit.ToX, precision: 12);
        Assert.Equal(BattleGeometry.LaneCenterY(BattleLane.Single), hit.ToY, precision: 12);
        Assert.NotEqual(hit.FromX, hit.ToX);
    }

    [Fact]
    public void LaunchHistory_IsPresentationOnlyBoundedAndSeedDeterministic()
    {
        static (long Tick, List<string> Fx) Run(ulong seed)
        {
            var sim = new BattleSimulation(TestData.Load(), seed, enableAi: false);
            Assert.True(sim.TryIssueAction(FactionId.Player, "h003", out _));
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
            var log = new List<string>();
            for (var tick = 0; tick < 700; tick++)
            {
                sim.Step();
                foreach (var attack in sim.RecentAttackFx)
                {
                    log.Add(
                        $"{attack.EventId}:{attack.Tick}:{attack.Owner}:{attack.UnitId}:{attack.AttackerInstanceId}:" +
                        $"{attack.TargetInstanceId}:{attack.FromX:R},{attack.FromY:R}:{attack.ToX:R},{attack.ToY:R}");
                }

                Assert.All(sim.RecentAttackFx, attack =>
                    Assert.InRange(sim.Tick - attack.Tick, 0, AttackFxCatalog.MaxEventAgeTicks));
            }

            Assert.NotEmpty(log);
            return (sim.Tick, log);
        }

        var first = Run(seed: 19);
        var second = Run(seed: 19);
        Assert.Equal(first.Tick, second.Tick);
        Assert.Equal(first.Fx, second.Fx);
    }

    [Fact]
    public void LaunchHistory_PrunesOldEventsWithoutTouchingTheFrozenProjectileBoard()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 11, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h003", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        SimHarness.StepUntil(
            sim,
            () => sim.RecentAttackFx.Any(attack => attack.Profile.Kind == AttackFxKind.Arrow),
            500);
        var launch = sim.RecentAttackFx.First(attack => attack.Profile.Kind == AttackFxKind.Arrow);
        var gameplayProjectilesBefore = sim.Projectiles.ToArray();

        SimHarness.StepTicks(sim, AttackFxCatalog.MaxEventAgeTicks + 1);

        Assert.DoesNotContain(sim.RecentAttackFx, attack => attack.EventId == launch.EventId);
        Assert.Equal(gameplayProjectilesBefore, sim.Projectiles.ToArray());
    }

    [Fact]
    public void StepDamageEvents_RecordUnitDamageSourceTargetAndEffectiveAmount()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 7, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));

        SimHarness.StepUntil(
            sim,
            () => sim.StepDamageEvents.Any(damage => !damage.TargetIsCastle),
            900);

        var hit = sim.StepDamageEvents.First(damage => !damage.TargetIsCastle);
        Assert.Equal(sim.Tick, hit.Tick);
        Assert.True(hit.Amount > 0);
        Assert.NotNull(hit.SourceInstanceId);
        Assert.Equal("hfoo", hit.SourceUnitId);
        Assert.Equal("hfoo", hit.TargetUnitId);
        Assert.NotNull(hit.TargetInstanceId);
        Assert.NotEqual(hit.SourceInstanceId, hit.TargetInstanceId);
        Assert.NotEqual(hit.SourceOwner, hit.TargetOwner);
        Assert.All(sim.StepDamageEvents, damage => Assert.Equal(sim.Tick, damage.Tick));
    }

    [Fact]
    public void StepDamageEvents_RecordUnitDamageToCastleAsEffectiveHpLoss()
    {
        var sim = new BattleSimulation(TestData.Load(), seed: 1, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
        var castleBefore = sim.Enemy.CastleHp;

        SimHarness.StepUntil(
            sim,
            () => sim.StepDamageEvents.Any(damage => damage.TargetIsCastle),
            1200);

        var hit = sim.StepDamageEvents.First(damage => damage.TargetIsCastle);
        Assert.Equal(sim.Tick, hit.Tick);
        Assert.Equal(FactionId.Player, hit.SourceOwner);
        Assert.Equal(FactionId.Enemy, hit.TargetOwner);
        Assert.NotNull(hit.SourceInstanceId);
        Assert.Equal("h013", hit.SourceUnitId);
        Assert.Null(hit.TargetInstanceId);
        Assert.Null(hit.TargetUnitId);
        Assert.True(hit.Amount > 0);
        Assert.Equal(castleBefore - sim.Enemy.CastleHp, hit.Amount, precision: 6);
    }
}
