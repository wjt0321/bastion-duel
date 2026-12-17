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
/// Task 5: the remaining Eternal Guardian (h027) mechanics A0AH / A0DY / A0DW /
/// A0DX and the inert script markers A07H / A06V / A070 plus h016 damage_loss.
/// Every behaviour test uses the real preset and only edits temporary data
/// copies for fixture isolation; AbilityRules are never overridden via WithSlice.
/// </summary>
public class LegendaryHumanTests
{
    [Fact]
    public void RealPreset_DeclaresFrozenRemainingLegendaryRules()
    {
        var data = TestData.Load();
        var rules = data.GetUnit("h027").Abilities;

        Assert.Equal("A0AH", rules.SpellResistance!.AbilityId);
        Assert.Equal("AIsr", rules.SpellResistance.Code);
        Assert.Equal(0.3, rules.SpellResistance.SpellDamageFactor, precision: 12);

        Assert.Equal("A0DY", rules.FlatDamage!.AbilityId);
        Assert.Equal("Assk", rules.FlatDamage.Code);
        Assert.Equal(35.0, rules.FlatDamage.FlatReduction, precision: 12);
        Assert.Equal(15.0, rules.FlatDamage.MinimumDamage, precision: 12);

        Assert.Equal("A0DW", rules.ArmorAura!.AbilityId);
        Assert.Equal("AHad", rules.ArmorAura.Code);
        Assert.Equal(600.0, rules.ArmorAura.Radius, precision: 12);
        Assert.Equal(5.0, rules.ArmorAura.ArmorBonus, precision: 12);
        Assert.Equal("B02R", rules.ArmorAura.BuffId);
        Assert.Contains("ground", rules.ArmorAura.Targets);
        Assert.DoesNotContain("air", rules.ArmorAura.Targets);

        Assert.Equal(new[] { "A0DX" }, rules.VisualOnlyAbilityIds);
        Assert.Equal(new[] { "A06V", "A070", "A07H" }, rules.ScriptMarkerAbilityIds);
        Assert.Equal(0.35, rules.Defense!.MagicSpellDamageFactor, precision: 12);
        Assert.Equal(0.35, rules.Defense.PierceDamageFactor, precision: 12);
        Assert.Empty(rules.Periodics);
        Assert.Empty(rules.OnAttackSpells);
    }

    [Fact]
    public void SpellDamage_OnH027_Multiplies030And035()
    {
        // Spell path: A0DO magic/spell 0.35 × A0AH 0.30 = 0.105. Spells never
        // take armor or Assk; 100 raw must therefore be exactly 10.5, not 35 or 15.
        var data = TestData.Load();
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 17, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h003", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);
        var rifleman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hrif");
        var footman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        sim.ApplySpellDamage(rifleman, footman, 100000);
        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
        StepTicks(sim, 25);
        var protector = Assert.Single(sim.Units, unit => unit.Definition.Id == "h03A");
        sim.ApplySpellDamage(rifleman, protector, 100000);
        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h036", out _));
        StepTicks(sim, 25);
        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h027");
        Assert.Equal(guardian.MaxHp, guardian.Hp, precision: 9);

        sim.ApplySpellDamage(rifleman, guardian, 100);
        Assert.Equal(guardian.MaxHp - 10.5, guardian.Hp, precision: 9);
        // Neither Adef alone (35) nor Assk's floor (15) is the spell result.
        Assert.NotEqual(guardian.MaxHp - 35.0, guardian.Hp, precision: 9);
        Assert.NotEqual(guardian.MaxHp - 15.0, guardian.Hp, precision: 9);

        // Control: units without A0AH still take the plain Adef spell factor.
        var plain = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 17, enableAi: false);
        Assert.True(plain.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(plain.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(plain, 25);
        var plainAttacker = Assert.Single(plain.Units, unit => unit.Owner == FactionId.Player);
        var plainTarget = Assert.Single(plain.Units, unit => unit.Owner == FactionId.Enemy);
        plain.ApplySpellDamage(plainAttacker, plainTarget, 100);
        Assert.Equal(plainTarget.MaxHp - 100.0, plainTarget.Hp, precision: 9);

        // Weapon path: h013's magic attack is still a weapon. It takes Adef's
        // 0.35 and the armor matrix / aura armor, then Assk, and never A0AH.
        using var workspace = new TempDataCopy();
        workspace.EditAbilities(abilities =>
        {
            FindAbility(abilities, "A0CA")["levels"]![0]!["area"] = 1;
            var breathRefs = FindAbility(abilities, "A0C8")["referenced_by_units"]!.AsArray();
            breathRefs.Remove(breathRefs.Single(node => node!.GetValue<string>() == "h013"));
        });
        workspace.EditUnits(units =>
        {
            SetFixedDamage(FindUnit(units, "h013"), 1000);
            var target = FindUnit(units, "h027");
            target["armor"] = 0;
            target["hp_regen"] = 0;
        });
        var duelData = GameDataLoader.LoadFromDirectory(workspace.Path);
        Assert.Empty(duelData.GetUnit("h013").Abilities.OnAttackSpells);
        var duel = new BattleSimulation(duelData.WithSlice(LoadEconomy(duelData)), seed: 17, enableAi: false);
        Assert.True(duel.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(duel.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(duel, 25);
        var mage = Assert.Single(duel.Units, unit => unit.Definition.Id == "h013");
        var enemyFootman = Assert.Single(duel.Units, unit => unit.Definition.Id == "hfoo");
        duel.ApplySpellDamage(mage, enemyFootman, 100000);
        StepTicks(duel, 1);
        Assert.True(duel.TryIssueAction(FactionId.Enemy, "h039", out _));
        StepTicks(duel, 25);
        foreach (var intermediate in duel.Units.Where(unit => unit.Owner == FactionId.Enemy).ToArray())
        {
            duel.ApplySpellDamage(mage, intermediate, 100000);
        }

        StepTicks(duel, 1);
        Assert.True(duel.TryIssueAction(FactionId.Enemy, "h036", out _));
        StepTicks(duel, 25);
        var duelGuardian = Assert.Single(duel.Units, unit => unit.Definition.Id == "h027");
        var duelRules = duelGuardian.Definition.Abilities;
        StepUntil(duel, () => duelGuardian.Hp < duelGuardian.MaxHp, 1500);

        // 1000 × Adef 0.35 × magic-vs-large 1.75 × armor factor(0 base + 5 aura)
        // = 471.1538…, then Assk −35 = 436.1538…. A0AH would have cut it to 106.35.
        var preAssk = 1000.0 *
            duelRules.Defense!.MagicSpellDamageFactor *
            duelData.GetDamageMultiplier(AttackType.Magic, duelGuardian.Definition.ArmorType) *
            ArmorFormula.DamageFactor(duelGuardian.Definition.Armor + 5);
        var expected = preAssk - duelRules.FlatDamage!.FlatReduction;
        Assert.True(expected > duelRules.FlatDamage.MinimumDamage);
        Assert.Equal(expected, duelGuardian.MaxHp - duelGuardian.Hp, precision: 9);
        var withA0Ah = preAssk * duelRules.SpellResistance!.SpellDamageFactor - duelRules.FlatDamage.FlatReduction;
        Assert.NotEqual(withA0Ah, duelGuardian.MaxHp - duelGuardian.Hp, precision: 6);
    }

    [Fact]
    public void HardenedSkin_AppliesAfterArmorAndKeepsFloor15()
    {
        // Fixed 100 normal weapon hit vs h027 with aura armor +5; the base armor
        // is the controllable multiplier. Pre-Assk values are 100, 40 and 10:
        // max(100−35,15)=65; max(40−35,15)=15; max(10−35,15)=15 (raised to 15).
        Assert.Equal(65.0, RunFirstFootmanHitOnGuardian(fixedDamage: 100, guardianBaseArmor: -5), precision: 9);
        Assert.Equal(15.0, RunFirstFootmanHitOnGuardian(fixedDamage: 100, guardianBaseArmor: 20), precision: 9);
        Assert.Equal(15.0, RunFirstFootmanHitOnGuardian(fixedDamage: 100, guardianBaseArmor: 145), precision: 9);

        // Spells bypass Assk entirely (locked at 10.5 in SpellDamage_OnH027_...).
    }

    [Fact]
    public void HardenedSkin_AlsoAppliesToBashBonusDamage()
    {
        using var workspace = new TempDataCopy();
        workspace.EditAbilities(abilities =>
        {
            var bash = FindAbility(abilities, "A05K");
            bash["levels"]![0]!["data"]!["A"] = 100;
            var refs = FindAbility(abilities, "A01B")["referenced_by_units"]!.AsArray();
            refs.Remove(refs.Single(node => node!.GetValue<string>() == "h016"));
        });
        workspace.EditUnits(units =>
        {
            SetFixedDamage(FindUnit(units, "h016"), 100);
            FindUnit(units, "h027")["hp_regen"] = 0;
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 29, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);
        var gryphon = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
        var enemyFootman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        sim.ApplySpellDamage(gryphon, enemyFootman, 100000);
        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
        StepTicks(sim, 25);
        foreach (var intermediate in sim.Units.Where(unit => unit.Owner == FactionId.Enemy).ToArray())
        {
            sim.ApplySpellDamage(gryphon, intermediate, 100000);
        }

        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h036", out _));
        StepTicks(sim, 25);
        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h027");
        var rules = guardian.Definition.Abilities;
        StepUntil(sim, () => guardian.Hp < guardian.MaxHp, 1500);

        // A05K is forced to 100% and A01B is detached; the first landed weapon
        // hit is main + 25 bash bonus. Both are separate positive weapon
        // instances that take h027's own Adef 0.35, Magic-vs-Large 1.75 and
        // armor(8+5) before Assk, so both land below the reduction and are
        // floored: main ≈34.41 → 15, bash ≈8.60 → 15.
        var armorFactor = ArmorFormula.DamageFactor(guardian.Definition.Armor + 5);
        var magicVsLarge = data.GetDamageMultiplier(AttackType.Magic, guardian.Definition.ArmorType);
        var main = 100.0 * rules.Defense!.MagicSpellDamageFactor * magicVsLarge * armorFactor;
        var bash = 25.0 * rules.Defense.MagicSpellDamageFactor * magicVsLarge * armorFactor;
        Assert.InRange(main, rules.FlatDamage!.MinimumDamage, rules.FlatDamage.FlatReduction);
        Assert.True(bash < rules.FlatDamage.MinimumDamage);
        var expected = rules.FlatDamage.MinimumDamage + rules.FlatDamage.MinimumDamage;
        Assert.Equal(30.0, expected, precision: 9);
        Assert.Equal(expected, guardian.MaxHp - guardian.Hp, precision: 9);
        Assert.Contains(
            sim.GetStatuses(guardian.InstanceId),
            status => status.Kind == CombatStatusKind.Stun &&
                status.AbilityId == "A05K" &&
                status.TotalTicks == 25);
    }

    [Fact]
    public void BashBonus_AppliesTargetDefenseFactor_OnH03A_ExactValue()
    {
        using var workspace = new TempDataCopy();
        workspace.EditAbilities(abilities =>
        {
            // Force the real AHbh (A05K) proc and remove the h016 chain orb;
            // zero h03A's evasion so this fixture only measures Adef × armor.
            FindAbility(abilities, "A05K")["levels"]![0]!["data"]!["A"] = 100;
            FindAbility(abilities, "A00U")["levels"]![0]!["data"]!["A"] = 0.0;
            var refs = FindAbility(abilities, "A01B")["referenced_by_units"]!.AsArray();
            refs.Remove(refs.Single(node => node!.GetValue<string>() == "h016"));
        });
        workspace.EditUnits(units =>
        {
            SetFixedDamage(FindUnit(units, "h016"), 100);
            FindUnit(units, "h03A")["hp_regen"] = 0;
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 31, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _)); // top h016
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _)); // top hfoo -> later h03A
        StepTicks(sim, 25);
        var gryphon = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
        var footman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        sim.ApplySpellDamage(gryphon, footman, 100000);
        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
        StepTicks(sim, 25);
        var protector = Assert.Single(sim.Units, unit => unit.Definition.Id == "h03A");
        var rules = protector.Definition.Abilities;
        Assert.Equal(0.5, rules.Defense!.MagicSpellDamageFactor, precision: 12);
        Assert.Equal(0.4, rules.Defense.PierceDamageFactor, precision: 12);

        StepUntil(sim, () => gryphon.AttackCooldownTicksRemaining > 0, 600);

        // h016's main weapon (100 magic) and AHbh bonus (25) are separate positive
        // weapon instances. Both must take the target's own Adef magic factor (0.5),
        // the Magic-vs-Large matrix (1.75) and armor(7) before any Assk (h03A has none).
        // Expected: main ≈ 61.6197, bash ≈ 15.4049 (not ≈ 30.8099 without Adef).
        var armorFactor = ArmorFormula.DamageFactor(protector.Definition.Armor);
        var magicVsLarge = data.GetDamageMultiplier(AttackType.Magic, protector.Definition.ArmorType);
        var defenseFactor = AbilityRules.DefenseWeaponFactor(rules.Defense, AttackType.Magic);
        var main = 100.0 * defenseFactor * magicVsLarge * armorFactor;
        var bash = 25.0 * defenseFactor * magicVsLarge * armorFactor;
        var bashWithoutDefenseFactor = 25.0 * magicVsLarge * armorFactor;
        Assert.Equal(1.75, magicVsLarge, precision: 12);
        Assert.True(bashWithoutDefenseFactor - bash > 10.0);
        Assert.Equal(main + bash, protector.MaxHp - protector.Hp, precision: 9);
        Assert.NotEqual(main + bashWithoutDefenseFactor, protector.MaxHp - protector.Hp, precision: 6);
        Assert.Contains(
            sim.GetStatuses(protector.InstanceId),
            status => status.Kind == CombatStatusKind.Stun &&
                status.AbilityId == "A05K" &&
                status.TotalTicks == 50);
    }

    [Fact]
    public void HardenedSkin_AlsoAppliesToSplashHits_AfterTheirOwnArmor()
    {
        using var workspace = StaticSpeedsCopy();
        workspace.EditUnits(units =>
        {
            SetFixedDamage(FindUnit(units, "hmtm"), 100);
            FindUnit(units, "hmtm")["move_speed"] = 270.0;
            var footman = FindUnit(units, "hfoo");
            footman["hp"] = 5000;
            footman["hp_regen"] = 0;
            FindUnit(units, "h027")["hp_regen"] = 0;
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 37, enableAi: false);
        Act(sim, FactionId.Player, "h004"); // hmtm: siege splash weapon
        Act(sim, FactionId.Enemy, "h000"); // hfoo: primary splash target
        Act(sim, FactionId.Enemy, "h039"); // spawns a h03A, also splash-splashed
        Act(sim, FactionId.Enemy, "h036"); // h027: secondary splash victim
        var mortar = Assert.Single(sim.Units, unit => unit.Definition.Id == "hmtm");
        var primary = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h027");
        var rules = guardian.Definition.Abilities;
        Assert.Equal(guardian.MaxHp, guardian.Hp, precision: 9);
        Assert.True(Distance(primary, guardian) is > 25.0 and <= 130.0);

        var hitTick = -1L;
        var splashFactor = 0.0;
        for (var i = 0; i < 1500 && guardian.IsAlive; i++)
        {
            var distanceBefore = Distance(primary, guardian);
            var hpBefore = guardian.Hp;
            sim.Step();
            if (guardian.Hp < hpBefore)
            {
                hitTick = sim.Tick;
                splashFactor = CombatTargeting.SplashFactor(mortar.Definition.PrimaryAttack, distanceBefore);
                break;
            }
        }

        Assert.True(hitTick > 0, "The hmtm splash never reached the guardian.");
        Assert.Equal(0.5, splashFactor, precision: 9); // 26px row offset → half-damage band
        Assert.True(primary.Hp < primary.MaxHp, "The primary target must be the hfoo, not h027.");
        var armorFactor = ArmorFormula.DamageFactor(guardian.Definition.Armor + 5);
        var preAssk = 100.0 * splashFactor *
            AbilityRules.DefenseWeaponFactor(rules.Defense, AttackType.Siege) *
            data.GetDamageMultiplier(AttackType.Siege, guardian.Definition.ArmorType) * armorFactor;
        // 19.66… is raised by Assk's floor to 15; without Assk on splash it would stay 19.66.
        Assert.InRange(preAssk, rules.FlatDamage!.MinimumDamage, rules.FlatDamage.FlatReduction);
        Assert.Equal(rules.FlatDamage.MinimumDamage, guardian.MaxHp - guardian.Hp, precision: 9);
        Assert.True(preAssk > rules.FlatDamage.MinimumDamage + 1.0);
    }

    [Fact]
    public void MarkersAndVisualOnlyAura_DoNotCreateMvpSystems()
    {
        var data = TestData.Load();
        var rules = data.GetUnit("h027").Abilities;
        Assert.Equal(new[] { "A06V", "A070", "A07H" }, rules.ScriptMarkerAbilityIds);
        Assert.Equal(new[] { "A0DX" }, rules.VisualOnlyAbilityIds);
        Assert.Empty(rules.Periodics);
        Assert.Empty(rules.OnAttackSpells);
        Assert.Empty(rules.Passives);
        Assert.Empty(rules.Evasions);
        Assert.Equal(15, data.Slice.AbilityRules.Count);
        Assert.DoesNotContain("h06U", data.Slice.Buildings);
        Assert.Contains("h036", data.Slice.LumberRefundExemptBuildingIds);

        using var workspace = new TempDataCopy();
        workspace.EditUnits(units =>
        {
            foreach (var node in units["records"]!.AsArray())
            {
                node!["move_speed"] = 1.0;
            }

            FindUnit(units, "h027")["hp_regen"] = 0;
            FindUnit(units, "hfoo")["hp_regen"] = 0;
        });
        var staticData = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(staticData.WithSlice(LoadEconomy(staticData)), seed: 9, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        StepTicks(sim, 25);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h039", out _));
        StepTicks(sim, 25);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h036", out _));
        StepTicks(sim, 25);

        // A06V keeps h036's existing no-lumber-refund exemption:
        // 1500 + h000 Wc refund 100 + h039 EC refund 175 − h036 cost 375 = 1400.
        Assert.Equal(1400, sim.Player.Lumber);
        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h027");
        var footman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        Assert.Equal(3, sim.Units.Count);
        var spawnedBefore = sim.Player.UnitsSpawned;

        // A07H (ANcl) is a legendary-unit marker only: no summon/clone unit is
        // added over 300 idle ticks. A0DX (Aoar) is visual-only: neither the
        // wounded guardian nor the wounded ally is healed by it.
        sim.ApplySpellDamage(guardian, guardian, 1000);
        sim.ApplySpellDamage(guardian, footman, 100);
        var guardianHp = guardian.Hp;
        var footmanHp = footman.Hp;
        Assert.True(guardianHp < guardian.MaxHp);
        Assert.True(footmanHp < footman.MaxHp);
        StepTicks(sim, 300);
        Assert.Equal(guardianHp, guardian.Hp, precision: 12);
        Assert.Equal(footmanHp, footman.Hp, precision: 12);
        Assert.Equal(spawnedBefore, sim.Player.UnitsSpawned);
        Assert.Equal(new[] { "hfoo", "h03A", "h027" }, sim.Units.Select(unit => unit.Definition.Id).ToArray());

        // A070 (Amgl) is not moonblade: the single-target melee attack stays
        // single-target and its hit set has exactly one victim (see the duel below).
        Assert.Empty(data.GetUnit("h027").Abilities.Periodics);
        Assert.Single(data.GetUnit("h027").Attacks);
    }

    [Fact]
    public void LegendaryGuardian_NormalAttackDoesNotBounceOrCopyUnits()
    {
        using var workspace = new TempDataCopy();
        workspace.EditUnits(units =>
        {
            var footman = FindUnit(units, "hfoo");
            footman["hp"] = 5000;
            footman["hp_regen"] = 0;
            footman["armor"] = 0;
            FindUnit(units, "h027")["hp_regen"] = 0;
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 23, enableAi: false);
        Act(sim, FactionId.Player, "h000");
        Act(sim, FactionId.Player, "h039");
        Act(sim, FactionId.Player, "h036");
        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h027");
        foreach (var ally in sim.Units.Where(unit => unit.Owner == FactionId.Player && unit.Definition.Id != "h027").ToArray())
        {
            sim.ApplySpellDamage(guardian, ally, 1000000);
        }

        StepTicks(sim, 1);
        Act(sim, FactionId.Enemy, "h000");
        Act(sim, FactionId.Enemy, "h000");
        Act(sim, FactionId.Enemy, "h000");
        var topEnemies = sim.Units
            .Where(unit => unit.Owner == FactionId.Enemy && unit.Lane == BattleLane.Top && unit.Definition.Id == "hfoo")
            .ToArray();
        Assert.Equal(2, topEnemies.Length);
        var spawnedBefore = sim.Player.UnitsSpawned;

        var observedHits = 0;
        var sawHitWhileBothAdjacent = false;
        for (var i = 0; i < 600 && guardian.IsAlive && topEnemies.All(unit => unit.IsAlive); i++)
        {
            var hpBefore = topEnemies.ToDictionary(unit => unit.InstanceId, unit => unit.Hp);
            var bothInRangeBefore = topEnemies.All(unit => Distance(unit, guardian) <= 90.0 + 1e-6);
            sim.Step();
            if (!guardian.IsAlive)
            {
                break;
            }

            var damaged = topEnemies
                .Where(unit => unit.Hp < hpBefore[unit.InstanceId] - 1e-9)
                .ToArray();
            if (damaged.Length == 0)
            {
                continue;
            }

            // Normal melee single-target attack: one victim per landed swing,
            // never a moonblade-style bounce to the second adjacent target.
            Assert.Single(damaged);
            observedHits++;
            if (bothInRangeBefore)
            {
                sawHitWhileBothAdjacent = true;
            }
        }

        Assert.True(observedHits > 0, "The guardian never landed a weapon hit in the observation window.");
        Assert.True(sawHitWhileBothAdjacent, "No landed hit was observed while both enemies were within melee range.");
        Assert.Equal(spawnedBefore, sim.Player.UnitsSpawned);
        Assert.Single(sim.Units, unit => unit.InstanceId == guardian.InstanceId);
    }

    [Fact]
    public void DamageLoss_RemainsParsedButUnusedForSingleTargetH016()
    {
        var real = TestData.Load();
        var realAttack = Assert.Single(real.GetUnit("h016").Attacks);
        Assert.Equal(1, realAttack.TargetCount);
        Assert.Equal(0.2, realAttack.DamageLoss, precision: 12);
        Assert.Equal("missile", realAttack.WeaponKind);

        // Fixture isolation: remove the two on-attack procs so only the weapon
        // hit is measured; the inert damage_loss itself is left untouched.
        using var workspace = new TempDataCopy();
        workspace.EditAbilities(abilities =>
        {
            foreach (var id in new[] { "A05K", "A01B" })
            {
                var refs = FindAbility(abilities, id)["referenced_by_units"]!.AsArray();
                refs.Remove(refs.Single(node => node!.GetValue<string>() == "h016"));
            }
        });
        workspace.EditUnits(units =>
        {
            SetFixedDamage(FindUnit(units, "h016"), 100);
            var mortar = FindUnit(units, "hmtm");
            mortar["hp"] = 2000;
            mortar["hp_regen"] = 0;
            mortar["armor"] = 0;
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        Assert.Empty(data.GetUnit("h016").Abilities.OnAttackSpells);
        Assert.Empty(data.GetUnit("h016").Passives);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 31, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h015", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h004", out _));
        StepTicks(sim, 25);
        var gryphon = Assert.Single(sim.Units, unit => unit.Definition.Id == "h016");
        var target = Assert.Single(sim.Units, unit => unit.Definition.Id == "hmtm");
        StepUntil(sim, () => target.Hp < target.MaxHp, 1000);

        var expected = 100.0 *
            data.GetDamageMultiplier(AttackType.Magic, target.Definition.ArmorType) *
            ArmorFormula.DamageFactor(target.Definition.Armor);
        Assert.Equal(expected, target.MaxHp - target.Hp, precision: 9);
        // If the parsed damage_loss were applied to a single-target missile,
        // the first hit would be 20% smaller.
        Assert.NotEqual(expected * (1.0 - realAttack.DamageLoss), target.MaxHp - target.Hp, precision: 6);
        Assert.Equal(gryphon.MaxHp, gryphon.Hp, precision: 9);
    }

    [Fact]
    public void AbilityRules_SpellResistanceAndFlatDamagePrimitives()
    {
        var data = TestData.Load();
        var guardian = data.GetUnit("h027").Abilities;

        // 法术抗性 only multiplies by the preset factor; no rule means ×1.
        Assert.Equal(30.0, AbilityRules.ApplySpellResistance(100.0, guardian), precision: 12);
        Assert.Equal(100.0, AbilityRules.ApplySpellResistance(100.0, data.GetUnit("hfoo").Abilities), precision: 12);
        Assert.Equal(100.0, AbilityRules.ApplySpellResistance(100.0, UnitAbilityRules.Empty), precision: 12);
        Assert.Equal(
            50.0,
            AbilityRules.ApplySpellResistance(
                100.0,
                UnitAbilityRules.Empty with
                {
                    SpellResistance = new SpellResistanceRule("TEST", "AIsr", 0.5, Array.Empty<string>()),
                }),
            precision: 12);
        Assert.Equal(0.0, AbilityRules.ApplySpellResistance(0.0, guardian), precision: 12);
        Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRules.ApplySpellResistance(-1.0, guardian));
        Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRules.ApplySpellResistance(double.NaN, guardian));
        Assert.Throws<ArgumentNullException>(() => AbilityRules.ApplySpellResistance(100.0, null!));

        // Assk: max(raw − 35, 15) for positive damage; the floor may raise low hits.
        var flat = guardian.FlatDamage!;
        Assert.Equal(65.0, AbilityRules.ApplyFlatDamageRule(100.0, flat), precision: 12);
        Assert.Equal(15.0, AbilityRules.ApplyFlatDamageRule(40.0, flat), precision: 12);
        Assert.Equal(15.0, AbilityRules.ApplyFlatDamageRule(10.0, flat), precision: 12);
        Assert.Equal(15.0, AbilityRules.ApplyFlatDamageRule(35.0, flat), precision: 12);
        Assert.Equal(15.0, AbilityRules.ApplyFlatDamageRule(0.001, flat), precision: 12);
        // A zero-damage hit is not a damage instance: it never becomes 15 chip.
        Assert.Equal(0.0, AbilityRules.ApplyFlatDamageRule(0.0, flat), precision: 12);
        Assert.Throws<ArgumentOutOfRangeException>(() => AbilityRules.ApplyFlatDamageRule(-0.01, flat));
        Assert.Throws<ArgumentNullException>(() => AbilityRules.ApplyFlatDamageRule(100.0, null!));
        var custom = new FlatDamageRule("TEST", "Assk", 5.0, 2.0, Array.Empty<string>());
        Assert.Equal(10.0, AbilityRules.ApplyFlatDamageRule(15.0, custom), precision: 12);
        Assert.Equal(2.0, AbilityRules.ApplyFlatDamageRule(3.0, custom), precision: 12);
    }

    [Fact]
    public void ArmorAura_AddsFiveToSameLaneGroundOnly()
    {
        using var workspace = StaticSpeedsCopy();
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 11, enableAi: false);
        Act(sim, FactionId.Player, "h000"); // slot 0 top
        Act(sim, FactionId.Player, "h000"); // slot 1 bottom
        Act(sim, FactionId.Player, "h015"); // slot 2 top: flying ally
        Act(sim, FactionId.Player, "h039"); // slot 0 top
        Act(sim, FactionId.Player, "h036"); // slot 0 top: guardian
        Act(sim, FactionId.Enemy, "h000"); // enemy ground in the same lane, far away
        Act(sim, FactionId.Enemy, "h015"); // enemy flying in the other lane

        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h027");
        var topFootman = Assert.Single(sim.Units, unit =>
            unit.Owner == FactionId.Player && unit.Definition.Id == "hfoo" && unit.Lane == BattleLane.Top);
        var bottomFootman = Assert.Single(sim.Units, unit =>
            unit.Owner == FactionId.Player && unit.Definition.Id == "hfoo" && unit.Lane == BattleLane.Bottom);
        var protector = Assert.Single(sim.Units, unit => unit.Definition.Id == "h03A");
        var topGryphon = Assert.Single(sim.Units, unit =>
            unit.Owner == FactionId.Player && unit.Definition.Id == "h016");
        var enemyFootman = Assert.Single(sim.Units, unit =>
            unit.Owner == FactionId.Enemy && unit.Definition.Id == "hfoo");
        var enemyGryphon = Assert.Single(sim.Units, unit =>
            unit.Owner == FactionId.Enemy && unit.Definition.Id == "h016");

        Assert.True(Distance(guardian, bottomFootman) < 600.0, "cross-lane ally must be geometrically inside 600.");
        Assert.Equal(5.0, sim.GetBonusArmor(guardian.InstanceId), precision: 12); // includes self
        Assert.Equal(5.0, sim.GetBonusArmor(topFootman.InstanceId), precision: 12);
        Assert.Equal(5.0, sim.GetBonusArmor(protector.InstanceId), precision: 12);
        Assert.Equal(0.0, sim.GetBonusArmor(topGryphon.InstanceId), precision: 12); // flying same lane
        Assert.Equal(0.0, sim.GetBonusArmor(bottomFootman.InstanceId), precision: 12); // cross-lane ground
        Assert.Equal(0.0, sim.GetBonusArmor(enemyFootman.InstanceId), precision: 12);
        Assert.Equal(0.0, sim.GetBonusArmor(enemyGryphon.InstanceId), precision: 12);
        Assert.Equal(0.0, sim.GetBonusArmor(999_999), precision: 12);

        // Pure selector: same owner, same lane, living non-flying units in radius,
        // returned in roster order, source included.
        var expectedTop = new[] { topFootman.InstanceId, protector.InstanceId, guardian.InstanceId };
        var recipients = AbilityRules.SelectAuraRecipients(guardian, 600.0, sim.Units);
        Assert.Equal(expectedTop, recipients.Select(unit => unit.InstanceId).ToArray());
        var hugeRadius = AbilityRules.SelectAuraRecipients(guardian, 10_000.0, sim.Units);
        Assert.Equal(expectedTop, hugeRadius.Select(unit => unit.InstanceId).ToArray());
        var distance = Distance(guardian, topFootman);
        Assert.Contains(
            AbilityRules.SelectAuraRecipients(guardian, distance, sim.Units),
            unit => unit.InstanceId == topFootman.InstanceId);
        Assert.DoesNotContain(
            AbilityRules.SelectAuraRecipients(guardian, distance - 1e-6, sim.Units),
            unit => unit.InstanceId == topFootman.InstanceId);
        Assert.Empty(AbilityRules.SelectAuraRecipients(guardian, 0.0, sim.Units));
        Assert.Empty(AbilityRules.SelectAuraRecipients(guardian, -1.0, sim.Units));
        Assert.Empty(AbilityRules.SelectAuraRecipients(guardian, double.NaN, sim.Units));
        Assert.Throws<ArgumentNullException>(() => AbilityRules.SelectAuraRecipients(null!, 600.0, sim.Units));
        Assert.Throws<ArgumentNullException>(() => AbilityRules.SelectAuraRecipients(guardian, 600.0, null!));

        // A dead source projects no aura even if its UnitState is still in the list.
        sim.ApplySpellDamage(topFootman, guardian, 100000);
        Assert.False(guardian.IsAlive);
        Assert.Empty(AbilityRules.SelectAuraRecipients(guardian, 600.0, sim.Units));
    }

    [Fact]
    public void ArmorAura_LeavesRange_RemovedOnNextTick()
    {
        var data = TestData.Load();
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 3, enableAi: false);
        Act(sim, FactionId.Player, "h000");
        Act(sim, FactionId.Player, "h039");
        Act(sim, FactionId.Player, "h036");
        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h027");
        var footman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        var protector = Assert.Single(sim.Units, unit => unit.Definition.Id == "h03A");
        Assert.True(Distance(guardian, footman) < 600.0, "fixture: hfoo must start inside the aura radius.");
        Assert.Equal(5.0, sim.GetBonusArmor(guardian.InstanceId), precision: 12);
        Assert.Equal(5.0, sim.GetBonusArmor(footman.InstanceId), precision: 12);
        Assert.Equal(5.0, sim.GetBonusArmor(protector.InstanceId), precision: 12);

        long removedAtTick = -1;
        for (var i = 0; i < 80; i++)
        {
            var inRangeAtTickStart = Distance(guardian, footman) <= 600.0 + 1e-9;
            sim.Step();
            if (inRangeAtTickStart)
            {
                Assert.Equal(5.0, sim.GetBonusArmor(footman.InstanceId), precision: 12);
                Assert.Equal(5.0, sim.GetBonusArmor(guardian.InstanceId), precision: 12);
                Assert.Equal(5.0, sim.GetBonusArmor(protector.InstanceId), precision: 12);
            }
            else
            {
                // The recompute at the start of this tick saw hfoo outside 600.
                Assert.True(Distance(guardian, footman) > 600.0);
                Assert.Equal(0.0, sim.GetBonusArmor(footman.InstanceId), precision: 12);
                Assert.Equal(5.0, sim.GetBonusArmor(guardian.InstanceId), precision: 12);
                Assert.Equal(5.0, sim.GetBonusArmor(protector.InstanceId), precision: 12);
                removedAtTick = sim.Tick;
                break;
            }
        }

        Assert.True(removedAtTick > 0, "hfoo never left the 600 aura radius during the observation window.");
        var tickAfterRemoval = sim.Tick;
        sim.Step();
        Assert.Equal(tickAfterRemoval + 1, sim.Tick);
        Assert.Equal(0.0, sim.GetBonusArmor(footman.InstanceId), precision: 12);
    }

    [Fact]
    public void ArmorAura_SourceDeath_RemovedOnNextTick_AndMultipleSourcesDoNotStack()
    {
        using var workspace = StaticSpeedsCopy();
        workspace.EditUnits(units => FindUnit(units, "h027")["hp_regen"] = 0);
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 41, enableAi: false);
        // Three roots fill slots 0 (top), 1 (bottom), 2 (top). Upgrade all to
        // h039 then h036: two top-lane guardians and one bottom-lane guardian.
        Act(sim, FactionId.Player, "h000");
        Act(sim, FactionId.Player, "h000");
        Act(sim, FactionId.Player, "h000");
        Act(sim, FactionId.Player, "h039");
        Act(sim, FactionId.Player, "h039");
        Act(sim, FactionId.Player, "h039");
        Act(sim, FactionId.Player, "h036");
        Act(sim, FactionId.Player, "h036");
        Act(sim, FactionId.Player, "h036");

        var guardians = sim.Units.Where(unit => unit.Definition.Id == "h027").ToArray();
        Assert.Equal(3, guardians.Length);
        var topGuardians = guardians.Where(unit => unit.Lane == BattleLane.Top).OrderBy(unit => unit.InstanceId).ToArray();
        var bottomGuardian = Assert.Single(guardians, unit => unit.Lane == BattleLane.Bottom);
        Assert.Equal(2, topGuardians.Length);
        var topAllies = sim.Units.Where(unit => unit.Lane == BattleLane.Top).ToArray();
        var bottomAllies = sim.Units.Where(unit => unit.Lane == BattleLane.Bottom).ToArray();
        Assert.All(topAllies, unit => Assert.Equal(5.0, sim.GetBonusArmor(unit.InstanceId), precision: 12));
        Assert.All(bottomAllies, unit => Assert.Equal(5.0, sim.GetBonusArmor(unit.InstanceId), precision: 12));

        var witness = topAllies.First(unit => unit.Definition.Id == "h03A");
        var killer = topAllies.First(unit => unit.Definition.Id == "hfoo");

        // Kill the first top guardian: until the next tick's recompute the
        // snapshot still shows 5; the second top source keeps every ally at 5.
        sim.ApplySpellDamage(killer, topGuardians[0], 1000000);
        Assert.False(topGuardians[0].IsAlive);
        Assert.Equal(0.0, sim.GetBonusArmor(topGuardians[0].InstanceId), precision: 12);
        Assert.Equal(5.0, sim.GetBonusArmor(topGuardians[1].InstanceId), precision: 12);
        Assert.Equal(5.0, sim.GetBonusArmor(witness.InstanceId), precision: 12);
        sim.Step();
        Assert.Equal(5.0, sim.GetBonusArmor(topGuardians[1].InstanceId), precision: 12);
        Assert.Equal(5.0, sim.GetBonusArmor(witness.InstanceId), precision: 12);
        Assert.Equal(5.0, sim.GetBonusArmor(killer.InstanceId), precision: 12);

        // Kill the remaining top source: the next tick recompute removes the
        // top-lane bonus while the bottom-lane guardian keeps serving its lane.
        sim.ApplySpellDamage(killer, topGuardians[1], 1000000);
        Assert.Equal(5.0, sim.GetBonusArmor(witness.InstanceId), precision: 12);
        sim.Step();
        Assert.All(
            topAllies.Where(unit => unit.IsAlive),
            unit => Assert.Equal(0.0, sim.GetBonusArmor(unit.InstanceId), precision: 12));
        Assert.All(
            bottomAllies.Where(unit => unit.IsAlive),
            unit => Assert.Equal(5.0, sim.GetBonusArmor(unit.InstanceId), precision: 12));
        Assert.Equal(5.0, sim.GetBonusArmor(bottomGuardian.InstanceId), precision: 12);

        sim.ApplySpellDamage(killer, bottomGuardian, 1000000);
        sim.Step();
        Assert.All(
            bottomAllies.Where(unit => unit.IsAlive),
            unit => Assert.Equal(0.0, sim.GetBonusArmor(unit.InstanceId), precision: 12));
    }

    [Fact]
    public void ZeroWeaponDamage_IsNotRaisedToTheAsskFloor()
    {
        using var workspace = new TempDataCopy();
        workspace.EditAbilities(abilities =>
        {
            FindAbility(abilities, "A0CA")["levels"]![0]!["area"] = 1;
            var refs = FindAbility(abilities, "A0C8")["referenced_by_units"]!.AsArray();
            refs.Remove(refs.Single(node => node!.GetValue<string>() == "h013"));
        });
        workspace.EditUnits(units =>
        {
            SetZeroWeaponDamage(FindUnit(units, "h013"));
            FindUnit(units, "h027")["hp_regen"] = 0;
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 17, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h006", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);
        var mage = Assert.Single(sim.Units, unit => unit.Definition.Id == "h013");
        var enemyFootman = Assert.Single(sim.Units, unit => unit.Definition.Id == "hfoo");
        sim.ApplySpellDamage(mage, enemyFootman, 100000);
        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
        StepTicks(sim, 25);
        foreach (var intermediate in sim.Units.Where(unit => unit.Owner == FactionId.Enemy).ToArray())
        {
            sim.ApplySpellDamage(mage, intermediate, 100000);
        }

        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h036", out _));
        StepTicks(sim, 25);
        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h027");
        Assert.Equal(guardian.MaxHp, guardian.Hp, precision: 9);

        // The zero-damage weapon must really fire at h027, not merely leave it
        // untouched because no attack happened. Wait for the first attack: the
        // target is inside h013's 400 range and the real 100 s cooldown
        // (2500 ticks) is armed. h027 never evades weapon attacks, so this is
        // a landed zero-damage hit that must stay 0 instead of Assk's floor 15.
        var firedAtTick = -1L;
        var firingDistance = double.PositiveInfinity;
        for (var i = 0; i < 600 && firedAtTick < 0; i++)
        {
            var distanceBefore = Distance(mage, guardian);
            var cooldownBefore = mage.AttackCooldownTicksRemaining;
            sim.Step();
            if (cooldownBefore == 0 && mage.AttackCooldownTicksRemaining > 0)
            {
                firedAtTick = sim.Tick;
                firingDistance = distanceBefore;
            }
        }

        Assert.True(firedAtTick > 0, "h013 never fired its zero-damage weapon at h027.");
        Assert.True(firingDistance <= 400.0 + 1e-9, $"h013 fired outside its 400 range: {firingDistance}");
        Assert.True(mage.IsAlive);
        Assert.True(guardian.IsAlive);
        Assert.Equal(2500, mage.AttackCooldownTicksRemaining);
        Assert.Equal(guardian.MaxHp, guardian.Hp, precision: 9);

        // Cooldown really counts down after the shot, and the remainder of the
        // 300-tick window still shows no damage and no second shot.
        sim.Step();
        Assert.Equal(2499, mage.AttackCooldownTicksRemaining);
        StepTicks(sim, 299);
        Assert.True(guardian.IsAlive);
        Assert.Equal(guardian.MaxHp, guardian.Hp, precision: 9);
        if (mage.IsAlive)
        {
            Assert.Equal(2500 - 300, mage.AttackCooldownTicksRemaining);
        }
    }

    [Fact]
    public void ArmorAura_Recompute_IsDeterministicInReplayFingerprint_AndFreshBattleResets()
    {
        const int ticks = 1200;
        var first = RunLegendaryFingerprint(12345, ticks);
        var second = RunLegendaryFingerprint(12345, ticks);
        var other = RunLegendaryFingerprint(99999, ticks);
        Assert.True(first.PositiveBonusSamples > 0, "The replay fingerprint never sampled an active armor aura.");
        Assert.Equal(first.Text, second.Text);
        Assert.NotEqual(first.Text, other.Text);

        // A fresh battle owns a fresh aura board: no old unit ids or bonuses
        // survive, and replaying the same seed+inputs reproduces the fingerprint
        // including every sampled GetBonusArmor value.
        var data = TestData.Load();
        var fresh = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 12345, enableAi: true);
        Assert.Equal(0, fresh.Tick);
        Assert.Empty(fresh.Units);
        Assert.All(first.UnitIds, id => Assert.Equal(0.0, fresh.GetBonusArmor(id), precision: 12));
        var replayed = RunLegendaryFingerprint(12345, ticks, fresh);
        Assert.Equal(first.Text, replayed.Text);
        Assert.Equal(first.PositiveBonusSamples, replayed.PositiveBonusSamples);
    }

    private sealed record LegendaryFingerprint(string Text, int PositiveBonusSamples, long[] UnitIds);

    private static LegendaryFingerprint RunLegendaryFingerprint(
        ulong seed,
        int ticks,
        BattleSimulation? existing = null)
    {
        var data = TestData.Load();
        var sim = existing ?? new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed, enableAi: true);
        var plan = new[] { "h000", "h039", "h036", "h006", "h015", "h000" };
        var planIndex = 0;
        var text = new StringBuilder();
        var positiveBonusSamples = 0;
        for (var i = 0; i < ticks && sim.Outcome == BattleOutcome.Ongoing; i++)
        {
            sim.Step();
            if (planIndex < plan.Length && sim.TryPlayerAction(plan[planIndex], out _))
            {
                planIndex++;
            }

            text.Append("|t").Append(sim.Tick).Append(",rng=").Append(sim.RngState);
            foreach (var unit in sim.Units)
            {
                var bonus = sim.GetBonusArmor(unit.InstanceId);
                if (bonus > 0)
                {
                    positiveBonusSamples++;
                }

                text.Append("|u").Append(unit.InstanceId).Append(',').Append(unit.Definition.Id).Append(',')
                    .Append(unit.Owner).Append(',').Append(unit.Lane).Append(',')
                    .Append(unit.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(unit.Y.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(unit.Hp.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(bonus.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(unit.AttackCooldownTicksRemaining).Append(',')
                    .Append(unit.AbilityCooldownTicksRemaining).Append(',')
                    .Append(unit.StunTicksRemaining);
                foreach (var status in sim.GetStatuses(unit.InstanceId))
                {
                    text.Append("|s:").Append(status.UnitInstanceId).Append(',').Append(status.Kind).Append(',')
                        .Append(status.StatusId).Append(',').Append(status.AbilityId).Append(',')
                        .Append(status.RemainingTicks).Append(',').Append(status.TotalTicks).Append(',')
                        .Append(status.NextTickInTicks).Append(',')
                        .Append(status.DamagePerTick.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                        .Append(status.SourceInstanceId);
                }
            }

            foreach (var projectile in sim.Projectiles)
            {
                text.Append("|p:").Append(projectile.ProjectileId).Append(',').Append(projectile.AbilityId).Append(',')
                    .Append(projectile.CasterInstanceId).Append(',').Append(projectile.TargetInstanceId).Append(',')
                    .Append(projectile.X.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(projectile.Y.ToString("R", CultureInfo.InvariantCulture));
            }

            foreach (var faction in new[] { sim.Player, sim.Enemy })
            {
                text.Append("|f").Append(faction.Id).Append(':').Append(faction.Gold).Append(',')
                    .Append(faction.Lumber).Append(',')
                    .Append(faction.CastleHp.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                    .Append(faction.Kills).Append(',').Append(faction.UnitsLost).Append(',')
                    .Append(faction.UnitsSpawned);
            }
        }

        return new LegendaryFingerprint(
            text.ToString(),
            positiveBonusSamples,
            sim.Units.Select(unit => unit.InstanceId).ToArray());
    }

    private static TempDataCopy StaticSpeedsCopy()
    {
        var workspace = new TempDataCopy();
        workspace.EditUnits(units =>
        {
            foreach (var node in units["records"]!.AsArray())
            {
                node!["move_speed"] = 1.0;
            }
        });
        return workspace;
    }

    private static void Act(BattleSimulation sim, FactionId owner, string buildingId)
    {
        Assert.True(sim.TryIssueAction(owner, buildingId, out var message), message);
        StepTicks(sim, 25);
    }

    private static SliceConfig LoadEconomy(GameData data) =>
        data.WithSlice(data.Slice with { StartingGold = 5000, StartingLumber = 1500 }).Slice;

    private static double RunFirstFootmanHitOnGuardian(int fixedDamage, int guardianBaseArmor)
    {
        using var workspace = new TempDataCopy();
        workspace.EditUnits(units =>
        {
            SetFixedDamage(FindUnit(units, "hfoo"), fixedDamage);
            var guardian = FindUnit(units, "h027");
            guardian["armor"] = guardianBaseArmor;
            guardian["hp_regen"] = 0;
        });
        var data = GameDataLoader.LoadFromDirectory(workspace.Path);
        var sim = new BattleSimulation(data.WithSlice(LoadEconomy(data)), seed: 19, enableAi: false);
        Assert.True(sim.TryIssueAction(FactionId.Player, "h000", out _));
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        StepTicks(sim, 25);
        var attacker = Assert.Single(sim.Units, unit => unit.Owner == FactionId.Player && unit.Definition.Id == "hfoo");
        var firstEnemy = Assert.Single(sim.Units, unit => unit.Owner == FactionId.Enemy && unit.Definition.Id == "hfoo");
        sim.ApplySpellDamage(attacker, firstEnemy, 100000);
        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h039", out _));
        StepTicks(sim, 25);
        foreach (var enemy in sim.Units.Where(unit => unit.Owner == FactionId.Enemy).ToArray())
        {
            sim.ApplySpellDamage(attacker, enemy, 100000);
        }

        StepTicks(sim, 1);
        Assert.True(sim.TryIssueAction(FactionId.Enemy, "h036", out _));
        StepTicks(sim, 25);
        var guardian = Assert.Single(sim.Units, unit => unit.Definition.Id == "h027");
        var hpBefore = guardian.MaxHp;
        StepUntil(sim, () => guardian.Hp < guardian.MaxHp, 1500);
        return hpBefore - guardian.Hp;
    }

    private static double Distance(UnitState left, UnitState right)
    {
        var dx = right.X - left.X;
        var dy = right.Y - left.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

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

    private static void SetFixedDamage(JsonObject unit, int damage)
    {
        var dice = unit["attacks"]![0]!["damage"]!.AsObject();
        dice["dice"] = 1;
        dice["sides"] = 1;
        dice["plus"] = damage - 1;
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
}
