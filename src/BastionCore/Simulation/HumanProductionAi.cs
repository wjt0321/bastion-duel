using BastionDuel.Core.Data;

namespace BastionDuel.Core.Simulation;

public sealed partial class BattleSimulation
{
    // 15-slot roster plan for the isolated arena. Roots are placed first so
    // every producing line and all four functional buildings participate;
    // upgrades then consume completed sources and keep the same slot. The two
    // h000 and two h003 entries allow both rifle branches and both infantry
    // tiers to appear in a long AI game without mixing mutually exclusive
    // branches on one source.
    private static readonly string[] ProductionAiRootPlan =
    {
        "h000", "h003", "h037", "h006", "h015", "h004", "h00K", "h000",
        "h003", "h006", "h015", "h05G", "h008", "h010", "h001",
    };
    private readonly List<string> _productionAiRemainingRoots;
    private string ProductionAiFallbackRootId => _enemySlice.AiPlan?.FallbackRootId ?? "h000";

    private const int TechOpeningProducerTarget = 2;
    private long _aiAuraSaveCooldownUntilTick;
    private long _aiAuraSaveStartTick;
    private string? _aiAuraSaveTargetId;

    private int ProductionAiProducerCount() =>
        Enemy.Slots.Count(slot => slot?.Definition.SpawnUnitId is not null);

    /// <summary>
    /// In tech-limited mode, once an age is reached the AI stops opening new
    /// producer buildings from older ages so its gold flows into the current
    /// technology tier instead of endless basic barracks. A lower-age producer
    /// stays allowed while it is the base of an upgrade unlocked at the current
    /// tech level (e.g. Orc h02K feeds h092/h035), so closing the opening tier
    /// must not cut off a race's mid-game units.
    /// </summary>
    private bool IsTechModeBlockedBasicRoot(BuildingDefinition definition)
    {
        if (!IsTechModeEnabled || definition.SpawnUnitId is null)
        {
            return false;
        }

        var techLevel = Enemy.TechLevel;
        if (techLevel < 1 || definition.RequiredTechLevel >= techLevel)
        {
            return false;
        }

        var alreadyOwned = Enemy.Slots.Any(slot => slot?.Definition.Id == definition.Id);
        if (!alreadyOwned)
        {
            foreach (var buildingId in _enemySlice.Buildings)
            {
                var candidate = _data.GetBuilding(buildingId);
                if (candidate.PreviousBuildingId == definition.Id &&
                    candidate.SpawnUnitId is not null &&
                    candidate.RequiredTechLevel > definition.RequiredTechLevel &&
                    candidate.RequiredTechLevel <= techLevel &&
                    !Enemy.Slots.Any(slot => slot?.Definition.Id == candidate.Id))
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// Before advancing to the next technology tier the AI must have finished
    /// at least one building unlocked by the previous tier. This keeps each age
    /// populated with its own units instead of banking through the whole chain.
    /// </summary>
    private bool TechResearchRosterReady
    {
        get
        {
            if (!IsTechModeEnabled)
            {
                return true;
            }

            var next = GetNextTechUpgrade(Enemy);
            if (next is null)
            {
                return false;
            }

            if (next.GrantsTechLevel < 2)
            {
                return true;
            }

            var requiredTier = next.GrantsTechLevel - 1;
            return Enemy.Slots.Any(slot => slot is { IsUnderConstruction: false } &&
                                            slot.Definition.SpawnUnitId is not null &&
                                            slot.Definition.RequiredTechLevel == requiredTier);
        }
    }

    private bool HasCurrentTechTierProducer() =>
        Enemy.TechLevel >= 1 &&
        Enemy.Slots.Any(slot => slot?.Definition.SpawnUnitId is not null &&
                                slot.Definition.RequiredTechLevel >= Enemy.TechLevel);

    /// <summary>
    /// In tech-limited mode, once the AI reaches age 2 or later it first
    /// upgrades an existing producer into a unit of the current age before
    /// opening more roots. Without this rule the root plan keeps spending on
    /// older buildings (including upgrade bases) and the age's units never
    /// reach the field in short games. Only zero-lumber upgrades qualify so the
    /// AI does not bank for a legendary tier-3 building while its army idles.
    /// </summary>
    private ProductionAiDecision? ChooseTechTierUpgrade(bool onlyAffordable)
    {
        if (!IsTechModeEnabled || Enemy.TechLevel < 2 || HasCurrentTechTierProducer())
        {
            return null;
        }

        // First pass: keep zero-lumber tier upgrades as top priority so we never
        // delay pending tech research unnecessarily.
        var decision = FindTechTierUpgrade(onlyAffordable, allowLumberCost: false);
        if (decision is not null)
        {
            return decision;
        }

        // Second pass: once at top tech tier (or no further tech lumber is needed),
        // allow lumber-costing upgrades so races whose T3 lines cost lumber can
        // actually field tier-3 units.
        if (Enemy.TechLevel >= 3)
        {
            return FindTechTierUpgrade(onlyAffordable, allowLumberCost: true);
        }

        return null;
    }

    private ProductionAiDecision? FindTechTierUpgrade(bool onlyAffordable, bool allowLumberCost)
    {
        foreach (var upgradeId in ProductionAiUpgradeOrder())
        {
            if (upgradeId is null)
            {
                continue;
            }

            var upgrade = _data.GetBuilding(upgradeId);
            if (upgrade.RequiredTechLevel != Enemy.TechLevel)
            {
                continue;
            }

            if (!allowLumberCost && upgrade.LumberCost > 0)
            {
                continue;
            }

            if (allowLumberCost && upgrade.LumberCost <= 0)
            {
                continue;
            }

            var sourceId = upgrade.PreviousBuildingId!;
            var completed = Enemy.Slots
                .Select((slot, index) => (Slot: slot, Index: index))
                .FirstOrDefault(item => item.Slot is { IsUnderConstruction: false } &&
                                        item.Slot.Definition.Id == sourceId);
            if (completed.Slot is null)
            {
                continue;
            }

            var needsFood = upgrade.IsLegendary && Enemy.FoodUsed >= Enemy.FoodCap;
            if (onlyAffordable && (!CanAffordProductionAi(upgrade, respectTechReserve: true) || needsFood))
            {
                continue;
            }

            return new ProductionAiDecision(
                upgrade,
                completed.Index,
                IsUpgrade: true,
                NeedsFoodPurchase: needsFood);
        }

        return null;
    }

    /// <summary>
    /// Research gets priority over construction once the opening two producers
    /// exist, but only when it is actually affordable. No gold is reserved for
    /// research: the AI keeps buying every affordable unlocked plan entry just
    /// like in the default (tech-off) mode, and only banks gold for the next
    /// research step after all unlocked plan entries have been built.
    /// </summary>
    private bool TechOpeningComplete =>
        !IsTechModeEnabled || ProductionAiProducerCount() >= TechOpeningProducerTarget;

    private bool IsTechLocked(BuildingDefinition definition)
    {
        var production = _enemySlice.ProductionRules;
        return production is not null &&
               (production.EnforceTechRequirements || IsTechModeEnabled) &&
               Enemy.TechLevel < definition.RequiredTechLevel;
    }

    private sealed record ProductionAiDecision(
        BuildingDefinition Definition,
        int? PreferredSlot,
        bool IsUpgrade,
        bool NeedsFoodPurchase,
        int? PlanIndex = null);

    /// <summary>Gold sink: spend 1000 gold for one permanent food cap, at most nine successful purchases.</summary>
    public const int FoodPurchaseCost = 1000;
    public const int FoodPurchaseLimit = 9;

    public bool CanPlayerBuyFoodIncrease(out string message)
    {
        if (!_slice.IsProduction || Outcome != BattleOutcome.Ongoing)
        {
            message = "当前无法购买食物补给。";
            return false;
        }

        if (Player.FoodPurchases >= FoodPurchaseLimit)
        {
            message = $"食物补给已达{FoodPurchaseLimit}次上限。";
            return false;
        }

        if (Player.Gold < FoodPurchaseCost)
        {
            message = $"金币不足，需要{FoodPurchaseCost}金。";
            return false;
        }

        message = "可购买";
        return true;
    }

    public bool TryPlayerBuyFoodIncrease(out string message)
    {
        if (!CanPlayerBuyFoodIncrease(out message))
        {
            return false;
        }

        PurchaseFood(Player);
        message = $"已花费{FoodPurchaseCost}金，食物上限提高到{Player.FoodCap}。";
        return true;
    }

    /// <summary>
    /// Automatic gold/lumber exchange. Both guards are evaluated from the
    /// pre-exchange snapshot, so a rich player with lumber below 550 can
    /// receive both bundles in the same exchange.
    /// </summary>
    public bool TryPlayerPurchaseWood(out string message) => TryPurchaseWood(Player, out message);

    private bool TryPurchaseWood(FactionState faction, out string message)
    {
        if (!_slice.IsProduction || Outcome != BattleOutcome.Ongoing)
        {
            message = "当前无法购木。";
            return false;
        }

        var startingGold = faction.Gold;
        var startingLumber = faction.Lumber;
        var bought = new List<string>();
        if (startingGold > 1000 && startingLumber < 550)
        {
            // The two guards below are evaluated from the pre-exchange snapshot.
            faction.Gold -= 250;
            faction.Lumber += 500;
            bought.Add("250金→500木");
        }

        if (startingGold > 2000 && startingLumber < 1500)
        {
            faction.Gold -= 750;
            faction.Lumber += 1500;
            bought.Add("750金→1500木");
        }

        if (bought.Count == 0)
        {
            message = "购木条件未满足：金>1000且木<550时可扣250金换500木；金>2000且木<1500时可扣750金换1500木。";
            return false;
        }

        message = "已按购木规则兑换：" + string.Join("；", bought) + "。";
        return true;
    }

    private static void PurchaseFood(FactionState faction)
    {
        faction.Gold -= FoodPurchaseCost;
        faction.FoodCap++;
        faction.FoodPurchases++;
    }

    /// <summary>
    /// Technology mode spends nothing on roots or upgrades while the next
    /// research step is unlocked and not yet affordable, and idles during the
    /// one-second research window instead of slipping an extra root in between
    /// two research steps. Without this rule age 2 gold was siphoned by Orc
    /// h02U (~50 seconds late), age 3 gold was spent on mid-game roots right
    /// after the age-2 producer finished, and cheap first-step research let the
    /// AI build an optional tier-0 root during the research gap.
    /// </summary>
    /// <summary>
    /// Before researching Tech2/Tech3 the AI needs a completed producer from
    /// the previous tier. When that roster piece is missing, bank for and
    /// build the cheapest such producer instead of spending the gold on
    /// unrelated roots (which used to starve AI tech progression).
    /// </summary>
    private ProductionAiDecision? ChooseMissingTechRosterDecision(bool onlyAffordable)
    {
        if (!IsTechModeEnabled || !TechOpeningComplete || TechResearchRosterReady)
        {
            return null;
        }

        var next = GetNextTechUpgrade(Enemy);
        if (next is null || next.GrantsTechLevel < 2)
        {
            return null;
        }

        var requiredTier = next.GrantsTechLevel - 1;
        ProductionAiDecision? best = null;
        foreach (var buildingId in _enemySlice.Buildings)
        {
            var candidate = _data.GetBuilding(buildingId);
            if (candidate.SpawnUnitId is null || candidate.PreviousBuildingId is not null ||
                candidate.RequiredTechLevel != requiredTier || IsTechLocked(candidate) ||
                IsTechModeBlockedBasicRoot(candidate) || FirstEmptyProductionAiSlot() is not int slot)
            {
                continue;
            }

            if (onlyAffordable && !CanAffordProductionAi(candidate, respectTechReserve: false))
            {
                continue;
            }

            var planIndex = _productionAiRemainingRoots.IndexOf(buildingId);
            var decision = new ProductionAiDecision(
                candidate,
                slot,
                IsUpgrade: false,
                NeedsFoodPurchase: candidate.IsLegendary && Enemy.FoodUsed >= Enemy.FoodCap,
                PlanIndex: planIndex >= 0 ? planIndex : null);
            if (onlyAffordable)
            {
                return decision;
            }

            if (best is null || candidate.GoldCost < best.Definition.GoldCost)
            {
                best = decision;
            }
        }

        foreach (var upgradeId in ProductionAiUpgradeOrder())
        {
            if (upgradeId is null)
            {
                continue;
            }

            var upgrade = _data.GetBuilding(upgradeId);
            if (upgrade.RequiredTechLevel != requiredTier ||
                upgrade.SpawnUnitId is null || IsTechLocked(upgrade) || upgrade.PreviousBuildingId is not { } sourceId)
            {
                continue;
            }

            var source = Enemy.Slots
                .Select((slot, index) => (Slot: slot, Index: index))
                .FirstOrDefault(item => item.Slot is { IsUnderConstruction: false } &&
                                        item.Slot.Definition.Id == sourceId);
            if (source.Slot is null || (onlyAffordable && !CanAffordProductionAi(upgrade, respectTechReserve: false)))
            {
                continue;
            }

            var decision = new ProductionAiDecision(
                upgrade, source.Index, IsUpgrade: true, NeedsFoodPurchase: false);
            if (onlyAffordable)
            {
                return decision;
            }

            if (best is null || upgrade.GoldCost < best.Definition.GoldCost)
            {
                best = decision;
            }
        }

        return best;
    }

    private bool CanAffordProductionAi(BuildingDefinition definition, bool respectTechReserve) =>
        CanAffordProductionAiCore(definition, respectTechReserve, ignoreShopFloor: false);

    private bool CanAffordProductionAiCore(
        BuildingDefinition definition,
        bool respectTechReserve,
        bool ignoreShopFloor)
    {
        if (!CanAfford(Enemy, definition))
        {
            return false;
        }

        if (respectTechReserve && IsTechModeEnabled && Enemy.TechStructure is not { IsBusy: true })
        {
            var next = GetNextTechUpgrade(Enemy);
            if (next is not null && TechOpeningComplete && TechResearchRosterReady)
            {
                var goldReserve = (int)Math.Ceiling(next.GoldCost * 0.5);
                if (Enemy.Gold - definition.GoldCost < goldReserve)
                {
                    return false;
                }

                if (definition.LumberCost > 0 && Enemy.Lumber - definition.LumberCost < next.LumberCost)
                {
                    return false;
                }
            }
        }

        // In tech mode, outdated (below-current-tech-tier) purchases hold a gold
        // floor so income pools for shop items instead of being swept on old-tier
        // buildings. Current-tech-tier buildings/upgrades, new tech-roster
        // prerequisites (respectTechReserve: false), technology research and
        // non-tech-mode construction never wait on this shop floor.
        if (respectTechReserve && !ignoreShopFloor && IsTechModeEnabled && definition.RequiredTechLevel < Enemy.TechLevel)
        {
            var shop = SliceOf(Enemy.Id).ProductionRules?.AiShop;
            if (shop is { Enabled: true, OptionalProductionGoldFloor: > 0 } &&
                ElapsedSeconds >= shop.MinElapsedSeconds &&
                (!IsTechModeEnabled || Enemy.TechLevel >= 1) &&
                Enemy.Gold - definition.GoldCost < shop.OptionalProductionGoldFloor)
            {
                return false;
            }
        }

        return true;
    }

    private ProductionAiDecision? ChooseProductionAiAction(bool onlyAffordable = false)
    {

        if (ChooseMissingTechRosterDecision(onlyAffordable) is { } rosterDecision)
        {
            return rosterDecision;
        }

        if (IsTechModeEnabled && Enemy.TechLevel >= 2 && !HasCurrentTechTierProducer())
        {
            var tierUpgrade = ChooseTechTierUpgrade(onlyAffordable);
            if (tierUpgrade is not null)
            {
                return tierUpgrade;
            }

            if (ChooseTechTierUpgrade(onlyAffordable: false) is not null)
            {
                // A current-age upgrade is reachable but not affordable yet:
                // bank toward it instead of spending on roots or older upgrades.
                return null;
            }
        }

        var emptySlotCount = Enemy.Slots.Count(slot => slot is null);
        if (emptySlotCount > 0)
        {
            if (ChoosePriorityFunctionalBuildingDecision(onlyAffordable) is { } functionalDecision)
            {
                return functionalDecision;
            }

            if (!onlyAffordable)
            {
                for (var index = 0; index < _productionAiRemainingRoots.Count; index++)
                {
                    var candidate = _data.GetBuilding(_productionAiRemainingRoots[index]);
                    if (IsTechModeBlockedBasicRoot(candidate))
                    {
                        continue;
                    }

                    var planned = CreateProductionAiRootDecision(candidate, index);
                    if (planned is not null)
                    {
                        return planned;
                    }
                }

                if (_productionAiRemainingRoots.Count == 0)
                {
                    var fallbackDefinition = _data.GetBuilding(ProductionAiFallbackRootId);
                    if (!IsTechModeBlockedBasicRoot(fallbackDefinition))
                    {
                        var fallback = CreateProductionAiRootDecision(fallbackDefinition, null);
                        if (fallback is not null)
                        {
                            return fallback;
                        }
                    }
                }
            }
            else
            {
                // If the head of the plan is an expensive luxury, do not
                // idle until its full price arrives: pick the first remaining
                // planned root that can be paid for right now. A food-gated
                // legendary still waits until a food slot is free.
                for (var index = 0; index < _productionAiRemainingRoots.Count; index++)
                {
                    var candidate = _data.GetBuilding(_productionAiRemainingRoots[index]);
                    var needsFood = candidate.IsLegendary && Enemy.FoodUsed >= Enemy.FoodCap;
                    if (needsFood || !CanAffordProductionAi(candidate, respectTechReserve: true) || IsTechLocked(candidate) ||
                        IsTechModeBlockedBasicRoot(candidate))
                    {
                        continue;
                    }

                    var affordable = CreateProductionAiRootDecision(candidate, index);
                    if (affordable is not null)
                    {
                        return affordable;
                    }
                }

                if (_productionAiRemainingRoots.Count == 0)
                {
                    var fallback = _data.GetBuilding(ProductionAiFallbackRootId);
                    if (CanAffordProductionAi(fallback, respectTechReserve: true) && !IsTechLocked(fallback) &&
                        !IsTechModeBlockedBasicRoot(fallback))
                    {
                        var affordable = CreateProductionAiRootDecision(fallback, null);
                        if (affordable is not null)
                        {
                            return affordable;
                        }
                    }
                }
            }
        }

        foreach (var upgradeId in ProductionAiUpgradeOrder())
        {
            if (upgradeId is null)
            {
                continue;
            }

            var upgrade = _data.GetBuilding(upgradeId);
            var sourceId = upgrade.PreviousBuildingId!;
            var completed = Enemy.Slots
                .Select((slot, index) => (Slot: slot, Index: index))
                .FirstOrDefault(item => item.Slot is { IsUnderConstruction: false } &&
                                        item.Slot.Definition.Id == sourceId);
            if (completed.Slot is not null)
            {
                var needsFood = upgrade.IsLegendary && Enemy.FoodUsed >= Enemy.FoodCap;
                if (onlyAffordable && (!CanAffordProductionAi(upgrade, respectTechReserve: true) || needsFood || IsTechLocked(upgrade)))
                {
                    continue;
                }

                // While the root plan still has an empty slot, never let a
                // fallback upgrade consume lumber reserved for the expensive
                // temple/cannon plan entries. Zero-lumber upgrades are safe.
                if (onlyAffordable && emptySlotCount > 0 && upgrade.LumberCost > 0)
                {
                    continue;
                }

                return new ProductionAiDecision(
                    upgrade,
                    completed.Index,
                    IsUpgrade: true,
                    NeedsFoodPurchase: needsFood);
            }
        }

        return null;
    }

    private IEnumerable<string?> ProductionAiUpgradeOrder()
    {
        var raw = ProductionAiUpgradeOrderRaw();
        if (Difficulty != AiDifficulty.Hard)
        {
            foreach (var id in raw)
            {
                yield return id;
            }

            yield break;
        }

        // On Hard difficulty, prioritize anti-air capable upgrades whenever the
        // player fields 3 or more flying units.
        var playerFlyers = _units.Count(u => u.IsAlive && u.Owner == FactionId.Player && u.Definition.IsFlying);
        if (playerFlyers < 3)
        {
            foreach (var id in raw)
            {
                yield return id;
            }

            yield break;
        }

        var list = raw.ToList();
        list.Sort((a, b) => AntiAirScore(b).CompareTo(AntiAirScore(a)));
        foreach (var id in list)
        {
            yield return id;
        }
    }

    private int AntiAirScore(string? buildingId)
    {
        if (buildingId is null || !_data.Buildings.TryGetValue(buildingId, out var b) ||
            b.SpawnUnitId is not { Length: > 0 } uId ||
            !_data.Units.TryGetValue(uId, out var unit))
        {
            return 0;
        }

        var atk = unit.PrimaryAttack;
        if (atk.Range <= 150.0)
        {
            return 0;
        }

        return atk.Targets.Contains("air", StringComparer.OrdinalIgnoreCase) ? 2 : 1;
    }

    private IEnumerable<string?> ProductionAiUpgradeOrderRaw()
    {
        if (_enemySlice.AiPlan is not null)
        {
            foreach (var id in _enemySlice.AiEconomy.GrowthUpgradeIds)
            {
                yield return id;
            }

            foreach (var id in _enemySlice.AiEconomy.LateUpgradeIds)
            {
                yield return id;
            }

            yield break;
        }

        if (Enemy.Slots.Any(slot => slot?.Definition.Id == "h000" && !slot.IsUnderConstruction))
        {
            yield return "h039";
        }

        if (Enemy.Slots.Any(slot => slot?.Definition.Id == "h039" && !slot.IsUnderConstruction))
        {
            yield return "h036";
        }

        if (Enemy.Slots.Any(slot => slot?.Definition.Id == "h003" && !slot.IsUnderConstruction))
        {
            var hasSharpshooter = Enemy.Slots.Any(slot => slot?.Definition.Id == "h0A1");
            var hasHeavy = Enemy.Slots.Any(slot => slot?.Definition.Id == "h05D");
            if (hasSharpshooter && !hasHeavy)
            {
                yield return "h05D";
            }
            else if (hasHeavy && !hasSharpshooter)
            {
                yield return "h0A1";
            }
            else if (!hasHeavy && !hasSharpshooter)
            {
                // Anti-air branch when the player visibly invested in flyers;
                // otherwise the heavy splash branch. This is a deterministic
                // counter-composition policy, not a balance claim.
                var flying = Player.Slots.Count == 0 ? 0 :
                    _units.Count(unit => unit.IsAlive && unit.Owner == FactionId.Player && unit.Definition.IsFlying);
                yield return flying > 0 ? "h0A1" : "h05D";
            }
        }

        if (Enemy.Slots.Any(slot => slot?.Definition.Id == "h037" && !slot.IsUnderConstruction))
        {
            yield return "h038";
        }

        if (Enemy.Slots.Any(slot => slot?.Definition.Id == "h015" && !slot.IsUnderConstruction))
        {
            yield return "h09J";
        }
    }

    private ProductionAiDecision? ChoosePriorityFunctionalBuildingDecision(bool onlyAffordable)
    {
        var completedCount = Enemy.Slots.Count(slot => slot is not null && !slot.IsUnderConstruction);
        if (completedCount < 4)
        {
            return null;
        }

        // Pick the first planned, unlocked, not-yet-owned functional building that is
        // currently affordable without waiting on the 300g outdated-producer shop floor.
        for (var index = 0; index < _productionAiRemainingRoots.Count; index++)
        {
            var candidate = _data.GetBuilding(_productionAiRemainingRoots[index]);
            if (candidate.SpawnUnitId is not null)
            {
                continue;
            }

            var alreadyOwned = Enemy.Slots.Any(slot => slot?.Definition.Id == candidate.Id);
            var needsFood = candidate.IsLegendary && Enemy.FoodUsed >= Enemy.FoodCap;
            if (alreadyOwned || IsTechLocked(candidate) || needsFood)
            {
                continue;
            }

            if (CanAffordProductionAiCore(candidate, respectTechReserve: true, ignoreShopFloor: true))
            {
                var decision = CreateProductionAiRootDecision(candidate, index);
                if (decision is not null)
                {
                    return decision;
                }
            }
        }

        return null;
    }

    private ProductionAiDecision? CreateProductionAiRootDecision(
        BuildingDefinition definition,
        int? planIndex)
    {
        var needsFood = definition.IsLegendary && Enemy.FoodUsed >= Enemy.FoodCap;
        var slot = FirstEmptyProductionAiSlot();
        if (slot is null)
        {
            return null;
        }

        return new ProductionAiDecision(
            definition,
            slot,
            IsUpgrade: false,
            NeedsFoodPurchase: needsFood,
            PlanIndex: planIndex);
    }

    private bool IsProductionAiDecisionReady(ProductionAiDecision decision)
    {
        var ignoreShopFloor = decision.Definition.SpawnUnitId is null;
        if (!CanAffordProductionAiCore(decision.Definition, respectTechReserve: true, ignoreShopFloor: ignoreShopFloor) ||
            IsTechLocked(decision.Definition))
        {
            return false;
        }

        // RunProductionAi only buys food while keeping a >1000 gold buffer;
        // below that a food-gated legendary is treated as waiting so other
        // affordable plan entries can still be built meanwhile.
        if (decision.NeedsFoodPurchase)
        {
            return Enemy.Gold > FoodPurchaseCost &&
                   Enemy.FoodPurchases < FoodPurchaseLimit;
        }

        return true;
    }

    private int? FirstEmptyProductionAiSlot()
    {
        for (var index = 0; index < Enemy.Slots.Count; index++)
        {
            if (Enemy.Slots[index] is null)
            {
                return index;
            }
        }

        return null;
    }

    private bool ShouldSaveGoldForAiAura()
    {
        var rules = SliceOf(Enemy.Id).ProductionRules?.AiShop;
        if (Difficulty == AiDifficulty.Casual || rules is not { Enabled: true } || ElapsedSeconds < rules.MinElapsedSeconds ||
            ProductionAiProducerCount() < 3 || Tick < _aiAuraSaveCooldownUntilTick)
        {
            return false;
        }

        // Start only after T2 so saving never competes with the early tech
        // opening. Tech roster and current-tier producer upgrades still run
        // during the hold (see RunProductionAi), so research prerequisites and
        // T3 unit supply never stall; only extra root expansion is deferred.
        if (IsTechModeEnabled && Enemy.TechLevel < 2)
        {
            return false;
        }

        // Budget at most one saved permanent aura per game; later items are bought
        // directly from surplus above PostTechGoldReserve in RunAiShop.
        if (rules.PassivePriority.Any(itemId => Enemy.HasItemAura(itemId)))
        {
            return false;
        }

        string? targetId = null;
        foreach (var itemId in rules.PassivePriority)
        {
            if (GetShopStock(FactionId.Enemy, itemId) is not { Count: > 0 }) continue;
            var price = GetShopPriceFor(FactionId.Enemy, itemId);
            if (price is null) continue;
            targetId = itemId;
            break;
        }

        if (targetId is null)
        {
            _aiAuraSaveTargetId = null;
            return false;
        }

        if (_aiAuraSaveTargetId != targetId)
        {
            _aiAuraSaveTargetId = targetId;
            _aiAuraSaveStartTick = Tick;
        }

        // Hold construction until the aura is actually bought (or the bounded
        // save window expires), not merely until gold crosses the price on a
        // non-shop tick, so the accumulated gold cannot be spent before the
        // next shop evaluation.
        if (Tick - _aiAuraSaveStartTick >= ToTicks(100.0))
        {
            _aiAuraSaveTargetId = null;
            _aiAuraSaveCooldownUntilTick = Tick + ToTicks(20.0);
            return false;
        }

        return true;
    }

    private bool TryRunNuclearAi()
    {
        if (!IsNuclearModeEnabled || Difficulty == AiDifficulty.Casual || Enemy.NuclearLauncherStock <= 0)
        {
            return false;
        }

        if (GetNuclearLauncherCount(FactionId.Enemy) >= 2 || ProductionAiProducerCount() < 2)
        {
            return false;
        }

        var slot = FirstEmptyProductionAiSlot();
        if (slot is null || !_data.Buildings.TryGetValue(NuclearLauncherBuildingId, out var nukeDef))
        {
            return false;
        }

        if (Enemy.Gold < nukeDef.GoldCost + 200 ||
            !CanAffordProductionAiCore(nukeDef, respectTechReserve: true, ignoreShopFloor: true))
        {
            return false;
        }

        if (!TryStartBuilding(Enemy, nukeDef, out _, preferredSlot: slot))
        {
            return false;
        }

        Enemy.NuclearLauncherStock--;
        Enemy.NuclearLauncherPurchases++;
        return true;
    }

    private void RunProductionAi()
    {
        if (ShouldSaveGoldForAiAura())
        {
            RunAuraSaveProducerUpkeep();
            return;
        }

        if (TryRunNuclearAi())
        {
            return;
        }

        if (TryPurchaseWood(Enemy, out _))
        {
            return;
        }

        _aiPhase = Enemy.Slots.Any(slot => slot is null)
            ? AiEconomyPhase.Opening
            : AiEconomyPhase.Growth;
        var decision = ChooseProductionAiAction();
        if (decision is null)
        {
            _aiPhase = AiEconomyPhase.Complete;
            return;
        }

        // Do not starve a developing lineup for an unaffordable planned item
        // (or a food-gated legendary while saving): if the nominal next plan
        // entry is not ready, use any currently affordable alternative (the
        // first affordable remaining root, or a safe upgrade) meanwhile.
        if (!IsProductionAiDecisionReady(decision))
        {
            var alternative = ChooseProductionAiAction(onlyAffordable: true);
            if (alternative is null)
            {
                return;
            }

            decision = alternative;
        }

        if (decision.NeedsFoodPurchase)
        {
            // IsProductionAiDecisionReady has checked both the AI reserve and the purchase cap.
            PurchaseFood(Enemy);
            return;
        }

        var definition = decision.Definition;

        if (decision.IsUpgrade && decision.PreferredSlot is int upgradeSlot)
        {
            var source = Enemy.Slots[upgradeSlot];
            if (source is null || source.IsUnderConstruction)
            {
                return;
            }

            TryStartBuilding(Enemy, definition, out _, preferredSlot: upgradeSlot, strictSlot: true);
            return;
        }

        if (decision.PreferredSlot is int preferred)
        {
            if (TryStartBuilding(Enemy, definition, out _, preferredSlot: preferred) &&
                decision.PlanIndex is int planIndex &&
                planIndex >= 0 &&
                planIndex < _productionAiRemainingRoots.Count)
            {
                // Remove only the plan entry that was actually accepted (it
                // may be a cheaper entry further down the list). Upgrades
                // never touch this list; otherwise an upgraded h000 would
                // look "missing" and the fallback could buy infinite legend
                // upgrades in the remaining empty slots.
                _productionAiRemainingRoots.RemoveAt(planIndex);
            }
        }
    }

    /// <summary>
    /// During a one-time aura save only tech-critical producers are maintained:
    /// missing tech roster producers and current-age unit upgrades. Root spam
    /// and non-tier luxury upgrades are deferred so the saved gold reaches the
    /// shop, while research prerequisites and unit supply never stop.
    /// </summary>
    private void RunAuraSaveProducerUpkeep()
    {
        var decision = ChooseMissingTechRosterDecision(onlyAffordable: true) ??
                       ChooseTechTierUpgrade(onlyAffordable: true);
        if (decision is null || IsTechLocked(decision.Definition))
        {
            return;
        }

        if (decision.PreferredSlot is int slot)
        {
            if (TryStartBuilding(Enemy, decision.Definition, out _, preferredSlot: slot, strictSlot: decision.IsUpgrade) &&
                !decision.IsUpgrade &&
                decision.PlanIndex is int planIndex &&
                planIndex >= 0 && planIndex < _productionAiRemainingRoots.Count)
            {
                _productionAiRemainingRoots.RemoveAt(planIndex);
            }
        }
    }

    private ProductionAiDecision? ChooseProductionAiWaitingDecision(int emptySlotCount)
    {
        // While nothing is affordable yet, report the legal candidate with the
        // lowest gold price: that is the item the fallback will actually buy
        // first as income arrives. Ties keep the order used by the fallback
        // (roots in plan order before upgrades).
        ProductionAiDecision? best = null;
        void Consider(ProductionAiDecision candidate)
        {
            if (best is null || candidate.Definition.GoldCost < best.Definition.GoldCost)
            {
                best = candidate;
            }
        }

        for (var index = 0; index < _productionAiRemainingRoots.Count; index++)
        {
            var definition = _data.GetBuilding(_productionAiRemainingRoots[index]);
            if (definition.LumberCost > Enemy.Lumber)
            {
                continue;
            }

            if ((definition.IsLegendary && Enemy.FoodUsed >= Enemy.FoodCap) ||
                IsTechLocked(definition) ||
                IsTechModeBlockedBasicRoot(definition))
            {
                continue;
            }

            var decision = CreateProductionAiRootDecision(definition, index);
            if (decision is not null)
            {
                Consider(decision);
            }
        }

        if (_productionAiRemainingRoots.Count == 0 && emptySlotCount > 0)
        {
            var fallback = _data.GetBuilding(ProductionAiFallbackRootId);
            if (fallback.LumberCost <= Enemy.Lumber && !fallback.IsLegendary &&
                !IsTechLocked(fallback) && !IsTechModeBlockedBasicRoot(fallback))
            {
                var decision = CreateProductionAiRootDecision(fallback, null);
                if (decision is not null)
                {
                    Consider(decision);
                }
            }
        }

        foreach (var upgradeId in ProductionAiUpgradeOrder())
        {
            if (upgradeId is null)
            {
                continue;
            }

            var upgrade = _data.GetBuilding(upgradeId);
            var sourceId = upgrade.PreviousBuildingId!;
            var completed = Enemy.Slots
                .Select((slot, index) => (Slot: slot, Index: index))
                .FirstOrDefault(item => item.Slot is { IsUnderConstruction: false } &&
                                        item.Slot.Definition.Id == sourceId);
            if (completed.Slot is null)
            {
                continue;
            }

            var needsFood = upgrade.IsLegendary && Enemy.FoodUsed >= Enemy.FoodCap;
            if (needsFood || upgrade.LumberCost > Enemy.Lumber || IsTechLocked(upgrade))
            {
                continue;
            }

            if (emptySlotCount > 0 && upgrade.LumberCost > 0)
            {
                continue;
            }

            Consider(new ProductionAiDecision(
                upgrade,
                completed.Index,
                IsUpgrade: true,
                NeedsFoodPurchase: false));
        }

        return best;
    }

    private AiActionStatus GetProductionAiStatus()
    {
        var emptySlotCount = Enemy.Slots.Count(slot => slot is null);
        var empty = emptySlotCount > 0;
        var phase = empty ? AiEconomyPhase.Opening : AiEconomyPhase.Growth;
        // Age 2+ banking toward a current-age producer upgrade is not a
        // research wait: report the target building as the next step so the
        // HUD does not mislabel it as "科技研究". Check before the waiting
        // branch: ChooseProductionAiAction() returns the unaffordable tier
        // upgrade as its nominal decision rather than null. If another
        // current-age upgrade is already affordable, fall through so the
        // status reports the upgrade RunProductionAi will actually pick.
        if (IsTechModeEnabled && Enemy.TechLevel >= 2 && !HasCurrentTechTierProducer() &&
            ChooseTechTierUpgrade(onlyAffordable: false) is { } bankedTierUpgrade &&
            !IsProductionAiDecisionReady(bankedTierUpgrade) &&
            ChooseTechTierUpgrade(onlyAffordable: true) is null)
        {
            return new AiActionStatus(
                phase,
                bankedTierUpgrade.Definition.Id,
                WaitingForResources: true);
        }

        var decision = ChooseProductionAiAction();
        if (decision is null)
        {
            if (IsTechModeEnabled &&
                (GetNextTechUpgrade(Enemy) is not null || Enemy.TechStructure is { IsBusy: true }))
            {
                return new AiActionStatus(
                    phase,
                    null,
                    Enemy.TechStructure is not { IsBusy: true },
                    null,
                    SavingForTechnology: true);
            }

            return new AiActionStatus(AiEconomyPhase.Complete, null, false);
        }

        var waiting = !IsProductionAiDecisionReady(decision);
        if (waiting)
        {
            // Status must mirror what the AI will actually do next: when the
            // planned head is unaffordable but a cheaper remaining root (or a
            // safe upgrade) is affordable, report that instead of "waiting".
            var alternative = ChooseProductionAiAction(onlyAffordable: true);
            if (alternative is not null)
            {
                decision = alternative;
                waiting = false;
            }
            else
            {
                var upcoming = ChooseProductionAiWaitingDecision(emptySlotCount);
                if (upcoming is not null)
                {
                    decision = upcoming;
                }
                else if (IsTechLocked(decision.Definition) &&
                         (GetNextTechUpgrade(Enemy) is not null ||
                          Enemy.TechStructure is { IsBusy: true }))
                {
                    // Every remaining plan entry waits on the next research
                    // step: report that saving instead of naming a locked building.
                    return new AiActionStatus(
                        phase,
                        null,
                        Enemy.TechStructure is not { IsBusy: true },
                        null,
                        SavingForTechnology: true);
                }
            }
        }

        BattleLane? lane = decision.PreferredSlot is int slot
            ? DefaultLaneForSlot(slot)
            : null;
        return new AiActionStatus(
            phase,
            decision.Definition.Id,
            waiting,
            lane);
    }
}
