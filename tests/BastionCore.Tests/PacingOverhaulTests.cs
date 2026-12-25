using System.Collections;
using System.Globalization;
using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Focused regression tests for the pacing-overhaul batch (4800 map, default
/// tech research chain, T0 nerf + cross-tier damage, move-speed tiers, shop
/// prices/per-team stock, AI aura + consumable buying and endgame acceleration).
/// </summary>
public class PacingOverhaulTests
{
    private static readonly string[] RaceNames =
    {
        "人類", "夜精靈", "機械", "獸人", "北方", "精靈", "納迦", "混亂", "不死", "墮落",
    };

    private static readonly string[] AuraIds = { "I003", "I00A", "I00G", "I00E" };

    private static GameData Production() => GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    [Fact]
    public void ProductionSlices_ShareFrozenPacingRulesAndChain()
    {
        var data = Production();
        Assert.Equal(4800, BattleGeometry.ArenaWidth);
        Assert.Equal(2880 + 1920, BattleGeometry.ArenaWidth);
        Assert.Equal(270, BattleGeometry.PlayerSpawnX);
        Assert.Equal(4530, BattleGeometry.EnemySpawnX);
        Assert.Equal(210, BattleGeometry.PlayerCastleFrontX);
        Assert.Equal(4590, BattleGeometry.EnemyCastleFrontX);

        foreach (var race in RaceNames)
        {
            var slice = data.GetRaceSlice(race);
            var rules = slice.ProductionRules!;
            Assert.Equal(0.6, rules.UnitWeaponDamageMultiplier, 9);
            Assert.Equal(0.68, rules.TierUnderdogDamageFactor, 9);
            Assert.Equal(0.75, rules.TierWeaponDamageMultipliers[0], 9);
            Assert.Equal(0.95, rules.TierWeaponDamageMultipliers[1], 9);
            Assert.Equal(1.15, rules.TierWeaponDamageMultipliers[2], 9);
            Assert.Equal(1.30, rules.TierWeaponDamageMultipliers[3], 9);
            Assert.Equal(0.25, rules.TierCastleDamageMultipliers[0], 9);
            Assert.Equal(0.45, rules.TierCastleDamageMultipliers[1], 9);
            Assert.Equal(0.85, rules.TierCastleDamageMultipliers[2], 9);
            Assert.Equal(1.20, rules.TierCastleDamageMultipliers[3], 9);

            var tech = rules.Technology;
            Assert.True(tech.StartingLevelWhenEnabled == 0, race);
            Assert.Equal(4, tech.Chain.Count);
            Assert.Equal(new[] { 0, 1, 2, 3 }, tech.Chain.Select(step => step.GrantsTechLevel).ToArray());
            Assert.Equal(460, tech.Chain.Sum(step => step.GoldCost));
            Assert.Equal(170, tech.Chain.Sum(step => step.LumberCost));
            Assert.Equal(72.0, tech.Chain.Sum(step => step.BuildTimeSeconds), 6);

            Assert.Equal(2400, slice.LaneEconomy.ClaimCenterX);
            Assert.Equal(35.0, rules.AiShop.MinElapsedSeconds);
            Assert.Equal(40, rules.AiShop.PostTechGoldReserve);
            Assert.Equal(5, rules.AiShop.BurstMinUnits);
            Assert.Equal(4, rules.AiShop.HealMinTargets);
            Assert.Equal(300, rules.AiShop.OptionalProductionGoldFloor);
            Assert.Equal(2, rules.AiShop.MaxPassivePurchases);
            Assert.True(rules.AiShop.Enabled);

            var endgame = rules.EndgameAcceleration;
            Assert.True(endgame.Enabled);
            Assert.Equal(300.0, endgame.StartSeconds);
            Assert.Equal(0.35, endgame.DamageBonusPerMinute, 9);
            Assert.Equal(0.06, endgame.MoveSpeedBonusPerMinute, 9);
        }

        // Representative move-speed tiers (cavalry fast, mages slow).
        Assert.Equal(405, data.GetUnit("h03C").MoveSpeed);
        Assert.Equal(390, data.GetUnit("h00Y").MoveSpeed);
        Assert.Equal(215, data.GetUnit("h013").MoveSpeed);
        Assert.Equal(190, data.GetUnit("hmtm").MoveSpeed);
        Assert.True(data.GetUnit("h03C").MoveSpeed > data.GetUnit("h013").MoveSpeed * 1.5);
    }

    [Fact]
    public void TechModeStart_LocksHigherTierProducersWhileTechOffPreUnlocks()
    {
        var data = Production();
        var techOn = new BattleSimulation(data, seed: 2, enableAi: false, enableTechMode: true);
        Assert.True(techOn.IsTechModeEnabled);
        Assert.Equal(0, techOn.Player.TechLevel);
        var actions = techOn.GetPlayerActions();
        var higherTier = data.Slice.Buildings
            .Select(bid => data.GetBuilding(bid))
            .Where(b => b.RequiredTechLevel >= 1)
            .ToList();
        Assert.NotEmpty(higherTier);
        foreach (var def in higherTier)
        {
            var action = actions.FirstOrDefault(a => a.BuildingId == def.Id);
            Assert.NotNull(action);
            Assert.False(action.Enabled, $"tech-on should lock {def.Id} at TechLevel 0");
        }

        Assert.True(techOn.Player.Gold == 500);
        Assert.NotNull(techOn.GetNextTechUpgrade(techOn.Player));
        techOn.Player.Gold = 0;
        Assert.False(techOn.TryPlayerAdvanceTechnology(out _));

        var techOff = new BattleSimulation(data, seed: 2, enableAi: false, enableTechMode: false);
        Assert.False(techOff.IsTechModeEnabled);
        Assert.Equal(3, techOff.Player.TechLevel);
        Assert.Null(techOff.GetNextTechUpgrade(techOff.Player));
        Assert.False(techOff.TryPlayerAdvanceTechnology(out _));
    }

    [Fact]
    public void TechnologyChain_ChargesCostsAndAdvancesInOrder()
    {
        var data = Production();
        var sim = new BattleSimulation(data, seed: 4, enableAi: false, enableTechMode: true);
        var chain = sim.PlayerSlice.ProductionRules!.Technology.Chain;
        sim.Player.Gold = 5000;
        sim.Player.Lumber = 1000;

        foreach (var step in chain)
        {
            var goldBefore = sim.Player.Gold;
            var lumberBefore = sim.Player.Lumber;
            Assert.True(sim.TryPlayerAdvanceTechnology(out var msg), msg);
            Assert.Equal(goldBefore - step.GoldCost, sim.Player.Gold);
            Assert.Equal(lumberBefore - step.LumberCost, sim.Player.Lumber);
            Assert.True(sim.Player.TechStructure is { IsBusy: true });
            Assert.False(sim.TryPlayerAdvanceTechnology(out _));

            var expectedLevel = sim.Player.TechLevel;
            SimHarness.StepTicks(sim, (int)Math.Ceiling(step.BuildTimeSeconds * SimConstants.TicksPerSecond));
            expectedLevel = Math.Max(expectedLevel, step.GrantsTechLevel);
            Assert.Equal(expectedLevel, sim.Player.TechLevel);
        }

        Assert.Equal(3, sim.Player.TechLevel);
        Assert.Null(sim.GetNextTechUpgrade(sim.Player));
        Assert.False(sim.TryPlayerAdvanceTechnology(out _));
    }

    [Fact]
    public void WeaponAndCastleTiers_ApplyT0NerfUnderdogPenaltyAndSiegeScale()
    {
        var data = Production();
        var sim = new BattleSimulation(data, seed: 5, enableAi: false, enableTechMode: true);
        var scaleMethod = typeof(BattleSimulation).GetMethod("UnitWeaponDamageScale", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var castleScaleMethod = typeof(BattleSimulation).GetMethod("TierCastleDamageScale", BindingFlags.Instance | BindingFlags.NonPublic)!;

        string PickTierUnit(int tier) => data.Slice.Buildings
            .Select(bid => data.GetBuilding(bid))
            .Where(b => b.RequiredTechLevel == tier && b.SpawnUnitId is not null && !b.IsLegendary)
            .Select(b => b.SpawnUnitId!)
            .First(id => data.GetUnit(id).PrimaryAttack.Range <= 200 || tier > 0);

        var unitByTier = new UnitState[4];
        for (var t = 0; t < 4; t++)
        {
            unitByTier[t] = MakeUnit(900000 + t, FactionId.Player, data.GetUnit(PickTierUnit(t)), 2400, 548, null);
        }

        double WeaponScale(UnitState a, UnitState target) =>
            (double)scaleMethod.Invoke(sim, new object?[] { a, target })!;

        var t0 = unitByTier[0];
        var t3 = unitByTier[3];
        // Baseline T0 weapon multiplier: 0.6 * 0.75 = 0.45 (25% cut vs 0.6).
        Assert.Equal(0.6 * 0.75, WeaponScale(t0, unitByTier[0]), 9);
        // Low-hits-high stacks 0.68^gap on top of the weapon tier multiplier.
        Assert.Equal(0.6 * 0.75 * Math.Pow(0.68, 3), WeaponScale(t0, t3), 9);
        Assert.Equal(0.6 * 0.75 * 0.68, WeaponScale(t0, unitByTier[1]), 9);
        // Higher-tier hitting lower-tier is not penalized (1.0 * 0.6 * 1.30).
        Assert.Equal(0.6 * 1.30, WeaponScale(t3, t0), 9);

        for (var t = 0; t < 4; t++)
        {
            var expected = new[] { 0.25, 0.45, 0.85, 1.20 }[t];
            Assert.Equal(expected, (double)castleScaleMethod.Invoke(sim, new object[] { unitByTier[t] })!, 9);
        }
    }

    [Fact]
    public void ShopPrices_AndPerTeamStock_AreIndependent()
    {
        var data = Production();
        var sim = new BattleSimulation(data, seed: 6, enableAi: false, enableTechMode: true);
        Assert.Equal(380, sim.GetShopPrice("I003")?.Gold);
        Assert.Equal(350, sim.GetShopPrice("I00A")?.Gold);
        Assert.Equal(300, sim.GetShopPrice("I00E")?.Gold);
        Assert.Equal(400, sim.GetShopPrice("I00G")?.Gold);
        Assert.Equal(320, sim.GetShopPrice("I008")?.Gold);
        Assert.Equal(250, sim.GetShopPrice("I00C")?.Gold);
        Assert.Equal(150, sim.GetShopPrice("I005")?.Gold);

        SimHarness.StepTicks(sim, 31 * 25);
        Assert.Equal(1, sim.GetShopStock(FactionId.Player, "I00A")?.Count);
        Assert.Equal(1, sim.GetShopStock(FactionId.Enemy, "I00A")?.Count);

        var buyPassive = typeof(BattleSimulation).GetMethod("TryBuyPassiveItem", BindingFlags.Instance | BindingFlags.NonPublic)!;
        sim.Player.Gold = 777;
        sim.Enemy.Gold = 2000;
        var enemyBought = (bool)buyPassive.Invoke(sim, new object?[] { sim.Enemy, "I00A", null })!;
        Assert.True(enemyBought);
        Assert.True(sim.Enemy.HasItemAura("I00A"));
        Assert.Equal(1, sim.Enemy.ShopPurchaseCount);
        Assert.Equal(350, sim.Enemy.ShopItemGoldSpent);
        Assert.Equal(777, sim.Player.Gold);

        // AI purchase consumed only Enemy's shelf, not the player's shelf.
        Assert.Equal(0, sim.GetShopStock(FactionId.Enemy, "I00A")?.Count);
        Assert.Equal(1, sim.GetShopStock(FactionId.Player, "I00A")?.Count);

        sim.Player.Gold = 1000;
        Assert.True(sim.TryPlayerBuyPassiveItem("I00A", out var msg), msg);
        Assert.Equal(0, sim.GetShopStock(FactionId.Player, "I00A")?.Count);
        Assert.Equal(1, sim.Player.ShopPurchaseCount);
        Assert.Equal(1, sim.Enemy.ShopPurchaseCount);
    }

    [Fact]
    public void ShopGoldFloor_OnlyHoldsOutdatedTechModeUpgradesAndRoots()
    {
        var data = Production();
        var sim = new BattleSimulation(data, seed: 8, enableAi: true, enableTechMode: true);
        var canAfford = typeof(BattleSimulation).GetMethod("CanAffordProductionAi", BindingFlags.Instance | BindingFlags.NonPublic)!;

        sim.Enemy.TechLevel = 2;
        SimHarness.StepTicks(sim, (int)(35 * SimConstants.TicksPerSecond) + 1);
        sim.Enemy.Lumber = 2000;

        var oldRoot = data.Slice.Buildings
            .Select(bid => data.GetBuilding(bid))
            .Where(b => b.PreviousBuildingId is null && b.RequiredTechLevel == 0 && !b.IsLegendary && b.SpawnUnitId is not null)
            .OrderBy(b => b.GoldCost)
            .First();
        // Leave 295 after purchase: above normal tech reserve (<=115) and cost, below floor 300.
        sim.Enemy.Gold = 300 + oldRoot.GoldCost - 5;
        Assert.False((bool)canAfford.Invoke(sim, new object[] { oldRoot, true })!);
        Assert.True((bool)canAfford.Invoke(sim, new object[] { oldRoot, false })!);

        // Current-tech-tier producers are exempt from the shop floor (only normal tech reserve applies).
        var currentTier = data.Slice.Buildings
            .Select(bid => data.GetBuilding(bid))
            .Where(b => b.PreviousBuildingId is null && b.RequiredTechLevel == 2 && !b.IsLegendary && b.SpawnUnitId is not null)
            .OrderBy(b => b.GoldCost)
            .FirstOrDefault();
        if (currentTier is not null)
        {
            sim.Enemy.Gold = Math.Max(350, currentTier.GoldCost + 10);
            Assert.True((bool)canAfford.Invoke(sim, new object[] { currentTier, true })!);
        }
    }

    [Fact]
    public void MarchAcross4800Map_MeetsInMidfieldBeforeCastleDamage()
    {
        var data = Production();
        var sim = new BattleSimulation(data, seed: 9, enableAi: false, enableTechMode: true);
        var meleeDef = data.Slice.Buildings
            .Select(bid => data.GetBuilding(bid))
            .Where(b => b.RequiredTechLevel == 0 && b.SpawnUnitId is not null)
            .Select(b => data.GetUnit(b.SpawnUnitId!))
            .First(u => u.PrimaryAttack.Range <= 170 && !u.IsLegendary);

        var pUnit = MakeUnit(910001, FactionId.Player, meleeDef, BattleGeometry.PlayerSpawnX, 548, null);
        var eUnit = MakeUnit(910002, FactionId.Enemy, meleeDef, BattleGeometry.EnemySpawnX, 548, null);
        var list = (IList)typeof(BattleSimulation).GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(sim)!;
        list.Add(pUnit);
        list.Add(eUnit);

        while (sim.Tick < 25 * 60 && sim.Outcome == BattleOutcome.Ongoing)
        {
            sim.Step();
            if (sim.StepDamageEvents.Any(e => !e.TargetIsCastle && e.Amount > 0))
            {
                break;
            }
        }

        Assert.InRange(sim.ElapsedSeconds, 4.0, 20.0);
        Assert.True(sim.Player.CastleHp == sim.Player.CastleMaxHp);
        Assert.True(sim.Enemy.CastleHp == sim.Enemy.CastleMaxHp);
        Assert.True(pUnit.X > 1700, $"player X={pUnit.X}");
        Assert.True(eUnit.X < 3100, $"enemy X={eUnit.X}");
        Assert.True(pUnit.X > BattleGeometry.PlayerSpawnX + 1200 && eUnit.X < BattleGeometry.EnemySpawnX - 1200);
        Assert.InRange((pUnit.X + eUnit.X) * 0.5, 2000.0, 2800.0);
    }

    [Fact]
    public void EndgameAcceleration_ActivatesSymmetricallyAfter300Seconds()
    {
        var data = Production();
        var sim = new BattleSimulation(data, seed: 10, enableAi: false, enableTechMode: true);
        Assert.False(sim.IsEndgameAccelerationActive);
        Assert.Equal(1.0, sim.EndgameDamageFactor, 9);
        SimHarness.StepTicks(sim, 300 * 25 + 30 * 25);
        // 300s + 30s = 330s -> 0.5 min past start: damage +0.175, move +0.03.
        Assert.True(sim.IsEndgameAccelerationActive);
        Assert.Equal(1.0 + 0.35 * 0.5, sim.EndgameDamageFactor, 6);
        Assert.Equal(1.0 + 0.06 * 0.5, sim.EndgameMoveSpeedFactor, 6);
    }

    [Fact]
    public void Ai_InTechModeResearchesT3AndBuysAurasAndItems()
    {
        var data = Production();
        data = data.WithSlice(data.Slice with
        {
            Castle = data.Slice.Castle with { MaxHp = 1_000_000_000 },
        });
        var sim = new BattleSimulation(data, seed: 3, enableAi: true, enableTechMode: true);
        long? t3Tick = null;
        for (var i = 0; i < 25 * 480 && sim.Outcome == BattleOutcome.Ongoing; i++)
        {
            sim.Step();
            if (sim.Enemy.TechLevel >= 3 && t3Tick is null)
            {
                t3Tick = sim.Tick;
            }
        }

        Assert.Equal(3, sim.Enemy.TechLevel);
        Assert.True(t3Tick is not null and <= 25 * 400, $"t3Tick={t3Tick}");
        Assert.True(sim.Enemy.ShopPurchaseCount >= 2, $"buy={sim.Enemy.ShopPurchaseCount}");
        Assert.True(sim.Enemy.ShopItemGoldSpent >= 400, $"spent={sim.Enemy.ShopItemGoldSpent}");
        Assert.True(AuraIds.Any(id => sim.Enemy.HasItemAura(id)), "AI should own at least one shop aura");
        Assert.True(sim.Enemy.HasMineItem || sim.Enemy.HealingScrollUses > 0 || sim.Enemy.DoubleAttackItemUses > 0 ||
                    sim.Enemy.ShopPurchaseCount > AuraIds.Count(id => sim.Enemy.HasItemAura(id)),
            $"AI should also use consumables/non-aura items: mine={sim.Enemy.HasMineItem} heal={sim.Enemy.HealingScrollUses} dbl={sim.Enemy.DoubleAttackItemUses} buys={sim.Enemy.ShopPurchaseCount}");
    }

    private static UnitState MakeUnit(long id, FactionId owner, UnitDefinition def, double x, double y, object? tuning)
    {
        var u = (UnitState)Activator.CreateInstance(
            typeof(UnitState),
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null,
            args: new object?[] { id, owner, def, BattleLane.Single, x, y, tuning },
            culture: CultureInfo.InvariantCulture)!;
        var manaProp = typeof(UnitState).GetProperty("Mana", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        manaProp.SetMethod!.Invoke(u, new object[] { Math.Min(def.ManaMax, def.ManaStart) });
        var protProp = typeof(UnitState).GetProperty("SpawnProtectionTicksRemaining", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!;
        protProp.SetMethod!.Invoke(u, new object[] { 0 });
        return u;
    }
}
