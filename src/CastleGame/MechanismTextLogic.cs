using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;

namespace BastionDuel.Game;

/// <summary>
/// Godot-free text builders for functional building cards, world hover rows and
/// bottom build-cell subtitles. Every number is interpolated from live rules or
/// Core constants (or explicit simulation values) so card text never drifts from
/// balance configuration. Never interpolates raw building/item/unit ids.
/// </summary>
public static class MechanismTextLogic
{
    public static string? NorthMechanismFor(string buildingId, NorthRules? north)
    {
        if (string.Equals(buildingId, "h047", StringComparison.Ordinal))
        {
            return north is { FrozenMushroom: { } m }
                ? $"功能建筑（不产兵）：每 {m.CooldownSeconds:0.#} 秒锁定一名随机敌方空中单位，造成 {m.Damage:0.#} 点法术伤害并眩晕 {m.StunSeconds:0.#} 秒（英雄 {m.HeroStunSeconds:0.#} 秒）；无空中目标时保持就绪不进冷却。"
                : "功能建筑（不产兵）：定期对随机敌方空中单位造成法术伤害并眩晕，无空中目标时保持就绪不进冷却。";
        }

        if (string.Equals(buildingId, "h048", StringComparison.Ordinal))
        {
            return north is { FrostLauncher: { } f }
                ? $"功能建筑（不产兵，需科技 2 级）：每 {f.CooldownSeconds:0.#} 秒向随机敌方已建成建筑发射冰霜箭，对建筑造成 {f.Damage:0.#} 点直接伤害并冻结 {f.FreezeSeconds:0.#} 秒；冻结期间目标建筑停产且不推进功能冷却。可升级为强效冰霜发射器。"
                : "功能建筑（不产兵，需科技 2 级）：定期向随机敌方建筑发射冰霜箭造成伤害并冻结建筑。"
                + "可升级为强效冰霜发射器。";
        }

        if (string.Equals(buildingId, "h03L", StringComparison.Ordinal))
        {
            return north is { GreaterFrostLauncher: { } g }
                ? $"功能建筑（不产兵，需科技 3 级）：每 {g.CooldownSeconds:0.#} 秒向随机敌方建筑发射冰箭，主目标受 {g.Damage:0.#} 点伤害并冻结 {g.FreezeSeconds:0.#} 秒；以目标为圆心 {g.SplashRadius:0} 范围内其他敌方建筑受 {g.SplashDamage:0.#} 点伤害并冻结 {g.SplashFreezeSeconds:0.#} 秒，范围内敌方单位受 {g.SplashDamage:0.#} 点法术伤害，其中地面单位定身 {g.SplashFreezeSeconds:0.#} 秒（英雄 {g.SplashFreezeHeroSeconds:0.#} 秒）。"
                : "功能建筑（不产兵，需科技 3 级）：定期发射带范围溅射的冰霜箭，冻结敌方建筑并定身周围地面敌军。";
        }

        if (string.Equals(buildingId, "h03O", StringComparison.Ordinal))
        {
            return north is { WinterOrb: { } w }
                ? $"功能建筑（不产兵，需科技 3 级），传说建筑占 1 食物：每 {w.CooldownSeconds:0.#} 秒向敌方发射 {w.OrbCount} 枚冰球并反弹；冰球 {w.OrbDamageRadius:0} 范围内敌人每 {w.OrbDamageIntervalSeconds:0.##} 秒受 {w.OrbDamagePerPulse:0.#} 点法术伤害、{w.OrbSlowRadius:0} 范围内敌人移速与攻速降低 {w.OrbSlowFactor * 100:0.#}%；每 {w.OrbPulseIntervalSeconds:0.#} 秒锁定 {w.OrbDamageRadius:0} 内一名敌人：空中单位受 {w.OrbAirDamage:0.#} 点法术伤害并眩晕 {w.OrbAirStunSeconds:0.#} 秒（英雄 {w.OrbAirHeroStunSeconds:0.#} 秒），地面单位眩晕 {w.OrbGroundStunSeconds:0.#} 秒并定身 {w.OrbGroundRootSeconds:0.#} 秒（英雄 {w.OrbGroundRootHeroSeconds:0.#} 秒），定身期间每秒受 {w.OrbGroundDamagePerSecond:0.#} 点法术伤害。"
                : "功能建筑（不产兵，需科技 3 级），传说建筑占 1 食物：定期发射多枚冰球，造成范围持续伤害、减速并随机点控敌军。";
        }

        return null;
    }

    public static string SkullTempleMechanism(UndeadSkullTempleRule? rule, int maxAliveUnits)
    {
        if (rule is null)
        {
            return "功能建筑（不产兵）：完工后定期消耗全图尸体池的一具尸体复活骷髅士兵。";
        }

        var initialText = rule.InitialDelaySeconds > 0 ? $"初始延迟 {rule.InitialDelaySeconds:0.#} 秒，之后每" : "建成后每";
        var corpseScope = rule.GlobalCorpseSearch ? "全图战场尸体池" : $"{rule.CorpseSearchRadius:0} 范围内尸体池";
        var capText = rule.RespectMaxAliveUnits ? $"场上友方存活单位达上限（{maxAliveUnits}）时暂停召唤" : "不受存活单位名额限制";
        var noCorpseText = rule.ConsumeCooldownWhenNoCorpse ? "无可用尸体时仍消耗本轮冷却" : "无可用尸体时保持就绪不耗冷却";
        return $"功能建筑（不产兵）：{initialText} {rule.CooldownSeconds:0.#} 秒从{corpseScope}随机抽取 1 具尸体，" +
               $"在尸体原位召唤 {rule.SpawnCount} 名永久骷髅兵（{rule.GeneralChancePercent:0.#}% 概率为骷髅将军，其余从 {rule.StandardPoolUnitIds.Count} 种标准骷髅池随机抽取）并消耗该尸体；" +
               $"{capText}，{noCorpseText}。";
    }

    public static string DecayCityMechanism(UndeadDecayCityRule? rule)
    {
        if (rule is null)
        {
            return "传说功能建筑（不产兵，占 1 食物）：全图光环持续削弱敌方非机械单位，多座不叠加。";
        }

        var targetScope = (rule.IncludeAir, rule.IncludeGround) switch
        {
            (true, true) => "地面与空中",
            (true, false) => "空中",
            _ => "地面",
        };
        var mechText = rule.ExcludeMechanical ? "非机械" : string.Empty;
        var speedText = rule.MoveSpeedFactor < 1.0
            ? $"并降低移速 {(1.0 - rule.MoveSpeedFactor) * 100:0.#}%"
            : string.Empty;
        return $"传说功能建筑（不产兵，占 1 食物）：全图光环作用于敌方{mechText}{targetScope}单位——每 {rule.PulseIntervalSeconds:0.#} 秒造成 " +
               $"{rule.DamagePerSecond * rule.PulseIntervalSeconds:0.#} 点法术伤害（折合每秒 {rule.DamagePerSecond:0.#}）{speedText}；" +
               "多座同存时减速与脉冲伤害均不叠加（同一阵营共享脉冲与减速上限）。";
    }

    public static string CoralStatueMechanism(NagaCoralStatueRule? rule) =>
        rule is { } r
            ? $"功能建筑（不产兵，需科技 2 级）：全图生效（不限距离）——全体友方单位每秒额外回复 {r.UnitHpRegenPerSecond:0.#} 生命、友方已完工建筑每秒额外回复 {r.BuildingHpRegenPerSecond:0.#} 生命；多座珊瑚雕像效果按完工座数线性叠加。"
            : "功能建筑（不产兵，需科技 2 级）：全图提升友方单位与已完工建筑生命回复，多座线性叠加。";

    public static string WellOfPainMechanism(double cooldownSeconds, double damage) =>
        $"功能建筑（不产兵）：每 {cooldownSeconds:0.#} 秒从全图随机点名 1 名敌方单位降下痛苦打击，造成 {damage:0.#} 点法术伤害；" +
        "无目标时保持就绪不耗冷却；若抽中携带免疫标记的目标，只进入冷却、不造成伤害。";

    public static string HornMechanism(double attackSpeedBonus, double moveSpeedBonus) =>
        $"功能建筑（不产兵）：积蓄法力至 {BattleSimulation.HornManaCost} 蓝（上限 {BattleSimulation.HornMaxMana}）且 500 范围内有可增益友军时吹响，" +
        $"耗 {BattleSimulation.HornManaCost} 蓝使范围内友方非攻城单位攻速提高 {attackSpeedBonus * 100:0.#}%、移速提高 {moveSpeedBonus * 100:0.#}%，持续 {BattleSimulation.HornBuffSeconds} 秒；挂上增益后离开范围仍然有效。";

    public static string TreasuryVaultMechanism() =>
        "团队财宝箱（功能建筑不产兵，需科技 3 级，施工 1 秒，HP 650）：完工后按全队存活且已完工的财宝箱座数查表放大每次收入结算（非每座固定百分比线性叠加）——" +
        "0 座 ×1、1 座 ×1.25、2 座 ×1.4625、3 座 ×1.6425，此后增速渐缓至 9 座 ×2.2775，第 10 座起每多 1 座再 +0.0625；" +
        "放大后的金额截断取整再计入边际累进税，被拆毁即跌回对应座数倍率。商店财宝箱卡实时显示当前倍率。";

    public static string NuclearLauncherMechanism() =>
        $"核弹发射井（功能建筑不产兵，需在主菜单开启核战模式并在商店购买部署）：自动向敌方区域随机位置发射核弹，每 {BattleSimulation.NuclearStrikeCooldownSeconds:0.#} 秒发射一次（发射后约 {BattleSimulation.NuclearImpactDelayTicks * SimConstants.SecondsPerTick:0.#} 秒落地），部署后自动发射不再扣商店库存。" +
        $"爆风分 {BattleSimulation.NuclearBlastInnerRadius:0}/{BattleSimulation.NuclearBlastMidRadius:0}/{BattleSimulation.NuclearBlastOuterRadius:0} 三环各结算一次 {BattleSimulation.NuclearBlastDamagePerRing:0} 基准英雄类型伤害（受攻击类型与护甲减免、可被护盾格挡）——内圈目标连吃 3 次共 {BattleSimulation.NuclearBlastDamagePerRing * 3:0} 基准、中圈 2 次、外圈 1 次；对建筑与主堡也按环结算。";

    public static string IncomeContributionText(double rateContributionPerSecond, double incomeIntervalSeconds) =>
        $"+{rateContributionPerSecond * incomeIntervalSeconds:0.#} 金/{incomeIntervalSeconds:0}秒";

    public static string CostDetailText(int goldCost, int lumberCost, int lumberRefund)
    {
        var cost = lumberCost > 0 ? $"{goldCost} 金 + {lumberCost} 木" : $"{goldCost} 金 + 0 木";
        return lumberRefund > 0 ? $"{cost}（完工返 {lumberRefund} 木）" : cost;
    }

    public static string HornManaText(double mana, double maxMana, double manaCost) =>
        $"{mana:0.#}/{maxMana:0}（≥{manaCost:0} 蓝且有可增益友军时吹响）";

    public static string CellCostTagText(int goldCost, int lumberCost, int lumberRefund, string shortTag)
    {
        if (lumberCost <= 0)
        {
            var zeroLumber = $"{goldCost}金·0木";
            return lumberRefund > 0 ? $"{zeroLumber}（完工返{lumberRefund}木）" : $"{zeroLumber}·{shortTag}";
        }

        var costPart = $"{goldCost}金{lumberCost}木";
        return lumberRefund > 0 ? $"{costPart}（返{lumberRefund}木）" : $"{costPart}·{shortTag}";
    }

    public static string ShopScheduleSummary(
        int doubleFirstSeconds,
        int doubleRefillSeconds,
        int quadFirstSeconds,
        int quadRefillSeconds) =>
        $"双倍攻击 {doubleFirstSeconds}秒首架、{doubleRefillSeconds}秒补货，四倍攻击 {quadFirstSeconds}秒首架、{quadRefillSeconds}秒补货";

    /// <summary>
    /// Bottom wood-purchase subtitle. Fits inside the ~176 px subtitle budget of
    /// the 232 px tool cell (which clips with ellipsis on overflow) while showing
    /// the exchange price, main gold gate and the dual-tier combo outright.
    /// </summary>
    public static string WoodPurchaseSubtitle(bool tier1, bool tier2) =>
        (tier1, tier2) switch
        {
            (true, true) => "双档齐发:-1000金→+2000木",
            (true, false) => "250金→500木(金>1000)",
            (false, true) => "750金→1500木(金>2000)",
            _ => "需金>1000且木<550",
        };

    public static string WoodPurchaseRuleSummary() =>
        "• 档 1：兑换前金>1000 且 木<550 时，扣 250 金、加 500 木。\n" +
        "• 档 2：兑换前金>2000 且 木<1500 时，扣 750 金、加 1500 木。\n" +
        "• 两档按点击兑换前的同一快照独立判断，互不排斥；同时满足时一次点击两档同时成交，合计扣 1000 金、得 2000 木。";

    public static string FoodToolSubtitle(int foodUsed, int foodCap, int cost) =>
        $"配额{foodUsed}/{foodCap}·{cost}金";

    public static string FoodToolQuotaSectionText() =>
        "食物只限制传说建筑可建座数，不限制普通士兵数量；兵口（顶栏显示的人口）才是场上存活友军单位上限，由大军压境等词条决定，加食物不会增加兵口。";

    public static string GraceTempleMechanism(ElfGraceAuraRule? rule, int maxAliveUnits) =>
        rule is { } r
            ? $"功能建筑（不产兵，需科技 3 级），传说建筑占 1 食物：友方单位死亡 {r.DelaySeconds:0.#} 秒后，按完工神殿座数结算复活判定（1 座掷 1 次，多座累加但最多掷 {r.MaxRolls} 次 {r.ChancePercent:0.#}% 概率，任一成功即在原位满血复活，只结算一轮）。" +
              $"场上存活友军达兵口上限（{maxAliveUnits}）时不直接作废，进入 {BattleSimulation.GracePopulationRetryWindowSeconds:0} 秒短窗口每 {BattleSimulation.GracePopulationRetryIntervalSeconds:0} 秒重试等待空位，超窗仍满员才失效；" +
              "一旦有空位立即结算上述唯一一轮概率，不反复重掷。携带指定免复活标记的兵种不会触发。"
            : $"功能建筑（不产兵，需科技 3 级），传说建筑占 1 食物：友方单位死亡后按完工神殿座数掷概率在原位满血复活，满兵口时进入 {BattleSimulation.GracePopulationRetryWindowSeconds:0} 秒短窗口重试等待空位，只结算一轮概率。";

    public static string TentaclePrisonCapNote(int maxAliveUnits) =>
        $"触手占用场上存活兵口（上限 {maxAliveUnits}）：满兵口时保持就绪不耗冷却，有剩余空位即召唤（空位不足时按剩余空位数量召唤）。";

    public static string TacticalStrikeButtonText(bool isProduction, int charges, double unlockRemainingSeconds)
    {
        if (!isProduction)
        {
            return "打击不可用";
        }

        if (charges <= 0)
        {
            return "Q 打击 0发";
        }

        if (unlockRemainingSeconds > 0.05)
        {
            return $"Q {unlockRemainingSeconds:0}s·{charges}发";
        }

        return $"Q 打击·{charges}发";
    }

    public static string TacticalStrikeTooltip(int charges) =>
        $"免费战术打击（当前剩余 {charges} 发）：默认开局 {BattleSimulation.TacticalStrikeUnlockSeconds:0} 秒解锁整局 1 发；" +
        $"勾选「战术齐射」词条为 {MatchMutators.TacticalBarrageUnlockSeconds:0} 秒解锁、初始 {1 + MatchMutators.TacticalBarrageExtraCharges} 发；远征模式按关卡祝福规则。" +
        $"按 Q 后左键选落点（右键取消），锁定 {BattleSimulation.TacticalStrikeDelayTicks * SimConstants.SecondsPerTick:0.#} 秒后落地：" +
        $"以落点为中心左右各 {BattleSimulation.TacticalStrikeRadius:0} 的横向条带覆盖全纵深，条带内敌方士兵各受 {BattleSimulation.TacticalStrikeDamage:0} 点法术伤害（受法术攻击克制与法术抗性减免）。" +
        "只打敌方士兵，不伤建筑与主堡；跳过出生保护中与相移中的敌人。";

    /// <summary>
    /// Encyclopedia spawn interval text. Normal value follows the same 25 Hz tick
    /// rounding as Core IntervalTicksFor; when tech_mode_overrides changes the
    /// effective interval, appends the tech-mode value from GameData.WithTechMode().
    /// </summary>
    public static string SpawnIntervalText(GameData data, SliceConfig slice, BuildingDefinition building, UnitDefinition unit)
    {
        // Match Core IntervalTicksFor slice resolution: prefer building.Race slice,
        // fall back to the displayed slice when Race is not a race-slice key.
        var effectiveSlice = data.TryGetRaceSlice(building.Race, out var raceSlice) ? raceSlice : slice;
        var normalTicks = SpawnIntervalTicksIn(effectiveSlice, building.Id, unit.SpawnIntervalSeconds);
        var normalSeconds = normalTicks / (double)SimConstants.TicksPerSecond;

        var techData = data.WithTechMode();
        double? techSeconds = null;
        var techFallback = techData.TryGetRaceSlice(slice.PlayerRace, out var techSliceFallback) ? techSliceFallback : techData.Slice;
        var techRaceSlice = techData.TryGetRaceSlice(building.Race, out var techRace) ? techRace : techFallback;
        if (techRaceSlice.ProductionRules is not null)
        {
            var techTicks = SpawnIntervalTicksIn(techRaceSlice, building.Id, unit.SpawnIntervalSeconds);
            if (techTicks != normalTicks)
            {
                techSeconds = techTicks / (double)SimConstants.TicksPerSecond;
            }
        }

        var baseText = $"每{normalSeconds:0.#}s";
        return techSeconds is { } techValue ? $"{baseText}，科技模式{techValue:0.#}s" : baseText;
    }

    public static string OrbQuickButtonText(string fullName, double cooldownSeconds, bool hasTarget)
    {
        if (cooldownSeconds > 0.0)
        {
            return $"{fullName} {cooldownSeconds:0.0}s";
        }

        return hasTarget ? $"{fullName} 免费放" : $"{fullName} 无目标";
    }

    public static string OrbQuickButtonTooltip(string fullName, double cooldownRemainingSeconds) =>
        $"{fullName}（已拥有，点击免费重放，剩余冷却 {cooldownRemainingSeconds:0.0} 秒）：首目标 {BattleSimulation.LightningBallDamage:0} 法术伤害，最多连锁 {BattleSimulation.LightningBallMaxHits} 个敌方单位、每次衰减 {BattleSimulation.LightningBallDecay * 100:0}%，弹跳半径 {BattleSimulation.LightningBallBounceRadius:0}，冷却 {BattleSimulation.LightningBallCooldownSeconds:0} 秒。闪电球与神奇法珠冷却各自独立，互不占用。无需打开道具商店即可重放；无存活敌军目标或冷却中时不可释放。";

    private static long SpawnIntervalTicksIn(SliceConfig slice, string buildingId, double unitIntervalSeconds)
    {
        var seconds = slice.ProductionRules?.SpawnIntervalSecondsByBuildingId.TryGetValue(buildingId, out var overrideSeconds) == true &&
                      overrideSeconds > 0
            ? overrideSeconds
            : unitIntervalSeconds;
        return Math.Max(1, (long)Math.Round(seconds * SimConstants.TicksPerSecond, MidpointRounding.AwayFromZero));
    }
}
