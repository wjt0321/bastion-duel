using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Regression coverage for units that pause in a lane after winning a fight.
/// They must be in genuine castle-attack range, flagged for the HUD, and
/// actually reducing castle HP. A paused unit that is not doing all three is
/// a real stall.
/// </summary>
public class ProductionCastleAttackTests
{
    private static GameData NoCastleInvulnerability()
    {
        var data = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
        return data.WithSlice(data.Slice with
        {
            StartingGold = 100_000,
            StartingLumber = 100_000,
            Castle = data.Slice.Castle with { InvulnerableSeconds = 0 },
        });
    }

    [Fact]
    public void BottomLaneMage_HoldsAtWeaponRange_AndKeepsDamagingCastle()
    {
        var data = NoCastleInvulnerability();
        var sim = new BattleSimulation(data, seed: 3, enableAi: false);
        Assert.True(sim.TryPlayerPlace("h006", 576, 718, out var placed), placed);
        var building = Assert.Single(sim.Player.Slots, slot => slot is not null)!;
        Assert.Equal(BattleLane.Bottom, building.Lane);

        UnitState? mage = null;
        for (var tick = 0; tick < 1000 && mage is null; tick++)
        {
            sim.Step();
            mage = sim.Units.FirstOrDefault(unit => unit.IsAlive &&
                                                   unit.Owner == FactionId.Player &&
                                                   unit.Definition.Id == "h013");
        }

        Assert.NotNull(mage);
        Assert.Equal(BattleLane.Bottom, mage!.Lane);
        for (var tick = 0; tick < 3000 && !mage.IsBombardingCastle; tick++)
        {
            sim.Step();
        }

        Assert.True(mage.IsAlive);
        Assert.True(mage.IsBombardingCastle, "The lower-lane mage never selected the enemy castle.");
        // h013 has a 400-range weapon. It must stop at its outer weapon range
        // (x=1320) and fire from there instead of walking up to the old
        // 100-unit castle anchor like a melee unit.
        var mageRange = CombatTargeting.FirstAttackAgainstType(data.GetUnit("h013"), "structure")!.Range;
        Assert.Equal(400, mageRange);
        Assert.Equal(BattleGeometry.EnemyCastleFrontX - mageRange, mage.X, 6);
        var distance = BattleGeometry.EnemyCastleFrontX - mage.X;
        Assert.Equal(400, distance, 6);
        var previousX = mage.X;
        sim.Step();
        Assert.Equal(previousX, mage.X, 6);
        Assert.Equal(1, sim.GetProductionCastleAttackers(FactionId.Player));
        Assert.Equal(0, sim.GetProductionCastleAttackers(FactionId.Enemy));

        var castleBefore = sim.Enemy.CastleHp;
        var positionAtVolley = mage.X;
        for (var tick = 0; tick < 500 && sim.Enemy.CastleHp >= castleBefore; tick++)
        {
            sim.Step();
        }

        Assert.True(sim.Enemy.CastleHp < castleBefore,
            $"Castle HP stayed at {castleBefore}; the paused mage did not deal damage.");
        Assert.Equal(positionAtVolley, mage.X, 6);
        Assert.True(mage.IsBombardingCastle);
    }

    [Fact]
    public void AiLowerLaneRangedUnits_WithNoUnitOrBuildingTarget_AreFlaggedAsAttackingCastle()
    {
        var baseData = NoCastleInvulnerability();
        var data = baseData.WithSlice(baseData.Slice with
        {
            Castle = baseData.Slice.Castle with { MaxHp = 1_000_000_000 },
        });
        var sim = new BattleSimulation(data, seed: 2, enableAi: true);
        var lastX = new Dictionary<long, double>();
        var stationaryTicks = new Dictionary<long, int>();
        var sawLowerLaneAttacker = false;
        for (var tick = 0; tick < 3000; tick++)
        {
            sim.Step();
            foreach (var unit in sim.Units)
            {
                if (!unit.IsAlive)
                {
                    lastX.Remove(unit.InstanceId);
                    stationaryTicks.Remove(unit.InstanceId);
                    continue;
                }

                if (unit.StunTicksRemaining > 0)
                {
                    stationaryTicks[unit.InstanceId] = 0;
                    lastX[unit.InstanceId] = unit.X;
                    continue;
                }

                var unchanged = lastX.TryGetValue(unit.InstanceId, out var previous) &&
                                Math.Abs(previous - unit.X) < 1e-9;
                stationaryTicks[unit.InstanceId] = unchanged
                    ? stationaryTicks.GetValueOrDefault(unit.InstanceId) + 1
                    : 0;
                lastX[unit.InstanceId] = unit.X;
                if (stationaryTicks[unit.InstanceId] < 150)
                {
                    continue;
                }

                if (unit.IsBombardingCastle)
                {
                    var enemyFront = unit.Owner == FactionId.Player
                        ? BattleGeometry.EnemyCastleFrontX
                        : BattleGeometry.PlayerCastleFrontX;
                    var castleAttack = CombatTargeting.FirstAttackAgainstType(unit.Definition, "structure");
                    Assert.NotNull(castleAttack);
                    var dx = unit.X - enemyFront;
                    var dy = unit.Y - BattleGeometry.LaneCenterY(unit.Lane);
                    var castleDistance = Math.Sqrt(dx * dx + dy * dy);
                    // A bombarding unit must actually be inside its weapon's
                    // legal [MinRange, Range] band, not stopped far outside
                    // range. Ranged units now hold at their outer range
                    // (e.g. hrif 500, hmtm 1000) instead of walking to x≈1620.
                    Assert.True(
                        castleDistance <= castleAttack!.Range + 1e-6 &&
                        castleDistance + 1e-6 >= castleAttack.MinRange,
                        $"{unit.Owner} {unit.Definition.Id} bombarded from distance={castleDistance:0.###} " +
                        $"outside [{castleAttack.MinRange}, {castleAttack.Range}] at x={unit.X}.");
                    sawLowerLaneAttacker |= unit.Lane == BattleLane.Bottom;
                    continue;
                }

                var hasUnitTargetInLane = sim.Units.Any(other => other.IsAlive && other.Owner != unit.Owner &&
                                                                  other.Lane == unit.Lane);
                if (unit.AttackCooldownTicksRemaining > 0 && hasUnitTargetInLane)
                {
                    // Standing while fighting a live enemy unit is valid
                    // combat, not a post-duel stall.
                    continue;
                }

                Assert.Fail($"{unit.Owner} {unit.Definition.Id} at tick {sim.Tick} stayed at x={unit.X} on {unit.Lane} " +
                            $"for 150 ticks without bombarding the castle (cd={unit.AttackCooldownTicksRemaining}, " +
                            $"hp={unit.Hp:0}/{unit.MaxHp}, stun={unit.StunTicksRemaining}, outcome={sim.Outcome}, " +
                            $"unitTarget={hasUnitTargetInLane}).");
            }
        }

        Assert.True(sawLowerLaneAttacker, "The seed-2 AI run did not reach a lower-lane castle volley.");
        Assert.True(sim.GetProductionCastleAttackers(FactionId.Enemy) > 0);
        Assert.True(sim.Player.CastleHp < sim.Player.CastleMaxHp);
    }

    [Fact]
    public void BottomLaneRifleman_IgnoresEnemyBottomBuilding_ThenAttacksCastleFromRange()
    {
        var sim = new BattleSimulation(NoCastleInvulnerability(), seed: 5, enableAi: false);
        // Eleven support structures fill slots 0..10 so the twelfth lands in
        // enemy slot 11 at (1564, 718), whose footprint sits directly next to
        // the lower-lane assault anchor (x=1620, rows y=578/604/630). Before
        // this regression fix the anchored rifleman turned around and shelled
        // that building instead of attacking the enemy castle.
        for (var i = 0; i < 11; i++)
        {
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h010", out var enemyBuilt), enemyBuilt);
        }

        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h010", out var built), built);
        var target = sim.Enemy.Slots[11];
        Assert.NotNull(target);
        Assert.Equal("h010", target!.Definition.Id);
        Assert.Equal(BattleLane.Bottom, target.Lane);
        Assert.Equal(1564, target.CenterX);
        Assert.Equal(718, target.CenterY);

        Assert.True(sim.TryPlayerPlace("h003", 576, 718, out var placed), placed);
        UnitState? rifleman = null;
        for (var tick = 0; tick < 575 && rifleman is null; tick++)
        {
            sim.Step();
            rifleman = sim.Units.FirstOrDefault(unit => unit.IsAlive &&
                                                       unit.Owner == FactionId.Player &&
                                                       unit.Definition.Id == "hrif");
        }

        Assert.NotNull(rifleman);
        Assert.Equal(BattleLane.Bottom, rifleman!.Lane);

        // The old ordering stopped this rifleman at x≈523, deep inside the
        // player's half, because the enemy bottom structure edge was 46px
        // away in Y. It must keep marching to its 500-range castle firing
        // line (x=1220), then shell only the castle and leave even a nearby
        // enemy structure untouched.
        var anchorX = BattleGeometry.EnemyCastleFrontX - 500;
        var lastX = rifleman.X;
        var stalledTicks = 0;
        for (var tick = 0; tick < 2500 && rifleman.X < anchorX - 1e-6; tick++)
        {
            sim.Step();
            if (!rifleman.IsAlive)
            {
                break;
            }

            if (rifleman.X <= lastX + 1e-9)
            {
                stalledTicks++;
            }
            else
            {
                stalledTicks = 0;
            }

            lastX = rifleman.X;
            Assert.True(stalledTicks < 20,
                $"Bottom-lane rifleman stalled at x={rifleman.X:0.0}, y={rifleman.Y:0.0} before the assault anchor x={anchorX}.");
        }

        Assert.True(rifleman.IsAlive);
        Assert.Equal(anchorX, rifleman.X, 4);

        var castleBefore = sim.Enemy.CastleHp;
        var buildingHpBefore = target.Hp;
        for (var tick = 0; tick < 600 && sim.Enemy.CastleHp >= castleBefore; tick++)
        {
            sim.Step();
        }

        Assert.True(sim.Enemy.CastleHp < castleBefore, "The anchored rifleman did not damage the enemy castle.");
        Assert.Equal(buildingHpBefore, target.Hp, 5);
        Assert.True(rifleman.IsBombardingCastle,
            "The anchored rifleman should attack the castle, not the adjacent lower-lane building.");
        var castleHit = sim.RecentAttackFx.LastOrDefault(fx =>
            fx.Owner == FactionId.Player && fx.UnitId == "hrif" && fx.TargetInstanceId is null &&
            Math.Abs(fx.ToX - 1804.0) < 1e-6 &&
            Math.Abs(fx.ToY - BattleGeometry.LaneCenterY(BattleLane.Bottom)) < 1e-6);
        Assert.NotNull(castleHit);
        Assert.Equal(AttackFxKind.Arrow, castleHit!.Profile.Kind);
    }

    [Fact]
    public void BottomAndTopLaneRiflemen_AfterDuelKill_KeepMarchingToAssaultAnchorThenDamageCastle()
    {
        RunDuelThenAdvance(BattleLane.Bottom, fillTopWithDecoys: true, placeY: 718);
        RunDuelThenAdvance(BattleLane.Top, fillTopWithDecoys: false, placeY: 271);
    }

    private static void RunDuelThenAdvance(BattleLane lane, bool fillTopWithDecoys, double placeY)
    {
        var sim = new BattleSimulation(NoCastleInvulnerability(), seed: 5, enableAi: false);
        if (fillTopWithDecoys)
        {
            // Nine decoys fill the enemy top-row slots so the barracks lands
            // in slot 9 on the lower lane, whose structure edge is only ~72px
            // from the bottom lane rows (the old freeze geometry).
            for (var i = 0; i < 9; i++)
            {
                Assert.True(sim.TryIssueAction(FactionId.Enemy, "h010", out var decoyBuilt), decoyBuilt);
            }
        }

        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out var barracksBuilt), barracksBuilt);
        var enemyBuilding = sim.Enemy.Slots.FirstOrDefault(slot =>
            slot is { IsDestroyed: false } && slot.Definition.Id == "h000");
        Assert.NotNull(enemyBuilding);
        Assert.Equal(lane, enemyBuilding!.Lane);

        Assert.True(sim.TryPlayerPlace("h003", 576, placeY, out var placed), placed);
        var playerBuilding = sim.Player.Slots.FirstOrDefault(slot => slot is not null);
        Assert.NotNull(playerBuilding);
        Assert.Equal(lane, playerBuilding!.Lane);

        UnitState? rifleman = null;
        UnitState? victim = null;
        for (var tick = 0; tick < 3000 && (rifleman is null || victim is null); tick++)
        {
            sim.Step();
            rifleman ??= sim.Units.FirstOrDefault(unit => unit.IsAlive &&
                                                          unit.Owner == FactionId.Player &&
                                                          unit.Definition.Id == "hrif");
            victim ??= sim.Units.FirstOrDefault(unit => unit.IsAlive &&
                                                        unit.Owner == FactionId.Enemy &&
                                                        unit.Definition.Id == "hfoo");
        }

        Assert.NotNull(rifleman);
        Assert.NotNull(victim);
        Assert.Equal(lane, rifleman!.Lane);
        Assert.Equal(lane, victim!.Lane);

        // Stage the end of a lane duel: the rifleman is at x=500 (still short
        // of weapon range to the enemy structure) and the last enemy melee
        // unit is one hit from falling.
        typeof(UnitState).GetProperty(nameof(UnitState.X))!.SetValue(rifleman, 500.0);
        typeof(UnitState).GetProperty(nameof(UnitState.X))!.SetValue(victim, 640.0);
        typeof(UnitState).GetProperty(nameof(UnitState.Y))!.SetValue(victim, rifleman.Y);
        typeof(UnitState).GetProperty(nameof(UnitState.Hp))!.SetValue(victim, 1.0);
        var killsBefore = sim.Player.Kills;
        for (var tick = 0; tick < 240 && victim.IsAlive; tick++)
        {
            sim.Step();
        }

        Assert.False(victim.IsAlive, $"{lane} duel victim did not die.");
        Assert.True(rifleman.IsAlive, $"{lane} rifleman died in the staged duel.");
        Assert.True(sim.Player.Kills > killsBefore, $"{lane} duel kill was not credited to the player.");

        // Old behavior: immediately after the unit target died, the pre-move
        // building search locked onto the enemy structure (~x=525 on the
        // lower lane) and stopped there without ever reaching the castle.
        // The survivor must instead keep marching to its 500-range castle
        // firing line (x=1220).
        var anchorX = BattleGeometry.EnemyCastleFrontX - 500;
        sim.Step();
        Assert.True(rifleman.X > 500.0, $"{lane} rifleman did not resume marching after the duel kill.");
        var lastX = rifleman.X;
        var stalledTicks = 0;
        for (var tick = 0; tick < 2500 && rifleman.X < anchorX - 1e-6; tick++)
        {
            sim.Step();
            if (!rifleman.IsAlive)
            {
                break;
            }

            if (rifleman.X <= lastX + 1e-9)
            {
                stalledTicks++;
            }
            else
            {
                stalledTicks = 0;
            }

            lastX = rifleman.X;
            Assert.True(stalledTicks < 20,
                $"{lane} rifleman stalled at x={rifleman.X:0.0}, y={rifleman.Y:0.0} after winning a duel before the assault anchor x={anchorX}.");
        }

        Assert.True(rifleman.IsAlive, $"{lane} rifleman died while marching after the duel.");
        Assert.Equal(anchorX, rifleman.X, 4);
        Assert.False(rifleman.IsBombardingCastle);

        var castleBefore = sim.Enemy.CastleHp;
        var buildingHpBefore = enemyBuilding.Hp;
        for (var tick = 0; tick < 600 && sim.Enemy.CastleHp >= castleBefore; tick++)
        {
            sim.Step();
        }

        Assert.True(sim.Enemy.CastleHp < castleBefore,
            $"{lane} anchored rifleman did not damage the enemy castle.");
        Assert.Equal(buildingHpBefore, enemyBuilding.Hp, 5);
        Assert.True(rifleman.IsBombardingCastle);
        var hit = sim.RecentAttackFx.LastOrDefault(fx =>
            fx.Owner == FactionId.Player && fx.UnitId == "hrif" && fx.TargetInstanceId is null &&
            Math.Abs(fx.ToX - 1804.0) < 1e-6 &&
            Math.Abs(fx.ToY - BattleGeometry.LaneCenterY(lane)) < 1e-6);
        Assert.NotNull(hit);
        Assert.Equal(AttackFxKind.Arrow, hit!.Profile.Kind);
    }

    [Fact]
    public void MinimumRangeMortar_HoldsAtMaxRange_AndRetreatsFromItsDeadZone()
    {
        var sim = new BattleSimulation(NoCastleInvulnerability(), seed: 4, enableAi: false);
        Assert.True(sim.TryPlayerPlace("h004", 576, 718, out var placed), placed);
        UnitState? mortar = null;
        for (var tick = 0; tick < 5000 && (mortar is null || !mortar.IsBombardingCastle); tick++)
        {
            sim.Step();
            mortar ??= sim.Units.FirstOrDefault(unit => unit.IsAlive &&
                                                       unit.Owner == FactionId.Player &&
                                                       unit.Definition.Id == "hmtm");
        }

        Assert.NotNull(mortar);
        Assert.True(mortar!.IsAlive && mortar.IsBombardingCastle);
        Assert.Equal(BattleLane.Bottom, mortar.Lane);
        var anchorDistance = BattleGeometry.EnemyCastleFrontX - mortar.X;
        // hmtm has range 1000 and minimum range 250. On approach it now holds
        // at its outer weapon range (x=720), firing from artillery distance
        // instead of walking up to the old 250 assault anchor.
        Assert.Equal(1000, anchorDistance, 6);
        var hpBefore = sim.Enemy.CastleHp;
        for (var tick = 0; tick < 500 && sim.Enemy.CastleHp >= hpBefore; tick++)
        {
            sim.Step();
        }

        Assert.True(sim.Enemy.CastleHp < hpBefore);
        // Simulate a duel ending inside the minimum-range dead zone (which
        // can happen while chasing a unit). The mortar must step back to its
        // firing anchor rather than walking into the wall and freezing.
        typeof(UnitState).GetProperty(nameof(UnitState.X))!.SetValue(mortar, 1500.0);
        Assert.True(BattleGeometry.EnemyCastleFrontX - mortar.X < 250);
        sim.Step();
        Assert.False(mortar.IsBombardingCastle);
        Assert.True(mortar.X < 1500, "The too-close mortar did not back out of its dead zone.");
        for (var tick = 0; tick < 10 && !mortar.IsBombardingCastle; tick++)
        {
            sim.Step();
        }

        Assert.True(mortar.IsBombardingCastle);
        Assert.InRange(BattleGeometry.EnemyCastleFrontX - mortar.X, 250 - 1e-6, 251);
    }

    private static BattleSimulation NightElfCastleSim(ulong seed)
    {
        var data = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
        var humanBase = data.GetRaceSlice("人類");
        var nightElfBase = data.GetRaceSlice("夜精靈");
        var human = humanBase with
        {
            StartingGold = 100_000,
            StartingLumber = 100_000,
            Castle = humanBase.Castle with { InvulnerableSeconds = 0 },
        };
        var nightElf = nightElfBase with
        {
            StartingGold = 100_000,
            StartingLumber = 100_000,
            Castle = nightElfBase.Castle with { InvulnerableSeconds = 0 },
        };
        return new BattleSimulation(
            data.WithSlice(human).WithSlice(nightElf),
            seed,
            enableAi: false,
            playerRace: "夜精靈",
            enemyRace: "人類");
    }

    [Fact]
    public void NightElfHuntress_HoldsAtWeaponRange_AndDamagesCastleWithArrow()
    {
        var sim = NightElfCastleSim(seed: 3);
        Assert.True(sim.TryPlayerPlace("h00S", 576, 718, out var placed), placed);
        UnitState? huntress = null;
        for (var tick = 0; tick < 1000 && huntress is null; tick++)
        {
            sim.Step();
            huntress = sim.Units.FirstOrDefault(unit => unit.IsAlive &&
                                                       unit.Owner == FactionId.Player &&
                                                       unit.Definition.Id == "e001");
        }

        Assert.NotNull(huntress);
        Assert.Equal(BattleLane.Bottom, huntress!.Lane);
        for (var tick = 0; tick < 3000 && !huntress.IsBombardingCastle; tick++)
        {
            sim.Step();
        }

        Assert.True(huntress.IsAlive && huntress.IsBombardingCastle,
            "The lower-lane huntress never selected the enemy castle.");
        var huntressRange = CombatTargeting.FirstAttackAgainstType(huntress.Definition, "structure")!.Range;
        Assert.Equal(400, huntressRange, 6);
        Assert.Equal(BattleGeometry.EnemyCastleFrontX - huntressRange, huntress.X, 6);
        var hpBefore = sim.Enemy.CastleHp;
        for (var tick = 0; tick < 500 && sim.Enemy.CastleHp >= hpBefore; tick++)
        {
            sim.Step();
        }

        Assert.True(sim.Enemy.CastleHp < hpBefore, "The huntress did not damage the castle from range.");
        Assert.Equal(BattleGeometry.EnemyCastleFrontX - huntressRange, huntress.X, 6);
        var hit = sim.RecentAttackFx.LastOrDefault(fx =>
            fx.Owner == FactionId.Player && fx.UnitId == "e001" && fx.TargetInstanceId is null);
        Assert.NotNull(hit);
        Assert.Equal(AttackFxKind.Arrow, hit!.Profile.Kind);
    }

    [Fact]
    public void NightElfGlaiveThrower_HoldsAtMaximumRange_AndRetreatsFromMinimumRangeDeadZone()
    {
        var sim = NightElfCastleSim(seed: 4);
        Assert.True(sim.TryPlayerPlace("h011", 576, 718, out var placed), placed);
        UnitState? thrower = null;
        for (var tick = 0; tick < 5000 && (thrower is null || !thrower.IsBombardingCastle); tick++)
        {
            sim.Step();
            thrower ??= sim.Units.FirstOrDefault(unit => unit.IsAlive &&
                                                        unit.Owner == FactionId.Player &&
                                                        unit.Definition.Id == "e002");
        }

        Assert.NotNull(thrower);
        Assert.True(thrower!.IsAlive && thrower.IsBombardingCastle);
        Assert.Equal(BattleLane.Bottom, thrower.Lane);
        var attack = CombatTargeting.FirstAttackAgainstType(thrower.Definition, "structure")!;
        Assert.Equal(1000, attack.Range, 6);
        Assert.Equal(250, attack.MinRange, 6);
        Assert.Equal(BattleGeometry.EnemyCastleFrontX - attack.Range, thrower.X, 6);
        var hpBefore = sim.Enemy.CastleHp;
        for (var tick = 0; tick < 600 && sim.Enemy.CastleHp >= hpBefore; tick++)
        {
            sim.Step();
        }

        Assert.True(sim.Enemy.CastleHp < hpBefore, "The glaive thrower did not damage the castle from range.");
        typeof(UnitState).GetProperty(nameof(UnitState.X))!.SetValue(thrower, 1500.0);
        Assert.True(BattleGeometry.EnemyCastleFrontX - thrower.X < attack.MinRange);
        sim.Step();
        Assert.False(thrower.IsBombardingCastle);
        Assert.True(thrower.X < 1500, "The too-close glaive thrower did not back out of its dead zone.");
        for (var tick = 0; tick < 20 && !thrower.IsBombardingCastle; tick++)
        {
            sim.Step();
        }

        Assert.True(thrower.IsBombardingCastle);
        Assert.InRange(BattleGeometry.EnemyCastleFrontX - thrower.X, attack.MinRange - 1e-6, attack.MinRange + 1);
    }
}
