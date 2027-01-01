using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Iteration 86.6 regression tests: wood tier subtitles vs real dual-tier exchange,
/// food quota vs army population cap copy, grace temple population retry window
/// (without probability re-rolling), tactical strike button/tooltip/help numbers,
/// first-construction copy, encyclopedia tech-mode intervals and top-bar spacing.
/// </summary>
public sealed class Iteration86UxConsistencyTests
{
    private static readonly GameData Production = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
    private static string RepoRoot => Directory.GetParent(TestData.DirectoryPath)!.FullName;

    private static string ReadSource(string relativePath) =>
        File.ReadAllText(Path.Combine(RepoRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));

    [Fact]
    public void WoodSubtitle_MatchesRealCoreExchangeOutcomes()
    {
        // Dual-tier snapshot: Gold 2100 > 2000 and Lumber 100 < 550 satisfies both guards.
        var dual = NewWoodSim(2100, 100);
        Assert.True(dual.TryPlayerPurchaseWood(out var dualMessage));
        Assert.Equal(2100 - 1000, dual.Player.Gold);
        Assert.Equal(100 + 2000, dual.Player.Lumber);
        Assert.Contains("250金→500木", dualMessage);
        Assert.Contains("750金→1500木", dualMessage);

        var onlyFirst = NewWoodSim(1200, 200);
        Assert.True(onlyFirst.TryPlayerPurchaseWood(out _));
        Assert.Equal(1200 - 250, onlyFirst.Player.Gold);
        Assert.Equal(200 + 500, onlyFirst.Player.Lumber);

        // Wood 800 is >= 550 so tier 1 fails, while tier 2 passes.
        var onlySecond = NewWoodSim(2100, 800);
        Assert.True(onlySecond.TryPlayerPurchaseWood(out _));
        Assert.Equal(2100 - 750, onlySecond.Player.Gold);
        Assert.Equal(800 + 1500, onlySecond.Player.Lumber);

        var none = NewWoodSim(1000, 100);
        Assert.False(none.TryPlayerPurchaseWood(out _));
        Assert.Equal(1000, none.Player.Gold);
        Assert.Equal(100, none.Player.Lumber);

        Assert.Equal("双档齐发:-1000金→+2000木", MechanismTextLogic.WoodPurchaseSubtitle(true, true));
        Assert.Equal("250金→500木(金>1000)", MechanismTextLogic.WoodPurchaseSubtitle(true, false));
        Assert.Equal("750金→1500木(金>2000)", MechanismTextLogic.WoodPurchaseSubtitle(false, true));
        Assert.Contains("木<550", MechanismTextLogic.WoodPurchaseSubtitle(false, false));

        var ruleSummary = MechanismTextLogic.WoodPurchaseRuleSummary();
        Assert.Contains("250 金", ruleSummary);
        Assert.Contains("750 金", ruleSummary);
        Assert.Contains("1000 金", ruleSummary);
        Assert.Contains("2000 木", ruleSummary);
        Assert.Contains("同一快照", ruleSummary);

        // Subtitles must stay well inside the 176 px subtitle budget (12px font).
        foreach (var subtitle in new[]
                 {
                     MechanismTextLogic.WoodPurchaseSubtitle(true, true),
                     MechanismTextLogic.WoodPurchaseSubtitle(true, false),
                     MechanismTextLogic.WoodPurchaseSubtitle(false, true),
                     MechanismTextLogic.WoodPurchaseSubtitle(false, false),
                     MechanismTextLogic.FoodToolSubtitle(0, 2, 1000),
                 })
        {
            Assert.True(subtitle.Length <= 18, $"Subtitle too long for tool cell: {subtitle}");
        }
    }

    [Fact]
    public void WoodAndFoodHud_ProductionCatalogAndMainUseConsistentCopy()
    {
        Assert.Contains("配额", MechanismTextLogic.FoodToolSubtitle(1, 2, 1000));
        Assert.Contains("1000金", MechanismTextLogic.FoodToolSubtitle(1, 2, 1000));
        var quotaText = MechanismTextLogic.FoodToolQuotaSectionText();
        Assert.Contains("传说建筑", quotaText);
        Assert.Contains("兵口", quotaText);
        Assert.Contains("加食物不会增加兵口", quotaText);

        var catalog = ReadSource("src/CastleGame/ProductionHudCatalog.cs");
        Assert.Contains("MechanismTextLogic.WoodPurchaseRuleSummary()", catalog);
        Assert.Contains("MechanismTextLogic.FoodToolSubtitle(", catalog);
        Assert.Contains("MechanismTextLogic.FoodToolQuotaSectionText()", catalog);
        Assert.Contains("MechanismTextLogic.GraceTempleMechanism(", catalog);
        Assert.Contains("MechanismTextLogic.TentaclePrisonCapNote(", catalog);

        var main = ReadSource("src/CastleGame/Main.cs");
        Assert.Contains("MechanismTextLogic.WoodPurchaseSubtitle(", main);
        Assert.Contains("MechanismTextLogic.FoodToolSubtitle(", main);
        Assert.Contains("MechanismTextLogic.TacticalStrikeButtonText(", main);
        Assert.Contains("当前传说配额", main);
    }

    [Fact]
    public void GraceTempleAndTentacleCards_StatePopulationRulesAccurately()
    {
        var elf = Production.GetRaceSlice("精靈").ProductionRules!.ElfRules!;
        var text = MechanismTextLogic.GraceTempleMechanism(elf.GraceAura, 16);
        Assert.Contains($"{elf.GraceAura!.DelaySeconds:0.#} 秒", text);
        Assert.Contains($"{elf.GraceAura.ChancePercent:0.#}%", text);
        Assert.Contains($"{elf.GraceAura.MaxRolls} 次", text);
        Assert.Contains("兵口上限（16）", text);
        Assert.Contains($"{BattleSimulation.GracePopulationRetryWindowSeconds:0} 秒短窗口", text);
        Assert.Contains($"{BattleSimulation.GracePopulationRetryIntervalSeconds:0} 秒重试", text);
        Assert.Contains("不反复重掷", text);
        Assert.Contains("超窗仍满员才失效", text);

        var tentacle = MechanismTextLogic.TentaclePrisonCapNote(16);
        Assert.Contains("上限 16", tentacle);
        Assert.Contains("满兵口时保持就绪不耗冷却", tentacle);
    }

    [Fact]
    public void TacticalStrike_CopyAndButtonText_MatchCoreConstants()
    {
        // HelpPanel hardcodes these exact numbers per plan 86.6.3; lock them to Core constants.
        Assert.Equal(90.0, BattleSimulation.TacticalStrikeUnlockSeconds);
        Assert.Equal(45.0, MatchMutators.TacticalBarrageUnlockSeconds);
        Assert.Equal(2, MatchMutators.TacticalBarrageExtraCharges);
        Assert.Equal(30, BattleSimulation.TacticalStrikeDelayTicks);
        Assert.Equal(1.2, BattleSimulation.TacticalStrikeDelayTicks * SimConstants.SecondsPerTick, 6);
        Assert.Equal(420.0, BattleSimulation.TacticalStrikeRadius);
        Assert.Equal(450.0, BattleSimulation.TacticalStrikeDamage);

        Assert.Equal("Q 打击 0发", MechanismTextLogic.TacticalStrikeButtonText(true, 0, 0));
        Assert.Equal("Q 打击 0发", MechanismTextLogic.TacticalStrikeButtonText(true, 0, 30));
        Assert.Equal("Q 90s·1发", MechanismTextLogic.TacticalStrikeButtonText(true, 1, 90));
        Assert.Equal("Q 45s·3发", MechanismTextLogic.TacticalStrikeButtonText(true, 3, 45));
        Assert.Equal("Q 打击·3发", MechanismTextLogic.TacticalStrikeButtonText(true, 3, 0));
        Assert.Equal("打击不可用", MechanismTextLogic.TacticalStrikeButtonText(false, 1, 0));

        var tooltip = MechanismTextLogic.TacticalStrikeTooltip(2);
        Assert.Contains("剩余 2 发", tooltip);
        Assert.Contains("90 秒", tooltip);
        Assert.Contains("45 秒", tooltip);
        Assert.Contains("1.2 秒", tooltip);
        Assert.Contains("左右各 420", tooltip);
        Assert.Contains("450 点法术伤害", tooltip);
        Assert.Contains("只打敌方士兵，不伤建筑与主堡", tooltip);
        Assert.Contains("跳过出生保护", tooltip);

        var help = ReadSource("src/CastleGame/HelpPanel.cs");
        Assert.DoesNotContain("无视出生保护", help);
        Assert.Contains("只打兵，不伤建筑与主堡；跳过出生保护与相移中的敌人", help);
        Assert.DoesNotContain("前两座首建分别奖励", help);
        Assert.Contains("全场最先完工者得 20 金、另一方首座完工者得 15 金", help);

        var pause = ReadSource("src/CastleGame/PausePanel.cs");
        Assert.Contains("重新开始会放弃本局进度并重新开局。", pause);
    }

    [Fact]
    public void TacticalStrikeAndGuardTower_DrawLateralBandInsteadOfEllipse()
    {
        var view = ReadSource("src/CastleGame/BattleView.cs");
        Assert.Contains("private void DrawHorizontalBand(", view);

        var strikeStart = view.IndexOf("private void DrawTacticalStrikes(", StringComparison.Ordinal);
        Assert.True(strikeStart > 0);
        var strikeEnd = view.IndexOf("\n    private ", strikeStart + 30, StringComparison.Ordinal);
        var strikeBody = view.Substring(strikeStart, strikeEnd - strikeStart);
        Assert.Contains("DrawHorizontalBand(", strikeBody);
        Assert.DoesNotContain("DrawEllipse", strikeBody);

        // Guard tower preview draws a lateral band and returns before the ellipse code.
        var guardBranch = view.IndexOf("if (buildingId == \"h008\")", StringComparison.Ordinal);
        Assert.True(guardBranch > 0);
        var branchTail = view.Substring(guardBranch, 360);
        Assert.Contains("DrawHorizontalBand(", branchTail);
        Assert.Contains("return;", branchTail);

        // Top bridge capsule bottom stays clear above the hotkey row (top of 13px glyphs at y=86).
        Assert.True(UiLayoutBridgeBottomIsClear(), "TopBridgeBadgeRect must leave a gap above y=86 hotkey text.");
    }

    private static bool UiLayoutBridgeBottomIsClear()
    {
        var view = ReadSource("src/CastleGame/BattleView.cs");
        var line = view.Split('\n').First(l => l.Contains("TopBridgeBadgeRect = new(", StringComparison.Ordinal));
        // Expected literal shape: new(772f, 48f, 376f, 20f)
        var numbers = System.Text.RegularExpressions.Regex.Matches(line, @"(\d+(?:\.\d+)?)f")
            .Select(m => float.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture))
            .ToArray();
        Assert.Equal(4, numbers.Length);
        var bottom = numbers[1] + numbers[3];
        // 13px font baseline at 86 has glyph top near 86 - 12 = 74; border width <= 2.4 adds <= 1.2 below bottom.
        return bottom + 1.2f <= 73f;
    }

    [Fact]
    public void EncyclopediaSpawnInterval_MatchesCoreEffectiveTicksInNormalAndTechMode()
    {
        var races = Production.Buildings.Values
            .Select(b => b.Race)
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        Assert.NotEmpty(races);

        var sawTechDifference = false;
        var testedSlices = 0;
        foreach (var race in races)
        {
            // Encyclopedia RenderRaceCards skips race strings that are not slice keys.
            if (!Production.TryGetRaceSlice(race, out var normalSlice))
            {
                continue;
            }

            testedSlices++;
            var normalSim = new BattleSimulation(Production, seed: 42, enableAi: false, enableTechMode: false, playerRace: race, enemyRace: race);
            var techSim = new BattleSimulation(Production, seed: 42, enableAi: false, enableTechMode: true, playerRace: race, enemyRace: race);

            foreach (var buildingId in normalSlice.Buildings)
            {
                var b = Production.GetBuilding(buildingId);
                if (b.SpawnUnitId is not { Length: > 0 } unitId)
                {
                    continue;
                }

                var unit = Production.GetUnit(unitId);
                var label = MechanismTextLogic.SpawnIntervalText(Production, normalSlice, b, unit);
                var normalSeconds = normalSim.GetEffectiveSpawnIntervalTicks(b, FactionId.Player) / (double)SimConstants.TicksPerSecond;
                var techSeconds = techSim.GetEffectiveSpawnIntervalTicks(b, FactionId.Player) / (double)SimConstants.TicksPerSecond;

                Assert.StartsWith($"每{normalSeconds:0.#}s", label);
                if (Math.Abs(techSeconds - normalSeconds) > 1e-6)
                {
                    sawTechDifference = true;
                    Assert.Contains($"科技模式{techSeconds:0.#}s", label);
                }
                else
                {
                    Assert.DoesNotContain("科技模式", label);
                }
            }
        }

        Assert.True(testedSlices >= 10, $"Expected at least 10 race slices tested, got {testedSlices}.");
        Assert.True(sawTechDifference, "Expected at least one production line whose spawn interval differs under tech mode overrides.");
    }

    [Fact]
    public void GraceRevive_FullPopulationRetriesWithinWindowAndRevivesOnceSlotFrees()
    {
        var (successSeed, _) = FindSeeds(rng => rng.NextInt(1, 100) <= 15);
        var sim = NewElfSim(successSeed);
        AddCompletedBuilding(sim, "h059", 0);
        var enemy = AddUnit(sim, DummyDef(), FactionId.Enemy, 1500, 9001);
        var victim = AddUnit(sim, Production.GetUnit("n022"), FactionId.Player, 800, 9002);
        sim.ApplySpellDamage(enemy, victim, 1000000);
        Assert.False(victim.IsAlive);

        var cap = sim.PlayerSlice.ProductionRules!.MaxAliveUnits;
        var fillers = new List<UnitState>();
        for (var i = 0; i < cap; i++)
        {
            fillers.Add(AddUnit(sim, DummyDef(), FactionId.Player, 2000 + i * 10, 9100 + i));
        }

        Assert.Equal(cap, sim.GetAliveUnitCount(FactionId.Player));

        SetTick(sim, 50);
        CallVoid(sim, "UpdateElfAbilities");
        Assert.Equal(0, sim.Player.UnitsRevived);

        // Still inside the 5s window and still full: must neither drop nor revive early.
        SetTick(sim, 75);
        CallVoid(sim, "UpdateElfAbilities");
        Assert.Equal(0, sim.Player.UnitsRevived);

        // Free exactly one slot inside the window; next 1s retry should roll once and succeed.
        MutableUnits(sim).Remove(fillers[0]);
        Assert.Equal(cap - 1, sim.GetAliveUnitCount(FactionId.Player));
        SetTick(sim, 100);
        CallVoid(sim, "UpdateElfAbilities");

        Assert.Equal(1, sim.Player.UnitsRevived);
        var revived = Assert.Single(sim.Units, u => u.Owner == FactionId.Player && u.IsAlive && u.Definition.Id == "n022");
        Assert.Equal(800, revived.X, 6);
        Assert.Equal(revived.MaxHp, revived.Hp, 6);

        // Later ticks must not revive a second copy from leftover queue state.
        SetTick(sim, 125);
        CallVoid(sim, "UpdateElfAbilities");
        Assert.Equal(1, sim.Player.UnitsRevived);
    }

    [Fact]
    public void GraceRevive_FullPopulationWindowExpiryDropsWithoutRevivingLater()
    {
        var (successSeed, _) = FindSeeds(rng => rng.NextInt(1, 100) <= 15);
        var sim = NewElfSim(successSeed);
        AddCompletedBuilding(sim, "h059", 0);
        var enemy = AddUnit(sim, DummyDef(), FactionId.Enemy, 1500, 9001);
        var victim = AddUnit(sim, Production.GetUnit("n022"), FactionId.Player, 800, 9002);
        sim.ApplySpellDamage(enemy, victim, 1000000);

        var cap = sim.PlayerSlice.ProductionRules!.MaxAliveUnits;
        var fillers = new List<UnitState>();
        for (var i = 0; i < cap; i++)
        {
            fillers.Add(AddUnit(sim, DummyDef(), FactionId.Player, 2000 + i * 10, 9200 + i));
        }

        foreach (var tick in new long[] { 50, 75, 100, 125, 150, 175 })
        {
            SetTick(sim, tick);
            CallVoid(sim, "UpdateElfAbilities");
            Assert.Equal(0, sim.Player.UnitsRevived);
        }

        // Window ended at tick 175 while still full: freeing a slot afterwards must not revive.
        MutableUnits(sim).Remove(fillers[0]);
        SetTick(sim, 200);
        CallVoid(sim, "UpdateElfAbilities");
        SetTick(sim, 300);
        CallVoid(sim, "UpdateElfAbilities");
        Assert.Equal(0, sim.Player.UnitsRevived);
    }

    [Fact]
    public void GraceRevive_FailedRollAfterWaitingDoesNotRerollRemainingWindow()
    {
        // First roll misses (>15), hypothetical second roll would hit (<=15). A buggy
        // implementation that keeps re-rolling inside the window would revive on roll 2.
        var (seed, _) = FindSeeds(rng =>
        {
            var first = rng.NextInt(1, 100);
            var second = rng.NextInt(1, 100);
            return first > 15 && second <= 15;
        });

        var sim = NewElfSim(seed);
        AddCompletedBuilding(sim, "h059", 0);
        var enemy = AddUnit(sim, DummyDef(), FactionId.Enemy, 1500, 9001);
        var victim = AddUnit(sim, Production.GetUnit("n022"), FactionId.Player, 800, 9002);
        sim.ApplySpellDamage(enemy, victim, 1000000);

        var cap = sim.PlayerSlice.ProductionRules!.MaxAliveUnits;
        var fillers = new List<UnitState>();
        for (var i = 0; i < cap; i++)
        {
            fillers.Add(AddUnit(sim, DummyDef(), FactionId.Player, 2000 + i * 10, 9300 + i));
        }

        SetTick(sim, 50);
        CallVoid(sim, "UpdateElfAbilities");
        SetTick(sim, 75);
        CallVoid(sim, "UpdateElfAbilities");
        Assert.Equal(0, sim.Player.UnitsRevived);

        MutableUnits(sim).Remove(fillers[0]);
        foreach (var tick in new long[] { 100, 125, 150, 175, 200 })
        {
            SetTick(sim, tick);
            CallVoid(sim, "UpdateElfAbilities");
            Assert.Equal(0, sim.Player.UnitsRevived);
        }
    }

    private static GameData RichElfData()
    {
        var slice = Production.GetRaceSlice("精靈") with
        {
            StartingGold = 50000,
            StartingLumber = 50000,
        };
        return Production.WithSlice(slice);
    }

    private static BattleSimulation NewElfSim(ulong seed) =>
        new(RichElfData(), seed, enableAi: false, enableTechMode: false, enableNuclearMode: false, playerRace: "精靈", enemyRace: "精靈");

    private static BattleSimulation NewWoodSim(int startingGold, int startingLumber)
    {
        var slice = Production.GetRaceSlice("人類") with
        {
            StartingGold = startingGold,
            StartingLumber = startingLumber,
        };
        var data = Production.WithSlice(slice);
        return new BattleSimulation(data, seed: 8606, enableAi: false, enableTechMode: false, playerRace: "人類", enemyRace: "人類");
    }

    private static List<UnitState> MutableUnits(BattleSimulation sim) =>
        (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;

    private static UnitDefinition DummyDef() =>
        Production.GetUnit("hfoo") with
        {
            Id = "zz_test_grace_filler",
            MaxHp = 100000,
            MoveSpeed = 0,
            Armor = 0,
            HpRegen = 0.0,
            Abilities = UnitAbilityRules.Empty,
            Passives = Array.Empty<UnitPassiveDefinition>(),
        };

    private static UnitState AddUnit(BattleSimulation sim, UnitDefinition definition, FactionId owner, double x, long instanceId)
    {
        var unit = new UnitState(
            instanceId,
            owner,
            definition,
            BattleLane.Single,
            x,
            BattleGeometry.LaneCenterY(BattleLane.Single))
        {
            SpawnProtectionTicksRemaining = 0,
        };
        MutableUnits(sim).Add(unit);
        return unit;
    }

    private static BuildingState AddCompletedBuilding(BattleSimulation sim, string buildingId, int slotIndex)
    {
        var building = new BuildingState(
            FactionId.Player,
            slotIndex,
            Production.GetBuilding(buildingId),
            500 + slotIndex * 120,
            BattleGeometry.LaneCenterY(BattleLane.Single))
        {
            IsUnderConstruction = false,
        };
        sim.Player.SlotsMutable[slotIndex] = building;
        return building;
    }

    private static void SetTick(BattleSimulation sim, long tick) =>
        typeof(BattleSimulation)
            .GetProperty("Tick", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
            .SetValue(sim, tick);

    private static void CallVoid(BattleSimulation sim, string name, params object?[] args)
    {
        var method = typeof(BattleSimulation).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException(nameof(BattleSimulation), name);
        method.Invoke(sim, args);
    }

    private static (ulong Success, ulong Failure) FindSeeds(Func<DeterministicRng, bool> succeeds)
    {
        ulong success = 0;
        ulong failure = 0;
        for (ulong seed = 1; seed <= 20000 && (success == 0 || failure == 0); seed++)
        {
            var rng = new DeterministicRng(seed);
            if (succeeds(rng))
            {
                if (success == 0)
                {
                    success = seed;
                }
            }
            else if (failure == 0)
            {
                failure = seed;
            }
        }

        return (success, failure);
    }
}
