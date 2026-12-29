using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using static BastionDuel.Core.Tests.SimHarness;
using Xunit;

namespace BastionDuel.Core.Tests;

public class PhoenixAbilityTests
{

    private static TempDataCopy NewWorkspace()
    {
        var workspace = new TempDataCopy();
        workspace.ClearPresetMoveSpeedOverrides();
        return workspace;
    }

    [Fact]
    public void Phoenix_FiresEvery75TicksAndTracksAt28PerTick()
    {
        using var workspace = NewWorkspace();
        IsolateWeaponCooldowns(workspace);
        workspace.EditUnits(units =>
        {
            var footman = FindUnit(units, "hfoo");
            footman["hp"] = 1000;
            footman["hp_regen"] = 0;
        });

        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 42, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);

        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
        var target = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        Assert.True(sim.IsCastReady(caster.InstanceId));
        Assert.False(sim.IsCastReady(999999));
        // Only units that own a periodic ability can be cast-ready; hfoo has none.
        Assert.False(sim.IsCastReady(target.InstanceId));

        StepUntil(sim, () => sim.Projectiles.Count > 0, 450);
        var firstLaunchTick = sim.Tick;
        var first = Assert.Single(sim.Projectiles);
        Assert.Equal("A0CA", first.AbilityId);
        Assert.Equal(caster.InstanceId, first.CasterInstanceId);
        Assert.Equal(target.InstanceId, first.TargetInstanceId);
        Assert.Equal(FactionId.Player, first.Owner);
        Assert.Equal(BattleLane.Single, first.Lane);
        Assert.Equal(700.0, first.Speed, precision: 12);
        Assert.False(sim.IsCastReady(caster.InstanceId));
        Assert.Equal(75, caster.AbilityCooldownTicksRemaining);

        var previousX = first.X;
        while (sim.Projectiles.Count > 0)
        {
            var projectile = Assert.Single(sim.Projectiles);
            Assert.Equal(target.InstanceId, projectile.TargetInstanceId);
            var distanceBefore = Math.Abs(target.X - projectile.X);
            sim.Step();
            if (sim.Projectiles.Count > 0)
            {
                var moved = Math.Abs(sim.Projectiles[0].X - previousX);
                Assert.Equal(28.0, moved, precision: 9);
                Assert.True(distanceBefore > 28.0 - 1e-9);
                previousX = sim.Projectiles[0].X;
            }
        }

        // Impact deals 25 instant spell damage and starts the 150-tick burn.
        Assert.Equal(975.0, target.Hp, precision: 9);
        var burn = Assert.Single(sim.GetStatuses(target.InstanceId));
        Assert.Equal(6.0, burn.DamagePerTick, precision: 12);

        // Cooldown lasts exactly 75 ticks from the first launch, even with no weapon fire.
        StepUntil(sim, () => sim.Projectiles.Count > 0, 200);
        Assert.Equal(firstLaunchTick + 75, sim.Tick);
        Assert.Equal(75, caster.AbilityCooldownTicksRemaining);
    }

    [Fact]
    public void TargetDeath_FizzlesButCasterDeath_DoesNotRemoveProjectile()
    {
        // Target dies while the projectile is in flight: projectile fizzles without retargeting.
        using (var workspace = NewWorkspace())
        {
            IsolateWeaponCooldowns(workspace);
            var data = GameDataLoader.LoadFromDirectory(workspace.Path);
            var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 11, enableAi: false);
            Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
            StepTicks(sim, 25);
            var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
            var target = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");

            StepUntil(sim, () => sim.Projectiles.Count > 0, 450);
            sim.ApplySpellDamage(target, target, 100000);
            Assert.False(target.IsAlive);
            sim.Step();

            Assert.Empty(sim.Projectiles);
            Assert.Empty(sim.GetStatuses(target.InstanceId));
            Assert.Equal(caster.MaxHp, caster.Hp, precision: 12);
        }

        // Caster dies while the projectile is in flight: projectile survives, hits,
        // and its burn still credits the dead caster's faction for the kill.
        using (var workspace = NewWorkspace())
        {
            IsolateWeaponCooldowns(workspace);
            workspace.EditUnits(units =>
            {
                var footman = FindUnit(units, "hfoo");
                footman["hp"] = 40;
                footman["hp_regen"] = 0;
            });

            var data = GameDataLoader.LoadFromDirectory(workspace.Path);
            var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 11, enableAi: false);
            Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
            StepTicks(sim, 25);
            var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
            var target = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");

            StepUntil(sim, () => sim.Projectiles.Count > 0, 450);
            sim.ApplySpellDamage(target, caster, 100000);
            Assert.False(caster.IsAlive);
            sim.Step();
            Assert.Single(sim.Projectiles);

            StepUntil(sim, () => sim.Projectiles.Count == 0, 100);
            Assert.True(target.IsAlive);
            Assert.Equal(15.0, target.Hp, precision: 9);
            var burn = Assert.Single(sim.GetStatuses(target.InstanceId));
            Assert.Equal(caster.InstanceId, burn.SourceInstanceId);

            // 25 + 3 * 6 = 43 raw damage kills the 40 HP footman on the third burn tick.
            StepTicks(sim, 75);
            Assert.False(target.IsAlive);
            Assert.Equal(1, sim.Player.Kills);
            Assert.Equal(target.Definition.BountyGold, sim.Player.BountyGoldEarned);
        }
    }

    [Fact]
    public void Burn_Hits25ThenSixTicksOfSixAndRefreshesWithoutStacking()
    {
        using var workspace = NewWorkspace();
        IsolateWeaponCooldowns(workspace);
        SlowPhoenixCooldown(workspace);
        workspace.EditUnits(units =>
        {
            var footman = FindUnit(units, "hfoo");
            footman["hp"] = 500;
            footman["hp_regen"] = 0;
        });

        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 9, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);
        var target = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");

        StepUntil(sim, () => sim.Projectiles.Count > 0, 450);
        StepUntil(sim, () => sim.Projectiles.Count == 0, 100);
        Assert.Equal(475.0, target.Hp, precision: 9);

        var expected = 475.0;
        for (var elapsed = 1; elapsed <= 150; elapsed++)
        {
            sim.Step();
            if (elapsed % 25 == 0)
            {
                expected -= 6.0;
            }

            Assert.Equal(expected, target.Hp, precision: 9);
        }

        Assert.Empty(sim.GetStatuses(target.InstanceId));

        // Same-name burn refreshes duration without stacking and updates the kill source.
        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
        var secondCaster = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 9, enableAi: false);
        Assert.True(secondCaster.TryIssueAction(FactionId.Enemy, "h006", out _));
        StepTicks(secondCaster, 25);
        var enemyCaster = Assert.Single(secondCaster.Units, unit => unit.Definition.Id == "h013");

        var board = new UnitStatusBoard();
        var ticks = new List<(long SourceId, double Damage)>();
        Action<UnitState, UnitState, double> record =
            (source, _, damage) => ticks.Add((source.InstanceId, damage));

        board.ApplyBurn(target, caster, "B01D", "A0CA", 6.0, 150, 25);
        var unitList = new List<UnitState> { target };
        for (var i = 0; i < 100; i++)
        {
            board.Advance(unitList, record);
        }

        Assert.Equal(4, ticks.Count);
        Assert.Single(board.GetStatuses(target.InstanceId));

        board.ApplyBurn(target, enemyCaster, "B01D", "A0CA", 6.0, 150, 25);
        var refreshed = Assert.Single(board.GetStatuses(target.InstanceId));
        Assert.Equal(150, refreshed.RemainingTicks);
        Assert.Equal(enemyCaster.InstanceId, refreshed.SourceInstanceId);

        ticks.Clear();
        for (var i = 0; i < 150; i++)
        {
            board.Advance(unitList, record);
        }

        Assert.Equal(6, ticks.Count);
        Assert.All(ticks, tick => Assert.Equal(enemyCaster.InstanceId, tick.SourceId));
        Assert.Empty(board.GetStatuses(target.InstanceId));
    }

    [Fact]
    public void ResistantSkin_HalvesH027BurnToThreeTicksAndStunTo25Ticks()
    {
        using var workspace = NewWorkspace();
        IsolateWeaponCooldowns(workspace);
        SlowPhoenixCooldown(workspace);
        workspace.EditAbilities(abilities =>
        {
            var bash = FindAbility(abilities, "A05K");
            bash["levels"]![0]!["data"]!["A"] = 100;
            bash["levels"]![0]!["duration"] = 2.0;
            // Task 4 fixture isolation only (temp data copy): A01B now really
            // triggers and its 150-damage chain can kill the hfoo this legacy
            // A07B stun fixture must keep alive to observe A05K's 50->25 tick
            // stun. Detach only the chain orb; A05K/burn assertions are unchanged.
            var chainRefs = FindAbility(abilities, "A01B")["referenced_by_units"]!.AsArray();
            chainRefs.Remove(chainRefs.Single(node => node!.GetValue<string>() == "h016"));
        });
        workspace.EditUnits(units =>
        {
            var guardian = FindUnit(units, "h027");
            guardian["hp_regen"] = 0;
            FindUnit(units, "hfoo")["hp_regen"] = 0;
        });

        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 5, enableAi: false);

        // Player h013 (top) burns Enemy h027.
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);
        var fireMage = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
        sim.ApplySpellDamage(fireMage, Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo"), 100000);
        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
        StepTicks(sim, 25);
        sim.ApplySpellDamage(fireMage, Assert.Single(sim.Units, unit => unit.Definition.Id == "h03A"), 100000);
        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h036", out _));
        StepTicks(sim, 25);
        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h027");

        StepUntil(sim, () => sim.GetStatuses(guardian.InstanceId).Count > 0, 1500);
        // Task 5 frozen combination: A0DO 0.35 × real A0AH 0.30 = 0.105.
        // 25 × 0.105 = 2.625 instant; burn 6 × 0.105 = 0.63 per damage tick.
        Assert.Equal(1500.0 - 2.625, guardian.Hp, precision: 9);
        var burn = Assert.Single(sim.GetStatuses(guardian.InstanceId));
        Assert.Equal(CombatStatusKind.Burn, burn.Kind);
        Assert.Equal(75, burn.TotalTicks);
        Assert.Equal(75, burn.RemainingTicks);
        Assert.Equal(6.0, burn.DamagePerTick, precision: 12);

        var expected = 1500.0 - 2.625;
        for (var elapsed = 1; elapsed <= 75; elapsed++)
        {
            sim.Step();
            if (elapsed % 25 == 0)
            {
                expected -= 0.63;
            }

            Assert.Equal(expected, guardian.Hp, precision: 9);
        }

        Assert.Empty(sim.GetStatuses(guardian.InstanceId));

        // Stun part: Enemy h016 bashes Player h027 for 25 ticks vs Player hfoo for 50.
        var stunSim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 5, enableAi: false);
        Assert.True(stunSim.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(stunSim.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(stunSim.TryIssueAction(FactionId.Enemy, "h015", out _));
        StepTicks(stunSim, 25);
        Assert.True(stunSim.TryIssueAction(FactionId.Player, "h039", out _));
        StepTicks(stunSim, 25);
        Assert.True(stunSim.TryIssueAction(FactionId.Player, "h036", out _));
        StepTicks(stunSim, 25);
        var playerGuardian = Assert.Single(stunSim.Units, unit => unit.Definition.Id == "h027");
        var playerFootmen = stunSim.Units
            .Where(unit => unit.Definition.Id == "hfoo" && unit.Owner == FactionId.Player)
            .OrderBy(unit => unit.InstanceId)
            .ToArray();
        Assert.Equal(2, playerFootmen.Length);
        Assert.All(playerFootmen, unit => Assert.Equal(BattleLane.Single, unit.Lane));
        Assert.False(stunSim.IsCastReady(playerGuardian.InstanceId));

        // Observe the baseline 50-tick bash on a footman first, then remove
        // both footmen so the gryphon advances to h027 (both are ground targets).
        var footmanGuard = 0;
        while (!playerFootmen.Any(unit => unit.StunTicksRemaining == 50) && footmanGuard++ < 600)
        {
            stunSim.Step();
        }

        var stunnedFootman = Assert.Single(playerFootmen, unit => unit.StunTicksRemaining == 50);
        Assert.Equal(50, stunnedFootman.StunTicksRemaining);
        foreach (var footman in playerFootmen.Where(unit => unit.IsAlive).ToArray())
        {
            stunSim.ApplySpellDamage(playerGuardian, footman, 100000);
        }

        var sawGuardian25 = false;
        var guard = 0;
        while (!sawGuardian25 && guard++ < 600)
        {
            var xBefore = playerGuardian.X;
            stunSim.Step();
            // h027 is later in the unit list than the attacking gryphon on the
            // single lane, so its stun may already have ticked down to 24 by
            // the time the step is observed. Any value in 1..25 proves the
            // 50-tick bash was halved; the status entry records TotalTicks=25.
            if (playerGuardian.StunTicksRemaining is > 0 and <= 25)
            {
                sawGuardian25 = true;
                Assert.Contains(stunSim.GetStatuses(playerGuardian.InstanceId),
                    status => status.Kind == CombatStatusKind.Stun && status.TotalTicks == 25);
            }

            if (playerGuardian.StunTicksRemaining > 0)
            {
                Assert.Equal(xBefore, playerGuardian.X, precision: 12);
            }
        }

        Assert.True(sawGuardian25, "A07B did not halve h027's 50-tick bash stun to 25 ticks.");
    }

    [Fact]
    public void NoTargetOrOutOfRangeTarget_DoesNotLaunch()
    {
        using var workspace = NewWorkspace();
        IsolateWeaponCooldowns(workspace);
        workspace.EditUnits(units => FindUnit(units, "hfoo")["move_speed"] = 25);
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 3, enableAi: false);

        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);
        var fireMage = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
        var footman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        Assert.Equal(BattleLane.Single, fireMage.Lane);
        Assert.Equal(BattleLane.Single, footman.Lane);

        // Remove the only enemy; h000's next spawn is 500 ticks away.
        sim.ApplySpellDamage(fireMage, footman, 100000);
        StepTicks(sim, 1);
        StepTicks(sim, 100);
        Assert.Empty(sim.Projectiles);
        Assert.True(sim.IsCastReady(fireMage.InstanceId));
        Assert.False(sim.IsCastReady(footman.InstanceId));
        // A ready A0CA with no legal target must stay at zero cooldown; it
        // never enters the 75-tick cooldown without a successful launch.
        Assert.Equal(0, fireMage.AbilityCooldownTicksRemaining);

        // Add an enemy h03A via h039 completion at the enemy spawn point: while
        // it is outside 700 range the ready A0CA stays at zero cooldown and
        // launches nothing. On the tick the h03A enters 700, a projectile must
        // already be in flight with the 75-tick cooldown armed.
        var tickBeforeH039 = sim.Tick;
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
        var enteredRangeTick = -1L;
        var outOfRangeTicks = 0;
        for (var guard = 0; guard < 600 && enteredRangeTick < 0; guard++)
        {
            var candidate = sim.Units.FirstOrDefault(unit =>
                unit.Definition.Id == "h03A" &&
                unit.Owner == FactionId.Enemy && unit.IsAlive);
            if (candidate is null || Distance(fireMage, candidate) > 700.0 + 1e-9)
            {
                Assert.Empty(sim.Projectiles);
                Assert.Equal(0, fireMage.AbilityCooldownTicksRemaining);
                outOfRangeTicks++;
                sim.Step();
                continue;
            }

            enteredRangeTick = sim.Tick;
        }

        Assert.True(enteredRangeTick > tickBeforeH039);
        Assert.True(outOfRangeTicks > 0, "h03A should spawn outside 700 range and walk into it.");
        var protector = Assert.Single(sim.Units, unit => unit.Definition.Id == "h03A");
        var projectile = Assert.Single(sim.Projectiles);
        Assert.Equal(protector.InstanceId, projectile.TargetInstanceId);
        Assert.True(projectile.ProjectileId > 0);
        Assert.Equal(75, fireMage.AbilityCooldownTicksRemaining);
        StepUntil(sim, () => sim.Projectiles.Count == 0, 100);
        Assert.Single(sim.GetStatuses(protector.InstanceId));
        Assert.Empty(sim.GetStatuses(footman.InstanceId));
    }

    [Fact]
    public void ApplySpellDamage_RejectsNonFiniteDamage()
    {
        var sim = new BattleSimulation(LoadWith(gold: 1000), seed: 1, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);
        var source = sim.Units.First(unit => unit.Owner == FactionId.Player);
        var target = sim.Units.First(unit => unit.Owner == FactionId.Enemy);

        sim.ApplySpellDamage(source, target, double.NaN);
        sim.ApplySpellDamage(source, target, double.PositiveInfinity);
        sim.ApplySpellDamage(source, target, double.NegativeInfinity);

        Assert.True(target.IsAlive);
        Assert.Equal(target.MaxHp, target.Hp, precision: 12);
    }

    [Fact]
    public void DeterministicRng_StateExposesReadOnlySnapshot()
    {
        var rng = new DeterministicRng(77);
        Assert.Equal(77UL, rng.State);
        _ = rng.NextUInt64();
        var advanced = rng.State;
        Assert.NotEqual(77UL, advanced);
        _ = rng.NextUInt64();
        Assert.NotEqual(advanced, rng.State);
    }

    [Fact]
    public void BattleEnd_FreezesInFlightProjectileAndLiveBurnOnFlipTick_AndFreshBattleStartsIndependent()
    {
        using var workspace = NewWorkspace();
        // Slow the projectile well below the 75-tick cast cadence so an A0CA stays
        // in flight continuously once combat starts. The first hit then leaves a
        // live burn while the next projectile is already chasing the same target.
        workspace.EditSlice(slice =>
            slice["ability_rules"]!["A0CA"]!["missile_speed"] = 100.0);
        workspace.EditUnits(units =>
        {
            SetZeroWeaponDamage(FindUnit(units, "h013"));
            // Zero regen keeps the flip tick's HP comparison exact (UpdateUnits
            // may still regenerate living units before the castle falls).
            FindUnit(units, "h013")["hp_regen"] = 0;
            FindUnit(units, "hfoo")["hp_regen"] = 0;
            // On the single central lane the player footman and an enemy
            // footman would meet in the middle and fight before the caster is
            // ever in range. Use a stationary enemy gryphon (an air target)
            // parked inside A0CA range instead: the ground footman cannot
            // attack it, so it still reaches the enemy castle first.
            var gryphon = FindUnit(units, "h016");
            gryphon["move_speed"] = 0.1;
            gryphon["hp_regen"] = 0;
            gryphon["attacks"]![0]!["range"] = 100.0;
        });
        var baseData = GameDataLoader.LoadFromDirectory(workspace.Path);
        var data = baseData.WithSlice(baseData.Slice with
        {
            StartingGold = 5000,
            StartingLumber = 1000,
            // One hit from the player footman ends the battle; the Enemy
            // castle has no other attacker, so PlayerWin flips on that hit.
            Castle = baseData.Slice.Castle with { MaxHp = 1, InvulnerableSeconds = 0 },
        });
        const ulong seed = 31;
        var sim = new BattleSimulation(data, seed, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h015", out _));
        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        StepTicks(sim, 25);
        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
        var bottomAttacker = Assert.Single(sim.Units, unit =>
            unit.Definition.Id == "hfoo" && unit.Owner == FactionId.Player);
        var target = Assert.Single(sim.Units, unit =>
            unit.Definition.Id == "h016" && unit.Owner == FactionId.Enemy);
        target.X = 1000.0;
        target.Y = caster.Y;

        // Step one tick at a time and keep the full subsystem snapshot from the
        // last ongoing tick. The flip tick itself must not advance any of it
        // after UpdateUnits has set Outcome.
        var beforeFlipSubsystems = string.Empty;
        var beforeFlipProjectiles = Array.Empty<ProjectileSnapshot>();
        var beforeFlipStatuses = Array.Empty<StatusSnapshot>();
        var beforeFlipAbilityCooldown = 0;
        for (var guard = 0; guard < 600 && sim.Outcome == BattleOutcome.Ongoing; guard++)
        {
            beforeFlipSubsystems = FrozenSubsystems(sim, caster, bottomAttacker, target);
            beforeFlipProjectiles = sim.Projectiles.ToArray();
            beforeFlipStatuses = sim.GetStatuses(target.InstanceId).ToArray();
            beforeFlipAbilityCooldown = caster.AbilityCooldownTicksRemaining;
            sim.Step();
        }

        Assert.Equal(BattleOutcome.PlayerWin, sim.Outcome);
        Assert.NotEmpty(beforeFlipProjectiles);
        Assert.Contains(beforeFlipStatuses, status =>
            status.Kind == CombatStatusKind.Burn && status.RemainingTicks > 0);
        Assert.True(beforeFlipAbilityCooldown > 0,
            "The freeze fixture must capture a running A0CA cooldown at the flip tick.");
        Assert.Equal(beforeFlipSubsystems, FrozenSubsystems(sim, caster, bottomAttacker, target));
        Assert.Equal(beforeFlipProjectiles, sim.Projectiles.ToArray());
        Assert.Equal(beforeFlipStatuses, sim.GetStatuses(target.InstanceId).ToArray());

        var frozenTick = sim.Tick;
        var frozenState = WholeState(sim, caster, bottomAttacker, target);
        var frozenStatuses = sim.GetStatuses(target.InstanceId).ToArray();
        var frozenCasterHp = caster.Hp;
        var frozenTargetHp = target.Hp;
        Assert.NotEmpty(sim.Projectiles);
        Assert.True(caster.AbilityCooldownTicksRemaining > 0);
        StepTicks(sim, 200);
        Assert.Equal(frozenTick, sim.Tick);
        Assert.Equal(frozenState, WholeState(sim, caster, bottomAttacker, target));
        Assert.Equal(beforeFlipProjectiles, sim.Projectiles.ToArray());
        Assert.Equal(frozenStatuses, sim.GetStatuses(target.InstanceId).ToArray());
        Assert.Equal(frozenCasterHp, caster.Hp);
        Assert.Equal(frozenTargetHp, target.Hp);
        Assert.True(caster.AbilityCooldownTicksRemaining > 0);

        // Restart: tick, RNG, units, cooldowns, projectiles and statuses must all
        // start from clean initial values rather than inheriting the old battle.
        var oldState = WholeState(sim, caster, bottomAttacker, target);
        var oldProjectile = beforeFlipProjectiles[0];
        var fresh = new BattleSimulation(data, seed, enableAi: false);
        Assert.Equal(0, fresh.Tick);
        Assert.Equal(BattleOutcome.Ongoing, fresh.Outcome);
        Assert.Equal(seed, fresh.RngState);
        Assert.NotEqual(seed, sim.RngState);
        Assert.Empty(fresh.Units);
        Assert.Empty(fresh.Projectiles);
        Assert.Empty(fresh.GetStatuses(caster.InstanceId));
        Assert.Empty(fresh.GetStatuses(target.InstanceId));
        Assert.Equal(0, fresh.Player.UnitsSpawned);
        Assert.Equal(0, fresh.Enemy.UnitsSpawned);
        Assert.Equal(0, fresh.Player.Kills);
        Assert.Equal(5000, fresh.Player.Gold);
        Assert.Equal(1.0, fresh.Player.CastleHp, precision: 12);
        Assert.Equal(1.0, fresh.Enemy.CastleHp, precision: 12);

        Assert.True(fresh.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(fresh.TryIssueAction(FactionId.Enemy, "h000", out _));
        Assert.True(fresh.TryIssueAction(FactionId.Player, "h000", out _));
        StepTicks(fresh, 25);
        var newCaster = Assert.Single(fresh.Units, unit => unit.Definition.Id == "h013");
        var newTarget = Assert.Single(fresh.Units, unit =>
            unit.Definition.Id == "hfoo" && unit.Owner == FactionId.Enemy);
        Assert.Equal(1, newCaster.InstanceId);
        Assert.Equal(0, newCaster.AbilityCooldownTicksRemaining);
        Assert.True(fresh.IsCastReady(newCaster.InstanceId));
        Assert.Equal(newCaster.MaxHp, newCaster.Hp, precision: 12);
        Assert.Empty(fresh.Projectiles);
        Assert.Empty(fresh.GetStatuses(newCaster.InstanceId));
        Assert.Empty(fresh.GetStatuses(newTarget.InstanceId));

        StepUntil(fresh, () => fresh.Projectiles.Count > 0, 450);
        var newProjectile = Assert.Single(fresh.Projectiles);
        Assert.Equal(1, newProjectile.ProjectileId);
        Assert.Equal(newCaster.InstanceId, newProjectile.CasterInstanceId);
        Assert.Equal(newTarget.InstanceId, newProjectile.TargetInstanceId);
        Assert.Equal(75, newCaster.AbilityCooldownTicksRemaining);
        Assert.NotEqual(oldProjectile.ProjectileId, newProjectile.ProjectileId);
        // Advancing the fresh battle must not thaw or mutate the old one.
        Assert.Equal(oldState, WholeState(sim, caster, bottomAttacker, target));

        // A second clean simulation driven with identical inputs matches fresh
        // exactly: nothing from the previous battle leaked into the new one.
        var control = RunFreshPhoenixFixture(data, seed);
        Assert.Equal(
            WholeState(control, control.Units.ToArray()),
            WholeState(fresh, fresh.Units.ToArray()));
    }

    [Fact]
    public void BurnKill_ClearsStatusesOnTheKillingTick()
    {
        using var workspace = NewWorkspace();
        IsolateWeaponCooldowns(workspace);
        SlowPhoenixCooldown(workspace);
        workspace.EditUnits(units =>
        {
            var footman = FindUnit(units, "hfoo");
            footman["hp"] = 40;
            footman["hp_regen"] = 0;
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 11, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);
        var target = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        StepUntil(sim, () => sim.Projectiles.Count > 0, 450);
        StepUntil(sim, () => sim.Projectiles.Count == 0, 100);
        Assert.True(target.IsAlive);
        Assert.Equal(15.0, target.Hp, precision: 9);
        Assert.Single(sim.GetStatuses(target.InstanceId));
        var killsBefore = sim.Player.Kills;
        var bountyBefore = sim.Player.BountyGoldEarned;

        // 15 HP - 6 - 6 - 6: the third burn tick kills.
        var ticks = 0;
        while (target.IsAlive)
        {
            sim.Step();
            ticks++;
            Assert.True(ticks <= 200, "Burn did not kill the 15 HP target within the expected window.");
            if (target.IsAlive)
            {
                Assert.Equal(killsBefore, sim.Player.Kills);
                Assert.NotEmpty(sim.GetStatuses(target.InstanceId));
            }
        }

        Assert.False(target.IsAlive);
        Assert.Equal(75, ticks);
        Assert.Empty(sim.GetStatuses(target.InstanceId));
        Assert.Equal(killsBefore + 1, sim.Player.Kills);
        Assert.Equal(bountyBefore + target.Definition.BountyGold, sim.Player.BountyGoldEarned);
        StepTicks(sim, 2);
        Assert.Empty(sim.GetStatuses(target.InstanceId));
        Assert.Equal(killsBefore + 1, sim.Player.Kills);
        Assert.Equal(bountyBefore + target.Definition.BountyGold, sim.Player.BountyGoldEarned);
    }

    [Fact]
    public void TargetDeath_WithAnotherValidSameLaneEnemy_DoesNotRetarget()
    {
        using var workspace = NewWorkspace();
        IsolateWeaponCooldowns(workspace);
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 17, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _)); // hfoo A
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _)); // hfoo B
        StepTicks(sim, 25);
        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
        var footmen = sim.Units
            .Where(unit => unit.Definition.Id == "hfoo")
            .OrderBy(unit => unit.InstanceId)
            .ToArray();
        Assert.Equal(2, footmen.Length);
        Assert.All(footmen, unit => Assert.Equal(BattleLane.Single, unit.Lane));
        var primary = footmen[0];
        var alternative = footmen[1];

        StepUntil(sim, () => sim.Projectiles.Count > 0, 450);
        var launched = Assert.Single(sim.Projectiles);
        Assert.Equal(primary.InstanceId, launched.TargetInstanceId);
        Assert.True(alternative.IsAlive);
        Assert.Equal(BattleLane.Single, alternative.Lane);
        Assert.True(Distance(caster, alternative) <= 700.0 + 1e-9,
            "The second footman on the route must be a legal in-range target.");

        // Kill the locked target while the projectile is still in flight.
        sim.ApplySpellDamage(caster, primary, 100000);
        Assert.False(primary.IsAlive);
        var stepsAfterKill = 0;
        while (sim.Projectiles.Count > 0)
        {
            Assert.All(sim.Projectiles, projectile =>
            {
                Assert.Equal(launched.ProjectileId, projectile.ProjectileId);
                Assert.Equal(primary.InstanceId, projectile.TargetInstanceId);
                Assert.NotEqual(alternative.InstanceId, projectile.TargetInstanceId);
            });
            sim.Step();
            stepsAfterKill++;
            Assert.True(stepsAfterKill <= 10, "The projectile did not fizzle after its target died.");
        }

        // The fizzled projectile never hit or burned the available alternative.
        Assert.Empty(sim.Projectiles);
        Assert.Empty(sim.GetStatuses(alternative.InstanceId));
        Assert.Equal(alternative.MaxHp, alternative.Hp, precision: 9);
        Assert.Empty(sim.GetStatuses(primary.InstanceId));

        // The alternative is legal: the next fresh cast selects it.
        var hpBeforeNextCast = alternative.Hp;
        StepUntil(sim, () => sim.Projectiles.Count > 0, 200);
        var next = Assert.Single(sim.Projectiles);
        Assert.Equal(alternative.InstanceId, next.TargetInstanceId);
        Assert.True(next.ProjectileId > launched.ProjectileId);
        Assert.Equal(hpBeforeNextCast, alternative.Hp, precision: 9);
    }

    [Fact]
    public void StunnedPhoenix_DoesNotLaunchForFiftyTicks_WhileCooldownAndRegenContinue()
    {
        using var workspace = NewWorkspace();
        IsolateWeaponCooldowns(workspace);
        workspace.EditAbilities(abilities =>
        {
            var bash = FindAbility(abilities, "A05K");
            bash["levels"]![0]!["data"]!["A"] = 100;
            bash["levels"]![0]!["duration"] = 2.0;
        });
        workspace.EditUnits(units =>
        {
            SetZeroWeaponDamage(FindUnit(units, "h016"));
            FindUnit(units, "h013")["move_speed"] = 1.0;
            FindUnit(units, "h016")["move_speed"] = 100.0;
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 5, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h015", out _));
        StepTicks(sim, 25);
        // Stop further waves from spawning on the 4800 map so the stun window
        // below isolates exactly this caster and this basher (no second caster's
        // projectiles or bashes entering the assertion window).
        foreach (var building in sim.Player.Slots.Concat(sim.Enemy.Slots))
        {
            if (building is not null)
            {
                building.IsAutoSpawnEnabled = false;
            }
        }
        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
        var target = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
        Assert.True(sim.IsCastReady(caster.InstanceId));
        Assert.False(sim.IsCastReady(target.InstanceId));
        StepUntil(sim, () => sim.Projectiles.Count > 0, 2000);
        Assert.Equal(75, caster.AbilityCooldownTicksRemaining);
        Assert.False(sim.IsCastReady(caster.InstanceId));

        AssertStunSuppressesCastUntilItEnds(sim, caster, target, expectedStunTicks: 50);
    }

    [Fact]
    public void StunnedResistantGuardian_DoesNotLaunchForTwentyFiveTicks_WhileCooldownAndRegenContinue()
    {
        using var workspace = NewWorkspace();
        IsolateWeaponCooldowns(workspace);
        workspace.EditAbilities(abilities =>
        {
            var bash = FindAbility(abilities, "A05K");
            bash["levels"]![0]!["data"]!["A"] = 100;
            bash["levels"]![0]!["duration"] = 2.0;
            // Fixture-only: attach the real A0CA periodic to h027 so A07B's
            // 25-tick stun can be exercised against an actual caster.
            FindAbility(abilities, "A0CA")["referenced_by_units"]!.AsArray().Add("h027");
        });
        workspace.EditUnits(units =>
        {
            SetZeroWeaponDamage(FindUnit(units, "h016"));
            FindUnit(units, "h027")["move_speed"] = 1.0;
            FindUnit(units, "h016")["move_speed"] = 100.0;
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        Assert.Contains(data.GetUnit("h027").Abilities.Periodics, periodic => periodic.AbilityId == "A0CA");
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 5, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h015", out _));
        StepTicks(sim, 25);
        // Stop further waves from spawning on the 4800 map so the stun window
        // below isolates exactly this caster and this basher (no second caster's
        // projectiles or bashes entering the assertion window).
        foreach (var building in sim.Player.Slots.Concat(sim.Enemy.Slots))
        {
            if (building is not null)
            {
                building.IsAutoSpawnEnabled = false;
            }
        }
        var playerFootman = Assert.Single(sim.Units, unit =>
            unit.Definition.Id == "hfoo" && unit.Owner == FactionId.Player);
        sim.ApplySpellDamage(playerFootman, playerFootman, 100000);
        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h039", out _));
        StepTicks(sim, 25);
        var firstProtector = Assert.Single(sim.Units, unit => unit.Definition.Id == "h03A");
        sim.ApplySpellDamage(firstProtector, firstProtector, 100000);
        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h036", out _));
        StepTicks(sim, 25);
        foreach (var building in sim.Player.Slots.Concat(sim.Enemy.Slots))
        {
            if (building is not null)
            {
                building.IsAutoSpawnEnabled = false;
            }
        }
        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h027");
        var target = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
        Assert.True(sim.IsCastReady(caster.InstanceId));
        StepUntil(sim, () => sim.Projectiles.Count > 0, 2000);
        Assert.Equal(75, caster.AbilityCooldownTicksRemaining);

        AssertStunSuppressesCastUntilItEnds(sim, caster, target, expectedStunTicks: 25);
    }

    private static void AssertStunSuppressesCastUntilItEnds(
        BattleSimulation sim,
        UnitState caster,
        UnitState target,
        int expectedStunTicks)
    {
        StepUntil(sim, () => caster.StunTicksRemaining > 0, 400);
        // A target that acts after the basher in UpdateUnits order consumes its
        // first stun tick in the application tick itself; one that acts before
        // the basher keeps the full counter until the next tick.
        var stunTicksAtObservation = caster.StunTicksRemaining;
        Assert.InRange(stunTicksAtObservation, expectedStunTicks - 1, expectedStunTicks);
        var stunStatus = Assert.Single(
            sim.GetStatuses(caster.InstanceId),
            status => status.Kind == CombatStatusKind.Stun);
        Assert.Equal(expectedStunTicks, stunStatus.TotalTicks);
        var cooldownAtBash = caster.AbilityCooldownTicksRemaining;
        Assert.InRange(cooldownAtBash, 1, expectedStunTicks - 1);
        var knownProjectileIds = sim.Projectiles.Select(projectile => projectile.ProjectileId).ToHashSet();
        var sawCooldownReadyWhileStunned = false;
        var stunnedTicksObserved = 0;

        while (caster.StunTicksRemaining > 0)
        {
            var tickBefore = sim.Tick;
            var hpBefore = caster.Hp;
            var cooldownBefore = caster.AbilityCooldownTicksRemaining;
            var stunBefore = caster.StunTicksRemaining;
            sim.Step();
            stunnedTicksObserved++;
            Assert.Equal(tickBefore + 1, sim.Tick);
            Assert.Equal(stunBefore - 1, caster.StunTicksRemaining);

            // HP regen keeps running while stunned (no other damage lands in this window).
            var expectedHp = Math.Min(
                caster.MaxHp,
                hpBefore + caster.Definition.HpRegen * SimConstants.SecondsPerTick);
            Assert.Equal(expectedHp, caster.Hp, precision: 9);

            if (caster.StunTicksRemaining > 0)
            {
                // Cooldown keeps counting down to zero, never resetting to 75
                // without a launch, and no new projectile may appear.
                Assert.Equal(
                    Math.Max(0, cooldownBefore - 1),
                    caster.AbilityCooldownTicksRemaining);
                Assert.All(sim.Projectiles, projectile =>
                    Assert.Contains(projectile.ProjectileId, knownProjectileIds));
                if (caster.AbilityCooldownTicksRemaining == 0)
                {
                    sawCooldownReadyWhileStunned = true;
                    Assert.False(sim.IsCastReady(caster.InstanceId));
                }
            }
            else
            {
                // The tick that counts the final stun tick to zero acts again:
                // the already-ready A0CA launches immediately and arms 75 ticks.
                Assert.Equal(75, caster.AbilityCooldownTicksRemaining);
                var launched = Assert.Single(sim.Projectiles);
                Assert.DoesNotContain(launched.ProjectileId, knownProjectileIds);
                Assert.Equal("A0CA", launched.AbilityId);
                Assert.Equal(caster.InstanceId, launched.CasterInstanceId);
                Assert.Equal(target.InstanceId, launched.TargetInstanceId);
                Assert.False(sim.IsCastReady(caster.InstanceId));
            }
        }

        Assert.Equal(stunTicksAtObservation, stunnedTicksObserved);
        Assert.True(
            sawCooldownReadyWhileStunned,
            "Fixture must reach zero cooldown while the caster is still stunned.");
        Assert.Equal(0, caster.StunTicksRemaining);
        Assert.DoesNotContain(
            sim.GetStatuses(caster.InstanceId),
            status => status.Kind == CombatStatusKind.Stun);
    }

    private static BattleSimulation RunFreshPhoenixFixture(GameData data, ulong seed)
    {
        var sim = new BattleSimulation(data, seed, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        StepTicks(sim, 25);
        StepUntil(sim, () => sim.Projectiles.Count > 0, 450);
        return sim;
    }

    private static double Distance(UnitState left, UnitState right)
    {
        var dx = right.X - left.X;
        var dy = right.Y - left.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>Subsystems advanced after UpdateUnits: statuses, projectiles, cooldown, HP.</summary>
    private static string FrozenSubsystems(BattleSimulation sim, params UnitState[] units)
    {
        var text = new StringBuilder();
        foreach (var unit in units)
        {
            text.Append("|u").Append(unit.InstanceId).Append(',')
                .Append(unit.Hp.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(unit.IsAlive).Append(',')
                .Append(unit.AbilityCooldownTicksRemaining).Append(',')
                .Append(unit.StunTicksRemaining);
            foreach (var status in sim.GetStatuses(unit.InstanceId))
            {
                AppendStatus(text, status);
            }
        }

        AppendProjectiles(text, sim);
        return text.ToString();
    }

    private static string WholeState(BattleSimulation sim, params UnitState[] units)
    {
        var text = new StringBuilder();
        text.Append("tick=").Append(sim.Tick).Append(";outcome=").Append(sim.Outcome)
            .Append(";rng=").Append(sim.RngState)
            .Append(";gold=").Append(sim.Player.Gold).Append(',').Append(sim.Enemy.Gold)
            .Append(";lumber=").Append(sim.Player.Lumber).Append(',').Append(sim.Enemy.Lumber)
            .Append(";castle=").Append(sim.Player.CastleHp.ToString("R", CultureInfo.InvariantCulture))
            .Append(',').Append(sim.Enemy.CastleHp.ToString("R", CultureInfo.InvariantCulture))
            .Append(";kills=").Append(sim.Player.Kills).Append(',').Append(sim.Enemy.Kills)
            .Append(";lost=").Append(sim.Player.UnitsLost).Append(',').Append(sim.Enemy.UnitsLost)
            .Append(";spawned=").Append(sim.Player.UnitsSpawned).Append(',').Append(sim.Enemy.UnitsSpawned)
            .Append(";bounty=").Append(sim.Player.BountyGoldEarned).Append(',').Append(sim.Enemy.BountyGoldEarned);
        foreach (var unit in units)
        {
            text.Append("|u").Append(unit.InstanceId).Append(',')
                .Append(unit.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(unit.Y.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(unit.Hp.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(unit.IsAlive).Append(',')
                .Append(unit.AttackCooldownTicksRemaining).Append(',')
                .Append(unit.AbilityCooldownTicksRemaining).Append(',')
                .Append(unit.StunTicksRemaining);
            foreach (var status in sim.GetStatuses(unit.InstanceId))
            {
                AppendStatus(text, status);
            }
        }

        AppendProjectiles(text, sim);
        foreach (var faction in new[] { sim.Player, sim.Enemy })
        {
            foreach (var building in faction.Slots)
            {
                text.Append("|b:");
                if (building is null)
                {
                    text.Append('-');
                    continue;
                }

                text.Append(building.Definition.Id).Append(',')
                    .Append(building.IsUnderConstruction).Append(',')
                    .Append(building.ConstructionRemainingTicks).Append(',')
                    .Append(building.SpawnRemainingTicks).Append(',')
                    .Append(building.SpawnIntervalTicks);
            }
        }

        return text.ToString();
    }

    private static void AppendStatus(StringBuilder text, StatusSnapshot status)
    {
        text.Append("|s:").Append(status.UnitInstanceId).Append(',')
            .Append(status.Kind).Append(',')
            .Append(status.StatusId).Append(',')
            .Append(status.AbilityId).Append(',')
            .Append(status.RemainingTicks).Append(',')
            .Append(status.TotalTicks).Append(',')
            .Append(status.NextTickInTicks).Append(',')
            .Append(status.DamagePerTick.ToString("R", CultureInfo.InvariantCulture)).Append(',')
            .Append(status.SourceInstanceId);
    }

    private static void AppendProjectiles(StringBuilder text, BattleSimulation sim)
    {
        foreach (var projectile in sim.Projectiles)
        {
            text.Append("|p:").Append(projectile.ProjectileId).Append(',')
                .Append(projectile.AbilityId).Append(',')
                .Append(projectile.Owner).Append(',')
                .Append(projectile.Lane).Append(',')
                .Append(projectile.CasterInstanceId).Append(',')
                .Append(projectile.TargetInstanceId).Append(',')
                .Append(projectile.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(projectile.Y.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(projectile.Speed.ToString("R", CultureInfo.InvariantCulture));
        }
    }

    private static void IsolateWeaponCooldowns(TempDataCopy workspace)
    {
        workspace.EditUnits(units =>
        {
            // 1d1-1 = 0 weapon damage keeps units stopping in weapon range
            // without interfering with exact A0CA/DoT HP assertions.
            SetZeroWeaponDamage(FindUnit(units, "h013"));
            SetZeroWeaponDamage(FindUnit(units, "hfoo"));
        });
    }

    private static void SetZeroWeaponDamage(JsonObject unit)
    {
        var attack = unit["attacks"]![0]!.AsObject();
        attack["cooldown_seconds"] = 100.0;
        var damage = attack["damage"]!.AsObject();
        damage["dice"] = 1;
        damage["sides"] = 1;
        damage["plus"] = -1;
    }

    private static void SlowPhoenixCooldown(TempDataCopy workspace) =>
        workspace.EditAbilities(abilities =>
            FindAbility(abilities, "A0CA")["levels"]![0]!["cooldown"] = 100.0);

    private static SliceConfig LoadEconomy(GameData data) =>
        data.WithSlice(data.Slice with { StartingGold = 5000, StartingLumber = 1000 }).Slice;

    private static JsonObject FindAbility(JsonObject document, string id) =>
        document["records"]!
            .AsArray()
            .Single(node => node!["id"]!.GetValue<string>() == id)!
            .AsObject();

    private static JsonObject FindUnit(JsonObject document, string id) =>
        document["records"]!
            .AsArray()
            .Single(node => node!["id"]!.GetValue<string>() == id)!
            .AsObject();
}
