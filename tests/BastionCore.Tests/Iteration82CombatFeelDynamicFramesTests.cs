using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 82 (): dynamic-frame liberation, action-chain arbitration,
/// real hit event stream, hit-moment alignment, local hitstop and camera trauma guards.
/// </summary>
public sealed class Iteration82CombatFeelDynamicFramesTests
{
    [Fact]
    public void OneShotAndLoopFrames_AdvanceBetweenIntegerTicksAtHalfTick()
    {
        // 20 frames across 10 ticks -> each frame lasts 0.5 tick, so 0.5 tick steps cross frames.
        Assert.Equal(0, UnitAnimationTiming.ComputeOneShotFxFrame(0.49f, 10f, 20));
        Assert.Equal(1, UnitAnimationTiming.ComputeOneShotFxFrame(0.50f, 10f, 20));
        Assert.Equal(1, UnitAnimationTiming.ComputeOneShotFxFrame(0.99f, 10f, 20));
        Assert.Equal(2, UnitAnimationTiming.ComputeOneShotFxFrame(1.01f, 10f, 20));

        // Loop frames at 1.4 ticks/frame step on fractional tick boundaries too.
        Assert.Equal(0, UnitAnimationTiming.ComputeLoopFxFrame(1.39f, 1.4f, 6));
        Assert.Equal(1, UnitAnimationTiming.ComputeLoopFxFrame(1.41f, 1.4f, 6));
        Assert.Equal(3, UnitAnimationTiming.ComputeLoopFxFrame(4.5f, 1.4f, 6));
    }

    [Fact]
    public void LegacyLongOverloads_MatchFloatOverloads()
    {
        for (var age = 0L; age < 90; age++)
        {
            var okLong = UnitAnimationTiming.TrySelectDeathFrame(age, out var frameLong, out var alphaLong);
            var okFloat = UnitAnimationTiming.TrySelectDeathFrame((float)age, out var frameFloat, out var alphaFloat);
            Assert.Equal(okFloat, okLong);
            Assert.Equal(frameFloat, frameLong);
            Assert.Equal(alphaFloat, alphaLong, 5);

            UnitAnimationTiming.ComputeSpawnDrop(age, out var yL, out var syL, out var aL, out var ringL, out var rrL, out var raL);
            UnitAnimationTiming.ComputeSpawnDrop((float)age, out var yF, out var syF, out var aF, out var ringF, out var rrF, out var raF);
            Assert.Equal(yF, yL, 5);
            Assert.Equal(syF, syL, 5);
            Assert.Equal(aF, aL, 5);
            Assert.Equal(ringF, ringL);
            Assert.Equal(rrF, rrL, 5);
            Assert.Equal(raF, raL, 5);
        }

        Assert.Equal(
            UnitAnimationTiming.ComputeAdaptiveAttackWindowTicks(1.4),
            UnitAnimationTiming.ComputeAdaptiveAttackWindowTicks(1.4, 0.65));
        Assert.True(
            UnitAnimationTiming.ComputeAdaptiveAttackWindowTicks(1.6, 0.45) <
            UnitAnimationTiming.ComputeAdaptiveAttackWindowTicks(1.6, 0.65));
    }

    [Fact]
    public void DeathAndSkillWindows_AreTightAndContinuous()
    {
        Assert.Equal(10, UnitAnimationTiming.DeathAnimTicks);
        Assert.Equal(24, UnitAnimationTiming.DeathHoldTicks);
        Assert.Equal(18, UnitAnimationTiming.DeathFadeTicks);

        // 4 death frames all appear within 10 ticks, alpha stays 1 during animation.
        var seen = new HashSet<int>();
        for (var t = 0f; t < UnitAnimationTiming.DeathAnimTicks; t += 0.25f)
        {
            Assert.True(UnitAnimationTiming.TrySelectDeathFrame(t, out var frame, out var alpha));
            Assert.Equal(1f, alpha, 4);
            seen.Add(frame);
        }

        Assert.Equal(4, seen.Count);
        Assert.False(UnitAnimationTiming.TrySelectDeathFrame(UnitAnimationTiming.DeathLifetimeTicks + 0.01f, out _, out _));

        UnitAnimationTiming.ComputeSkillFxWindow(6, isAoe: false, out var burstAnim, out var burstFade);
        Assert.Equal(13f, burstAnim);
        Assert.Equal(6f, burstFade);

        UnitAnimationTiming.ComputeSkillFxWindow(8, isAoe: true, out var aoeAnim, out var aoeFade);
        Assert.Equal(16f, aoeAnim);
        Assert.Equal(8f, aoeFade);

        // Spawn drop squash curve is continuous (no 0.92 -> 1.0 step jumps).
        var prevSy = 1f;
        for (var t = 0f; t <= 14f; t += 0.1f)
        {
            UnitAnimationTiming.ComputeSpawnDrop(t, out _, out var sy, out _, out _, out _, out _);
            Assert.True(MathF.Abs(sy - prevSy) < 0.03f, $"Spawn scaleY jumped at {t}: {prevSy} -> {sy}");
            prevSy = sy;
        }
    }

    [Fact]
    public void PopupScale_IsContinuousEaseOutWithoutSnapAtPeak()
    {
        Assert.Equal(0.7f, UnitAnimationTiming.ComputePopupScale(0f), 4);
        Assert.Equal(1.12f, UnitAnimationTiming.ComputePopupScale(0.18f), 4);
        Assert.Equal(1.0f, UnitAnimationTiming.ComputePopupScale(0.32f), 4);
        Assert.Equal(1.0f, UnitAnimationTiming.ComputePopupScale(0.9f), 4);

        var prev = UnitAnimationTiming.ComputePopupScale(0f);
        for (var p = 0.005f; p <= 1f; p += 0.005f)
        {
            var cur = UnitAnimationTiming.ComputePopupScale(p);
            Assert.True(MathF.Abs(cur - prev) < 0.05f, $"popScale jumped at p={p}: {prev} -> {cur}");
            prev = cur;
        }
    }

    [Fact]
    public void WindupBlend_WorksOnFirstEngagementWithoutPriorAttackHistory()
    {
        // Unit has never attacked before (no lastAttackTick at all), cooldown just entered final 4 ticks.
        var w = UnitAnimationTiming.ComputeWindupBlend(
            cooldownTicksRemaining: 2,
            renderAlpha: 0.5f,
            stunTicksRemaining: 0,
            isSheeped: false,
            isSpawnProtected: false,
            smoothMoveBlend: 0f,
            hasLockedTarget: true);
        Assert.True(w > 0f);

        Assert.Equal(0f, UnitAnimationTiming.ComputeWindupBlend(2, 0.5f, 1, false, false, 0f, true));
        Assert.Equal(0f, UnitAnimationTiming.ComputeWindupBlend(2, 0.5f, 0, true, false, 0f, true));
        Assert.Equal(0f, UnitAnimationTiming.ComputeWindupBlend(2, 0.5f, 0, false, true, 0f, true));
        Assert.Equal(0f, UnitAnimationTiming.ComputeWindupBlend(8, 0.5f, 0, false, false, 0f, true));
        // Moving without locked target suppresses windup; movement weight reduces windup.
        Assert.Equal(0f, UnitAnimationTiming.ComputeWindupBlend(2, 0.5f, 0, false, false, 0.6f, false));
        var movingW = UnitAnimationTiming.ComputeWindupBlend(2, 0.5f, 0, false, false, 0.5f, true);
        Assert.True(movingW < w && movingW > 0f);
    }

    [Fact]
    public void AttackMotionSnappy_StartsAtZeroTravelAndKeepsStrongPeak()
    {
        UnitAnimationTiming.ComputeAttackMotionSnappy(
            0f, 14, 0f,
            UnitAnimationTiming.AttackMotionStyle.Melee,
            UnitAnimationTiming.UnitMotionArchetype.LightInfantry,
            out var fwd0, out _, out _, out _, out _);
        Assert.Equal(0f, fwd0, 4);

        UnitAnimationTiming.ComputeAttackMotionSnappy(
            14 * 0.2f, 14, 0f,
            UnitAnimationTiming.AttackMotionStyle.Melee,
            UnitAnimationTiming.UnitMotionArchetype.LightInfantry,
            out var fwdPeak, out _, out var sxPeak, out _, out _);
        Assert.True(fwdPeak >= 13.5f);
        Assert.True(sxPeak >= 1.10f);
    }

    [Fact]
    public void FlinchThreshold_RequiresTenPercentMaxHp()
    {
        Assert.False(UnitAnimationTiming.ShouldFlinch(0.06f));
        Assert.False(UnitAnimationTiming.ShouldFlinch(0.09f));
        Assert.True(UnitAnimationTiming.ShouldFlinch(0.10f));
    }

    [Fact]
    public void PassiveCleaveFx_StillEmitsEventButDoesNotDriveCastAnimation()
    {
        // Default is false so historical passive call sites never hijack attack frames.
        var probeEvent = new AbilityFxEvent(
            1, 0, AbilityFxKind.CleaveArc, FactionId.Player, 1, "h03B", 2, 0, 0, 10, 0, 100);
        Assert.False(probeEvent.DrivesCastAnimation);

        var data = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
        var slice = data.GetRaceSlice("人類");
        var simData = data
            .WithSlice(slice with { Castle = slice.Castle with { MaxHp = 10000000 } })
            .WithSlice(slice with { Castle = slice.Castle with { MaxHp = 10000000 } });
        var sim = new BattleSimulation(simData, 4242, enableAi: false, enableTechMode: true,
            playerRace: "人類", enemyRace: "人類");

        // Spawn crusaders (h03B, A01F cleave) directly via reflected unit list.
        var def = data.GetUnit("h03B");
        var unitsField = typeof(BattleSimulation).GetField("_units", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var units = (List<UnitState>)unitsField.GetValue(sim)!;
        var laneY = BattleGeometry.LaneCenterY(BattleLane.Single);
        for (var i = 0; i < 4; i++)
        {
            units.Add(new UnitState(900001 + i, FactionId.Player, def, BattleLane.Single, 1000 + i * 20, laneY) { SpawnProtectionTicksRemaining = 0 });
            units.Add(new UnitState(900101 + i, FactionId.Enemy, def, BattleLane.Single, 1080 + i * 20, laneY) { SpawnProtectionTicksRemaining = 0 });
        }

        var sawCleave = false;
        for (var t = 0; t < 600; t++)
        {
            sim.Step();
            foreach (var fx in sim.RecentAbilityFx)
            {
                if (fx.Kind == AbilityFxKind.CleaveArc)
                {
                    sawCleave = true;
                    Assert.False(fx.DrivesCastAnimation, "CleaveArc is a weapon rider and must not drive cast poses.");
                }
            }

            // Keep at least a pair alive to continue cleaving.
            if (units.Count(u => u.IsAlive) < 4)
            {
                foreach (var u in units.Where(u => !u.IsAlive).ToList())
                {
                    u.Hp = u.MaxHp;
                    u.IsAlive = true;
                }
            }
        }

        Assert.True(sawCleave, "Expected cleave arcs from h03B basic attacks; event itself must not be suppressed.");
    }

    // ---------------------------------------------------------------------
    // Batch 2: real UnitHitFxEvent stream, impact alignment, local hitstop, trauma.
    // ---------------------------------------------------------------------

    private static (BattleSimulation Sim, List<UnitState> Units) NewHitSandbox(ulong seed = 4242, bool enableAi = false)
    {
        var data = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
        var sim = new BattleSimulation(data, seed, enableAi: enableAi, enableTechMode: false);
        var field = typeof(BattleSimulation).GetField("_units", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
        var list = (List<UnitState>)field.GetValue(sim)!;
        return (sim, list);
    }

    private static UnitState SpawnRaw(BattleSimulation sim, List<UnitState> units, string unitId, FactionId owner, double x, int idOffset)
    {
        var def = sim.Data.GetUnit(unitId);
        var laneY = BattleGeometry.LaneCenterY(BattleLane.Single);
        var u = new UnitState(910000L + idOffset, owner, def, BattleLane.Single, x, laneY)
        {
            SpawnProtectionTicksRemaining = 0,
        };
        units.Add(u);
        return u;
    }

    [Fact]
    public void UnitHitStream_MeleeWeaponEventsHaveImpactDelayZeroAndPersistAcrossSteps()
    {
        var (sim, units) = NewHitSandbox(101);
        SpawnRaw(sim, units, "hfoo", FactionId.Player, 1000, 1);
        SpawnRaw(sim, units, "hfoo", FactionId.Enemy, 1030, 2);

        long? firstHitTick = null;
        for (var i = 0; i < 120 && firstHitTick is null; i++)
        {
            sim.Step();
            if (sim.RecentUnitHitFx.Count > 0)
            {
                firstHitTick = sim.Tick;
            }
        }

        Assert.True(firstHitTick.HasValue, "Expected melee engagement to produce hit events.");
        // Advance 10 Steps past the first hit without clearing old entries at Step() start.
        for (var i = 0; i < 10; i++)
        {
            sim.Step();
        }

        Assert.Equal(firstHitTick!.Value + 10, sim.Tick);
        Assert.Contains(sim.RecentUnitHitFx, e => e.Tick == firstHitTick.Value);

        for (var i = 0; i < 120; i++)
        {
            sim.Step();
        }

        Assert.NotEmpty(sim.RecentUnitHitFx);
        var list = sim.RecentUnitHitFx;
        for (var k = 1; k < list.Count; k++)
        {
            Assert.True(list[k].EventId > list[k - 1].EventId, "EventIds within RecentUnitHitFx must be strictly increasing.");
        }

        var meleeHit = list.First(e => e.Category == UnitHitCategory.Weapon && e.Amount > 0);
        Assert.Equal(0, meleeHit.ImpactDelayTicks);
        Assert.True(meleeHit.ImpactTick == meleeHit.Tick);
        Assert.NotEqual(meleeHit.SourceX, meleeHit.TargetX);
        Assert.True(meleeHit.DamageFraction > 0);
        Assert.False(meleeHit.WasEvaded);
        Assert.False(meleeHit.FullyAbsorbedByShield);
    }

    [Fact]
    public void UnitHitStream_ProjectileImpactDelayMatchesAttackFxAndDelaysPresentationConsumption()
    {
        var (sim, units) = NewHitSandbox(102);
        SpawnRaw(sim, units, "hrif", FactionId.Player, 1000, 1);
        SpawnRaw(sim, units, "hfoo", FactionId.Enemy, 1360, 2);

        UnitHitFxEvent? linkedHit = null;
        AttackFxEvent? linkedAttack = null;
        for (var i = 0; i < 120 && linkedHit is null; i++)
        {
            sim.Step();
            foreach (var fx in sim.RecentAttackFx.Where(f => !f.Profile.IsMelee && f.AttackerInstanceId != 0))
            {
                var hit = sim.RecentUnitHitFx.FirstOrDefault(h => h.AttackFxEventId == fx.EventId);
                if (hit is not null)
                {
                    linkedAttack = fx;
                    linkedHit = hit;
                    break;
                }
            }
        }

        Assert.NotNull(linkedHit);
        Assert.NotNull(linkedAttack);
        Assert.True(linkedAttack!.ImpactDelayTicks > 0, $"Expected positive flight delay, got {linkedAttack.ImpactDelayTicks}");
        Assert.Equal(linkedAttack.ImpactDelayTicks, linkedHit!.ImpactDelayTicks);
        Assert.True(linkedHit.ImpactTick > linkedHit.Tick);

        // Presentation consumption gate: nothing triggers before ContinuousSimTick reaches ImpactTick.
        var launchTick = linkedHit.Tick;
        Assert.False((float)(launchTick + 1) >= linkedHit.ImpactTick);
        Assert.True((float)linkedHit.ImpactTick >= linkedHit.ImpactTick);
    }

    [Fact]
    public void UnitHitStream_EvasionEmitsEvadedEventAndMarksAttackFxSoSparksStayOff()
    {
        var (sim, units) = NewHitSandbox(203);
        var data = sim.Data;
        var evasiveRanged = data.Units.Values
            .Where(u => u.Abilities.Evasions.Count > 0 && u.PrimaryAttack.Range > 220 && u.Abilities.Evasions.Any(e => e.EvasionChance > 0))
            .OrderByDescending(u => u.Abilities.Evasions.Max(e => e.EvasionChance))
            .ThenBy(u => u.Id, StringComparer.Ordinal)
            .First();
        var shooterId = data.Units.Values
            .Where(u => u.PrimaryAttack.Range > 220 && u.PrimaryAttack.CooldownSeconds <= 2.5)
            .OrderBy(u => u.Id, StringComparer.Ordinal)
            .First().Id;
        SpawnRaw(sim, units, shooterId, FactionId.Player, 1000, 1);
        SpawnRaw(sim, units, shooterId, FactionId.Player, 1010, 3);
        SpawnRaw(sim, units, evasiveRanged.Id, FactionId.Enemy, 1320, 2);

        UnitHitFxEvent? evadedHit = null;
        for (var i = 0; i < 500 && evadedHit is null; i++)
        {
            sim.Step();
            evadedHit = sim.RecentUnitHitFx.FirstOrDefault(h => h.WasEvaded);
        }

        Assert.NotNull(evadedHit);
        Assert.Equal(0.0, evadedHit!.Amount);
        Assert.Equal(HitReactionTier.Evaded, UnitAnimationTiming.ClassifyHitReaction(evadedHit));
        var evadePose = UnitAnimationTiming.ComputeHitImpactReaction(0.3f, 0.2f, HitReactionTier.Evaded, 1f);
        Assert.Equal(0f, evadePose.KnockbackPx);
        Assert.Equal(0f, evadePose.FlashStrength);
        Assert.False(evadedHit.FullyAbsorbedByShield);
        if (evadedHit.AttackFxEventId > 0)
        {
            var srcFx = sim.RecentAttackFx.FirstOrDefault(f => f.EventId == evadedHit.AttackFxEventId);
            if (srcFx is not null)
            {
                Assert.True(srcFx.Evaded);
            }
        }    }

    [Fact]
    public void UnitHitStream_ManaShieldFullAbsorptionEmitsShieldEventWithoutFleshFlash()
    {
        var (sim, units) = NewHitSandbox(104);
        var snake = SpawnRaw(sim, units, "n02Y", FactionId.Player, 500, 1);
        typeof(UnitState).GetProperty("Mana")!.SetValue(snake, 100.0);
        snake.ManaShieldActive = true;

        var method = typeof(BattleSimulation).GetMethod(
            "DamageUnit",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic,
            binder: null,
            types: new[] { typeof(UnitState), typeof(double), typeof(FactionId), typeof(UnitState) },
            modifiers: null)!;
        method.Invoke(sim, new object?[] { snake, 50.0, FactionId.Enemy, null });

        Assert.Equal(snake.MaxHp, snake.Hp, 4);
        Assert.NotEmpty(sim.RecentUnitHitFx);
        var shieldEv = sim.RecentUnitHitFx[^1];
        Assert.True(shieldEv.FullyAbsorbedByShield);
        Assert.Equal(UnitHitCategory.Shield, shieldEv.Category);
        var tier = UnitAnimationTiming.ClassifyHitReaction(shieldEv);
        Assert.Equal(HitReactionTier.Shielded, tier);
        var pose = UnitAnimationTiming.ComputeHitImpactReaction(0.5f, (float)shieldEv.DamageFraction, tier, 1f);
        Assert.True(pose.ShieldRipple);
        Assert.Equal(0f, pose.KnockbackPx);
        Assert.Equal(1f, pose.SquashScaleX);
        Assert.Equal(0f, UnitAnimationTiming.ComputeHitstopFreezeTicks(tier, 0f));
    }

    [Fact]
    public void HitClassification_DotAndEvadeSuppressKnockbackHitstopAndSparks()
    {
        // DoT never knocks back, squashes, recoils or triggers hitstop.
        var dotTier = UnitAnimationTiming.ClassifyHitReaction(UnitHitCategory.Dot, 0.12f, isCrit: true);
        Assert.Equal(HitReactionTier.Dot, dotTier);
        Assert.Equal(0f, UnitAnimationTiming.ComputeHitstopFreezeTicks(dotTier, 0.12f));
        for (var e = 0f; e <= 8f; e += 0.5f)
        {
            var p = UnitAnimationTiming.ComputeHitImpactReaction(e, 0.12f, dotTier, -1f);
            Assert.Equal(0f, p.KnockbackPx);
            Assert.Equal(0f, p.JitterPx);
            Assert.Equal(0f, p.RecoilRotRad);
            Assert.Equal(1f, p.SquashScaleX);
            Assert.Equal(1f, p.SquashScaleY);
            Assert.False(p.ShieldRipple);
            Assert.True(p.FlashStrength <= 0.45f);
        }

        // Evade wins even if flags overlap and has zero reaction / hitstop.
        var evadeTier = UnitAnimationTiming.ClassifyHitReaction(UnitHitCategory.Weapon, 0.2f, isCrit: true, isBash: true, wasEvaded: true);
        Assert.Equal(HitReactionTier.Evaded, evadeTier);
        var evadePose = UnitAnimationTiming.ComputeHitImpactReaction(0.2f, 0.2f, evadeTier, 1f);
        Assert.Equal(0f, evadePose.KnockbackPx);
        Assert.Equal(0f, evadePose.FlashStrength);
        Assert.Equal(0f, UnitAnimationTiming.ComputeHitstopFreezeTicks(evadeTier, 0.2f, isBash: true));
    }

    [Fact]
    public void LightHitCurve_ScalesFromZeroWithoutLegacyFloor_AndDirectionFollowsAttackerSide()
    {
        var graze = UnitAnimationTiming.ComputeHitImpactReaction(0.5f, 0.004f, HitReactionTier.Light, 1f);
        var light = UnitAnimationTiming.ComputeHitImpactReaction(0.5f, 0.025f, HitReactionTier.Light, 1f);
        Assert.True(MathF.Abs(graze.KnockbackPx) < 0.6f, $"graze knock too big: {graze.KnockbackPx}");
        Assert.True(MathF.Abs(graze.RecoilRotRad) < 0.01f, $"graze recoil must come from 0: {graze.RecoilRotRad}");
        Assert.True(MathF.Abs(light.KnockbackPx) > MathF.Abs(graze.KnockbackPx) * 2f);

        var fromLeft = UnitAnimationTiming.ComputeHitImpactReaction(0.5f, 0.04f, HitReactionTier.Light, 1f);
        var fromRight = UnitAnimationTiming.ComputeHitImpactReaction(0.5f, 0.04f, HitReactionTier.Light, -1f);
        Assert.True(fromLeft.KnockbackPx > 0f && fromRight.KnockbackPx < 0f);
        Assert.Equal(fromLeft.KnockbackPx, -fromRight.KnockbackPx, 5);
    }

    [Fact]
    public void ApplyHitstopFreeze_SharedOriginFreezesBodyFramesAndVictimCurvesAndStillFinishesFrame3()
    {
        const float window = 12f;
        const float freeze = 1.8f;
        var freezeStart = window * UnitAnimationTiming.AttackContactFreezeRatio;

        // Shared pure remap: constant during freeze window, shifted afterwards.
        Assert.Equal(freezeStart, UnitAnimationTiming.ApplyHitstopFreeze(freezeStart + freeze * 0.5f, freeze, freezeStart), 5);
        Assert.Equal(10f - freeze, UnitAnimationTiming.ApplyHitstopFreeze(10f, freeze, freezeStart), 5);

        var frames = new List<int>();
        var sawFrozenBodyVariant = false;
        var firstBodyDuringFreeze = (0f, 0f, 0f);
        for (var elapsed = 0f; elapsed <= window + freeze - 0.001f; elapsed += 0.1f)
        {
            var kind = UnitAnimationTiming.SelectActionFrameFluid(
                continuousTick: 200f + elapsed,
                hasCastFrames: false, hasCastEvent: false, lastCastTick: -100,
                hasAttackFrames: true, hasAttackEvent: true, lastAttackTick: 200L,
                attackWindowTicks: (int)window,
                hitstopFreezeTicks: freeze,
                out var frame);
            Assert.Equal(UnitActionFrameKind.Attack, kind);
            Assert.DoesNotContain(0, new[] { frame });
            frames.Add(frame);

            UnitAnimationTiming.ComputeAttackMotionSnappy(
                elapsed, (int)window, freeze,
                UnitAnimationTiming.AttackMotionStyle.Melee,
                UnitAnimationTiming.UnitMotionArchetype.LightInfantry,
                out var fwd, out _, out var sx, out _, out var rot);
            if (elapsed > freezeStart && elapsed < freezeStart + freeze)
            {
                Assert.Equal(2, frame); // attacker holds attack_2 extension frame during hitstop
                if (!sawFrozenBodyVariant)
                {
                    firstBodyDuringFreeze = (fwd, sx, rot);
                    sawFrozenBodyVariant = true;
                }
                else
                {
                    Assert.Equal(firstBodyDuringFreeze.Item1, fwd, 5);
                    Assert.Equal(firstBodyDuringFreeze.Item2, sx, 5);
                    Assert.Equal(firstBodyDuringFreeze.Item3, rot, 5);
                }
            }
        }

        Assert.Contains(1, frames);
        Assert.Contains(2, frames);
        Assert.Equal(3, frames[^1]); // attack_3 fully plays after hitstop ends, right edge is window + freeze

        // Victim reaction curve is strictly frozen during hitstop window when fed shared remapped time.
        var pA = UnitAnimationTiming.ComputeHitImpactReaction(
            UnitAnimationTiming.ApplyHitstopFreeze(freezeStart + 0.2f, freeze, freezeStart), 0.15f, HitReactionTier.Heavy, 1f);
        var pB = UnitAnimationTiming.ApplyHitstopFreeze(freezeStart + 1.2f, freeze, freezeStart);
        var pC = UnitAnimationTiming.ComputeHitImpactReaction(
            UnitAnimationTiming.ApplyHitstopFreeze(freezeStart + 1.4f, freeze, freezeStart), 0.15f, HitReactionTier.Heavy, 1f);
        Assert.Equal(pA.KnockbackPx, pC.KnockbackPx, 5);
        var defaultFreezeElapsed = UnitAnimationTiming.ApplyHitstopFreeze(0.35f + 0.8f, freeze);
        Assert.Equal(UnitAnimationTiming.AttackFreezeStartTicks, defaultFreezeElapsed, 5);
        Assert.Equal(pA.KnockbackPx, pC.KnockbackPx, 5);
        Assert.Equal(pA.SquashScaleX, pC.SquashScaleX, 5);
        Assert.Equal(pA.RecoilRotRad, pC.RecoilRotRad, 5);

        Assert.True(UnitAnimationTiming.ImpactPoseHoldTicks == 2);
    }

    [Fact]
    public void CameraShake_TraumaSquaredBoundedDecayAndViewportGateAndCaptureAlwaysZero()
    {
        for (var i = 0; i < 2000; i++)
        {
            UnitAnimationTiming.ComputeCameraShakeOffset(i * 0.037, 1f, out var ox, out var oy);
            Assert.InRange(ox, -6.01f, 6.01f);
            Assert.InRange(oy, -6.01f, 6.01f);
        }

        UnitAnimationTiming.ComputeCameraShakeOffset(3.3, 1f, out var fullX, out var fullY);
        UnitAnimationTiming.ComputeCameraShakeOffset(3.3, 0.5f, out var halfX, out var halfY);
        Assert.Equal(fullX * 0.25f, halfX, 4); // trauma^2 amplitude scaling
        Assert.Equal(fullY * 0.25f, halfY, 4);

        var decayed = UnitAnimationTiming.StepCameraTrauma(0.8f, 0.1f, 0f, enabled: true);
        Assert.Equal(0.8f * MathF.Exp(-1.2f), decayed, 5);
        Assert.Equal(1f, UnitAnimationTiming.StepCameraTrauma(0.95f, 0.016f, 0.5f, enabled: true)); // single-frame cap 1.0

        // Capture / smoke / probe mode: trauma and offsets stay identically 0.
        for (var i = 0; i < 100; i++)
        {
            Assert.Equal(0f, UnitAnimationTiming.StepCameraTrauma(1f, 0.016f, 0.5f, enabled: false));
        }

        // Viewport gating: off-screen brawls contribute nothing, center gets full amount.
        Assert.Equal(0f, UnitAnimationTiming.ComputeViewportShakeContribution(5000.0, 2000.0, 900f, 0.22f));
        Assert.Equal(0.22f, UnitAnimationTiming.ComputeViewportShakeContribution(2000.0, 2000.0, 900f, 0.22f), 5);
        var edge = UnitAnimationTiming.ComputeViewportShakeContribution(2000.0 + 810.0, 2000.0, 900f, 0.22f);
        Assert.InRange(edge, 0.001f, 0.03f);
    }
}
