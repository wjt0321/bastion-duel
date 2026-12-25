using System.Collections.ObjectModel;

namespace BastionDuel.Core.Data;

public static partial class GameDataLoader
{
    private static ChaosRules? ReadChaosRules(ChaosRulesDto? dto, string path)
    {
        if (dto is null)
        {
            return null;
        }

        if (dto.Immolations is null || dto.Curses is null || dto.CaptureOrb is null ||
            dto.Ensnare is null || dto.Parasite is null || dto.ShadowStrike is null ||
            dto.EnemyArmorAuras is null || dto.UnholyAuras is null || dto.EnemySlowAuras is null ||
            dto.SlowAutocasts is null || dto.Bloodlust is null || dto.SupremeRoar is null ||
            dto.SpawnReplacements is null || dto.NightmareObelisk is null ||
            dto.Volcano is null || dto.DestructionTower is null)
        {
            throw new InvalidDataException($"Production chaos_rules is incomplete in {path}.");
        }

        var immolations = dto.Immolations.Select(item => new ChaosImmolationRule(
            RequireText(item.AbilityId, "chaos_rules.immolations.ability_id", path),
            RequiredNumber(item.Dps, "chaos_rules.immolations.dps", path, 0, exclusiveMin: true),
            RequiredNumber(item.Radius, "chaos_rules.immolations.radius", path, 0, exclusiveMin: true),
            ReadStringList(item.Targets),
            ReadStringList(item.UnitIds))).ToArray();

        var curses = dto.Curses.Select(item => new ChaosCurseRule(
            RequireText(item.AbilityId, "chaos_rules.curses.ability_id", path),
            RequiredNumber(item.MissChance, "chaos_rules.curses.miss_chance", path, 0, exclusiveMin: true),
            RequiredNumber(item.CooldownSeconds, "chaos_rules.curses.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(item.ManaCost, "chaos_rules.curses.mana_cost", path, 0),
            RequiredNumber(item.Range, "chaos_rules.curses.range", path, 0, exclusiveMin: true),
            RequiredNumber(item.DurationSeconds, "chaos_rules.curses.duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(item.HeroDurationSeconds, "chaos_rules.curses.hero_duration_seconds", path, 0, exclusiveMin: true))).ToArray();

        var orbDto = dto.CaptureOrb;
        var captureOrb = new ChaosCaptureOrbRule(
            RequireText(orbDto.AbilityId, "chaos_rules.capture_orb.ability_id", path),
            RequireText(orbDto.TriggeredAbilityId, "chaos_rules.capture_orb.triggered_ability_id", path),
            RequiredNumber(orbDto.ChancePercent, "chaos_rules.capture_orb.chance_percent", path, 0, exclusiveMin: true),
            RequiredNumber(orbDto.CooldownSeconds, "chaos_rules.capture_orb.cooldown_seconds", path, 0, exclusiveMin: true),
            orbDto.MaxNeutralLevel ?? throw new InvalidDataException($"Production chaos_rules.capture_orb.max_neutral_level missing in {path}."),
            orbDto.ExcludeHeroFlag ?? true,
            ReadStringList(orbDto.ExcludeAbilityIds),
            orbDto.RespectUnitCap ?? true);

        var ensnareDto = dto.Ensnare;
        var ensnare = new ChaosEnsnareRule(
            RequireText(ensnareDto.AbilityId, "chaos_rules.ensnare.ability_id", path),
            RequireText(ensnareDto.TriggeredAbilityId, "chaos_rules.ensnare.triggered_ability_id", path),
            RequiredNumber(ensnareDto.CooldownSeconds, "chaos_rules.ensnare.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(ensnareDto.Range, "chaos_rules.ensnare.range", path, 0, exclusiveMin: true),
            RequiredNumber(ensnareDto.DurationSeconds, "chaos_rules.ensnare.duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(ensnareDto.HeroDurationSeconds, "chaos_rules.ensnare.hero_duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(ensnareDto.ManaCost, "chaos_rules.ensnare.mana_cost", path, 0),
            ReadStringList(ensnareDto.Targets));

        var parasiteDto = dto.Parasite;
        var parasite = new ChaosParasiteRule(
            RequireText(parasiteDto.AbilityId, "chaos_rules.parasite.ability_id", path),
            RequireText(parasiteDto.SummonUnitId, "chaos_rules.parasite.summon_unit_id", path),
            RequiredInt(parasiteDto.SummonCount, "chaos_rules.parasite.summon_count", path, 1),
            RequiredNumber(parasiteDto.CooldownSeconds, "chaos_rules.parasite.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(parasiteDto.ManaCost, "chaos_rules.parasite.mana_cost", path, 0),
            RequiredNumber(parasiteDto.Range, "chaos_rules.parasite.range", path, 0, exclusiveMin: true),
            RequiredNumber(parasiteDto.DurationSeconds, "chaos_rules.parasite.duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(parasiteDto.HeroDurationSeconds, "chaos_rules.parasite.hero_duration_seconds", path, 0, exclusiveMin: true));

        var shadowDto = dto.ShadowStrike;
        var shadowStrike = new ChaosShadowStrikeRule(
            RequireText(shadowDto.AbilityId, "chaos_rules.shadow_strike.ability_id", path),
            RequireText(shadowDto.TriggeredAbilityId, "chaos_rules.shadow_strike.triggered_ability_id", path),
            RequiredNumber(shadowDto.ChancePercent, "chaos_rules.shadow_strike.chance_percent", path, 0, exclusiveMin: true),
            RequiredNumber(shadowDto.CooldownSeconds, "chaos_rules.shadow_strike.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(shadowDto.Range, "chaos_rules.shadow_strike.range", path, 0, exclusiveMin: true),
            RequiredNumber(shadowDto.InstantDamage, "chaos_rules.shadow_strike.instant_damage", path, 0, exclusiveMin: true),
            RequiredNumber(shadowDto.TickDamage, "chaos_rules.shadow_strike.tick_damage", path, 0, exclusiveMin: true),
            RequiredNumber(shadowDto.TickIntervalSeconds, "chaos_rules.shadow_strike.tick_interval_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(shadowDto.DurationSeconds, "chaos_rules.shadow_strike.duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(shadowDto.HeroDurationSeconds, "chaos_rules.shadow_strike.hero_duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(shadowDto.MoveSpeedFactor, "chaos_rules.shadow_strike.move_speed_factor", path, 0, exclusiveMin: true),
            RequiredNumber(shadowDto.AttackSpeedFactor, "chaos_rules.shadow_strike.attack_speed_factor", path, 0, exclusiveMin: true),
            RequiredNumber(shadowDto.SlowDurationSeconds, "chaos_rules.shadow_strike.slow_duration_seconds", path, 0, exclusiveMin: true));

        var enemyArmorAuras = dto.EnemyArmorAuras.Select(item => new ChaosEnemyArmorAuraRule(
            RequireText(item.AbilityId, "chaos_rules.enemy_armor_auras.ability_id", path),
            RequiredNumber(item.Radius, "chaos_rules.enemy_armor_auras.radius", path, 0, exclusiveMin: true),
            item.ArmorDelta ?? throw new InvalidDataException($"Production chaos_rules.enemy_armor_auras.armor_delta missing in {path}."))).ToArray();

        var unholyAuras = dto.UnholyAuras.Select(item => new ChaosUnholyAuraRule(
            RequireText(item.AbilityId, "chaos_rules.unholy_auras.ability_id", path),
            RequiredNumber(item.Radius, "chaos_rules.unholy_auras.radius", path, 0, exclusiveMin: true),
            item.MoveSpeedBonus ?? 0.0,
            item.HpRegenPerSecond ?? 0.0,
            item.IncludeFlying ?? false)).ToArray();

        var enemySlowAuras = dto.EnemySlowAuras.Select(item => new ChaosEnemySlowAuraRule(
            RequireText(item.AbilityId, "chaos_rules.enemy_slow_auras.ability_id", path),
            RequiredNumber(item.Radius, "chaos_rules.enemy_slow_auras.radius", path, 0, exclusiveMin: true),
            RequiredNumber(item.MoveSpeedFactor, "chaos_rules.enemy_slow_auras.move_speed_factor", path, 0, exclusiveMin: true),
            RequiredNumber(item.AttackSpeedFactor, "chaos_rules.enemy_slow_auras.attack_speed_factor", path, 0, exclusiveMin: true))).ToArray();

        var slowAutocasts = dto.SlowAutocasts.Select(item => new ChaosSlowAutocastRule(
            RequireText(item.AbilityId, "chaos_rules.slow_autocasts.ability_id", path),
            RequireText(item.OwnerUnitId, "chaos_rules.slow_autocasts.owner_unit_id", path),
            RequiredNumber(item.CooldownSeconds, "chaos_rules.slow_autocasts.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(item.ManaCost, "chaos_rules.slow_autocasts.mana_cost", path, 0),
            RequiredNumber(item.Range, "chaos_rules.slow_autocasts.range", path, 0, exclusiveMin: true),
            RequiredNumber(item.DurationSeconds, "chaos_rules.slow_autocasts.duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(item.HeroDurationSeconds, "chaos_rules.slow_autocasts.hero_duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(item.MoveSpeedFactor, "chaos_rules.slow_autocasts.move_speed_factor", path, 0, exclusiveMin: true),
            RequiredNumber(item.AttackSpeedFactor, "chaos_rules.slow_autocasts.attack_speed_factor", path, 0, exclusiveMin: true),
            ReadStringList(item.Targets))).ToArray();

        var bloodlustDto = dto.Bloodlust;
        var bloodlust = new ChaosBloodlustRule(
            RequireText(bloodlustDto.AbilityId, "chaos_rules.bloodlust.ability_id", path),
            RequiredNumber(bloodlustDto.CooldownSeconds, "chaos_rules.bloodlust.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(bloodlustDto.ManaCost, "chaos_rules.bloodlust.mana_cost", path, 0),
            RequiredNumber(bloodlustDto.Range, "chaos_rules.bloodlust.range", path, 0, exclusiveMin: true),
            RequiredNumber(bloodlustDto.DurationSeconds, "chaos_rules.bloodlust.duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(bloodlustDto.HeroDurationSeconds, "chaos_rules.bloodlust.hero_duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(bloodlustDto.AttackSpeedBonus, "chaos_rules.bloodlust.attack_speed_bonus", path, 0, exclusiveMin: true),
            bloodlustDto.MoveSpeedBonus ?? 0.0);

        var roarDto = dto.SupremeRoar;
        var supremeRoar = new ChaosSupremeRoarRule(
            RequireText(roarDto.AbilityId, "chaos_rules.supreme_roar.ability_id", path),
            RequireText(roarDto.TriggeredAbilityId, "chaos_rules.supreme_roar.triggered_ability_id", path),
            RequiredNumber(roarDto.CooldownSeconds, "chaos_rules.supreme_roar.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(roarDto.ManaCost, "chaos_rules.supreme_roar.mana_cost", path, 0),
            RequiredNumber(roarDto.TriggerRange, "chaos_rules.supreme_roar.trigger_range", path, 0, exclusiveMin: true),
            RequiredNumber(roarDto.Radius, "chaos_rules.supreme_roar.radius", path, 0, exclusiveMin: true),
            RequiredNumber(roarDto.DurationSeconds, "chaos_rules.supreme_roar.duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(roarDto.WeaponDamageBonus, "chaos_rules.supreme_roar.weapon_damage_bonus", path, 0),
            RequiredNumber(roarDto.ArmorBonus, "chaos_rules.supreme_roar.armor_bonus", path, 0));

        var spawnReplacements = new Dictionary<string, IReadOnlyList<ChaosSpawnReplacementOption>>(StringComparer.Ordinal);
        foreach (var (buildingId, options) in dto.SpawnReplacements)
        {
            spawnReplacements[buildingId] = options.Select(option => new ChaosSpawnReplacementOption(
                RequireText(option.UnitId, "chaos_rules.spawn_replacements.unit_id", path),
                RequiredNumber(option.ProbabilityPercent, "chaos_rules.spawn_replacements.probability_percent", path, 0, exclusiveMin: true))).ToArray();
        }

        var obeliskDto = dto.NightmareObelisk;
        var nightmareObelisk = new ChaosNightmareObeliskRule(
            RequireText(obeliskDto.BuildingId, "chaos_rules.nightmare_obelisk.building_id", path),
            RequireText(obeliskDto.AbilityId, "chaos_rules.nightmare_obelisk.ability_id", path),
            RequiredNumber(obeliskDto.CooldownSeconds, "chaos_rules.nightmare_obelisk.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(obeliskDto.ManaCost, "chaos_rules.nightmare_obelisk.mana_cost", path, 0),
            RequiredNumber(obeliskDto.DurationSeconds, "chaos_rules.nightmare_obelisk.duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(obeliskDto.Dps, "chaos_rules.nightmare_obelisk.dps", path, 0, exclusiveMin: true),
            RequireText(obeliskDto.SummonUnitId, "chaos_rules.nightmare_obelisk.summon_unit_id", path),
            RequiredInt(obeliskDto.SummonCount, "chaos_rules.nightmare_obelisk.summon_count", path, 1));

        var volcanoDto = dto.Volcano;
        var volcano = new ChaosVolcanoRule(
            RequireText(volcanoDto.BuildingId, "chaos_rules.volcano.building_id", path),
            RequireText(volcanoDto.AbilityId, "chaos_rules.volcano.ability_id", path),
            RequireText(volcanoDto.TriggeredAbilityId, "chaos_rules.volcano.triggered_ability_id", path),
            RequiredNumber(volcanoDto.CooldownSeconds, "chaos_rules.volcano.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(volcanoDto.Radius, "chaos_rules.volcano.radius", path, 0, exclusiveMin: true),
            RequiredNumber(volcanoDto.Dps, "chaos_rules.volcano.dps", path, 0, exclusiveMin: true),
            RequiredNumber(volcanoDto.DurationSeconds, "chaos_rules.volcano.duration_seconds", path, 0, exclusiveMin: true),
            RequiredInt(volcanoDto.MaxUnitTargets, "chaos_rules.volcano.max_unit_targets", path, 1),
            RequiredNumber(volcanoDto.BuildingDamageFactor, "chaos_rules.volcano.building_damage_factor", path, 0));

        var towerDto = dto.DestructionTower;
        var destructionTower = new ChaosDestructionTowerRule(
            RequireText(towerDto.BuildingId, "chaos_rules.destruction_tower.building_id", path),
            RequireText(towerDto.AbilityId, "chaos_rules.destruction_tower.ability_id", path),
            RequiredNumber(towerDto.CooldownSeconds, "chaos_rules.destruction_tower.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(towerDto.ManaCost, "chaos_rules.destruction_tower.mana_cost", path, 0),
            RequiredInt(towerDto.MaxRandomDraws, "chaos_rules.destruction_tower.max_random_draws", path, 1),
            towerDto.ExcludeLegendary ?? true,
            ReadStringList(towerDto.ExcludeAbilityIds),
            towerDto.GrantBounty ?? false);

        return new ChaosRules(
            immolations,
            curses,
            captureOrb,
            ensnare,
            parasite,
            shadowStrike,
            enemyArmorAuras,
            unholyAuras,
            enemySlowAuras,
            slowAutocasts,
            bloodlust,
            supremeRoar,
            new ReadOnlyDictionary<string, IReadOnlyList<ChaosSpawnReplacementOption>>(spawnReplacements),
            nightmareObelisk,
            volcano,
            destructionTower,
            ReadStringList(dto.IgnoredVisualAbilities));
    }

    private static FallenRules? ReadFallenRules(FallenRulesDto? dto, string path)
    {
        if (dto is null)
        {
            return null;
        }

        if (dto.CrippleStrikes is null || dto.OrbSplashes is null || dto.SpellSteals is null ||
            dto.EnemyArmorAuras is null || dto.WellOfPain is null || dto.ForgottenOne is null ||
            dto.EyeOfCorruption is null)
        {
            throw new InvalidDataException($"Production fallen_rules is incomplete in {path}.");
        }

        var crippleStrikes = dto.CrippleStrikes.Select(item => new FallenCrippleStrikeRule(
            RequireText(item.UnitId, "fallen_rules.cripple_strikes.unit_id", path),
            RequireText(item.AbilityId, "fallen_rules.cripple_strikes.ability_id", path),
            RequireText(item.TriggeredAbilityId, "fallen_rules.cripple_strikes.triggered_ability_id", path),
            RequiredNumber(item.DamageReduction, "fallen_rules.cripple_strikes.damage_reduction", path, 0, exclusiveMin: true),
            RequiredNumber(item.DurationSeconds, "fallen_rules.cripple_strikes.duration_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(item.HeroDurationSeconds, "fallen_rules.cripple_strikes.hero_duration_seconds", path, 0, exclusiveMin: true),
            item.ChancePercent ?? 100.0)).ToArray();

        FallenIncinerateRule? incinerate = dto.Incinerate is null ? null : new FallenIncinerateRule(
            RequireText(dto.Incinerate.UnitId, "fallen_rules.incinerate.unit_id", path),
            RequireText(dto.Incinerate.AbilityId, "fallen_rules.incinerate.ability_id", path),
            RequiredNumber(dto.Incinerate.StackDamage, "fallen_rules.incinerate.stack_damage", path, 0, exclusiveMin: true),
            RequiredNumber(dto.Incinerate.InnerDamage, "fallen_rules.incinerate.inner_damage", path, 0, exclusiveMin: true),
            RequiredNumber(dto.Incinerate.InnerRadius, "fallen_rules.incinerate.inner_radius", path, 0, exclusiveMin: true),
            RequiredNumber(dto.Incinerate.OuterDamage, "fallen_rules.incinerate.outer_damage", path, 0, exclusiveMin: true),
            RequiredNumber(dto.Incinerate.OuterRadius, "fallen_rules.incinerate.outer_radius", path, 0, exclusiveMin: true),
            RequiredNumber(dto.Incinerate.StackDurationSeconds, "fallen_rules.incinerate.stack_duration_seconds", path, 0, exclusiveMin: true),
            dto.Incinerate.DataF ?? 0.0,
            dto.Incinerate.BuffId ?? string.Empty);

        var orbSplashes = dto.OrbSplashes.Select(item => new FallenOrbSplashRule(
            RequireText(item.UnitId, "fallen_rules.orb_splashes.unit_id", path),
            RequireText(item.AbilityId, "fallen_rules.orb_splashes.ability_id", path),
            RequiredNumber(item.BonusDamage, "fallen_rules.orb_splashes.bonus_damage", path, 0, exclusiveMin: true),
            RequiredNumber(item.HalfFactor, "fallen_rules.orb_splashes.half_factor", path, 0, exclusiveMin: true),
            RequiredNumber(item.QuarterFactor, "fallen_rules.orb_splashes.quarter_factor", path, 0, exclusiveMin: true),
            RequiredNumber(item.FullRadius, "fallen_rules.orb_splashes.full_radius", path, 0, exclusiveMin: true),
            RequiredNumber(item.HalfRadius, "fallen_rules.orb_splashes.half_radius", path, 0, exclusiveMin: true),
            RequiredNumber(item.OuterRadius, "fallen_rules.orb_splashes.outer_radius", path, 0, exclusiveMin: true),
            RequiredNumber(item.ManaCost, "fallen_rules.orb_splashes.mana_cost", path, 0))).ToArray();

        var spellSteals = dto.SpellSteals.Select(item => new FallenSpellStealRule(
            RequireText(item.UnitId, "fallen_rules.spell_steals.unit_id", path),
            RequireText(item.AbilityId, "fallen_rules.spell_steals.ability_id", path),
            RequiredNumber(item.CooldownSeconds, "fallen_rules.spell_steals.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(item.ManaCost, "fallen_rules.spell_steals.mana_cost", path, 0),
            RequiredNumber(item.Range, "fallen_rules.spell_steals.range", path, 0, exclusiveMin: true),
            RequiredNumber(item.Radius, "fallen_rules.spell_steals.radius", path, 0, exclusiveMin: true),
            RequiredInt(item.MaxEffects, "fallen_rules.spell_steals.max_effects", path, 1))).ToArray();

        FallenHasteAuraRule? hasteAura = dto.HasteAura is null ? null : new FallenHasteAuraRule(
            RequireText(dto.HasteAura.UnitId, "fallen_rules.haste_aura.unit_id", path),
            RequireText(dto.HasteAura.AbilityId, "fallen_rules.haste_aura.ability_id", path),
            RequiredNumber(dto.HasteAura.Radius, "fallen_rules.haste_aura.radius", path, 0, exclusiveMin: true),
            RequiredNumber(dto.HasteAura.AttackSpeedBonus, "fallen_rules.haste_aura.attack_speed_bonus", path, 0, exclusiveMin: true),
            dto.HasteAura.MoveSpeedBonus ?? 0.0);

        var enemyArmorAuras = dto.EnemyArmorAuras.Select(item => new FallenEnemyArmorAuraRule(
            RequireText(item.UnitId, "fallen_rules.enemy_armor_auras.unit_id", path),
            RequireText(item.AbilityId, "fallen_rules.enemy_armor_auras.ability_id", path),
            RequiredNumber(item.Radius, "fallen_rules.enemy_armor_auras.radius", path, 0, exclusiveMin: true),
            RequiredNumber(item.ArmorReduction, "fallen_rules.enemy_armor_auras.armor_reduction", path, 0, exclusiveMin: true))).ToArray();

        FallenImpaleRule? impale = dto.Impale is null ? null : new FallenImpaleRule(
            RequireText(dto.Impale.UnitId, "fallen_rules.impale.unit_id", path),
            RequireText(dto.Impale.AbilityId, "fallen_rules.impale.ability_id", path),
            RequireText(dto.Impale.TriggeredAbilityId, "fallen_rules.impale.ability_id", path),
            RequiredNumber(dto.Impale.CooldownSeconds, "fallen_rules.impale.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(dto.Impale.ManaCost, "fallen_rules.impale.mana_cost", path, 0),
            RequiredNumber(dto.Impale.Range, "fallen_rules.impale.range", path, 0, exclusiveMin: true),
            RequiredNumber(dto.Impale.Damage, "fallen_rules.impale.damage", path, 0, exclusiveMin: true),
            RequiredNumber(dto.Impale.StunSeconds, "fallen_rules.impale.stun_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(dto.Impale.HeroStunSeconds, "fallen_rules.impale.hero_stun_seconds", path, 0, exclusiveMin: true),
            dto.Impale.LineTravelLength ?? 800.0,
            dto.Impale.LineRadius ?? 200.0,
            dto.Impale.SpokeDistance ?? 100.0,
            (dto.Impale.AngleOffsetsDegrees ?? new List<double> { 10, 0, -10, -20 }).AsReadOnly());

        var wellDto = dto.WellOfPain;
        var well = new FallenWellOfPainRule(
            RequireText(wellDto.BuildingId, "fallen_rules.well_of_pain.building_id", path),
            RequireText(wellDto.AbilityId, "fallen_rules.well_of_pain.ability_id", path),
            RequiredNumber(wellDto.CooldownSeconds, "fallen_rules.well_of_pain.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(wellDto.InitialCooldownSeconds, "fallen_rules.well_of_pain.initial_cooldown_seconds", path, 0),
            RequiredNumber(wellDto.Damage, "fallen_rules.well_of_pain.damage", path, 0, exclusiveMin: true),
            wellDto.HonorImmunityMarker ?? true);

        var forgottenDto = dto.ForgottenOne;
        var forgottenOne = new FallenForgottenOneRule(
            RequireText(forgottenDto.BuildingId, "fallen_rules.forgotten_one.building_id", path),
            RequireText(forgottenDto.AbilityId, "fallen_rules.forgotten_one.ability_id", path),
            RequiredNumber(forgottenDto.CooldownSeconds, "fallen_rules.forgotten_one.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(forgottenDto.InitialCooldownSeconds, "fallen_rules.forgotten_one.initial_cooldown_seconds", path, 0),
            RequireText(forgottenDto.TentacleUnitId, "fallen_rules.forgotten_one.tentacle_unit_id", path),
            RequiredInt(forgottenDto.TentacleCount, "fallen_rules.forgotten_one.tentacle_count", path, 1),
            RequiredNumber(forgottenDto.RingRadius, "fallen_rules.forgotten_one.ring_radius", path, 0, exclusiveMin: true),
            RequiredNumber(forgottenDto.LifetimeSeconds, "fallen_rules.forgotten_one.lifetime_seconds", path, 0, exclusiveMin: true),
            forgottenDto.GroundTargetOnly ?? true,
            forgottenDto.HonorImmunityMarkerForCenter ?? false);

        var eyeDto = dto.EyeOfCorruption;
        var eye = new FallenEyeOfCorruptionRule(
            RequireText(eyeDto.BuildingId, "fallen_rules.eye_of_corruption.building_id", path),
            RequireText(eyeDto.AbilityId, "fallen_rules.eye_of_corruption.ability_id", path),
            eyeDto.AuraAbilityId ?? "A04S",
            RequiredNumber(eyeDto.CooldownSeconds, "fallen_rules.eye_of_corruption.cooldown_seconds", path, 0, exclusiveMin: true),
            RequiredNumber(eyeDto.InitialCooldownSeconds, "fallen_rules.eye_of_corruption.initial_cooldown_seconds", path, 0),
            RequiredNumber(eyeDto.ArmorReduction, "fallen_rules.eye_of_corruption.armor_reduction", path, 0, exclusiveMin: true),
            RequiredNumber(eyeDto.DurationSeconds, "fallen_rules.eye_of_corruption.duration_seconds", path, 0, exclusiveMin: true),
            eyeDto.Radius ?? 99999.0,
            eyeDto.NonStacking ?? true);

        return new FallenRules(
            crippleStrikes,
            incinerate,
            orbSplashes,
            spellSteals,
            hasteAura,
            enemyArmorAuras,
            impale,
            well,
            forgottenOne,
            eye);
    }

    private static UndeadRules? ReadUndeadRules(UndeadRulesDto? dto, string path)
    {
        if (dto is null)
        {
            return null;
        }

        if (dto.RaiseDead?.Tiers is null || dto.SkullTemple is null || dto.DeathPit is null ||
            dto.DecayCity is null || dto.VampiricAura is null || dto.CorruptionAura?.Auras is null ||
            dto.SlowCast is null || dto.VampireConversion is null || dto.LichKingProc is null ||
            dto.BloodCurses is null || dto.PoisonBindings is null)
        {
            throw new InvalidDataException($"Production undead_rules is incomplete in {path}.");
        }

        var rd = dto.RaiseDead;
        var raiseDead = new UndeadRaiseDeadRule(
            rd.PermanentSummons ?? true,
            rd.ConsumeCorpse ?? true,
            rd.RespectMaxAliveUnits ?? true,
            rd.Tiers.Select(tier => new UndeadRaiseDeadTierRule(
                RequireText(tier.AbilityId, "undead_rules.raise_dead.ability_id", path),
                RequireText(tier.CasterUnitId, "undead_rules.raise_dead.caster_unit_id", path),
                RequiredNumber(tier.CooldownSeconds, "undead_rules.raise_dead.cooldown_seconds", path, 0, exclusiveMin: true),
                RequiredNumber(tier.ManaCost, "undead_rules.raise_dead.mana_cost", path, 0),
                RequiredNumber(tier.CastRange, "undead_rules.raise_dead.cast_range", path, 0, exclusiveMin: true),
                RequiredNumber(tier.CorpseSearchRadius, "undead_rules.raise_dead.corpse_search_radius", path, 0, exclusiveMin: true),
                RequiredInt(tier.SkeletonCount, "undead_rules.raise_dead.skeleton_count", path, 1),
                RequiredInt(tier.CorpsesPerSkeleton, "undead_rules.raise_dead.corpses_per_skeleton", path, 1),
                new ReadOnlyDictionary<string, double>(new Dictionary<string, double>(tier.PoolWeights ?? new Dictionary<string, double>(), StringComparer.Ordinal)),
                tier.BonusAttackDamage ?? 0,
                tier.BonusArmor ?? 0)).ToArray());

        var st = dto.SkullTemple;
        var skullTemple = new UndeadSkullTempleRule(
            RequireText(st.BuildingId, "undead_rules.skull_temple.building_id", path),
            RequireText(st.AbilityId, "undead_rules.skull_temple.ability_id", path),
            RequiredNumber(st.CooldownSeconds, "undead_rules.skull_temple.cooldown_seconds", path, 0, exclusiveMin: true),
            st.InitialDelaySeconds ?? st.CooldownSeconds ?? 12.0,
            st.ManaCost ?? 12.0, st.MaxMana ?? 15.0, st.ManaRegenPerSecond ?? 1.0,
            st.GlobalCorpseSearch ?? true, st.CorpseSearchRadius ?? 20000.0,
            RequireText(st.GeneralUnitId, "undead_rules.skull_temple.general_unit_id", path),
            st.GeneralChancePercent ?? 10.0,
            ReadStringList(st.StandardPoolUnitIds),
            st.SpawnCount ?? 1,
            st.ConsumeCorpse ?? true,
            st.RespectMaxAliveUnits ?? true,
            st.ConsumeCooldownWhenNoCorpse ?? false);

        var dp = dto.DeathPit;
        var deathPit = new UndeadDeathPitRule(
            RequireText(dp.BuildingId, "undead_rules.death_pit.building_id", path),
            RequireText(dp.AbilityId, "undead_rules.death_pit.ability_id", path),
            RequiredNumber(dp.CooldownSeconds, "undead_rules.death_pit.cooldown_seconds", path, 0, exclusiveMin: true),
            dp.InitialDelaySeconds ?? dp.CooldownSeconds ?? 12.0,
            dp.ManaCost ?? 12.0, dp.MaxMana ?? 15.0, dp.ManaRegenPerSecond ?? 1.0,
            RequiredNumber(dp.Damage, "undead_rules.death_pit.damage", path, 0, exclusiveMin: true),
            dp.BypassArmorAndResistance ?? true,
            dp.TargetRadius ?? 20000.0,
            dp.IncludeAir ?? true, dp.IncludeGround ?? true,
            ReadStringList(dp.ImmuneAbilityIds),
            ReadStringList(dp.ResistUnitIds),
            dp.ResistChancePercent ?? 0.0,
            dp.ConsumeCooldownOnImmune ?? true);

        var dc = dto.DecayCity;
        var decayCity = new UndeadDecayCityRule(
            RequireText(dc.BuildingId, "undead_rules.decay_city.building_id", path),
            dc.DamageAbilityId ?? "A01T", dc.SlowAbilityId ?? "S007",
            dc.Radius ?? 20000.0,
            RequiredNumber(dc.DamagePerSecond, "undead_rules.decay_city.damage_per_second", path, 0, exclusiveMin: true),
            dc.PulseIntervalSeconds ?? 1.0,
            dc.MoveSpeedFactor ?? 0.9, dc.AttackSpeedFactor ?? 1.0,
            dc.DamageType ?? "spell",
            dc.ExcludeMechanical ?? true, dc.IncludeAir ?? true, dc.IncludeGround ?? true, dc.EnemyOnly ?? true);

        var va = dto.VampiricAura;
        var vampiricAura = new UndeadVampiricAuraRule(
            va.Radius ?? 900.0,
            new ReadOnlyDictionary<string, double>(new Dictionary<string, double>(va.AllyLifestealByAbilityId ?? new Dictionary<string, double>(), StringComparer.Ordinal)),
            new ReadOnlyDictionary<string, double>(new Dictionary<string, double>(va.SelfLifestealByAbilityId ?? new Dictionary<string, double>(), StringComparer.Ordinal)),
            va.StackMode ?? "max",
            va.OrganicOnly ?? true,
            va.IncludeAir ?? true);

        var ca = dto.CorruptionAura;
        var corruptionAura = new UndeadCorruptionAuraRule(
            ca.PulseIntervalSeconds ?? 1.0,
            ca.DamageType ?? "spell",
            ca.ExcludeMechanical ?? true,
            ca.IncludeAir ?? true,
            ca.Auras.Select(item => new UndeadCorruptionAuraItem(
                RequireText(item.AbilityId, "undead_rules.corruption_aura.ability_id", path),
                RequireText(item.UnitId, "undead_rules.corruption_aura.unit_id", path),
                RequiredNumber(item.Radius, "undead_rules.corruption_aura.radius", path, 0, exclusiveMin: true),
                RequiredNumber(item.DamagePerSecond, "undead_rules.corruption_aura.damage_per_second", path, 0, exclusiveMin: true))).ToArray());

        var sc = dto.SlowCast;
        var slowCast = new UndeadSlowCastRule(
            RequireText(sc.AbilityId, "undead_rules.slow_cast.ability_id", path),
            RequireText(sc.UnitId, "undead_rules.slow_cast.unit_id", path),
            RequiredNumber(sc.CooldownSeconds, "undead_rules.slow_cast.cooldown_seconds", path, 0, exclusiveMin: true),
            sc.ManaCost ?? 25.0, sc.Range ?? 800.0,
            RequiredNumber(sc.DurationSeconds, "undead_rules.slow_cast.duration_seconds", path, 0, exclusiveMin: true),
            sc.HeroDurationSeconds ?? sc.DurationSeconds ?? 8.75,
            sc.MoveSpeedSlow ?? 0.3, sc.AttackSpeedSlow ?? 0.3);

        var vc = dto.VampireConversion;
        var vampireConversion = new UndeadVampireConversionRule(
            new ReadOnlyDictionary<string, string>(new Dictionary<string, string>(vc.KillConversionByUnitId ?? new Dictionary<string, string>(), StringComparer.Ordinal)),
            ReadStringList(vc.TargetExcludedAbilityIds),
            vc.ExcludeUndeadTargets ?? true, vc.ExcludeMechanicalTargets ?? true,
            vc.RemoveVictimCorpse ?? true, vc.RespectMaxAliveUnits ?? true,
            new ReadOnlyDictionary<string, double>(new Dictionary<string, double>(vc.KillHealFractionByUnitId ?? new Dictionary<string, double>(), StringComparer.Ordinal)));

        var lk = dto.LichKingProc;
        var lichKingProc = new UndeadLichKingProcRule(
            RequireText(lk.UnitId, "undead_rules.lich_king_proc.unit_id", path),
            lk.MarkerAbilityId ?? "A03Q", lk.SelfBuffSuppressId ?? "B019",
            lk.RollMode ?? "exclusive_single_roll",
            lk.SoulConsumeChancePercent ?? 15.0, lk.DecayChancePercent ?? 10.0, lk.ProcDelaySeconds ?? 1.0,
            lk.SoulConsumeDamage ?? 10000.0, lk.SoulConsumeAttackType ?? "chaos",
            lk.SoulConsumeHealCurrentHpFraction ?? 0.5,
            ReadStringList(lk.SoulConsumeImmuneAbilityIds),
            lk.SoulConsumeExcludeMechanical ?? true,
            lk.DecayAbilityId ?? "A086",
            lk.DecayRadius ?? 300.0, lk.DecayDurationSeconds ?? 5.0, lk.DecayHeroDurationSeconds ?? 5.0,
            lk.DecayMaxHpPercentPerSecond ?? 12.0,
            lk.DecayIncludeAir ?? true, lk.DecayIncludeGround ?? true, lk.DecayExcludeMechanical ?? true);

        var bloodCurses = dto.BloodCurses.Select(item => new UndeadBloodCurseRule(
            RequireText(item.UnitId, "undead_rules.blood_curses.unit_id", path),
            ReadStringList(item.AbilityIds),
            item.CooldownSeconds ?? 1.5, item.SearchRadius ?? 800.0,
            item.InitialSpellDamage ?? 10.0, item.DotPerSecond ?? 4.0,
            item.DurationSeconds ?? 10.0, item.HeroDurationSeconds ?? 2.0,
            item.ShotCount ?? 1, item.DotStacks ?? 1)).ToArray();

        var poisonBindings = dto.PoisonBindings.Select(item => new UndeadPoisonBindingRule(
            RequireText(item.UnitId, "undead_rules.poison_bindings.unit_id", path),
            RequireText(item.AbilityId, "undead_rules.poison_bindings.ability_id", path),
            RequiredInt(item.Level, "undead_rules.poison_bindings.level", path, 1))).ToArray();

        UndeadOrderBloodlustRule? orderBloodlust = dto.OrderBloodlust is null ? null : new UndeadOrderBloodlustRule(
            dto.OrderBloodlust.Enabled ?? false,
            dto.OrderBloodlust.AbilityId ?? "A08W",
            dto.OrderBloodlust.MarkerAbilityId ?? "A08X",
            dto.OrderBloodlust.DurationSeconds ?? 2.5,
            dto.OrderBloodlust.AttackSpeedBonus ?? 0.4,
            dto.OrderBloodlust.MoveSpeedBonus ?? 0.25);

        return new UndeadRules(
            dto.CorpseRetentionTicks ?? 3600,
            dto.CorpseRequireSapper ?? true,
            dto.CorpseExcludeMechanical ?? true,
            dto.CorpseExcludeFlying ?? true,
            ReadStringList(dto.CorpseExcludedAbilityIds),
            dto.CorpseOwnerFilter ?? "any",
            raiseDead,
            skullTemple,
            deathPit,
            decayCity,
            vampiricAura,
            corruptionAura,
            slowCast,
            vampireConversion,
            lichKingProc,
            bloodCurses,
            poisonBindings,
            orderBloodlust,
            dto.DiseaseCloud is null ? null : new UndeadDiseaseCloudRule(
                RequireText(dto.DiseaseCloud.AbilityId, "undead_rules.disease_cloud.ability_id", path),
                RequireText(dto.DiseaseCloud.UnitId, "undead_rules.disease_cloud.unit_id", path),
                dto.DiseaseCloud.Radius ?? 325.0,
                dto.DiseaseCloud.InfectionDurationSeconds ?? 120.0,
                dto.DiseaseCloud.InfectionDamagePerSecond ?? 18.0,
                dto.DiseaseCloud.CloudSpawnIntervalSeconds ?? 5.0,
                dto.DiseaseCloud.SpawnPlagueWardEntity ?? false,
                dto.DiseaseCloud.InfectIntervalSeconds ?? 5.0,
                dto.DiseaseCloud.DamageType ?? "spell",
                dto.DiseaseCloud.IncludeAir ?? true,
                dto.DiseaseCloud.ExcludeMechanical ?? true,
                dto.DiseaseCloud.StackMode ?? "refresh"),
            dto.BleedAura is null ? null : new UndeadBleedAuraRule(
                RequireText(dto.BleedAura.AbilityId, "undead_rules.bleed_aura.ability_id", path),
                RequireText(dto.BleedAura.UnitId, "undead_rules.bleed_aura.unit_id", path),
                dto.BleedAura.Radius ?? 700.0,
                dto.BleedAura.HpRegenDeltaPerSecond ?? -3.0,
                dto.BleedAura.PulseIntervalSeconds ?? 1.0,
                dto.BleedAura.OrganicOnly ?? true,
                dto.BleedAura.EnemyOnly ?? true));
    }

    private static string RequireText(string? value, string field, string path)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidDataException($"Production {field} is missing in {path}.");
        }

        return value;
    }

    private static int RequiredInt(int? value, string field, string path, int minimum)
    {
        if (value is null || value.Value < minimum)
        {
            throw new InvalidDataException($"Production {field} is missing or invalid in {path}.");
        }

        return value.Value;
    }

    private static IReadOnlyList<string> ReadStringList(List<string>? values) =>
        (values ?? new List<string>()).AsReadOnly();

    private sealed class ChaosRulesDto
    {
        public List<ChaosRuleImmolationDto>? Immolations { get; set; }
        public List<ChaosRuleCurseDto>? Curses { get; set; }
        public ChaosRuleCaptureOrbDto? CaptureOrb { get; set; }
        public ChaosRuleEnsnareDto? Ensnare { get; set; }
        public ChaosRuleParasiteDto? Parasite { get; set; }
        public ChaosRuleShadowStrikeDto? ShadowStrike { get; set; }
        public List<ChaosRuleEnemyArmorAuraDto>? EnemyArmorAuras { get; set; }
        public List<ChaosRuleUnholyAuraDto>? UnholyAuras { get; set; }
        public List<ChaosRuleEnemySlowAuraDto>? EnemySlowAuras { get; set; }
        public List<ChaosRuleSlowAutocastDto>? SlowAutocasts { get; set; }
        public ChaosRuleBloodlustDto? Bloodlust { get; set; }
        public ChaosRuleSupremeRoarDto? SupremeRoar { get; set; }
        public Dictionary<string, List<ChaosRuleSpawnReplacementOptionDto>>? SpawnReplacements { get; set; }
        public ChaosRuleNightmareObeliskDto? NightmareObelisk { get; set; }
        public ChaosRuleVolcanoDto? Volcano { get; set; }
        public ChaosRuleDestructionTowerDto? DestructionTower { get; set; }
        public List<string>? IgnoredVisualAbilities { get; set; }
    }

    private sealed class ChaosRuleImmolationDto
    {
        public string? AbilityId { get; set; }
        public double? Dps { get; set; }
        public double? Radius { get; set; }
        public List<string>? Targets { get; set; }
        public List<string>? UnitIds { get; set; }
    }

    private sealed class ChaosRuleCurseDto
    {
        public string? AbilityId { get; set; }
        public double? MissChance { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? ManaCost { get; set; }
        public double? Range { get; set; }
        public double? DurationSeconds { get; set; }
        public double? HeroDurationSeconds { get; set; }
    }

    private sealed class ChaosRuleCaptureOrbDto
    {
        public string? AbilityId { get; set; }
        public string? TriggeredAbilityId { get; set; }
        public double? ChancePercent { get; set; }
        public double? CooldownSeconds { get; set; }
        public int? MaxNeutralLevel { get; set; }
        public bool? ExcludeHeroFlag { get; set; }
        public List<string>? ExcludeAbilityIds { get; set; }
        public bool? RespectUnitCap { get; set; }
    }

    private sealed class ChaosRuleEnsnareDto
    {
        public string? AbilityId { get; set; }
        public string? TriggeredAbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? Range { get; set; }
        public double? DurationSeconds { get; set; }
        public double? HeroDurationSeconds { get; set; }
        public double? ManaCost { get; set; }
        public List<string>? Targets { get; set; }
    }

    private sealed class ChaosRuleParasiteDto
    {
        public string? AbilityId { get; set; }
        public string? SummonUnitId { get; set; }
        public int? SummonCount { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? ManaCost { get; set; }
        public double? Range { get; set; }
        public double? DurationSeconds { get; set; }
        public double? HeroDurationSeconds { get; set; }
    }

    private sealed class ChaosRuleShadowStrikeDto
    {
        public string? AbilityId { get; set; }
        public string? TriggeredAbilityId { get; set; }
        public double? ChancePercent { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? Range { get; set; }
        public double? InstantDamage { get; set; }
        public double? TickDamage { get; set; }
        public double? TickIntervalSeconds { get; set; }
        public double? DurationSeconds { get; set; }
        public double? HeroDurationSeconds { get; set; }
        public double? MoveSpeedFactor { get; set; }
        public double? AttackSpeedFactor { get; set; }
        public double? SlowDurationSeconds { get; set; }
    }

    private sealed class ChaosRuleEnemyArmorAuraDto
    {
        public string? AbilityId { get; set; }
        public double? Radius { get; set; }
        public double? ArmorDelta { get; set; }
    }

    private sealed class ChaosRuleUnholyAuraDto
    {
        public string? AbilityId { get; set; }
        public double? Radius { get; set; }
        public double? MoveSpeedBonus { get; set; }
        public double? HpRegenPerSecond { get; set; }
        public bool? IncludeFlying { get; set; }
    }

    private sealed class ChaosRuleEnemySlowAuraDto
    {
        public string? AbilityId { get; set; }
        public double? Radius { get; set; }
        public double? MoveSpeedFactor { get; set; }
        public double? AttackSpeedFactor { get; set; }
    }

    private sealed class ChaosRuleSlowAutocastDto
    {
        public string? AbilityId { get; set; }
        public string? OwnerUnitId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? ManaCost { get; set; }
        public double? Range { get; set; }
        public double? DurationSeconds { get; set; }
        public double? HeroDurationSeconds { get; set; }
        public double? MoveSpeedFactor { get; set; }
        public double? AttackSpeedFactor { get; set; }
        public List<string>? Targets { get; set; }
    }

    private sealed class ChaosRuleBloodlustDto
    {
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? ManaCost { get; set; }
        public double? Range { get; set; }
        public double? DurationSeconds { get; set; }
        public double? HeroDurationSeconds { get; set; }
        public double? AttackSpeedBonus { get; set; }
        public double? MoveSpeedBonus { get; set; }
    }

    private sealed class ChaosRuleSupremeRoarDto
    {
        public string? AbilityId { get; set; }
        public string? TriggeredAbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? ManaCost { get; set; }
        public double? TriggerRange { get; set; }
        public double? Radius { get; set; }
        public double? DurationSeconds { get; set; }
        public double? WeaponDamageBonus { get; set; }
        public double? ArmorBonus { get; set; }
    }

    private sealed class ChaosRuleSpawnReplacementOptionDto
    {
        public string? UnitId { get; set; }
        public double? ProbabilityPercent { get; set; }
    }

    private sealed class ChaosRuleNightmareObeliskDto
    {
        public string? BuildingId { get; set; }
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? ManaCost { get; set; }
        public double? DurationSeconds { get; set; }
        public double? Dps { get; set; }
        public string? SummonUnitId { get; set; }
        public int? SummonCount { get; set; }
    }

    private sealed class ChaosRuleVolcanoDto
    {
        public string? BuildingId { get; set; }
        public string? AbilityId { get; set; }
        public string? TriggeredAbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? Radius { get; set; }
        public double? Dps { get; set; }
        public double? DurationSeconds { get; set; }
        public int? MaxUnitTargets { get; set; }
        public double? BuildingDamageFactor { get; set; }
    }

    private sealed class ChaosRuleDestructionTowerDto
    {
        public string? BuildingId { get; set; }
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? ManaCost { get; set; }
        public int? MaxRandomDraws { get; set; }
        public bool? ExcludeLegendary { get; set; }
        public List<string>? ExcludeAbilityIds { get; set; }
        public bool? GrantBounty { get; set; }
    }

    private sealed class FallenRulesDto
    {
        public List<FallenRuleCrippleStrikeDto>? CrippleStrikes { get; set; }
        public FallenRuleIncinerateDto? Incinerate { get; set; }
        public List<FallenRuleOrbSplashDto>? OrbSplashes { get; set; }
        public List<FallenRuleSpellStealDto>? SpellSteals { get; set; }
        public FallenRuleHasteAuraDto? HasteAura { get; set; }
        public List<FallenRuleEnemyArmorAuraDto>? EnemyArmorAuras { get; set; }
        public FallenRuleImpaleDto? Impale { get; set; }
        public FallenRuleWellOfPainDto? WellOfPain { get; set; }
        public FallenRuleForgottenOneDto? ForgottenOne { get; set; }
        public FallenRuleEyeOfCorruptionDto? EyeOfCorruption { get; set; }
    }

    private sealed class FallenRuleCrippleStrikeDto
    {
        public string? UnitId { get; set; }
        public string? AbilityId { get; set; }
        public string? TriggeredAbilityId { get; set; }
        public double? DamageReduction { get; set; }
        public double? DurationSeconds { get; set; }
        public double? HeroDurationSeconds { get; set; }
        public double? ChancePercent { get; set; }
    }

    private sealed class FallenRuleIncinerateDto
    {
        public string? UnitId { get; set; }
        public string? AbilityId { get; set; }
        public double? StackDamage { get; set; }
        public double? InnerDamage { get; set; }
        public double? InnerRadius { get; set; }
        public double? OuterDamage { get; set; }
        public double? OuterRadius { get; set; }
        public double? StackDurationSeconds { get; set; }
        public double? DataF { get; set; }
        public string? BuffId { get; set; }
    }

    private sealed class FallenRuleOrbSplashDto
    {
        public string? UnitId { get; set; }
        public string? AbilityId { get; set; }
        public double? BonusDamage { get; set; }
        public double? HalfFactor { get; set; }
        public double? QuarterFactor { get; set; }
        public double? FullRadius { get; set; }
        public double? HalfRadius { get; set; }
        public double? OuterRadius { get; set; }
        public double? ManaCost { get; set; }
    }

    private sealed class FallenRuleSpellStealDto
    {
        public string? UnitId { get; set; }
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? ManaCost { get; set; }
        public double? Range { get; set; }
        public double? Radius { get; set; }
        public int? MaxEffects { get; set; }
    }

    private sealed class FallenRuleHasteAuraDto
    {
        public string? UnitId { get; set; }
        public string? AbilityId { get; set; }
        public double? Radius { get; set; }
        public double? AttackSpeedBonus { get; set; }
        public double? MoveSpeedBonus { get; set; }
    }

    private sealed class FallenRuleEnemyArmorAuraDto
    {
        public string? UnitId { get; set; }
        public string? AbilityId { get; set; }
        public double? Radius { get; set; }
        public double? ArmorReduction { get; set; }
    }

    private sealed class FallenRuleImpaleDto
    {
        public string? UnitId { get; set; }
        public string? AbilityId { get; set; }
        public string? TriggeredAbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? ManaCost { get; set; }
        public double? Range { get; set; }
        public double? Damage { get; set; }
        public double? StunSeconds { get; set; }
        public double? HeroStunSeconds { get; set; }
        public double? LineTravelLength { get; set; }
        public double? LineRadius { get; set; }
        public double? SpokeDistance { get; set; }
        public List<double>? AngleOffsetsDegrees { get; set; }
    }

    private sealed class FallenRuleWellOfPainDto
    {
        public string? BuildingId { get; set; }
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? InitialCooldownSeconds { get; set; }
        public double? Damage { get; set; }
        public bool? HonorImmunityMarker { get; set; }
    }

    private sealed class FallenRuleForgottenOneDto
    {
        public string? BuildingId { get; set; }
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? InitialCooldownSeconds { get; set; }
        public string? TentacleUnitId { get; set; }
        public int? TentacleCount { get; set; }
        public double? RingRadius { get; set; }
        public double? LifetimeSeconds { get; set; }
        public bool? GroundTargetOnly { get; set; }
        public bool? HonorImmunityMarkerForCenter { get; set; }
    }

    private sealed class FallenRuleEyeOfCorruptionDto
    {
        public string? BuildingId { get; set; }
        public string? AbilityId { get; set; }
        public string? AuraAbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? InitialCooldownSeconds { get; set; }
        public double? ArmorReduction { get; set; }
        public double? DurationSeconds { get; set; }
        public double? Radius { get; set; }
        public bool? NonStacking { get; set; }
    }

    private sealed class UndeadRulesDto
    {
        public int? CorpseRetentionTicks { get; set; }
        public bool? CorpseRequireSapper { get; set; }
        public bool? CorpseExcludeMechanical { get; set; }
        public bool? CorpseExcludeFlying { get; set; }
        public List<string>? CorpseExcludedAbilityIds { get; set; }
        public string? CorpseOwnerFilter { get; set; }
        public UndeadRuleRaiseDeadDto? RaiseDead { get; set; }
        public UndeadRuleSkullTempleDto? SkullTemple { get; set; }
        public UndeadRuleDeathPitDto? DeathPit { get; set; }
        public UndeadRuleDecayCityDto? DecayCity { get; set; }
        public UndeadRuleVampiricAuraDto? VampiricAura { get; set; }
        public UndeadRuleCorruptionAuraDto? CorruptionAura { get; set; }
        public UndeadRuleSlowCastDto? SlowCast { get; set; }
        public UndeadRuleVampireConversionDto? VampireConversion { get; set; }
        public UndeadRuleLichKingProcDto? LichKingProc { get; set; }
        public List<UndeadRuleBloodCurseDto>? BloodCurses { get; set; }
        public List<UndeadRulePoisonBindingDto>? PoisonBindings { get; set; }
        public UndeadRuleOrderBloodlustDto? OrderBloodlust { get; set; }
        public UndeadRuleDiseaseCloudDto? DiseaseCloud { get; set; }
        public UndeadRuleBleedAuraDto? BleedAura { get; set; }
    }

    private sealed class UndeadRuleDiseaseCloudDto
    {
        public string? AbilityId { get; set; }
        public string? UnitId { get; set; }
        public double? Radius { get; set; }
        public double? InfectionDurationSeconds { get; set; }
        public double? InfectionDamagePerSecond { get; set; }
        public double? CloudSpawnIntervalSeconds { get; set; }
        public bool? SpawnPlagueWardEntity { get; set; }
        public double? InfectIntervalSeconds { get; set; }
        public string? DamageType { get; set; }
        public bool? IncludeAir { get; set; }
        public bool? ExcludeMechanical { get; set; }
        public string? StackMode { get; set; }
    }

    private sealed class UndeadRuleBleedAuraDto
    {
        public string? AbilityId { get; set; }
        public string? UnitId { get; set; }
        public double? Radius { get; set; }
        public double? HpRegenDeltaPerSecond { get; set; }
        public double? PulseIntervalSeconds { get; set; }
        public bool? OrganicOnly { get; set; }
        public bool? EnemyOnly { get; set; }
    }

    private sealed class UndeadRuleRaiseDeadDto
    {
        public bool? PermanentSummons { get; set; }
        public bool? ConsumeCorpse { get; set; }
        public bool? RespectMaxAliveUnits { get; set; }
        public List<UndeadRuleRaiseDeadTierDto>? Tiers { get; set; }
    }

    private sealed class UndeadRuleRaiseDeadTierDto
    {
        public string? AbilityId { get; set; }
        public string? CasterUnitId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? ManaCost { get; set; }
        public double? CastRange { get; set; }
        public double? CorpseSearchRadius { get; set; }
        public int? SkeletonCount { get; set; }
        public int? CorpsesPerSkeleton { get; set; }
        public Dictionary<string, double>? PoolWeights { get; set; }
        public int? BonusAttackDamage { get; set; }
        public int? BonusArmor { get; set; }
    }

    private sealed class UndeadRuleSkullTempleDto
    {
        public string? BuildingId { get; set; }
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? InitialDelaySeconds { get; set; }
        public double? ManaCost { get; set; }
        public double? MaxMana { get; set; }
        public double? ManaRegenPerSecond { get; set; }
        public bool? GlobalCorpseSearch { get; set; }
        public double? CorpseSearchRadius { get; set; }
        public string? GeneralUnitId { get; set; }
        public double? GeneralChancePercent { get; set; }
        public List<string>? StandardPoolUnitIds { get; set; }
        public int? SpawnCount { get; set; }
        public bool? ConsumeCorpse { get; set; }
        public bool? RespectMaxAliveUnits { get; set; }
        public bool? ConsumeCooldownWhenNoCorpse { get; set; }
    }

    private sealed class UndeadRuleDeathPitDto
    {
        public string? BuildingId { get; set; }
        public string? AbilityId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? InitialDelaySeconds { get; set; }
        public double? ManaCost { get; set; }
        public double? MaxMana { get; set; }
        public double? ManaRegenPerSecond { get; set; }
        public double? Damage { get; set; }
        public bool? BypassArmorAndResistance { get; set; }
        public double? TargetRadius { get; set; }
        public bool? IncludeAir { get; set; }
        public bool? IncludeGround { get; set; }
        public List<string>? ImmuneAbilityIds { get; set; }
        public List<string>? ResistUnitIds { get; set; }
        public double? ResistChancePercent { get; set; }
        public bool? ConsumeCooldownOnImmune { get; set; }
    }

    private sealed class UndeadRuleDecayCityDto
    {
        public string? BuildingId { get; set; }
        public string? DamageAbilityId { get; set; }
        public string? SlowAbilityId { get; set; }
        public double? Radius { get; set; }
        public double? DamagePerSecond { get; set; }
        public double? PulseIntervalSeconds { get; set; }
        public double? MoveSpeedFactor { get; set; }
        public double? AttackSpeedFactor { get; set; }
        public string? DamageType { get; set; }
        public bool? ExcludeMechanical { get; set; }
        public bool? IncludeAir { get; set; }
        public bool? IncludeGround { get; set; }
        public bool? EnemyOnly { get; set; }
    }

    private sealed class UndeadRuleVampiricAuraDto
    {
        public double? Radius { get; set; }
        public Dictionary<string, double>? AllyLifestealByAbilityId { get; set; }
        public Dictionary<string, double>? SelfLifestealByAbilityId { get; set; }
        public string? StackMode { get; set; }
        public bool? OrganicOnly { get; set; }
        public bool? IncludeAir { get; set; }
    }

    private sealed class UndeadRuleCorruptionAuraDto
    {
        public double? PulseIntervalSeconds { get; set; }
        public string? DamageType { get; set; }
        public bool? ExcludeMechanical { get; set; }
        public bool? IncludeAir { get; set; }
        public List<UndeadRuleCorruptionAuraItemDto>? Auras { get; set; }
    }

    private sealed class UndeadRuleCorruptionAuraItemDto
    {
        public string? AbilityId { get; set; }
        public string? UnitId { get; set; }
        public double? Radius { get; set; }
        public double? DamagePerSecond { get; set; }
    }

    private sealed class UndeadRuleSlowCastDto
    {
        public string? AbilityId { get; set; }
        public string? UnitId { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? ManaCost { get; set; }
        public double? Range { get; set; }
        public double? DurationSeconds { get; set; }
        public double? HeroDurationSeconds { get; set; }
        public double? MoveSpeedSlow { get; set; }
        public double? AttackSpeedSlow { get; set; }
    }

    private sealed class UndeadRuleVampireConversionDto
    {
        public Dictionary<string, string>? KillConversionByUnitId { get; set; }
        public List<string>? TargetExcludedAbilityIds { get; set; }
        public bool? ExcludeUndeadTargets { get; set; }
        public bool? ExcludeMechanicalTargets { get; set; }
        public bool? RemoveVictimCorpse { get; set; }
        public bool? RespectMaxAliveUnits { get; set; }
        public Dictionary<string, double>? KillHealFractionByUnitId { get; set; }
    }

    private sealed class UndeadRuleLichKingProcDto
    {
        public string? UnitId { get; set; }
        public string? MarkerAbilityId { get; set; }
        public string? SelfBuffSuppressId { get; set; }
        public string? RollMode { get; set; }
        public double? SoulConsumeChancePercent { get; set; }
        public double? DecayChancePercent { get; set; }
        public double? ProcDelaySeconds { get; set; }
        public double? SoulConsumeDamage { get; set; }
        public string? SoulConsumeAttackType { get; set; }
        public double? SoulConsumeHealCurrentHpFraction { get; set; }
        public List<string>? SoulConsumeImmuneAbilityIds { get; set; }
        public bool? SoulConsumeExcludeMechanical { get; set; }
        public string? DecayAbilityId { get; set; }
        public double? DecayRadius { get; set; }
        public double? DecayDurationSeconds { get; set; }
        public double? DecayHeroDurationSeconds { get; set; }
        public double? DecayMaxHpPercentPerSecond { get; set; }
        public bool? DecayIncludeAir { get; set; }
        public bool? DecayIncludeGround { get; set; }
        public bool? DecayExcludeMechanical { get; set; }
    }

    private sealed class UndeadRuleBloodCurseDto
    {
        public string? UnitId { get; set; }
        public List<string>? AbilityIds { get; set; }
        public double? CooldownSeconds { get; set; }
        public double? SearchRadius { get; set; }
        public double? InitialSpellDamage { get; set; }
        public double? DotPerSecond { get; set; }
        public double? DurationSeconds { get; set; }
        public double? HeroDurationSeconds { get; set; }
        public int? ShotCount { get; set; }
        public int? DotStacks { get; set; }
    }

    private sealed class UndeadRulePoisonBindingDto
    {
        public string? UnitId { get; set; }
        public string? AbilityId { get; set; }
        public int? Level { get; set; }
    }

    private sealed class UndeadRuleOrderBloodlustDto
    {
        public bool? Enabled { get; set; }
        public string? AbilityId { get; set; }
        public string? MarkerAbilityId { get; set; }
        public double? DurationSeconds { get; set; }
        public double? AttackSpeedBonus { get; set; }
        public double? MoveSpeedBonus { get; set; }
    }
}
