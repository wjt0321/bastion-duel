using BastionDuel.Core.Data;
using BastionDuel.Core.Simulation;
using BastionDuel.Game;

namespace BastionDuel.Core.Tests;

public sealed class BuildingLabelLayoutTests
{
    // Screen-space geometry from human_production.json and UiLayout at 1920x1080.
    private static readonly float WorldScaleX = 1920f / (float)BattleGeometry.ArenaWidth;
    private static readonly float FootW = 208f * WorldScaleX; // 138.6667
    private const float FootH = 84f;
    private const float TopHudHeight = 100f;
    private const float TallPanelTop = 784f;
    private const float LegacyPanelTop = 858f;

    private static BuildingLabelLayout.Box Footprint(float centerXScreen, float centerYScreen) =>
        new(centerXScreen - FootW * 0.5f, centerYScreen - FootH * 0.5f, FootW, FootH);

    private static BuildingLabelLayout.Box BadgeFor(float centerXScreen, float centerYScreen, float textWidth = 56f)
    {
        var fp = Footprint(centerXScreen, centerYScreen);
        return BuildingLabelLayout.ComputeNameBadge(fp.X, fp.Y, fp.Width, fp.Height, textWidth);
    }

    [Fact]
    public void DefaultUpperRowZeroBadgeIsBelowTopHudAndCaption()
    {
        // DefaultPlacementCenter for upper row 0: y = 128 + 286*0.5 - 92 = 179.
        // Old topY-24 pill landed at y=84..106 and got covered by the 0..100 top HUD.
        var badge = BadgeFor(176f + 238.66f, 179f, textWidth: 56f);
        Assert.True(badge.Y >= 161f + 30f, $"badge top {badge.Y} must stay well below caption bottom 161");
        Assert.True(badge.Y > TopHudHeight + 50f);
        Assert.True(badge.EndY <= Footprint(0, 179f).EndY + 0.01f);
    }

    [Fact]
    public void BadgeIsAlwaysContainedInsideFootprintAndAboveHpBar()
    {
        foreach (var panelTop in new[] { TallPanelTop, LegacyPanelTop })
        {
            foreach (var (zoneY, zoneH) in new[] { (128f, 286f), (676f, 176f) })
            {
                var minCenterY = Math.Max(zoneY + FootH * 0.5f, TopHudHeight + FootH * 0.5f);
                var maxCenterY = Math.Min(zoneY + zoneH - FootH * 0.5f, panelTop - FootH * 0.5f - 2f);
                for (var cy = minCenterY; cy <= maxCenterY + 0.01f; cy += 1.5f)
                {
                    foreach (var textW in new[] { 24f, 56f, 112f, 126f })
                    {
                        var fp = Footprint(300f, cy);
                        var badge = BuildingLabelLayout.ComputeNameBadge(fp.X, fp.Y, fp.Width, fp.Height, textW);
                        Assert.True(badge.Inside(fp), $"badge {badge} not inside footprint {fp}");
                        Assert.True(badge.Width <= fp.Width + 0.01f);
                        var footY = BuildingLabelLayout.FootY(fp.Y, fp.Height);
                        Assert.True(badge.EndY <= footY - 8f + 0.01f, "badge must stay >=12px above HP bar (footY+4)");
                    }
                }
            }
        }
    }

    [Fact]
    public void BadgeNeverCollidesWithZoneCaptionsForInZonePlacements()
    {
        foreach (var (zoneY, zoneH) in new[] { (128f, 286f), (676f, 176f) })
        {
            var captionBand = new BuildingLabelLayout.Box(0f, zoneY + 6f, 1920f, 27f);
            var minCenterY = Math.Max(zoneY + FootH * 0.5f, TopHudHeight + FootH * 0.5f);
            var maxCenterY = Math.Min(zoneY + zoneH - FootH * 0.5f, TallPanelTop - FootH * 0.5f - 2f);
            for (var cy = minCenterY; cy <= maxCenterY + 0.01f; cy += 1f)
            {
                var badge = BadgeFor(400f, cy, textWidth: 126f);
                Assert.False(badge.Intersects(captionBand), $"cy={cy} badge={badge} hit caption band {captionBand}");
            }
        }
    }

    [Fact]
    public void DefaultFifteenSlotGridBadgesNeverOverlapEachOther()
    {
        var data = GameDataLoader.LoadProductionFromDirectory(TestData.DirectoryPath);
        var sim = new BattleSimulation(data, seed: 1, enableAi: false);
        var positions = new List<(float X, float Y)>();
        for (var slot = 0; slot < 15; slot++)
        {
            var (wx, wy) = sim.DefaultPlacementCenterForSlot(FactionId.Player, slot);
            positions.Add(((float)wx * WorldScaleX, (float)wy));
        }

        // Footprint rects (208x84 logical, 83.2x84 screen at ArenaWidth=4800) must
        // not overlap. (The 128px art canvas is bottom-anchored at footY with wide
        // transparent margins and 92px row spacing is classic layout geometry.)
        var foots = positions.Select(p => Footprint(p.X, p.Y)).ToList();
        for (var i = 0; i < foots.Count; i++)
        {
            for (var j = i + 1; j < foots.Count; j++)
            {
                Assert.False(foots[i].Intersects(foots[j]), $"default slot footprints {i} and {j} overlap");
            }
        }

        var badges = positions.Select(p => BadgeFor(p.X, p.Y, textWidth: 126f)).ToList();
        for (var i = 0; i < badges.Count; i++)
        {
            for (var j = i + 1; j < badges.Count; j++)
            {
                Assert.False(badges[i].Intersects(badges[j]), $"default slot badges {i} and {j} overlap");
            }
        }
    }

    [Fact]
    public void LongNineCharNameCapsBadgeWidthToFootprint()
    {
        // 9 Chinese chars at 14pt measure about 126px.
        var badge = BadgeFor(245f, 179f, textWidth: 126f);
        Assert.True(badge.Width <= FootW + 0.01f);
        Assert.Equal(FootW, badge.Width, precision: 3);
    }

    [Fact]
    public void UpgradeTagStaysBelowBarsAndSeparateFromBadge()
    {
        var fp = Footprint(245f, 179f);
        var footY = BuildingLabelLayout.FootY(fp.Y, fp.Height);
        var badge = BuildingLabelLayout.ComputeNameBadge(fp.X, fp.Y, fp.Width, fp.Height, 56f);
        var tag = BuildingLabelLayout.ComputeUpgradeTag(fp.X, fp.Y, fp.Width, fp.Height, 98f);
        Assert.True(tag.Y >= footY + 16f + 4f - 0.01f);
        Assert.False(tag.Intersects(badge));
    }
}
