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
        ["I008"] = new(120, 1, 60),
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

    // Classic map_script.j:4295 creates one shop per team (Player(0) for team 0,
    // Player(6) for team 1); each team therefore owns its own shop stock so
    // the AI buying items never depletes the player's shelf and vice versa.
    private readonly Dictionary<FactionId, Dictionary<string, long>> _fullStockAtByOwner = new()
    {
        [FactionId.Player] = new Dictionary<string, long>(StringComparer.Ordinal),
        [FactionId.Enemy] = new Dictionary<string, long>(StringComparer.Ordinal),
    };

    /// <summary>
    /// Shop display price for one item. Owned orb reuse is free and is handled
    /// by the caller; this table mirrors the core purchase costs so the UI
    /// never hardcodes economy values.
    /// </summary>
    public ShopPrice? GetShopPrice(string itemId)
    {
        return GetShopPriceFor(FactionId.Player, itemId);
    }

    public int GetShopFirstSaleSeconds(string itemId) =>
        ShopSupplies.TryGetValue(itemId, out var supply) ? supply.FirstSeconds : 0;

    public int GetShopRefillSeconds(string itemId) =>
        ShopSupplies.TryGetValue(itemId, out var supply) ? supply.RefillSeconds : 0;

    private ShopPrice? GetShopPriceFor(FactionId owner, string itemId)
    {
        if (SliceOf(owner).ProductionRules?.ExclusiveShopItems is { } exclusive)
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

    private bool TryGetShopSupply(FactionId owner, string itemId, out Supply supply)
    {
        if (ShopSupplies.TryGetValue(itemId, out supply))
        {
            return true;
        }

        if (SliceOf(owner).ProductionRules?.ExclusiveShopItems is { } exclusive)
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

    public ShopStock? GetShopStock(string itemId) => GetShopStock(FactionId.Player, itemId);

    public ShopStock? GetShopStock(FactionId owner, string itemId)
    {
        if (!SliceOf(owner).IsProduction || !TryGetShopSupply(owner, itemId, out var rule))
        {
            return null;
        }

        var first = rule.FirstSeconds * SimConstants.TicksPerSecond;
        if (Tick < first)
        {
            return new ShopStock(0, rule.Capacity, first - Tick, true);
        }

        // Each purchase appends one replenishment to the existing queue.
        var fullStockAt = _fullStockAtByOwner[owner];
        var remaining = fullStockAt.GetValueOrDefault(itemId) - Tick;
        if (remaining <= 0)
        {
            return new ShopStock(rule.Capacity, rule.Capacity, 0, false);
        }

        var interval = rule.RefillSeconds * SimConstants.TicksPerSecond;
        var missing = (int)((remaining - 1) / interval) + 1;
        return new ShopStock(rule.Capacity - missing, rule.Capacity, (remaining - 1) % interval + 1, false);
    }

    private bool TakeStock(string itemId, out string message) =>
        TakeStock(FactionId.Player, itemId, out message);

    private bool TakeStock(FactionId owner, string itemId, out string message)
    {
        if (GetShopStock(owner, itemId) is not { } stock || stock.Count == 0)
        {
            message = "尚未上架或售罄，请等待补货。";
            return false;
        }

        if (!TryGetShopSupply(owner, itemId, out var supply))
        {
            message = "尚未上架或售罄，请等待补货。";
            return false;
        }

        var fullStockAt = _fullStockAtByOwner[owner];
        var previous = fullStockAt.GetValueOrDefault(itemId);
        fullStockAt[itemId] = Math.Max(previous, Tick) + supply.RefillSeconds * SimConstants.TicksPerSecond;
        message = string.Empty;
        return true;
    }

    /// <summary>
    /// Buys one race-exclusive shop card from the player's production preset
    /// (機械: I0M1 超频模块 / I0M2 能量护盾). Other races have no matching
    /// entries, so the same call cleanly reports that the item is unavailable.
    /// </summary>
    public bool TryPlayerBuyExclusiveShopItem(string itemId, out string message) =>
        BuyExclusiveShopItem(Player, itemId, out message);

    private bool BuyExclusiveShopItem(FactionState faction, string itemId, out string message)
    {
        if (!SliceOf(faction.Id).IsProduction || Outcome != BattleOutcome.Ongoing)
        {
            message = "当前对局不能购买该道具。";
            return false;
        }

        ExclusiveShopItemRule? rule = null;
        if (SliceOf(faction.Id).ProductionRules?.ExclusiveShopItems is { } items)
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

        if (faction.Gold < rule.GoldCost || faction.Lumber < rule.LumberCost)
        {
            message = $"{rule.Name}需要 {rule.GoldCost} 金、{rule.LumberCost} 木。";
            return false;
        }

        if (!TakeStock(faction.Id, itemId, out message))
        {
            return false;
        }

        faction.Gold -= rule.GoldCost;
        faction.Lumber -= rule.LumberCost;
        faction.ShopPurchaseCount++;
        faction.ShopItemGoldSpent += rule.GoldCost;
        if (rule.Effect == "attack_speed")
        {
            var expires = Tick + ToTicks(rule.DurationSeconds);
            faction.MechOverclockExpiresAtTick = Math.Max(faction.MechOverclockExpiresAtTick, expires);
            faction.MechOverclockBonus = rule.Value;
            message = $"已使用{rule.Name}：全图友军攻击速度提高 {rule.Value * 100:0.#}%，持续 {rule.DurationSeconds:0.#} 秒。";
            return true;
        }

        var armor = (int)Math.Round(rule.Value);
        var affected = 0;
        foreach (var unit in _units)
        {
            if (!unit.IsAlive || unit.Owner != faction.Id || unit.ShieldLevel > 0)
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
        Player.ShopPurchaseCount++;
        Player.ShopItemGoldSpent += gold;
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

    private long _aiNextShopCheckTick;
    private long _aiLastHealScrollTick = long.MinValue;
    public string EnemyLastShopNotice { get; private set; } = string.Empty;
    public long EnemyLastShopNoticeTick { get; private set; } = long.MinValue;

    private void RecordEnemyShopNotice(string actionText)
    {
        EnemyLastShopNotice = actionText;
        EnemyLastShopNoticeTick = Tick;
    }

    private int GetAiShopReserveGold(AiShopRule? rules)
    {
        if (rules is null)
        {
            return 0;
        }

        var nextIdleTech = Enemy.TechStructure is { IsBusy: true }
            ? null
            : GetNextTechUpgrade(Enemy);
        var reserveGold = rules.PostTechGoldReserve;
        if (IsTechModeEnabled)
        {
            if (nextIdleTech is not null)
            {
                reserveGold = Math.Max(reserveGold, (int)Math.Ceiling(nextIdleTech.GoldCost * 0.5));
            }
            if (Enemy.TechLevel < 1)
            {
                reserveGold += rules.PreTechExtraReserveGold;
            }
        }
        return reserveGold;
    }

    /// <summary>
    /// AI item-shop policy. Reads production_rules.ai_shop (never hardcoded
    /// trigger numbers); keeps research funding untouched via gold reserves
    /// and buys from Enemy's own per-team shop stock. At most one purchase per
    /// evaluation tick so spending is paced instead of dumped in one frame.
    /// In production mode the shop runs right before research on each AI tick
    /// so saved aura gold is spent on the aura instead of being eaten first.
    /// </summary>
    private void RunAiShop()
    {
        if (Outcome != BattleOutcome.Ongoing || Difficulty == AiDifficulty.Casual)
        {
            return;
        }

        var rules = SliceOf(FactionId.Enemy).ProductionRules?.AiShop;
        if (rules is not { Enabled: true } || ElapsedSeconds < rules.MinElapsedSeconds ||
            Tick < _aiNextShopCheckTick)
        {
            return;
        }

        _aiNextShopCheckTick = Tick + ToTicks(rules.DecisionIntervalSeconds);

        var playerAlive = _units.Where(unit => unit.IsAlive && unit.Owner == FactionId.Player).ToList();
        var playerCount = playerAlive.Count;

        // 0. Free reuse of owned Lightning Ball / Lightning Jade whenever cooled down.
        if (Enemy.HasLightningBallItem && Enemy.LightningCooldownTicksRemaining <= 0 && playerCount >= 3 &&
            TryUseLightningBall(Enemy, out _))
        {
            RecordEnemyShopNotice("AI 商店：释放 闪电球");
            return;
        }

        if (Enemy.HasLightningJadeItem && Enemy.LightningJadeCooldownTicksRemaining <= 0 && playerCount >= 3 &&
            TryUseLightningJade(Enemy, out _))
        {
            RecordEnemyShopNotice("AI 商店：释放 神奇法珠");
            return;
        }

        // Research runs right after the shop on each AI tick and deducts its full
        // cost on start; reserve gold below keeps research and tech buildings funded.
        // Shared with production's aura upgrade reserve so both agree on how much
        // gold is spendable on items right now.
        var reserveGold = GetAiShopReserveGold(rules);
        var spendableGold = Enemy.Gold - reserveGold;
        // While a one-time aura save is active, reserve cash for that aura and
        // defer non-aura consumables until the aura is bought or the window ends.
        var savingForAura = _aiAuraSaveTargetId is not null &&
                            !Enemy.HasItemAura(_aiAuraSaveTargetId) &&
                            rules.PassivePriority.Contains(_aiAuraSaveTargetId, StringComparer.Ordinal);

        // 1. Emergency sustain: healing scroll on a wounded cluster.
        var enemyUnderPressure = playerAlive.Any(u => u.X >= BattleGeometry.ArenaWidth * 0.55);
        var healThreshold = enemyUnderPressure
            ? Math.Max(rules.HealHpFractionThreshold, 0.82)
            : rules.HealHpFractionThreshold;
        var healMinTargets = enemyUnderPressure
            ? Math.Max(3, rules.HealMinTargets - 1)
            : rules.HealMinTargets;
        if (!savingForAura && (_aiLastHealScrollTick == long.MinValue ||
              Tick - _aiLastHealScrollTick >= ToTicks(rules.HealCooldownSeconds)) &&
            spendableGold >= HealingScrollGoldCost &&
            GetShopStock(FactionId.Enemy, "I005") is { Count: > 0 })
        {
            var wounded = _units
                .Where(unit => unit.IsAlive && unit.Owner == FactionId.Enemy &&
                               unit.Hp < unit.MaxHp * healThreshold)
                .ToList();
            if (wounded.Count >= healMinTargets)
            {
                var cx = wounded.Average(unit => unit.X);
                var cy = wounded.Average(unit => unit.Y);
                var radiusSq = HealingScrollRadius * HealingScrollRadius;
                var inArea = _units.Count(unit =>
                    unit.IsAlive && unit.Owner == FactionId.Enemy &&
                    (unit.X - cx) * (unit.X - cx) + (unit.Y - cy) * (unit.Y - cy) <= radiusSq + 1e-9);
                if (inArea >= healMinTargets && UseHealingScroll(Enemy, cx, cy, out _))
                {
                    _aiLastHealScrollTick = Tick;
                    RecordEnemyShopNotice("AI 商店：使用 治疗卷轴");
                    return;
                }
            }
        }

        // 2. Permanent non-stacking auras in preset priority order (before temporary burst),
        // capped so passive auras never crowd out consumables forever.
        var ownedPassives = rules.PassivePriority.Count(itemId => Enemy.HasItemAura(itemId));
        foreach (var auraId in ownedPassives < rules.MaxPassivePurchases ? rules.PassivePriority : Array.Empty<string>())
        {
            if (Enemy.HasItemAura(auraId))
            {
                continue;
            }
            var auraPrice = GetShopPriceFor(FactionId.Enemy, auraId);
            var auraSpendableGold = _aiAuraSaveTargetId == auraId
                ? Enemy.Gold - Math.Min(reserveGold, rules.PostTechGoldReserve)
                : spendableGold;
            if (auraPrice is null || auraSpendableGold < auraPrice.Value.Gold || Enemy.Lumber < auraPrice.Value.Lumber ||
                GetShopStock(FactionId.Enemy, auraId) is not { Count: > 0 })
            {
                continue;
            }
            if (TryBuyPassiveItem(Enemy, auraId, out _))
            {
                var auraLabel = auraId switch
                {
                    "I00A" => "加速号角",
                    "I003" => "攻击战鼓",
                    "I00G" => "血月之心",
                    "I00E" => "法力恢复符文",
                    _ => "被动光环",
                };
                RecordEnemyShopNotice($"AI 商店：购入 {auraLabel}");
                return;
            }
        }

        if (!savingForAura)
        {
            var armyCount = GetAliveUnitCount(FactionId.Enemy);

            // 3. Endgame Quad Attack burst once available and an army is fielded.
            if (armyCount >= Math.Max(6, rules.BurstMinUnits) &&
                Enemy.QuadAttackExpiresAtTick <= Tick &&
                spendableGold >= QuadAttackGoldCost &&
                GetShopStock(FactionId.Enemy, "I007") is { Count: > 0 } &&
                TryBuyTimedAttackItem(Enemy, "I007", out _))
            {
                var lead = _units.FirstOrDefault(u => u.IsAlive && u.Owner == FactionId.Enemy);
                if (lead is not null)
                {
                    RecordFactionAbilityFx(AbilityFxKind.ChaosRoar, FactionId.Enemy, lead.X, lead.Y, lead.X, lead.Y, 260);
                }
                RecordEnemyShopNotice("AI 商店：激活 四倍攻击");
                return;
            }

            // 4. Mid-battle burst: double attack while an army is fielded.
            if (armyCount >= rules.BurstMinUnits &&
                Enemy.DoubleAttackExpiresAtTick <= Tick &&
                Enemy.QuadAttackExpiresAtTick <= Tick &&
                spendableGold >= DoubleAttackGoldCost &&
                GetShopStock(FactionId.Enemy, "I008") is { Count: > 0 } &&
                TryBuyTimedAttackItem(Enemy, "I008", out _))
            {
                var lead = _units.FirstOrDefault(u => u.IsAlive && u.Owner == FactionId.Enemy);
                if (lead is not null)
                {
                    RecordFactionAbilityFx(AbilityFxKind.Berserk, FactionId.Enemy, lead.X, lead.Y, lead.X, lead.Y, 220);
                }
                RecordEnemyShopNotice("AI 商店：激活 双倍攻击");
                return;
            }

            // 5. Offensive spell items against dense player pushes (Lightning Ball & RS-Magic).
            if (!Enemy.HasLightningBallItem &&
                ElapsedSeconds >= 110.0 &&
                playerCount >= 5 &&
                spendableGold >= LightningBallGoldCost &&
                GetShopStock(FactionId.Enemy, "I006") is { Count: > 0 } &&
                TryUseLightningBall(Enemy, out _))
            {
                RecordEnemyShopNotice("AI 商店：购入并释放 闪电球");
                return;
            }

            if (enemyUnderPressure &&
                playerCount >= 6 &&
                spendableGold >= SpellbookI00FGoldCost &&
                GetShopStock(FactionId.Enemy, "I00F") is { Count: > 0 } &&
                TryUseSpellbook(Enemy, out _))
            {
                RecordEnemyShopNotice("AI 商店：释放 RS-魔法");
                return;
            }

            // 6. Race-exclusive overclock card when configured for this race.
            var exclusiveItems = SliceOf(FactionId.Enemy).ProductionRules?.ExclusiveShopItems;
            if (exclusiveItems is { Count: > 0 })
            {
                foreach (var item in exclusiveItems)
                {
                    if (!string.Equals(item.Effect, "attack_speed", StringComparison.Ordinal) ||
                        Enemy.MechOverclockExpiresAtTick > Tick ||
                        armyCount < rules.BurstMinUnits ||
                        spendableGold < item.GoldCost || Enemy.Lumber < item.LumberCost ||
                        GetShopStock(FactionId.Enemy, item.Id) is not { Count: > 0 })
                    {
                        continue;
                    }

                    if (BuyExclusiveShopItem(Enemy, item.Id, out _))
                    {
                        RecordEnemyShopNotice("AI 商店：激活 超频模块");
                        return;
                    }
                }
            }

            // 7. One-off flat weapon bonus item once passives are secured.
            if (!Enemy.HasMineItem &&
                spendableGold >= MineItemGoldCost &&
                GetShopStock(FactionId.Enemy, "I00C") is { Count: > 0 } &&
                BuyMine(Enemy, out _))
            {
                RecordEnemyShopNotice("AI 商店：购入 地雷（+9 攻击）");
            }
        }
    }
}
