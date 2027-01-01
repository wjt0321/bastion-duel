using System.Text.RegularExpressions;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 86.5 copy-vs-config verification: mechanism text, world hover rows,
/// shop schedule summary and build-cell cost subtitles must match live rules
/// and real shop/lumber-refund values instead of drifted hardcoded numbers.
/// </summary>
public sealed class Iteration86MechanismTextTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
    private static string RepoRoot => Directory.GetParent(TestData.DirectoryPath)!.FullName;

    private static BattleSimulation NewSim(string race = "人類", bool tech = false) =>
        new(Production, seed: 8605, enableAi: false, enableTechMode: tech, playerRace: race, enemyRace: race);

    [Fact]
    public void NorthFrostLauncher_CopyMatches16sAnd65sConfigNotOld12s10s()
    {
        var north = Production.GetRaceSlice("北方").ProductionRules!.NorthRules!;
        var text = MechanismTextLogic.NorthMechanismFor("h048", north)!;
        var rule = north.FrostLauncher;

        Assert.Equal(16.0, rule.CooldownSeconds, 6);
        Assert.Equal(6.5, rule.FreezeSeconds, 6);
        Assert.Contains($"每 {rule.CooldownSeconds:0.#} 秒", text);
        Assert.Contains($"冻结 {rule.FreezeSeconds:0.#} 秒", text);
        Assert.Contains($"{rule.Damage:0.#} 点直接伤害", text);
        Assert.DoesNotContain("每 12 秒", text);
        Assert.DoesNotContain("冻结 10 秒", text);
    }

    [Fact]
    public void NorthGreaterFrostLauncher_CopyMatches24s8s7s25sConfig()
    {
        var north = Production.GetRaceSlice("北方").ProductionRules!.NorthRules!;
        var text = MechanismTextLogic.NorthMechanismFor("h03L", north)!;
        var rule = north.GreaterFrostLauncher;

        Assert.Contains($"每 {rule.CooldownSeconds:0.#} 秒", text);
        Assert.Contains($"冻结 {rule.FreezeSeconds:0.#} 秒", text);
        Assert.Contains($"冻结 {rule.SplashFreezeSeconds:0.#} 秒", text);
        Assert.Contains($"英雄 {rule.SplashFreezeHeroSeconds:0.#} 秒", text);
        Assert.Contains($"{rule.SplashRadius:0} 范围", text);
        Assert.DoesNotContain("每 22 秒", text);
        Assert.DoesNotContain("英雄 3 秒", text);
        Assert.DoesNotContain("12 秒", text);
    }

    [Fact]
    public void NorthWinterOrb_CopyMatchesAirStun5AndGroundRoot8()
    {
        var north = Production.GetRaceSlice("北方").ProductionRules!.NorthRules!;
        var text = MechanismTextLogic.NorthMechanismFor("h03O", north)!;
        var rule = north.WinterOrb;

        Assert.Equal(5.0, rule.OrbAirStunSeconds, 6);
        Assert.Equal(8.0, rule.OrbGroundRootSeconds, 6);
        Assert.Contains($"眩晕 {rule.OrbAirStunSeconds:0.#} 秒（英雄 {rule.OrbAirHeroStunSeconds:0.#} 秒）", text);
        Assert.Contains($"定身 {rule.OrbGroundRootSeconds:0.#} 秒（英雄 {rule.OrbGroundRootHeroSeconds:0.#} 秒）", text);
        Assert.Contains($"降低 {rule.OrbSlowFactor * 100:0.#}%", text);
        Assert.DoesNotContain("眩晕 8 秒（英雄 4 秒）", text);
        Assert.DoesNotContain("定身 15 秒", text);
        Assert.DoesNotContain("3.75", text);
    }

    [Fact]
    public void NorthMushroom_CopyMatchesLiveConfig()
    {
        var north = Production.GetRaceSlice("北方").ProductionRules!.NorthRules!;
        var text = MechanismTextLogic.NorthMechanismFor("h047", north)!;
        var rule = north.FrozenMushroom;

        Assert.Contains($"每 {rule.CooldownSeconds:0.#} 秒", text);
        Assert.Contains($"{rule.Damage:0.#} 点法术伤害", text);
        Assert.Contains($"眩晕 {rule.StunSeconds:0.#} 秒（英雄 {rule.HeroStunSeconds:0.#} 秒）", text);
    }

    [Fact]
    public void SkullTemple_CopyShows12s10PercentGeneralAndPopulationCap()
    {
        var undead = Production.GetRaceSlice("不死").ProductionRules!.UndeadRules!;
        var rule = undead.SkullTemple;
        var text = MechanismTextLogic.SkullTempleMechanism(rule, 16);

        Assert.Contains($"每 {rule.CooldownSeconds:0.#} 秒", text);
        Assert.Contains($"{rule.GeneralChancePercent:0.#}% 概率为骷髅将军", text);
        Assert.Contains($"{rule.StandardPoolUnitIds.Count} 种标准骷髅池", text);
        Assert.Contains("16）", text);
        Assert.Contains("无可用尸体时保持就绪不耗冷却", text);
        Assert.Contains("初始延迟 12 秒", text);
    }

    [Fact]
    public void DecayCity_CopyShows10DpsMoveSlow10NoStackAndNonMechanical()
    {
        var undead = Production.GetRaceSlice("不死").ProductionRules!.UndeadRules!;
        var text = MechanismTextLogic.DecayCityMechanism(undead.DecayCity);

        Assert.Contains("每秒 10", text);
        Assert.Contains("降低移速 10%", text);
        Assert.Contains("不叠加", text);
        Assert.Contains("非机械", text);
        Assert.DoesNotContain("降低攻速", text);
    }

    [Fact]
    public void CoralStatueAndWellOfPain_CopiesMatchRules()
    {
        var coral = Production.GetRaceSlice("納迦").ProductionRules!.NagaRules!.CoralStatue;
        var coralText = MechanismTextLogic.CoralStatueMechanism(coral);
        Assert.Contains("全图生效", coralText);
        Assert.Contains($"{coral.UnitHpRegenPerSecond:0.#} 生命", coralText);
        Assert.Contains($"{coral.BuildingHpRegenPerSecond:0.#} 生命", coralText);
        Assert.Contains("线性叠加", coralText);
        Assert.DoesNotContain("光环范围内", coralText);

        var well = Production.GetRaceSlice("墮落").ProductionRules!.FallenRules!.WellOfPain;
        var wellText = MechanismTextLogic.WellOfPainMechanism(well.CooldownSeconds, well.Damage);
        Assert.Contains("每 4 秒", wellText);
        Assert.Contains("200 点法术伤害", wellText);
        Assert.Contains("不耗冷却", wellText);
    }

    [Fact]
    public void TreasuryVaultAndNuclearLauncher_HaveSpecificCopyWithoutGenericPhrases()
    {
        var vault = MechanismTextLogic.TreasuryVaultMechanism();
        Assert.Contains("查表", vault);
        Assert.Contains("×1.25", vault);
        Assert.Contains("科技 3 级", vault);
        Assert.DoesNotContain("光环增幅", vault);

        var nuclear = MechanismTextLogic.NuclearLauncherMechanism();
        Assert.Contains("核战模式", nuclear);
        Assert.Contains($"每 {BattleSimulation.NuclearStrikeCooldownSeconds:0.#} 秒", nuclear);
        Assert.Contains($"{BattleSimulation.NuclearBlastDamagePerRing * 3:0} 基准", nuclear);
        Assert.Contains("不再扣商店库存", nuclear);
        Assert.DoesNotContain("光环增幅", nuclear);
    }

    [Fact]
    public void IncomeContributionAndHornMana_TextUseRealIntervalAndThresholds()
    {
        Assert.Equal("+7.5 金/5秒", MechanismTextLogic.IncomeContributionText(1.5, 5.0));
        Assert.Equal("+2 金/10秒", MechanismTextLogic.IncomeContributionText(0.2, 10.0));

        var horn = MechanismTextLogic.HornManaText(8.5, BattleSimulation.HornMaxMana, BattleSimulation.HornManaCost);
        Assert.Contains("8.5/10", horn);
        Assert.Contains("≥7 蓝", horn);
        Assert.DoesNotContain("满蓝", horn);
    }

    [Fact]
    public void ShopSchedule_ReadsRealSupplyTable120And600Not300()
    {
        var sim = NewSim("人類");
        Assert.Equal(120, sim.GetShopFirstSaleSeconds("I008"));
        Assert.Equal(60, sim.GetShopRefillSeconds("I008"));
        Assert.Equal(600, sim.GetShopFirstSaleSeconds("I007"));
        Assert.Equal(60, sim.GetShopRefillSeconds("I007"));

        var summary = MechanismTextLogic.ShopScheduleSummary(
            sim.GetShopFirstSaleSeconds("I008"),
            sim.GetShopRefillSeconds("I008"),
            sim.GetShopFirstSaleSeconds("I007"),
            sim.GetShopRefillSeconds("I007"));
        Assert.Equal("双倍攻击 120秒首架、60秒补货，四倍攻击 600秒首架、60秒补货", summary);
        Assert.DoesNotContain("300秒", summary);
    }

    [Fact]
    public void CostSubtitles_AnnounceZeroLumberAndCompletionRefundConsistentlyWithCore()
    {
        Assert.Equal("250金·0木（完工返250木）", MechanismTextLogic.CellCostTagText(250, 0, 250, "步兵营"));
        Assert.Equal("250金·0木·神殿", MechanismTextLogic.CellCostTagText(250, 0, 0, "神殿"));
        Assert.Equal("350金100木（返250木）", MechanismTextLogic.CellCostTagText(350, 100, 250, "兵营"));
        Assert.Equal("350 金 + 0 木（完工返 175 木）", MechanismTextLogic.CostDetailText(350, 0, 175));

        var sim = NewSim("人類", tech: true);
        var slice = sim.PlayerSlice;
        var refundedAny = false;
        foreach (var id in slice.Buildings)
        {
            var definition = Production.GetBuilding(id);
            var expectedRefund = sim.GetLumberRefund(definition);
            Assert.Equal(expectedRefund, BattleSimulation.ComputeLumberRefund(slice, definition));
            if (definition.LumberCost <= 0 && expectedRefund > 0)
            {
                refundedAny = true;
                var tag = MechanismTextLogic.CellCostTagText(definition.GoldCost, definition.LumberCost, expectedRefund, "标签");
                Assert.Contains("0木", tag);
                Assert.Contains($"完工返{expectedRefund}木", tag);
            }
        }

        Assert.True(refundedAny, "tech mode must include at least one zero-lumber building with completion refund");
    }

    [Fact]
    public void ManaRuneAndMine_PurchaseAndItemCopyMatchActualEffects()
    {
        var sim = NewSim("人類");
        sim.Player.Gold = 5000;
        // I00E first sale is at 60s in ShopSupplies; advance past first-sale gate before buying.
        SimHarness.StepTicks(sim, sim.GetShopFirstSaleSeconds("I00E") * 25);
        Assert.True(sim.TryPlayerBuyPassiveItem("I00E", out var manaMsg), manaMsg);
        Assert.Contains("仅号角回蓝", manaMsg);
        Assert.DoesNotContain("友方建筑回蓝", manaMsg);

        var shopSource = File.ReadAllText(Path.Combine(RepoRoot, "src", "CastleGame", "ItemShopPanel.cs"));
        Assert.Contains("单体追踪弹", shopSource);
        Assert.Contains("仅号角回蓝速度 +12%", shopSource);
        Assert.DoesNotContain("友方建筑回蓝 +12%", shopSource);
        Assert.Contains("不含法术与建筑", shopSource);
        Assert.Contains("widgets.DescLabel.Text = HoverTextFormatter.ToBbcode(description, descColor);", shopSource);
        Assert.DoesNotContain("一次性永久加成", shopSource);
    }

    [Fact]
    public void AllTenRacesFunctionalBuildings_HaveDedicatedMechanismCaseNoFallbackNeeded()
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot, "src", "CastleGame", "ProductionHudCatalog.cs"));
        var start = source.IndexOf("private static string MechanismFor", StringComparison.Ordinal);
        var end = source.IndexOf("private static string UnitStatsLine", start, StringComparison.Ordinal);
        Assert.True(start >= 0 && end > start);
        var methodBody = source[start..end];
        var coveredIds = Regex.Matches(methodBody, "\"([^\"]+)\"\\s*=>")
            .Select(m => m.Groups[1].Value)
            .ToHashSet(StringComparer.Ordinal);

        var missing = new List<string>();
        foreach (var race in new[] { "人類", "夜精靈", "機械", "獸人", "北方", "精靈", "納迦", "混亂", "不死", "墮落" })
        {
            var slice = Production.GetRaceSlice(race);
            foreach (var id in slice.Buildings)
            {
                var def = Production.GetBuilding(id);
                if (def.SpawnUnitId is { Length: > 0 })
                {
                    continue;
                }

                if (!coveredIds.Contains(id))
                {
                    missing.Add($"{race}:{id}");
                }
            }
        }

        Assert.True(missing.Count == 0, "functional buildings missing MechanismFor entry: " + string.Join(", ", missing));
    }
}
