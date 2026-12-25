using BastionDuel.Core.Rules;
namespace BastionDuel.Core.Data;

public static partial class GameDataLoader
{
    private static void EnsureThreeRaceUnitDefinitions(Dictionary<string, UnitDefinition> units)
    {
        EnsureChaosUnitDefinitions(units);
        EnsureUndeadUnitDefinitions(units);
        EnsureFallenUnitDefinitions(units);
    }

    private static AttackProfile SimpleWeapon(
        AttackType type,
        int dice,
        int sides,
        int plus,
        double cooldown,
        double range,
        string[] targets,
        string weaponKind = "normal",
        double fullArea = 0,
        int targetCount = 1,
        double damageLoss = 0) =>
        new(
            Type: type,
            Dice: dice,
            Sides: sides,
            Plus: plus,
            CooldownSeconds: cooldown,
            Range: range,
            Targets: targets,
            WeaponKind: weaponKind,
            MinRange: 0,
            SplashTargets: Array.Empty<string>(),
            FullDamageArea: fullArea,
            HalfDamageArea: 0,
            QuarterDamageArea: 0,
            HalfDamageFactor: 0,
            QuarterDamageFactor: 0,
            TargetCount: targetCount,
            DamageLoss: damageLoss,
            SpillDistance: 0,
            SpillRadius: 0);

    private static void EnsureChaosUnitDefinitions(Dictionary<string, UnitDefinition> units)
    {
        if (units.TryGetValue("n02F", out var template666))
        {
            var variantSpecs = new (string Id, ArmorType Armor)[]
            {
                ("n00M", ArmorType.Divine), ("n00R", ArmorType.Hero),
                ("n00Q", ArmorType.None), ("n00N", ArmorType.Small),
                ("n00O", ArmorType.Medium), ("n00P", ArmorType.Large),
            };
            foreach (var (id, armorType) in variantSpecs)
            {
                if (units.ContainsKey(id))
                {
                    continue;
                }

                units.Add(id, template666 with
                {
                    Id = id,
                    Name = "恶魔666",
                    Armor = 6,
                    ArmorType = armorType,
                    SpawnIntervalSeconds = 1.2,
                    IsSapper = false,
                    AbilityIds = new[] { "A0D7", "A0DC", "A0DD", "A0DE", "A0D9" },
                });
            }
        }

        var meleeTargets = new[] { "ground", "structure", "debris", "item", "ward" };
        if (!units.ContainsKey("n02V"))
        {
            units.Add("n02V", new UnitDefinition(
                Id: "n02V",
                Name: "变异体",
                Race: "混亂",
                MaxHp: 350,
                Armor: 3,
                ArmorType: ArmorType.Small,
                Attacks: new[] { SimpleWeapon(AttackType.Normal, 1, 6, 24, 1.1, 100, meleeTargets) },
                MoveSpeed: 270,
                SpawnIntervalSeconds: 1.1,
                BountyGold: 2,
                HpRegen: 1.0,
                IsFlying: false,
                TargetType: "ground",
                MoveType: "foot",
                AbilityIds: Array.Empty<string>(),
                Passives: Array.Empty<UnitPassiveDefinition>(),
                Abilities: UnitAbilityRules.Empty)
            {
                IsSapper = false,
                ManaMax = 150,
                ManaStart = 150,
                ManaRegenPerSecond = 1.0,
            });
        }

        if (!units.ContainsKey("n01S"))
        {
            units.Add("n01S", new UnitDefinition(
                Id: "n01S",
                Name: "噩梦",
                Race: "混亂",
                MaxHp: 400,
                Armor: 0,
                ArmorType: ArmorType.Divine,
                Attacks: new[] { SimpleWeapon(AttackType.Chaos, 1, 11, 39, 1.3, 100, meleeTargets) },
                MoveSpeed: 350,
                SpawnIntervalSeconds: 1.3,
                BountyGold: 3,
                HpRegen: 1.0,
                IsFlying: false,
                TargetType: "ground",
                MoveType: "foot",
                AbilityIds: Array.Empty<string>(),
                Passives: Array.Empty<UnitPassiveDefinition>(),
                Abilities: UnitAbilityRules.Empty)
            {
                IsSapper = false,
            });
        }
    }

    private static void EnsureFallenUnitDefinitions(Dictionary<string, UnitDefinition> units)
    {
        if (!units.ContainsKey("n01C"))
        {
            var tentacleTargets = new[] { "ground", "structure", "item", "debris", "ward" };
            units.Add("n01C", new UnitDefinition(
                Id: "n01C",
                Name: "深渊的触手",
                Race: "墮落",
                MaxHp: 225,
                Armor: 0,
                ArmorType: ArmorType.None,
                Attacks: new[] { SimpleWeapon(AttackType.Hero, 1, 14, 18, 1.0, 120, tentacleTargets) },
                MoveSpeed: 0,
                SpawnIntervalSeconds: 1.0,
                BountyGold: 1,
                HpRegen: 0.25,
                IsFlying: false,
                TargetType: "ground",
                MoveType: "foot",
                AbilityIds: new[] { "A08H", "A07G" },
                Passives: new[]
                {
                    new UnitPassiveDefinition("A050", "AOcr", new[] { "air", "ground", "enemies" }, 20, 2, 0, 0),
                },
                Abilities: UnitAbilityRules.Empty with
                {
                    Passives = new[]
                    {
                        new UnitPassiveDefinition("A050", "AOcr", new[] { "air", "ground", "enemies" }, 20, 2, 0, 0),
                    },
                })
            {
                IsSapper = false,
            });
        }
    }

    private static void EnsureUndeadUnitDefinitions(Dictionary<string, UnitDefinition> units)
    {
        var groundTargets = new[] { "ground", "structure", "debris", "item", "ward" };
        var airTargets = new[] { "ground", "structure", "debris", "air", "item", "ward" };
        var critTargets = new[] { "air", "ground" };

        void AddSkeleton(
            string id,
            string name,
            int hp,
            int armor,
            ArmorType armorType,
            AttackProfile attack,
            double regen,
            int bounty,
            IReadOnlyList<UnitPassiveDefinition>? passives = null,
            IReadOnlyList<EvasionRule>? evasions = null,
            ProductionUnitAbilities? productionAbilities = null,
            string[]? abilityIds = null)
        {
            if (units.ContainsKey(id))
            {
                return;
            }

            var passiveList = passives ?? Array.Empty<UnitPassiveDefinition>();
            var baseAbilities = UnitAbilityRules.Empty with { Passives = passiveList };
            if (evasions is not null)
            {
                baseAbilities = baseAbilities with { Evasions = evasions };
            }

            units.Add(id, new UnitDefinition(
                Id: id,
                Name: name,
                Race: "不死",
                MaxHp: hp,
                Armor: armor,
                ArmorType: armorType,
                Attacks: new[] { attack },
                MoveSpeed: 270,
                SpawnIntervalSeconds: 1.0,
                BountyGold: bounty,
                HpRegen: regen,
                IsFlying: false,
                TargetType: "ground",
                MoveType: "foot",
                AbilityIds: abilityIds ?? Array.Empty<string>(),
                Passives: passiveList,
                Abilities: baseAbilities)
            {
                IsSapper = true,
                IsUndead = true,
                IsHero = false,
                IsMechanical = false,
                ProductionAbilities = productionAbilities ?? ProductionUnitAbilities.None,
            });
        }

        AddSkeleton("u002", "骨骼战士", 275, 5, ArmorType.Small,
            SimpleWeapon(AttackType.Normal, 1, 2, 25, 1.2, 90, groundTargets), 1.0, 2);
        AddSkeleton("n00D", "骨骼射手", 250, 3, ArmorType.Small,
            SimpleWeapon(AttackType.Pierce, 1, 3, 24, 1.2, 350, airTargets, "missile"), 1.0, 2);
        AddSkeleton("u00A", "骷髅魔法师", 240, 2, ArmorType.Small,
            SimpleWeapon(AttackType.Magic, 1, 2, 25, 1.2, 400, airTargets, "missile"), 1.0, 2);

        var n00cCrit = new[] { new UnitPassiveDefinition("A00D", "AOcr", critTargets, 10, 2, 0, 0) };
        AddSkeleton("n00C", "骷髅英雄", 375, 7, ArmorType.Small,
            SimpleWeapon(AttackType.Chaos, 1, 2, 30, 0.75, 100, groundTargets), 2.0, 4,
            passives: n00cCrit, abilityIds: new[] { "A00D" });

        AddSkeleton("u00B", "大骷髅战士", 550, 6, ArmorType.Small,
            SimpleWeapon(AttackType.Normal, 1, 2, 44, 1.1, 90, groundTargets), 1.5, 5,
            passives: new[] { new UnitPassiveDefinition("A01A", "AHbh", new[] { "ground" }, 20, 1, 25, 2) },
            productionAbilities: ProductionUnitAbilities.None with { Cleave = new CleaveRule("A065", 175, 0.25) });

        AddSkeleton("n01L", "大骷髅射手", 475, 4, ArmorType.Small,
            SimpleWeapon(AttackType.Pierce, 1, 1, 49, 1.1, 350, airTargets, "missile"), 1.5, 5,
            passives: new[] { new UnitPassiveDefinition("A00D", "AOcr", critTargets, 10, 2, 0, 0) },
            evasions: new[] { new EvasionRule("A03P", "AEev", 0.25, Array.Empty<string>()) },
            abilityIds: new[] { "A03P", "A00D" });

        AddSkeleton("u003", "高等骷髅法师", 450, 3, ArmorType.Small,
            SimpleWeapon(AttackType.Magic, 1, 2, 49, 1.1, 400, airTargets, "mbounce", fullArea: 450, targetCount: 3, damageLoss: 0.25),
            1.5, 5);

        AddSkeleton("n01M", "骷髅将军", 750, 8, ArmorType.Small,
            SimpleWeapon(AttackType.Hero, 1, 6, 49, 0.65, 100, groundTargets), 3.5, 8,
            passives: new[] { new UnitPassiveDefinition("A066", "AOcr", critTargets, 20, 2, 0, 0) },
            productionAbilities: ProductionUnitAbilities.None with
            {
                RangedDamageAura = new RangedDamageAuraRule("A019", 900, 0.2) { AffectsMelee = true, AffectsRanged = true },
            });

        if (!units.ContainsKey("h01V"))
        {
            var vampTargets = new[] { "debris", "ground", "item", "structure", "ward" };
            units.Add("h01V", new UnitDefinition(
                Id: "h01V",
                Name: "小吸血鬼",
                Race: "不死",
                MaxHp: 200,
                Armor: 4,
                ArmorType: ArmorType.Large,
                Attacks: new[] { SimpleWeapon(AttackType.Pierce, 1, 13, 14, 1.35, 70, vampTargets) },
                MoveSpeed: 270,
                SpawnIntervalSeconds: 1.0,
                BountyGold: 1,
                HpRegen: 1.0,
                IsFlying: false,
                TargetType: "ground",
                MoveType: "foot",
                AbilityIds: Array.Empty<string>(),
                Passives: Array.Empty<UnitPassiveDefinition>(),
                Abilities: UnitAbilityRules.Empty)
            {
                IsSapper = true,
                IsUndead = true,
                IsHero = false,
                IsMechanical = false,
            });
        }
    }

    private static void ApplyThreeRaceUnitBindings(
        SliceConfig slice,
        string abilitiesPath,
        Dictionary<string, UnitDefinition> units)
    {
        ApplyUndeadUnitPoisonBindings(slice, abilitiesPath, units);
        SyncChaosVariantProductionAbilities(slice, units);
    }

    private static void ApplyUndeadUnitPoisonBindings(
        SliceConfig slice,
        string abilitiesPath,
        Dictionary<string, UnitDefinition> units)
    {
        if (slice.ProductionRules?.UndeadRules is not { } undeadRules)
        {
            return;
        }

        foreach (var binding in undeadRules.PoisonBindings)
        {
            if (!units.TryGetValue(binding.UnitId, out var unit))
            {
                throw new InvalidDataException($"Undead poison unit '{binding.UnitId}' is not registered.");
            }

            var poison = AbilityRulesLoader.LoadPoisonAttackRule(
                abilitiesPath, binding.AbilityId, binding.Level);
            units[binding.UnitId] = unit with
            {
                Abilities = unit.Abilities with { PoisonAttack = poison },
            };
        }
    }

    private static void SyncChaosVariantProductionAbilities(
        SliceConfig slice,
        Dictionary<string, UnitDefinition> units)
    {
        if (slice.ProductionRules?.ChaosRules is null || !units.TryGetValue("n02F", out var base666))
        {
            return;
        }

        foreach (var variantId in new[] { "n00M", "n00R", "n00Q", "n00N", "n00O", "n00P" })
        {
            if (units.TryGetValue(variantId, out var variant))
            {
                units[variantId] = variant with { ProductionAbilities = base666.ProductionAbilities };
            }
        }
    }
}
