using BastionDuel.Game;
using Xunit;

namespace BastionDuel.Core.Tests;

public sealed class ZoneCaptionPlacementTests
{
    private static readonly BuildingLabelLayout.Box Field = new(4f, 104f, 1912f, 704f);

    [Fact]
    public void OverviewPlayerCaption_UsesLeftGutterOutsideZone()
    {
        var zones = new[] { new BuildingLabelLayout.Box(120f, 130f, 360f, 180f) };
        var ok = BuildingLabelLayout.TryPlaceZoneCaption(
            zones[0], Field, isPlayer: true, pillWidth: 112f, zones, selfIndex: 0, Array.Empty<BuildingLabelLayout.Box>(), out var pill);
        Assert.True(ok);
        Assert.False(pill.Intersects(zones[0]));
        Assert.True(pill.Inside(Field));
        Assert.Equal(zones[0].X - 112f - 4f, pill.X, 3);
    }

    [Fact]
    public void ZoomedEnemyZoneWithRightEdgeOffScreen_NeverLeavesScreenOrOverlapsZone()
    {
        // Camera zoomed to 0.58 centered at x=1500: AI zone right edge lands far off-screen right.
        var zones = new[]
        {
            new BuildingLabelLayout.Box(-410f, 120f, 560f, 180f),
            new BuildingLabelLayout.Box(-410f, 560f, 560f, 180f),
            new BuildingLabelLayout.Box(2100f, 120f, 440f, 180f),
            new BuildingLabelLayout.Box(2100f, 560f, 440f, 180f),
        };
        for (var i = 0; i < zones.Length; i++)
        {
            var ok = BuildingLabelLayout.TryPlaceZoneCaption(
                zones[i], Field, isPlayer: i < 2, pillWidth: 92f, zones, i, Array.Empty<BuildingLabelLayout.Box>(), out var pill);
            if (!ok) continue;
            Assert.True(pill.Inside(Field));
            Assert.False(pill.Intersects(zones[i]));
            for (var j = 0; j < zones.Length; j++)
            {
                if (j != i) Assert.False(pill.Intersects(zones[j]));
            }
        }
    }

    [Fact]
    public void CloseZoomZoneCoversEntireFieldHeight_OmitsCaptionInsteadOfOverlapping()
    {
        var zones = new[] { new BuildingLabelLayout.Box(-200f, -40f, 900f, 1000f) };
        var ok = BuildingLabelLayout.TryPlaceZoneCaption(
            zones[0], Field, isPlayer: true, pillWidth: 92f, zones, 0, Array.Empty<BuildingLabelLayout.Box>(), out _);
        Assert.False(ok);
    }

    [Fact]
    public void ZoneCaptionNeverOverlapsExistingBuildingBadges()
    {
        var zone = new BuildingLabelLayout.Box(120f, 130f, 360f, 180f);
        var badgeBlockingGutter = new BuildingLabelLayout.Box(0f, 120f, 120f, 60f);
        var ok = BuildingLabelLayout.TryPlaceZoneCaption(
            zone, Field, isPlayer: true, pillWidth: 100f, new[] { zone }, 0, new[] { badgeBlockingGutter }, out var pill);
        if (ok)
        {
            Assert.False(pill.Intersects(badgeBlockingGutter));
            Assert.False(pill.Intersects(zone));
        }
    }
}
