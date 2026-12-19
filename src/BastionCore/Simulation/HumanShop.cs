using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

public readonly record struct ShopStock(int Count, int Capacity, long NextSupplyTicks, bool AwaitingFirstSale);

/// <summary>Gold/lumber price of one shop card before stock or ownership rules.</summary>
public readonly record struct ShopPrice(int Gold, int Lumber);


// A fixed carrier for items purchased via map placement. Synthesis consumes the
// old source, so its attack and armor coverage disappear together.
public sealed record PlacedItem(string Id, double X, double Y)
{
    internal long NextAttackTick { get; set; }
    internal double DistanceSquared(double x, double y) => (x - X) * (x - X) + (y - Y) * (y - Y);
}

public sealed partial class BattleSimulation
{
    public const double ExplosiveAttackRadius = 750;
    public const double ExplosiveArmorRadius = 500;
    public const double RepairRadius = 700;

    // First listing delay, stock capacity and refill interval. I00B is managed
    // by the nuclear shop. Syntheses and activations of owned orbs skip stock.
    private readonly record struct Supply(int FirstSeconds, int Capacity, int RefillSeconds);
    private static readonly Dictionary<string, Supply> ShopSupplies = new(StringComparer.Ordinal)
    {
        ["I006"] = new(30, 1, 150),
        ["I00J"] = new(30, 1, 150),
        ["I008"] = new(300, 1, 60),
        ["I007"] = new(600, 1, 60),
        ["I003"] = new(30, 1, 10000),
        ["I00A"] = new(30, 1, 10000),
        ["I00G"] = new(30, 1, 10000),
        ["I00E"] = new(60, 1, 10000),
        ["I009"] = new(30, 1, 60),
        ["I001"] = new(30, 1, 90),
        ["I002"] = new(150, 1, 300),
        ["I00C"] = new(0, 1, 120),
        ["I00F"] = new(440, 1, 120),
        ["I005"] = new(30, 2, 90),
    };

    private readonly Dictionary<string, long> _fullStockAt = new(StringComparer.Ordinal);

    /// <summary>
    /// Shop display price for one item. Owned orb reuse is free and is handled
    /// by the caller; this table mirrors the core purchase costs so the UI
    /// never hardcodes economy values.
    /// </summary>
    public ShopPrice? GetShopPrice(string itemId)
    {
        if (_playerSlice.ProductionRules?.ExclusiveShopItems is { } exclusive)
        {
            foreach (var item in exclusive)
            {
                if (string.Equals(item.Id, itemId, StringComparison.Ordinal))
                {
                    return new ShopPrice(item.GoldCost, item.LumberCost);
                }
            }
        }

        return itemId switch
    {
        "I006" or "I00J" => new ShopPrice(LightningBallGoldCost, 0),
        "I008" => new ShopPrice(DoubleAttackGoldCost, 0),
        "I007" => new ShopPrice(QuadAttackGoldCost, 0),
        "I003" => new ShopPrice(AttackDrumGoldCost, 0),
        "I00A" => new ShopPrice(ItemSpeedHornGoldCost, 0),
        "I00E" => new ShopPrice(ManaRuneGoldCost, 0),
        "I00G" => new ShopPrice(BloodMoonGoldCost, 0),
        "I009" => new ShopPrice(RepairSongGoldCost, 0),
        "I001" => new ShopPrice(ExplosiveStaffI001GoldCost, ExplosiveStaffI001LumberCost),
        "I002" => new ShopPrice(ExplosiveStaffI002GoldCost, ExplosiveStaffI002LumberCost),
        "I00C" => new ShopPrice(MineItemGoldCost, 0),
        "I00F" => new ShopPrice(SpellbookI00FGoldCost, 0),
        "I005" => new ShopPrice(HealingScrollGoldCost, 0),
        "h012" => new ShopPrice(_data.GetBuilding("h012").GoldCost, _data.GetBuilding("h012").LumberCost),
        "I00B" => new ShopPrice(NuclearLauncherGoldCost, 0),
        _ => null,
        };
    }

    private bool TryGetShopSupply(string itemId, out Supply supply)
    {
        if (ShopSupplies.TryGetValue(itemId, out supply))
        {
            return true;
        }

        if (_playerSlice.ProductionRules?.ExclusiveShopItems is { } exclusive)
        {
            foreach (var item in exclusive)
            {
                if (string.Equals(item.Id, itemId, StringComparison.Ordinal))
                {
                    supply = new Supply(
                        Math.Max(0, (int)Math.Round(item.FirstAvailableSeconds)),
                        item.StockCapacity,
                        Math.Max(1, (int)Math.Round(item.RefillSeconds)));
                    return true;
                }
            }
        }

        supply = default;
        return false;
    }

    public ShopStock? GetShopStock(string itemId)
    {
        if (!_slice.IsProduction || !TryGetShopSupply(itemId, out var rule))
        {
            return null;
        }

        var first = rule.FirstSeconds * SimConstants.TicksPerSecond;
        if (Tick < first)
        {
            return new ShopStock(0, rule.Capacity, first - Tick, true);
        }

        // Each purchase appends one replenishment to the existing queue.
        var remaining = _fullStockAt.GetValueOrDefault(itemId) - Tick;
        if (remaining <= 0)
        {
            return new ShopStock(rule.Capacity, rule.Capacity, 0, false);
        }

        var interval = rule.RefillSeconds * SimConstants.TicksPerSecond;
        var missing = (int)((remaining - 1) / interval) + 1;
        return new ShopStock(rule.Capacity - missing, rule.Capacity, (remaining - 1) % interval + 1, false);
    }

    private bool TakeStock(string itemId, out string message)
    {
        if (GetShopStock(itemId) is not { } stock || stock.Count == 0)
        {
            message = "尚未上架或售罄，请等待补货。";
            return false;
        }

        if (!TryGetShopSupply(itemId, out var supply))
        {
            message = "尚未上架或售罄，请等待补货。";
            return false;
        }

        var previous = _fullStockAt.GetValueOrDefault(itemId);
        _fullStockAt[itemId] = Math.Max(previous, Tick) + supply.RefillSeconds * SimConstants.TicksPerSecond;
        message = string.Empty;
        return true;
    }

    /// <summary>
    /// Buys one race-exclusive shop card from the player's production preset
    /// (機械: I0M1 超频模块 / I0M2 能量护盾). Other races have no matching
    /// entries, so the same call cleanly reports that the item is unavailable.
    /// </summary>
    public bool TryPlayerBuyExclusiveShopItem(string itemId, out string message)
    {
        if (!_slice.IsProduction || Outcome != BattleOutcome.Ongoing)
        {
            message = "当前对局不能购买该道具。";
            return false;
        }

        ExclusiveShopItemRule? rule = null;
        if (_playerSlice.ProductionRules?.ExclusiveShopItems is { } items)
        {
            foreach (var item in items)
            {
                if (string.Equals(item.Id, itemId, StringComparison.Ordinal))
                {
                    rule = item;
                    break;
                }
            }
        }

        if (rule is null)
        {
            message = "当前种族商店没有该商品。";
            return false;
        }

        if (Player.Gold < rule.GoldCost || Player.Lumber < rule.LumberCost)
        {
            message = $"{rule.Name}需要 {rule.GoldCost} 金、{rule.LumberCost} 木。";
            return false;
        }

        if (!TakeStock(itemId, out message))
        {
            return false;
        }

        Player.Gold -= rule.GoldCost;
        Player.Lumber -= rule.LumberCost;
        if (rule.Effect == "attack_speed")
        {
            var expires = Tick + ToTicks(rule.DurationSeconds);
            Player.MechOverclockExpiresAtTick = Math.Max(Player.MechOverclockExpiresAtTick, expires);
            Player.MechOverclockBonus = rule.Value;
            message = $"已使用{rule.Name}：全图友军攻击速度提高 {rule.Value * 100:0.#}%，持续 {rule.DurationSeconds:0.#} 秒。";
            return true;
        }

        var armor = (int)Math.Round(rule.Value);
        var affected = 0;
        foreach (var unit in _units)
        {
            if (!unit.IsAlive || unit.Owner != FactionId.Player || unit.ShieldLevel > 0)
            {
                continue;
            }

            unit.ShieldLevel = 1;
            unit.ShieldArmorBonus = armor;
            affected++;
        }

        message = $"已使用{rule.Name}：为 {affected} 个存活友军附加蓝盾（+{armor} 护甲，抵挡 1 次敌方建筑特殊伤害）。";
        return true;
    }

    public bool CanPlacePlayerItem(string itemId, double x, double y, out string message)
    {
        if (!_slice.IsProduction || Outcome != BattleOutcome.Ongoing ||
            itemId is not ("I001" or "I002" or "I009"))
        {
            message = "当前无法放置该道具，至尊爆破法杖需合成。";
            return false;
        }

        if (!double.IsFinite(x) || !double.IsFinite(y) || x < 0 || x > BattleGeometry.ArenaWidth / 2 ||
            y < BattleGeometry.ArenaPlayfieldTop || y >= BattleGeometry.ArenaPlayfieldBottom)
        {
            message = "请在己方半场内选择落点。";
            return false;
        }

        if (GetShopStock(itemId) is not { Count: > 0 })
        {
            message = "尚未上架或售罄，请等待补货。";
            return false;
        }

        var (gold, lumber) = PlacedItemCost(itemId);
        if (Player.Gold < gold || Player.Lumber < lumber)
        {
            message = $"需要 {gold} 金、{lumber} 木。";
            return false;
        }

        message = $"左键确认，消耗 {gold} 金、{lumber} 木。右键取消。";
        return true;
    }

    private static (int Gold, int Lumber) PlacedItemCost(string itemId) => itemId switch
    {
        "I001" => (ExplosiveStaffI001GoldCost, ExplosiveStaffI001LumberCost),
        "I002" => (ExplosiveStaffI002GoldCost, ExplosiveStaffI002LumberCost),
        "I009" => (RepairSongGoldCost, 0),
        _ => throw new ArgumentOutOfRangeException(nameof(itemId)),
    };

    public bool TryPlayerPlaceItem(string itemId, double x, double y, out string message)
    {
        if (!CanPlacePlayerItem(itemId, x, y, out message) || !TakeStock(itemId, out message))
        {
            return false;
        }

        var (gold, lumber) = PlacedItemCost(itemId);
        Player.Gold -= gold;
        Player.Lumber -= lumber;
        var items = Player.PlacedItemsMutable;
        var result = itemId;
        if (itemId != "I009")
        {
            var other = itemId == "I001" ? "I002" : "I001";
            var ingredient = items.FindIndex(item => item.Id == other);
            if (ingredient >= 0)
            {
                items.RemoveAt(ingredient);
                result = "I00H";
            }
            else if (itemId == "I001")
            {
                var low = items.FindIndex(item => item.Id == "I001");
                if (low >= 0)
                {
                    items.RemoveAt(low);
                    result = "I002";
                }
            }
        }

        items.Add(new PlacedItem(result, x, y));
        message = result == itemId
            ? $"已在所选位置放置{PlacedItemDisplayName(result)}，消耗 {gold} 金、{lumber} 木。"
            : $"已合成{PlacedItemDisplayName(result)}，在新落点生效。";
        return true;
    }

    private static string PlacedItemDisplayName(string itemId) => itemId switch
    {
        "I001" => "爆破法杖",
        "I002" => "强效爆破法杖",
        "I00H" => "至尊爆破法杖",
        "I009" => "修理之歌",
        _ => "该道具",
    };

    private double RepairPerSecond(BuildingState building)
    {
        var total = MechanicalBuildingRegenPerSecond(building);
        foreach (var item in GetFaction(building.Owner).PlacedItems)
        {
            if (item.Id == "I009" && item.DistanceSquared(building.CenterX, building.CenterY) <= RepairRadius * RepairRadius)
            {
                total += RepairSongHealingPerSecond;
            }
        }
        return total;
    }

    private double BuildingArmorFactor(BuildingState building) =>
        ArmorFormula.DamageFactor(building.Definition.Armor +
            GetExplosiveStaffArmorBonus(building.Owner, building.CenterX, building.CenterY) +
            MechanicalBuildingArmorBonus(building));

    public double GetExplosiveStaffArmorBonus(FactionId owner, double x, double y)
    {
        var bonus = 0.0;
        foreach (var item in GetFaction(owner).PlacedItems)
        {
            if (item.DistanceSquared(x, y) > ExplosiveArmorRadius * ExplosiveArmorRadius)
            {
                continue;
            }

            var armor = item.Id switch
            {
                "I001" => ExplosiveStaffI001ArmorBonus,
                "I002" => ExplosiveStaffI002ArmorBonus,
                "I00H" => ExplosiveStaffI00HArmorBonus,
                _ => 0,
            };
            bonus = Math.Max(bonus, armor);
        }
        return bonus;
    }

    private void FireExplosiveStaves()
    {
        // One Apxf shot per ready staff. Stable unit order breaks distance ties.
        foreach (var staff in Player.PlacedItems)
        {
            if (staff.Id == "I009" || Tick < staff.NextAttackTick)
            {
                continue;
            }

            UnitState? nearest = null;
            var best = ExplosiveAttackRadius * ExplosiveAttackRadius;
            foreach (var unit in _units)
            {
                if (!unit.IsAlive || unit.Owner == Player.Id)
                {
                    continue;
                }
                var distance = staff.DistanceSquared(unit.X, unit.Y);
                if (distance <= best && (nearest is null || distance < best))
                {
                    nearest = unit;
                    best = distance;
                }
            }
            if (nearest is null)
            {
                continue;
            }

            // Apxf cooldowns, damage and homing speeds follow the production ability rules.
            var (ability, damage, period, speed) = staff.Id switch
            {
                "I001" => ("A02D", ExplosiveStaffI001DamagePerSecond, 1.0, 1100),
                "I002" => ("A02E", ExplosiveStaffI002DamagePerSecond, 1.0, 2200),
                "I00H" => ("A0BX", ExplosiveStaffI00HShotDamage, ExplosiveStaffI00HIntervalSeconds, 2200),
                _ => throw new InvalidOperationException($"Unexpected staff {staff.Id}"),
            };
            staff.NextAttackTick = Tick + ToTicks(period);
            _projectiles.LaunchStaff(Player.Id, staff, nearest, ability, damage, speed);
        }
    }
}
