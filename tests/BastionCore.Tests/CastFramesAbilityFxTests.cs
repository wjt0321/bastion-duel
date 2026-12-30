using System.Reflection;
using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using Xunit;

namespace BastionDuel.Core.Tests;

/// <summary>
/// Verifies that every unit we mounted castFrames onto can actually emit
/// DrivesCastAnimation=true self-sourced RecentAbilityFx (BattleView's
/// _lastCastFxTick lookup key since iteration 82). Units whose abilities only
/// emit passive on-attack / proc / phase-shift FX (e.g. n005, h013, n02U, n02H)
/// must not be given dead castFrames that hijack normal swing poses.
/// Uses a deterministic isolated sandbox (fixed seed, no AI economy): injured
/// allies are placed BEHIND the caster so enemies engage the caster directly,
/// and mana is topped up so ability triggers are not starved by OOM.
/// </summary>
public class CastFramesAbilityFxTests
{
    private static readonly GameData Data =
        GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);

    private static long _nextInstanceId = 700000;

    public static IEnumerable<object[]> NewCastUnitIds()
    {
        foreach (var id in new[]
        {
            "h03C", "h03B", "h00W", "h02M", "h00U", "h07B",
            "n01Y", "n02W", "n027", "n013",
        })
        {
            yield return new object[] { id };
        }
    }

    [Theory]
    [MemberData(nameof(NewCastUnitIds))]
    public void NewCastMountedUnit_TriggersSelfSourcedRecentAbilityFx(string unitId)
    {
        var def = Data.GetUnit(unitId);
        var race = NativeRace(unitId);
        var rSlice = Data.GetRaceSlice(race);
        var eSlice = Data.GetRaceSlice("人類");
        var simData = Data
            .WithSlice(rSlice with { Castle = rSlice.Castle with { MaxHp = 10000000 } })
            .WithSlice(eSlice with { Castle = eSlice.Castle with { MaxHp = 10000000 } });
        var sim = new BattleSimulation(
            simData, 777, enableAi: false, enableTechMode: true,
            playerRace: race, enemyRace: "人類");

        var units = (List<UnitState>)typeof(BattleSimulation)
            .GetField("_units", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(sim)!;
        units.Clear();

        var laneY = BattleGeometry.LaneCenterY(BattleLane.Single);
        UnitState Mk(UnitDefinition d, FactionId f, double x) => new(
            Interlocked.Increment(ref _nextInstanceId), f, d, BattleLane.Single, x, laneY)
        {
            Mana = d.ManaStart,
            SpawnProtectionTicksRemaining = 0,
        };

        var caster = Mk(def, FactionId.Player, 1000);
        units.Add(caster);

        var tank = Data.GetUnit("hfoo") with { MaxHp = 3000, HpRegen = 0 };
        var allyA = Mk(tank, FactionId.Player, 920);
        var allyB = Mk(tank, FactionId.Player, 860);
        units.Add(allyA);
        units.Add(allyB);

        long maxEv = 0;
        var selfFxCount = 0;
        var castDriveCount = 0;
        var kinds = new HashSet<AbilityFxKind>();
        var driveKinds = new HashSet<AbilityFxKind>();
        var rng = new Random(12345);
        var spawnCounter = 0;

        for (var t = 0; t < 4000; t++)
        {
            sim.Step();
            units.RemoveAll(u => !u.IsAlive);
            if (!caster.IsAlive || caster.Hp < caster.MaxHp * 0.25)
            {
                caster.Hp = caster.MaxHp;
            }
            if (!units.Contains(caster)) units.Add(caster);
            if (caster.X < 700 || caster.X > 1300) caster.X = Math.Clamp(caster.X, 700, 1300);
            caster.Mana = Math.Max(caster.Mana, Math.Max(120, def.ManaStart));

            // Allies kept on the BACK side (x < caster.X) so they never body-block enemy hits on caster.
            if (!units.Contains(allyA)) units.Add(allyA);
            if (!units.Contains(allyB)) units.Add(allyB);
            allyA.X = caster.X - 80; allyA.Y = laneY;
            allyB.X = caster.X - 140; allyB.Y = laneY;
            if (allyA.Hp < allyA.MaxHp * 0.2) allyA.Hp = allyA.MaxHp * 0.4;
            if (allyB.Hp < allyB.MaxHp * 0.2) allyB.Hp = allyB.MaxHp * 0.4;

            var aliveEnemies = units.Count(u => u.Owner == FactionId.Enemy && u.IsAlive);
            for (var i = aliveEnemies; i < 5; i++)
            {
                spawnCounter++;
                var fly = spawnCounter % 5 == 0;
                var e = Mk(tank with { IsFlying = fly, TargetType = fly ? "air" : "ground" },
                    FactionId.Enemy, caster.X + 55 + rng.NextDouble() * 290);
                if (fly) e.Y = laneY - 25;
                e.Mana = 0;
                units.Add(e);
            }

            foreach (var fx in sim.RecentAbilityFx)
            {
                if (fx.EventId <= maxEv) continue;
                maxEv = Math.Max(maxEv, fx.EventId);
                if (fx.SourceInstanceId == caster.InstanceId)
                {
                    selfFxCount++;
                    kinds.Add(fx.Kind);
                    if (fx.DrivesCastAnimation)
                    {
                        castDriveCount++;
                        driveKinds.Add(fx.Kind);
                    }
                }
            }
        }

        Assert.True(
            castDriveCount > 0,
            $"{unitId} ({race}) emitted zero DrivesCastAnimation self-sourced events in 4000 ticks " +
            $"(selfFxCount={selfFxCount}, allKinds={string.Join(',', kinds)}, driveKinds={string.Join(',', driveKinds)}); " +
            "passive cleave/orb FX alone would turn its swings into cast poses.");
    }

    private static string NativeRace(string uid)
    {
        foreach (var kv in Data.RaceSlices)
        {
            foreach (var bid in kv.Value.Buildings)
            {
                if (Data.Buildings.TryGetValue(bid, out var bd) && bd.SpawnUnitId == uid)
                    return kv.Key;
            }
        }
        return "人類";
    }
}
