using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using Xunit;

namespace BastionDuel.Core.Tests;

public class GameDataTests
{
    [Fact]
    public void Load_ReadsAllCanonicalRecordsAndTheSlicePreset()
    {
        var data = TestData.Load();

        Assert.Equal(165, data.Buildings.Count);
        Assert.Equal(131, data.Units.Count);
        Assert.Equal("bastionduel.mvp.human.v2", data.Slice.Schema);
        Assert.Equal(15, data.Slice.AbilityRules.Count);
        Assert.Equal(
            new[] { "h000", "h003", "h039", "h036", "h006", "h015", "h004", "h05D", "h0A1" },
            data.Slice.Buildings);
        Assert.Equal(new[] { "h000", "h003", "h006", "h015", "h004" }, data.Slice.AiEconomy.OpeningBuildPool);
        Assert.Equal(new[] { "h039", "h05D", "h0A1" }, data.Slice.AiEconomy.GrowthUpgradeIds);
        Assert.Equal(new[] { "h036" }, data.Slice.AiEconomy.LateUpgradeIds);
        Assert.Equal(3200.0, data.Slice.LaneEconomy.ClaimCenterX, precision: 12);
        Assert.Equal(1000.0, data.Slice.LaneEconomy.ClaimHalfWidth, precision: 12);
        Assert.Equal(0.05, data.Slice.LaneEconomy.DominanceIncomeBonus, precision: 12);
        Assert.Equal(4, data.Slice.BuildingSlots);
        Assert.Equal(208.0, data.Slice.BuildingPlacement.Width, precision: 12);
        Assert.Equal(84.0, data.Slice.BuildingPlacement.Height, precision: 12);
        Assert.Equal(new PlacementZoneConfig(264, 128, 716, 286), data.Slice.BuildingPlacement.PlayerTop);
        Assert.Equal(new PlacementZoneConfig(264, 676, 716, 176), data.Slice.BuildingPlacement.PlayerBottom);
        Assert.Equal(new PlacementZoneConfig(1900, 128, 716, 286), data.Slice.BuildingPlacement.EnemyTop);
        Assert.Equal(new PlacementZoneConfig(1900, 676, 716, 176), data.Slice.BuildingPlacement.EnemyBottom);

        // The second 2026-12-17 playtest raised the 1v1 opening tempo without
        // touching building costs, unit stats or the income formula. Castle HP
        // and the 30-second grace period remain deliberate slice values.
        Assert.Equal(500, data.Slice.StartingGold);
        Assert.Equal(125, data.Slice.StartingLumber);
        Assert.Equal(1.25, data.Slice.BaseIncomeRate, precision: 12);
        Assert.Equal(10.0, data.Slice.IncomeIntervalSeconds, precision: 12);
        Assert.Equal(14000, data.Slice.Castle.MaxHp);

        Assert.Equal(0.2, data.Slice.IncomeFactorByKind["Wc"], precision: 12);
        Assert.Equal(0.2, data.Slice.IncomeFactorByKind["EC"], precision: 12);
        Assert.Equal(0.18, data.Slice.IncomeFactorByKind["oC"], precision: 12);
        Assert.Equal(1.0, data.Slice.LumberRefundFactorByKind["Wc"], precision: 12);
        Assert.Equal(1.0, data.Slice.LumberRefundFactorByKind["EC"], precision: 12);
        Assert.Equal(0.75, data.Slice.LumberRefundFactorByKind["oC"], precision: 12);
        Assert.Contains("h036", data.Slice.LumberRefundExemptBuildingIds);
        Assert.DoesNotContain("h039", data.Slice.LumberRefundExemptBuildingIds);
        Assert.True(data.Slice.SpawnImmediatelyOnCompletion);
        Assert.Equal(5.0, data.Slice.FirstAiActionDelaySeconds, precision: 12);
        Assert.Equal(0.5, data.Slice.AiDecisionIntervalSeconds, precision: 12);
        Assert.NotEmpty(data.Slice.Notes);

        Assert.Equal("hcas", data.Slice.Castle.Id);
        Assert.Equal("主堡", data.Slice.Castle.Name);
        Assert.Equal(5, data.Slice.Castle.Armor);
        Assert.Equal(ArmorType.Fort, data.Slice.Castle.ArmorType);
        Assert.Equal(0.5, data.Slice.Castle.HpRegenPerSecond, precision: 12);
        Assert.Equal(30.0, data.Slice.Castle.InvulnerableSeconds, precision: 12);
    }

    [Fact]
    public void Load_SliceBuildingsMatchTheirCanonicalCostsAndUpgradeChain()
    {
        var data = TestData.Load();

        AssertBuilding(data, "h000", "軍營", "Wc", 100, 0, null, "hfoo");
        AssertBuilding(data, "h003", "執槍手訓練營", "Wc", 140, 0, null, "hrif");
        AssertBuilding(data, "h039", "據點", "EC", 175, 0, "h000", "h03A");
        AssertBuilding(data, "h036", "永恆守護", "EC", 475, 375, "h039", "h027");
        AssertBuilding(data, "h006", "火法師塔", "Wc", 290, 0, null, "h013");
        AssertBuilding(data, "h015", "獅鷲岩", "Wc", 250, 0, null, "h016");
        AssertBuilding(data, "h004", "武器實驗室", "oC", 210, 0, null, "hmtm");
        AssertBuilding(data, "h05D", "女砲手大廳", "EC", 180, 0, "h003", "h0A2");
        AssertBuilding(data, "h0A1", "神槍手大廳", "EC", 160, 0, "h003", "h05C");

        foreach (var id in data.Slice.Buildings)
        {
            var building = data.GetBuilding(id);
            Assert.Equal(1.0, building.BuildTimeSeconds, precision: 12);
            Assert.Equal(5, building.Armor);
            Assert.Equal(ArmorType.Fort, building.ArmorType);
            Assert.Equal("人類", building.Race);
        }
    }

    [Fact]
    public void Load_SliceUnitsMatchTheirCanonicalCombatValues()
    {
        var data = TestData.Load();

        AssertUnit(data, "hfoo", "步兵", 250, 4, ArmorType.Large, 270, 20, 3, 0.25,
            AttackType.Normal, 1, 2, 24, 1.35, 90);
        AssertUnit(data, "hrif", "執槍手", 270, 0, ArmorType.Medium, 270, 22, 4, 0.25,
            AttackType.Pierce, 1, 5, 31, 1.5, 500);
        AssertUnit(data, "h03A", "守護者", 575, 7, ArmorType.Large, 250, 28, 8, 1.75,
            AttackType.Normal, 1, 16, 44, 1.35, 90);
        AssertUnit(data, "h027", "永恆守護者", 1500, 8, ArmorType.Large, 250, 52, 22, 1.5,
            AttackType.Normal, 1, 1, 124, 1.35, 90);
        AssertUnit(data, "h013", "火法師", 525, 4, ArmorType.Large, 260, 29, 8, 1.0,
            AttackType.Magic, 1, 9, 61, 1.4, 400);
        AssertUnit(data, "h016", "狮鹫骑士", 500, 2, ArmorType.Medium, 320, 27, 7, 1.0,
            AttackType.Magic, 1, 6, 44, 2.0, 450, attackCount: 1);
        AssertUnit(data, "hmtm", "迫擊砲", 280, 0, ArmorType.Small, 270, 25, 6, 0.25,
            AttackType.Siege, 1, 13, 67, 3.5, 1000, attackCount: 1);
        AssertUnit(data, "h0A2", "重砲手", 500, 3, ArmorType.Medium, 285, 31, 9, 0.25,
            AttackType.Pierce, 1, 41, 59, 1.5, 550, attackCount: 1);
        AssertUnit(data, "h05C", "神槍手", 450, 1, ArmorType.Medium, 240, 30, 9, 0.25,
            AttackType.Pierce, 1, 33, 42, 1.0, 800, attackCount: 2);

        // The hrif armor cell is blank; the loader reads it as zero armor points
        // while keeping its medium armor type.
        Assert.Equal(0, data.GetUnit("hrif").Armor);
    }

    [Fact]
    public void Load_ExportsTargetTypesEnabledWeaponsAndSupportedPassives()
    {
        var data = TestData.Load();

        var gryphon = data.GetUnit("h016");
        Assert.True(gryphon.IsFlying);
        Assert.Equal("air", gryphon.TargetType);
        Assert.Equal("fly", gryphon.MoveType);
        Assert.Equal(14, data.Units.Values.Count(unit => unit.IsFlying));
        var sliceUnits = data.Slice.Buildings.Select(id => data.GetBuilding(id).SpawnUnitId!).ToArray();
        Assert.Equal(9, sliceUnits.Length);
        Assert.Single(sliceUnits, id => data.GetUnit(id).IsFlying);
        Assert.Single(gryphon.Attacks); // weapsOn=1: only the magic primary is enabled
        var bash = Assert.Single(gryphon.Passives);
        Assert.Equal("A05K", bash.AbilityId);
        Assert.Equal("AHbh", bash.Code);
        Assert.Equal(15, bash.ChancePercent, precision: 12);
        Assert.Equal(25, bash.BonusDamage, precision: 12);
        Assert.Equal(2.0, bash.DurationSeconds, precision: 12);
        Assert.True(bash.AppliesTo("ground"));
        Assert.False(bash.AppliesTo("air"));

        var mortar = data.GetUnit("hmtm");
        Assert.False(mortar.IsFlying);
        Assert.Equal("ground", mortar.TargetType);
        var mortarAttack = Assert.Single(mortar.Attacks);
        Assert.Equal("artillery", mortarAttack.WeaponKind);
        Assert.Equal(250, mortarAttack.MinRange, precision: 12);
        Assert.Equal(25, mortarAttack.FullDamageArea, precision: 12);
        Assert.Equal(130, mortarAttack.HalfDamageArea, precision: 12);
        Assert.Equal(220, mortarAttack.QuarterDamageArea, precision: 12);
        Assert.Equal(0.5, mortarAttack.HalfDamageFactor, precision: 12);
        Assert.Equal(0.2, mortarAttack.QuarterDamageFactor, precision: 12);
        Assert.Contains("ground", mortarAttack.Targets);
        Assert.DoesNotContain("air", mortarAttack.Targets);

        var heavy = data.GetUnit("h0A2");
        var heavyAttack = Assert.Single(heavy.Attacks);
        Assert.Equal(50, heavyAttack.FullDamageArea, precision: 12);
        Assert.Equal(120, heavyAttack.HalfDamageArea, precision: 12);
        Assert.Equal(180, heavyAttack.QuarterDamageArea, precision: 12);
        Assert.Equal(0.65, heavyAttack.HalfDamageFactor, precision: 12);
        Assert.Equal(0.25, heavyAttack.QuarterDamageFactor, precision: 12);
        var heavyCrit = Assert.Single(heavy.Passives);
        Assert.Equal("AOcr", heavyCrit.Code);
        Assert.Equal(20, heavyCrit.ChancePercent, precision: 12);
        Assert.Equal(2, heavyCrit.Multiplier, precision: 12);

        var sniper = data.GetUnit("h05C");
        Assert.True(sniper.Attacks.Count == 2); // weapsOn=3: air-only main and structure-only secondary
        Assert.Equal(new[] { "air" }, sniper.Attacks[0].Targets);
        Assert.Contains("structure", sniper.Attacks[1].Targets);
        Assert.DoesNotContain("ground", sniper.Attacks[1].Targets);
        var sniperCrit = Assert.Single(sniper.Passives);
        Assert.Equal("A06F", sniperCrit.AbilityId);
        Assert.Equal(40, sniperCrit.ChancePercent, precision: 12);
        Assert.Equal(3, sniperCrit.Multiplier, precision: 12);
        Assert.True(sniperCrit.AppliesTo("air"));
        Assert.False(sniperCrit.AppliesTo("ground"));

        var rifleCrit = Assert.Single(data.GetUnit("hrif").Passives);
        Assert.Equal("A02L", rifleCrit.AbilityId);
        Assert.Equal(10, rifleCrit.ChancePercent, precision: 12);
        Assert.Equal(1.5, rifleCrit.Multiplier, precision: 12);
        // AEev now maps to UnitDefinition.Abilities.Evasions, not UnitPassiveDefinition.
        Assert.Empty(data.GetUnit("hfoo").Passives);
        Assert.Single(data.GetUnit("hfoo").Abilities.Evasions);
    }

    [Fact]
    public void Load_DamageMatrixMatchesTheLockedTableForEveryPair()
    {
        var data = TestData.Load();
        var pairCount = 0;

        foreach (var attack in Enum.GetValues<AttackType>())
        {
            foreach (var armor in Enum.GetValues<ArmorType>())
            {
                Assert.Equal(
                    DamageTable.GetMultiplier(attack, armor),
                    data.Damage.GetMultiplier(attack, armor),
                    precision: 6);
                Assert.Equal(
                    DamageTable.GetMultiplier(attack, armor),
                    data.GetDamageMultiplier(attack, armor),
                    precision: 6);
                pairCount++;
            }
        }

        Assert.Equal(56, pairCount);
    }

    [Fact]
    public void Load_ToleratesIncompleteSecondaryWeaponsOutsideTheSlice()
    {
        var data = TestData.Load();

        // h06U's blank tree-targeting secondary row is not a usable M1 attack.
        // Loading the canonical set must not fail because of such optional rows.
        Assert.NotEmpty(data.GetUnit("h06U").Attacks);
        Assert.All(data.Units.Values, unit => Assert.NotEmpty(unit.Attacks));
    }

    [Fact]
    public void WithSlice_ValidatesAndKeepsCanonicalContent()
    {
        var data = TestData.Load();
        var changed = data.WithSlice(data.Slice with { StartingGold = 1234 });

        Assert.Equal(1234, changed.Slice.StartingGold);
        Assert.Equal(500, data.Slice.StartingGold);
        Assert.Equal(131, changed.Units.Count);
        Assert.Equal(165, changed.Buildings.Count);
    }

    [Fact]
    public void WithSlice_RejectsAiEconomyWithInvalidStageLinks()
    {
        var data = TestData.Load();

        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                AiEconomy = data.Slice.AiEconomy with
                {
                    OpeningBuildPool = new[] { "h000", "h039" },
                },
            }));

        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                AiEconomy = data.Slice.AiEconomy with
                {
                    OpeningBuildPool = new[] { "h003", "h006", "h015" },
                },
            }));

        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                AiEconomy = data.Slice.AiEconomy with
                {
                    LateUpgradeIds = new[] { "h039" },
                },
            }));

        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                AiEconomy = data.Slice.AiEconomy with
                {
                    OpeningBuildPool = new[] { "h000", "h000" },
                },
            }));
    }

    [Fact]
    public void WithSlice_RejectsInvalidLaneEconomySettings()
    {
        var data = TestData.Load();

        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                LaneEconomy = data.Slice.LaneEconomy with { ClaimHalfWidth = 0 },
            }));

        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                LaneEconomy = data.Slice.LaneEconomy with { DominanceIncomeBonus = -0.01 },
            }));

        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                LaneEconomy = data.Slice.LaneEconomy with { ClaimCenterX = double.NaN },
            }));
    }

    [Fact]
    public void WithSlice_RejectsInvalidBuildingPlacementSettings()
    {
        var data = TestData.Load();
        var placement = data.Slice.BuildingPlacement;

        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                BuildingPlacement = placement with { Width = 0 },
            }));
        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                BuildingPlacement = placement with { Height = double.NaN },
            }));
        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                BuildingPlacement = placement with
                {
                    PlayerBottom = placement.PlayerBottom with { Height = placement.Height - 1 },
                },
            }));
        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                BuildingPlacement = placement with
                {
                    EnemyTop = placement.EnemyTop with { X = double.NegativeInfinity },
                },
            }));
    }

    [Fact]
    public void WithSlice_RejectsInvalidAbilityRules()
    {
        var data = TestData.Load();

        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                AbilityRules = new Dictionary<string, AbilityRuleConfig>(data.Slice.AbilityRules)
                {
                    ["A03G"] = data.Slice.AbilityRules["A03G"] with { MoveSpeedFactor = 0 },
                },
            }));

        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                AbilityRules = new Dictionary<string, AbilityRuleConfig>(data.Slice.AbilityRules)
                {
                    ["A0AH"] = data.Slice.AbilityRules["A0AH"] with { SpellDamageFactor = double.NaN },
                },
            }));
    }

    [Fact]
    public void Load_ParsesH016DamageLossAsInertSingleTargetContract()
    {
        var data = TestData.Load();
        var gryphon = data.GetUnit("h016");
        var attack = Assert.Single(gryphon.Attacks);
        Assert.Equal("missile", attack.WeaponKind);
        Assert.Equal(1, attack.TargetCount);
        Assert.Equal(0.2, attack.DamageLoss, precision: 12);
        Assert.Contains("ground", attack.Targets);
        Assert.Contains("air", attack.Targets);
        // Only the enabled primary remains; its parsed damage_loss is a
        // multi-hit contract that the single-target missile does not consume.
        Assert.Equal("A01B", Assert.Single(gryphon.Abilities.OnAttackSpells).AbilityId);
        Assert.Equal("A0C8", Assert.Single(data.GetUnit("h013").Abilities.OnAttackSpells).AbilityId);
    }

    [Fact]
    public void Load_ParsesRemainingEternalGuardianRulesAndLazyMarkers()
    {
        var data = TestData.Load();
        var rules = data.GetUnit("h027").Abilities;
        Assert.Equal("A0AH", rules.SpellResistance!.AbilityId);
        Assert.Equal(0.30, rules.SpellResistance.SpellDamageFactor, precision: 12);
        Assert.Equal("A0DY", rules.FlatDamage!.AbilityId);
        Assert.Equal(35.0, rules.FlatDamage.FlatReduction, precision: 12);
        Assert.Equal(15.0, rules.FlatDamage.MinimumDamage, precision: 12);
        Assert.Equal("A0DW", rules.ArmorAura!.AbilityId);
        Assert.Equal(600.0, rules.ArmorAura.Radius, precision: 12);
        Assert.Equal(5.0, rules.ArmorAura.ArmorBonus, precision: 12);
        Assert.Equal("B02R", rules.ArmorAura.BuffId);
        Assert.Equal(new[] { "A0DX" }, rules.VisualOnlyAbilityIds);
        Assert.Equal(new[] { "A06V", "A070", "A07H" }, rules.ScriptMarkerAbilityIds);
        Assert.Equal(15, data.Slice.AbilityRules.Count);
        Assert.DoesNotContain("h06U", data.Slice.Buildings);
        Assert.Empty(rules.Periodics);
        Assert.Empty(rules.OnAttackSpells);
        Assert.Empty(rules.Passives);
    }

    private static void AssertBuilding(
        GameData data,
        string id,
        string name,
        string kind,
        int gold,
        int lumber,
        string? previous,
        string spawnUnit)
    {
        var building = data.GetBuilding(id);
        Assert.Equal(name, building.Name);
        Assert.Equal(kind, building.Kind);
        Assert.Equal(gold, building.GoldCost);
        Assert.Equal(lumber, building.LumberCost);
        Assert.Equal(previous, building.PreviousBuildingId);
        Assert.Equal(spawnUnit, building.SpawnUnitId);
    }

    private static void AssertUnit(
        GameData data,
        string id,
        string name,
        int hp,
        int armor,
        ArmorType armorType,
        double moveSpeed,
        double spawnInterval,
        int bounty,
        double hpRegen,
        AttackType attackType,
        int dice,
        int sides,
        int plus,
        double cooldown,
        double range,
        int attackCount = 1)
    {
        var unit = data.GetUnit(id);
        Assert.Equal(name, unit.Name);
        Assert.Equal(hp, unit.MaxHp);
        Assert.Equal(armor, unit.Armor);
        Assert.Equal(armorType, unit.ArmorType);
        Assert.Equal(moveSpeed, unit.MoveSpeed, precision: 12);
        Assert.Equal(spawnInterval, unit.SpawnIntervalSeconds, precision: 12);
        Assert.Equal(bounty, unit.BountyGold);
        Assert.Equal(hpRegen, unit.HpRegen, precision: 12);
        Assert.Equal(attackCount, unit.Attacks.Count);
        var attack = unit.PrimaryAttack;
        Assert.Equal(attackType, attack.Type);
        Assert.Equal(dice, attack.Dice);
        Assert.Equal(sides, attack.Sides);
        Assert.Equal(plus, attack.Plus);
        Assert.Equal(cooldown, attack.CooldownSeconds, precision: 12);
        Assert.Equal(range, attack.Range, precision: 12);
    }
}
