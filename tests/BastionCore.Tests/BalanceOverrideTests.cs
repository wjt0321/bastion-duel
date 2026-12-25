using System.Text.Json.Nodes;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Hand-written preset override layer: unit_overrides / building_overrides are
/// applied on top of the generated canonical units.json and buildings.json at
/// load time, so balance edits never touch generated data files.
/// </summary>
public class BalanceOverrideTests
{
    private static readonly GameData Baseline =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static readonly GameData Canonical =
        GameDataLoader.LoadFromDirectory(TestData.DirectoryPath);

    private static GameData LoadEdited(string fileName, Action<JsonObject> edit)
    {
        var workspace = new TempDataCopy();
        workspace.EditProduction(fileName, edit);
        return GameDataLoader.LoadProductionFromDirectory(workspace.Path);
    }

    [Fact]
    public void ProductionLoader_AppliesUnitAndBuildingOverrides()
    {
        var baseHfoo = Baseline.GetUnit("hfoo");
        var baseRif = Baseline.GetUnit("hrif");
        var baseH000 = Baseline.GetBuilding("h000");
        var baseH003 = Baseline.GetBuilding("h003");
        var baseAttack = baseHfoo.PrimaryAttack;

        var data = LoadEdited("human_production.json", node =>
        {
            node["building_overrides"] = JsonNode.Parse("""
            {
              "h000": { "gold_cost": 123, "build_time_seconds": 2.5, "max_hp": 1400, "armor": 7, "armor_type": "large" }
            }
            """);
            node["unit_overrides"] = JsonNode.Parse("""
            {
              "hfoo": {
                "max_hp": 310,
                "armor": 6,
                "armor_type": "medium",
                "move_speed": 300.5,
                "spawn_interval_seconds": 15,
                "bounty_gold": 9,
                "hp_regen": 0.5,
                "attacks": [
                  {
                    "type": "pierce",
                    "damage_dice": 2,
                    "damage_sides": 5,
                    "damage_plus": 30,
                    "cooldown_seconds": 1.2,
                    "range": 120
                  }
                ]
              }
            }
            """);
        });

        var hfoo = data.GetUnit("hfoo");
        Assert.Equal(310, hfoo.MaxHp);
        Assert.Equal(6, hfoo.Armor);
        Assert.Equal(BastionDuel.Core.Rules.ArmorType.Medium, hfoo.ArmorType);
        Assert.Equal(300.5, hfoo.MoveSpeed);
        Assert.Equal(15, hfoo.SpawnIntervalSeconds);
        Assert.Equal(9, hfoo.BountyGold);
        Assert.Equal(0.5, hfoo.HpRegen);
        var attack = hfoo.PrimaryAttack;
        Assert.Equal(BastionDuel.Core.Rules.AttackType.Pierce, attack.Type);
        Assert.Equal(2, attack.Dice);
        Assert.Equal(5, attack.Sides);
        Assert.Equal(30, attack.Plus);
        Assert.Equal(1.2, attack.CooldownSeconds);
        Assert.Equal(120, attack.Range);
        // Fields not mentioned in the override keep their canonical values.
        Assert.Equal(baseAttack.WeaponKind, attack.WeaponKind);
        Assert.Equal(baseAttack.HalfDamageArea, attack.HalfDamageArea);
        Assert.Equal(baseAttack.Targets.ToArray(), attack.Targets.ToArray());

        var h000 = data.GetBuilding("h000");
        Assert.Equal(baseH000.GoldCost + 23, h000.GoldCost);
        Assert.Equal(2.5, h000.BuildTimeSeconds);
        Assert.Equal(1400, h000.MaxHp);
        Assert.Equal(7, h000.Armor);
        Assert.Equal(BastionDuel.Core.Rules.ArmorType.Large, h000.ArmorType);
        Assert.Equal(baseH000.LumberCost, h000.LumberCost);
        Assert.Equal(baseH000.SpawnUnitId, h000.SpawnUnitId);

        // Untouched neighbours keep the canonical definitions.
        var rif = data.GetUnit("hrif");
        Assert.Equal(baseRif.MaxHp, rif.MaxHp);
        Assert.Equal(baseRif.Armor, rif.Armor);
        Assert.Equal(Canonical.GetUnit("hrif").MoveSpeed, rif.MoveSpeed);
        Assert.Equal(baseRif.PrimaryAttack.Plus, rif.PrimaryAttack.Plus);
        Assert.Equal(baseRif.PrimaryAttack.CooldownSeconds, rif.PrimaryAttack.CooldownSeconds);
        Assert.Equal(baseH003, data.GetBuilding("h003"));

        // Other races are untouched by the human preset override.
        var e001 = data.GetUnit("e001");
        Assert.Equal(Baseline.GetUnit("e001").MaxHp, e001.MaxHp);
        Assert.Equal(Baseline.GetUnit("e001").PrimaryAttack.Plus, e001.PrimaryAttack.Plus);
        Assert.Equal(Baseline.GetBuilding("h00S"), data.GetBuilding("h00S"));
    }

    [Fact]
    public void ProductionLoader_AppliesOverridesPerRaceAndNullAttackSlotsKeepCanonical()
    {
        var baseE001 = Baseline.GetUnit("e001");
        var baseZ002 = Baseline.GetUnit("z002");
        var baseH00S = Baseline.GetBuilding("h00S");

        var workspace = new TempDataCopy();
        workspace.EditProduction("nightelf_production.json", node =>
        {
            node["building_overrides"] = JsonNode.Parse("""{ "h00S": { "gold_cost": 160 } }""");
            node["unit_overrides"] = JsonNode.Parse("""
            {
              "e001": { "max_hp": 333, "attacks": [ null ] }
            }
            """);
        });
        workspace.EditProduction("mech_production.json", node =>
        {
            node["building_overrides"] = JsonNode.Parse("""{ "h05T": { "gold_cost": 230 } }""");
            node["unit_overrides"] = JsonNode.Parse("""{ "z002": { "max_hp": 444 } }""");
        });
        var data = GameDataLoader.LoadProductionFromDirectory(workspace.Path);

        var e001 = data.GetUnit("e001");
        Assert.Equal(333, e001.MaxHp);
        Assert.Equal(baseE001.PrimaryAttack.Plus, e001.PrimaryAttack.Plus);
        Assert.Equal(baseE001.PrimaryAttack.CooldownSeconds, e001.PrimaryAttack.CooldownSeconds);
        Assert.Equal(baseE001.PrimaryAttack.Range, e001.PrimaryAttack.Range);
        Assert.Equal(Canonical.GetUnit("e001").MoveSpeed, e001.MoveSpeed);
        Assert.Equal(baseH00S.GoldCost + 10, data.GetBuilding("h00S").GoldCost);
        Assert.Equal(444, data.GetUnit("z002").MaxHp);
        // The replacement override explicitly sets 230 (canonical 220 + 10); real presets may already carry h05T overrides.
        Assert.Equal(230, data.GetBuilding("h05T").GoldCost);
        Assert.Equal(Baseline.GetUnit("hfoo").MaxHp, data.GetUnit("hfoo").MaxHp);
        Assert.Equal(Baseline.GetUnit("hfoo").PrimaryAttack.Plus, data.GetUnit("hfoo").PrimaryAttack.Plus);
        Assert.Equal(baseZ002.PrimaryAttack.Plus, data.GetUnit("z002").PrimaryAttack.Plus);
        Assert.Equal(baseZ002.PrimaryAttack.CooldownSeconds, data.GetUnit("z002").PrimaryAttack.CooldownSeconds);
    }

    [Fact]
    public void ProductionLoader_RejectsInvalidAndOutOfSliceOverrides()
    {
        static void AssertRejected(string fileName, Action<JsonObject> edit)
        {
            using var workspace = new TempDataCopy();
            workspace.EditProduction(fileName, edit);
            Assert.Throws<InvalidDataException>(() =>
                GameDataLoader.LoadProductionFromDirectory(workspace.Path));
        }

        // Unknown/out-of-slice targets.
        AssertRejected("human_production.json", n => n["unit_overrides"] = JsonNode.Parse("""{ "nope": { "max_hp": 300 } }"""));
        AssertRejected("human_production.json", n => n["unit_overrides"] = JsonNode.Parse("""{ "e001": { "max_hp": 300 } }"""));
        AssertRejected("human_production.json", n => n["building_overrides"] = JsonNode.Parse("""{ "nope": { "gold_cost": 1 } }"""));
        AssertRejected("human_production.json", n => n["building_overrides"] = JsonNode.Parse("""{ "h00S": { "gold_cost": 1 } }"""));

        // Unknown fields must not be silently ignored.
        AssertRejected("human_production.json", n => n["unit_overrides"] = JsonNode.Parse("""{ "hfoo": { "maxhp": 300 } }"""));
        AssertRejected("human_production.json", n => n["building_overrides"] = JsonNode.Parse("""{ "h000": { "goldcost": 1 } }"""));

        // Numeric / enum bounds.
        AssertRejected("human_production.json", n => n["unit_overrides"] = JsonNode.Parse("""{ "hfoo": { "max_hp": 0 } }"""));
        AssertRejected("human_production.json", n => n["unit_overrides"] = JsonNode.Parse("""{ "hfoo": { "armor": -1 } }"""));
        AssertRejected("human_production.json", n => n["unit_overrides"] = JsonNode.Parse("""{ "hfoo": { "move_speed": 0 } }"""));
        AssertRejected("human_production.json", n => n["unit_overrides"] = JsonNode.Parse("""{ "hfoo": { "armor_type": "plastic" } }"""));
        AssertRejected("human_production.json", n => n["unit_overrides"] = JsonNode.Parse("""{ "hfoo": { "attacks": [{ "cooldown_seconds": 0 }] } }"""));
        AssertRejected("human_production.json", n => n["unit_overrides"] = JsonNode.Parse("""{ "hfoo": { "attacks": [{ "range": -1 }] } }"""));
        AssertRejected("human_production.json", n => n["unit_overrides"] = JsonNode.Parse("""{ "hfoo": { "attacks": [{ "half_damage_factor": 1.5 }] } }"""));
        AssertRejected("human_production.json", n => n["unit_overrides"] = JsonNode.Parse("""{ "hfoo": { "attacks": [{ "range": 100 }, { "range": 100 }] } }"""));
        AssertRejected("human_production.json", n => n["building_overrides"] = JsonNode.Parse("""{ "h000": { "gold_cost": -1 } }"""));
        AssertRejected("human_production.json", n => n["building_overrides"] = JsonNode.Parse("""{ "h000": { "max_hp": 0 } }"""));
        AssertRejected("human_production.json", n => n["building_overrides"] = JsonNode.Parse("""{ "h000": { "build_time_seconds": -0.5 } }"""));
        AssertRejected("human_production.json", n => n["building_overrides"] = JsonNode.Parse("""{ "h000": { "armor_type": "plastic" } }"""));
        AssertRejected("human_production.json", n => n["unit_overrides"] = JsonNode.Parse("""{ "hfoo": null }"""));
    }

    [Fact]
    public void TechModeOverrides_ApplyOnTopOnlyWhenTechModeEnabled()
    {
        var data = LoadEdited("human_production.json", node =>
        {
            node["tech_mode_overrides"] = JsonNode.Parse("""
            {
              "building_overrides": { "h000": { "gold_cost": 77 } },
              "spawn_interval_seconds_by_building_id": { "h000": 3.5 }
            }
            """);
        });
        var off = new BattleSimulation(data, seed: 1, enableAi: false);
        var on = new BattleSimulation(data, seed: 1, enableAi: false, enableTechMode: true);
        Assert.Equal(Baseline.GetBuilding("h000").GoldCost, off.Data.GetBuilding("h000").GoldCost);
        Assert.Equal(77, on.Data.GetBuilding("h000").GoldCost);
        Assert.Equal(10.0, off.Data.GetRaceSlice("人類").ProductionRules!.SpawnIntervalSecondsByBuildingId["h000"]);
        Assert.Equal(3.5, on.Data.GetRaceSlice("人類").ProductionRules!.SpawnIntervalSecondsByBuildingId["h000"]);
        Assert.Equal(Baseline.GetBuilding("h000").GoldCost, data.GetBuilding("h000").GoldCost);
    }

    [Fact]
    public void ProductionLoader_RejectsTechModeOverridesOutsideSliceAndBadIntervals()
    {
        static void AssertRejected(Action<JsonObject> edit)
        {
            using var workspace = new TempDataCopy();
            workspace.EditProduction("human_production.json", edit);
            Assert.Throws<InvalidDataException>(() =>
                GameDataLoader.LoadProductionFromDirectory(workspace.Path));
        }

        AssertRejected(n => n["tech_mode_overrides"] = JsonNode.Parse("""{ "building_overrides": { "h00S": { "gold_cost": 1 } } }"""));
        AssertRejected(n => n["tech_mode_overrides"] = JsonNode.Parse("""{ "building_overrides": { "h000": { "gold_cost": -1 } } }"""));
        AssertRejected(n => n["tech_mode_overrides"] = JsonNode.Parse("""{ "spawn_interval_seconds_by_building_id": { "h000": 0 } }"""));
        AssertRejected(n => n["tech_mode_overrides"] = JsonNode.Parse("""{ "spawn_interval_seconds_by_building_id": { "h00S": 5 } }"""));
    }
}
