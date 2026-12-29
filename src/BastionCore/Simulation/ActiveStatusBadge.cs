using System;
using System.Collections.Generic;

namespace BastionDuel.Core.Simulation;

/// <summary>Normalized visual badge category for runtime buffs and debuffs.</summary>
public enum StatusBadgeKind
{
    Stun = 0,
    Sheep = 1,
    Sleep = 2,
    Root = 3,
    Grounded = 4,
    Slow = 5,
    Poison = 6,
    Burn = 7,
    Weaken = 8,
    ArmorShred = 9,
    ShieldRed = 10,
    ShieldBlue = 11,
    ManaShield = 12,
    Berserk = 13,
    Haste = 14,
    BuffAttack = 15,
    BuffArmor = 16,
    Stealth = 17,
}

/// <summary>Read-only runtime buff/debuff snapshot consumed by battlefield badges and Hover HUD.</summary>
public sealed record ActiveStatusBadge(
    StatusBadgeKind Kind,
    string IconKey,
    string Name,
    bool IsPositive,
    float RemainingSeconds,
    float RemainingRatio,
    int Stacks = 1);

public sealed partial class BattleSimulation
{
    /// <summary>
    /// Aggregates active buffs and debuffs from UnitState, CombatStatuses, and
    /// race-specific mechanic dictionaries into a unified read-only badge list.
    /// </summary>
    public IReadOnlyList<ActiveStatusBadge> GetActiveStatusBadges(UnitState unit)
    {
        var badges = new List<ActiveStatusBadge>(6);
        var id = unit.InstanceId;
        var dt = (float)SimConstants.SecondsPerTick;

        // 1) Hard controls (highest visual priority)
        var stunTicks = unit.StunTicksRemaining;
        var burnTicks = 0;
        foreach (var status in GetStatuses(id))
        {
            if (status.Kind == CombatStatusKind.Stun)
            {
                stunTicks = Math.Max(stunTicks, status.RemainingTicks);
            }
            else if (status.Kind == CombatStatusKind.Burn)
            {
                burnTicks = Math.Max(burnTicks, status.RemainingTicks);
            }
        }

        if (stunTicks > 0)
        {
            badges.Add(MakeTimedBadge(StatusBadgeKind.Stun, "status_stun", "眩晕", false, stunTicks * dt, 3.0f));
        }

        if (unit.SheepTicksRemaining > 0)
        {
            badges.Add(MakeTimedBadge(StatusBadgeKind.Sheep, "status_sheep", "变羊", false, unit.SheepTicksRemaining * dt, 20.0f));
        }

        if (unit.SleepTicksRemaining > 0)
        {
            badges.Add(MakeTimedBadge(StatusBadgeKind.Sleep, "status_sleep", "沉睡", false, unit.SleepTicksRemaining * dt, 10.0f));
        }

        var rootTicks = Math.Max(unit.RootTicksRemaining, unit.NorthEntangleTicksRemaining);
        if (rootTicks > 0)
        {
            badges.Add(MakeTimedBadge(StatusBadgeKind.Root, "status_root", "定身", false, rootTicks * dt, 4.0f));
        }

        if (unit.GroundedTicksRemaining > 0)
        {
            badges.Add(MakeTimedBadge(StatusBadgeKind.Grounded, "status_grounded", "诱捕落地", false, unit.GroundedTicksRemaining * dt, 8.0f));
        }

        // 2) Slow / Freeze
        var slowTicks = unit.SlowTicksRemaining;
        if (_chaosShadowSlows.TryGetValue(id, out var cslow) && cslow.ExpiresAtTick > Tick)
        {
            slowTicks = Math.Max(slowTicks, (int)(cslow.ExpiresAtTick - Tick));
        }

        if (_chaosAutocastSlows.TryGetValue(id, out var aslow) && aslow.ExpiresAtTick > Tick)
        {
            slowTicks = Math.Max(slowTicks, (int)(aslow.ExpiresAtTick - Tick));
        }

        if (_undeadSlowDebuffs.TryGetValue(id, out var uslow) && uslow.ExpireTick > Tick)
        {
            slowTicks = Math.Max(slowTicks, (int)(uslow.ExpireTick - Tick));
        }

        var hasAuraSlow = _chaosEnemySlowMoveFactor.TryGetValue(id, out var cmf) && cmf < 0.99;
        if (slowTicks > 0 || hasAuraSlow)
        {
            badges.Add(slowTicks > 0
                ? MakeTimedBadge(StatusBadgeKind.Slow, "status_slow", "冰缓减速", false, slowTicks * dt, 8.0f)
                : new ActiveStatusBadge(StatusBadgeKind.Slow, "status_slow", "减速光环", false, 0f, 1f));
        }

        // 3) Poison / Shadow DoT / Infection / Parasite
        var poisonTicks = unit.VenomTicksRemaining;
        if (_chaosShadowDots.TryGetValue(id, out _) ||
            _chaosParasites.TryGetValue(id, out _) ||
            _chaosNightmareParasites.TryGetValue(id, out _) ||
            _undeadInfections.TryGetValue(id, out _))
        {
            poisonTicks = Math.Max(poisonTicks, 50);
        }

        if (poisonTicks > 0)
        {
            badges.Add(MakeTimedBadge(StatusBadgeKind.Poison, "status_poison", "剧毒感染", false, poisonTicks * dt, 10.0f));
        }

        // 4) Burn / Incinerate
        var burnStacks = 1;
        if (_fallenIncinerateStacks.TryGetValue(id, out var inc) && inc.ExpiresAtTick > Tick)
        {
            burnTicks = Math.Max(burnTicks, (int)(inc.ExpiresAtTick - Tick));
            burnStacks = Math.Max(1, inc.Stacks);
        }

        if (burnTicks > 0)
        {
            badges.Add(MakeTimedBadge(StatusBadgeKind.Burn, "status_burn", "灼烧", false, burnTicks * dt, 6.0f, burnStacks));
        }

        // 5) Weaken / Curse
        var weakenTicks = unit.NorthWeakenTicksRemaining;
        if (_chaosCurses.TryGetValue(id, out var curse) && curse.ExpiresAtTick > Tick)
        {
            weakenTicks = Math.Max(weakenTicks, (int)(curse.ExpiresAtTick - Tick));
        }

        if (weakenTicks > 0)
        {
            badges.Add(MakeTimedBadge(StatusBadgeKind.Weaken, "status_weaken", "虚弱诅咒", false, weakenTicks * dt, 10.0f));
        }

        // 6) Armor Shred (Faerie Fire / Voodoo / Chaos Aura)
        var shredTicks = Math.Max(unit.FaerieFireTicksRemaining, unit.VoodooArmorShredTicksRemaining);
        var hasShredAura = _chaosArmorShredByUnitId.TryGetValue(id, out var shredVal) && shredVal > 0.1;
        if (shredTicks > 0 || hasShredAura)
        {
            badges.Add(shredTicks > 0
                ? MakeTimedBadge(StatusBadgeKind.ArmorShred, "status_armor_shred", "破甲", false, shredTicks * dt, 12.0f)
                : new ActiveStatusBadge(StatusBadgeKind.ArmorShred, "status_armor_shred", "破甲光环", false, 0f, 1f));
        }

        // 7) Defensive Shields (Positive)
        if (unit.ShieldLevel >= 2)
        {
            badges.Add(new ActiveStatusBadge(StatusBadgeKind.ShieldRed, "status_shield_red", "强效红盾", true, 0f, 1f, unit.ShieldLevel));
        }
        else if (unit.ShieldLevel == 1)
        {
            badges.Add(new ActiveStatusBadge(StatusBadgeKind.ShieldBlue, "status_shield_blue", "能量蓝盾", true, 0f, 1f, 1));
        }

        if (unit.ManaShieldActive)
        {
            badges.Add(new ActiveStatusBadge(StatusBadgeKind.ManaShield, "status_mana_shield", "法力护盾", true, 0f, 1f));
        }

        // 8) Berserk / Bloodlust / Haste (Positive)
        var berserkTicks = unit.BerserkExpiresAtTick > Tick ? (int)(unit.BerserkExpiresAtTick - Tick) : 0;
        if (berserkTicks > 0)
        {
            badges.Add(MakeTimedBadge(StatusBadgeKind.Berserk, "status_berserk", "狂暴", true, berserkTicks * dt, 12.0f));
        }

        var hasteTicks = unit.HasteExpiresAt > Tick ? (int)(unit.HasteExpiresAt - Tick) : 0;
        if (_chaosBloodlusts.TryGetValue(id, out var lust) && lust.ExpiresAtTick > Tick)
        {
            hasteTicks = Math.Max(hasteTicks, (int)(lust.ExpiresAtTick - Tick));
        }

        var hasFallenHaste = _fallenHasteAttackBonuses.TryGetValue(id, out var fh) && fh > 0.01;
        if (hasteTicks > 0 || hasFallenHaste || unit.StimPackStacks > 0 || unit.MechAttackSpeedBonus > 0.01)
        {
            badges.Add(hasteTicks > 0
                ? MakeTimedBadge(StatusBadgeKind.Haste, "status_haste", "疾速强攻", true, hasteTicks * dt, 15.0f, Math.Max(1, unit.StimPackStacks))
                : new ActiveStatusBadge(StatusBadgeKind.Haste, "status_haste", "攻速增益", true, 0f, 1f, Math.Max(1, unit.StimPackStacks)));
        }

        // 9) Attack Buff (Inner Fire / Roar / Ranged Aura / Mech Damage)
        var atkBuffTicks = 0;
        if (_innerFireBuffs.TryGetValue(id, out var inner) && inner.ExpiresAtTick > Tick)
        {
            atkBuffTicks = Math.Max(atkBuffTicks, (int)(inner.ExpiresAtTick - Tick));
        }

        if (_chaosRoarBuffs.TryGetValue(id, out var roar) && roar.ExpiresAtTick > Tick)
        {
            atkBuffTicks = Math.Max(atkBuffTicks, (int)(roar.ExpiresAtTick - Tick));
        }

        var hasDmgAura = (_rangedDamageAuras.TryGetValue(id, out var rda) && rda > 0.01) || unit.MechDamageBonus > 0.1;
        if (atkBuffTicks > 0 || hasDmgAura)
        {
            badges.Add(atkBuffTicks > 0
                ? MakeTimedBadge(StatusBadgeKind.BuffAttack, "status_buff_atk", "攻击强化", true, atkBuffTicks * dt, 20.0f)
                : new ActiveStatusBadge(StatusBadgeKind.BuffAttack, "status_buff_atk", "强攻光环", true, 0f, 1f));
        }

        // 10) Armor Buff (Frost Armor / Scroll Armor / Armor Aura / Mech Armor)
        var armorBuffTicks = 0;
        if (_frostArmorBuffs.TryGetValue(id, out var frost) && frost.ExpiresAtTick > Tick)
        {
            armorBuffTicks = Math.Max(armorBuffTicks, (int)(frost.ExpiresAtTick - Tick));
        }

        if (_scrollArmorBuffs.TryGetValue(id, out var scroll) && scroll.ExpiresAtTick >= Tick)
        {
            armorBuffTicks = Math.Max(armorBuffTicks, (int)(scroll.ExpiresAtTick - Tick));
        }

        var hasArmorAura = GetBonusArmor(id) > 0.1 || unit.MechArmorBonus > 0.1;
        if (armorBuffTicks > 0 || hasArmorAura)
        {
            badges.Add(armorBuffTicks > 0
                ? MakeTimedBadge(StatusBadgeKind.BuffArmor, "status_buff_armor", "护甲强化", true, armorBuffTicks * dt, 20.0f)
                : new ActiveStatusBadge(StatusBadgeKind.BuffArmor, "status_buff_armor", "护甲光环", true, 0f, 1f));
        }

        // 11) Stealth / Phase Shift
        if (unit.IsStealthed || unit.PhaseShiftExpiresAtTick > Tick)
        {
            var remTicks = unit.PhaseShiftExpiresAtTick > Tick
                ? (int)(unit.PhaseShiftExpiresAtTick - Tick)
                : Math.Max(0, (int)(unit.StealthExpiresAtTick - Tick));
            badges.Add(remTicks > 0
                ? MakeTimedBadge(StatusBadgeKind.Stealth, "status_stealth", "隐身潜行", true, remTicks * dt, 10.0f)
                : new ActiveStatusBadge(StatusBadgeKind.Stealth, "status_stealth", "隐身潜行", true, 0f, 1f));
        }

        return badges;
    }

    private static ActiveStatusBadge MakeTimedBadge(
        StatusBadgeKind kind,
        string iconKey,
        string name,
        bool isPositive,
        float remainingSeconds,
        float referenceDurationSeconds,
        int stacks = 1)
    {
        var ratio = referenceDurationSeconds > 0.01f
            ? Math.Clamp(remainingSeconds / referenceDurationSeconds, 0.08f, 1f)
            : 1f;
        return new ActiveStatusBadge(kind, iconKey, name, isPositive, MathF.Max(0f, remainingSeconds), ratio, stacks);
    }
}
