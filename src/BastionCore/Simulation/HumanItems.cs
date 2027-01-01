using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;

namespace BastionDuel.Core.Simulation;

public sealed partial class BattleSimulation
{
    public const int LightningBallGoldCost = 550;
    public const double LightningBallDamage = 1000;
    public const double LightningBallBounceRadius = 600;
    public const double LightningBallDecay = 0.10;
    public const int LightningBallMaxHits = 10;
    public const double LightningBallCooldownSeconds = 60;

    public const int AttackDrumGoldCost = 380;
    public const double AttackDrumDamageBonus = 0.33;
    public const int ItemSpeedHornGoldCost = 350;
    public const double ItemSpeedHornMoveBonus = 0.15;
    public const double ItemSpeedHornAttackSpeedBonus = 0.30;
    public const int ManaRuneGoldCost = 300;
    public const double ManaRuneRegenBonus = 0.12;
    public const int BloodMoonGoldCost = 400;
    public const double BloodMoonEnemyArmor = 5;
    public const int DoubleAttackGoldCost = 320;
    public const double DoubleAttackBonus = 1.0;
    public const int QuadAttackGoldCost = 1400;
    public const double QuadAttackBonus = 3.0;
    public const double TimedAttackAuraSeconds = 29.0;
    public const int RepairSongGoldCost = 500;
    public const double RepairSongHealingPerSecond = 3.5;
    public const int MineItemGoldCost = 250;
    public const double MineItemWeaponDamageBonus = 9;
    public const int SpellbookI00FGoldCost = 325;
    public const int SpellbookI00FWaves = 3;
    public const double SpellbookI00FDamagePerWave = 100_000_000;
    public const double SpellbookI00FArea = 900;
    public const int ExplosiveStaffI001GoldCost = 150;
    public const int ExplosiveStaffI001LumberCost = 200;
    public const double ExplosiveStaffI001DamagePerSecond = 60;
    public const double ExplosiveStaffI001ArmorBonus = 2;
    public const int ExplosiveStaffI002GoldCost = 300;
    public const int ExplosiveStaffI002LumberCost = 600;
    public const double ExplosiveStaffI002DamagePerSecond = 140;
    public const double ExplosiveStaffI002ArmorBonus = 3;
    public const double ExplosiveStaffI00HShotDamage = 200;
    public const double ExplosiveStaffI00HIntervalSeconds = 0.8;
    public const double ExplosiveStaffI00HDamagePerSecond = ExplosiveStaffI00HShotDamage / ExplosiveStaffI00HIntervalSeconds;
    public const double ExplosiveStaffI00HArmorBonus = 4;
    public const int HealingScrollGoldCost = 150;
    public const double HealingScrollRadius = 1000;
    public const double HealingScrollHeal = 400;
    public const double HealingScrollMana = 150;
    public const double HealingScrollArmorBonus = 8;
    public const double HealingScrollDurationSeconds = 30.0;

    /// <summary>
    /// Number of targets struck by the latest successful Lightning Ball use.
    /// Presentation/diagnostics only.
    /// </summary>
    public int LastLightningBallHitCount { get; private set; }
    public int LastSpellbookAffectedTargets { get; private set; }
    public int LastHealingScrollAffectedUnits { get; private set; }

    /// <summary>
    /// I006 A02H core: 1000 spell damage, up to ten total targets,
    /// each bounce ten percent weaker, reusable with a 60 second cooldown.
    /// This compact HUD chooses the oldest living enemy unit and then the
    /// nearest-in-600 bounce.
    /// </summary>
    public bool TryPlayerUseLightningBall(out string message) => TryUseLightningBall(Player, out message);

    /// <summary>I00J uses its own ANef cooldown group even though it shares A02H.</summary>
    public bool TryPlayerUseLightningJade(out string message) => TryUseLightningJade(Player, out message);

    public bool TryPlayerBuyRepairSong(out string message) =>
        TryPlayerPlaceItem("I009", BattleGeometry.PlayerSpawnX, BattleGeometry.SingleLaneCenterY, out message);

    /// <summary>
    /// I00C grants a one-time 400-gold permanent +9 to friendly unit weapon
    /// damage (the AIt9/AIat attack bonus). This compact shop applies the +9
    /// to the whole faction; placement, explosion, inventory displacement or
    /// timer effects are not implemented.
    /// </summary>
    public bool TryPlayerBuyMine(out string message) => BuyMine(Player, out message);

    private bool BuyMine(FactionState faction, out string message)
    {
        if (!SliceOf(faction.Id).IsProduction || Outcome != BattleOutcome.Ongoing)
        {
            message = "当前对局不能购买地雷道具。";
            return false;
        }

        if (faction.HasMineItem)
        {
            message = "地雷已生效；库存上限为1，不可重复购买。";
            return false;
        }

        if (faction.Gold < MineItemGoldCost)
        {
            message = $"地雷需要{MineItemGoldCost}金。";
            return false;
        }

        if (!TakeStock(faction.Id, "I00C", out message))
        {
            return false;
        }
        faction.Gold -= MineItemGoldCost;
        faction.ShopPurchaseCount++;
        faction.ShopItemGoldSpent += MineItemGoldCost;
        faction.HasMineItem = true;
        message = $"已购入地雷：全图友军单位武器基础伤害+{MineItemWeaponDamageBonus:0}，永久生效（名称沿用经典版地雷，不实装引爆效果）。";
        return true;
    }

    /// <summary>Flat weapon damage from the audited I00C/AIat bonus before attack multipliers.</summary>
    private double ProductionWeaponFlatDamageBonus(UnitState attacker) =>
        _slice.IsProduction && GetFaction(attacker.Owner).HasMineItem
            ? MineItemWeaponDamageBonus
            : 0.0;

    /// <summary>
    /// The +9 attack item is part of the weapon's base damage and therefore
    /// precedes ordinary outgoing damage multipliers such as drums or timed
    /// attack items. It never modifies spells or building-operated weapons.
    /// </summary>
    private double RollOutgoingWeaponDamage(UnitState attacker, AttackProfile attack) =>
        (RollDamage(attack) + ProductionWeaponFlatDamageBonus(attacker)) *
        ProductionOutgoingDamageMultiplier(attacker);

    /// <summary>
    /// Compact direct-use form of I00F/A0BI. The spell pool has one entry
    /// only (A0BH), so there is no randomness. The shop applies its own stock
    /// timing and casts directly on purchase: pay 325 gold, consume immediately,
    /// center on the oldest enemy unit (no point-target picker here), then
    /// resolve three waves of 100,000,000 damage in an area of 900 as spell
    /// damage. Cast range, mana cost and one-use A0BH cooldown are not simulated.
    /// </summary>
    public bool TryPlayerUseSpellbook(out string message) => TryUseSpellbook(Player, out message);

    private bool TryUseSpellbook(FactionState faction, out string message)
    {
        if (faction.Id == FactionId.Player)
        {
            LastSpellbookAffectedTargets = 0;
        }
        if (!SliceOf(faction.Id).IsProduction || Outcome != BattleOutcome.Ongoing)
        {
            message = "当前对局不能使用RS-魔法。";
            return false;
        }

        if (faction.Gold < SpellbookI00FGoldCost)
        {
            message = $"RS-魔法需要{SpellbookI00FGoldCost}金。";
            return false;
        }

        var enemies = _units
            .Where(unit => unit.IsAlive && unit.Owner != faction.Id)
            .OrderBy(unit => unit.InstanceId)
            .ToList();
        if (enemies.Count == 0)
        {
            message = "RS-魔法需要至少一个敌方单位作为落点中心；本次不扣费。";
            return false;
        }

        var center = enemies[0];
        var radiusSquared = SpellbookI00FArea * SpellbookI00FArea;
        var affected = enemies.Where(unit =>
        {
            var dx = unit.X - center.X;
            var dy = unit.Y - center.Y;
            return dx * dx + dy * dy <= radiusSquared + 1e-9;
        }).ToList();

        if (!TakeStock(faction.Id, "I00F", out message))
        {
            return false;
        }
        faction.Gold -= SpellbookI00FGoldCost;
        faction.SpellbookPurchases++;
        faction.SpellbookUses++;
        faction.ShopPurchaseCount++;
        faction.ShopItemGoldSpent += SpellbookI00FGoldCost;
        if (faction.Id == FactionId.Player)
        {
            LastSpellbookAffectedTargets = affected.Count;
        }
        for (var wave = 0; wave < SpellbookI00FWaves; wave++)
        {
            foreach (var target in affected)
            {
                if (target.IsAlive)
                {
                    ApplyItemSpellDamage(faction.Id, target, SpellbookI00FDamagePerWave);
                }
            }
        }

        RecordFactionAbilityFx(
            AbilityFxKind.SunStrike,
            faction.Id,
            center.X,
            center.Y,
            center.X,
            center.Y,
            SpellbookI00FArea * 0.45);

        message = $"已花{SpellbookI00FGoldCost}金使用RS-魔法：以最早生成的敌方单位为中心，" +
                  $"半径{SpellbookI00FArea:0}内{affected.Count}个敌方单位承受3波各{SpellbookI00FDamagePerWave:0}法术伤害；固定法术，不随机。";
        return true;
    }

    /// <summary>
    /// Read-only count for the I005 targeting preview. Uses the same radius
    /// and owner/alive filter as TryPlayerUseHealingScroll.
    /// </summary>
    public int CountPlayerUnitsInHealingScrollArea(double x, double y)
    {
        if (!_slice.IsProduction || !double.IsFinite(x) || !double.IsFinite(y))
        {
            return 0;
        }

        var radiusSquared = HealingScrollRadius * HealingScrollRadius;
        return _units.Count(unit =>
        {
            if (!unit.IsAlive || unit.Owner != Player.Id)
            {
                return false;
            }

            var dx = unit.X - x;
            var dy = unit.Y - y;
            return dx * dx + dy * dy <= radiusSquared + 1e-9;
        });
    }

    /// <summary>
    /// I005/A08Y healing entry: casts A02G (AIda, 卷軸治癒) at the chosen
    /// point. It heals friendly units in area 1000 for 400 HP and 150 mana
    /// and grants +8 armor for 30 seconds (BuffID B01C, Cool1=60).
    /// Adopted compact entry: 150 gold per use, point picked on the map, no
    /// backpack. Charges consume one stocked scroll only on a successful cast.
    /// </summary>
    public bool TryPlayerUseHealingScroll(double x, double y, out string message) =>
        UseHealingScroll(Player, x, y, out message);

    private bool UseHealingScroll(FactionState faction, double x, double y, out string message)
    {
        if (faction.Id == FactionId.Player)
        {
            LastHealingScrollAffectedUnits = 0;
        }
        if (!SliceOf(faction.Id).IsProduction || Outcome != BattleOutcome.Ongoing)
        {
            message = "当前对局不能使用治疗卷轴。";
            return false;
        }

        if (!double.IsFinite(x) || !double.IsFinite(y))
        {
            message = "治疗卷轴落点无效；本次不扣费。";
            return false;
        }

        if (faction.Gold < HealingScrollGoldCost)
        {
            message = $"治疗卷轴需要{HealingScrollGoldCost}金。";
            return false;
        }

        var radiusSquared = HealingScrollRadius * HealingScrollRadius;
        var affected = _units
            .Where(unit =>
            {
                if (!unit.IsAlive || unit.Owner != faction.Id)
                {
                    return false;
                }

                var dx = unit.X - x;
                var dy = unit.Y - y;
                return dx * dx + dy * dy <= radiusSquared + 1e-9;
            })
            .ToList();
        if (affected.Count == 0)
        {
            message = $"半径{HealingScrollRadius:0}内没有己方存活单位；本次不扣费。";
            return false;
        }

        if (!TakeStock(faction.Id, "I005", out message))
        {
            return false;
        }
        faction.Gold -= HealingScrollGoldCost;
        faction.HealingScrollUses++;
        faction.ShopPurchaseCount++;
        faction.ShopItemGoldSpent += HealingScrollGoldCost;
        var expiresAtTick = Tick + ToTicks(HealingScrollDurationSeconds);
        foreach (var unit in affected)
        {
            unit.Hp = Math.Min(unit.MaxHp, unit.Hp + HealingScrollHeal);
            if (unit.MaxMana > 0)
            {
                unit.Mana = Math.Min(unit.MaxMana, unit.Mana + HealingScrollMana);
            }

            ApplyHealingScrollArmor(unit, expiresAtTick);
        }

        if (faction.Id == FactionId.Player)
        {
            LastHealingScrollAffectedUnits = affected.Count;
        }
        RecordFactionAbilityFx(
            AbilityFxKind.HealingWave,
            faction.Id,
            x,
            y,
            x,
            y,
            HealingScrollRadius * 0.35);
        message = $"已花{HealingScrollGoldCost}金使用治疗卷轴：半径{HealingScrollRadius:0}内{affected.Count}个友方单位" +
                  $"回复{HealingScrollHeal:0}生命、{HealingScrollMana:0}法力（仅有法力池者），并获得+{HealingScrollArmorBonus:0}护甲持续{HealingScrollDurationSeconds:0}秒。";
        return true;
    }

    /// <summary>
    /// Explosive staff synthesis chain: I001+I002 -> I00H, otherwise two I001 -> I002.
    /// I001 and I002 are direct purchases; I00H is synthesis-only here.
    /// </summary>
    public bool TryPlayerBuyExplosiveStaff(string itemId, out string message)
    {
        if (itemId is not ("I001" or "I002"))
        {
            message = "至尊爆破法杖只能通过合成获得。";
            return false;
        }
        return TryPlayerPlaceItem(itemId, BattleGeometry.PlayerSpawnX, BattleGeometry.SingleLaneCenterY, out message);
    }

    /// <summary>Combined base DPS when every placed staff covers the same target.</summary>
    public double GetExplosiveStaffDamagePerSecond(FactionId owner)
    {
        if (!_slice.IsProduction)
        {
            return 0.0;
        }

        var faction = GetFaction(owner);
        return faction.ExplosiveStaffI001Count * ExplosiveStaffI001DamagePerSecond +
               faction.ExplosiveStaffI002Count * ExplosiveStaffI002DamagePerSecond +
               faction.ExplosiveStaffI00HCount * ExplosiveStaffI00HDamagePerSecond;
    }

    /// <summary>
    /// Inventory maximum. Combat checks actual coverage with the coordinate overload.
    /// </summary>
    public double GetExplosiveStaffArmorBonus(FactionId owner)
    {
        if (!_slice.IsProduction)
        {
            return 0.0;
        }

        var faction = GetFaction(owner);
        if (faction.ExplosiveStaffI00HCount > 0)
        {
            return ExplosiveStaffI00HArmorBonus;
        }

        if (faction.ExplosiveStaffI002Count > 0)
        {
            return ExplosiveStaffI002ArmorBonus;
        }

        return faction.ExplosiveStaffI001Count > 0 ? ExplosiveStaffI001ArmorBonus : 0.0;
    }

    /// <summary>
    /// Buys and immediately uses one I008 or I007 consumable. Both are
    /// single-use items whose scripted A06D/A06C aura lasts 29 seconds.
    /// </summary>
    public bool TryPlayerBuyTimedAttackItem(string itemId, out string message) =>
        TryBuyTimedAttackItem(Player, itemId, out message);

    private bool TryBuyTimedAttackItem(FactionState faction, string itemId, out string message)
    {
        if (!SliceOf(faction.Id).IsProduction || Outcome != BattleOutcome.Ongoing)
        {
            message = "当前对局不能购买限时攻击道具。";
            return false;
        }

        var (cost, name) = itemId switch
        {
            "I008" => (DoubleAttackGoldCost, "雙倍攻擊"),
            "I007" => (QuadAttackGoldCost, "四倍攻擊"),
            _ => (0, ""),
        };
        if (cost <= 0)
        {
            message = "未知的限时攻击道具。";
            return false;
        }

        if (faction.Gold < cost)
        {
            message = $"{name}需要{cost}金。";
            return false;
        }

        if (!TakeStock(faction.Id, itemId, out message))
        {
            return false;
        }
        faction.Gold -= cost;
        faction.ShopPurchaseCount++;
        faction.ShopItemGoldSpent += cost;
        var expires = Tick + ToTicks(TimedAttackAuraSeconds);
        if (itemId == "I008")
        {
            // Same aura source: additive bonus is not stacked. A later use
            // creates its own 29s interval; the active window is their union.
            faction.DoubleAttackExpiresAtTick = Math.Max(faction.DoubleAttackExpiresAtTick, expires);
            faction.DoubleAttackItemUses++;
            message = "已使用双倍攻击：29秒内友方地面/空中单位伤害+100%，不作用建筑。";
        }
        else
        {
            faction.QuadAttackExpiresAtTick = Math.Max(faction.QuadAttackExpiresAtTick, expires);
            faction.QuadAttackItemUses++;
            message = "已使用四倍攻击：29秒内友方地面/空中单位伤害+300%，不作用建筑。";
        }

        return true;
    }

    /// <summary>Read-only values used by tests/HUD diagnostics for permanent item effects.</summary>
    public int GetProductionAttackCooldownTicks(long unitInstanceId, double baseCooldownSeconds)
    {
        var unit = _units.FirstOrDefault(candidate => candidate.InstanceId == unitInstanceId);
        return unit is null ? 0 : AttackCooldownTicksFor(unit, baseCooldownSeconds);
    }

    public double GetProductionManaRegenRate(long unitInstanceId)
    {
        var unit = _units.FirstOrDefault(candidate => candidate.InstanceId == unitInstanceId);
        return unit is null || !_slice.IsProduction ? 0.0 : ProductionManaRegenPerSecond(unit);
    }

    public double GetProductionArmorFactor(long unitInstanceId)
    {
        var unit = _units.FirstOrDefault(candidate => candidate.InstanceId == unitInstanceId);
        return unit is null || !_slice.IsProduction ? 0.0 : ArmorFactorFor(unit);
    }

    /// <summary>
    /// Purchases one of the four permanent non-stacking item auras. Acquiring
    /// the fourth performs the set synthesis into I00I plus a free I00J.
    /// Inventory slots are not represented, only the owned-item set.
    /// </summary>
    public bool TryPlayerBuyPassiveItem(string itemId, out string message) =>
        TryBuyPassiveItem(Player, itemId, out message);

    private bool TryBuyPassiveItem(FactionState faction, string itemId, out string message)
    {
        var (cost, name) = itemId switch
        {
            "I003" => (AttackDrumGoldCost, "攻擊戰鼓"),
            "I00A" => (ItemSpeedHornGoldCost, "加速號角"),
            "I00E" => (ManaRuneGoldCost, "法力恢復符文"),
            "I00G" => (BloodMoonGoldCost, "血月之心"),
            _ => (0, ""),
        };
        if (!SliceOf(faction.Id).IsProduction || Outcome != BattleOutcome.Ongoing || cost <= 0)
        {
            message = "该被动道具不可购买或当前对局已结束。";
            return false;
        }

        if (faction.HasItemAura(itemId))
        {
            message = $"{name}已拥有或已合成合作力量；同名光环不可叠加。";
            return false;
        }

        if (faction.Gold < cost)
        {
            message = $"{name}需要{cost}金。";
            return false;
        }

        if (!TakeStock(faction.Id, itemId, out message))
        {
            return false;
        }
        faction.Gold -= cost;
        faction.ShopPurchaseCount++;
        faction.ShopItemGoldSpent += cost;
        faction.GrantPassiveItem(itemId);
        message = itemId switch
        {
            "I003" => $"{name}已启用：全图友军单位攻击伤害+33%，不可叠加。",
            "I00A" => $"{name}已启用：全图友军单位移动速度+15%、攻击速度+30%，不可叠加。",
            "I00E" => $"{name}已启用，仅号角回蓝速度 +12%。",
            _ => $"{name}已启用：所有敌方单位护甲-5，不可叠加。",
        };
        if (faction.HasPassiveItem("I003") && faction.HasPassiveItem("I00A") &&
            faction.HasPassiveItem("I00E") && faction.HasPassiveItem("I00G"))
        {
            // Consuming the four held items grants I00I, which carries all
            // four auras, and additionally grants I00J (A02H).
            faction.RevokePassiveItem("I003");
            faction.RevokePassiveItem("I00A");
            faction.RevokePassiveItem("I00E");
            faction.RevokePassiveItem("I00G");
            faction.GrantPassiveItem("I00I");
            faction.GrantPassiveItem("I00J");
            faction.HasLightningJadeItem = true;
            message += " 四件套已合成合作力量（保留四光环），并额外获得神奇法珠（闪电球能力）。";
        }

        return true;
    }

    private bool TryUseLightningBall(FactionState faction, out string message) =>
        TryUseLightningOrb(faction, useJade: false, out message);

    private bool TryUseLightningJade(FactionState faction, out string message) =>
        TryUseLightningOrb(faction, useJade: true, out message);

    private bool TryUseLightningOrb(FactionState faction, bool useJade, out string message)
    {
        LastLightningBallHitCount = 0;
        if (!_slice.IsProduction || Outcome != BattleOutcome.Ongoing)
        {
            message = "当前对局不能使用闪电球。";
            return false;
        }

        var cooldownRemaining = useJade
            ? faction.LightningJadeCooldownTicksRemaining
            : faction.LightningCooldownTicksRemaining;
        var ownsOrb = useJade ? faction.HasLightningJadeItem : faction.HasLightningBallItem;
        var itemName = useJade ? "神奇法珠" : "闪电球";
        if (cooldownRemaining > 0)
        {
            message = $"{itemName}冷却中：还剩{cooldownRemaining * SimConstants.SecondsPerTick:0.0}秒。";
            return false;
        }

        if (!ownsOrb && faction.Gold < LightningBallGoldCost)
        {
            message = $"首次获得{itemName}需要{LightningBallGoldCost}金；之后可免费重复使用，冷却{LightningBallCooldownSeconds:0}秒。";
            return false;
        }

        var allEnemies = _units
            .Where(unit => unit.IsAlive && unit.Owner != faction.Id)
            .OrderBy(unit => unit.InstanceId)
            .ToList();
        if (allEnemies.Count == 0)
        {
            message = "閃電球需要至少一个敌方单位作为目标；本次不扣费。";
            return false;
        }

        // Resolve the chain before applying damage, like a single spell cast:
        // the primary target is the oldest enemy; every bounce is the nearest
        // not-yet-hit enemy within 600 of the previous target.
        var chain = new List<UnitState> { allEnemies[0] };
        var used = new HashSet<long> { allEnemies[0].InstanceId };
        while (chain.Count < LightningBallMaxHits)
        {
            var from = chain[^1];
            UnitState? next = null;
            var bestDistanceSquared = LightningBallBounceRadius * LightningBallBounceRadius;
            foreach (var candidate in allEnemies)
            {
                if (used.Contains(candidate.InstanceId))
                {
                    continue;
                }

                var dx = candidate.X - from.X;
                var dy = candidate.Y - from.Y;
                var distanceSquared = dx * dx + dy * dy;
                if (distanceSquared <= bestDistanceSquared &&
                    (next is null || distanceSquared < bestDistanceSquared ||
                     distanceSquared == bestDistanceSquared && candidate.InstanceId < next.InstanceId))
                {
                    next = candidate;
                    bestDistanceSquared = distanceSquared;
                }
            }

            if (next is null)
            {
                break;
            }

            used.Add(next.InstanceId);
            chain.Add(next);
        }

        var boughtNow = false;
        if (!ownsOrb)
        {
            if (!TakeStock(faction.Id, useJade ? "I00J" : "I006", out message))
            {
                return false;
            }
            faction.Gold -= LightningBallGoldCost;
            faction.ShopPurchaseCount++;
            faction.ShopItemGoldSpent += LightningBallGoldCost;
            if (useJade)
            {
                faction.HasLightningJadeItem = true;
                faction.LightningJadePurchases++;
            }
            else
            {
                faction.HasLightningBallItem = true;
                faction.LightningBallPurchases++;
            }

            boughtNow = true;
        }

        if (useJade)
        {
            faction.LightningJadeUses++;
            faction.LightningJadeCooldownTicksRemaining = ToTicks(LightningBallCooldownSeconds);
        }
        else
        {
            faction.LightningBallUses++;
            faction.LightningCooldownTicksRemaining = ToTicks(LightningBallCooldownSeconds);
        }

        if (faction.Id == FactionId.Player)
        {
            LastLightningBallHitCount = chain.Count;
        }
        var fxAnchor = chain[0];
        RecordFactionAbilityFx(
            AbilityFxKind.ChaosSpell,
            faction.Id,
            fxAnchor.X,
            fxAnchor.Y,
            fxAnchor.X,
            fxAnchor.Y,
            LightningBallBounceRadius * 0.4);
        for (var index = 0; index < chain.Count; index++)
        {
            ApplyItemSpellDamage(
                faction.Id,
                chain[index],
                LightningBallDamage * Math.Pow(1.0 - LightningBallDecay, index));
        }

        message = (boughtNow ? $"已花550金購入{itemName}並释放：" : $"已拥有{itemName}，本次免费释放：") +
                  $"命中{chain.Count}个敌方单位：首目标{LightningBallDamage:0}法术伤害，每次递减10%，最多10目标。";
        return true;
    }

    private void ApplyItemSpellDamage(FactionId attackerOwner, UnitState target, double rawDamage)
    {
        if (!target.IsAlive || rawDamage <= 0 || !double.IsFinite(rawDamage))
        {
            return;
        }

        DamageUnit(target, ResolveSpellDamage(target, rawDamage), attackerOwner);
    }

    private void UpdateItemCooldowns()
    {
        if (!_slice.IsProduction || Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        if (Player.LightningCooldownTicksRemaining > 0)
        {
            Player.LightningCooldownTicksRemaining--;
        }

        if (Player.LightningJadeCooldownTicksRemaining > 0)
        {
            Player.LightningJadeCooldownTicksRemaining--;
        }

        if (Enemy.LightningCooldownTicksRemaining > 0)
        {
            Enemy.LightningCooldownTicksRemaining--;
        }

        if (Enemy.LightningJadeCooldownTicksRemaining > 0)
        {
            Enemy.LightningJadeCooldownTicksRemaining--;
        }
    }
}
