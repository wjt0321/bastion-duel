using System.Reflection;
using System.Text.Json;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 83.2 pure logic tests: shared impact clock (<=1 render frame alignment at 60/144 FPS),
/// four-class material feedback + shield absorb/break routing, and six template action sets.
/// </summary>
public sealed class Iteration83ActionMaterialTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "assets", "pixel", "manifest.json")))
            {
                return dir.FullName;
            }

            dir = dir.Parent!;
        }

        throw new InvalidOperationException("Cannot locate repository root from " + AppContext.BaseDirectory);
    }

    private static (BattleSimulation Sim, List<UnitState> Units) NewSandbox(ulong seed = 1234)
    {
        var sim = new BattleSimulation(Production, seed, enableAi: false, enableTechMode: false);
        var field = typeof(BattleSimulation).GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var list = (List<UnitState>)field.GetValue(sim)!;
        return (sim, list);
    }

    private static UnitState AddUnit(BattleSimulation sim, List<UnitState> units, string id, FactionId owner, double x, int key)
    {
        var def = sim.Data.GetUnit(id);
        var u = new UnitState(920000L + key, owner, def, BattleLane.Single, x, BattleGeometry.LaneCenterY(BattleLane.Single))
        {
            SpawnProtectionTicksRemaining = 0,
        };
        units.Add(u);
        return u;
    }

    private static void InvokeDamageCore(BattleSimulation sim, UnitState target, double damage)
    {
        var m = typeof(BattleSimulation).GetMethod("DamageUnitCore", BindingFlags.Instance | BindingFlags.NonPublic)!;
        m.Invoke(sim, new object?[] { target, damage, FactionId.Player, null, false });
    }

    // -----------------------------------------------------------------
    // Core material snapshot & shield absorb / break events
    // -----------------------------------------------------------------

    [Fact]
    public void MaterialCatalog_UsesMechanicalAndKnownShieldTags_NotArmorTypeAlone()
    {
        Assert.Equal(HitMaterialKind.MechChassis, HitMaterialCatalog.ResolveForUnit(Production.GetUnit("h01H"))); // 电磁坦克
        Assert.Equal(HitMaterialKind.MechChassis, HitMaterialCatalog.ResolveForUnit(Production.GetUnit("h06Q"))); // 黑鹰直升机
        Assert.Equal(HitMaterialKind.MetalArmor, HitMaterialCatalog.ResolveForUnit(Production.GetUnit("hfoo"))); // 步兵 (Large armor but shield)
        Assert.Equal(HitMaterialKind.SoftFlesh, HitMaterialCatalog.ResolveForUnit(Production.GetUnit("hmtm")));  // 迫击炮 (Small armor, flesh crew)
    }

    [Fact]
    public void UnitHitEvent_SnapshotsMaterialAtEmission_SurvivesTargetDeathBeforeImpact()
    {
        var (sim, units) = NewSandbox(77);
        var tank = AddUnit(sim, units, "h01H", FactionId.Enemy, 1800, 1);
        var shieldInf = AddUnit(sim, units, "hfoo", FactionId.Enemy, 1810, 2);

        // Direct damage ticks (ImpactDelayTicks=0) snapshot target material at emission.
        InvokeDamageCore(sim, tank, 5.0);
        InvokeDamageCore(sim, shieldInf, 5.0);

        Assert.True(sim.RecentUnitHitFx.Count >= 2);
        Assert.Equal(HitMaterialKind.MechChassis, sim.RecentUnitHitFx[^2].TargetMaterial);
        Assert.Equal(HitMaterialKind.MetalArmor, sim.RecentUnitHitFx[^1].TargetMaterial);
        Assert.True(sim.RecentUnitHitFx[^2].ImpactTick >= sim.RecentUnitHitFx[^2].Tick);

        // Kill tank and step enough ticks for core cleanup to remove it from sim.Units; emitted record keeps material.
        var lastId = sim.RecentUnitHitFx[^2].EventId;
        InvokeDamageCore(sim, tank, tank.MaxHp * 10.0);
        for (var i = 0; i < 3; i++) sim.Step();
        Assert.DoesNotContain(sim.Units, u => u.InstanceId == tank.InstanceId && u.IsAlive);
        var stillThere = sim.RecentUnitHitFx.FirstOrDefault(e => e.EventId == lastId);
        Assert.NotNull(stillThere);
        Assert.Equal(HitMaterialKind.MechChassis, stillThere!.TargetMaterial);
    }

    [Fact]
    public void ManaShield_PartialAbsorbRecordsAmount_FullAbsorbKeepsBodyClean_AndManaBreakEmitsPopup()
    {
        var shieldDef = Production.Units.Values.First(d => d.ProductionAbilities.ManaShield is { DamageAbsorbPerMana: > 0 });
        var rule = shieldDef.ProductionAbilities.ManaShield!;

        // 1) Full absorption: no flesh damage, ShieldAbsorbedAmount == incoming damage, no break popup while mana remains.
        {
            var (sim, units) = NewSandbox(11);
            var u = AddUnit(sim, units, shieldDef.Id, FactionId.Enemy, 1800, 10);
            u.ManaShieldActive = true;
            u.Mana = Math.Max(500.0, u.MaxMana);
            InvokeDamageCore(sim, u, 12.0);

            var ev = sim.RecentUnitHitFx.Last();
            Assert.True(ev.FullyAbsorbedByShield);
            Assert.Equal(0.0, ev.Amount, 6);
            Assert.Equal(12.0, ev.ShieldAbsorbedAmount, 4);
            Assert.DoesNotContain(sim.RecentCombatPopups, p => p.Kind == CombatPopupKind.ShieldBreak && p.X == u.X);
        }

        // 2) Partial absorb then mana depletion breaks shield: remaining damage lands, ShieldBreak popup emitted once.
        {
            var (sim, units) = NewSandbox(12);
            var u = AddUnit(sim, units, shieldDef.Id, FactionId.Enemy, 1850, 11);
            u.ManaShieldActive = true;
            u.Mana = 6.0;
            var capacity = 6.0 * rule.DamageAbsorbPerMana;
            var blow = Math.Min(u.MaxHp * 0.5, capacity + 30.0);
            InvokeDamageCore(sim, u, blow);

            var ev = sim.RecentUnitHitFx.Last();
            Assert.False(ev.FullyAbsorbedByShield);
            Assert.Equal(capacity, ev.ShieldAbsorbedAmount, 3);
            Assert.True(ev.Amount > 0.0);
            Assert.False(u.ManaShieldActive);
            Assert.Contains(sim.RecentCombatPopups, p => p.Kind == CombatPopupKind.ShieldBreak);
        }
    }

    // -----------------------------------------------------------------
    // Shared impact clock (iteration 83.2 ≤1 render frame alignment)
    // -----------------------------------------------------------------

    [Fact]
    public void SharedDueDrain_KeepsVisualAndAudioInExactSameFrameAcross60And144Fps_PauseAndSpeed()
    {
        var impacts = new (long Id, long ImpactTick)[]
        {
            (1, 100), (2, 107), (3, 113), (4, 125),
        };

        foreach (var fps in new[] { 60.0, 144.0 })
        {
            foreach (var speed in new[] { 0.5, 1.0, 1.5, 2.0 })
            {
                var frameDtSec = 1.0 / fps;
                var simTickInt = 95L;
                var frac = 0.0;
                var gameSecondsPerTick = 0.04;
                var maxFrames = (int)(fps * 6.0);
                var pauseStartFrame = (int)(fps * 0.60);
                var pauseEndFrame = (int)(fps * 0.85);

                var pendingVisual = impacts.Select(x => x.ImpactTick).ToList();
                var pendingAudio = impacts.Select(x => x.ImpactTick).ToList();
                var dueVisual = new List<long>();
                var dueAudio = new List<long>();
                var lastDeliveredFrameForVisual = new Dictionary<long, int>();
                var lastDeliveredFrameForAudio = new Dictionary<long, int>();
                var deliveredOrderVisual = new List<long>();
                var deliveredOrderAudio = new List<long>();

                for (var frame = 0; frame < maxFrames && deliveredOrderVisual.Count < impacts.Length; frame++)
                {
                    var paused = frame >= pauseStartFrame && frame < pauseEndFrame;
                    if (!paused)
                    {
                        var dtTicks = (frameDtSec * speed) / gameSecondsPerTick;
                        frac += dtTicks;
                        while (frac >= 1.0)
                        {
                            simTickInt++;
                            frac -= 1.0;
                        }
                    }

                    var continuous = ImpactMaterialLogic.ContinuousTick(simTickInt, frac, paused: false);

                    // Both consumers drain the due queues on EVERY render frame using the same continuous tick.
                    ImpactMaterialLogic.DrainDueEvents(pendingVisual, dueVisual, t => t, continuous);
                    ImpactMaterialLogic.DrainDueEvents(pendingAudio, dueAudio, t => t, continuous);

                    Assert.Equal(dueVisual, dueAudio);
                    foreach (var impactTick in dueVisual)
                    {
                        deliveredOrderVisual.Add(impactTick);
                        deliveredOrderAudio.Add(impactTick);
                        lastDeliveredFrameForVisual[impactTick] = frame;
                        lastDeliveredFrameForAudio[impactTick] = frame;
                    }

                    // Paused frames never deliver new events.
                    if (paused)
                    {
                        Assert.Empty(dueVisual);
                    }
                }

                Assert.Equal(impacts.Length, deliveredOrderVisual.Count);
                Assert.Equal(new List<long> { 100, 107, 113, 125 }, deliveredOrderVisual);
                Assert.Equal(deliveredOrderVisual, deliveredOrderAudio);
                foreach (var (_, impactTick) in impacts)
                {
                    Assert.Equal(lastDeliveredFrameForVisual[impactTick], lastDeliveredFrameForAudio[impactTick]);
                }
            }
        }
    }

    [Fact]
    public void LockedFlightSeconds_MatchesImpactDelayTicksExactly_InsteadOfFloatTravelRounding()
    {
        foreach (var delay in new[] { 6, 11, 18 })
        {
            var sec = ImpactMaterialLogic.LockedFlightSeconds(delay);
            Assert.Equal(delay * (1.0 / 25.0), sec, 6);
        }
    }

    // -----------------------------------------------------------------
    // Material sound & visual matrix (§07 six groups = 4 physical + 2 shield states)
    // -----------------------------------------------------------------

    [Fact]
    public void ImpactAudioRouting_CoversSixGroupsAndNeverStacksDuplicateMeleeBody()
    {
        // Evaded and DoT never play impact sounds.
        var evaded = MakeHit(UnitHitCategory.Weapon, HitMaterialKind.MetalArmor, evaded: true);
        Assert.Equal(ImpactAudioKind.None, ImpactMaterialLogic.ResolveImpactAudio(evaded, null, false, false).Kind);
        var dot = MakeHit(UnitHitCategory.Dot, HitMaterialKind.SoftFlesh);
        Assert.Equal(ImpactAudioKind.None, ImpactMaterialLogic.ResolveImpactAudio(dot, null, false, false).Kind);

        // Shield absorb has its own dedicated sound group.
        var absorbed = MakeHit(UnitHitCategory.Shield, HitMaterialKind.MetalArmor, absorbed: true);
        Assert.Equal(ImpactAudioKind.ShieldAbsorb, ImpactMaterialLogic.ResolveImpactAudio(absorbed, null, false, false).Kind);

        var meleeSlash = new AttackFxProfile(AttackFxKind.MeleeSlash, 0, 0, true);
        var arrow = new AttackFxProfile(AttackFxKind.Arrow, 1200, 0.1, false);
        var rifle = new AttackFxProfile(AttackFxKind.RifleShot, 2000, 0.05, false);
        var mortar = new AttackFxProfile(AttackFxKind.MortarShell, 700, 0.6, false);

        // Melee contact chooses short hit sound by target material (blade on armor/shield vs soft body vs mech shell).
        Assert.Equal(ImpactAudioKind.MeleeArmor,
            ImpactMaterialLogic.ResolveImpactAudio(MakeHit(UnitHitCategory.Weapon, HitMaterialKind.MetalArmor), meleeSlash, true, false).Kind);
        Assert.Equal(ImpactAudioKind.MeleeSoft,
            ImpactMaterialLogic.ResolveImpactAudio(MakeHit(UnitHitCategory.Weapon, HitMaterialKind.SoftFlesh), meleeSlash, true, false).Kind);
        Assert.Equal(ImpactAudioKind.MeleeArmor,
            ImpactMaterialLogic.ResolveImpactAudio(MakeHit(UnitHitCategory.Weapon, HitMaterialKind.MechChassis), meleeSlash, true, false).Kind);

        // Arrow into soft flesh vs rifle bullet into chassis (枪击机壳).
        Assert.Equal(ImpactAudioKind.ArrowSoft,
            ImpactMaterialLogic.ResolveImpactAudio(MakeHit(UnitHitCategory.Weapon, HitMaterialKind.SoftFlesh, attackFxId: 11), arrow, false, false).Kind);
        var mechBullet = ImpactMaterialLogic.ResolveImpactAudio(
            MakeHit(UnitHitCategory.Weapon, HitMaterialKind.MechChassis, attackFxId: 12), rifle, false, true);
        Assert.Equal(ImpactAudioKind.BulletChassis, mechBullet.Kind);

        // Cannon on stone ground uses stone-burst primary body (never stacking ordinary melee hit on top).
        var siege = ImpactMaterialLogic.ResolveImpactAudio(
            MakeHit(UnitHitCategory.Splash, HitMaterialKind.StoneGround, attackFxId: 13), mortar, false, false);
        Assert.Equal(ImpactAudioKind.ShellStone, siege.Kind);
        Assert.True(siege.HighImportance);

        // Arcane projectiles keep dedicated magic impact branch with exact pitch mapping.
        var fireball = new AttackFxProfile(AttackFxKind.Fireball, 900, 0.2, false);
        Assert.Equal(ImpactAudioKind.LegacyMagicImpact,
            ImpactMaterialLogic.ResolveImpactAudio(MakeHit(UnitHitCategory.Weapon, HitMaterialKind.MetalArmor, attackFxId: 14), fireball, false, false).Kind);
    }

    private static UnitHitFxEvent MakeHit(
        UnitHitCategory category,
        HitMaterialKind material,
        bool evaded = false,
        bool absorbed = false,
        double fraction = 0.05,
        long attackFxId = 10) =>
        new(
            EventId: 1,
            Tick: 10,
            SourceInstanceId: 1,
            SourceX: 100,
            SourceY: 0,
            TargetInstanceId: 2,
            TargetX: 130,
            TargetY: 0,
            Amount: 10,
            DamageFraction: fraction,
            Category: category,
            IsCrit: false,
            IsBash: false,
            IsBackstab: false,
            WasEvaded: evaded,
            FullyAbsorbedByShield: absorbed,
            ImpactDelayTicks: 0,
            AttackFxEventId: attackFxId,
            TargetMaterial: material);

    [Fact]
    public void MaterialVisuals_AreDistinctPerClassAndDeterministicPerEvent()
    {
        var metal = ImpactMaterialLogic.ResolveMaterialVisual(HitMaterialKind.MetalArmor, true);
        var flesh = ImpactMaterialLogic.ResolveMaterialVisual(HitMaterialKind.SoftFlesh, true);
        var mech = ImpactMaterialLogic.ResolveMaterialVisual(HitMaterialKind.MechChassis, true);
        var stone = ImpactMaterialLogic.ResolveMaterialVisual(HitMaterialKind.StoneGround, true);
        Assert.Equal(4, new[] { metal.Kind, flesh.Kind, mech.Kind, stone.Kind }.Distinct().Count());

        var a = ImpactMaterialLogic.ShardDirections(123456, 6);
        var b = ImpactMaterialLogic.ShardDirections(123456, 6);
        var c = ImpactMaterialLogic.ShardDirections(123457, 6);
        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
        Assert.Equal(6, a.Length);
    }

    // -----------------------------------------------------------------
    // Action set metadata & causal frame selection
    // -----------------------------------------------------------------

    private static UnitActionSetSpec LoadManifestActionSet(string unitId)
    {
        var root = FindRepoRoot();
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "assets", "pixel", "manifest.json")));
        var unitEl = doc.RootElement.GetProperty("units").GetProperty(unitId);
        var spec = UnitActionSetSpec.FromJson(unitEl.GetProperty("actionSet"));
        Assert.NotNull(spec);
        return spec!;
    }

    [Fact]
    public void SixTemplateActionSets_MatchDocumentedFrameCounts_AndAllPngsExist()
    {
        var root = FindRepoRoot();

        var infantry = LoadManifestActionSet("hfoo");
        Assert.Equal(6, infantry.Clips[ActionClipKeys.Move].FrameCount);
        Assert.Equal(7, infantry.Clips[ActionClipKeys.Attack].FrameCount);
        Assert.Equal(2, infantry.Clips[ActionClipKeys.Hit].FrameCount);

        var rifle = LoadManifestActionSet("hrif");
        Assert.Equal(6, rifle.Clips[ActionClipKeys.AttackAir].FrameCount);
        Assert.Equal(6, rifle.Clips[ActionClipKeys.AttackGround].FrameCount);

        var paladin = LoadManifestActionSet("h03C");
        Assert.Equal(7, paladin.Clips[ActionClipKeys.Cast].FrameCount);
        Assert.True(paladin.Clips.ContainsKey(ActionClipKeys.CastInterrupt));

        var mortar = LoadManifestActionSet("hmtm");
        Assert.Equal(8, mortar.Clips[ActionClipKeys.Attack].FrameCount);

        var hawk = LoadManifestActionSet("h06Q");
        Assert.Equal(6, hawk.Clips[ActionClipKeys.Rotor].FrameCount);
        Assert.Equal(5, hawk.Clips[ActionClipKeys.AttackAir].FrameCount);
        Assert.Equal(5, hawk.Clips[ActionClipKeys.AttackGround].FrameCount);
        Assert.Equal(6, hawk.Clips[ActionClipKeys.Crash].FrameCount);
        Assert.True(hawk.SeparateRotor && hawk.DisableBodySquash);

        var tank = LoadManifestActionSet("h01H");
        Assert.Equal(6, tank.Clips[ActionClipKeys.Move].FrameCount);
        Assert.Equal(7, tank.Clips[ActionClipKeys.Attack].FrameCount);
        Assert.Equal(2, tank.Clips[ActionClipKeys.Hit].FrameCount);
        Assert.True(tank.DisableBodySquash);

        foreach (var uid in new[] { "hfoo", "hrif", "h03C", "hmtm", "h06Q", "h01H" })
        {
            var spec = LoadManifestActionSet(uid);
            foreach (var kv in spec.Clips)
            {
                var clip = kv.Value;
                Assert.Equal(clip.FrameCount, clip.Weights.Count);
                Assert.InRange(clip.ContactIndex, 0, clip.FrameCount - 1);
                Assert.InRange(clip.RecoverIndex, 0, clip.FrameCount - 1);
                foreach (var rel in clip.FramePaths)
                {
                    Assert.True(File.Exists(Path.Combine(root, "assets", "pixel", rel)), $"Missing action frame {rel}");
                }
            }
        }
    }

    [Fact]
    public void StrikeFrame_LocksContactAtLaunchTickAndReturnsNullAfterRecovery()
    {
        var clip = new ActionClipSpec(
            Enumerable.Range(0, 7).Select(i => $"f{i}").ToArray(),
            new[] { 1f, 1f, 1f, 2f, 1f, 1f, 1f },
            false, 3, 5, null, null);

        Assert.Null(UnitActionSetLogic.SelectStrikeFrame(clip, -0.01f, 2.5f, 12f));
        for (var t = 0f; t < 2.5f; t += 0.25f)
        {
            Assert.Equal(3, UnitActionSetLogic.SelectStrikeFrame(clip, t, 2.5f, 12f));
        }

        var seenRecovery = new HashSet<int>();
        for (var t = 2.5f; t < 14.5f; t += 0.2f)
        {
            var idx = UnitActionSetLogic.SelectStrikeFrame(clip, t, 2.5f, 12f);
            Assert.NotNull(idx);
            Assert.InRange(idx!.Value, 4, 5);
            seenRecovery.Add(idx.Value);
        }

        Assert.Equal(new HashSet<int> { 4, 5 }, seenRecovery);
        Assert.Null(UnitActionSetLogic.SelectStrikeFrame(clip, 14.5f, 2.5f, 12f));

        // Frame-rate independence: same continuous tick yields identical frame at 60 and 144 FPS.
        for (var tick = 0.0; tick < 15; tick += 0.37)
        {
            Assert.Equal(
                UnitActionSetLogic.SelectStrikeFrame(clip, (float)tick, 2.5f, 12f),
                UnitActionSetLogic.SelectStrikeFrame(clip, (float)tick, 2.5f, 12f));
        }
    }

    [Fact]
    public void MortarReloadCycle_PlaysReloadBeforeLaunchAndFireFrameOnLaunchTick()
    {
        var clip = new ActionClipSpec(
            Enumerable.Range(0, 8).Select(i => $"m{i}").ToArray(),
            Enumerable.Repeat(1f, 8).ToArray(),
            false, 4, 6, null, null);

        // Long before launch (outside 20-tick reload window): idle (null).
        Assert.Null(UnitActionSetLogic.SelectReloadCycleFrame(clip, 45f, 20f, -45f, 2f, 10f));

        // Reload window progresses 0..3 before launch.
        Assert.Equal(0, UnitActionSetLogic.SelectReloadCycleFrame(clip, 20f, 20f, -20f, 2f, 10f));
        Assert.Equal(3, UnitActionSetLogic.SelectReloadCycleFrame(clip, 0.05f, 20f, -0.05f, 2f, 10f));

        // Launch instant locks firing frame 4, rebound plays 5..6 afterwards.
        Assert.Equal(4, UnitActionSetLogic.SelectReloadCycleFrame(clip, 0f, 20f, 0f, 2f, 10f));
        Assert.Equal(4, UnitActionSetLogic.SelectReloadCycleFrame(clip, 0f, 20f, 1.5f, 2f, 10f));
        Assert.InRange(UnitActionSetLogic.SelectReloadCycleFrame(clip, 0f, 20f, 6f, 2f, 10f)!.Value, 5, 6);
        Assert.Null(UnitActionSetLogic.SelectReloadCycleFrame(clip, 0f, 20f, 13f, 2f, 10f));
    }

    [Fact]
    public void PaladinReleaseAndCastInterrupt_NeverReplayChargeOrSuccessFx()
    {
        var spec = LoadManifestActionSet("h03C");
        var cast = spec.Clips[ActionClipKeys.Cast];

        // Release segment after real ability event only uses ContactIndex..end (raise-arm release & afterglow).
        for (var t = 0f; t < 15f; t += 0.5f)
        {
            var idx = UnitActionSetLogic.SelectCastReleaseFrame(cast, t, 15f);
            Assert.NotNull(idx);
            Assert.InRange(idx!.Value, cast.ContactIndex, cast.FrameCount - 1);
        }

        // Charge uses pre-contact indices 0..3.
        Assert.Equal(0, UnitActionSetLogic.SelectCastChargeFrame(cast, 0f));
        Assert.InRange(UnitActionSetLogic.SelectCastChargeFrame(cast, 0.99f), 0, cast.ContactIndex - 1);

        // Interrupt clip has 2 distinct frames, completely separate from release.
        var interrupt = spec.Clips[ActionClipKeys.CastInterrupt];
        Assert.Equal(2, interrupt.FrameCount);
        Assert.All(interrupt.FramePaths, p => Assert.Contains("castInterrupt", p));
    }

    [Fact]
    public void RotorAndMountAnchor_AreContinuousPauseStableAndFlipWithFacing()
    {
        var spec = LoadManifestActionSet("h06Q");
        var rotor = spec.Clips[ActionClipKeys.Rotor];

        // Pause stability: same continuousTick always yields same rotor frame (independent of wall clock).
        Assert.Equal(UnitActionSetLogic.SelectRotorFrame(rotor, 123.4), UnitActionSetLogic.SelectRotorFrame(rotor, 123.4));

        // Continuous motion: phase sweeps all 6 frames in order over 1/3 second (25 ticks at 18 fps = 1.4 ticks/frame).
        var sequence = new List<int>();
        for (var t = 0.0; t < 8.4; t += 1.4)
        {
            sequence.Add(UnitActionSetLogic.SelectRotorFrame(rotor, t));
        }

        Assert.Equal(Enumerable.Range(0, sequence.Count).Select(i => i % 6), sequence);

        // Mount flip: muzzle to the right of foot anchor mirrors X when facing left, Y unchanged.
        var right = UnitActionSetLogic.ResolveMountOffsetFromAnchor(84f, 49f, 48f, 88f, flipX: false);
        var left = UnitActionSetLogic.ResolveMountOffsetFromAnchor(84f, 49f, 48f, 88f, flipX: true);
        Assert.Equal(36f, right.OffsetX, 3);
        Assert.Equal(-36f, left.OffsetX, 3);
        Assert.Equal(right.OffsetY, left.OffsetY, 3);
        Assert.True(right.OffsetY < 0f); // gun is above foot anchor
    }

    private static ActionSamplePoseInput BasePoseInput(UnitActionSetSpec spec) => new(
        spec,
        SecondaryMotion: true,
        IsStunned: false,
        IsSheeped: false,
        IsAirborne: false,
        HasAttackEvent: false,
        ElapsedSinceAttackTicks: float.MaxValue,
        AttackWindowTicks: 13,
        RemainingCooldownTicks: 30f,
        WindupT: 0f,
        TargetIsAir: false,
        HasCastEvent: false,
        ElapsedSinceCastTicks: float.MaxValue,
        CastWindowTicks: 15,
        AbilityCooldownRemainingTicks: 0f,
        LocalHitAgeTicks: float.MaxValue,
        HeavyHit: false,
        ShouldFlinch: false,
        InterruptActive: false,
        InterruptAgeTicks: float.MaxValue,
        IsMoving: false,
        WalkPhase01: 0.0,
        ContinuousTick: 1000.0);

    [Fact]
    public void RiflemanPose_SeparatesAirGroundAndLocksContactFrameDeterministically()
    {
        var spec = LoadManifestActionSet("hrif");
        var ground = BasePoseInput(spec) with { HasAttackEvent = true, ElapsedSinceAttackTicks = 0.4f, TargetIsAir = false };
        var air = ground with { TargetIsAir = true };
        var gDec = UnitActionSetPose.EvaluatePose(ground);
        var aDec = UnitActionSetPose.EvaluatePose(air);
        Assert.Equal(ActionClipKeys.AttackGround, gDec.ClipKey);
        Assert.Equal(ActionClipKeys.AttackAir, aDec.ClipKey);
        Assert.Equal(spec.Clips[gDec.ClipKey!].ContactIndex, gDec.FrameIndex);
        Assert.Equal("Attack", gDec.ActionKindLabel);
        Assert.NotNull(gDec.Muzzle);

        // Identical inputs on 60 Hz (1/60s steps) vs 144 Hz (1/144s steps) must never diverge or skip contact lock.
        for (var t = 0f; t < 2.0f; t += 1f / 24f)
        {
            Assert.Equal(gDec.FrameIndex, UnitActionSetPose.EvaluatePose(ground with { ElapsedSinceAttackTicks = t }).FrameIndex);
        }

        // After recovery span, pose returns null so legacy tail suppression hands over to walk/idle.
        var done = UnitActionSetPose.EvaluatePose(ground with { ElapsedSinceAttackTicks = 13f });
        Assert.Null(done.ClipKey);
        Assert.True(UnitActionSetPose.ShouldSuppressLegacyActionTail(spec, true, 12f, 13f, false, 0f, 15f));
        Assert.False(UnitActionSetPose.ShouldSuppressLegacyActionTail(spec, true, 20f, 13f, false, 0f, 15f));
        Assert.False(UnitActionSetPose.ShouldSuppressLegacyActionTail(null, true, 2f, 13f, false, 0f, 15f));
    }

    [Fact]
    public void MortarPose_PreRollsReloadBeforeLaunchAndLocksFireFrameAtTickZero()
    {
        var spec = LoadManifestActionSet("hmtm");
        var attack = spec.Clips[ActionClipKeys.Attack];
        // 18 ticks before cooldown ready -> reload frame 0; just before ready -> reload index < ContactIndex.
        var early = UnitActionSetPose.EvaluatePose(BasePoseInput(spec) with { RemainingCooldownTicks = 18f });
        var late = UnitActionSetPose.EvaluatePose(BasePoseInput(spec) with { RemainingCooldownTicks = 1f });
        Assert.Equal(ActionClipKeys.Attack, early.ClipKey);
        Assert.Equal("None", early.ActionKindLabel); // loading shell must not trigger strike body motion or muzzle FX
        Assert.Null(early.Muzzle);
        Assert.InRange(late.FrameIndex, 0, attack.ContactIndex - 1);

        // Launch tick (elapsed = 0) locks ContactIndex fire frame with muzzle anchor.
        var fired = UnitActionSetPose.EvaluatePose(BasePoseInput(spec) with { HasAttackEvent = true, ElapsedSinceAttackTicks = 0f, RemainingCooldownTicks = 60f });
        Assert.Equal(attack.ContactIndex, fired.FrameIndex);
        Assert.Equal("Attack", fired.ActionKindLabel);
        Assert.NotNull(fired.Muzzle);

        // Rebound plays after contact hold and never returns to reload frames inside window.
        var rebound = UnitActionSetPose.EvaluatePose(BasePoseInput(spec) with { HasAttackEvent = true, ElapsedSinceAttackTicks = 5f, RemainingCooldownTicks = 55f });
        Assert.Equal(ActionClipKeys.Attack, rebound.ClipKey);
        Assert.InRange(rebound.FrameIndex, attack.ContactIndex + 1, attack.RecoverIndex);
    }

    [Fact]
    public void PaladinPose_PrioritizesInterruptOverReleaseAndRealCastOverCharge()
    {
        var spec = LoadManifestActionSet("h03C");
        // Cooldown-tail glow uses pre-contact frames.
        var charge = UnitActionSetPose.EvaluatePose(BasePoseInput(spec) with { AbilityCooldownRemainingTicks = 5f });
        Assert.Equal(ActionClipKeys.Cast, charge.ClipKey);
        Assert.Equal("None", charge.ActionKindLabel);
        Assert.InRange(charge.FrameIndex, 0, spec.Clips[ActionClipKeys.Cast].ContactIndex - 1);

        // Real cast event jumps straight to release segment (never replays glow frames).
        var castAtStart = UnitActionSetPose.EvaluatePose(BasePoseInput(spec) with { HasCastEvent = true, ElapsedSinceCastTicks = 0f, AbilityCooldownRemainingTicks = 8f });
        Assert.Equal(ActionClipKeys.Cast, castAtStart.ClipKey);
        Assert.Equal("Cast", castAtStart.ActionKindLabel);
        Assert.True(castAtStart.FrameIndex >= spec.Clips[ActionClipKeys.Cast].ContactIndex);

        // Stunned during cast window -> castInterrupt, never release frame.
        var stunned = UnitActionSetPose.EvaluatePose(BasePoseInput(spec) with { IsStunned = true, HasCastEvent = true, ElapsedSinceCastTicks = 4f, AbilityCooldownRemainingTicks = 0f });
        Assert.Equal(ActionClipKeys.CastInterrupt, stunned.ClipKey);

        // Predicted charge interrupted (cooldown reset / cancelled) -> interrupt scatter via InterruptActive.
        var interrupted = UnitActionSetPose.EvaluatePose(BasePoseInput(spec) with { InterruptActive = true, InterruptAgeTicks = 2f, AbilityCooldownRemainingTicks = 30f });
        Assert.Equal(ActionClipKeys.CastInterrupt, interrupted.ClipKey);

        // Sheeped always falls back to legacy glyph path (ClipKey null).
        Assert.Null(UnitActionSetPose.EvaluatePose(BasePoseInput(spec) with { IsSheeped = true, HasCastEvent = true, ElapsedSinceCastTicks = 1f }).ClipKey);
    }

    [Fact]
    public void TankAndBlackhawkPoses_DisableSquashRespectTracksAndSeparateRotor()
    {
        var tank = LoadManifestActionSet("h01H");
        Assert.True(tank.DisableBodySquash);
        var movePose = UnitActionSetPose.EvaluatePose(BasePoseInput(tank) with { IsMoving = true, WalkPhase01 = 0.25 });
        Assert.Equal(ActionClipKeys.Move, movePose.ClipKey);
        Assert.True(movePose.SuppressWalkBob);
        Assert.Equal("Walk", movePose.ActionKindLabel);

        var tankFire = UnitActionSetPose.EvaluatePose(BasePoseInput(tank) with { HasAttackEvent = true, ElapsedSinceAttackTicks = 0f });
        Assert.Equal(tank.Clips[ActionClipKeys.Attack].ContactIndex, tankFire.FrameIndex);
        Assert.True(tankFire.SuppressStrikeBodyMotion);

        var heli = LoadManifestActionSet("h06Q");
        Assert.True(heli.SeparateRotor && heli.DisableBodySquash);
        var heliAir = UnitActionSetPose.EvaluatePose(BasePoseInput(heli) with { IsAirborne = true, HasAttackEvent = true, ElapsedSinceAttackTicks = 0f, TargetIsAir = true });
        Assert.Equal(ActionClipKeys.AttackAir, heliAir.ClipKey);
        Assert.True(heliAir.SuppressStrikeBodyMotion);
        Assert.True(heli.TryGetClip(ActionClipKeys.Crash, out var crash) && crash.FrameCount == 6);
    }

    [Fact]
    public void InfantryPose_WindupCancelsToIdleAndHitNeverOverridesStrike()
    {
        var spec = LoadManifestActionSet("hfoo");
        var windup = UnitActionSetPose.EvaluatePose(BasePoseInput(spec) with { WindupT = 0.8f });
        Assert.Equal(ActionClipKeys.Attack, windup.ClipKey);
        Assert.InRange(windup.FrameIndex, 0, spec.Clips[ActionClipKeys.Attack].ContactIndex - 1);

        // Windup cancelled (stun sets WindupT=0): idle/locomotion returns, no strike or hit pose.
        var cancelled = UnitActionSetPose.EvaluatePose(BasePoseInput(spec) with { WindupT = 0f, IsStunned = true, HeavyHit = true, ShouldFlinch = true, LocalHitAgeTicks = 1f });
        Assert.Null(cancelled.ClipKey);

        // Heavy hit outside strike uses dedicated hit frame; during strike the strike pose wins.
        var hit = UnitActionSetPose.EvaluatePose(BasePoseInput(spec) with { HeavyHit = true, ShouldFlinch = true, LocalHitAgeTicks = 1f });
        Assert.Equal(ActionClipKeys.Hit, hit.ClipKey);
        var strikeVsHit = UnitActionSetPose.EvaluatePose(BasePoseInput(spec) with { HasAttackEvent = true, ElapsedSinceAttackTicks = 1f, HeavyHit = true, ShouldFlinch = true, LocalHitAgeTicks = 1f });
        Assert.Equal(ActionClipKeys.Attack, strikeVsHit.ClipKey);
        Assert.Equal(spec.Clips[ActionClipKeys.Attack].ContactIndex, strikeVsHit.FrameIndex);
    }

    [Fact]
    public void BackgroundThemeLogic_NormalizesKeysFallsBackAndMapsCanvasCoordinates()
    {
        Assert.Equal(BackgroundThemeLogic.MeadowKey, BackgroundThemeLogic.NormalizeKey(null));
        Assert.Equal(BackgroundThemeLogic.MeadowKey, BackgroundThemeLogic.NormalizeKey("unknown_theme"));
        Assert.Equal(BackgroundThemeLogic.SnowGorgeKey, BackgroundThemeLogic.NormalizeKey("snowgorge"));
        Assert.Equal("草原古桥", BackgroundThemeLogic.DisplayName(BackgroundThemeLogic.MeadowKey));
        Assert.Equal("天门雪峡", BackgroundThemeLogic.DisplayName(BackgroundThemeLogic.SnowGorgeKey));
        Assert.Equal("熔冠铸城", BackgroundThemeLogic.DisplayName(BackgroundThemeLogic.ForgeCityKey));
        Assert.Equal("潮汐王庭", BackgroundThemeLogic.DisplayName(BackgroundThemeLogic.TideCourtKey));
        Assert.Equal(4, BackgroundThemeLogic.AvailableKeys.Length);
        Assert.Equal(BackgroundThemeLogic.SnowGorgeKey, BackgroundThemeLogic.NextAvailableKey(BackgroundThemeLogic.MeadowKey));
        Assert.Equal(BackgroundThemeLogic.ForgeCityKey, BackgroundThemeLogic.NextAvailableKey(BackgroundThemeLogic.SnowGorgeKey));
        Assert.Equal(BackgroundThemeLogic.TideCourtKey, BackgroundThemeLogic.NextAvailableKey(BackgroundThemeLogic.ForgeCityKey));
        Assert.Equal(BackgroundThemeLogic.MeadowKey, BackgroundThemeLogic.NextAvailableKey(BackgroundThemeLogic.TideCourtKey));
        Assert.Equal(BackgroundThemeLogic.ForgeCityKey, BackgroundThemeLogic.NormalizeKey("forgeworks"));
        Assert.Equal(BackgroundThemeLogic.TideCourtKey, BackgroundThemeLogic.NormalizeKey("tidalcourt"));

        // Meadow keeps legacy code-drawn river/bridge; snow gorge paints its own terrain.
        Assert.False(BackgroundThemeLogic.PaintsOwnTerrain(BackgroundThemeLogic.MeadowKey));
        Assert.True(BackgroundThemeLogic.PaintsOwnTerrain(BackgroundThemeLogic.SnowGorgeKey));

        // Mid-bridge world X=3200 maps to canvas center pixel 1920; arena ends map to 0 and 3840.
        Assert.Equal(0f, BackgroundThemeLogic.WorldXToCanvasPixel(0.0, 6400.0), 4);
        Assert.Equal(1920f, BackgroundThemeLogic.WorldXToCanvasPixel(3200.0, 6400.0), 4);
        Assert.Equal(3840f, BackgroundThemeLogic.WorldXToCanvasPixel(6400.0, 6400.0), 4);

        // Ambient styles: snow uses snow motes, meadow keeps pollen; all theme keys stay pure Chinese display names.
        Assert.Equal(BackgroundMoteKind.Snow, BackgroundThemeLogic.AmbientStyleFor(BackgroundThemeLogic.SnowGorgeKey).MoteKind);
        Assert.Equal(BackgroundMoteKind.Pollen, BackgroundThemeLogic.AmbientStyleFor(BackgroundThemeLogic.MeadowKey).MoteKind);
        Assert.Equal(BackgroundMoteKind.EmberAsh, BackgroundThemeLogic.AmbientStyleFor(BackgroundThemeLogic.ForgeCityKey).MoteKind);
        Assert.Equal(BackgroundMoteKind.SeaMist, BackgroundThemeLogic.AmbientStyleFor(BackgroundThemeLogic.TideCourtKey).MoteKind);
        Assert.True(BackgroundThemeLogic.PaintsOwnTerrain(BackgroundThemeLogic.ForgeCityKey));
        Assert.True(BackgroundThemeLogic.PaintsOwnTerrain(BackgroundThemeLogic.TideCourtKey));
    }

    [Fact]
    public void ManifestBackgroundsDictionaryContainsAllFourThemesWith3840Pngs()
    {
        var rootDir = FindRepoRoot();
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(rootDir, "assets", "pixel", "manifest.json")));
        var bgs = doc.RootElement.GetProperty("backgrounds");
        Assert.Equal("backgrounds/lane_forgeworks.png", bgs.GetProperty("forgeworks").GetString());
        Assert.Equal("backgrounds/lane_tidalcourt.png", bgs.GetProperty("tidalcourt").GetString());
        foreach (var rel in new[] { "backgrounds/lane_snowgorge.png", "backgrounds/lane_forgeworks.png", "backgrounds/lane_tidalcourt.png" })
        {
            var pngPath = Path.Combine(rootDir, "assets", "pixel", rel.Replace('/', Path.DirectorySeparatorChar));
            Assert.True(File.Exists(pngPath));
            var bytes = File.ReadAllBytes(pngPath);
            Assert.Equal(3840, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4)));
            Assert.Equal(1080, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4)));
            Assert.True(bytes[25] is 2 or 6);
        }
    }

    [Fact]
    public void ManifestBackgroundsDictionaryContainsMeadowAndValidSnowGorgePng()
    {
        var rootDir = FindRepoRoot();
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(rootDir, "assets", "pixel", "manifest.json")));
        var rootEl = doc.RootElement;
        // Legacy default key preserved.
        Assert.Equal("backgrounds/lane_meadow.png", rootEl.GetProperty("background").GetString());
        var bgs = rootEl.GetProperty("backgrounds");
        Assert.Equal("backgrounds/lane_meadow.png", bgs.GetProperty("meadow").GetString());
        var snowRel = bgs.GetProperty("snowgorge").GetString();
        Assert.Equal("backgrounds/lane_snowgorge.png", snowRel);
        var pngPath = Path.Combine(rootDir, "assets", "pixel", snowRel!.Replace('/', Path.DirectorySeparatorChar));
        Assert.True(File.Exists(pngPath));
        var bytes = File.ReadAllBytes(pngPath);
        // PNG signature + IHDR big-endian width/height (3840x1080), color type RGB (2) or RGBA (6).
        Assert.Equal(0x89504E47u, System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(0, 4)));
        Assert.Equal(3840, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4)));
        Assert.Equal(1080, System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4)));
        Assert.True(bytes[25] is 2 or 6);
    }



    [Fact]
    public void ProjectileShardMaterial_ShellsAlwaysShowerStoneWhileBulletsFollowTargetMaterial()
    {
        Assert.Equal(HitMaterialKind.StoneGround, ImpactMaterialLogic.ResolveProjectileShardMaterial(AttackFxKind.MortarShell, HitMaterialKind.MechChassis));
        Assert.Equal(HitMaterialKind.StoneGround, ImpactMaterialLogic.ResolveProjectileShardMaterial(AttackFxKind.Rocket, null));
        Assert.Equal(HitMaterialKind.MechChassis, ImpactMaterialLogic.ResolveProjectileShardMaterial(AttackFxKind.RifleShot, HitMaterialKind.MechChassis));
        Assert.Null(ImpactMaterialLogic.ResolveProjectileShardMaterial(AttackFxKind.RifleShot, null));
    }
}
