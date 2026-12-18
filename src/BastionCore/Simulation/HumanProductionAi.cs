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

    private ProductionAiDecision? ChooseProductionAiAction(bool onlyAffordable = false)
    {
        var emptySlotCount = Enemy.Slots.Count(slot => slot is null);
        if (emptySlotCount > 0)
        {
            if (!onlyAffordable)
            {
                if (_productionAiRemainingRoots.Count > 0)
                {
                    var planned = CreateProductionAiRootDecision(
                        _data.GetBuilding(_productionAiRemainingRoots[0]), 0);
                    if (planned is not null)
                    {
                        return planned;
                    }
                }
                else
                {
                    var fallback = CreateProductionAiRootDecision(_data.GetBuilding(ProductionAiFallbackRootId), null);
                    if (fallback is not null)
                    {
                        return fallback;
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
                    if (needsFood || !CanAfford(Enemy, candidate) || IsTechLocked(candidate))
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
                    if (CanAfford(Enemy, fallback) && !IsTechLocked(fallback))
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
                if (onlyAffordable && (!CanAfford(Enemy, upgrade) || needsFood || IsTechLocked(upgrade)))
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

    private ProductionAiDecision? CreateProductionAiRootDecision(
        BuildingDefinition definition,
        int? planIndex)
    {
        var needsFood = definition.IsLegendary && Enemy.FoodUsed >= Enemy.FoodCap;
        var isProducer = definition.SpawnUnitId is not null;
        var topLoad = Enemy.Slots.Count(slot =>
            slot is not null && (!isProducer || slot.Definition.SpawnUnitId is not null) &&
            slot.Lane == BattleLane.Top);
        var bottomLoad = Enemy.Slots.Count(slot =>
            slot is not null && (!isProducer || slot.Definition.SpawnUnitId is not null) &&
            slot.Lane == BattleLane.Bottom);
        if (!isProducer)
        {
            topLoad = Enemy.Slots.Count(slot => slot is not null && slot.Lane == BattleLane.Top);
            bottomLoad = Enemy.Slots.Count(slot => slot is not null && slot.Lane == BattleLane.Bottom);
        }

        var preferredLane = topLoad <= bottomLoad ? BattleLane.Top : BattleLane.Bottom;
        var slot = FirstEmptyProductionAiSlot(preferredLane) ?? FirstEmptyProductionAiSlot(
            preferredLane == BattleLane.Top ? BattleLane.Bottom : BattleLane.Top);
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
        if (!CanAfford(Enemy, decision.Definition) || IsTechLocked(decision.Definition))
        {
            return false;
        }

        // RunProductionAi only buys food while keeping a >1000 gold buffer;
        // below that a food-gated legendary is treated as waiting so other
        // affordable plan entries can still be built meanwhile.
        return !decision.NeedsFoodPurchase ||
               (Enemy.Gold > FoodPurchaseCost && Enemy.FoodPurchases < FoodPurchaseLimit);
    }

    private int? FirstEmptyProductionAiSlot(BattleLane lane)
    {
        var start = lane == BattleLane.Top ? 0 : 9;
        var end = lane == BattleLane.Top ? 9 : 15;
        for (var index = start; index < end; index++)
        {
            if (Enemy.Slots[index] is null)
            {
                return index;
            }
        }

        return null;
    }

    private void RunProductionAi()
    {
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

            if ((definition.IsLegendary && Enemy.FoodUsed >= Enemy.FoodCap) || IsTechLocked(definition))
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
            if (fallback.LumberCost <= Enemy.Lumber && !fallback.IsLegendary && !IsTechLocked(fallback))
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
        var decision = ChooseProductionAiAction();
        if (decision is null)
        {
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
            }
        }

        BattleLane? lane = decision.PreferredSlot is int slot
            ? DefaultLaneForSlot(slot)
            : null;
        return new AiActionStatus(
            empty ? AiEconomyPhase.Opening : AiEconomyPhase.Growth,
            decision.Definition.Id,
            waiting,
            lane);
    }
}
