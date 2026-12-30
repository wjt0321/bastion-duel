using System.Globalization;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;

namespace BastionDuel.Game;

/// <summary>
/// Pure counter-card advisor for hover HUD. Always answers "can it hit / can it be hit"
/// before multiplier strength, following CombatTargeting and the encyclopedia's
/// >=1.25 / &lt;=0.75 thresholds. Never leaks hidden units and never labels an
/// unavailable option as buildable. No Godot dependency (unit-testable).
/// </summary>
public static class CounterAdviceLogic
{
    public const double AdvantageThreshold = 1.25;
    public const double DisadvantageThreshold = 0.75;
    public const string FootnoteText = "类型倍率未计护甲值、技能与护盾";

    private static readonly ArmorType[] AllArmors =
    {
        ArmorType.Small, ArmorType.Medium, ArmorType.Large, ArmorType.Fort,
        ArmorType.Normal, ArmorType.Hero, ArmorType.Divine, ArmorType.None,
    };

    public static string ArmorName(ArmorType armor) => armor switch
    {
        ArmorType.Small => "轻甲",
        ArmorType.Medium => "中甲",
        ArmorType.Large => "重甲",
        ArmorType.Fort => "城甲",
        ArmorType.Normal => "普通甲",
        ArmorType.Hero => "英雄甲",
        ArmorType.Divine => "神圣甲",
        _ => "无甲",
    };

    public static string AttackName(AttackType attack) => attack switch
    {
        AttackType.Normal => "普通",
        AttackType.Pierce => "穿刺",
        AttackType.Magic => "魔法",
        AttackType.Siege => "攻城",
        AttackType.Spells => "法术",
        AttackType.Hero => "英雄",
        _ => "混乱",
    };

    public static string DomainName(string targetType) => targetType switch
    {
        "air" => "空中",
        "structure" => "建筑",
        _ => "地面",
    };

    private static string FormatMult(double mult) => mult.ToString("0.00", CultureInfo.InvariantCulture);

    private static string ArrowWord(double mult) =>
        mult >= AdvantageThreshold ? "↑ 有利" : mult <= DisadvantageThreshold ? "↓ 不利" : "— 普通";

    private static string PlainMatchup(double mult, AttackType attackType, ArmorType armorType) =>
        $"{AttackName(attackType)} → {ArmorName(armorType)} ×{FormatMult(mult)}";

    public static string MatchupPhrase(double mult, AttackType attackType, ArmorType armorType) =>
        $"{ArrowWord(mult)} · {PlainMatchup(mult, attackType, armorType)}";

    private static string CannotDomainText(string targetDomain) => targetDomain switch
    {
        "air" => "无法对空",
        "structure" => "无法对建筑",
        _ => "无法对地",
    };

    private static double DistanceBetween(UnitState a, UnitState b) => DistanceBetween(a.X, a.Y, b.X, b.Y);

    private static double DistanceBetween(double ax, double ay, double bx, double by)
    {
        var dx = ax - bx;
        var dy = ay - by;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    /// <summary>
    /// Actual field-unit matchup at real position: distinguishes 无法对空/对地, 尚未进入射程,
    /// 有利但当前不能攻击 (phase shift), and actionable multiplier when weapon can fire now.
    /// Weapon choice follows CombatTargeting.SelectAttack for current domain &amp; distance.
    /// </summary>
    public static string DescribeAttackerVsTargetAt(
        GameData data,
        bool targetPhaseShifted,
        UnitDefinition attacker,
        double attackerX,
        double attackerY,
        UnitState target)
    {
        var domain = target.EffectiveTargetType;
        var candidateWeapon = CombatTargeting.FirstAttackAgainstType(attacker, domain);
        if (candidateWeapon is null)
        {
            return CannotDomainText(domain);
        }

        var mult = data.GetDamageMultiplier(candidateWeapon.Type, target.Definition.ArmorType);
        if (targetPhaseShifted)
        {
            return mult >= AdvantageThreshold
                ? $"有利但当前不能攻击（{PlainMatchup(mult, candidateWeapon.Type, target.Definition.ArmorType)}）"
                : $"当前不能攻击（{PlainMatchup(mult, candidateWeapon.Type, target.Definition.ArmorType)}）";
        }

        var distance = DistanceBetween(attackerX, attackerY, target.X, target.Y);
        var usableWeapon = CombatTargeting.SelectAttack(attacker, domain, distance);
        if (usableWeapon is null)
        {
            return mult >= AdvantageThreshold
                ? $"有利但尚未进入射程（{PlainMatchup(mult, candidateWeapon.Type, target.Definition.ArmorType)}）"
                : $"尚未进入射程（{PlainMatchup(mult, candidateWeapon.Type, target.Definition.ArmorType)}）";
        }

        var firedMult = data.GetDamageMultiplier(usableWeapon.Type, target.Definition.ArmorType);
        return MatchupPhrase(firedMult, usableWeapon.Type, target.Definition.ArmorType);
    }

    /// <summary>Theoretical matchup for an unbuilt production card (no position/range limit).</summary>
    public static string DescribeCardUnitVsTarget(
        GameData data,
        UnitDefinition cardUnit,
        UnitState target)
    {
        var domain = target.EffectiveTargetType;
        var weapon = CombatTargeting.FirstAttackAgainstType(cardUnit, domain);
        if (weapon is null)
        {
            return CannotDomainText(domain);
        }

        var mult = data.GetDamageMultiplier(weapon.Type, target.Definition.ArmorType);
        return MatchupPhrase(mult, weapon.Type, target.Definition.ArmorType);
    }

    /// <summary>Lines for bottom-bar own production card: capability, strength, weakness, frontline example.</summary>
    public static List<string> BuildProductionCardLines(BattleSimulation sim, BuildingDefinition building)
    {
        var lines = new List<string>();
        if (building.SpawnUnitId is not { Length: > 0 } unitId || !sim.Data.Units.TryGetValue(unitId, out var unit))
        {
            return lines;
        }

        lines.Add(CapabilityLine(unit));

        if (unit.Attacks.Count > 0)
        {
            var best = FindExtremeMultiplier(sim.Data, unit, wantHighest: true);
            var worst = FindExtremeMultiplier(sim.Data, unit, wantHighest: false);
            lines.Add(best.Mult >= AdvantageThreshold
                ? $"强项：{PlainMatchup(best.Mult, best.Attack, best.Armor)}"
                : "强项：无突出类型倍率");
            lines.Add(worst.Mult <= DisadvantageThreshold
                ? $"弱项：{PlainMatchup(worst.Mult, worst.Attack, worst.Armor)}"
                : "弱项：无突出类型减伤");
        }

        var frontlineEnemy = sim.Units
            .Where(u => u.IsAlive && u.Owner != FactionId.Player && sim.IsUnitVisibleToFaction(FactionId.Player, u))
            .OrderBy(u => Math.Abs(u.X - sim.LaneClaimCenter))
            .ThenBy(u => u.InstanceId)
            .FirstOrDefault();
        if (frontlineEnemy is not null)
        {
            var enemyName = ZhHans.Simplify(frontlineEnemy.Definition.Name);
            lines.Add($"前线提示·{enemyName}：{DescribeCardUnitVsTarget(sim.Data, unit, frontlineEnemy)}");
        }

        return lines;
    }

    /// <summary>Lines for a hovered own field unit: what it can hit vs nearest visible enemy.</summary>
    public static List<string> BuildOwnFieldUnitLines(BattleSimulation sim, UnitState ownUnit)
    {
        var lines = new List<string> { CapabilityLine(ownUnit.Definition) };
        var nearestEnemy = sim.Units
            .Where(u => u.IsAlive && u.Owner != ownUnit.Owner && sim.IsUnitVisibleToFaction(FactionId.Player, u))
            .OrderBy(u => DistanceBetween(ownUnit, u))
            .ThenBy(u => u.InstanceId)
            .FirstOrDefault();
        if (nearestEnemy is not null)
        {
            var name = ZhHans.Simplify(nearestEnemy.Definition.Name);
            lines.Add($"对最近敌·{name}：{DescribeAttackerVsTargetAt(sim.Data, sim.IsPhaseShifted(nearestEnemy), ownUnit.Definition, ownUnit.X, ownUnit.Y, nearestEnemy)}");
        }

        lines.Add(FootnoteText);
        return lines;
    }

    /// <summary>
    /// Counter card lines for a hovered enemy unit. Uses owned field units first for
    /// comparison, then recommends one candidate from this race's available pool.
    /// </summary>
    public static List<string> BuildEnemyCounterLines(
        BattleSimulation sim,
        UnitState enemy,
        Func<int, string> hotkeyLabelForAction)
    {
        var lines = new List<string>();
        var data = sim.Data;
        var domain = enemy.EffectiveTargetType;
        var armor = enemy.Definition.ArmorType;
        var enemyName = ZhHans.Simplify(enemy.Definition.Name);
        lines.Add($"{enemyName}　{DomainName(domain)} · {ArmorName(armor)}");

        var ownUnits = sim.Units
            .Where(u => u.IsAlive && u.Owner == FactionId.Player)
            .ToList();
        if (ownUnits.Count > 0)
        {
            var hitters = ownUnits
                .Where(u => CombatTargeting.FirstAttackAgainstType(u.Definition, domain) is not null)
                .ToList();
            if (hitters.Count > 0)
            {
                var bestOwn = hitters
                    .Select(u =>
                    {
                        var w = CombatTargeting.FirstAttackAgainstType(u.Definition, domain)!;
                        return (Unit: u, Mult: data.GetDamageMultiplier(w.Type, armor), Dist: DistanceBetween(u, enemy));
                    })
                    .OrderByDescending(x => x.Mult)
                    .ThenBy(x => x.Dist)
                    .ThenBy(x => x.Unit.InstanceId)
                    .First().Unit;
                var uname = ZhHans.Simplify(bestOwn.Definition.Name);
                lines.Add($"我方{uname}：{DescribeAttackerVsTargetAt(data, sim.IsPhaseShifted(enemy), bestOwn.Definition, bestOwn.X, bestOwn.Y, enemy)}");
            }
            else
            {
                var sampleName = ZhHans.Simplify(ownUnits[0].Definition.Name);
                lines.Add(ownUnits.Count == 1
                    ? $"我方{sampleName}：{CannotDomainText(domain)}"
                    : $"我方{sampleName}等：{CannotDomainText(domain)}");
            }
        }
        else
        {
            var refAction = FirstReferenceProducerAction(sim);
            if (refAction is not null)
            {
                var refB = data.GetBuilding(refAction.BuildingId);
                if (refB.SpawnUnitId is { Length: > 0 } ruid && data.Units.TryGetValue(ruid, out var refUnit))
                {
                    lines.Add($"我方{ZhHans.Simplify(refUnit.Name)}：{DescribeCardUnitVsTarget(data, refUnit, enemy)}");
                }
            }
        }

        var candidates = CollectDomainCandidates(sim, domain, armor);
        if (candidates.Count > 0)
        {
            var chosen = candidates[0];
            var bName = ZhHans.Simplify(chosen.Action.Name);
            var unitName = ZhHans.Simplify(chosen.Unit.Name);
            var w = CombatTargeting.FirstAttackAgainstType(chosen.Unit, domain)!;
            var mult = data.GetDamageMultiplier(w.Type, armor);

            string counterLine;
            if (chosen.Action.Enabled)
            {
                var verb = chosen.Action.IsUpgrade ? "可升级" : "可建";
                var hotkey = hotkeyLabelForAction(chosen.ActionIndex);
                var keySuffix = string.IsNullOrEmpty(hotkey) ? string.Empty : $"[{hotkey}] ";
                counterLine = $"{verb}{bName}：{keySuffix}{unitName} · {ArrowWord(mult)} · {PlainMatchup(mult, w.Type, armor)}";
            }
            else
            {
                counterLine = $"{LockedReasonShort(sim, chosen.Action)} · {bName}：{unitName} · {ArrowWord(mult)} · {PlainMatchup(mult, w.Type, armor)}";
            }
            lines.Add(counterLine);

            var counterTargetType = chosen.Unit.TargetType == "air" ? "air" : "ground";
            var enemyWeapon = CombatTargeting.FirstAttackAgainstType(enemy.Definition, counterTargetType);
            if (enemyWeapon is not null)
            {
                var counterMult = data.GetDamageMultiplier(enemyWeapon.Type, chosen.Unit.ArmorType);
                var dir = counterTargetType == "air" ? "对空" : "对地";
                lines.Add($"敌方还击：{dir}{AttackName(enemyWeapon.Type)} → {unitName}{ArmorName(chosen.Unit.ArmorType)} ×{FormatMult(counterMult)}");
            }
            else
            {
                lines.Add($"敌方还击：敌方对{(counterTargetType == "air" ? "空" : "地")}无普攻武器");
            }
        }

        lines.Add(FootnoteText);
        return lines;
    }

    public static string LockedReasonShort(BattleSimulation sim, PlayerActionStatus action)
    {
        var def = sim.Data.GetBuilding(action.BuildingId);
        var techRequired = (sim.PlayerSlice.ProductionRules?.EnforceTechRequirements ?? false) || sim.IsTechModeEnabled;
        if ((techRequired && sim.Player.TechLevel < def.RequiredTechLevel) || action.Reason.Contains("技术水平"))
        {
            return $"需先升科技（{sim.Player.TechLevel}/3）";
        }

        if (sim.Player.Gold < action.GoldCost)
        {
            return $"金币还差 {action.GoldCost - sim.Player.Gold} 金";
        }

        if (sim.Player.Lumber < action.LumberCost)
        {
            return $"木材还差 {action.LumberCost - sim.Player.Lumber} 木";
        }

        var clean = ZhHans.Simplify(action.Reason).TrimEnd('。');
        return string.IsNullOrEmpty(clean) ? "暂不可用" : clean;
    }

    /// <summary>Best counter action against a domain/armor from this race's pool (shared with onboarding).</summary>
    public static (int ActionIndex, PlayerActionStatus Action, UnitDefinition Unit)? FindBestCounter(
        BattleSimulation sim, string domain, ArmorType targetArmor)
    {
        var list = CollectDomainCandidates(sim, domain, targetArmor);
        return list.Count == 0 ? null : (list[0].ActionIndex, list[0].Action, list[0].Unit);
    }

    public static PlayerActionStatus? FirstReferenceProducerAction(BattleSimulation sim)
    {
        var data = sim.Data;
        foreach (var a in sim.GetPlayerActions())
        {
            var def = data.GetBuilding(a.BuildingId);
            if (!a.IsUpgrade && def.PreviousBuildingId is null &&
                def.SpawnUnitId is { Length: > 0 } uid &&
                data.Units.TryGetValue(uid, out var unit) && !unit.IsFlying)
            {
                return a;
            }
        }

        foreach (var a in sim.GetPlayerActions())
        {
            var def = data.GetBuilding(a.BuildingId);
            if (!a.IsUpgrade && def.PreviousBuildingId is null && def.SpawnUnitId is not null)
            {
                return a;
            }
        }

        return null;
    }

    private static List<CandidateAction> CollectDomainCandidates(BattleSimulation sim, string domain, ArmorType targetArmor)
    {
        var data = sim.Data;
        var actions = sim.GetPlayerActions();
        var result = new List<CandidateAction>();
        for (var i = 0; i < actions.Count; i++)
        {
            var a = actions[i];
            if (data.GetBuilding(a.BuildingId) is not { SpawnUnitId: { Length: > 0 } uid } bDef ||
                !data.Units.TryGetValue(uid, out var unit))
            {
                continue;
            }

            var weapon = CombatTargeting.FirstAttackAgainstType(unit, domain);
            if (weapon is null)
            {
                continue;
            }

            var mult = data.GetDamageMultiplier(weapon.Type, targetArmor);
            var strong = mult >= AdvantageThreshold ? 0 : 1;
            var enabledRank = a.Enabled ? 0 : 1;
            var tier = enabledRank * 2 + strong; // enabled+strong first, then enabled, then locked+strong, then locked
            var arrivalTicks = sim.GetEffectiveBuildTimeTicks(bDef) + sim.GetEffectiveSpawnIntervalTicks(bDef, FactionId.Player);
            result.Add(new CandidateAction(a, i, unit, mult, tier, arrivalTicks, a.GoldCost + a.LumberCost * 2));
        }

        return result
            .OrderBy(c => c.Tier)
            .ThenByDescending(c => c.Mult)
            .ThenBy(c => c.TotalCost)
            .ThenBy(c => c.ArrivalTicks)
            .ThenBy(c => c.ActionIndex)
            .ToList();
    }

    private sealed record CandidateAction(
        PlayerActionStatus Action,
        int ActionIndex,
        UnitDefinition Unit,
        double Mult,
        int Tier,
        int ArrivalTicks,
        int TotalCost);

    private static string CapabilityLine(UnitDefinition unit)
    {
        var canGround = CombatTargeting.FirstAttackAgainstType(unit, "ground") is not null;
        var canAir = CombatTargeting.FirstAttackAgainstType(unit, "air") is not null;
        var domains = (canGround, canAir) switch
        {
            (true, true) => "地面、空中",
            (true, false) => "仅地面",
            (false, true) => "仅空中",
            _ => "无普攻武器",
        };
        return $"能打：{domains}";
    }

    private static (AttackType Attack, ArmorType Armor, double Mult) FindExtremeMultiplier(
        GameData data, UnitDefinition unit, bool wantHighest)
    {
        var types = unit.Attacks.Select(a => a.Type).Distinct().ToList();
        var bestType = types[0];
        var bestArmor = AllArmors[0];
        var bestVal = data.GetDamageMultiplier(bestType, bestArmor);
        foreach (var t in types)
        {
            foreach (var a in AllArmors)
            {
                var m = data.GetDamageMultiplier(t, a);
                if (wantHighest ? m > bestVal : m < bestVal)
                {
                    bestVal = m;
                    bestType = t;
                    bestArmor = a;
                }
            }
        }
        return (bestType, bestArmor, bestVal);
    }
}
