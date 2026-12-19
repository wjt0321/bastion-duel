using BastionDuel.Core.Simulation;
using Xunit;
using static BastionDuel.Core.Tests.ProductionBalanceTests;

namespace BastionDuel.Core.Tests;

public class ProductionAbilityCombatTests
{
    private static (BattleSimulation Sim, UnitState Caster, UnitState[] Infantry) PaladinParty(bool pair = false)
    {
        var sim = Match();
        var churches = pair ? 2 : 1;
        for (var index = 0; index < churches; index++)
        {
            Assert.True(sim.TryPlayerAction("h037", out _));
        }
        SimHarness.StepTicks(sim, 25);
        for (var index = 0; index < churches; index++)
        {
            Assert.True(sim.TryPlayerUpgrade("h038", index, out _));
        }

        // Tech-3 church (h038) uses a 14s cycle (complete at 50, first at 400).
        // Place the three barracks at tick 125 so their 10s-cycle first spawn
        // lands on that same tick, then wait out the 1.5s spawn protection.
        SimHarness.StepTicks(sim, 100);
        for (var index = 0; index < 3; index++)
        {
            Assert.True(sim.TryPlayerAction("h000", out _));
        }
        SimHarness.StepTicks(sim, 275 + 45);
        foreach (var unit in sim.Units)
        {
            unit.X = 700;
            unit.Y = 492;
        }
        var caster = sim.Units.First(u => u.Definition.Id == "h03C");
        Assert.InRange(caster.Mana, 200, 205);
        return (sim, caster, sim.Units.Where(u => u.Definition.Id == "hfoo").ToArray());
    }

    [Theory]
    [InlineData(103, 1)]
    [InlineData(102, 0)]
    public void HealingAndBlessingShareTarget_AndOnlyAffordableResurrectionIsPaid(int mana, int revived)
    {
        var (sim, caster, footmen) = PaladinParty();
        var wounded = footmen[0];
        wounded.Hp -= 100;
        var hpBefore = wounded.Hp;
        var baseMax = wounded.MaxHp;
        sim.ApplySpellDamage(caster, footmen[1], 10000);
        sim.ApplySpellDamage(caster, footmen[2], 10000);
        caster.Mana = mana;
        sim.Step();

        Assert.Equal(hpBefore + wounded.Definition.HpRegen / 25 + 25, wounded.Hp, 6);
        Assert.Equal(baseMax + 100, wounded.MaxHp);
        Assert.Equal(9, sim.GetProductionArmorBonus(wounded.InstanceId));
        Assert.Equal(24, sim.GetProductionHpRegenBonus(wounded.InstanceId));
        Assert.Equal(0, caster.BlessingHpBonus);
        Assert.Equal(0, sim.GetProductionArmorBonus(caster.InstanceId));
        Assert.Equal(mana + 0.1 - 33 - revived * 70, caster.Mana, 6);
        Assert.Equal(175, caster.AbilityCooldownTicksRemaining);
        Assert.Equal(revived, sim.Player.UnitsRevived);
        Assert.Equal(1 + revived, sim.Units.Count(u => u.Definition.Id == "hfoo"));
        Assert.Equal(revived == 1 ? sim.Tick + 1000 : 0, caster.ResurrectionReadyAt);

        // Freeze the caster to isolate expiry from subsequent automated heals.
        caster.StunTicksRemaining = 300;
        SimHarness.StepTicks(sim, 249);
        Assert.Equal(9, sim.GetProductionArmorBonus(wounded.InstanceId));
        sim.Step();
        Assert.Equal(0, sim.GetProductionArmorBonus(wounded.InstanceId));
        Assert.Equal(0, sim.GetProductionHpRegenBonus(wounded.InstanceId));
        Assert.Equal(baseMax + 100, wounded.MaxHp);
    }

    [Fact]
    public void CorpsesAloneDoNotTriggerResurrection_AndBlessingHasItsOwnCooldown()
    {
        var (sim, caster, footmen) = PaladinParty();
        sim.ApplySpellDamage(caster, footmen[1], 10000);
        sim.Step();
        Assert.Equal(0, sim.Player.UnitsRevived);
        Assert.Equal(0, caster.AbilityCooldownTicksRemaining);
        caster.InnerFireReadyAt = sim.Tick + 2;
        footmen[0].Hp -= 120;
        var mana = caster.Mana;
        sim.Step();
        Assert.Equal(mana + 0.1 - 33, caster.Mana, 6);
        Assert.Equal(0, footmen[0].BlessingHpBonus);
        Assert.Equal(0, sim.GetProductionArmorBonus(footmen[0].InstanceId));
        Assert.Equal(0, sim.Player.UnitsRevived);
        Assert.Equal(0, caster.ResurrectionReadyAt);
    }

    [Fact]
    public void ASecondBlessingRefreshesArmorWithoutStackingHealthOrBypassingResurrectionCooldown()
    {
        var (sim, caster, footmen) = PaladinParty();
        var wounded = footmen[0];
        wounded.Hp -= 100;
        sim.ApplySpellDamage(caster, footmen[1], 10000);
        sim.ApplySpellDamage(caster, footmen[2], 10000);
        sim.Step();
        var ready = caster.ResurrectionReadyAt;
        Assert.Equal(1, sim.Player.UnitsRevived);
        caster.StunTicksRemaining = 300;
        SimHarness.StepTicks(sim, 260);
        caster.StunTicksRemaining = 0;
        caster.X = wounded.X;
        wounded.Hp -= 100;
        var mana = caster.Mana;
        sim.Step();
        Assert.Equal(mana + 0.1 - 33, caster.Mana, 6);
        Assert.Equal(100, wounded.BlessingHpBonus);
        Assert.Equal(9, sim.GetProductionArmorBonus(wounded.InstanceId));
        Assert.Equal(ready, caster.ResurrectionReadyAt);
        Assert.Equal(1, sim.Player.UnitsRevived);
    }

    [Fact]
    public void NoEligibleCorpseStillGrantsHealthAndLeavesResurrectionReady()
    {
        var (sim, caster, footmen) = PaladinParty();
        var wounded = footmen[0];
        wounded.Hp -= 100;
        footmen[1].X = 1700;
        sim.ApplySpellDamage(caster, footmen[1], 10000);
        var enemy = new UnitState(100, FactionId.Enemy, wounded.Definition, caster.Lane, 700, 492);
        var machine = new UnitState(101, caster.Owner, wounded.Definition with { IsMechanical = true }, caster.Lane, 700, 492);
        sim.ApplySpellDamage(caster, enemy, 10000);
        sim.ApplySpellDamage(caster, machine, 10000);
        var mana = caster.Mana;
        sim.Step();
        Assert.Equal(mana + 0.1 - 33, caster.Mana, 6);
        Assert.Equal(100, wounded.BlessingHpBonus);
        Assert.Equal(0, footmen[2].BlessingHpBonus);
        Assert.Equal(0, sim.Player.UnitsRevived);
        Assert.Equal(0, caster.ResurrectionReadyAt);
    }

    [Fact]
    public void RevivedPaladinStartsWithThirtyMana()
    {
        var (sim, caster, footmen) = PaladinParty(pair: true);
        var other = sim.Units.Single(u => u != caster && u.Definition.Id == "h03C");
        sim.ApplySpellDamage(caster, other, 10000);
        footmen[0].Hp -= 100;
        sim.Step();
        var revived = Assert.Single(sim.Units, u => u != caster && u.Definition.Id == "h03C");
        Assert.NotEqual(other.InstanceId, revived.InstanceId);
        Assert.Equal(30, revived.Mana);
        Assert.Equal(1, sim.Player.UnitsRevived);
    }

    [Fact]
    public void WarlockPersonalRegenAndTriggerDistanceAreSeparateFromBurstRadius()
    {
        var sim = Match();
        Assert.True(sim.TryPlayerAction("h00K", out _));
        Assert.True(sim.TryPlayerAction("h037", out _));
        for (var index = 0; index < 3; index++)
        {
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        }
        SimHarness.StepTicks(sim, 275 + 45);
        var warlock = sim.Units.Single(u => u.Definition.Id == "n005");
        var crusader = sim.Units.Single(u => u.Definition.Id == "h03B");
        var enemies = sim.Units.Where(u => u.Owner == FactionId.Enemy).ToArray();
        Assert.Equal(2, sim.GetProductionManaRegenRate(warlock.InstanceId));
        Assert.Equal(2, sim.GetProductionManaRegenRate(crusader.InstanceId));
        foreach (var unit in sim.Units)
        {
            unit.Y = 492;
            unit.StunTicksRemaining = 500;
        }
        warlock.X = 700;
        warlock.Mana = 80;
        warlock.StunTicksRemaining = 1;
        enemies[0].X = 800;
        enemies[1].X = 1060;
        enemies[2].X = 1080;
        sim.Step();
        Assert.Equal(0, warlock.AbilityCooldownTicksRemaining);
        Assert.All(enemies, enemy => Assert.Equal(enemy.MaxHp, enemy.Hp));

        enemies[0].X = 770;
        warlock.StunTicksRemaining = 1;
        var mana = warlock.Mana;
        sim.Step();
        Assert.Equal(mana + 2.0 / 25 - 35, warlock.Mana, 6);
        Assert.Equal(300, warlock.AbilityCooldownTicksRemaining);
        Assert.False(enemies[0].IsAlive);
        Assert.False(enemies[1].IsAlive);
        Assert.Equal(enemies[2].MaxHp, enemies[2].Hp);
        Assert.Equal(1, sim.GetProductionManaRegenRate(warlock.InstanceId));
        SimHarness.StepTicks(sim, 297);
        Assert.Equal(1, sim.GetProductionManaRegenRate(warlock.InstanceId));
        sim.Step();
        Assert.Equal(2, sim.GetProductionManaRegenRate(warlock.InstanceId));
    }

    [Fact]
    public void HornUsesManaForAPulseAndHastePersistsAfterLeavingRange()
    {
        var sim = Match();
        Assert.True(sim.TryPlayerAction("h000", out _));
        Assert.True(sim.TryPlayerAction("h000", out _));
        SimHarness.StepTicks(sim, 525);
        var near = sim.Units[0];
        var far = sim.Units[1];
        Assert.True(sim.TryPlayerAction("h010", out _));
        var horn = sim.Player.Slots[2]!;
        near.X = horn.CenterX + 499;
        far.X = horn.CenterX + 501;
        near.Y = far.Y = horn.CenterY;
        near.StunTicksRemaining = far.StunTicksRemaining = 2000;
        SimHarness.StepUntil(sim, () => near.HasteExpiresAt > 0, 225);
        var cast = sim.Tick;
        Assert.Equal(25, horn.AttackCooldownTicksRemaining);
        Assert.Equal(0, horn.Mana, 6);
        Assert.Equal(0.33, sim.GetProductionAttackSpeedBonus(near.InstanceId), 6);
        Assert.Equal(0, sim.GetProductionAttackSpeedBonus(far.InstanceId));
        Assert.Equal(cast + 1500, near.HasteExpiresAt);

        SimHarness.StepTicks(sim, 174);
        Assert.Equal(cast + 1500, near.HasteExpiresAt);
        sim.Step();
        Assert.Equal(cast + 175 + 1500, near.HasteExpiresAt);
        near.X = far.X;
        Assert.True(sim.TryPlayerBuyPassiveItem("I00A", out _));
        Assert.Equal(153, sim.GetProductionAttackCooldownTicks(near.InstanceId, 10));
        Assert.Equal(192, sim.GetProductionAttackCooldownTicks(far.InstanceId, 10));
        SimHarness.StepTicks(sim, 1499);
        Assert.Equal(0.33, sim.GetProductionAttackSpeedBonus(near.InstanceId), 6);
        sim.Step();
        Assert.Equal(0, sim.GetProductionAttackSpeedBonus(near.InstanceId));
    }

    [Fact]
    public void ManaRuneAppliesOnlyToBuildingsAndTwoHornsRefreshOneBuff()
    {
        var sim = Match();
        SimHarness.StepTicks(sim, 1225);
        Assert.True(sim.TryPlayerAction("h037", out _));
        SimHarness.StepTicks(sim, 215);
        Assert.True(sim.TryPlayerPlace("h010", 576, 360, out _));
        Assert.True(sim.TryPlayerPlace("h010", 800, 725, out _));
        SimHarness.StepTicks(sim, 60);
        var crusader = Assert.Single(sim.Units);
        crusader.StunTicksRemaining = 300;
        crusader.X = 575;
        crusader.Y = 560;
        var horns = sim.Player.Slots.OfType<BuildingState>().Where(b => b.Definition.Id == "h010").ToArray();
        Assert.Equal(2, horns.Length);
        Assert.True(sim.TryPlayerBuyPassiveItem("I00E", out _));
        var mana = horns[0].Mana;
        SimHarness.StepTicks(sim, 25);
        Assert.Equal(2, sim.GetProductionManaRegenRate(crusader.InstanceId));
        Assert.All(horns, horn => Assert.Equal(mana + 1.12, horn.Mana, 6));
        SimHarness.StepUntil(sim, () => crusader.HasteExpiresAt > 0, 160);
        Assert.All(horns, horn => Assert.Equal(25, horn.AttackCooldownTicksRemaining));
        Assert.Equal(0.33, sim.GetProductionAttackSpeedBonus(crusader.InstanceId), 6);
    }

    [Theory]
    [InlineData(false, 70)]
    [InlineData(true, 80)]
    public void WeaponProcFacesItsTarget_AndForkIsCappedAtFour(bool fork, int spellDamage)
    {
        var sim = Match();
        Assert.True(sim.TryPlayerAction(fork ? "h015" : "h006", out _));
        if (fork)
        {
            SimHarness.StepTicks(sim, 25);
            Assert.True(sim.TryPlayerUpgrade("h09J", 0, out _));
        }
        // Sync the seven enemy h000 first spawns (place + 25 + 250) with the
        // single player attacker: h006 spawns at 25 + 250 = 275 (place the
        // enemy barracks at tick 0), while h09J spawns at 50 + 650 = 700 under
        // its round 35 26s cycle (place the enemy barracks at tick 425). Then
        // wait 40 ticks for the 1.5s spawn protection to expire.
        if (fork)
        {
            SimHarness.StepTicks(sim, 400);
        }
        for (var index = 0; index < 7; index++)
        {
            Assert.True(sim.TryIssueAction(FactionId.Enemy, "h000", out _));
        }
        SimHarness.StepTicks(sim, 275 + 40);
        var attacker = sim.Units.Single(u => u.Owner == FactionId.Player);
        attacker.X = 700;
        attacker.Y = 492;
        var enemies = sim.Units.Where(u => u.Owner == FactionId.Enemy).ToArray();
        (double X, double Y)[] offsets = [(100, 0), (180, 0), (230, 25), (300, 30),
            (350, 0), (-180, 0), (10, 220)];
        for (var index = 0; index < enemies.Length; index++)
        {
            enemies[index].X = attacker.X + offsets[index].X;
            enemies[index].Y = attacker.Y + offsets[index].Y;
            enemies[index].StunTicksRemaining = 100;
        }

        // A0C8 rolls 25%. Retry landed attacks until the first proc with a fixed seed.
        for (var attempt = 0; attempt < 30 && attacker.ConeReadyAt == 0; attempt++)
        {
            enemies[0].Hp = enemies[0].MaxHp;
            attacker.AttackCooldownTicksRemaining = 0;
            sim.Step();
        }
        Assert.Equal(sim.Tick + (fork ? 22 : 1), attacker.ConeReadyAt);
        Assert.True(enemies[0].Hp < enemies[0].MaxHp - spellDamage);
        for (var index = 1; index < enemies.Length; index++)
        {
            var expected = index < (fork ? 4 : 5) ? spellDamage : 0;
            // Later units receive one tick of natural regeneration after the hit.
            var regen = expected > 0 ? enemies[index].Definition.HpRegen / 25 : 0;
            Assert.Equal(expected - regen, enemies[index].MaxHp - enemies[index].Hp, 5);
        }
        if (fork)
        {
            var hp = enemies[1].Hp;
            attacker.AttackCooldownTicksRemaining = 0;
            enemies[0].Hp = enemies[0].MaxHp;
            sim.Step();
            Assert.True(enemies[1].Hp >= hp);
            sim.ApplySpellDamage(enemies[0], attacker, 100);
            Assert.Equal(100 * 0.7 * 0.3, attacker.MaxHp - attacker.Hp, 6);
        }
    }

    [Theory]
    [InlineData("h000", 1.35, false)]
    [InlineData("h003", 1.50, false)]
    [InlineData("h004", 3.50, false)]
    [InlineData("h003", 1.50, true)]
    public void RepeatedAttacksCarryFractionalTicks(string building, double interval, bool haste)
    {
        var sim = Match();
        Assert.True(sim.TryPlayerAction(building, out _));
        SimHarness.StepUntil(sim, () => sim.Units.Count > 0, 700);
        var attacker = Assert.Single(sim.Units);
        Assert.True(sim.TrySetPlayerAutoSpawn(0, false, out _));
        if (haste)
        {
            attacker.HasteExpiresAt = sim.Tick + 5000;
        }
        SimHarness.StepUntil(sim, () => attacker.AttackCooldownTicksRemaining > 0, 500);
        var first = sim.Tick;
        for (var count = 1; count <= 20; count++)
        {
            var actualTicks = attacker.AttackCooldownTicksRemaining;
            var next = sim.GetProductionAttackCooldownTicks(attacker.InstanceId, interval);
            SimHarness.StepTicks(sim, actualTicks);
            Assert.Equal(next, attacker.AttackCooldownTicksRemaining);
            var ideal = count * interval * 25 / (haste ? 1.33 : 1);
            Assert.InRange(Math.Abs(sim.Tick - first - ideal), 0, 0.500001);
        }
    }
}
