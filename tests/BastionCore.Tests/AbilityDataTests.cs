using BastionDuel.Core.Data;
using Xunit;

namespace BastionDuel.Core.Tests;

public class AbilityDataTests
{
    [Fact]
    public void Load_ResolvesTriggeredAbilitiesAndMvpRules()
    {
        var data = TestData.Load();

        Assert.Equal("bastionduel.mvp.human.v2", data.Slice.Schema);
        Assert.Equal(15, data.Slice.AbilityRules.Count);
        Assert.Equal(0.3, data.Slice.AbilityRules["A03G"].MoveSpeedFactor.GetValueOrDefault(), precision: 12);
        Assert.Equal(0.3, data.Slice.AbilityRules["A0DO"].MoveSpeedFactor.GetValueOrDefault(), precision: 12);
        Assert.Equal(0.3, data.Slice.AbilityRules["A0AH"].SpellDamageFactor.GetValueOrDefault(), precision: 12);
        Assert.Equal(0.5, data.Slice.AbilityRules["A07B"].DurationFactor.GetValueOrDefault(), precision: 12);
        Assert.Equal("attack_target", data.Slice.AbilityRules["A0C8"].TargetMode);
        Assert.True(data.Slice.AbilityRules["A0DX"].VisualOnly);

        var fireMage = data.GetUnit("h013").Abilities;
        var periodic = Assert.Single(fireMage.Periodics);
        Assert.Equal("A0CA", periodic.AbilityId);
        Assert.Equal("Apxf", periodic.Code);
        Assert.Equal(3.0, periodic.CooldownSeconds, precision: 12);
        Assert.Equal(700.0, periodic.Radius, precision: 12);
        Assert.Equal(25.0, periodic.InstantDamage, precision: 12);
        Assert.Equal(6.0, periodic.DamageOverTimePerSecond, precision: 12);
        Assert.Equal(6.0, periodic.DurationSeconds, precision: 12);
        Assert.Equal(700.0, periodic.MissileSpeed, precision: 12);
        Assert.Equal("B01D", periodic.BuffId);
        Assert.Equal(new[] { "ground", "air", "enemies" }, periodic.Targets);

        var breath = Assert.Single(fireMage.OnAttackSpells);
        Assert.Equal("A0C8", breath.AbilityId);
        Assert.Equal("AIsb", breath.Code);
        Assert.Equal(25.0, breath.ChancePercent, precision: 12);
        Assert.Equal("A0C9", breath.TriggeredAbilityId);
        Assert.Equal("ANbf", breath.TriggeredCode);
        Assert.Equal(70.0, breath.Damage, precision: 12);
        Assert.Equal("attack_target", breath.TargetMode);
        Assert.Null(breath.MaxTargets);
        Assert.Null(breath.DamageReductionPerJump);

        var gryphon = data.GetUnit("h016");
        var chain = Assert.Single(gryphon.Abilities.OnAttackSpells);
        Assert.Equal("A01B", chain.AbilityId);
        Assert.Equal("AIsb", chain.Code);
        Assert.Equal(10.0, chain.ChancePercent, precision: 12);
        Assert.Equal("A05X", chain.TriggeredAbilityId);
        Assert.Equal("AOcl", chain.TriggeredCode);
        Assert.Equal(150.0, chain.Damage, precision: 12);
        Assert.Equal(5, chain.MaxTargets);
        Assert.Equal(0.25, chain.DamageReductionPerJump.GetValueOrDefault(), precision: 12);
        Assert.Equal(500.0, chain.Area.GetValueOrDefault(), precision: 12);

        // h016 keeps its single-target missile weapon and the inert multi-hit
        // damage_loss field is still parsed for future multi-hit units.
        var gryphonAttack = Assert.Single(gryphon.Attacks);
        Assert.Equal(1, gryphonAttack.TargetCount);
        Assert.Equal(0.2, gryphonAttack.DamageLoss, precision: 12);
        var bash = Assert.Single(gryphon.Passives);
        Assert.Equal("A05K", bash.AbilityId);

        var guardian = data.GetUnit("h027").Abilities;
        var armorAura = Assert.IsType<ArmorAuraRule>(guardian.ArmorAura);
        Assert.Equal("A0DW", armorAura.AbilityId);
        Assert.Equal("AHad", armorAura.Code);
        Assert.Equal(600.0, armorAura.Radius, precision: 12);
        Assert.Equal(5.0, armorAura.ArmorBonus, precision: 12);
        Assert.Equal("B02R", armorAura.BuffId);
        Assert.Contains("ground", armorAura.Targets);

        var eternalDefense = Assert.IsType<DefenseRule>(guardian.Defense);
        Assert.Equal("A0DO", eternalDefense.AbilityId);
        Assert.Equal(0.35, eternalDefense.PierceDamageFactor, precision: 12);
        Assert.Equal(0.35, eternalDefense.MagicSpellDamageFactor, precision: 12);
        Assert.Equal(60.0, eternalDefense.RangedPierceReflectChancePercent, precision: 12);
        Assert.Equal(0.3, eternalDefense.MoveSpeedFactor, precision: 12);

        var spellResistance = Assert.IsType<SpellResistanceRule>(guardian.SpellResistance);
        Assert.Equal("A0AH", spellResistance.AbilityId);
        Assert.Equal(0.3, spellResistance.SpellDamageFactor, precision: 12);

        var statusResistance = Assert.IsType<NegativeStatusResistanceRule>(guardian.NegativeStatusResistance);
        Assert.Equal("A07B", statusResistance.AbilityId);
        Assert.Equal(0.5, statusResistance.DurationFactor, precision: 12);

        var flatDamage = Assert.IsType<FlatDamageRule>(guardian.FlatDamage);
        Assert.Equal("A0DY", flatDamage.AbilityId);
        Assert.Equal(35.0, flatDamage.FlatReduction, precision: 12);
        Assert.Equal(15.0, flatDamage.MinimumDamage, precision: 12);

        Assert.Equal(new[] { "A06V", "A070", "A07H" }, guardian.ScriptMarkerAbilityIds);
        Assert.Equal(new[] { "A0DX" }, guardian.VisualOnlyAbilityIds);
        Assert.Empty(guardian.Periodics);
        Assert.Empty(guardian.OnAttackSpells);

        var protector = data.GetUnit("h03A").Abilities;
        var protectorEvasion = Assert.Single(protector.Evasions);
        Assert.Equal("A00U", protectorEvasion.AbilityId);
        Assert.Equal(0.15, protectorEvasion.EvasionChance, precision: 12);
        var protectorDefense = Assert.IsType<DefenseRule>(protector.Defense);
        Assert.Equal("A03G", protectorDefense.AbilityId);
        Assert.Equal(0.4, protectorDefense.PierceDamageFactor, precision: 12);
        Assert.Equal(0.5, protectorDefense.MagicSpellDamageFactor, precision: 12);
        Assert.Equal(50.0, protectorDefense.RangedPierceReflectChancePercent, precision: 12);
        Assert.Equal(0.3, protectorDefense.MoveSpeedFactor, precision: 12);

        var footmanEvasion = Assert.Single(data.GetUnit("hfoo").Abilities.Evasions);
        Assert.Equal("A0B9", footmanEvasion.AbilityId);
        Assert.Equal(0.1, footmanEvasion.EvasionChance, precision: 12);

        Assert.Equal(UnitAbilityRules.Empty, data.GetUnit("hmtm").Abilities);
    }

    [Fact]
    public void LoadFromDirectory_RejectsLegacySchemaAndMissingOrInvalidAbilityRules()
    {
        using var workspace = new TempDataCopy();

        workspace.EditSlice(slice =>
        {
            slice["schema"] = "bastionduel.m2e.slice.v1";
        });
        Assert.Throws<InvalidDataException>(() => GameDataLoader.LoadFromDirectory(workspace.Path));

        using var missingRules = new TempDataCopy();
        missingRules.EditSlice(slice => slice.Remove("ability_rules"));
        Assert.Throws<InvalidDataException>(() => GameDataLoader.LoadFromDirectory(missingRules.Path));

        using var missingMoveFactor = new TempDataCopy();
        missingMoveFactor.EditSlice(slice =>
            ((System.Text.Json.Nodes.JsonObject)slice["ability_rules"]!["A03G"]!).Remove("move_speed_factor"));
        Assert.Throws<InvalidDataException>(() => GameDataLoader.LoadFromDirectory(missingMoveFactor.Path));

        using var badSpellFactor = new TempDataCopy();
        badSpellFactor.EditSlice(slice =>
            ((System.Text.Json.Nodes.JsonObject)slice["ability_rules"]!["A0AH"]!)["spell_damage_factor"] = 1.5);
        Assert.Throws<InvalidDataException>(() => GameDataLoader.LoadFromDirectory(badSpellFactor.Path));

        using var badTargetMode = new TempDataCopy();
        badTargetMode.EditSlice(slice =>
            ((System.Text.Json.Nodes.JsonObject)slice["ability_rules"]!["A0C8"]!)["target_mode"] = "cone");
        Assert.Throws<InvalidDataException>(() => GameDataLoader.LoadFromDirectory(badTargetMode.Path));

        using var missingVisualOnly = new TempDataCopy();
        missingVisualOnly.EditSlice(slice =>
            ((System.Text.Json.Nodes.JsonObject)slice["ability_rules"]!["A0DX"]!)["visual_only"] = false);
        Assert.Throws<InvalidDataException>(() => GameDataLoader.LoadFromDirectory(missingVisualOnly.Path));

        using var unknownField = new TempDataCopy();
        unknownField.EditSlice(slice =>
            ((System.Text.Json.Nodes.JsonObject)slice["ability_rules"]!["A03G"]!)["unknown_option"] = 1);
        Assert.Throws<InvalidDataException>(() => GameDataLoader.LoadFromDirectory(unknownField.Path));
    }

    [Fact]
    public void WithSlice_RejectsChangedOrEmptyAbilityRules()
    {
        var data = TestData.Load();

        var changedRules = new Dictionary<string, AbilityRuleConfig>(data.Slice.AbilityRules)
        {
            ["A03G"] = data.Slice.AbilityRules["A03G"] with { MoveSpeedFactor = 0.5 },
        };
        var ex = Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with { AbilityRules = changedRules }));
        Assert.Contains("AbilityRules", ex.Message, StringComparison.Ordinal);

        var emptyEntry = new Dictionary<string, AbilityRuleConfig>(data.Slice.AbilityRules)
        {
            ["A03G"] = AbilityRuleConfig.Empty,
        };
        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with { AbilityRules = emptyEntry }));

        Assert.Throws<InvalidDataException>(() =>
            data.WithSlice(data.Slice with
            {
                AbilityRules = new Dictionary<string, AbilityRuleConfig>(),
            }));

        // An equal copy of AbilityRules still permits pacing/economy overrides
        // without silently keeping stale unit ability rules.
        var copiedRules = new Dictionary<string, AbilityRuleConfig>(data.Slice.AbilityRules);
        var updated = data.WithSlice(data.Slice with
        {
            StartingGold = 999,
            AbilityRules = copiedRules,
        });
        Assert.Equal(999, updated.Slice.StartingGold);
        Assert.Same(data.GetUnit("h03A").Abilities, updated.GetUnit("h03A").Abilities);
        Assert.Equal(0.3, updated.GetUnit("h03A").Abilities.Defense!.MoveSpeedFactor, precision: 12);
    }

    [Fact]
    public void LoadFromDirectory_RejectsMissingOrCorruptTriggeredAbilityParameters()
    {
        using var missingTriggered = new TempDataCopy();
        missingTriggered.EditAbilities(abilities =>
        {
            var records = (System.Text.Json.Nodes.JsonArray)abilities["records"]!;
            var index = records.ToList().FindIndex(node => node!["id"]!.GetValue<string>() == "A0C9");
            records.RemoveAt(index);
        });
        Assert.Throws<InvalidDataException>(() => GameDataLoader.LoadFromDirectory(missingTriggered.Path));

        using var missingChainDamage = new TempDataCopy();
        missingChainDamage.EditAbilities(abilities =>
        {
            var records = (System.Text.Json.Nodes.JsonArray)abilities["records"]!;
            var chain = records.Single(node => node!["id"]!.GetValue<string>() == "A05X")!;
            chain["levels"]![0]!["data"]!["A"] = null;
        });
        Assert.Throws<InvalidDataException>(() => GameDataLoader.LoadFromDirectory(missingChainDamage.Path));

        using var unknownCode = new TempDataCopy();
        unknownCode.EditSlice(slice =>
            ((System.Text.Json.Nodes.JsonObject)slice["ability_rules"]!)["A999"] =
                new System.Text.Json.Nodes.JsonObject());
        Assert.Throws<InvalidDataException>(() => GameDataLoader.LoadFromDirectory(unknownCode.Path));
    }
}
