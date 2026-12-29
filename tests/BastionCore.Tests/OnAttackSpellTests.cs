using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using static BastionDuel.Core.Tests.SimHarness;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Task 4: AIsb on-attack spells — A0C8 fire breath (h013) and A01B chain
/// lightning (h016). Every fixture that needs modified parameters uses a
/// temporary copy of data/; generated data and WithSlice ability rules are
/// never touched. RNG assertions reconstruct the explicit DeterministicRng
/// stream to lock the exact number and order of draws per landed attack.
/// </summary>
public class OnAttackSpellTests
{


    private static TempDataCopy NewWorkspace()
    {
        var workspace = new TempDataCopy();
        workspace.ClearPresetMoveSpeedOverrides();
        return workspace;
    }

    // DataValidation requires MoveSpeed > 0. 1e-12 * 0.04 is far below the
    // double ULP at x=1650, so these victims stay at their spawn X exactly.
    private const double StationarySpeed = 1e-12;

    private sealed record Duel(
        BattleSimulation Sim,
        UnitState Caster,
        UnitState Primary,
        UnitState? Bystander,
        int GoldBeforeAttack,
        int LumberBeforeAttack);

    private sealed record Volley(
        BattleSimulation Sim,
        UnitState Caster,
        UnitState[] Enemies,
        int GoldBeforeAttack,
        int LumberBeforeAttack);

    [Fact]
    public void RealPreset_DeclaresExpectedOnAttackRules()
    {
        var data = TestData.Load();

        var breath = Assert.Single(data.GetUnit("h013").Abilities.OnAttackSpells);
        Assert.Equal("A0C8", breath.AbilityId);
        Assert.Equal("AIsb", breath.Code);
        Assert.Equal(25.0, breath.ChancePercent);
        Assert.Equal("A0C9", breath.TriggeredAbilityId);
        Assert.Equal("ANbf", breath.TriggeredCode);
        Assert.Equal("attack_target", breath.TargetMode);
        Assert.Equal(70.0, breath.Damage);
        Assert.Null(breath.MaxTargets);
        Assert.Contains("ground", breath.Targets);
        Assert.Contains("air", breath.Targets);
        // The weapon is magic, not a normal melee attack, and still carries A0C8.
        Assert.Equal(AttackType.Magic, data.GetUnit("h013").PrimaryAttack.Type);

        var chain = Assert.Single(data.GetUnit("h016").Abilities.OnAttackSpells);
        Assert.Equal("A01B", chain.AbilityId);
        Assert.Equal("AIsb", chain.Code);
        Assert.Equal(10.0, chain.ChancePercent);
        Assert.Equal("A05X", chain.TriggeredAbilityId);
        Assert.Equal("AOcl", chain.TriggeredCode);
        Assert.Equal(150.0, chain.Damage);
        Assert.Equal(5, chain.MaxTargets);
        Assert.Equal(0.25, chain.DamageReductionPerJump);
        Assert.Equal(500.0, chain.Area);
        Assert.Contains("air", chain.Targets);
        Assert.Contains("ground", chain.Targets);
        Assert.Equal(AttackType.Magic, data.GetUnit("h016").PrimaryAttack.Type);
    }

    [Fact]
    public void FireBreath_ProcsAt25PercentForSingleTarget70()
    {
        var data = TestData.Load();
        var rule = Assert.Single(data.GetUnit("h013").Abilities.OnAttackSpells);
        Assert.Equal(25.0, rule.ChancePercent);
        Assert.Equal(70.0, rule.Damage);
        // DataB (25) is already a percent: the inclusive 1..100 roll succeeds on 25, not on 26.
        Assert.True(AbilityRules.RollSucceeds(25, 25.0));
        Assert.False(AbilityRules.RollSucceeds(26, 25.0));

        // Zero-damage weapons still consume one dice draw; the A0C8 roll is the
        // second draw of the first landed attack. Seed 62: (63, 25) -> exactly 25.
        var proc = RunBreathDuel(seed: 62);
        Assert.Equal(5000.0 - 70.0, proc.Primary.Hp, precision: 9);
        Assert.NotNull(proc.Bystander);
        Assert.Equal(5000.0, proc.Bystander!.Hp, precision: 9);
        Assert.Equal(proc.Caster.MaxHp, proc.Caster.Hp, precision: 12);
        Assert.Equal(35, proc.Caster.AttackCooldownTicksRemaining); // normal 1.4s weapon cooldown
        Assert.Equal(RngStateAfter(62, 2), proc.Sim.RngState);
        Assert.Empty(proc.Sim.Projectiles);
        Assert.Empty(proc.Sim.GetStatuses(proc.Primary.InstanceId)); // instant only: no burn
        Assert.Empty(proc.Sim.GetStatuses(proc.Bystander.InstanceId));
        // Casting the orb costs no resources (no mana system in the MVP; no gold/lumber either).
        Assert.Equal(proc.GoldBeforeAttack, proc.Sim.Player.Gold);
        Assert.Equal(proc.LumberBeforeAttack, proc.Sim.Player.Lumber);

        // Seed 147: (97, 26) -> 26 misses the inclusive 25% boundary.
        var miss = RunBreathDuel(seed: 147);
        Assert.Equal(5000.0, miss.Primary.Hp, precision: 9);
        Assert.Equal(5000.0, miss.Bystander!.Hp, precision: 9);
        Assert.Equal(35, miss.Caster.AttackCooldownTicksRemaining);
        Assert.Equal(RngStateAfter(147, 2), miss.Sim.RngState);
    }

    [Fact]
    public void FireBreath_ChanceBoundaries_UseTemporaryDataCopyWithLegalPercents()
    {
        // Minimum legal AIsb DataB = 1: only an exact roll of 1 triggers.
        var oneProc = RunBreathDuel(
            seed: 0,
            abilities => SetAbilityDataB(abilities, "A0C8", 1.0));
        Assert.Equal(1.0, Assert.Single(oneProc.Caster.Definition.Abilities.OnAttackSpells).ChancePercent);
        Assert.Equal(5000.0 - 70.0, oneProc.Primary.Hp, precision: 9);
        Assert.Equal(RngStateAfter(0, 2), oneProc.Sim.RngState);

        var oneMiss = RunBreathDuel(
            seed: 55,
            abilities => SetAbilityDataB(abilities, "A0C8", 1.0));
        Assert.Equal(5000.0, oneMiss.Primary.Hp, precision: 9);
        Assert.Equal(RngStateAfter(55, 2), oneMiss.Sim.RngState);

        // Maximum legal percent = 100: even the roll of 100 always triggers.
        var always = RunBreathDuel(
            seed: 104,
            abilities => SetAbilityDataB(abilities, "A0C8", 100.0));
        Assert.Equal(100.0, Assert.Single(always.Caster.Definition.Abilities.OnAttackSpells).ChancePercent);
        Assert.Equal(5000.0 - 70.0, always.Primary.Hp, precision: 9);
        Assert.Equal(5000.0, always.Bystander!.Hp, precision: 9);
        Assert.Equal(RngStateAfter(104, 2), always.Sim.RngState);
    }

    [Fact]
    public void ChainLightning_UsesTenPercentAndFiveTargetFalloff()
    {
        var data = TestData.Load();
        var rule = Assert.Single(data.GetUnit("h016").Abilities.OnAttackSpells);
        Assert.Equal(10.0, rule.ChancePercent);
        Assert.Equal(150.0, rule.Damage);
        Assert.Equal(5, rule.MaxTargets);
        Assert.Equal(0.25, rule.DamageReductionPerJump);
        Assert.Equal(500.0, rule.Area);
        Assert.True(AbilityRules.RollSucceeds(10, 10.0));
        Assert.False(AbilityRules.RollSucceeds(11, 10.0));

        // Real 10%: seed 48 -> draws (68, 10): the inclusive boundary value 10 procs.
        var proc = RunChainDuel(seed: 48);
        Assert.Equal(5000.0 - 150.0, proc.Primary.Hp, precision: 9);
        Assert.Equal(50, proc.Caster.AttackCooldownTicksRemaining); // normal 2.0s weapon cooldown
        Assert.Equal(RngStateAfter(48, 2), proc.Sim.RngState);
        Assert.Equal(proc.GoldBeforeAttack, proc.Sim.Player.Gold);
        Assert.Equal(proc.LumberBeforeAttack, proc.Sim.Player.Lumber);
        Assert.Empty(proc.Sim.GetStatuses(proc.Primary.InstanceId));
        Assert.Empty(proc.Sim.Projectiles); // no new projectile: jump chain is instantaneous

        // Seed 108 -> draws (89, 11): 11 misses the real 10% boundary.
        var miss = RunChainDuel(seed: 108);
        Assert.Equal(5000.0, miss.Primary.Hp, precision: 9);
        Assert.Equal(50, miss.Caster.AttackCooldownTicksRemaining);
        Assert.Equal(RngStateAfter(108, 2), miss.Sim.RngState);

        // Forced 100% fixture: twelve air targets on the single route (three
        // spawn waves of four labs); the first attack must hit exactly five
        // with 150 x 0.75^n and no repeats. All units stop at X=2610 with rows
        // cycling 548/574/522, so id1,id4,7,10 share the caster row (y=548);
        // the chain visits them at distance 0, then takes id2 (26 away) fifth.
        var volley = RunChainVolley(seed: 7);
        Assert.Equal(12, volley.Enemies.Length);
        Assert.All(volley.Enemies, unit => Assert.Equal("air", unit.Definition.TargetType));
        Assert.Equal(
            Enumerable.Range(1, 12).Select(id => (long)id).ToArray(),
            volley.Enemies.Select(unit => unit.InstanceId).ToArray());
        Assert.Equal(
            new[] { 150.0, 112.5, 84.375, 63.28125, 47.4609375 },
            new[]
            {
                5000.0 - volley.Enemies[0].Hp,
                5000.0 - volley.Enemies[3].Hp,
                5000.0 - volley.Enemies[6].Hp,
                5000.0 - volley.Enemies[9].Hp,
                5000.0 - volley.Enemies[1].Hp,
            });
        // The remaining seven legal targets are untouched.
        foreach (var index in new[] { 2, 4, 5, 7, 8, 10, 11 })
        {
            Assert.Equal(5000.0, volley.Enemies[index].Hp, precision: 9);
        }
        Assert.Equal(volley.Caster.MaxHp, volley.Caster.Hp, precision: 12);
        Assert.Equal(50, volley.Caster.AttackCooldownTicksRemaining);
        Assert.Equal(RngStateAfter(7, 2), volley.Sim.RngState);
        Assert.Equal(volley.GoldBeforeAttack, volley.Sim.Player.Gold);
        Assert.Equal(volley.LumberBeforeAttack, volley.Sim.Player.Lumber);
    }

    [Fact]
    public void ChainLightning_ChanceBoundaries_UseTemporaryDataCopyWithLegalPercents()
    {
        // Minimum legal AIsb DataB = 1: roll 1 triggers, roll 2 does not.
        var oneProc = RunChainDuel(
            seed: 0,
            abilities => SetAbilityDataB(abilities, "A01B", 1.0));
        Assert.Equal(1.0, Assert.Single(oneProc.Caster.Definition.Abilities.OnAttackSpells).ChancePercent);
        Assert.Equal(5000.0 - 150.0, oneProc.Primary.Hp, precision: 9);
        Assert.Equal(RngStateAfter(0, 2), oneProc.Sim.RngState);

        var oneMiss = RunChainDuel(
            seed: 55,
            abilities => SetAbilityDataB(abilities, "A01B", 1.0));
        Assert.Equal(5000.0, oneMiss.Primary.Hp, precision: 9);
        Assert.Equal(RngStateAfter(55, 2), oneMiss.Sim.RngState);

        // Maximum legal percent = 100: even the roll of 100 triggers.
        var always = RunChainDuel(
            seed: 104,
            abilities => SetAbilityDataB(abilities, "A01B", 100.0));
        Assert.Equal(100.0, Assert.Single(always.Caster.Definition.Abilities.OnAttackSpells).ChancePercent);
        Assert.Equal(5000.0 - 150.0, always.Primary.Hp, precision: 9);
        Assert.Equal(RngStateAfter(104, 2), always.Sim.RngState);
    }

    [Fact]
    public void Chain_HitsEachEligibleTargetOnceAndSkipsFriendlyCaster()
    {
        using var workspace = NewWorkspace();
        workspace.EditAbilities(abilities =>
        {
            DisablePassive(abilities, "A05K");
            RemoveFromAbility(abilities, "A0B9", "hfoo");
            SetAbilityDataB(abilities, "A01B", 100.0);
        });
        workspace.EditUnits(units =>
        {
            ZeroWeaponDamage(FindUnit(units, "h016"));
            var caster = FindUnit(units, "h016");
            caster["hp"] = 100000;
            caster["hp_regen"] = 0.0;
            MakeStationaryTarget(FindUnit(units, "hfoo"), hp: 5000);
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 5, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);

        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
        var targets = sim.Units.Where(unit => unit.Definition.Id == "hfoo")
            .OrderBy(unit => unit.InstanceId).ToArray();
        Assert.Equal(2, targets.Length);
        var primary = targets[0];
        var secondary = targets[1];
        // Both footmen stand 26 apart on the single route.
        Assert.Equal(26.0, Distance(primary, secondary), precision: 9);

        StepUntil(sim, () => caster.AttackCooldownTicksRemaining > 0, 750);

        // Primary takes 150; the chain jumps once to the only other legal
        // target for 112.5, then stops: no duplicate bounce back onto the
        // already-hit primary and no hit on the friendly caster.
        Assert.Equal(5000.0 - 150.0, primary.Hp, precision: 9);
        Assert.Equal(5000.0 - 112.5, secondary.Hp, precision: 9);
        Assert.Equal(100000.0, caster.Hp, precision: 12);
        Assert.True(primary.IsAlive);
        Assert.Equal(50, caster.AttackCooldownTicksRemaining);
        Assert.Equal(0, sim.Player.Kills);
        Assert.Equal(0, sim.Player.UnitsLost);

        // On the next attack each target is hit once again (not more).
        var primaryAfterFirst = primary.Hp;
        var secondaryAfterFirst = secondary.Hp;
        StepUntil(sim, () => primary.Hp < primaryAfterFirst, 200);
        Assert.Equal(primaryAfterFirst - 150.0, primary.Hp, precision: 9);
        Assert.Equal(secondaryAfterFirst - 112.5, secondary.Hp, precision: 9);
        Assert.Equal(100000.0, caster.Hp, precision: 12);
    }

    [Fact]
    public void BashAndChain_RollIndependently()
    {
        // Draw order per landed attack: damage die, A05K (15%), A01B (10%).
        var cases = new[]
        {
            (Seed: 43UL, Bash: true, Chain: true),   // draws (61, 4, 8)
            (Seed: 0UL, Bash: true, Chain: false),   // draws (36, 1, 80)
            (Seed: 8UL, Bash: false, Chain: true),   // draws (23, 18, 6)
            (Seed: 1UL, Bash: false, Chain: false),  // draws (66, 20, 91)
        };
        var data = TestData.Load();
        var bashBonus = 25.0 * data.GetDamageMultiplier(AttackType.Magic, ArmorType.Small) *
            ArmorFormula.DamageFactor(0);
        Assert.Equal(25.0, bashBonus, precision: 9);

        foreach (var item in cases)
        {
            var duel = RunBashAndChainDuel(item.Seed);
            var expectedHp = 5000.0 - (item.Bash ? bashBonus : 0.0) - (item.Chain ? 150.0 : 0.0);
            Assert.Equal(expectedHp, duel.Primary.Hp, precision: 9);
            var statuses = duel.Sim.GetStatuses(duel.Primary.InstanceId);
            if (item.Bash)
            {
                var stun = Assert.Single(statuses);
                Assert.Equal(CombatStatusKind.Stun, stun.Kind);
                Assert.Equal("A05K", stun.AbilityId);
                Assert.Equal(50, stun.TotalTicks);
            }
            else
            {
                Assert.Empty(statuses);
            }

            Assert.Equal(50, duel.Caster.AttackCooldownTicksRemaining);
            // Three draws exactly: damage die + bash roll + chain roll (bash must
            // be rolled before the on-attack spell, independently of its result).
            Assert.Equal(RngStateAfter(item.Seed, 3), duel.Sim.RngState);
        }
    }

    [Fact]
    public void CritAndChain_RollIndependently()
    {
        // Draw order per landed attack: damage die, A02L crit (10%), A01B (10%).
        // Fixture-only: attach the real A02L AOcr passive to h016 and disable A05K.
        var cases = new[]
        {
            (Seed: 43UL, Crit: true, Chain: true),   // draws (61, 4, 8)
            (Seed: 0UL, Crit: true, Chain: false),   // draws (36, 1, 80)
            (Seed: 8UL, Crit: false, Chain: true),   // draws (23, 18, 6)
            (Seed: 1UL, Crit: false, Chain: false),  // draws (66, 20, 91)
        };

        foreach (var item in cases)
        {
            var duel = RunCritAndChainDuel(item.Seed);
            var weaponDamage = item.Crit ? 100.0 * 1.5 : 100.0; // fixed 100 base, magic vs small x1.0, armor 0
            var expectedHp = 5000.0 - weaponDamage - (item.Chain ? 150.0 : 0.0);
            Assert.Equal(expectedHp, duel.Primary.Hp, precision: 9);
            Assert.Empty(duel.Sim.GetStatuses(duel.Primary.InstanceId));
            Assert.Equal(50, duel.Caster.AttackCooldownTicksRemaining);
            Assert.Equal(RngStateAfter(item.Seed, 3), duel.Sim.RngState);
        }
    }

    [Fact]
    public void OnAttackSpells_IndependentOrbs_CanTriggerOnSameAttack()
    {
        // Fixture-only: attach the real A01B orb to h013, so it owns both AIsb
        // rules. Canonical order is [A01B, A0C8]; draws are die, chain (10%), breath (25%).
        var cases = new[]
        {
            (Seed: 0UL, Chain: true, Breath: false),   // draws (36, 1, 80)
            (Seed: 8UL, Chain: false, Breath: true),   // draws (23, 18, 6)
            (Seed: 43UL, Chain: true, Breath: true),   // draws (61, 4, 8)
            (Seed: 1UL, Chain: false, Breath: false),  // draws (66, 20, 91)
        };

        foreach (var item in cases)
        {
            var duel = RunDoubleOrbDuel(item.Seed);
            var expectedPrimary = 5000.0 - (item.Chain ? 150.0 : 0.0) - (item.Breath ? 70.0 : 0.0);
            var expectedSecondary = 5000.0 - (item.Chain ? 112.5 : 0.0);
            Assert.Equal(expectedPrimary, duel.Primary.Hp, precision: 9);
            Assert.Equal(expectedSecondary, duel.Bystander!.Hp, precision: 9);
            Assert.Equal(duel.Caster.MaxHp, duel.Caster.Hp, precision: 12);
            Assert.Equal(35, duel.Caster.AttackCooldownTicksRemaining);
            Assert.Equal(RngStateAfter(item.Seed, 3), duel.Sim.RngState);
            Assert.Equal(duel.GoldBeforeAttack, duel.Sim.Player.Gold);
            Assert.Equal(duel.LumberBeforeAttack, duel.Sim.Player.Lumber);
        }
    }

    [Fact]
    public void EarlierOrbKill_FizzlesLaterOrb_WithoutRetargetOrDoubleCredit()
    {
        // Seed 43 rolls both orbs: chain (draw 2 = 4) then breath (draw 3 = 8).
        // Lower the primary to 100 HP first; the first orb (chain, 150) kills it.
        var duel = RunDoubleOrbDuel(seed: 43, primaryDamageBeforeAttack: 4900.0);
        var primary = duel.Primary;
        var bystander = duel.Bystander!;
        Assert.False(primary.IsAlive);
        Assert.Equal(0.0, primary.Hp, precision: 12);
        Assert.DoesNotContain(duel.Sim.Units, unit => ReferenceEquals(unit, primary));

        // The chain still jumped to the second target at 112.5 before stopping.
        Assert.Equal(5000.0 - 112.5, bystander.Hp, precision: 9);
        Assert.True(bystander.IsAlive);
        // The later breath rolled (RNG advanced) but did not retarget or add 70.
        Assert.Equal(RngStateAfter(43, 3), duel.Sim.RngState);
        Assert.Equal(35, duel.Caster.AttackCooldownTicksRemaining);

        // Kill attribution stays with the attacking faction, exactly once.
        Assert.Equal(1, duel.Sim.Player.Kills);
        Assert.Equal(primary.Definition.BountyGold, duel.Sim.Player.BountyGoldEarned);
        Assert.Equal(1, duel.Sim.Enemy.UnitsLost);
        Assert.Equal(duel.GoldBeforeAttack + primary.Definition.BountyGold, duel.Sim.Player.Gold);
    }

    [Fact]
    public void PrimaryKilledByWeapon_OnAttackSpellsFizzleWithoutRetargetOrDoubleCredit()
    {
        // Breath: h013's lethal magic weapon kills the primary; the forced A0C8
        // roll still consumes its draw but the dead target is not hit again and
        // the second same-lane enemy is not chosen as a replacement.
        using (var workspace = NewWorkspace())
        {
            workspace.EditAbilities(abilities =>
            {
                IsolatePhoenix(abilities);
                RemoveFromAbility(abilities, "A0B9", "hfoo");
                SetAbilityDataB(abilities, "A0C8", 100.0);
            });
            workspace.EditUnits(units =>
            {
                SetFixedWeaponDamage(FindUnit(units, "h013"), 1000);
                MakeStationaryTarget(FindUnit(units, "hfoo"), hp: 100);
            });
            var data = GameDataLoader.LoadFromDirectory(workspace.Path);
            var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 33, enableAi: false);
            Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
            StepTicks(sim, 25);
            var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
            var targets = sim.Units.Where(unit => unit.Definition.Id == "hfoo")
                .OrderBy(unit => unit.InstanceId).ToArray();
            Assert.Equal(2, targets.Length);
            var goldBefore = sim.Player.Gold;
            var lumberBefore = sim.Player.Lumber;
            StepUntil(sim, () => caster.AttackCooldownTicksRemaining > 0, 750);

            Assert.False(targets[0].IsAlive);
            Assert.Equal(0.0, targets[0].Hp, precision: 12);
            Assert.DoesNotContain(sim.Units, unit => ReferenceEquals(unit, targets[0]));
            Assert.True(targets[1].IsAlive);
            Assert.Equal(100.0, targets[1].Hp, precision: 9);
            Assert.Equal(1, sim.Player.Kills);
            Assert.Equal(targets[0].Definition.BountyGold, sim.Player.BountyGoldEarned);
            Assert.Equal(1, sim.Enemy.UnitsLost);
            Assert.Equal(goldBefore + targets[0].Definition.BountyGold, sim.Player.Gold);
            Assert.Equal(lumberBefore, sim.Player.Lumber);
            Assert.Equal(35, caster.AttackCooldownTicksRemaining);
            // One damage-dice draw + the A0C8 proc roll, even though it fizzled.
            Assert.Equal(RngStateAfter(33, 2), sim.RngState);
        }

        // Chain: same boundary for h016's A01B; no bounce to the surviving
        // same-lane target within 500 and no double kill credit.
        using (var workspace = NewWorkspace())
        {
            workspace.EditAbilities(abilities =>
            {
                DisablePassive(abilities, "A05K");
                RemoveFromAbility(abilities, "A0B9", "hfoo");
                SetAbilityDataB(abilities, "A01B", 100.0);
            });
            workspace.EditUnits(units =>
            {
                var caster = FindUnit(units, "h016");
                SetFixedWeaponDamage(caster, 1000);
                caster["hp"] = 100000;
                caster["hp_regen"] = 0.0;
                MakeStationaryTarget(FindUnit(units, "hfoo"), hp: 100);
            });
            var data = GameDataLoader.LoadFromDirectory(workspace.Path);
            var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 33, enableAi: false);
            Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _));
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
            StepTicks(sim, 25);
            var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
            var targets = sim.Units.Where(unit => unit.Definition.Id == "hfoo")
                .OrderBy(unit => unit.InstanceId).ToArray();
            Assert.Equal(2, targets.Length);
            var goldBefore = sim.Player.Gold;
            var lumberBefore = sim.Player.Lumber;
            StepUntil(sim, () => caster.AttackCooldownTicksRemaining > 0, 600);

            Assert.False(targets[0].IsAlive);
            Assert.Equal(0.0, targets[0].Hp, precision: 12);
            Assert.True(targets[1].IsAlive);
            Assert.Equal(100.0, targets[1].Hp, precision: 9);
            Assert.True(Distance(targets[0], targets[1]) <= 500.0);
            Assert.Equal(1, sim.Player.Kills);
            Assert.Equal(targets[0].Definition.BountyGold, sim.Player.BountyGoldEarned);
            Assert.Equal(1, sim.Enemy.UnitsLost);
            Assert.Equal(goldBefore + targets[0].Definition.BountyGold, sim.Player.Gold);
            Assert.Equal(lumberBefore, sim.Player.Lumber);
            Assert.Equal(50, caster.AttackCooldownTicksRemaining);
            Assert.Equal(RngStateAfter(33, 2), sim.RngState);
        }
    }

    [Fact]
    public void EvadedWeaponAttack_DoesNotRollOnAttackSpells()
    {
        using var workspace = NewWorkspace();
        workspace.EditAbilities(abilities =>
        {
            IsolatePhoenix(abilities);
            SetAbilityDataB(abilities, "A0C8", 100.0);
            // A00U is AEev h03A's 15% evasion stored as a ratio; force 100%.
            FindAbility(abilities, "A00U")["levels"]![0]!["data"]!["A"] = 1.0;
        });
        workspace.EditUnits(units =>
        {
            ZeroWeaponDamage(FindUnit(units, "h013"));
            var guardian = FindUnit(units, "h03A");
            guardian["hp"] = 5000;
            guardian["hp_regen"] = 0.0;
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 21, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _)); // top h013
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _)); // source for h039
        StepTicks(sim, 25);
        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
        var footman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        sim.ApplySpellDamage(caster, footman, 100000); // clear the spawned footman
        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
        StepTicks(sim, 25);
        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h03A");
        Assert.True(guardian.IsAlive);

        StepUntil(sim, () => caster.AttackCooldownTicksRemaining > 0, 500);

        // The 100% evasion roll returned early: A0C8 never rolled nor dealt
        // spell damage (which would bypass evasion for 70 x A03G's 0.5 = 35).
        Assert.Equal(5000.0, guardian.Hp, precision: 9);
        Assert.Equal(caster.MaxHp, caster.Hp, precision: 12);
        Assert.Empty(sim.GetStatuses(guardian.InstanceId));
        Assert.Equal(35, caster.AttackCooldownTicksRemaining);
        // Exactly one draw for the evasion roll; no second draw for A0C8.
        Assert.Equal(RngStateAfter(21, 1), sim.RngState);
    }

    [Fact]
    public void EvadedAttack_DoesNotRollCritBashOrOnAttackSpells()
    {
        using var workspace = NewWorkspace();
        workspace.EditAbilities(abilities =>
        {
            // 100% AEev on the h03A defender.
            FindAbility(abilities, "A00U")["levels"]![0]!["data"]!["A"] = 1.0;
            // Attach the real A02L AOcr to h016 so the same attacker owns
            // AOcr, its native A05K AHbh and A01B AIsb; force every roll to 100%.
            FindAbility(abilities, "A02L")["referenced_by_units"]!.AsArray().Add("h016");
            FindAbility(abilities, "A02L")["levels"]![0]!["data"]!["A"] = 100.0;
            FindAbility(abilities, "A05K")["levels"]![0]!["data"]!["A"] = 100.0;
            SetAbilityDataB(abilities, "A01B", 100.0);
        });
        workspace.EditUnits(units =>
        {
            var caster = FindUnit(units, "h016");
            SetFixedWeaponDamage(caster, 100);
            caster["hp"] = 100000;
            caster["hp_regen"] = 0.0;
            MakeStationaryTarget(FindUnit(units, "h03A"), hp: 5000);
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var attacker = data.GetUnit("h016");
        Assert.Contains(attacker.Passives, passive => passive.AbilityId == "A02L" && passive.ChancePercent == 100.0);
        Assert.Contains(attacker.Passives, passive => passive.AbilityId == "A05K" && passive.ChancePercent == 100.0);
        Assert.Equal(
            100.0,
            Assert.Single(attacker.Abilities.OnAttackSpells, spell => spell.AbilityId == "A01B").ChancePercent);
        Assert.Equal(
            1.0,
            Assert.Single(data.GetUnit("h03A").Abilities.Evasions, evasion => evasion.AbilityId == "A00U").EvasionChance,
            precision: 12);

        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 5, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _)); // top h016
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _)); // top hfoo -> later h03A
        StepTicks(sim, 25);
        var casterUnit = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
        var footman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        sim.ApplySpellDamage(casterUnit, footman, 100000);
        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
        StepTicks(sim, 25);
        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h03A" && unit.IsAlive);
        StepUntil(sim, () => casterUnit.AttackCooldownTicksRemaining > 0, 600);

        // The single AEev selection draw returned true and exited before the
        // damage die and before the 100%-forced AOcr, AHbh and A01B rolls. Any
        // of those rolls would also have been visible (crit x1.5, bash bonus +
        // stun, or chain lightning damage), yet the defender is untouched.
        Assert.Equal(5000.0, guardian.Hp, precision: 9);
        Assert.Empty(sim.GetStatuses(guardian.InstanceId));
        Assert.Equal(casterUnit.MaxHp, casterUnit.Hp, precision: 12);
        Assert.True(casterUnit.AttackCooldownTicksRemaining > 0);
        Assert.Equal(RngStateAfter(5, 1), sim.RngState);
    }

    [Fact]
    public void ReflectedRangedPierceAttack_DoesNotRollCritOrOnAttackSpells()
    {
        using var workspace = NewWorkspace();
        workspace.EditAbilities(abilities =>
        {
            // Fixture-only: attach the real A0C8 fire breath to the hrif
            // rifleman's ranged pierce attack, forced to 100%.
            SetAbilityDataB(abilities, "A0C8", 100.0);
            FindAbility(abilities, "A0C8")["referenced_by_units"]!.AsArray().Add("hrif");
            // h03A's Adef always reflects ranged pierce; its AEev is 0% but
            // still consumes its one selection draw (inclusive 1..100 roll).
            FindAbility(abilities, "A03G")["levels"]![0]!["data"]!["F"] = 100.0;
            FindAbility(abilities, "A00U")["levels"]![0]!["data"]!["A"] = 0.0;
            // 100% AOcr if the attack ever reaches the passive roll pass.
            FindAbility(abilities, "A02L")["levels"]![0]!["data"]!["A"] = 100.0;
            FindAbility(abilities, "A02L")["levels"]![0]!["data"]!["B"] = 1.5;
        });
        workspace.EditUnits(units =>
        {
            var rifleman = FindUnit(units, "hrif");
            SetFixedWeaponDamage(rifleman, 100);
            rifleman["hp_regen"] = 0.0;
            MakeStationaryTarget(FindUnit(units, "h03A"), hp: 5000);
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var attacker = data.GetUnit("hrif");
        Assert.Contains(
            attacker.Abilities.OnAttackSpells,
            spell => spell.AbilityId == "A0C8" && spell.ChancePercent == 100.0);
        Assert.Contains(attacker.Passives, passive => passive.AbilityId == "A02L" && passive.ChancePercent == 100.0);
        Assert.Equal(
            100.0,
            data.GetUnit("h03A").Abilities.Defense!.RangedPierceReflectChancePercent);

        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 7, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h003", out _)); // top hrif
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _)); // top hfoo -> later h03A
        StepTicks(sim, 25);
        var rifle = Assert.Single(sim.Units, unit => unit.Definition.Id == "hrif");
        var footman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        sim.ApplySpellDamage(rifle, footman, 100000);
        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
        StepTicks(sim, 25);
        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h03A" && unit.IsAlive);
        StepUntil(sim, () => rifle.AttackCooldownTicksRemaining > 0, 600);

        // Reflect returns before the 100%-forced AOcr passive and before the
        // 100%-forced A0C8 AIsb roll: defender takes no damage and the rifleman
        // takes exactly the base 100-point reflected hit. RNG shows only the
        // AEev selection draw, the weapon damage die and the Adef reflect roll.
        Assert.Equal(5000.0, guardian.Hp, precision: 9);
        Assert.Equal(rifle.MaxHp - 100.0, rifle.Hp, precision: 9);
        Assert.Empty(sim.GetStatuses(guardian.InstanceId));
        Assert.True(rifle.AttackCooldownTicksRemaining > 0);
        Assert.Equal(RngStateAfter(7, 3), sim.RngState);
    }

    [Fact]
    public void OnAttackSpellRolls_ArePartOfTheReplayFingerprint()
    {
        var first = RunReplayFingerprint(withOrbs: true, seed: 12345);
        var same = RunReplayFingerprint(withOrbs: true, seed: 12345);
        var otherSeed = RunReplayFingerprint(withOrbs: true, seed: 99999);
        var withoutOrbs = RunReplayFingerprint(withOrbs: false, seed: 12345);

        Assert.Contains("rng=", first);
        Assert.Equal(first, same);
        Assert.NotEqual(first, otherSeed);
        // Removing only A0C8/A01B (same seed, same inputs) changes the RNG stream
        // and battle history, so their rolls are genuinely part of replay state.
        Assert.NotEqual(first, withoutOrbs);
    }

    [Fact]
    public void ChainStep_AppliesPerJumpFalloff()
    {
        var expected = new[] { 150.0, 112.5, 84.375, 63.28125, 47.4609375, 35.595703125 };
        for (var index = 0; index < expected.Length; index++)
        {
            Assert.Equal(expected[index], AbilityRules.ChainStep(150.0, 0.25, index), precision: 10);
        }

        Assert.Equal(150.0, AbilityRules.ChainStep(150.0, 0.0, 4), precision: 10);
        Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRules.ChainStep(150.0, 0.25, -1));
    }

    [Fact]
    public void SelectChainTargets_UsesRadiusFromPreviousTarget_TieBreaksByInstanceId_AndSkipsInvalid()
    {
        var volley = RunChainVolley(seed: 7);
        var sim = volley.Sim;
        var caster = volley.Caster;
        var enemies = volley.Enemies;

        // Twelve enemies stand at X=2610 on the single route with rows cycling
        // 548, 574, 522: ids 1/4/7/10 share y=548, 2/5/8/11 y=574, 3/6/9/12 y=522.
        Assert.All(enemies, unit => Assert.Equal(BattleGeometry.EnemySpawnX, unit.X, precision: 12));
        Assert.Equal(
            Enumerable.Range(0, 12).Select(seq => BattleGeometry.SpawnY(BattleLane.Single, seq)).ToArray(),
            enemies.Select(unit => unit.Y).ToArray());
        var expected = new[]
        {
            enemies[0], enemies[3], enemies[6], enemies[9],
            enemies[1], enemies[4], enemies[7], enemies[10],
            enemies[2], enemies[5], enemies[8], enemies[11],
        };
        var full = AbilityRules.SelectChainTargets(caster, enemies[0], 50, 500.0, sim.Units);
        Assert.Equal(
            expected.Select(unit => unit.InstanceId).ToArray(),
            full.Select(unit => unit.InstanceId).ToArray());
        Assert.All(full, unit =>
        {
            Assert.Equal(FactionId.Enemy, unit.Owner);
            Assert.Equal(BattleLane.Single, unit.Lane);
            Assert.True(unit.IsAlive);
        });
        Assert.DoesNotContain(full, unit => ReferenceEquals(unit, caster));

        // Max caps the number of targets, including the first target.
        Assert.Equal(
            expected.Take(5).Select(unit => unit.InstanceId).ToArray(),
            AbilityRules.SelectChainTargets(caster, enemies[0], 5, 500.0, sim.Units)
                .Select(unit => unit.InstanceId).ToArray());
        Assert.Equal(
            new[] { enemies[0].InstanceId },
            AbilityRules.SelectChainTargets(caster, enemies[0], 1, 500.0, sim.Units)
                .Select(unit => unit.InstanceId).ToArray());
        Assert.Empty(AbilityRules.SelectChainTargets(caster, enemies[0], 0, 500.0, sim.Units));

        // Radius is inclusive and measured from the previously hit target:
        // same-row hops are 0; the next legal jump is exactly 26.
        Assert.Equal(
            new[] { enemies[0], enemies[3], enemies[6], enemies[9] }
                .Select(unit => unit.InstanceId).ToArray(),
            AbilityRules.SelectChainTargets(caster, enemies[0], 50, 26.0 - 0.001, sim.Units)
                .Select(unit => unit.InstanceId).ToArray());
        Assert.Equal(
            new[] { enemies[0], enemies[3], enemies[6], enemies[9], enemies[1], enemies[4], enemies[7], enemies[10] }
                .Select(unit => unit.InstanceId).ToArray(),
            AbilityRules.SelectChainTargets(caster, enemies[0], 50, 26.0, sim.Units)
                .Select(unit => unit.InstanceId).ToArray());
        // The row-0 units are found within 0; the last row jump is exactly 52.
        Assert.Equal(
            expected.Select(unit => unit.InstanceId).ToArray(),
            AbilityRules.SelectChainTargets(caster, enemies[0], 50, 52.0, sim.Units)
                .Select(unit => unit.InstanceId).ToArray());

        // The first target must itself be a legal chain target: a dead or
        // friendly/self first target yields no chain at all.
        Assert.True(enemies[3].IsAlive);
        Assert.Empty(AbilityRules.SelectChainTargets(caster, caster, 5, 500.0, sim.Units));
        sim.ApplySpellDamage(caster, enemies[3], 100000); // kill id4 (the usual second hop)
        Assert.False(enemies[3].IsAlive);
        Assert.Empty(AbilityRules.SelectChainTargets(caster, enemies[3], 5, 500.0, sim.Units));
        // Dead candidates are skipped: without id4 the remaining y=548 units
        // (id7, id10) come next, then the other rows in ascending id order.
        var withoutDead = AbilityRules.SelectChainTargets(caster, enemies[0], 50, 500.0, sim.Units);
        Assert.Equal(
            new[]
            {
                enemies[0], enemies[6], enemies[9],
                enemies[1], enemies[4], enemies[7], enemies[10],
                enemies[2], enemies[5], enemies[8], enemies[11],
            }.Select(unit => unit.InstanceId).ToArray(),
            withoutDead.Select(unit => unit.InstanceId).ToArray());
        Assert.DoesNotContain(withoutDead, unit => ReferenceEquals(unit, enemies[3]));
    }

    [Fact]
    public void Chain_Real500RadiusIsMeasuredFromPreviousTarget_NotFromCaster()
    {
        using var workspace = NewWorkspace();
        workspace.EditAbilities(abilities =>
        {
            DisablePassive(abilities, "A05K");
            RemoveFromAbility(abilities, "A0B9", "hfoo");
            SetAbilityDataB(abilities, "A01B", 100.0);
        });
        workspace.EditUnits(units =>
        {
            var caster = FindUnit(units, "h016");
            ZeroWeaponDamage(caster);
            caster["hp"] = 100000;
            caster["hp_regen"] = 0.0;
            var fast = FindUnit(units, "hfoo");
            MakeStationaryTarget(fast, hp: 5000);
            fast["move_speed"] = 3000.0; // rushes out before the first attack
            MakeStationaryTarget(FindUnit(units, "hmtm"), hp: 5000);
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 17, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _)); // slot 0: top h016
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));  // slot 0: top fast hfoo
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h004", out _));  // slot 1: bottom hmtm
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h004", out _));  // slot 2: top stationary hmtm
        StepTicks(sim, 25);
        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
        var fast = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        var hmtms = sim.Units
            .Where(unit => unit.Definition.Id == "hmtm")
            .OrderBy(unit => unit.InstanceId)
            .ToArray();
        Assert.Equal(2, hmtms.Length);
        Assert.Equal(BattleLane.Single, fast.Lane);
        Assert.All(hmtms, unit => Assert.Equal(BattleLane.Single, unit.Lane));
        var gold = sim.Player.Gold;
        var lumber = sim.Player.Lumber;

        StepUntil(sim, () => caster.AttackCooldownTicksRemaining > 0, 200);

        // Only the fast melee runner is within the real 500 jump radius from
        // the primary at the attack tick; both stationary hmtm are still legal
        // same-route targets but farther than 500 from the primary.
        Assert.All(hmtms, unit => Assert.True(Distance(fast, unit) > 500.0));
        Assert.Equal(5000.0 - 150.0, fast.Hp, precision: 9);
        Assert.All(hmtms, unit => Assert.Equal(5000.0, unit.Hp, precision: 9));
        Assert.Equal(100000.0, caster.Hp, precision: 12);
        Assert.Equal(50, caster.AttackCooldownTicksRemaining);
        Assert.Equal(gold, sim.Player.Gold);
        Assert.Equal(lumber, sim.Player.Lumber);
        Assert.Equal(RngStateAfter(17, 2), sim.RngState);
    }

    // ------------------------------------------------------------------
    // Fixture builders (all temp copies; the shared data/ is never modified)
    // ------------------------------------------------------------------

    private static Duel RunBreathDuel(ulong seed, Action<JsonObject>? editAbilities = null)
    {
        using var workspace = NewWorkspace();
        workspace.EditAbilities(abilities =>
        {
            IsolatePhoenix(abilities);
            RemoveFromAbility(abilities, "A0B9", "hfoo");
            editAbilities?.Invoke(abilities);
        });
        workspace.EditUnits(units =>
        {
            ZeroWeaponDamage(FindUnit(units, "h013"));
            MakeStationaryTarget(FindUnit(units, "hfoo"), hp: 5000);
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _)); // hfoo A
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _)); // hfoo B
        StepTicks(sim, 25);
        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
        var targets = sim.Units.Where(unit => unit.Definition.Id == "hfoo")
            .OrderBy(unit => unit.InstanceId).ToArray();
        Assert.Equal(2, targets.Length);
        Assert.Equal(BattleLane.Single, caster.Lane);
        Assert.All(targets, unit => Assert.Equal(BattleLane.Single, unit.Lane));
        var gold = sim.Player.Gold;
        var lumber = sim.Player.Lumber;
        StepUntil(sim, () => caster.AttackCooldownTicksRemaining > 0, 750);
        return new Duel(sim, caster, targets[0], targets[1], gold, lumber);
    }

    private static Duel RunChainDuel(ulong seed, Action<JsonObject>? editAbilities = null)
    {
        using var workspace = NewWorkspace();
        workspace.EditAbilities(abilities =>
        {
            DisablePassive(abilities, "A05K");
            RemoveFromAbility(abilities, "A0B9", "hfoo");
            editAbilities?.Invoke(abilities);
        });
        workspace.EditUnits(units =>
        {
            var caster = FindUnit(units, "h016");
            ZeroWeaponDamage(caster);
            caster["hp"] = 100000;
            caster["hp_regen"] = 0.0;
            MakeStationaryTarget(FindUnit(units, "hfoo"), hp: 5000);
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _)); // top h016
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _)); // top hfoo
        StepTicks(sim, 25);
        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
        var victim = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        var gold = sim.Player.Gold;
        var lumber = sim.Player.Lumber;
        StepUntil(sim, () => caster.AttackCooldownTicksRemaining > 0, 600);
        return new Duel(sim, caster, victim, null, gold, lumber);
    }

    private static Duel RunBashAndChainDuel(ulong seed)
    {
        using var workspace = NewWorkspace();
        workspace.EditUnits(units =>
        {
            var caster = FindUnit(units, "h016");
            ZeroWeaponDamage(caster);
            caster["hp"] = 100000;
            caster["hp_regen"] = 0.0;
            MakeStationaryTarget(FindUnit(units, "hmtm"), hp: 5000);
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _)); // top h016
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h004", out _)); // slot 0: top hmtm
        StepTicks(sim, 25);
        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
        var victim = Assert.Single(sim.Units, unit => unit.Definition.Id == "hmtm");
        var gold = sim.Player.Gold;
        var lumber = sim.Player.Lumber;
        StepUntil(sim, () => caster.AttackCooldownTicksRemaining > 0, 600);
        return new Duel(sim, caster, victim, null, gold, lumber);
    }

    private static Duel RunCritAndChainDuel(ulong seed)
    {
        using var workspace = NewWorkspace();
        workspace.EditAbilities(abilities =>
        {
            DisablePassive(abilities, "A05K");
            // Fixture-only: attach the real A02L AOcr (10%, x1.5, ground/air) to h016.
            FindAbility(abilities, "A02L")["referenced_by_units"]!.AsArray().Add("h016");
        });
        workspace.EditUnits(units =>
        {
            var caster = FindUnit(units, "h016");
            SetFixedWeaponDamage(caster, 100);
            caster["hp"] = 100000;
            caster["hp_regen"] = 0.0;
            MakeStationaryTarget(FindUnit(units, "hmtm"), hp: 5000);
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        Assert.Contains(data.GetUnit("h016").Passives, passive => passive.AbilityId == "A02L");
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _)); // top h016
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h004", out _)); // slot 0: top hmtm
        StepTicks(sim, 25);
        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
        var victim = Assert.Single(sim.Units, unit => unit.Definition.Id == "hmtm");
        var gold = sim.Player.Gold;
        var lumber = sim.Player.Lumber;
        StepUntil(sim, () => caster.AttackCooldownTicksRemaining > 0, 600);
        return new Duel(sim, caster, victim, null, gold, lumber);
    }

    private static Duel RunDoubleOrbDuel(ulong seed, double primaryDamageBeforeAttack = 0)
    {
        using var workspace = NewWorkspace();
        workspace.EditAbilities(abilities =>
        {
            IsolatePhoenix(abilities);
            RemoveFromAbility(abilities, "A0B9", "hfoo");
            // Fixture-only: attach the real A01B orb to h013 so one unit owns
            // both AIsb rules. Canonical record order yields [A01B, A0C8].
            FindAbility(abilities, "A01B")["referenced_by_units"]!.AsArray().Add("h013");
        });
        workspace.EditUnits(units =>
        {
            ZeroWeaponDamage(FindUnit(units, "h013"));
            MakeStationaryTarget(FindUnit(units, "hfoo"), hp: 5000);
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        Assert.Equal(
            new[] { "A01B", "A0C8" },
            data.GetUnit("h013").Abilities.OnAttackSpells.Select(rule => rule.AbilityId).ToArray());
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _)); // hfoo A
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _)); // hfoo B
        StepTicks(sim, 25);
        foreach (var building in sim.Player.Slots.Concat(sim.Enemy.Slots))
        {
            if (building is not null)
            {
                building.IsAutoSpawnEnabled = false;
            }
        }
        var caster = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
        var targets = sim.Units.Where(unit => unit.Definition.Id == "hfoo")
            .OrderBy(unit => unit.InstanceId).ToArray();
        Assert.Equal(2, targets.Length);
        if (primaryDamageBeforeAttack > 0)
        {
            // Public legal damage entry, no RNG draw: lower the primary's HP
            // without killing it so an earlier orb can land the killing blow.
            sim.ApplySpellDamage(caster, targets[0], primaryDamageBeforeAttack);
        }

        var gold = sim.Player.Gold;
        var lumber = sim.Player.Lumber;
        StepUntil(sim, () => caster.AttackCooldownTicksRemaining > 0, 750);
        return new Duel(sim, caster, targets[0], targets[1], gold, lumber);
    }

    private static Volley RunChainVolley(ulong seed)
    {
        using var workspace = NewWorkspace();
        workspace.EditAbilities(abilities =>
        {
            DisablePassive(abilities, "A05K");
            SetAbilityDataB(abilities, "A01B", 100.0);
        });
        workspace.EditUnits(units =>
        {
            var caster = FindUnit(units, "h016");
            ZeroWeaponDamage(caster);
            caster["hp"] = 100000;
            caster["hp_regen"] = 0.0;
            var victim = FindUnit(units, "hmtm");
            MakeStationaryTarget(victim, hp: 5000);
            // The chain must be able to hit air targets.
            victim["target_type"] = "air";
            victim["is_flying"] = true;
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed, enableAi: false);
        // Four enemy labs; default hmtm spawn interval is 25s (625 ticks).
        // Waves spawn at ticks 25, 650 and 1275: four units per wave, twelve
        // units on the one central route after tick 1275.
        for (var slot = 0; slot < 4; slot++)
        {
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h004", out _));
        }

        StepTicks(sim, 1275);
        Assert.Equal(12, sim.Units.Count);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _));
        StepTicks(sim, 25);
        var casterUnit = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
        Assert.Equal(BattleLane.Single, casterUnit.Lane);
        var enemies = sim.Units
            .Where(unit => unit.Owner == FactionId.Enemy && unit.Lane == BattleLane.Single)
            .OrderBy(unit => unit.InstanceId).ToArray();
        Assert.Equal(12, enemies.Length);
        Assert.All(enemies, unit => Assert.Equal(BattleGeometry.EnemySpawnX, unit.X, precision: 12));
        var gold = sim.Player.Gold;
        var lumber = sim.Player.Lumber;
        StepUntil(sim, () => casterUnit.AttackCooldownTicksRemaining > 0, 650);
        return new Volley(sim, casterUnit, enemies, gold, lumber);
    }

    private static string RunReplayFingerprint(bool withOrbs, ulong seed)
    {
        using var workspace = NewWorkspace();
        workspace.EditAbilities(abilities =>
        {
            if (withOrbs)
            {
                // Forced procs so the fingerprint window definitely contains
                // both on-attack spells and their RNG draws.
                SetAbilityDataB(abilities, "A0C8", 100.0);
                SetAbilityDataB(abilities, "A01B", 100.0);
            }
            else
            {
                RemoveFromAbility(abilities, "A0C8", "h013");
                RemoveFromAbility(abilities, "A01B", "h016");
            }
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _)); // top h013
        Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _)); // bottom h016
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));  // top hfoo
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));  // bottom hfoo
        for (var i = 0; i < 600 && sim.Outcome == BattleOutcome.Ongoing; i++)
        {
            sim.Step();
        }

        var text = new StringBuilder();
        text.Append("tick=").Append(sim.Tick).Append(";outcome=").Append(sim.Outcome);
        text.Append(";rng=").Append(sim.RngState);
        AppendFaction(text, sim.Player);
        AppendFaction(text, sim.Enemy);
        foreach (var unit in sim.Units)
        {
            text.Append("|u:").Append(unit.InstanceId).Append(',')
                .Append(unit.Owner).Append(',').Append(unit.Definition.Id).Append(',')
                .Append(unit.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(unit.Y.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(unit.Hp.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(unit.AttackCooldownTicksRemaining).Append(',')
                .Append(unit.AbilityCooldownTicksRemaining).Append(',')
                .Append(unit.StunTicksRemaining);
            foreach (var status in sim.GetStatuses(unit.InstanceId))
            {
                text.Append("|s:").Append(status.UnitInstanceId).Append(',')
                    .Append(status.Kind).Append(',').Append(status.StatusId).Append(',')
                    .Append(status.AbilityId).Append(',').Append(status.RemainingTicks).Append(',')
                    .Append(status.TotalTicks).Append(',').Append(status.NextTickInTicks).Append(',')
                    .Append(status.DamagePerTick.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(status.SourceInstanceId);
            }
        }

        foreach (var projectile in sim.Projectiles)
        {
            text.Append("|p:").Append(projectile.ProjectileId).Append(',')
                .Append(projectile.AbilityId).Append(',').Append(projectile.CasterInstanceId).Append(',')
                .Append(projectile.TargetInstanceId).Append(',')
                .Append(projectile.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(projectile.Y.ToString("R", CultureInfo.InvariantCulture));
        }

        return text.ToString();
    }

    // ------------------------------------------------------------------
    // Data/test helpers
    // ------------------------------------------------------------------

    private static ulong RngStateAfter(ulong seed, int draws)
    {
        var rng = new DeterministicRng(seed);
        for (var i = 0; i < draws; i++)
        {
            rng.NextUInt64();
        }

        return rng.State;
    }

    private static double Distance(UnitState left, UnitState right)
    {
        var dx = left.X - right.X;
        var dy = left.Y - right.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private static void AppendFaction(StringBuilder text, FactionState faction) =>
        text.Append("|f:").Append(faction.Id).Append(',')
            .Append(faction.Gold).Append(',').Append(faction.Lumber).Append(',')
            .Append(faction.CastleHp.ToString("R", CultureInfo.InvariantCulture)).Append(',')
            .Append(faction.Kills).Append(',').Append(faction.UnitsLost).Append(',')
            .Append(faction.UnitsSpawned).Append(',').Append(faction.BountyGoldEarned);

    private static void IsolatePhoenix(JsonObject abilities) =>
        FindAbility(abilities, "A0CA")["levels"]![0]!["area"] = 1.0;

    private static void SetAbilityDataB(JsonObject abilities, string abilityId, double value) =>
        FindAbility(abilities, abilityId)["levels"]![0]!["data"]!["B"] = value;

    private static void DisablePassive(JsonObject abilities, string abilityId)
    {
        var targets = FindAbility(abilities, abilityId)["levels"]![0]!["targets"]!.AsArray();
        targets.Clear();
        targets.Add("ward");
    }

    private static void RemoveFromAbility(JsonObject abilities, string abilityId, string unitId)
    {
        var referenced = FindAbility(abilities, abilityId)["referenced_by_units"]!.AsArray();
        var node = referenced.FirstOrDefault(item => item!.GetValue<string>() == unitId);
        Assert.NotNull(node);
        referenced.Remove(node!);
    }

    private static void ZeroWeaponDamage(JsonObject unit)
    {
        var damage = unit["attacks"]![0]!["damage"]!.AsObject();
        damage["dice"] = 1;
        damage["sides"] = 1;
        damage["plus"] = -1; // 1d1-1 = 0; still consumes exactly one dice draw
    }

    private static void SetFixedWeaponDamage(JsonObject unit, int damage)
    {
        var dice = unit["attacks"]![0]!["damage"]!.AsObject();
        dice["dice"] = 1;
        dice["sides"] = 1;
        dice["plus"] = damage - 1;
    }

    private static void MakeStationaryTarget(JsonObject unit, int hp)
    {
        unit["hp"] = hp;
        unit["hp_regen"] = 0.0;
        unit["move_speed"] = StationarySpeed;
    }

    private static SliceConfig LoadEconomy(GameData data) =>
        data.WithSlice(data.Slice with { StartingGold = 5000, StartingLumber = 1000, BaseIncomeRate = 0.0, IncomeFactorByKind = data.Slice.IncomeFactorByKind.ToDictionary(kv => kv.Key, _ => 0.0, StringComparer.Ordinal) }).Slice;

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
