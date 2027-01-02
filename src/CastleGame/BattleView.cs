using BastionDuel.Core.Ui;
using BastionDuel.Core.Data;
using BastionDuel.Core.Rules;
using BastionDuel.Core.Simulation;
using Godot;

namespace BastionDuel.Game;

/// <summary>Layout shared by the painted view and the real Button children.</summary>
public static class UiLayout
{
    public const float Width = 1920f;
    public const float Height = 1080f;
    public const int MinWindowWidth = 1280;
    public const int MinWindowHeight = 720;
    public const float TopHudHeight = 88f;
    public const float BottomPanelTop = 848f;
    public const float ActionButtonX = 40f;
    public const float ActionButtonY = 932f;
    public const float ActionButtonHeight = 54f;
    public const float ActionButtonRowGap = 6f;
    public const float LineageButtonWidth = 260f;
    public const float LineageButtonGap = 24f;
    public const float LineageFamilyGap = 44f;
    public const float OtherButtonWidth = 335f;
    public const float OtherButtonGap = 8f;
    public const float GuidancePanelX = 40f;
    public const float GuidancePanelY = 878f;
    public const float GuidancePanelWidth = 1700f;
    public const float GuidancePanelHeight = 48f;
    public const float RestartButtonX = 1759f;
    public const float RestartButtonWidth = 129f;
    public const float RestartButtonHeight = 114f;

    /// <summary>
    /// Hotkey order 1–9 follows the visual families: army upgrades, rifle
    /// upgrades, then independent buildings. Values are canonical action
    /// indexes from GetPlayerActions/slice.Buildings.
    /// </summary>
    public static readonly int[] ActionHotkeyOrder = { 0, 2, 3, 1, 7, 8, 4, 5, 6 };
    public static readonly int[] ProductionActionHotkeyOrder = Enumerable.Range(0, 17).ToArray();

    /// <summary>Sequential 1–9 / 0 / F1.. hotkey order for a production bar of the given size.</summary>
    public static int[] ProductionHotkeyOrder(int actionCount) =>
        Enumerable.Range(0, actionCount).ToArray();

    // Production bottom panel: the left 1388 px hold data-driven upgrade-line
    // rows built by ProductionBarLayout (3-node chains, 2-node chains beside
    // the legend, then standalone buildings); the right 2x3 column holds the
    // six production tools (shop, auto-spawn, tech, buy wood, food, restart).
    public const float ProductionButtonY = 860f;
    public const float ProductionToolX = 1596f;
    public const float ProductionToolY = 860f;
    public const float ProductionToolWidth = 150f;
    public const float ProductionToolHeight = 64f;
    public const float ProductionToolGapX = 8f;
    public const float ProductionToolGapY = 8f;

    /// <summary>87.3.1 status strip above the dock (x 410–1510, y 812–848).</summary>
    public static readonly Rect2 StatusBarRect = new(410f, 812f, 1100f, 36f);

    /// <summary>87.3.1 orb quick buttons docked to the right of the status strip.</summary>
    public static readonly Rect2 OrbButtonRectA = new(1520f, 812f, 184f, 36f);
    public static readonly Rect2 OrbButtonRectB = new(1712f, 812f, 184f, 36f);

    /// <summary>Optional 1:1 uniform camera (--pixel-camera). Default off.</summary>
    public static bool UniformCameraEnabled { get; set; }
    public static float MinOverviewZoom => UnitAnimationTiming.ComputeOverviewZoom(Width, CameraArenaWidth);
    public const float DefaultTacticalZoom = 0.58f;
    public const float MaxCameraZoom = 0.85f;
    public static float CameraZoom { get; set; } = Width / (float)BattleGeometry.ArenaWidth;
    public static float TargetCameraZoom { get; set; } = Width / (float)BattleGeometry.ArenaWidth;
    public static double CameraCenterWorldX { get; set; } = BattleGeometry.ArenaWidth * 0.5;
    public static double TargetCameraCenterWorldX { get; set; } = BattleGeometry.ArenaWidth * 0.5;
    public static double CameraArenaWidth { get; set; } = BattleGeometry.ArenaWidth;
    public static bool CameraAutoFollowFrontline { get; set; }

    /// <summary>87.2.1 tactical minimap strip directly below the 88px top bar (x 24-1896, y 88-110).</summary>
    public static readonly Rect2 MinimapRect = new(24f, TopHudHeight, Width - 48f, 22f);

    /// <summary>87.2.1 top-bar zones (y 0-88): left 18-718, centre 734-1186, right 1202-1902.</summary>
    public const float TopZoneLeftX = 18f;
    public const float TopZoneLeftEnd = 718f;
    public const float TopZoneCenterX = 734f;
    public const float TopZoneCenterEnd = 1186f;
    public const float TopZoneRightX = 1202f;
    public const float TopZoneRightEnd = 1902f;

    /// <summary>87.2.1 faction badge 58x58, castle bar 286x22 and the four resource chips.</summary>
    public const float TopBadgeSize = 58f;
    public const float TopBadgeY = 15f;
    public const float TopBarWidth = 286f;
    public const float TopBarHeight = 22f;
    public const float TopBarY = 52f;
    public const float TopChipsWidth = 328f;
    public const float TopChipsY = 55f;

    /// <summary>87.2.3 centre-row chips (speed / pause / camera) and the Q tactical strike capsule.</summary>
    public static readonly Rect2 SpeedChipRect = new(734f, 6f, 52f, 28f);
    public static readonly Rect2 PauseChipRect = new(794f, 6f, 44f, 28f);
    public static readonly Rect2 CameraChipRect = new(846f, 6f, 84f, 28f);
    public static readonly Rect2 StrikeChipRect = new(1038f, 43f, 148f, 24f);

    /// <summary>87.2.2 midfield sentence rect (hover / onboarding anchor for lane settlement details).</summary>
    public static readonly Rect2 TopMidfieldRect = new(734f, 43f, 296f, 24f);

    public static float WorldScaleX => UniformCameraEnabled
        ? 1f
        : Math.Clamp(CameraZoom, MinOverviewZoom, MaxCameraZoom);

    /// <summary>Uniform scale relative to the calibrated tactical frame (s / DefaultTacticalZoom); 1 in --pixel-camera.</summary>
    public static float WorldScaleY => UnitAnimationTiming.ComputeUniformWorldScaleY(WorldScaleX, DefaultTacticalZoom, UniformCameraEnabled);

    /// <summary>Screen Y anchor kept fixed while zooming; world anchor shares the same coordinate at k=1.</summary>
    public const float AnchorScreenY = 468f;
    public const double WorldAnchorY = 468.0;

    public static bool IsOverviewCamera => !UniformCameraEnabled && WorldScaleX <= MinOverviewZoom + 0.008f;

    public static void SetCameraState(float zoom, double centerWorldX, bool immediate = true)
    {
        var clampedZoom = Math.Clamp(zoom, MinOverviewZoom, MaxCameraZoom);
        var clampedX = UnitAnimationTiming.ClampCameraCenterX(centerWorldX, clampedZoom, Width, CameraArenaWidth);
        TargetCameraZoom = clampedZoom;
        TargetCameraCenterWorldX = clampedX;
        if (immediate)
        {
            CameraZoom = clampedZoom;
            CameraCenterWorldX = clampedX;
        }
    }

    public static void ResetToOverviewCamera()
    {
        CameraAutoFollowFrontline = false;
        SetCameraState(MinOverviewZoom, CameraArenaWidth * 0.5, immediate: true);
    }

    public static void ResetToTacticalStartCamera()
    {
        CameraAutoFollowFrontline = false;
        // Frame the player's fortress + build zone + east road toward the central bridge.
        SetCameraState(DefaultTacticalZoom, 0.0, immediate: true);
    }

    public static void StepCameraSmoothing(double deltaSeconds)
    {
        if (UniformCameraEnabled)
        {
            return;
        }

        var dt = Math.Clamp(deltaSeconds, 0.0, 0.1);
        var alpha = 1.0 - Math.Exp(-14.0 * dt);
        CameraZoom = Math.Clamp((float)(CameraZoom + (TargetCameraZoom - CameraZoom) * alpha), MinOverviewZoom, MaxCameraZoom);
        TargetCameraCenterWorldX = UnitAnimationTiming.ClampCameraCenterX(TargetCameraCenterWorldX, TargetCameraZoom, Width, CameraArenaWidth);
        CameraCenterWorldX = UnitAnimationTiming.ClampCameraCenterX(
            CameraCenterWorldX + (TargetCameraCenterWorldX - CameraCenterWorldX) * alpha,
            CameraZoom,
            Width,
            CameraArenaWidth);
    }

    public static float WorldX(double x) => (float)((x - CameraCenterWorldX) * WorldScaleX + Width * 0.5f);
    public static float WorldY(double y) => UnitAnimationTiming.MapWorldYToScreen(y, WorldScaleY, WorldAnchorY, AnchorScreenY);
    public static Vector2 WorldPoint(double x, double y) => new(WorldX(x), WorldY(y));
    public static Rect2 WorldRect(double x, double y, double w, double h) =>
        new(WorldX(x), WorldY(y), (float)(w * WorldScaleX), (float)(h * WorldScaleY));
    public static Vector2 WorldToScreen(Vector2 world) => new(WorldX(world.X), WorldY(world.Y));
    public static Vector2 ScreenToWorld(Vector2 screen) =>
        new((float)((screen.X - Width * 0.5f) / WorldScaleX + CameraCenterWorldX),
            (float)UnitAnimationTiming.MapScreenYToWorld(screen.Y, WorldScaleY, WorldAnchorY, AnchorScreenY));

    /// <summary>Which construction plot a world point belongs to (nearest on ties).</summary>
    public static PlacementPlot PlotForPoint(BattleSimulation sim, FactionId faction, double x, double y)
    {
        var upper = sim.GetPlacementZone(faction, PlacementPlot.Upper);
        var lower = sim.GetPlacementZone(faction, PlacementPlot.Lower);
        bool Contains(PlacementZoneConfig zone) =>
            x >= zone.X && x <= zone.X + zone.Width && y >= zone.Y && y <= zone.Y + zone.Height;
        if (Contains(upper))
        {
            return PlacementPlot.Upper;
        }

        if (Contains(lower))
        {
            return PlacementPlot.Lower;
        }

        var upperCenter = upper.Y + upper.Height * 0.5;
        var lowerCenter = lower.Y + lower.Height * 0.5;
        return Math.Abs(y - upperCenter) <= Math.Abs(y - lowerCenter)
            ? PlacementPlot.Upper
            : PlacementPlot.Lower;
    }

    public static string PlotName(PlacementPlot plot) =>
        plot == PlacementPlot.Upper ? "上部" : "下部";

    public static Vector2 ProductionToolButtonPosition(int slot) =>
        new(
            ProductionToolX + (slot % 2) * (ProductionToolWidth + ProductionToolGapX),
            ProductionToolY + (slot / 2) * (ProductionToolHeight + ProductionToolGapY));

    public static Vector2 ProductionToolButtonSize() => new(ProductionToolWidth, ProductionToolHeight);

    public const int ProductionActionButtonFontSize = 12;
    public const int ProductionToolFontSize = 12;

    public static string ProductionHotkeyLabel(int hotkeyOrder) =>
        hotkeyOrder < 9 ? (hotkeyOrder + 1).ToString()
        : hotkeyOrder == 9 ? "0"
        : $"F{hotkeyOrder - 9}";

    /// <summary>Formatted hotkey range for a bar with the given number of action cells.</summary>
    public static string HotkeyHint(int actionCount)
    {
        if (actionCount <= 0)
        {
            return string.Empty;
        }

        if (actionCount <= 9)
        {
            return $"1–{actionCount}";
        }

        var hint = "1–9／0";
        var functionKeyCount = actionCount - 10;
        return functionKeyCount > 0 ? $"{hint}／F1–F{functionKeyCount}" : hint;
    }

    /// <summary>
    /// Production colour families for the production bar. Every upgrade
    /// chain shares one colour; standalone troop buildings and the four
    /// functional buildings keep their own distinct family colour.
    /// </summary>
    public static UiKit.ActionFamily ProductionActionFamily(string buildingId) =>
        buildingId switch
        {
            "h000" or "h039" or "h036" => UiKit.ActionFamily.Army,
            "h003" or "h05D" or "h0A1" => UiKit.ActionFamily.Rifle,
            "h037" or "h038" => UiKit.ActionFamily.Church,
            "h015" or "h09J" => UiKit.ActionFamily.Griffin,
            "h006" => UiKit.ActionFamily.FireMage,
            "h00K" => UiKit.ActionFamily.ArcaneSanctum,
            "h004" => UiKit.ActionFamily.WeaponLab,
            "h008" or "h010" or "h001" or "h05G" => UiKit.ActionFamily.Support,
            // Night Elf chains keep the same colour language: three-step
            // hunter line, three-step shadow line, two-step moon line,
            // two-step stone line and one colour per standalone building.
            "h00S" or "h03D" or "h03E" => UiKit.ActionFamily.Army,
            "h07M" or "h07L" or "h028" => UiKit.ActionFamily.Rifle,
            "h088" or "h07D" => UiKit.ActionFamily.Church,
            "h07O" or "h07N" => UiKit.ActionFamily.Griffin,
            "h00B" => UiKit.ActionFamily.ArcaneSanctum,
            "h073" => UiKit.ActionFamily.WeaponLab,
            "h011" => UiKit.ActionFamily.Support,
            // Mechanical chains: one colour per upgrade line, functional
            // buildings in the neutral support family.
            "h05X" or "h09I" or "h09B" or "h09H" => UiKit.ActionFamily.Army,
            "h05T" or "h09P" => UiKit.ActionFamily.Rifle,
            "h05J" or "h09L" => UiKit.ActionFamily.Griffin,
            "h05V" or "h097" => UiKit.ActionFamily.Church,
            "h06J" or "h05R" => UiKit.ActionFamily.ArcaneSanctum,
            "h05U" => UiKit.ActionFamily.WeaponLab,
            "h05M" => UiKit.ActionFamily.FireMage,
            "h05L" => UiKit.ActionFamily.Army,
            "h09T" or "h069" => UiKit.ActionFamily.Support,
            // Orc chains: warrior hall, kodo fork, shaman tent, troll hut,
            // falcon camp, siege factory and spirit hall keep the same
            // colour-per-upgrade-line language as the other three races.
            "h029" or "h02U" or "h031" => UiKit.ActionFamily.Army,
            "h02K" or "h092" or "h035" => UiKit.ActionFamily.Rifle,
            "h02B" or "h02J" => UiKit.ActionFamily.Church,
            "h02H" or "h05E" => UiKit.ActionFamily.Griffin,
            "h02P" => UiKit.ActionFamily.FireMage,
            "h02I" => UiKit.ActionFamily.WeaponLab,
            "o000" => UiKit.ActionFamily.ArcaneSanctum,
            // North chains: snow wolf line, frost claw line, winter hall,
            // frost sanctum mage line, igloo fork, blue dragon line and
            // mammoth cave keep the same colour-per-upgrade-line language.
            "h049" or "h04F" or "h03W" => UiKit.ActionFamily.Army,
            "h03T" or "h043" => UiKit.ActionFamily.Rifle,
            "h03S" => UiKit.ActionFamily.Griffin,
            "h03K" or "h03J" or "h021" => UiKit.ActionFamily.ArcaneSanctum,
            "h02E" or "h03U" or "h02F" => UiKit.ActionFamily.FireMage,
            "h03I" or "h02G" => UiKit.ActionFamily.Church,
            "h03Q" => UiKit.ActionFamily.WeaponLab,
            "h047" or "h048" or "h03L" or "h03O" => UiKit.ActionFamily.Support,
            // Elf chains: magic school line, archery line, hall of honor line,
            // phantom line, and one colour per standalone building; the three
            // functional buildings share the neutral support family.
            "h09X" or "h02S" or "h00X" => UiKit.ActionFamily.ArcaneSanctum,
            "h08X" or "h08Y" or "h02D" => UiKit.ActionFamily.Rifle,
            "h00T" or "h03F" => UiKit.ActionFamily.Army,
            "h014" or "h02Q" => UiKit.ActionFamily.Church,
            "h00V" => UiKit.ActionFamily.FireMage,
            "h070" => UiKit.ActionFamily.WeaponLab,
            "h06Y" => UiKit.ActionFamily.Griffin,
            "h059" or "h00Z" or "h005" => UiKit.ActionFamily.Support,
            // Naga chains: murloc line, swamp line (with hydra fountain fork),
            // turtle pool line, spawning ground line, naga fountain and flyer
            // temple; four functional buildings share neutral support colour.
            "h00H" or "h020" or "h022" => UiKit.ActionFamily.Army,
            "h00J" or "h02X" or "h05F" => UiKit.ActionFamily.ArcaneSanctum,
            "h01B" or "h02W" => UiKit.ActionFamily.Rifle,
            "h00F" or "h032" => UiKit.ActionFamily.Church,
            "h01Z" => UiKit.ActionFamily.FireMage,
            "h01Y" => UiKit.ActionFamily.Griffin,
            "h00G" or "h00I" or "h00N" or "h00M" => UiKit.ActionFamily.Support,
            // Chaos lines.
            "h01I" or "h026" or "h02T" => UiKit.ActionFamily.Army,
            "h01D" or "h03G" or "h01X" => UiKit.ActionFamily.Rifle,
            "h01C" or "h01P" => UiKit.ActionFamily.Church,
            "h009" or "h02V" => UiKit.ActionFamily.Griffin,
            "h025" => UiKit.ActionFamily.FireMage,
            "h05I" => UiKit.ActionFamily.ArcaneSanctum,
            "h007" => UiKit.ActionFamily.WeaponLab,
            "h01M" or "h01F" or "h01E" => UiKit.ActionFamily.Support,
            // Undead lines.
            "h01K" or "h04B" or "h055" => UiKit.ActionFamily.ArcaneSanctum,
            "h01N" or "h054" or "h02C" => UiKit.ActionFamily.Church,
            "h01R" or "h04Z" or "h03M" => UiKit.ActionFamily.Army,
            "h01T" => UiKit.ActionFamily.Rifle,
            "h01L" => UiKit.ActionFamily.WeaponLab,
            "h01S" => UiKit.ActionFamily.Griffin,
            "h01O" => UiKit.ActionFamily.FireMage,
            "h056" or "h00A" or "h01Q" => UiKit.ActionFamily.Support,
            // Fallen lines.
            "h04V" or "h04W" or "h09Y" => UiKit.ActionFamily.Army,
            "h04Q" or "h04P" or "h01W" => UiKit.ActionFamily.WeaponLab,
            "h04O" or "h04M" => UiKit.ActionFamily.ArcaneSanctum,
            "h04L" or "h04N" => UiKit.ActionFamily.Griffin,
            "h04S" => UiKit.ActionFamily.Rifle,
            "h04U" => UiKit.ActionFamily.FireMage,
            "n01J" => UiKit.ActionFamily.Church,
            "h04K" or "h04R" or "h04T" => UiKit.ActionFamily.Support,
            _ => UiKit.ActionFamily.Default,
        };

    // Canonical indexes are kept for rule/API/test compatibility while the
    // visible order follows the three-step army line, the rifle fork, and a
    // separate row for buildings that do not upgrade.
    public static Vector2 ActionButtonPosition(int index) =>
        index switch
        {
            // Army line: 军营 -> 据点 -> 永恒守护.
            0 => new Vector2(ActionButtonX, ActionButtonY),
            2 => new Vector2(ActionButtonX + LineageButtonWidth + LineageButtonGap, ActionButtonY),
            3 => new Vector2(ActionButtonX + 2f * (LineageButtonWidth + LineageButtonGap), ActionButtonY),
            // Rifle line: 执枪手训练营 -> 女炮手大厅 or 神枪手大厅.
            1 => new Vector2(ActionButtonX + 3f * LineageButtonWidth + 2f * LineageButtonGap + LineageFamilyGap, ActionButtonY),
            7 => new Vector2(ActionButtonX + 4f * LineageButtonWidth + 3f * LineageButtonGap + LineageFamilyGap, ActionButtonY),
            8 => new Vector2(ActionButtonX + 5f * LineageButtonWidth + 4f * LineageButtonGap + LineageFamilyGap, ActionButtonY),
            // Independent buildings sit on their own lower row.
            4 => new Vector2(ActionButtonX, ActionButtonY + ActionButtonHeight + ActionButtonRowGap),
            5 => new Vector2(ActionButtonX + OtherButtonWidth + OtherButtonGap, ActionButtonY + ActionButtonHeight + ActionButtonRowGap),
            6 => new Vector2(ActionButtonX + 2f * (OtherButtonWidth + OtherButtonGap), ActionButtonY + ActionButtonHeight + ActionButtonRowGap),
            _ => throw new ArgumentOutOfRangeException(nameof(index), index, "Unknown action button index."),
        };

    public static Vector2 ActionButtonSize(int index) =>
        new(index is 4 or 5 or 6 ? OtherButtonWidth : LineageButtonWidth, ActionButtonHeight);

    public const int ActionButtonFontSize = 15;
}

/// <summary>Transient pointer preview owned by the input layer, painted read-only.</summary>
public sealed record PlacementPreview(
    string BuildingId,
    double CenterX,
    double CenterY,
    bool Valid,
    PlacementPlot Plot,
    string Reason,
    bool IsRelocation,
    bool IsSnapped = false);

/// <summary>Transient I005 point-target preview painted read-only by the view.</summary>
public sealed record ScrollTargetPreview(
    double CenterX,
    double CenterY,
    int AffectedUnits,
    bool Valid,
    string ItemId = "I005",
    string? Hint = null);

/// <summary>
/// Painted presentation of the simulation. It only reads BattleSimulation;
/// every rule and state transition stays in BastionCore.
/// </summary>
public partial class BattleView : Control
{
    private const float LaneTop = 420f;
    private const float LaneBottom = 676f;

    private static readonly Color FieldBackground = Color.FromHtml("#0c1b25");
    private static readonly Color PanelBackground = Color.FromHtml("#0d1926");
    private static readonly Color LaneBackground = Color.FromHtml("#12313a");
    private static readonly Color LaneLine = Color.FromHtml("#1d4a56");
    private static readonly Color LaneCenterLine = Color.FromHtml("#2a5c68");

    private static readonly Color PlayerUnitFill = Color.FromHtml("#2879c0");
    private static readonly Color PlayerUnitRim = Color.FromHtml("#8fd3ff");
    private static readonly Color PlayerCardFill = Color.FromHtml("#132739");
    private static readonly Color PlayerCastleFill = Color.FromHtml("#16324b");
    private static readonly Color PlayerBar = Color.FromHtml("#2e8ed6");

    private static readonly Color EnemyUnitFill = Color.FromHtml("#b94b39");
    private static readonly Color EnemyUnitRim = Color.FromHtml("#ffb3a3");
    private static readonly Color EnemyCardFill = Color.FromHtml("#2b1b20");
    private static readonly Color EnemyCastleFill = Color.FromHtml("#3a2224");
    private static readonly Color EnemyBar = Color.FromHtml("#d75743");

    private static readonly Color InvulnerableText = Color.FromHtml("#ffe08a");
    private static readonly Color EmptyCardFill = Color.FromHtml("#0e1c28");
    private static readonly Color EmptyCardBorder = Color.FromHtml("#2a4053");
    private static readonly Color GateColor = Color.FromHtml("#08121b");
    private static readonly Color WindowColor = Color.FromHtml("#091724");
    private static readonly Color BarBackground = Color.FromHtml("#07111a");
    private static readonly Color BarBorder = Color.FromHtml("#4a6277");
    private static readonly Color HealthYellow = Color.FromHtml("#edc15a");
    private static readonly Color HealthRed = Color.FromHtml("#ef6b61");
    private static readonly Color GlyphText = Color.FromHtml("#f6fbff");
    private static readonly Color Shadow = new(0f, 0f, 0f, 0.28f);
    private static readonly Color PauseShade = new(0.01f, 0.02f, 0.03f, 0.45f);
    private static readonly Color OutcomeShade = new(0.01f, 0.02f, 0.03f, 0.76f);
    private static readonly Color ProjectileGlow = new(1f, 0.58f, 0.18f, 0.32f);
    private static readonly Color ProjectileBody = Color.FromHtml("#ff8a2a");
    private static readonly Color ProjectileCore = Color.FromHtml("#fff1c4");
    private static readonly Color NuclearAccent = Color.FromHtml("#ff6d4a");
    private static readonly Color NuclearHot = Color.FromHtml("#fff3bd");
    private static readonly Color BurnMarker = Color.FromHtml("#ff9a3c");
    private static readonly Color StunMarker = Color.FromHtml("#ffe08a");
    private static readonly Color ManaBlue = Color.FromHtml("#3fa9ff");
    private static readonly Color InnerFireRing = Color.FromHtml("#ffd36a");
    private static readonly Color AutoHealColor = Color.FromHtml("#86e6a2");
    private static readonly Color HealWardColor = Color.FromHtml("#6fdc95");
    private static readonly Color HexWardColor = Color.FromHtml("#b98cff");
    private static readonly Color VoodooRing = Color.FromHtml("#c58bff");
    private static readonly Color BerserkRing = Color.FromHtml("#ff7b54");
    private static readonly Color GroundingRing = Color.FromHtml("#63d7c0");
    private static readonly Color FrostArmorRing = Color.FromHtml("#8fd7ff");
    private static readonly Color FrostNovaRing = Color.FromHtml("#7cc8ff");
    private static readonly Color HowlRing = Color.FromHtml("#ff9d6a");
    private static readonly Color StompRing = Color.FromHtml("#e0b070");
    private static readonly Color FrostFreezeRing = Color.FromHtml("#a6e8ff");
    private static readonly Color HealingWaveRing = Color.FromHtml("#8ff0b0");
    private static readonly Color SunStrikeRing = Color.FromHtml("#ffe27a");
    private static readonly Color FaerieFireRing = Color.FromHtml("#c9a6ff");
    private static readonly Color SleepRing = Color.FromHtml("#9db4ff");
    private static readonly Color PhoenixMarkRing = Color.FromHtml("#ff9a4a");
    private static readonly Color PhaseShiftRing = Color.FromHtml("#bfe9ff");
    private static readonly Color SheepRing = Color.FromHtml("#f2f2f2");
    private const int SheepBodySizePx = 64;
    private static readonly Color BeamRing = Color.FromHtml("#fff3a8");
    private static readonly Color GraceReviveRing = Color.FromHtml("#ffd36a");
    private static readonly Color NagaPurgeColor = Color.FromHtml("#7fd4ff");
    private static readonly Color NagaSummonColor = Color.FromHtml("#ff9d6e");
    private static readonly Color NagaManaShieldColor = Color.FromHtml("#8fb8ff");
    private static readonly Color NagaCarapaceOrbColor = Color.FromHtml("#b8e986");
    private static readonly Color NagaPyramidColor = Color.FromHtml("#d9b26f");
    private static readonly Color NagaTidalWaveColor = Color.FromHtml("#3fc3d9");
    private static readonly Color NagaCharmColor = Color.FromHtml("#e58ad8");
    private static readonly Color StealthRing = new(0.76f, 0.7f, 1f, 0.7f);
    private static readonly Color RootRing = new(0.35f, 0.86f, 0.5f, 0.85f);
    private static readonly Color SpawnShieldRing = new(0.55f, 0.9f, 1f, 0.9f);
    private static readonly Color VisualAuraRing = new(0.98f, 0.88f, 0.58f, 0.42f);
    private static readonly Color VisualAuraGlow = new(0.98f, 0.88f, 0.58f, 0.14f);
    private static readonly Color ArmorAuraRing = new(0.55f, 0.82f, 1f, 0.16f);
    private static readonly Color PlayerZoneFill = new(0.08f, 0.24f, 0.35f, 0.32f);
    private static readonly Color EnemyZoneFill = new(0.32f, 0.13f, 0.15f, 0.24f);
    private static readonly Color ZoneBorder = new(0.24f, 0.42f, 0.53f, 0.80f);
    private static readonly Color GuidanceFill = Color.FromHtml("#1b2c3d");
    private static readonly Color GuidanceBadge = Color.FromHtml("#ffd36a");
    private static readonly Color GuidanceBadgeInk = Color.FromHtml("#1a2530");
    private static readonly Color LineageAccent = Color.FromHtml("#caa964");

    public BattleSimulation? Simulation { get; set; }
    public bool Paused { get; set; }
    public float RenderAlpha { get; set; } = 1f;
    public float GameSpeedMultiplier { get; set; } = 1f;
    public string StatusText { get; set; } = string.Empty;
    public bool StatusIsError { get; set; }
    public Font? UiFont { get; set; }

    /// <summary>Title font for the four display strings (87.1.3); falls back to UiFont.</summary>
    public Font? TitleFont { get; set; }
    public PlacementPreview? Preview { get; set; }
    public ProductionBarLayout? ProductionLayout { get; set; }
    public string? CardHudStyle { get; set; }

    /// <summary>True while Main's selected-building action panel owns the legend rect (87.3.3).</summary>
    public bool ActionPanelVisible { get; set; }

    private float EffectiveBottomPanelTop =>
        CardHudStyle == CardHudLayout.TallStyle ? CardHudLayout.TallPanelTop : UiLayout.BottomPanelTop;
    public int? SelectedSlot { get; set; }
    public int? DraggingSlot { get; set; }
    public string? UpgradeSourceBuildingId { get; set; }
    public PlayerAdvice? Advice { get; set; }
    public int AdviceHotkey { get; set; }
    public string? PendingPlacementName { get; set; }
    public string? PendingUpgradeName { get; set; }
    public bool UpgradeDragActive { get; set; }
    public bool PlacementDragActive { get; set; }
    public ScrollTargetPreview? ScrollPreview { get; set; }
    public string? PendingScrollName { get; set; }
    public float? TacticalStrikePreviewX { get; set; }
    public string? ExpeditionBannerText { get; set; }
    public string? DailyChallengeBannerText { get; set; }
    public bool GuideHighlightBridgeBadge { get; set; }

    private LanePresentationSnapshot _laneSnap;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        var sim = Simulation;
        if (sim is null)
        {
            return;
        }

        var font = UiFont ?? GetThemeDefaultFont();
        LastMaterialShardPosition = null;
        MaterialShardPositionsThisFrame.Clear();
        if (ActionTelemetryEnabled)
        {
            ActionTelemetryByInstance.Clear();
        }

        _laneSnap = LaneStatusViewLogic.Create(sim);
        if (UiLayout.UniformCameraEnabled)
        {
            var minX = double.MaxValue;
            var maxX = double.MinValue;
            foreach (var u in sim.Units)
            {
                if (!u.IsAlive || u.IsStealthed)
                {
                    continue;
                }

                minX = Math.Min(minX, u.X);
                maxX = Math.Max(maxX, u.X);
            }

            var targetX = minX <= maxX
                ? (minX + maxX) * 0.5
                : UiLayout.CameraArenaWidth * 0.5;
            var half = UiLayout.Width * 0.5;
            UiLayout.CameraCenterWorldX = Math.Clamp(
                targetX,
                half,
                Math.Max(half, UiLayout.CameraArenaWidth - half));
        }

        DrawRect(new Rect2(0, 0, UiLayout.Width, UiLayout.Height), UiPalette.Background);
        var shakeOffset = CameraShakeEnabled && !Paused ? CurrentCameraShakeOffset : Vector2.Zero;
        if (shakeOffset != Vector2.Zero)
        {
            _fieldShakeOffset = shakeOffset;
            DrawSetTransform(_fieldShakeOffset, 0f, Vector2.One);
        }

        DrawField(sim, font);

        if (_fieldShakeOffset != Vector2.Zero)
        {
            _fieldShakeOffset = Vector2.Zero;
            DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        // Floating combat popups belong to HUD overlay and never shake with the field (A4).
        DrawCombatPopups(sim, font);

        if (Paused && sim.Outcome == BattleOutcome.Ongoing)
        {
            DrawPauseOverlay();
        }

        DrawTopHud(sim, font);
        DrawBottomText(sim, font);

        if (sim.Outcome != BattleOutcome.Ongoing)
        {
            DrawOutcomeOverlay();
        }
    }

    private void DrawField(BattleSimulation sim, Font font)
    {
        var fieldRect = new Rect2(0, UiLayout.TopHudHeight, UiLayout.Width, EffectiveBottomPanelTop - UiLayout.TopHudHeight);
        if (PixelArtLibrary.BackgroundTexture is { } bgTex)
        {
            if (BackgroundThemeLogic.PaintsOwnTerrain(PixelArtLibrary.BackgroundKey))
            {
                // Full-arena 3840x1080 painted terrain drawn once: left/right landmarks never mirror, no 3200 seam.
                var arenaLeft = UiLayout.WorldX(0.0);
                var arenaRight = UiLayout.WorldX(BattleGeometry.ArenaWidth);
                DrawTextureRect(bgTex, new Rect2(arenaLeft - 8f, -8f, MathF.Max(1f, arenaRight - arenaLeft + 16f), UiLayout.Height + 16f), false);
            }
            else
            {
            // World-locked tiled background (2 seamless halves across the 6400 arena)
            // so scrolling and zooming glide over real terrain instead of static wallpaper.
            var halfW = BattleGeometry.ArenaWidth * 0.5;
            var leftTileX = UiLayout.WorldX(0.0);
            var midTileX = UiLayout.WorldX(halfW);
            var rightTileX = UiLayout.WorldX(BattleGeometry.ArenaWidth);
            // Expand tiles 8px past arena bounds so camera shake never exposes background seams.
            DrawTextureRect(bgTex, new Rect2(leftTileX - 8f, -8f, MathF.Max(1f, midTileX - leftTileX + 16f), UiLayout.Height + 16f), false);
            DrawTextureRect(bgTex, new Rect2(midTileX, -8f, MathF.Max(1f, rightTileX - midTileX + 8f), UiLayout.Height + 16f), false);
            DrawLine(new Vector2(0, UiLayout.WorldY(LaneTop)), new Vector2(UiLayout.Width, UiLayout.WorldY(LaneTop)), new Color(0.25f, 0.20f, 0.12f, 0.22f), 1f);
            DrawLine(new Vector2(0, UiLayout.WorldY(LaneBottom)), new Vector2(UiLayout.Width, UiLayout.WorldY(LaneBottom)), new Color(0.25f, 0.20f, 0.12f, 0.22f), 1f);
            }
        }
        else
        {
            DrawRect(fieldRect, FieldBackground);
            DrawRect(new Rect2(0, UiLayout.WorldY(LaneTop), UiLayout.Width, UiLayout.WorldY(LaneBottom) - UiLayout.WorldY(LaneTop)), LaneBackground);
            DrawLine(new Vector2(0, UiLayout.WorldY(LaneTop)), new Vector2(UiLayout.Width, UiLayout.WorldY(LaneTop)), LaneLine, 1.5f);
            DrawLine(new Vector2(0, UiLayout.WorldY(LaneBottom)), new Vector2(UiLayout.Width, UiLayout.WorldY(LaneBottom)), LaneLine, 1.5f);
            var centerY = UiLayout.WorldY(BattleGeometry.SingleLaneCenterY);
            for (var wx = 120.0; wx < BattleGeometry.ArenaWidth - 120.0; wx += 120.0)
            {
                var sx0 = UiLayout.WorldX(wx);
                var sx1 = UiLayout.WorldX(wx + 56.0);
                DrawLine(new Vector2(sx0, centerY), new Vector2(sx1, centerY), LaneCenterLine, 1.5f);
            }
        }

        DrawEpicTerrainLandmarks(sim, font);
        DrawAmbientAtmosphere(sim);
        DrawGroundScorches(sim);

        DrawCastle(sim, FactionId.Player, font);
        DrawCastle(sim, FactionId.Enemy, font);

        // Wards sit behind building cards and the top/bottom HUD so their
        // large 650–700 range ellipses never paint over UI chrome.
        DrawActiveWards(sim, font);
        DrawBuildZones(sim, font);
        DrawFunctionalBuildingAuraLinks(sim);
        DrawBuildingRangePreview(sim, font);
        _buildingBadges.Clear();
        for (var index = 0; index < sim.Player.Slots.Count; index++)
        {
            if (DraggingSlot != index)
            {
                DrawBuilding(sim, FactionId.Player, index, font);
            }

            DrawBuilding(sim, FactionId.Enemy, index, font);
        }

        DrawBuildingBadges(font);
        DrawBuildingCompletionBursts(sim);
        DrawBuildZoneCaptions(sim, font);

        foreach (var item in sim.Player.PlacedItems)
        {
            var center = UiLayout.WorldPoint(item.X, item.Y);
            var tint = item.Id == "I009" ? UiPalette.Green : UiPalette.Accent;
            DrawCircle(center, 13, new Color(0.04f, 0.09f, 0.13f));
            DrawArc(center, 13, 0, Mathf.Tau, 24, tint, 2, true);
            var symbol = item.Id switch { "I009" => "+", "I001" => "★", "I002" => "★★", _ => "★★★" };
            DrawString(font, center + new Vector2(-12, 5), symbol, HorizontalAlignment.Center, 24, 15, tint);
        }

        DrawPendingPlacementGuides(sim, font);
        if (Preview is { } preview)
        {
            DrawPlacementPreview(sim, preview, font);
        }

        DrawAbilityGroundEffects(sim);
        DrawUnits(sim, font);
        if (ScrollPreview is { } scrollPreview)
        {
            DrawScrollPreview(scrollPreview, font);
        }

        DrawBuildingCollapseBursts(sim);
        DrawAttackEffects(sim);
        DrawAbilityEffects(sim, font);
        DrawDeathBursts(sim);
        DrawProjectiles(sim);
        DrawTacticalStrikes(sim, font);
        DrawNuclearEffects(sim, font);
    }

    private void DrawBuildingCompletionBursts(BattleSimulation sim)
    {
        foreach (var burst in _buildingCompletionBursts)
        {
            var elapsed = sim.Tick - burst.StartTick;
            if (elapsed < 0 || elapsed >= BuildingCompletionLifetimeTicks)
            {
                continue;
            }

            var p = elapsed / (float)BuildingCompletionLifetimeTicks;
            var alpha = 1f - p * p;
            var center = UiLayout.WorldPoint(burst.X, burst.Y);
            var rx = 28f + 56f * p;
            var ry = rx * 0.42f;
            var gold = Color.FromHtml("#ffe066");
            DrawEllipseDisc(center, rx, ry, Fade(gold, 0.16f * alpha));
            DrawEllipseArc(center, rx, ry, Fade(gold, 0.92f * alpha), 2.8f, 36);
            for (var i = 0; i < 8; i++)
            {
                var angle = i * MathF.Tau / 8f + p * 0.8f;
                var px = center.X + MathF.Cos(angle) * (24f + 36f * p);
                var py = center.Y + MathF.Sin(angle) * (10f + 16f * p) - 22f * p;
                var sz = i % 2 == 0 ? 4f : 3f;
                DrawRect(new Rect2(MathF.Round(px - sz * 0.5f), MathF.Round(py - sz * 0.5f), sz, sz), Fade(Colors.White, alpha));
            }
        }
    }

    private void DrawCombatPopups(BattleSimulation sim, Font font)
    {
        var popups = sim.RecentCombatPopups;
        if (popups.Count == 0)
        {
            return;
        }

        var start = Math.Max(0, popups.Count - 28);
        for (var i = start; i < popups.Count; i++)
        {
            var popup = popups[i];
            var age = ImpactMaterialLogic.ImpactAgeTicks(popup.Tick, popup.ImpactDelayTicks, ContinuousSimTick(sim));
            if (age < 0f || age > BattleSimulation.CombatPopupLifetimeTicks)
            {
                continue;
            }

            var p = age / (float)BattleSimulation.CombatPopupLifetimeTicks;
            var alpha = p < 0.45f ? 1f : Math.Clamp(1f - (p - 0.45f) / 0.55f, 0f, 1f);
            var pos = UiLayout.WorldPoint(popup.X, popup.Y);
            // Deterministic spread hash (never System.HashCode which is per-process randomised).
            var spreadHash = unchecked((int)((ulong)popup.EventId * 2654435761UL ^ (ulong)(long)popup.X * 2246822519UL)) ;
            var jitterX = (((spreadHash >> 4) & 7) - 3) * 5f;
            var popScale = UnitAnimationTiming.ComputePopupScale(p);
            var drawX = pos.X + jitterX;
            var drawY = pos.Y - 34f - 38f * p;

            // Icon + numeric (or pure icon + micro-VFX) popups: zero Chinese debug labels on the battlefield.
            var (iconKey, valueText, color, fontSize) = popup.Kind switch
            {
                CombatPopupKind.Crit => ("status_crit", popup.Value > 0 ? $"{popup.Value}!" : string.Empty, Color.FromHtml("#ffe055"), 18),
                CombatPopupKind.Bash => ("status_stun", popup.Value > 0 ? $"+{popup.Value}" : string.Empty, Color.FromHtml("#ffae42"), 15),
                CombatPopupKind.Backstab => ("status_crit", popup.Value > 0 ? $"{popup.Value}!" : string.Empty, Color.FromHtml("#ff6b9d"), 15),
                CombatPopupKind.Evade => ("status_evade", string.Empty, Color.FromHtml("#8ce8ff"), 13),
                CombatPopupKind.Reflect => ("status_reflect", string.Empty, Color.FromHtml("#d5b4ff"), 14),
                CombatPopupKind.ManaBurn => ("icon_mana", popup.Value > 0 ? $"-{popup.Value}" : string.Empty, Color.FromHtml("#7cc4ff"), 13),
                CombatPopupKind.ShieldBreak => ("status_armor_shred", string.Empty, Color.FromHtml("#64f0ff"), 14),
                CombatPopupKind.Resurrect => ("icon_star", string.Empty, Color.FromHtml("#ffe87a"), 15),
                CombatPopupKind.Heal => ("status_lifesteal", popup.Value > 0 ? $"+{popup.Value}" : string.Empty, Color.FromHtml("#6ef29e"), 13),
                _ => ("icon_gold", popup.Value > 0 ? $"+{popup.Value}" : string.Empty, Color.FromHtml("#ffd466"), 13),
            };

            var iconSize = (popup.Kind is CombatPopupKind.Crit or CombatPopupKind.Resurrect ? 17f : 15f) * popScale;
            var iconTex = PixelArtLibrary.GetUiIconThumb(iconKey, 20);
            var hasNumber = !string.IsNullOrEmpty(valueText);

            // Subtle burst halo behind icon-only triggers (Evade / Reflect / ShieldBreak / Resurrect).
            if (!hasNumber)
            {
                var ringR = iconSize * (0.65f + 0.45f * p);
                DrawArc(new Vector2(drawX, drawY), ringR, 0f, MathF.Tau, 18, Fade(color, 0.55f * alpha), 1.8f, true);
                if (iconTex is not null)
                {
                    DrawTextureRect(
                        iconTex,
                        new Rect2(drawX - iconSize * 0.5f, drawY - iconSize * 0.5f, iconSize, iconSize),
                        false,
                        new Color(1f, 1f, 1f, alpha));
                }

                continue;
            }

            var textW = font.GetStringSize(valueText, HorizontalAlignment.Left, -1f, fontSize).X;
            var totalW = (iconTex is not null ? iconSize + 3f : 0f) + textW;
            var leftX = drawX - totalW * 0.5f;
            if (iconTex is not null)
            {
                DrawTextureRect(
                    iconTex,
                    new Rect2(leftX, drawY - iconSize * 0.72f, iconSize, iconSize),
                    false,
                    new Color(1f, 1f, 1f, alpha));
                leftX += iconSize + 3f;
            }

            DrawString(font, new Vector2(leftX + 1.2f, drawY + 1.2f), valueText, HorizontalAlignment.Left, textW + 12f, fontSize, Fade(Colors.Black, 0.85f * alpha));
            DrawString(font, new Vector2(leftX, drawY), valueText, HorizontalAlignment.Left, textW + 12f, fontSize, Fade(color, alpha));
        }
    }

    private void DrawAmbientAtmosphere(BattleSimulation sim)
    {
        var t = (float)sim.ElapsedSeconds;
        var fieldTop = UiLayout.TopHudHeight;
        var fieldHeight = EffectiveBottomPanelTop - fieldTop;
        if (fieldHeight <= 40f)
        {
            return;
        }

        var themeKey = PixelArtLibrary.BackgroundTexture is not null ? PixelArtLibrary.BackgroundKey : BackgroundThemeLogic.MeadowKey;
        var ambient = BackgroundThemeLogic.AmbientStyleFor(themeKey);

        // Soft drifting cloud shadows across the painted battlefield.
        var cloudSpecs = new (float Width, float Height, float Speed, float YRatio, float Offset, float Alpha)[]
        {
            (460f, 175f, 14f, 0.24f, 120f, 0.055f),
            (540f, 210f, 10f, 0.56f, 860f, 0.048f),
            (380f, 145f, 18f, 0.80f, 1480f, 0.050f),
        };
        var span = UiLayout.Width + 680f;
        foreach (var c in cloudSpecs)
        {
            var cx = ((c.Offset + t * c.Speed) % span) - 340f;
            var cy = fieldTop + fieldHeight * c.YRatio;
            var shadow = new Color(0.03f, 0.06f, 0.09f, c.Alpha * ambient.CloudAlphaScale);
            DrawEllipseDisc(new Vector2(cx, cy), c.Width * 0.5f, c.Height * 0.5f, shadow);
            DrawEllipseDisc(new Vector2(cx + c.Width * 0.16f, cy - c.Height * 0.10f), c.Width * 0.34f, c.Height * 0.34f, shadow);
        }

        if (ambient.MoteKind == BackgroundMoteKind.Snow)
        {
            // Gentle sparse pixel snow for the snow gorge; frozen static positions when low motion is enabled.
            for (var i = 0; i < ambient.MoteCount; i++)
            {
                var seedX = (i * 173.7f + 41f) % UiLayout.Width;
                var seedY = (i * 97.3f + 17f) % fieldHeight;
                var motionT = SecondaryMotionEnabled ? t : 0f;
                var mx = (seedX + motionT * (14f + (i % 5) * 3.5f)) % UiLayout.Width;
                var my = fieldTop + ((seedY + motionT * (9f + (i % 4) * 2.2f)) % fieldHeight);
                var alphaSnow = ambient.MoteAlpha * (0.62f + 0.38f * ((i % 3) / 2f));
                DrawRect(new Rect2(MathF.Round(mx), MathF.Round(my), i % 4 == 0 ? 3f : 2f, 2f), new Color(0.94f, 0.98f, 1f, alphaSnow));
            }

            if (ambient.ChasmDrift)
            {
                // Drifting pale ice glints in the glacial river outside the bridge deck (world-locked positions).
                for (var g = 0; g < 8; g++)
                {
                    var wy = g < 4 ? (float)(92 + g * 74) : (float)(LaneBottom + 44 + (g - 4) * 62);
                    var wxWorld = 3040.0 + ((g * 67 + (SecondaryMotionEnabled ? (int)(sim.ElapsedSeconds * 18) : 0)) % 320);
                    var gp = UiLayout.WorldPoint(wxWorld, wy);
                    DrawLine(new Vector2(gp.X - 12f, gp.Y), new Vector2(gp.X + 12f, gp.Y), new Color(0.66f, 0.90f, 0.98f, 0.24f), 2f);
                }
            }

            return;
        }

        if (ambient.MoteKind == BackgroundMoteKind.EmberAsh)
        {
            // Warm ash motes rise slowly off the slag river; frozen when low motion is enabled.
            var motionT = SecondaryMotionEnabled ? t : 0f;
            for (var i = 0; i < ambient.MoteCount; i++)
            {
                var seedX = (i * 181.3f + 67f) % UiLayout.Width;
                var seedY = (i * 113.9f + 31f) % fieldHeight;
                var my = fieldTop + ((seedY - motionT * (11f + (i % 4) * 2.5f)) % fieldHeight + fieldHeight) % fieldHeight;
                var mx = (seedX + MathF.Sin(motionT * 0.5f + i) * 10f + motionT * 5f) % UiLayout.Width;
                var warm = i % 3 == 0 ? new Color(1f, 0.76f, 0.40f, ambient.MoteAlpha * 0.65f) : new Color(0.82f, 0.79f, 0.74f, ambient.MoteAlpha * 0.55f);
                DrawRect(new Rect2(MathF.Round(mx), MathF.Round(my), 2f, 2f), warm);
            }

            if (ambient.ChasmDrift)
            {
                for (var g = 0; g < 6; g++)
                {
                    var wy = g < 3 ? (float)(110 + g * 88) : (float)(LaneBottom + 62 + (g - 3) * 74);
                    var wxWorld = 3055.0 + ((g * 83 + (SecondaryMotionEnabled ? (int)(sim.ElapsedSeconds * 12) : 0)) % 290);
                    var gp = UiLayout.WorldPoint(wxWorld, wy);
                    DrawLine(new Vector2(gp.X - 10f, gp.Y), new Vector2(gp.X + 10f, gp.Y), new Color(1f, 0.72f, 0.32f, 0.22f), 2f);
                }
            }

            return;
        }

        if (ambient.MoteKind == BackgroundMoteKind.SeaMist)
        {
            // Cool sea-mist glints and pale tide sparkles; frozen when low motion is enabled.
            var motionT = SecondaryMotionEnabled ? t : 0f;
            for (var i = 0; i < ambient.MoteCount; i++)
            {
                var seedX = (i * 211.7f + 59f) % UiLayout.Width;
                var seedY = (i * 139.1f + 23f) % fieldHeight;
                var mx = (seedX + motionT * (9f + (i % 5) * 2.2f)) % UiLayout.Width;
                var my = fieldTop + seedY + MathF.Sin(motionT * 0.45f + i * 1.3f) * 7f;
                DrawRect(new Rect2(MathF.Round(mx), MathF.Round(my), i % 4 == 0 ? 3f : 2f, 2f), new Color(0.84f, 0.98f, 0.98f, ambient.MoteAlpha));
            }

            if (ambient.ChasmDrift)
            {
                for (var g = 0; g < 8; g++)
                {
                    var wy = g < 4 ? (float)(96 + g * 72) : (float)(LaneBottom + 46 + (g - 4) * 62);
                    var wxWorld = 3040.0 + ((g * 71 + (SecondaryMotionEnabled ? (int)(sim.ElapsedSeconds * 14) : 0)) % 320);
                    var gp = UiLayout.WorldPoint(wxWorld, wy);
                    DrawLine(new Vector2(gp.X - 11f, gp.Y), new Vector2(gp.X + 11f, gp.Y), new Color(0.80f, 0.99f, 0.98f, 0.26f), 2f);
                }
            }

            return;
        }

        // Gentle floating sunlight motes/pollen for living atmosphere.
        for (var i = 0; i < 18; i++)
        {
            var seedX = (i * 197.3f + 53f) % UiLayout.Width;
            var seedY = (i * 131.7f + 29f) % fieldHeight;
            var driftX = 8f + (i % 4) * 3.5f;
            var mx = (seedX + t * driftX) % UiLayout.Width;
            var my = fieldTop + seedY + MathF.Sin(t * (0.75f + (i % 5) * 0.14f) + i * 1.9f) * 9f;
            var pulse = 0.45f + 0.55f * (0.5f + 0.5f * MathF.Sin(t * 1.4f + i * 2.3f));
            var sz = i % 3 == 0 ? 3f : 2f;
            var col = i % 2 == 0
                ? new Color(1f, 0.96f, 0.72f, 0.30f * pulse)
                : new Color(0.76f, 0.96f, 0.90f, 0.24f * pulse);
            DrawRect(new Rect2(MathF.Round(mx), MathF.Round(my), sz, sz), col);
        }
    }

    private void DrawGroundScorches(BattleSimulation sim)
    {
        foreach (var scorch in _groundScorches)
        {
            var elapsed = sim.Tick - scorch.StartTick;
            if (elapsed < 0 || elapsed >= GroundScorchLifetimeTicks)
            {
                continue;
            }

            var progress = elapsed / (float)GroundScorchLifetimeTicks;
            var alpha = MathF.Pow(1f - progress, 1.35f);
            var center = UiLayout.WorldPoint(scorch.X, scorch.Y);
            var rx = scorch.RadiusPx;
            var ry = MathF.Max(6f, rx * 0.42f);
            DrawEllipseDisc(center, rx, ry, new Color(0.08f, 0.06f, 0.05f, (scorch.IsSevere ? 0.50f : 0.34f) * alpha));
            DrawEllipseDisc(center, rx * 0.62f, ry * 0.62f, new Color(0.04f, 0.03f, 0.03f, (scorch.IsSevere ? 0.48f : 0.28f) * alpha));
            if (scorch.IsSevere)
            {
                var emberAlpha = MathF.Max(0f, 1f - progress * 2.2f) * 0.42f;
                if (emberAlpha > 0.01f)
                {
                    DrawEllipseArc(center, rx * 0.86f, ry * 0.86f, new Color(1f, 0.46f, 0.18f, emberAlpha), 2f, 36);
                }
            }
        }
    }

    private void DrawBuildingRangePreview(BattleSimulation sim, Font font)
    {
        if (!sim.IsProduction)
        {
            return;
        }

        string? buildingId = null;
        double worldX = 0;
        double worldY = 0;
        if (Preview is { } preview)
        {
            buildingId = preview.BuildingId;
            worldX = preview.CenterX;
            worldY = preview.CenterY;
        }
        else if (SelectedSlot is int slot &&
                 slot >= 0 &&
                 slot < sim.Player.Slots.Count &&
                 sim.Player.Slots[slot] is { IsDestroyed: false } selected)
        {
            buildingId = selected.Definition.Id;
            worldX = selected.CenterX;
            worldY = selected.CenterY;
        }

        if (buildingId is null ||
            !TryGetBuildingTacticalRange(sim, buildingId, out var worldRadius, out var caption, out var tint, out var isGlobal))
        {
            return;
        }

        var center = UiLayout.WorldPoint(worldX, worldY);
        if (isGlobal)
        {
            var pulse = 0.5f + 0.5f * MathF.Sin((float)sim.ElapsedSeconds * 3.8f);
            var rx = 74f + 12f * pulse;
            var ry = rx * 0.42f;
            DrawEllipseDisc(center, rx, ry, Fade(tint, 0.10f));
            DrawEllipseArc(center, rx, ry, Fade(tint, 0.78f), 2.2f, 48);
            DrawAbilityLabel(font, caption, center + new Vector2(0, -ry - 26f), tint);
            return;
        }

        if (buildingId == "h008")
        {
            DrawHorizontalBand(center.X, (float)(worldRadius * UiLayout.WorldScaleX), tint, 0.10f, 0.88f);
            DrawAbilityLabel(font, caption, new Vector2(center.X, UiLayout.TopHudHeight + 24f), tint);
            return;
        }

        var radiusX = (float)(worldRadius * UiLayout.WorldScaleX);
        var radiusY = Math.Clamp(radiusX * 0.52f, 36f * UiLayout.WorldScaleY, 320f * UiLayout.WorldScaleY);
        DrawEllipseDisc(center, radiusX, radiusY, Fade(tint, 0.10f));
        DrawEllipseArc(center, radiusX, radiusY, Fade(tint, 0.85f), 2.4f, 72);
        var labelY = Math.Clamp(center.Y - radiusY - 18f, UiLayout.TopHudHeight + 22f, EffectiveBottomPanelTop - 24f);
        DrawAbilityLabel(font, caption, new Vector2(center.X, labelY), tint);

        // When placing or selecting a power/nuclear plant, highlight every allied
        // building inside its aura radius with green frames and live energy links.
        if (buildingId is "h09T" or "h069")
        {
            var r2 = worldRadius * worldRadius;
            foreach (var ally in sim.Player.Slots)
            {
                if (ally is null || ally.IsDestroyed)
                {
                    continue;
                }

                var dx = ally.CenterX - worldX;
                var dy = ally.CenterY - worldY;
                if (dx * dx + dy * dy <= 1.0 || dx * dx + dy * dy > r2 + 1e-6)
                {
                    continue;
                }

                var allyCenter = UiLayout.WorldPoint(ally.CenterX, ally.CenterY);
                DrawLine(center, allyCenter, Fade(tint, 0.72f), 2.2f, true);
                var allyRect = BuildingRect(sim, ally);
                DrawRect(allyRect.Grow(2.5f), Fade(tint, 0.85f), false, 2.2f);
            }
        }
    }

    /// <summary>
    /// Draws subtle live energy conduits from completed power/nuclear plants to
    /// buffed neighboring buildings, plus expanding trigger pulses whenever any
    /// functional building fires.
    /// </summary>
    private void DrawFunctionalBuildingAuraLinks(BattleSimulation sim)
    {
        if (!sim.IsProduction)
        {
            return;
        }

        var t = (float)_animVisualSeconds;
        foreach (var owner in new[] { FactionId.Player, FactionId.Enemy })
        {
            var faction = sim.GetFaction(owner);
            var slice = owner == FactionId.Player ? sim.PlayerSlice : sim.EnemySlice;
            var mechRules = slice.ProductionRules?.MechanicalRules;
            var teamTint = owner == FactionId.Player ? Color.FromHtml("#6ff5b8") : Color.FromHtml("#ff957a");

            foreach (var bld in faction.Slots)
            {
                if (bld is null || bld.IsDestroyed || bld.IsUnderConstruction)
                {
                    continue;
                }

                var bCenter = UiLayout.WorldPoint(bld.CenterX, bld.CenterY);

                // Expanding semantic ring pulse whenever a functional building triggers.
                if (bld.Definition.SpawnUnitId is null && bld.LastFunctionalTriggerTick >= 0)
                {
                    var age = sim.Tick - bld.LastFunctionalTriggerTick;
                    if (age >= 0 && age < 18)
                    {
                        var p = age / 18f;
                        var rx = 24f + 46f * p;
                        var ry = rx * 0.44f;
                        var pulseColor = bld.Definition.Id is "h05G" or "h059" or "h010"
                            ? Color.FromHtml("#ffe066")
                            : teamTint;
                        DrawEllipseArc(bCenter, rx, ry, Fade(pulseColor, 0.78f * (1f - p)), 2.3f, 32);
                    }
                }

                // Subtle steady energy links from mechanical plants to buffed neighbors.
                if (mechRules is not null && (bld.Definition.Id == mechRules.PowerPlant.BuildingId || bld.Definition.Id == mechRules.NuclearPlant.BuildingId))
                {
                    var radius = bld.Definition.Id == mechRules.NuclearPlant.BuildingId
                        ? mechRules.NuclearPlant.AuraRadius
                        : mechRules.PowerPlant.AuraRadius;
                    var r2 = radius * radius;
                    var breath = 0.22f + 0.12f * MathF.Sin(t * 3.2f + bld.SlotIndex);
                    foreach (var ally in faction.Slots)
                    {
                        if (ally is null || ally.IsDestroyed || ReferenceEquals(ally, bld))
                        {
                            continue;
                        }

                        var dx = ally.CenterX - bld.CenterX;
                        var dy = ally.CenterY - bld.CenterY;
                        if (dx * dx + dy * dy <= r2 + 1e-6)
                        {
                            var allyCenter = UiLayout.WorldPoint(ally.CenterX, ally.CenterY);
                            DrawLine(bCenter, allyCenter, Fade(teamTint, breath), 1.6f, true);
                        }
                    }
                }
            }
        }
    }

    private static bool TryGetBuildingTacticalRange(
        BattleSimulation sim,
        string buildingId,
        out double worldRadius,
        out string caption,
        out Color tint,
        out bool isGlobal)
    {
        worldRadius = 0;
        caption = string.Empty;
        tint = Color.FromHtml("#7de2ff");
        isGlobal = false;

        var rules = sim.PlayerSlice.ProductionRules;
        switch (buildingId)
        {
            case "h010":
                worldRadius = BattleSimulation.HornPulseRadius;
                caption = "加速光环范围";
                tint = Color.FromHtml("#ffd95c");
                return true;
            case "h008":
                worldRadius = rules?.GuardTowerRange ?? 1150.0;
                caption = "守护塔横向协防条带";
                tint = Color.FromHtml("#7de2ff");
                return true;
            case "h09T":
                worldRadius = rules?.MechanicalRules?.PowerPlant.AuraRadius ?? 385.0;
                caption = "发电光环范围（覆盖相邻建筑）";
                tint = Color.FromHtml("#7ef7b8");
                return true;
            case "h069":
                worldRadius = rules?.MechanicalRules?.NuclearPlant.AuraRadius ?? 385.0;
                caption = "核电光环范围（覆盖相邻建筑）";
                tint = Color.FromHtml("#7ef7b8");
                return true;
            case "h03L":
                worldRadius = rules?.NorthRules?.GreaterFrostLauncher.SplashRadius ?? 250.0;
                caption = "冰霜溅射范围";
                tint = Color.FromHtml("#9ce6ff");
                return true;
            case "h00I":
                worldRadius = rules?.NagaRules?.Pyramid.Radius ?? 375.0;
                caption = "金字塔减速范围";
                tint = Color.FromHtml("#5ce1e6");
                return true;
            case "h00N":
                worldRadius = rules?.NagaRules?.TidalGuard.SplashRadius ?? 200.0;
                caption = "潮汐溅射范围";
                tint = Color.FromHtml("#5ce1e6");
                return true;
            case "h01F":
                worldRadius = rules?.ChaosRules?.Volcano.Radius ?? 325.0;
                caption = "火山喷发范围";
                tint = Color.FromHtml("#ff8f5c");
                return true;
            case "h001":
                caption = "全图随机炮击";
                tint = Color.FromHtml("#ffb36b");
                isGlobal = true;
                return true;
            case "h05G":
            case "h059":
            case "h056":
                caption = "全场光环生效";
                tint = Color.FromHtml("#ffe88a");
                isGlobal = true;
                return true;
            case "h00Z":
            case "h005":
            case "h01M":
            case "h047":
            case "h048":
            case "h03O":
            case "h04K":
            case "h04R":
                caption = "全图战术技能";
                tint = Color.FromHtml("#c49bff");
                isGlobal = true;
                return true;
            case "h012":
                caption = "全局收入倍率";
                tint = Color.FromHtml("#ffd95c");
                isGlobal = true;
                return true;
            case "h06K":
                caption = "全图核弹打击";
                tint = Color.FromHtml("#ff7866");
                isGlobal = true;
                return true;
            case "h06J":
            case "h05R":
                caption = "全场护盾支援";
                tint = Color.FromHtml("#7de2ff");
                isGlobal = true;
                return true;
            case "h00G":
            case "h00M":
            case "h01E":
            case "h04T":
            case "h01Q":
            case "h00A":
                caption = "全场技能生效";
                tint = Color.FromHtml("#c79dff");
                isGlobal = true;
                return true;
            default:
                return false;
        }
    }

    private void DrawDeathBursts(BattleSimulation sim)
    {
        foreach (var burst in _deathBursts)
        {
            var elapsed = ContinuousSimTick(sim) - burst.StartTick;
            if (elapsed < 0f || elapsed >= DeathBurstLifetimeTicks)
            {
                continue;
            }

            var p = elapsed / (float)DeathBurstLifetimeTicks;
            var alpha = 1f - p * p;
            var center = UiLayout.WorldPoint(burst.X, burst.Y);
            center.Y += ((int)(burst.InstanceId % 7) - 3) * 6f - (burst.IsFlying ? burst.StartAltitudePx * (1f - p * p) : 0f);
            var primary = burst.IsMechanical
                ? Color.FromHtml("#ff9d3b")
                : burst.IsFlying
                    ? Color.FromHtml("#aee8ff")
                    : Color.FromHtml("#c84d4d");
            var secondary = burst.IsMechanical
                ? Color.FromHtml("#5a5a60")
                : burst.IsFlying
                    ? Colors.White
                    : Color.FromHtml("#7a685c");

            var ringR = 10f + (burst.IsMechanical ? 32f : 22f) * p;
            DrawArc(center, ringR, 0f, Mathf.Tau, 24, Fade(primary, 0.72f * alpha), burst.IsMechanical ? 3f : 2f, true);
            const int particleCount = 10;
            for (var i = 0; i < particleCount; i++)
            {
                var angle = (i * MathF.Tau / particleCount) + ((burst.InstanceId % 5) * 0.25f);
                var speed = (i % 2 == 0 ? 1.0f : 0.65f) * (burst.IsMechanical ? 38f : 26f);
                var px = center.X + MathF.Cos(angle) * speed * p;
                var py = center.Y + MathF.Sin(angle) * speed * p * 0.65f - 10f * p + 18f * p * p;
                var sz = (i % 2 == 0 ? 6f : 4f) * (1f - p * 0.45f);
                var col = i % 2 == 0 ? primary : secondary;
                DrawRect(new Rect2(MathF.Round(px - sz * 0.5f), MathF.Round(py - sz * 0.5f), sz, sz), Fade(col, alpha));
            }
        }
    }

    /// <summary>
    /// Draws a full-depth lateral band centered at <paramref name="centerScreenX"/> with
    /// screen half-width <paramref name="halfWidthScreen"/>, matching Core checks that
    /// filter purely by horizontal distance (abs(x - centerX) &lt;= radius) across all lanes/rows.
    /// </summary>
    private void DrawHorizontalBand(float centerScreenX, float halfWidthScreen, Color tint, float fillAlpha, float lineAlpha)
    {
        var top = UiLayout.TopHudHeight + 2f;
        var height = Math.Max(16f, EffectiveBottomPanelTop - top - 2f);
        var left = centerScreenX - halfWidthScreen;
        var right = centerScreenX + halfWidthScreen;
        DrawRect(new Rect2(left, top, right - left, height), Fade(tint, fillAlpha));
        DrawLine(new Vector2(left, top), new Vector2(left, top + height), Fade(tint, lineAlpha), 2.4f);
        DrawLine(new Vector2(right, top), new Vector2(right, top + height), Fade(tint, lineAlpha), 2.4f);
        DrawLine(new Vector2(left, top), new Vector2(right, top), Fade(tint, lineAlpha * 0.5f), 1.2f);
        DrawLine(new Vector2(left, top + height), new Vector2(right, top + height), Fade(tint, lineAlpha * 0.5f), 1.2f);
    }

    private void DrawTacticalStrikes(BattleSimulation sim, Font font)
    {
        if (TacticalStrikePreviewX is float previewWorldX)
        {
            var clampedX = Math.Clamp(previewWorldX, BattleGeometry.PlayerCastleFrontX + 40.0, BattleGeometry.EnemyCastleFrontX - 40.0);
            var center = UiLayout.WorldPoint(clampedX, BattleGeometry.SingleLaneCenterY);
            var halfWidth = (float)(BattleSimulation.TacticalStrikeRadius * UiLayout.WorldScaleX);
            DrawHorizontalBand(center.X, halfWidth, new Color(1f, 0.86f, 0.34f), 0.13f, 0.92f);
            DrawLine(center + new Vector2(-14, 0), center + new Vector2(14, 0), new Color(1f, 0.92f, 0.55f), 2f);
            DrawLine(center + new Vector2(0, -14), center + new Vector2(0, 14), new Color(1f, 0.92f, 0.55f), 2f);
            DrawAbilityLabel(font, "左键释放 · 右键取消", new Vector2(center.X, UiLayout.TopHudHeight + 24f), new Color(1f, 0.92f, 0.55f));
        }

        foreach (var strike in sim.TacticalStrikes)
        {
            var center = UiLayout.WorldPoint(strike.TargetX, strike.TargetY);
            var progress = 1f - Math.Clamp(strike.TicksUntilImpact / (float)BattleSimulation.TacticalStrikeDelayTicks, 0f, 1f);
            var halfWidth = (float)(strike.Radius * UiLayout.WorldScaleX);
            var color = strike.Owner == FactionId.Player ? Color.FromHtml("#ffd95c") : Color.FromHtml("#ff7854");

            // Falling golden/crimson targeting pillar over the full-depth lateral band.
            var beamWidth = 10f + 56f * progress;
            DrawRect(new Rect2(center.X - beamWidth * 0.5f, UiLayout.TopHudHeight, beamWidth, center.Y - UiLayout.TopHudHeight), Fade(color, 0.12f + 0.24f * progress));
            DrawRect(new Rect2(center.X - 4f, UiLayout.TopHudHeight, 8f, center.Y - UiLayout.TopHudHeight), Fade(Colors.White, 0.25f + 0.45f * progress));
            DrawHorizontalBand(center.X, halfWidth, color, 0.10f + 0.12f * progress, 0.95f);
            var innerHalfWidth = halfWidth * Math.Max(0.2f, 1f - progress);
            DrawLine(new Vector2(center.X - innerHalfWidth, center.Y - 18f), new Vector2(center.X + innerHalfWidth, center.Y - 18f), Fade(Colors.White, 0.8f), 2f);
            DrawAbilityLabel(font, $"战术打击 {strike.TicksUntilImpact * SimConstants.SecondsPerTick:0.0}s", new Vector2(center.X, UiLayout.TopHudHeight + 44f), color);
        }
    }

    /// <summary>
    /// Paints the basic-weapon launch history exposed by BastionCore. These are
    /// deliberately procedural: no external art is shipped, so each
    /// source weapon gets a distinct shape/trail while melee units get a short
    /// slash. The core already resolved the hit on its launch tick; this layer
    /// only makes who attacked whom, and when, readable.
    /// </summary>
    private void DrawAttackEffects(BattleSimulation sim)
    {
        foreach (var attack in sim.RecentAttackFx)
        {
            if (attack.Profile.IsMelee)
            {
                DrawMeleeFx(sim, attack);
            }
            else
            {
                DrawProjectileFx(sim, attack);
            }
        }
    }

    private static float ZoomFactor() => UiLayout.WorldScaleY;

    /// <summary>
    /// Unified visual impact point: live interpolated screen center (includes stagger, flight offset and
    /// altitude) while alive; locked death-instant position if it died mid-flight; launch target otherwise.
    /// Never jumps back to the launch tick's stale ToX/ToY while the target is still alive.
    /// </summary>
    private Vector2 ResolveVisualImpactPoint(
        long? targetInstanceId,
        double fallbackWorldX,
        double fallbackWorldY,
        float chestOffsetY)
    {
        if (targetInstanceId is long id)
        {
            if (_liveVisualCenterById.TryGetValue(id, out var liveCenter))
            {
                return liveCenter + new Vector2(0f, chestOffsetY);
            }

            if (_unitDeathVisualCenter.TryGetValue(id, out var death))
            {
                return death.Center + new Vector2(0f, chestOffsetY);
            }
        }

        var fallback = UiLayout.WorldPoint(fallbackWorldX, fallbackWorldY);
        if (targetInstanceId is long fallbackId)
        {
            fallback += VisualFlightOffsetFor(fallbackId);
            fallback.Y -= VisualAltitudeFor(fallbackId);
        }

        return fallback + new Vector2(0f, chestOffsetY);
    }

    /// <summary>
    /// Projectile launch origin snapshotted at first draw per AttackFxEvent.EventId so hovering flyers
    /// (dragons) cannot drag the tail origin around mid-flight.
    /// </summary>
    private Vector2 ResolveLaunchScreenPoint(AttackFxEvent attack)
    {
        if (_attackLaunchScreenByEventId.TryGetValue(attack.EventId, out var cached) && cached.Tick == attack.Tick)
        {
            return cached.FromScreen;
        }

        var from = UiLayout.WorldPoint(attack.FromX, attack.FromY) + VisualFlightOffsetFor(attack.AttackerInstanceId);
        var fromAlt = VisualAltitudeFor(attack.AttackerInstanceId);
        from.Y -= fromAlt + (fromAlt > 12f ? 14f : 18f);
        if (fromAlt > 12f)
        {
            // Launch from dragon/flyer jaws rather than deep behind the wings.
            from.X += (attack.ToX >= attack.FromX ? 1f : -1f) * 26f;
        }

        if (PixelArtLibrary.GetUnitActionSetSpec(attack.UnitId) is { } mSpec &&
            ResolveMuzzleForSpec(mSpec, ResolveAttackTargetsAir(attack)) is { } mz)
        {
            var flipForMuzzle = _unitFacingLeft.TryGetValue(attack.AttackerInstanceId, out var flM) ? flM : attack.ToX < attack.FromX;
            var sc = _unitVisualScaleById.GetValueOrDefault(attack.AttackerInstanceId, 1f) * ZoomFactor();
            var (mox, moy) = UnitActionSetLogic.ResolveMountOffsetFromAnchor(mz.X, mz.Y, 48f, 89f, flipForMuzzle);
            // Nudge the legacy muzzle point to the authored barrel/coil tip on 96x96 canvas.
            from.X += (mox - 0f) * sc * 0.85f;
            from.Y += (moy + 20f) * sc * 0.85f;
        }

        _attackLaunchScreenByEventId[attack.EventId] = (from, attack.Tick);
        return from;
    }

    private void DrawShieldRipple(Vector2 center, float ageTicks)
    {
        if (ageTicks < 0f || ageTicks >= 5.5f)
        {
            return;
        }

        var p = ageTicks / 5.5f;
        var fade = 1f - p;
        var ringR = 16f + p * 26f;
        DrawCircle(center, ringR, new Color(0.32f, 0.72f, 1f, 0.16f * fade));
        DrawArc(center, ringR, 0f, Mathf.Tau, 28, new Color(0.45f, 0.84f, 1f, 0.88f * fade), 2.4f, true);
        DrawArc(center, ringR * 0.7f, 0f, Mathf.Tau, 24, new Color(0.76f, 0.95f, 1f, 0.62f * fade), 1.5f, true);
    }

    private static Color Fade(Color color, float alpha) =>
        new(color.R, color.G, color.B, Math.Clamp(alpha, 0f, 1f));

    private void DrawEllipseArc(Vector2 center, float radiusX, float radiusY, Color color, float width, int segments = 72)
    {
        if (radiusX <= 0.01f || radiusY <= 0.01f)
        {
            return;
        }

        if (!_ellipsePointBuffers.TryGetValue(segments + 1, out var arcPoints) || arcPoints.Length != segments + 1)
        {
            arcPoints = new Vector2[segments + 1];
            _ellipsePointBuffers[segments + 1] = arcPoints;
        }

        for (var index = 0; index <= segments; index++)
        {
            var angle = MathF.Tau * index / segments;
            arcPoints[index] = center + new Vector2(MathF.Cos(angle) * radiusX, MathF.Sin(angle) * radiusY);
        }

        DrawPolyline(arcPoints, color, width, true);
    }

    private void DrawEllipseDisc(Vector2 center, float radiusX, float radiusY, Color color, int segments = 56)
    {
        if (radiusX <= 0.01f || radiusY <= 0.01f)
        {
            return;
        }

        if (!_ellipsePointBuffers.TryGetValue(segments, out var points) || points.Length != segments)
        {
            points = new Vector2[segments];
            _ellipsePointBuffers[segments] = points;
        }

        for (var index = 0; index < segments; index++)
        {
            var angle = MathF.Tau * index / segments;
            points[index] = center + new Vector2(MathF.Cos(angle) * radiusX, MathF.Sin(angle) * radiusY);
        }

        DrawColoredPolygon(points, color);
    }

    /// <summary>
    /// Soft radial contact shadow: stacks shrinking ellipses so the edge feathers
    /// out like ambient occlusion instead of drawing a hard dark disc.
    /// </summary>
    private void DrawSoftEllipseShadow(Vector2 center, float radiusX, float radiusY, float maxAlpha, int layers = 7)
    {
        for (var i = layers - 1; i >= 0; i--)
        {
            var t = layers <= 1 ? 1f : i / (float)(layers - 1);
            var scale = Mathf.Lerp(0.36f, 1f, t);
            var layerAlpha = maxAlpha * 0.24f;
            DrawEllipseDisc(center, radiusX * scale, radiusY * scale, new Color(0.03f, 0.05f, 0.03f, layerAlpha), 44);
        }
    }

    private enum AbilityFxDrawMode
    {
        Burst,
        Aoe,
        TidalWave,
        Beam,
    }

    private bool DrawFxTexture(
        string key,
        Vector2 center,
        float width,
        float height,
        int frameIndex,
        float alpha = 1f,
        float rotation = 0f,
        bool flipH = false)
    {
        if (!PixelArtLibrary.IsLoaded ||
            !PixelArtLibrary.TryGetFx(key, out var set) ||
            set.Frames.Length == 0)
        {
            return false;
        }

        var tex = set.Frames[Math.Clamp(frameIndex, 0, set.Frames.Length - 1)];
        var tint = new Color(1f, 1f, 1f, Math.Clamp(alpha, 0f, 1f));
        if (MathF.Abs(rotation) > 1e-4f || flipH)
        {
            DrawSetTransform(center + _fieldShakeOffset, rotation, new Vector2(flipH ? -1f : 1f, 1f));
            DrawTextureRect(tex, new Rect2(-width * 0.5f, -height * 0.5f, width, height), false, tint);
            DrawSetTransform(_fieldShakeOffset, 0f, Vector2.One);
        }
        else
        {
            DrawTextureRect(tex, new Rect2(center.X - width * 0.5f, center.Y - height * 0.5f, width, height), false, tint);
        }

        return true;
    }

    /// <summary>
    /// Presentation-only projectile silhouette routing across all 81 ranged units.
    /// Separates arrows, physical gun/cannon/rocket shells, and magic orbs strictly
    /// by visual silhouette without altering BastionCore physics or balance.
    /// </summary>
    private static string ResolveProjectileVisualKey(string unitId, AttackFxKind fallbackKind) => unitId switch
    {
        // Guns & rapid-fire mechanical weapons (fixes hrif rifleman arrow mismatch).
        "hrif" or "h05C" or "h06R" or "h06Q" or "n01T" or "o009" => "proj_bullet",
        // Siege artillery & mortars.
        "hmtm" or "o001" or "n01E" or "n01F" or "n02E" or "n007" or "n02X" => "proj_mortar",
        // Tanks & heavy cannons.
        "h002" or "h099" or "h06T" or "h06S" or "h0A2" => "proj_cannon",
        // Crossbow bolt siege.
        "e005" => "proj_bolt",
        // Fire magic orbs.
        "h013" or "n001" or "n02H" => "orb_fire",
        // Frost magic orbs.
        "o00A" or "n015" or "o00C" or "o00D" or "n02M" or "n010" or "u000" or "n02J" or "n02L" => "orb_frost",
        // Shadow / void / undead magic orbs.
        "u005" or "u001" or "u00D" or "u009" or "n005" or "h04I" or "n01B" or "n019" or "n01A" or "n01D" or "n02C" or "h06U" or "o00E" or "n008" => "orb_shadow",
        // Lightning / arcane-energy orbs.
        "h016" or "h00Y" or "h01H" or "n00H" or "o003" or "h07B" or "h02M" or "h00W" or "h00U" => "orb_lightning",
        // Nature / druid orbs.
        "e007" or "e00J" or "e00I" or "e000" or "n02G" or "n004" => "orb_nature",
        // Chaos / naga magic orbs.
        "n00A" or "n02D" or "n00S" or "n01P" or "z001" => "orb_chaos",
        // Bows / archers / throwers.
        "e004" or "n01Z" or "u00H" or "e001" or "n022" or "n00V" or "z000" or "o00B" or "e002" or "o008" or "n020" or "n01O" or "n023" or "e003" or "n01Y" or "n02Y" => "proj_arrow",
        _ => fallbackKind switch
        {
            AttackFxKind.RifleShot => "proj_bullet",
            AttackFxKind.Fireball => "orb_fire",
            AttackFxKind.FrostBolt => "orb_frost",
            AttackFxKind.ShadowOrb => "orb_shadow",
            AttackFxKind.GryphonBolt or AttackFxKind.EnergyBeam => "orb_lightning",
            AttackFxKind.MortarShell => "proj_mortar",
            AttackFxKind.Rocket => "proj_rocket",
            _ => "proj_arrow",
        },
    };

    private static float ResolveProjectileDrawSize(string projKey, string unitId)
    {
        var isDragon = unitId is "u000" or "n001" or "n010" or "n02M" or "n01B" or "n01D";
        if (isDragon)
        {
            return 56f;
        }

        return projKey switch
        {
            "proj_arrow" or "proj_bolt" => 48f,
            "proj_bullet" => 36f,
            "proj_mortar" or "proj_cannon" or "proj_rocket" => 50f,
            _ => 44f,
        };
    }

    private static string? ResolveMuzzleVisualKey(string projKey) => projKey switch
    {
        "proj_bullet" or "proj_mortar" or "proj_cannon" or "proj_rocket" => "muzzle_flash",
        "proj_arrow" or "proj_bolt" => null,
        _ => "cast_spark",
    };

    private static (string Key, float Size) ResolveImpactVisualKey(string projKey) => projKey switch
    {
        "proj_arrow" or "proj_bolt" => ("impact_pierce", 46f),
        "proj_bullet" => ("impact_spark", 44f),
        "proj_mortar" or "proj_cannon" or "proj_rocket" => ("impact_blast", 104f),
        _ => ("impact_magic", 86f),
    };

    private static (string Key, AbilityFxDrawMode Mode, float BaseSize) ResolveAbilityFxVisual(
        AbilityFxKind kind) => kind switch
    {
        AbilityFxKind.InnerFire => ("holy_flame", AbilityFxDrawMode.Burst, 98f),
        AbilityFxKind.AutoHeal => ("heal_light", AbilityFxDrawMode.Burst, 98f),
        AbilityFxKind.HealWard => ("heal_ward_burst", AbilityFxDrawMode.Burst, 118f),
        AbilityFxKind.HexWard => ("hex_ward_burst", AbilityFxDrawMode.Burst, 118f),
        AbilityFxKind.VoodooHex => ("hex_vortex", AbilityFxDrawMode.Aoe, 128f),
        AbilityFxKind.Berserk => ("rage_burst", AbilityFxDrawMode.Burst, 108f),
        AbilityFxKind.Grounding => ("ground_net", AbilityFxDrawMode.Burst, 106f),
        AbilityFxKind.FrostArmor => ("ice_shield", AbilityFxDrawMode.Burst, 110f),
        AbilityFxKind.FrostNova => ("frost_nova", AbilityFxDrawMode.Aoe, 128f),
        AbilityFxKind.Howl => ("warcry_ring", AbilityFxDrawMode.Aoe, 128f),
        AbilityFxKind.Stomp => ("stomp_dust", AbilityFxDrawMode.Aoe, 128f),
        AbilityFxKind.FrostFreeze => ("freeze_crystal", AbilityFxDrawMode.Burst, 106f),
        AbilityFxKind.HealingWave => ("heal_wave", AbilityFxDrawMode.Burst, 112f),
        AbilityFxKind.SunStrike => ("sun_pillar", AbilityFxDrawMode.Aoe, 128f),
        AbilityFxKind.FaerieFire => ("spirit_fire", AbilityFxDrawMode.Burst, 98f),
        AbilityFxKind.Sleep => ("sleep_mist", AbilityFxDrawMode.Burst, 104f),
        AbilityFxKind.PhoenixMark => ("phoenix_rune", AbilityFxDrawMode.Burst, 116f),
        AbilityFxKind.PhaseShift => ("phase_ring", AbilityFxDrawMode.Burst, 102f),
        AbilityFxKind.Sheep => ("morph_swirl", AbilityFxDrawMode.Burst, 102f),
        AbilityFxKind.Beam => ("light_beam", AbilityFxDrawMode.Beam, 128f),
        AbilityFxKind.GraceRevive => ("revive_pillar", AbilityFxDrawMode.Burst, 122f),
        AbilityFxKind.NagaPurge => ("naga_purge", AbilityFxDrawMode.Burst, 108f),
        AbilityFxKind.NagaSummon => ("summon_sigil", AbilityFxDrawMode.Burst, 116f),
        AbilityFxKind.NagaManaShield => ("mana_bubble", AbilityFxDrawMode.Burst, 108f),
        AbilityFxKind.NagaCarapaceOrb => ("sea_orb_ward", AbilityFxDrawMode.Burst, 108f),
        AbilityFxKind.NagaPyramid => ("quake_ring", AbilityFxDrawMode.Aoe, 128f),
        AbilityFxKind.NagaTidalWave => ("tidal_wave", AbilityFxDrawMode.TidalWave, 160f),
        AbilityFxKind.NagaCharm => ("charm_swirl", AbilityFxDrawMode.Burst, 112f),
        AbilityFxKind.ChaosSpell => ("chaos_rift_burst", AbilityFxDrawMode.Burst, 118f),
        AbilityFxKind.ChaosSummon => ("chaos_sigil", AbilityFxDrawMode.Burst, 116f),
        AbilityFxKind.ChaosRoar => ("chaos_roar", AbilityFxDrawMode.Aoe, 128f),
        AbilityFxKind.UndeadRaise => ("necro_sigil", AbilityFxDrawMode.Burst, 114f),
        AbilityFxKind.UndeadSpell => ("necro_blast", AbilityFxDrawMode.Burst, 110f),
        AbilityFxKind.UndeadRot => ("rot_miasma", AbilityFxDrawMode.Aoe, 128f),
        AbilityFxKind.FallenImpale => ("spike_impale", AbilityFxDrawMode.Aoe, 128f),
        AbilityFxKind.FallenIncinerate => ("incinerate_burst", AbilityFxDrawMode.Burst, 112f),
        AbilityFxKind.FallenCorruption => ("corrupt_blight", AbilityFxDrawMode.Aoe, 128f),
        AbilityFxKind.Resurrect => ("revive_pillar", AbilityFxDrawMode.Burst, 124f),
        AbilityFxKind.MagicBurst => ("chaos_rift_burst", AbilityFxDrawMode.Aoe, 128f),
        AbilityFxKind.DeathExplosion => ("impact_blast", AbilityFxDrawMode.Aoe, 134f),
        AbilityFxKind.MechGrenadeBlast => ("impact_blast", AbilityFxDrawMode.Aoe, 124f),
        AbilityFxKind.PulverizeWave => ("stomp_dust", AbilityFxDrawMode.Aoe, 118f),
        AbilityFxKind.MechShieldApply => ("mana_bubble", AbilityFxDrawMode.Burst, 94f),
        AbilityFxKind.MechShieldBreak => ("impact_spark", AbilityFxDrawMode.Burst, 90f),
        AbilityFxKind.ManaBurn => ("impact_magic", AbilityFxDrawMode.Burst, 84f),
        _ => ("necro_blast", AbilityFxDrawMode.Burst, 100f),
    };

    private void DrawMeleeFx(BattleSimulation sim, AttackFxEvent attack)
    {
        var continuousTick = ContinuousSimTick(sim);
        var tTicks = continuousTick - attack.Tick;
        // Melee ImpactDelayTicks == 0: pre-swing arc at [-1,0), contact burst from t=0..8 ticks, fade by 11 ticks.
        if (tTicks < -1.05f || tTicks > 11.5f)
        {
            return;
        }

        var to = ResolveVisualImpactPoint(attack.TargetInstanceId, attack.ToX, attack.ToY, chestOffsetY: -14f);
        Vector2 strikeOrigin;
        if (_liveVisualCenterById.TryGetValue(attack.AttackerInstanceId, out var attackerCenter))
        {
            strikeOrigin = attackerCenter + new Vector2(0f, -14f);
        }
        else
        {
            var fromFallback = UiLayout.WorldPoint(attack.FromX, attack.FromY) + VisualFlightOffsetFor(attack.AttackerInstanceId);
            fromFallback.Y -= VisualAltitudeFor(attack.AttackerInstanceId);
            strikeOrigin = fromFallback + new Vector2(0f, -14f);
        }

        var delta = to - strikeOrigin;
        if (delta.LengthSquared() < 0.25f)
        {
            delta = new Vector2(attack.Owner == FactionId.Player ? 24f : -24f, 0f);
        }

        var angle = MathF.Atan2(delta.Y, delta.X);
        var zoomFactor = ZoomFactor();
        var ownerColor = attack.Owner == FactionId.Player ? UiPalette.PlayerBlue : UiPalette.EnemyRed;
        var warmSteel = Color.FromHtml("#fff4cf");

        _attackPrimaryHitByFxId.TryGetValue(attack.EventId, out var linkedHit);
        var evaded = attack.Evaded || (linkedHit?.WasEvaded ?? false);
        var shielded = !evaded && (linkedHit?.FullyAbsorbedByShield ?? false);
        var isHeavyHit = linkedHit is not null && (linkedHit.IsCrit || linkedHit.IsBackstab);

        // Slash arc: pre-swing faint arc, 6 frames across 7 ticks, then 4-tick fade-out.
        if (tTicks < 0f)
        {
            var pre = Math.Clamp(tTicks + 1f, 0f, 1f);
            if (!evaded && PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx("slash_melee", out var preSet))
            {
                DrawFxTexture("slash_melee", strikeOrigin.Lerp(to, 0.58f), 88f * zoomFactor, 88f * zoomFactor, 0, alpha: 0.30f * pre, rotation: angle);
            }

            DrawArc(strikeOrigin, 28f * zoomFactor, angle - 1.05f, angle - 0.55f, 8, Fade(warmSteel, 0.32f * pre), 2f, true);
        }
        else
        {
            var slashFade = tTicks <= 7f ? 1f : Math.Clamp(1f - (tTicks - 7f) / 4f, 0f, 1f);
            var slashPos = strikeOrigin.Lerp(to, 0.58f);
            if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx("slash_melee", out var slashSet))
            {
                var frame = UnitAnimationTiming.ComputeOneShotFxFrame(tTicks, 7f, slashSet.Frames.Length);
                DrawFxTexture("slash_melee", slashPos, 88f * zoomFactor, 88f * zoomFactor, frame,
                    alpha: (evaded ? 0.42f : 0.95f) * slashFade, rotation: angle);
            }

            if (tTicks <= 7f)
            {
                var progress = tTicks / 7f;
                var arcRadius = (26f + progress * 11f) * zoomFactor;
                var swingStart = angle - 0.88f + progress * 0.44f;
                const float swingSpan = 1.62f;
                DrawArc(strikeOrigin, arcRadius, swingStart, swingStart + swingSpan, 14, Fade(ownerColor, (evaded ? 0.14f : 0.30f) * slashFade), 8.5f, true);
                DrawArc(strikeOrigin, arcRadius + 1f, swingStart + 0.10f, swingStart + swingSpan - 0.10f, 14, Fade(warmSteel, (evaded ? 0.35f : 0.90f) * slashFade), 3.2f, true);
            }
        }

        if (evaded)
        {
            // Miss / evade: never draw cross, sparks or impact burst — only a faint air-wisp dissipating.
            if (tTicks >= 0f && tTicks < 8f)
            {
                var p = tTicks / 8f;
                DrawEllipseDisc(to + new Vector2(p * 10f, -p * 14f), 12f + p * 14f, 7f + p * 8f, new Color(0.75f, 0.95f, 1f, 0.10f * (1f - p)));
            }

            return;
        }

        if (shielded)
        {
            DrawShieldRipple(to, tTicks);
            return;
        }

        // Contact segment: pixel impact_spark (or impact_magic for spell melee) 4 frames across 8 ticks.
        if (tTicks < 8f)
        {
            var impactKey = attack.Weapon is { Type: AttackType.Magic or AttackType.Spells } ? "impact_magic" : "impact_spark";
            if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx(impactKey, out var impactSet))
            {
                var iFrame = UnitAnimationTiming.ComputeOneShotFxFrame(tTicks, 8f, impactSet.Frames.Length);
                var size = (isHeavyHit ? 64f : 44f) * zoomFactor;
                var alpha = tTicks <= 6f ? 1f : Math.Clamp(1f - (tTicks - 6f) / 2f, 0f, 1f);
                DrawFxTexture(impactKey, to, size, size, iFrame, alpha: alpha, rotation: (attack.EventId % 4) * 0.35f);
            }

            var impactP = Math.Clamp(tTicks / 7f, 0f, 1f);
            var fade = 1f - impactP * impactP;
            var sparkCount = isHeavyHit ? 10 : 6;
            var sparkBase = (attack.EventId % 7) * 0.19f;
            for (var index = 0; index < sparkCount; index++)
            {
                var spread = sparkCount == 1 ? 0f : (index / (float)(sparkCount - 1) - 0.5f) * 2.4f;
                var ray = angle + spread + sparkBase * 0.2f;
                var dir = new Vector2(MathF.Cos(ray), MathF.Sin(ray));
                var inner = (5f + impactP * 16f) * zoomFactor;
                var outer = inner + (11f - impactP * 5f) * zoomFactor;
                var sparkColor = index % 2 == 0 ? warmSteel : Color.FromHtml("#ffad5c");
                DrawLine(to + dir * inner, to + dir * outer, Fade(sparkColor, 0.92f * fade), 2.1f);
            }

            // 83.2 material-specific shard/spark fan (melee surface: armor sparks, shield-rim flecks, flesh puff, mech chips).
            if (linkedHit is { } meleeHitMat)
            {
                DrawMaterialShards(to, meleeHitMat.TargetMaterial, tTicks, isHeavyHit, attack.EventId);
            }

            // Sharp bright cross core only in the first 3.5 ticks, shrinking fast.
            if (tTicks < 3.5f)
            {
                var cp = tTicks / 3.5f;
                var crossLen = (14f - cp * 9f) * (isHeavyHit ? 1.35f : 1f) * zoomFactor;
                DrawLine(to - new Vector2(crossLen, 0f), to + new Vector2(crossLen, 0f), Fade(Colors.White, 0.95f * (1f - cp)), 2.4f);
                DrawLine(to - new Vector2(0f, crossLen), to + new Vector2(0f, crossLen), Fade(Colors.White, 0.95f * (1f - cp)), 2.4f);
            }

            if (linkedHit?.IsBash == true)
            {
                var ringR = (14f + impactP * 30f) * zoomFactor;
                DrawArc(to, ringR, 0f, Mathf.Tau, 24, Fade(Color.FromHtml("#ffd45f"), 0.85f * fade), 3f, true);
            }
        }
    }

    private static (Color Core, Color Glow, float TrailWidth, float HeadRadius, float TrailFraction) ProjectileLook(
        AttackFxKind kind) => kind switch
    {
        AttackFxKind.Arrow => (Color.FromHtml("#e4ffd9"), Color.FromHtml("#77e0b4"), 2.4f, 2.8f, 0.17f),
        AttackFxKind.Fireball => (Color.FromHtml("#fff2ae"), Color.FromHtml("#ff703f"), 5.4f, 6.2f, 0.22f),
        AttackFxKind.GryphonBolt => (Color.FromHtml("#e8fcff"), Color.FromHtml("#6acbff"), 4.4f, 4.6f, 0.18f),
        AttackFxKind.MortarShell => (Color.FromHtml("#ffe1a0"), Color.FromHtml("#b29368"), 4.2f, 5.6f, 0.19f),
        AttackFxKind.Rocket => (Color.FromHtml("#fff5d7"), Color.FromHtml("#ff5646"), 4.8f, 4.4f, 0.30f),
        AttackFxKind.RifleShot => (Color.FromHtml("#fffbd7"), Color.FromHtml("#ffd45f"), 2.4f, 2.4f, 0.20f),
        AttackFxKind.FrostBolt => (Color.FromHtml("#ecfbff"), Color.FromHtml("#56c8ff"), 3.8f, 4.4f, 0.22f),
        AttackFxKind.ShadowOrb => (Color.FromHtml("#e6b8ff"), Color.FromHtml("#7c3aed"), 4.6f, 5.2f, 0.24f),
        AttackFxKind.EnergyBeam => (Color.FromHtml("#fffce0"), Color.FromHtml("#38e8d8"), 3.6f, 3.2f, 0.38f),
        _ => (UiPalette.BrightText, UiPalette.SoftText, 2.4f, 3f, 0.16f),
    };

    private void DrawProjectileFx(BattleSimulation sim, AttackFxEvent attack)
    {
        var fromWorld = new Vector2((float)attack.FromX, (float)attack.FromY);
        var launchToWorld = new Vector2((float)attack.ToX, (float)attack.ToY);
        // World-space launch distance locked to AttackFxProfile.ImpactDelayTicks so visuals land on ImpactTick.
        var launchDistance = MathF.Max(1f, (launchToWorld - fromWorld).Length());
        if (attack.Profile.ProjectileSpeed <= 0.0)
        {
            return;
        }

        var continuousTick = ContinuousSimTick(sim);
        // Lock visual flight duration to integer ImpactDelayTicks so visual arrival matches ev.ImpactTick exactly.
        var duration = ImpactMaterialLogic.LockedFlightSeconds(attack.ImpactDelayTicks);
        const float impactWindow = 0.32f;
        var age = (continuousTick - attack.Tick) * (float)SimConstants.SecondsPerTick;
        if (age < -0.5f || age > duration + impactWindow)
        {
            return;
        }

        var from = ResolveLaunchScreenPoint(attack);
        var fromAlt = VisualAltitudeFor(attack.AttackerInstanceId);
        // Visual center already includes altitude, stagger and flight offset; chestOffsetY places impact on torso.
        var target = ResolveVisualImpactPoint(attack.TargetInstanceId, attack.ToX, attack.ToY, chestOffsetY: -12f);
        var delta = target - from;
        var distance = delta.Length();
        if (distance < 0.5f)
        {
            return;
        }

        var (core, glow, trailWidth, headRadius, trailFraction) = ProjectileLook(attack.Profile.Kind);
        var ownerColor = attack.Owner == FactionId.Player ? UiPalette.PlayerBlue : UiPalette.EnemyRed;
        var projKey = ResolveProjectileVisualKey(attack.UnitId, attack.Profile.Kind);
        if (projKey == "proj_bullet")
        {
            // hrif resolves profile kind Arrow for rules/tests; visuals use warm metallic tracer colors.
            core = Color.FromHtml("#fff1c4");
            glow = Color.FromHtml("#f2b64c");
        }

        var zoomFactor = ZoomFactor();
        var isDragon = attack.UnitId is "u000" or "n001" or "n010" or "n02M" or "n01B" or "n01D";
        var isElemental = isDragon || projKey.StartsWith("orb_", StringComparison.Ordinal) ||
                          projKey is "proj_rocket" or "proj_cannon" or "proj_mortar";

        if (age <= duration)
        {
            var progress = Math.Clamp(age / duration, 0f, 1f);
            // Downward aerial dragon breaths fire straighter rather than lobbing upward like bow arrows.
            var arcScale = fromAlt > 12f && from.Y < target.Y - 20f ? 0.14f : 0.42f;
            var lift = MathF.Min(distance * (float)attack.Profile.ArcFactor * arcScale, 110f);
            var effectiveTrailFrac = isDragon ? 0.42f : isElemental ? MathF.Max(trailFraction, 0.30f) : trailFraction;
            var trailProgress = MathF.Max(0f, progress - effectiveTrailFrac);
            var trailOffset = new Vector2(0f, -MathF.Sin(MathF.PI * trailProgress) * lift);
            var positionOffset = new Vector2(0f, -MathF.Sin(MathF.PI * progress) * lift);
            var trailStart = from.Lerp(target, trailProgress) + trailOffset;
            var position = from.Lerp(target, progress) + positionOffset;

            if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx(projKey, out var projSet))
            {
                var nextP = MathF.Min(1f, progress + 0.04f);
                var nextPos = from.Lerp(target, nextP) + new Vector2(0f, -MathF.Sin(MathF.PI * nextP) * lift);
                var tangent = nextPos - position;
                var rot = tangent.LengthSquared() > 1e-4f
                    ? MathF.Atan2(tangent.Y, tangent.X)
                    : MathF.Atan2(delta.Y, delta.X);

                // Volumetric multi-layer glowing ribbon + trailing motes eliminate flat-sticker look.
                if (trailProgress < progress)
                {
                    var midP = trailProgress + (progress - trailProgress) * 0.45f;
                    var midPos = from.Lerp(target, midP) + new Vector2(0f, -MathF.Sin(MathF.PI * midP) * lift);
                    var outerW = isDragon ? 18f : isElemental ? MathF.Max(9f, trailWidth * 2.4f) : trailWidth * 1.6f;
                    var innerW = isDragon ? 7.5f : MathF.Max(2.6f, trailWidth * 0.9f);
                    DrawLine(trailStart, position, Fade(glow, isDragon ? 0.26f : 0.18f), outerW, true);
                    DrawLine(midPos, position, Fade(glow, isDragon ? 0.62f : 0.46f), innerW * 1.45f, true);
                    DrawLine(midPos.Lerp(position, 0.35f), position, Fade(core, 0.88f), innerW * 0.55f, true);

                    if (isElemental)
                    {
                        var moteCount = isDragon ? 4 : 2;
                        for (var m = 1; m <= moteCount; m++)
                        {
                            var mp = MathF.Max(0f, progress - m * (effectiveTrailFrac / (moteCount + 1)));
                            var mPos = from.Lerp(target, mp) + new Vector2(0f, -MathF.Sin(MathF.PI * mp) * lift);
                            var jitter = MathF.Sin((float)_animVisualSeconds * 16f + attack.EventId + m * 2.1f) * (isDragon ? 4.5f : 2.5f);
                            mPos.Y += jitter;
                            var mr = (isDragon ? 4.5f : 2.8f) * (1f - m / (float)(moteCount + 1));
                            DrawCircle(mPos, mr, Fade(core, 0.72f));
                        }
                    }
                }

                if (isDragon)
                {
                    DrawCircle(position, 22f, Fade(glow, 0.24f));
                    DrawCircle(position, 11f, Fade(core, 0.34f));
                }

                var frame = UnitAnimationTiming.ComputeLoopFxFrame(continuousTick + attack.EventId * 0.37f, 1.4f, projSet.Frames.Length);
                var drawSize = ResolveProjectileDrawSize(projKey, attack.UnitId) * zoomFactor;
                DrawFxTexture(projKey, position, drawSize, drawSize, frame, alpha: 1f, rotation: rot);

                if (progress < 0.26f)
                {
                    var muzzleKey = ResolveMuzzleVisualKey(projKey);
                    if (muzzleKey is not null && PixelArtLibrary.TryGetFx(muzzleKey, out var muzzleSet))
                    {
                        var mFrame = UnitAnimationTiming.ComputeOneShotFxFrame(progress / 0.26f * 100f, 100f, muzzleSet.Frames.Length);
                        var muzzleSize = (isDragon ? 54f : 40f) * zoomFactor;
                        DrawFxTexture(muzzleKey, from, muzzleSize, muzzleSize, mFrame, alpha: 1f - progress / 0.26f * 0.4f);
                    }
                }

                return;
            }

            if (trailProgress < progress)
            {
                DrawLine(trailStart, position, Fade(glow, 0.36f), trailWidth * 2.25f);
                DrawLine(trailStart, position, Fade(glow, 0.92f), trailWidth);
                DrawLine(
                    trailStart.Lerp(position, 0.32f),
                    position,
                    Fade(core, 0.92f),
                    MathF.Max(1.1f, trailWidth * 0.36f));
            }

            switch (attack.Profile.Kind)
            {
                case AttackFxKind.Arrow:
                    DrawLine(trailStart, position, Fade(core, 0.90f), 1.9f);
                    DrawCircle(position, headRadius + 2.2f, Fade(glow, 0.28f));
                    DrawCircle(position, headRadius, core);
                    break;
                case AttackFxKind.RifleShot:
                    DrawCircle(position, headRadius + 2.4f, Fade(glow, 0.30f));
                    DrawCircle(position, headRadius, core);
                    break;
                case AttackFxKind.Rocket:
                    DrawCircle(trailStart.Lerp(position, 0.35f), headRadius + 5.5f, Fade(glow, 0.22f));
                    DrawCircle(position, headRadius + 3.8f, Fade(glow, 0.30f));
                    DrawCircle(position, headRadius, core);
                    break;
                case AttackFxKind.MortarShell:
                    DrawCircle(position, headRadius + 4.6f, Fade(core, 0.15f));
                    DrawCircle(position, headRadius, Color.FromHtml("#705f4b"));
                    DrawCircle(position, headRadius - 1.7f, core);
                    break;
                default:
                    DrawCircle(position, headRadius + 3.8f, Fade(glow, 0.25f));
                    DrawCircle(position, headRadius, glow);
                    DrawCircle(position, headRadius * 0.58f, core);
                    break;
            }

            if (progress < 0.24f)
            {
                var flash = 1f - progress / 0.24f;
                DrawCircle(from, 5.0f + 4f * (1f - flash), Fade(MakeBright(attack.Profile.Kind), 0.68f * flash));
                DrawArc(from, 9f + 6f * (1f - flash), 0f, MathF.Tau, 20, Fade(ownerColor, 0.72f * flash), 2f, true);
            }

            return;
        }

        var impactTicks = (age - duration) * (float)SimConstants.TicksPerSecond;
        var impactProgress = Math.Clamp(impactTicks / (impactWindow * (float)SimConstants.TicksPerSecond), 0f, 1f);
        _attackPrimaryHitByFxId.TryGetValue(attack.EventId, out var linkedHit);
        var evaded = attack.Evaded || (linkedHit?.WasEvaded ?? false);
        if (evaded)
        {
            // Evaded projectiles never produce impact bursts or sparks; faint air wisp only.
            DrawEllipseDisc(target + new Vector2(impactProgress * 12f, -impactProgress * 10f),
                8f + impactProgress * 12f, 5f + impactProgress * 7f, new Color(0.80f, 0.96f, 1f, 0.10f * (1f - impactProgress)));
            return;
        }

        if (linkedHit?.FullyAbsorbedByShield ?? false)
        {
            DrawShieldRipple(target, impactTicks);
            return;
        }

        var (impactKey, impactSize) = ResolveImpactVisualKey(projKey);
        if (isDragon)
        {
            impactSize = MathF.Max(impactSize, 108f);
        }

        impactSize *= zoomFactor;
        // Layer elemental shockwave & sparks underneath the pixel burst so every hit
        // reads crisply with real weight (especially dragon splash breaths).
        DrawProjectileImpact(target, attack.Profile.Kind, impactProgress, (isDragon ? 1.45f : 1.0f) * zoomFactor);
        if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx(impactKey, out var impactSet))
        {
            var iFrame = UnitAnimationTiming.ComputeOneShotFxFrame(impactTicks, impactWindow * (float)SimConstants.TicksPerSecond, impactSet.Frames.Length);
            DrawFxTexture(impactKey, target, impactSize, impactSize, iFrame, alpha: 1f - impactProgress * 0.22f);
        }

        // 83.2 material shards: unit surface material snapshot; ground/masonry impact (siege no unit hit) uses stone debris.
        var projMat = ImpactMaterialLogic.ResolveProjectileShardMaterial(attack.Profile.Kind, linkedHit?.TargetMaterial);
        if (projMat is { } mat)
        {
            DrawMaterialShards(target, mat, impactTicks, attack.Profile.Kind is AttackFxKind.MortarShell or AttackFxKind.Rocket, attack.EventId);
        }
    }

    private void DrawMaterialShards(Vector2 point, HitMaterialKind material, float ageTicks, bool heavy, long eventId)
    {
        if (ageTicks < 0f)
        {
            return;
        }

        var style = ImpactMaterialLogic.ResolveMaterialVisual(material, heavy);
        if (ageTicks >= style.LifeTicks)
        {
            return;
        }

        MaterialShardDrawCounts[material] = MaterialShardDrawCounts.GetValueOrDefault(material) + 1;
        LastMaterialShardPosition = point;
        LastMaterialShardMaterial = material;
        MaterialShardPositionsThisFrame[material] = point;

        var lifeP = ageTicks / style.LifeTicks;
        var fade = 1f - lifeP * lifeP;
        var zoom = ZoomFactor();
        var dirs = ImpactMaterialLogic.ShardDirections(eventId, style.ShardCount);
        var col = new Color(style.R / 255f, style.G / 255f, style.B / 255f, 1f);
        var gravityScale = style.Kind is MaterialVisualKind.MechChips or MaterialVisualKind.StoneDebris ? 0.45f : 0.12f;
        for (var i = 0; i < dirs.Length; i++)
        {
            var d = new Vector2(dirs[i].X, dirs[i].Y);
            var travel = ageTicks * style.ShardSpeedPxPerTick * (0.65f + (i % 3) * 0.2f) * zoom;
            var pos = point + d * travel + new Vector2(0f, ageTicks * ageTicks * gravityScale * zoom);
            switch (style.Kind)
            {
                case MaterialVisualKind.MetalSparks:
                    DrawLine(pos - d * 4f * zoom, pos + d * 3f * zoom, Fade(i % 2 == 0 ? col : Colors.White, 0.95f * fade), 2.0f, true);
                    break;
                case MaterialVisualKind.FleshPuff:
                    var r = (2.4f - lifeP * 1.2f) * zoom;
                    if (r > 0.8f)
                    {
                        DrawCircle(pos, r, Fade(col, 0.78f * fade));
                    }

                    break;
                default:
                    var s = (style.Kind == MaterialVisualKind.MechChips ? 5.0f : 5.6f) * (1f - lifeP * 0.40f) * zoom;
                    var chipCol = style.Kind == MaterialVisualKind.MechChips && i % 2 == 0
                        ? new Color(0.78f, 0.96f, 1f, 0.96f * fade)
                        : Fade(col, 0.96f * fade);
                    var chipRect = new Rect2(MathF.Round(pos.X - s * 0.5f), MathF.Round(pos.Y - s * 0.5f), s, s);
                    DrawRect(chipRect.Grow(1f), new Color(0.09f, 0.12f, 0.16f, 0.85f * fade));
                    DrawRect(chipRect, chipCol);
                    break;
            }
        }
    }

    private static Color MakeBright(AttackFxKind kind) => kind switch
    {
        AttackFxKind.Fireball => Color.FromHtml("#ffd078"),
        AttackFxKind.Rocket => Color.FromHtml("#ff9b73"),
        AttackFxKind.GryphonBolt => Color.FromHtml("#c2f2ff"),
        AttackFxKind.MortarShell => Color.FromHtml("#ffe2a1"),
        AttackFxKind.FrostBolt => Color.FromHtml("#b8efff"),
        AttackFxKind.ShadowOrb => Color.FromHtml("#d8a6ff"),
        AttackFxKind.EnergyBeam => Color.FromHtml("#a8fff6"),
        _ => Color.FromHtml("#fff8d9"),
    };

    private void DrawProjectileImpact(Vector2 point, AttackFxKind kind, float progress, float scale = 1f)
    {
        var fade = 1f - progress;
        var big = kind is AttackFxKind.MortarShell or AttackFxKind.Rocket or AttackFxKind.Fireball or AttackFxKind.FrostBolt or AttackFxKind.ShadowOrb;
        var color = kind switch
        {
            AttackFxKind.Fireball => Color.FromHtml("#ff8a55"),
            AttackFxKind.Rocket => Color.FromHtml("#ff634f"),
            AttackFxKind.GryphonBolt => Color.FromHtml("#79d5ff"),
            AttackFxKind.MortarShell => Color.FromHtml("#ffd88c"),
            AttackFxKind.Arrow => Color.FromHtml("#9cebc5"),
            AttackFxKind.RifleShot => Color.FromHtml("#ffe08a"),
            AttackFxKind.FrostBolt => Color.FromHtml("#6fd6ff"),
            AttackFxKind.ShadowOrb => Color.FromHtml("#9d4edd"),
            AttackFxKind.EnergyBeam => Color.FromHtml("#4ef2e0"),
            _ => Color.FromHtml("#fff4ca"),
        };
        var ring = ((big ? 15f : 7f) + (big ? 27f : 12f) * progress) * scale;
        if (big)
        {
            DrawCircle(point, ring, Fade(color, 0.14f * fade));
        }

        DrawArc(point, ring, 0f, MathF.Tau, big ? 28 : 16, Fade(color, 0.95f * fade), big ? 3.8f : 2.1f, true);
        if (big)
        {
            DrawArc(point, ring * 0.55f, 0f, MathF.Tau, 20, Fade(UiPalette.BrightText, 0.70f * fade), 1.7f, true);
        }

        var rays = big ? 6 : 4;
        for (var index = 0; index < rays; index++)
        {
            var angle = index * MathF.Tau / rays + (big ? 0.26f : 0.0f);
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            DrawLine(
                point + direction * (4f + progress * ring * 0.22f),
                point + direction * (ring * 0.68f + progress * ring * 0.45f),
                Fade(UiPalette.BrightText, 0.84f * fade),
                big ? 2.3f : 1.7f);
        }
    }

    private void DrawProjectiles(BattleSimulation sim)
    {
        // Generic snapshot-driven marker: BastionCore owns all projectile motion
        // and hit rules; the view only paints position and ownership.
        var continuousTick = ContinuousSimTick(sim);
        foreach (var shot in sim.CannonShots)
        {
            var from = UiLayout.WorldPoint(shot.OriginX, shot.OriginY);
            var to = UiLayout.WorldPoint(shot.X, shot.Y);
            var progress = Math.Clamp((continuousTick - shot.FiredAt) / (shot.ImpactAt - shot.FiredAt), 0f, 1f);
            var position = from.Lerp(to, progress);
            if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx("proj_cannon", out var cannonSet))
            {
                var rot = MathF.Atan2(to.Y - from.Y, to.X - from.X);
                var frame = UnitAnimationTiming.ComputeLoopFxFrame(continuousTick, 1.4f, cannonSet.Frames.Length);
                var cannonSize = 44f * ZoomFactor();
                DrawFxTexture("proj_cannon", position, cannonSize, cannonSize, frame, alpha: 1f, rotation: rot);
                continue;
            }

            DrawLine(from.Lerp(to, Mathf.Max(0f, progress - 0.12f)), position, UiPalette.Accent, 3f);
            DrawCircle(position, 6f, ProjectileCore);
        }

        var projAlpha = Paused ? 1f : Math.Clamp(RenderAlpha, 0f, 1f);
        foreach (var projectile in _projectileSnapshots)
        {
            var px = projectile.X;
            var py = projectile.Y;
            if (_projectileCurrPos.TryGetValue(projectile.ProjectileId, out var curr))
            {
                var prev = _projectilePrevPos.GetValueOrDefault(projectile.ProjectileId, curr);
                px = prev.X + (curr.X - prev.X) * projAlpha;
                py = prev.Y + (curr.Y - prev.Y) * projAlpha;
            }

            var center = UiLayout.WorldPoint(px, py);
            if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx("orb_arcane", out var arcaneSet))
            {
                var frame = UnitAnimationTiming.ComputeLoopFxFrame(continuousTick, 1.4f, arcaneSet.Frames.Length);
                var orbSize = 34f * ZoomFactor();
                DrawFxTexture("orb_arcane", center, orbSize, orbSize, frame, alpha: 1f);
                continue;
            }

            var rim = projectile.Owner == FactionId.Player ? PlayerUnitRim : EnemyUnitRim;
            DrawCircle(center, 9f, ProjectileGlow);
            DrawCircle(center, 5.5f, rim);
            DrawCircle(center, 4.2f, ProjectileBody);
            DrawCircle(center, 2f, ProjectileCore);
        }

        // North Absolute Zero Launcher (h03O) roaming frost orbs (previously invisible!).
        var pulse = 0.5f + 0.5f * MathF.Sin((float)_animVisualSeconds * 8f);
        foreach (var orb in sim.NorthFrostOrbs)
        {
            var center = UiLayout.WorldPoint(orb.X, orb.Y);
            var frostColor = orb.Owner == FactionId.Player ? Color.FromHtml("#7de8ff") : Color.FromHtml("#a5c8ff");
            DrawEllipseDisc(center, 44f, 26f, Fade(frostColor, 0.08f + 0.04f * pulse));
            DrawEllipseArc(center, 44f, 26f, Fade(frostColor, 0.42f + 0.18f * pulse), 1.8f, 32);
            if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx("orb_frost", out var frostSet))
            {
                var frame = UnitAnimationTiming.ComputeLoopFxFrame(ContinuousSimTick(sim), 1.4f, frostSet.Frames.Length);
                DrawFxTexture("orb_frost", center, 52f, 52f, frame, alpha: 0.96f, rotation: (float)_animVisualSeconds * 3.5f);
            }
            else
            {
                DrawCircle(center, 14f, Fade(frostColor, 0.45f));
                DrawCircle(center, 8f, Color.FromHtml("#ecfbff"));
            }
        }

        // Mechanical in-flight grenades: pixel mortar body + bright tail; ground danger ring is drawn beneath units.
        foreach (var grenade in sim.MechGrenades)
        {
            var span = MathF.Max(1f, grenade.ImpactTick - grenade.FiredTick);
            var p = Math.Clamp((continuousTick - grenade.FiredTick) / span, 0f, 1f);
            var from = UiLayout.WorldPoint(grenade.FromX, grenade.FromY) + new Vector2(0f, -18f);
            var to = UiLayout.WorldPoint(grenade.ToX, grenade.ToY);
            var arcY = -MathF.Sin(MathF.PI * p) * 58f;
            var pos = from.Lerp(to, p) + new Vector2(0f, arcY);
            var tailP = MathF.Max(0f, p - 0.16f);
            var tailPos = from.Lerp(to, tailP) + new Vector2(0f, -MathF.Sin(MathF.PI * tailP) * 58f);
            DrawLine(tailPos, pos, Fade(Color.FromHtml("#ffb86c"), 0.55f), 4.5f, true);
            DrawLine(tailPos, pos, Fade(Color.FromHtml("#fff0c2"), 0.75f), 2f, true);
            if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx("proj_mortar", out var mortarSet))
            {
                var frame = UnitAnimationTiming.ComputeLoopFxFrame(continuousTick, 1.4f, mortarSet.Frames.Length);
                var size = 36f * ZoomFactor();
                var rot = MathF.Atan2(pos.Y - tailPos.Y, pos.X - tailPos.X);
                DrawFxTexture("proj_mortar", pos, size, size, frame, alpha: 1f, rotation: rot * 0.35f);
            }
            else
            {
                DrawCircle(pos, 7f, Color.FromHtml("#ff9d3b"));
                DrawCircle(pos, 3.5f, Color.FromHtml("#fff4cc"));
            }
        }
    }

    private void DrawAbilityGroundEffects(BattleSimulation sim)
    {
        var continuousTick = ContinuousSimTick(sim);
        // Grenade landing danger rings stay on the ground beneath unit sprites (no face-covering).
        foreach (var grenade in sim.MechGrenades)
        {
            var span = MathF.Max(1f, grenade.ImpactTick - grenade.FiredTick);
            var p = Math.Clamp((continuousTick - grenade.FiredTick) / span, 0f, 1f);
            var ground = UiLayout.WorldPoint(grenade.ToX, grenade.ToY);
            var rx = MathF.Max(22f, (float)grenade.Radius * UiLayout.WorldScaleX);
            DrawEllipseDisc(ground, rx, rx * 0.42f, new Color(1f, 0.62f, 0.24f, 0.05f + 0.08f * p));
            DrawEllipseArc(ground, rx, rx * 0.42f, Fade(Color.FromHtml("#ffae52"), 0.25f + 0.35f * p), 1.5f, 24);
        }

        // Low-alpha ground rings for AOE abilities beneath feet; crisp sprite outer edges stay above units.
        foreach (var fx in sim.RecentAbilityFx)
        {
            var elapsedTicks = continuousTick - fx.Tick;
            if (elapsedTicks < 0f || elapsedTicks > 34f)
            {
                continue;
            }

            var (fxKey, drawMode, baseSize) = ResolveAbilityFxVisual(fx.Kind);
            if (drawMode != AbilityFxDrawMode.Aoe)
            {
                continue;
            }

            var color = fx.Owner == FactionId.Player ? UiPalette.PlayerBlue : UiPalette.EnemyRed;
            var ground = ResolveVisualImpactPoint(fx.TargetInstanceId, fx.ToX, fx.ToY, chestOffsetY: 0f);
            var rx = MathF.Max(36f, (float)fx.Radius * UiLayout.WorldScaleX);
            var fade = elapsedTicks <= 24f ? 1f : Math.Clamp(1f - (elapsedTicks - 24f) / 10f, 0f, 1f);
            DrawEllipseDisc(ground, rx, rx * 0.44f, Fade(color, 0.06f * fade));
            DrawEllipseArc(ground, rx, rx * 0.44f, Fade(color, 0.30f * fade), 1.6f, 48);
        }
    }

    private void DrawBuildingCollapseBursts(BattleSimulation sim)
    {
        if (_buildingCollapses.Count == 0)
        {
            return;
        }

        var continuousTick = ContinuousSimTick(sim);
        var zoomFactor = ZoomFactor();
        foreach (var burst in _buildingCollapses)
        {
            var age = continuousTick - burst.StartTick;
            if (age < 0f || age > 30f)
            {
                continue;
            }

            // Use event snapshot coordinates so collapsing buildings still render after slot removal.
            var center = UiLayout.WorldPoint(burst.WorldX, burst.WorldY) + new Vector2(0f, -18f);
            var fade = Math.Clamp(1f - age / 30f, 0f, 1f);
            if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx("impact_blast", out var blastSet) && age < 16f)
            {
                var frame = UnitAnimationTiming.ComputeOneShotFxFrame(age, 14f, blastSet.Frames.Length);
                var size = MathF.Max(96f, burst.Radius * 1.9f) * zoomFactor;
                DrawFxTexture("impact_blast", center, size, size, frame, alpha: Math.Clamp(1f - age / 16f, 0f, 1f));
            }

            var p = age / 30f;
            DrawEllipseDisc(center + new Vector2(0f, -p * 20f), burst.Radius * (0.55f + p * 0.75f), burst.Radius * (0.30f + p * 0.35f),
                new Color(0.45f, 0.40f, 0.36f, 0.24f * fade));
            DrawArc(center, burst.Radius * (0.45f + p * 1.1f), 0f, Mathf.Tau, 28, Fade(Color.FromHtml("#ffcf7a"), 0.45f * fade), 2.4f, true);
        }
    }

    private void DrawNuclearEffects(BattleSimulation sim, Font font)
    {
        // Detonations: three expanding rings for the 400/800/1200
        // radii, under the in-flight markers and HUD panels.
        foreach (var blast in sim.RecentNuclearBlasts)
        {
            // Keep BattleSimulation.NuclearBlastFxTicks (150) untouched for core list pruning; only remap visual time.
            var ageTicks = ContinuousSimTick(sim) - blast.Tick;
            if (ageTicks < 0f || ageTicks > BattleSimulation.NuclearBlastFxTicks)
            {
                continue;
            }

            const float flashTicks = 3f;
            const float burstTicks = 18f;
            const float smokeTicks = 24f;
            var center = UiLayout.WorldPoint(blast.X, blast.Y);
            var outerRx = (float)BattleSimulation.NuclearBlastOuterRadius * UiLayout.WorldScaleX;
            var outerRy = (float)BattleSimulation.NuclearBlastOuterRadius;
            if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx("nuclear_blast", out var nukeSet))
            {
                // Three-stage detonation: instant white core (0-3t), easeOut 6-frame burst (0-18t), smoke tail fade (18-45t).
                if (ageTicks < flashTicks + 4f)
                {
                    var ft = Math.Clamp(ageTicks / (flashTicks + 4f), 0f, 1f);
                    var coreScale = 0.90f + 0.16f * (1f - (1f - ft) * (1f - ft));
                    DrawCircle(center, outerRx * coreScale * 0.85f, Fade(Color.FromHtml("#fff6dc"), 0.72f * (1f - ft)));
                    DrawCircle(center, outerRx * coreScale * 0.48f, Fade(Colors.White, 0.92f * (1f - ft)));
                }

                if (ageTicks < burstTicks + 6f)
                {
                    var u = Math.Clamp(ageTicks / burstTicks, 0f, 1f);
                    var easeOut = 1f - MathF.Pow(1f - u, 3f);
                    var nFrame = Math.Clamp((int)(easeOut * nukeSet.Frames.Length), 0, nukeSet.Frames.Length - 1);
                    var scale = 0.90f + 0.15f * easeOut;
                    var alpha = ageTicks <= burstTicks ? 1f : Math.Clamp(1f - (ageTicks - burstTicks) / 6f, 0f, 1f);
                    DrawFxTexture("nuclear_blast", center, outerRx * 2f * scale, outerRy * 2f * scale, nFrame, alpha: alpha);
                }

                if (ageTicks >= burstTicks)
                {
                    var st = Math.Clamp((ageTicks - burstTicks) / smokeTicks, 0f, 1f);
                    var smokeR = outerRx * (0.62f + 0.38f * (1f - (1f - st) * (1f - st)));
                    DrawEllipseDisc(center, smokeR, smokeR * 0.55f, new Color(0.22f, 0.20f, 0.20f, 0.32f * (1f - st)));
                    DrawEllipseArc(center, smokeR * (0.7f + 0.4f * st), smokeR * 0.36f, Fade(NuclearAccent, 0.28f * (1f - st)), 3f, 48);
                }

                continue;
            }

            var progress = Math.Clamp(ageTicks / (float)BattleSimulation.NuclearBlastFxTicks, 0f, 1f);
            var fade = 1f - progress;
            var radii = new[]
            {
                (float)BattleSimulation.NuclearBlastOuterRadius,
                (float)BattleSimulation.NuclearBlastMidRadius,
                (float)BattleSimulation.NuclearBlastInnerRadius,
            };
            foreach (var radius in radii)
            {
                var ring = radius * (0.25f + 0.75f * progress);
                var ringX = ring * UiLayout.WorldScaleX;
                var ringY = ring * UiLayout.WorldScaleY;
                DrawEllipseDisc(center, ringX, ringY, Fade(NuclearAccent, 0.10f * fade));
                DrawEllipseArc(center, ringX, ringY, Fade(NuclearHot, 0.85f * fade), radius > 700f ? 4f : 3f, 64);
            }

            var core = MathF.Max(6f, 76f * (1f - progress));
            DrawCircle(center, core * 2.4f, Fade(NuclearAccent, 0.35f * fade));
            DrawCircle(center, core * 1.3f, Fade(NuclearHot, 0.65f * fade));
            DrawCircle(center, core * 0.6f, Fade(UiPalette.BrightText, 0.95f * fade));
            var label = blast.CastleDamage > 0
                ? $"核爆 · 单位{blast.UnitHits} 建筑{blast.BuildingHits} 主堡{blast.CastleDamage:0}"
                : $"核爆 · 单位{blast.UnitHits} 建筑{blast.BuildingHits}";
            DrawString(
                font,
                center + new Vector2(-180f, -150f),
                label,
                HorizontalAlignment.Center,
                360f,
                14,
                Fade(UiPalette.BrightText, 0.9f * fade));
        }

        // Unresolved strikes: danger rings around the rolled target point,
        // plus the missile once it appears.
        foreach (var strike in sim.NuclearStrikes)
        {
            var target = UiLayout.WorldPoint(strike.TargetX, strike.TargetY);
            var accent = strike.Owner == FactionId.Player ? UiPalette.PlayerBlue : UiPalette.EnemyRed;
            var seconds = strike.TicksUntilImpact * (float)SimConstants.SecondsPerTick;
            var pulse = 0.5f + 0.5f * MathF.Sin(sim.Tick * 0.35f + strike.StrikeId);
            DrawEllipseArc(target, (float)BattleSimulation.NuclearBlastOuterRadius * UiLayout.WorldScaleX, (float)BattleSimulation.NuclearBlastOuterRadius * UiLayout.WorldScaleY, Fade(accent, 0.10f), 1f, 72);
            DrawEllipseArc(target, (float)BattleSimulation.NuclearBlastMidRadius * UiLayout.WorldScaleX, (float)BattleSimulation.NuclearBlastMidRadius * UiLayout.WorldScaleY, Fade(accent, 0.16f + 0.08f * pulse), 1.2f, 56);
            DrawEllipseArc(target, (float)BattleSimulation.NuclearBlastInnerRadius * UiLayout.WorldScaleX, (float)BattleSimulation.NuclearBlastInnerRadius * UiLayout.WorldScaleY, Fade(accent, 0.24f + 0.14f * pulse), 1.6f, 40);
            DrawLine(target + new Vector2(-24f, 0f), target + new Vector2(24f, 0f), Fade(NuclearHot, 0.8f), 1.8f);
            DrawLine(target + new Vector2(0f, -24f), target + new Vector2(0f, 24f), Fade(NuclearHot, 0.8f), 1.8f);
            DrawCircle(target, 5f + 2f * pulse, Fade(NuclearHot, 0.55f));
            var countdown = strike.MissileInFlight
                ? $"核弹来袭 · 命中 {seconds:0.0}s"
                : $"核弹已发射 · 命中 {seconds:0.0}s";
            var labelOffset = (strike.StrikeId % 3) * 18f;
            DrawString(
                font,
                target + new Vector2(-110f, -42f - labelOffset),
                countdown,
                HorizontalAlignment.Center,
                220f,
                14,
                Fade(NuclearHot, 0.92f));

            if (!strike.MissileInFlight)
            {
                continue;
            }

            var position = UiLayout.WorldPoint(strike.MissileX, strike.MissileY);
            var direction = new Vector2((float)strike.DirectionX * UiLayout.WorldScaleX, (float)strike.DirectionY * UiLayout.WorldScaleY);
            if (direction.LengthSquared() > 1e-6f)
            {
                direction = direction.Normalized();
            }
            var tail = position - direction * 130f;
            DrawLine(tail, position, Fade(NuclearAccent, 0.35f), 13f);
            DrawLine(tail, position, Fade(NuclearHot, 0.85f), 4f);
            DrawCircle(position, 12f, Fade(NuclearAccent, 0.45f));
            DrawCircle(position, 7f, NuclearHot);
            DrawCircle(position, 3f, UiPalette.BrightText);
            DrawString(
                font,
                position + new Vector2(-70f, -32f),
                "核弹",
                HorizontalAlignment.Center,
                140f,
                13,
                Fade(NuclearHot, 0.9f));
        }
    }

    private void DrawUnitStatuses(BattleSimulation sim, UnitState unit, Vector2 center, float barY, float radius, Font font)
    {
        var badges = sim.GetActiveStatusBadges(unit);
        if (badges.Count == 0)
        {
            return;
        }

        // Layer 1: Diegetic body FX for high-impact states (readable without reading icons).
        var t = (float)_animVisualSeconds;
        foreach (var badge in badges)
        {
            switch (badge.Kind)
            {
                case StatusBadgeKind.Stun:
                {
                    // Orbiting golden stun stars above the unit's head.
                    var orbitCenter = new Vector2(center.X, barY - 2f);
                    for (var s = 0; s < 3; s++)
                    {
                        var ang = t * 5.2f + s * MathF.Tau / 3f;
                        var sp = orbitCenter + new Vector2(MathF.Cos(ang) * 11f, MathF.Sin(ang) * 3.6f);
                        DrawCircle(sp, 2.3f, Color.FromHtml("#ffe46b"));
                        DrawCircle(sp, 1.1f, Colors.White);
                    }

                    break;
                }
                case StatusBadgeKind.Burn:
                {
                    for (var f = 0; f < 3; f++)
                    {
                        var phase = (t * 2.6f + f * 0.37f + (unit.InstanceId % 5) * 0.13f) % 1f;
                        var fx = center.X + MathF.Sin(phase * MathF.Tau + f * 2.1f) * (radius * 0.55f);
                        var fy = center.Y + 4f - phase * (radius * 1.4f);
                        DrawCircle(new Vector2(fx, fy), 2.5f * (1f - phase * 0.5f), Fade(Color.FromHtml("#ff8c24"), 0.85f * (1f - phase)));
                    }

                    break;
                }
                case StatusBadgeKind.Poison:
                {
                    for (var p = 0; p < 3; p++)
                    {
                        var phase = (t * 1.9f + p * 0.33f + (unit.InstanceId % 7) * 0.11f) % 1f;
                        var px = center.X + MathF.Cos(phase * MathF.Tau + p * 1.9f) * (radius * 0.50f);
                        var py = center.Y + 6f - phase * (radius * 1.3f);
                        DrawCircle(new Vector2(px, py), 2.2f, Fade(Color.FromHtml("#7cf55c"), 0.78f * (1f - phase)));
                    }

                    break;
                }
                case StatusBadgeKind.Slow:
                {
                    DrawArc(center, radius + 3.5f, 0f, MathF.Tau, 24, Fade(Color.FromHtml("#6ad8ff"), 0.42f), 1.6f, true);
                    break;
                }
                case StatusBadgeKind.ShieldBlue:
                case StatusBadgeKind.ShieldRed:
                {
                    var shieldColor = badge.Kind == StatusBadgeKind.ShieldRed
                        ? Color.FromHtml("#ff6b7a")
                        : Color.FromHtml("#5ec4ff");
                    var pulse = 0.24f + 0.08f * MathF.Sin(t * 4.5f);
                    DrawCircle(center, radius + 5f, Fade(shieldColor, pulse * 0.38f));
                    DrawArc(center, radius + 5f, 0f, MathF.Tau, 28, Fade(shieldColor, 0.72f), 1.8f, true);
                    break;
                }
            }
        }

        // Layer 2: Compact 14x14 pixel icon chips neatly lined above the health bar (zero Chinese boxes).
        var shown = Math.Min(badges.Count, 4);
        const float chipSize = 14f;
        const float gap = 2.5f;
        var totalW = shown * chipSize + (shown - 1) * gap;
        var x = center.X - totalW * 0.5f;
        var y = barY - chipSize - 3f;

        for (var i = 0; i < shown; i++)
        {
            var badge = badges[i];
            var bg = badge.IsPositive ? Color.FromHtml("#0d2a3d") : Color.FromHtml("#36121b");
            var border = badge.IsPositive ? Color.FromHtml("#5eead4") : Color.FromHtml("#ff758f");
            var rect = new Rect2(x, y, chipSize, chipSize);
            DrawRect(rect, Fade(bg, 0.90f));
            DrawRect(rect, Fade(border, 0.88f), false, 1f);

            var tex = PixelArtLibrary.GetUiIconThumb(badge.IconKey, 16);
            if (tex is not null)
            {
                DrawTextureRect(tex, new Rect2(x + 1f, y + 1f, chipSize - 2f, chipSize - 2f), false, Colors.White);
            }

            // Bottom 1.5px remaining-duration bar for timed statuses.
            if (badge.RemainingSeconds > 0.05f && badge.RemainingRatio < 0.99f)
            {
                var fillW = MathF.Max(1.5f, (chipSize - 2f) * badge.RemainingRatio);
                DrawRect(new Rect2(x + 1f, y + chipSize - 2f, fillW, 1.5f), border);
            }

            if (badge.Stacks > 1)
            {
                DrawString(font, new Vector2(x + 5f, y + chipSize - 1f), badge.Stacks.ToString(), HorizontalAlignment.Right, 9f, 12, Colors.White);
            }

            x += chipSize + gap;
        }
    }

    // The old "中央战线 · ..." pill on top of the lane was removed: it sat over
    // the busiest part of the battlefield while TopHud already shows lane dominance.

    private static bool FitsCaption(Font font, string text, int fontSize, float maxTextWidth) =>
        font.GetStringSize(text, HorizontalAlignment.Left, -1f, fontSize).X <= maxTextWidth;

    private static string AiCompactCaption(BattleSimulation sim, PlacementPlot plot, int built, int slotsCount, float maxTextWidth, Font font, out Color color)
    {
        var baseText = $"AI {UiLayout.PlotName(plot)} {built}/{slotsCount}";
        var shortText = $"{UiLayout.PlotName(plot)} {built}/{slotsCount}";
        color = new Color(0.98f, 0.96f, 0.94f);
        if (plot == PlacementPlot.Lower || sim.Outcome != BattleOutcome.Ongoing)
        {
            return FitsCaption(font, baseText, 12, maxTextWidth) ? baseText : shortText;
        }

        var status = sim.GetAiStatus();
        var phase = status.Phase switch
        {
            AiEconomyPhase.Opening => "前期",
            AiEconomyPhase.Growth => "中期",
            AiEconomyPhase.Late => "后期",
            _ => string.Empty,
        };
        string detail;
        if (status.SavingForTechnology)
        {
            detail = sim.Enemy.TechStructure is { IsBusy: true } ? "科技研究中" : "科技研究";
            if (status.WaitingForResources)
            {
                color = InvulnerableText;
            }
        }
        else if (status.NextBuildingId is null)
        {
            detail = "计划完成";
        }
        else
        {
            detail = ZhHans.Simplify(sim.Data.GetBuilding(status.NextBuildingId).Name);
            if (status.WaitingForResources)
            {
                color = InvulnerableText;
            }
        }

        // Pick the richest candidate that fits the outer-margin strip at 12pt so
        // the caption never overflows its compact pill (yellow text marks waiting).
        var phaseText = string.IsNullOrEmpty(phase) ? baseText : $"{baseText} · {phase}";
        var candidates = new[]
        {
            $"{baseText} · {phase} · {detail}",
            $"{baseText}·{phase}·{detail}",
            phaseText,
            baseText,
            shortText,
        };
        foreach (var candidate in candidates)
        {
            if (FitsCaption(font, candidate, 12, maxTextWidth))
            {
                return candidate;
            }
        }

        return shortText;
    }

    private void DrawCastle(BattleSimulation sim, FactionId owner, Font font)
    {
        if (PixelArtLibrary.GetCastleTexture(sim, owner) is { } castleTex)
        {
            var cFront = UiLayout.WorldX(owner == FactionId.Player
                ? BattleGeometry.PlayerCastleFrontX
                : BattleGeometry.EnemyCastleFrontX);
            var k = UiLayout.WorldScaleY;
            var drawSize = 256f * k;
            var cBottom = UiLayout.WorldY(676f);
            var left = UiLayout.IsOverviewCamera
                ? MathF.Round(Math.Clamp(cFront - drawSize * 0.5f, 8f, UiLayout.Width - drawSize - 8f))
                : MathF.Round(cFront - drawSize * 0.5f + (owner == FactionId.Player ? -26f : 26f) * k);
            if (left + drawSize < -32f || left > UiLayout.Width + 32f)
            {
                return;
            }
            // Sprite alpha foot sits at y=236/256 inside the 256px canvas (20px bottom
            // margin), so the visible base is at topY + 236 = cBottom - 20 = 656.
            // Anchor the soft shadow exactly under that contact line (not at 673).
            var spriteTop = cBottom - drawSize;
            var footY = spriteTop + drawSize * (236f / 256f);
            var centerX = left + drawSize * 0.5f;
            var castleHitIdx = owner == FactionId.Player ? 0 : 1;
            var castleAge = ContinuousSimTick(sim) - _castleLastHitVisualTick[castleHitIdx];
            var castleFlash = castleAge >= 0f && castleAge < 4.5f ? 1f - castleAge / 4.5f : 0f;
            var shakeX = castleFlash > 0f ? MathF.Sin((float)_animVisualSeconds * 55f) * 3.5f * castleFlash : 0f;
            var castleMod = castleFlash > 0f
                ? new Color(1f + 0.35f * castleFlash, 1f + 0.12f * castleFlash, 1f + 0.12f * castleFlash, 1f)
                : Colors.White;
            DrawSoftEllipseShadow(new Vector2(centerX, footY - 1f), 116f * k, 20f * k, maxAlpha: 0.46f);
            DrawTextureRect(castleTex, new Rect2(left + shakeX, spriteTop, drawSize, drawSize), false, castleMod);

            // Low-HP ambient smoke & ember pixels (pure procedural, zero new art).
            var hpFrac = sim.GetFaction(owner).CastleHp / Math.Max(1.0, sim.GetFaction(owner).CastleMaxHp);
            if (hpFrac < 0.70)
            {
                var puffs = hpFrac < 0.35 ? 4 : 2;
                var phaseBase = _animVisualSeconds + (owner == FactionId.Player ? 0.0 : 1.7);
                for (var i = 0; i < puffs; i++)
                {
                    var p = (float)((phaseBase * 0.55 + i * (1.0 / puffs)) % 1.0);
                    var px = centerX + ((i - (puffs - 1) * 0.5f) * 28f + MathF.Sin(p * 6f + i) * 6f) * k;
                    var py = spriteTop + (72f - p * 46f) * k;
                    var sz = (6f + p * 8f) * k;
                    var col = i % 2 == 0 || hpFrac >= 0.35
                        ? new Color(0.22f, 0.22f, 0.25f, 0.55f * (1f - p))
                        : new Color(1.0f, 0.45f, 0.15f, 0.85f * (1f - p));
                    DrawRect(new Rect2(MathF.Round(px), MathF.Round(py), sz, sz), col);
                }
            }

            // Show castle invulnerability shield ring & countdown in pixel mode too.
            if (sim.IsCastleInvulnerable(owner))
            {
                var remaining = Math.Max(0.0, sim.Data.Slice.Castle.InvulnerableSeconds - sim.ElapsedSeconds);
                var shieldPulse = 0.55f + 0.25f * MathF.Sin((float)_animVisualSeconds * 5f);
                DrawArc(new Vector2(centerX, spriteTop + drawSize * 0.52f), 118f * k, 0f, Mathf.Tau, 48, Fade(SpawnShieldRing, shieldPulse), 3f, true);
                var shieldPillW = 112f;
                var shieldPillX = Math.Clamp(centerX - shieldPillW * 0.5f, 8f, UiLayout.Width - shieldPillW - 8f);
                var shieldPillY = spriteTop + 18f;
                DrawRect(new Rect2(shieldPillX, shieldPillY, shieldPillW, 24f), new Color(0.05f, 0.12f, 0.18f, 0.88f));
                DrawRect(new Rect2(shieldPillX, shieldPillY, shieldPillW, 24f), Fade(SpawnShieldRing, 0.9f), false, 1.5f);
                DrawString(font, new Vector2(shieldPillX, shieldPillY + 17f), $"无敌 {remaining:0.0}s", HorizontalAlignment.Center, shieldPillW, 14, InvulnerableText);
            }

            var pillW = 108f;
            var pillX = Math.Clamp(centerX - pillW * 0.5f, 8f, UiLayout.Width - pillW - 8f);
            var pillY = spriteTop - 30f;
            var castleAccent = owner == FactionId.Player ? UiPalette.PlayerBlue : UiPalette.EnemyRed;
            DrawRect(new Rect2(pillX, pillY, pillW, 25f), new Color(0.05f, 0.10f, 0.15f, 0.92f));
            DrawRect(new Rect2(pillX, pillY, pillW, 25f), castleAccent, false, 1.5f);
            DrawString(font, new Vector2(pillX, pillY + 18f), owner == FactionId.Player ? "我方主堡" : "敌方主堡", HorizontalAlignment.Center, pillW, 15, UiPalette.BrightText);
            return;
        }

        var isPlayer = owner == FactionId.Player;
        var accent = isPlayer ? UiPalette.PlayerBlue : UiPalette.EnemyRed;
        var fill = isPlayer ? PlayerCastleFill : EnemyCastleFill;
        var front = UiLayout.WorldX(isPlayer
            ? BattleGeometry.PlayerCastleFrontX
            : BattleGeometry.EnemyCastleFrontX);
        const float width = 136f;
        var x = Math.Clamp(isPlayer ? front - width : front, 8f, UiLayout.Width - width - 8f);
        const float top = 382f;
        const float bottom = 676f;
        var cx = x + width / 2f;

        DrawLine(new Vector2(cx, 322f), new Vector2(cx, 356f), accent, 3f);
        DrawRect(new Rect2(cx, 322f, 38f, 22f), accent);

        var crenelWidth = width / 4f - 8f;
        for (var i = 0; i < 4; i++)
        {
            var crenel = new Rect2(x + i * (width / 4f) + 4f, 352f, crenelWidth, 34f);
            DrawRect(crenel, fill);
            DrawRect(crenel, accent, false, 1.5f);
        }

        var wall = new Rect2(x, top, width, bottom - top);
        DrawRect(wall, fill);
        DrawRect(wall, accent, false, 2f);
        DrawRect(new Rect2(x, bottom - 16f, width, 16f), WindowColor);

        DrawCircle(new Vector2(cx, 590f), 29f, GateColor);
        DrawRect(new Rect2(cx - 29f, 590f, 58f, bottom - 590f), GateColor);
        DrawRect(new Rect2(cx - 52f, 462f, 16f, 36f), WindowColor);
        DrawRect(new Rect2(cx + 36f, 462f, 16f, 36f), WindowColor);

        DrawString(TitleFont ?? font, new Vector2(x, 438f), "主堡", HorizontalAlignment.Center, width, 21, accent);
        if (sim.IsCastleInvulnerable(owner))
        {
            var remaining = Math.Max(0.0, sim.Data.Slice.Castle.InvulnerableSeconds - sim.ElapsedSeconds);
            DrawString(
                font,
                new Vector2(x, 514f),
                $"无敌 {remaining:0.0}s",
                HorizontalAlignment.Center,
                width,
                18,
                InvulnerableText);
        }
    }

    private static bool PlotContains(PlacementZoneConfig zone, double x, double y) =>
        x >= zone.X &&
        x <= zone.X + zone.Width &&
        y >= zone.Y &&
        y <= zone.Y + zone.Height;

    private void DrawBuildZones(BattleSimulation sim, Font font)
    {
        foreach (var owner in new[] { FactionId.Player, FactionId.Enemy })
        {
            var slots = sim.GetFaction(owner).Slots;
            var built = slots.Count(slot => slot is not null);
            foreach (var plot in new[] { PlacementPlot.Upper, PlacementPlot.Lower })
            {
                var zone = sim.GetPlacementZone(owner, plot);
                var rect = UiLayout.WorldRect(zone.X, zone.Y, zone.Width, zone.Height);
                var isPlayer = owner == FactionId.Player;
                var activePlot = isPlayer &&
                    Preview is not null &&
                    UiLayout.PlotForPoint(sim, FactionId.Player, Preview.CenterX, Preview.CenterY) == plot;
                var placingPlayerBuilding = isPlayer && PendingPlacementName is not null;
                var border = activePlot
                    ? Preview!.Valid ? UiPalette.PlayerBlue : UiPalette.ErrorText
                    : placingPlayerBuilding
                        ? GuidanceBadge
                        : ZoneBorder;
                var grassMode = PixelArtLibrary.BackgroundTexture is not null;
                var grassZoneFill = isPlayer
                    ? new Color(0.16f, 0.36f, 0.72f, 0.14f)
                    : new Color(0.68f, 0.22f, 0.18f, 0.09f);
                DrawRect(rect, grassMode ? grassZoneFill : (isPlayer ? PlayerZoneFill : EnemyZoneFill));
                var zoneBorderColor = grassMode && !activePlot && !placingPlayerBuilding
                    ? (isPlayer ? new Color(0.62f, 0.80f, 1f, 0.55f) : new Color(1f, 0.74f, 0.66f, 0.42f))
                    : border;
                DrawRect(rect, zoneBorderColor, false, activePlot ? 2.5f : placingPlayerBuilding ? 2.4f : grassMode ? 1.3f : 1.2f);

                if (isPlayer &&
                    !activePlot &&
                    !slots.Any(slot => slot is not null && PlotContains(zone, slot.CenterX, slot.CenterY)))
                {
                    var hintPos = new Vector2(rect.Position.X, rect.Position.Y + rect.Size.Y * 0.5f + 5f);
                    var hintText = $"拖到此处松手 · 或点选建造{UiLayout.PlotName(plot)}";
                    if (grassMode)
                    {
                        DrawStringOutline(font, hintPos, hintText, HorizontalAlignment.Center, rect.Size.X, 15, 5, new Color(0.08f, 0.13f, 0.10f, 0.8f));
                        DrawString(font, hintPos, hintText, HorizontalAlignment.Center, rect.Size.X, 15, new Color(0.94f, 0.98f, 0.92f, 0.92f));
                    }
                    else
                    {
                        DrawString(font, hintPos, hintText, HorizontalAlignment.Center, rect.Size.X, 18, UiPalette.DimText);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Compact zone tags placed OUTSIDE the build-zone rectangles in the free
    /// outer side margins (player tags left of the left border, AI tags right of
    /// the right border) so they never cover buildings, roofs or zone interiors.
    /// Painted after buildings and drawn in a slim 22px semi-transparent pill.
    /// </summary>
    private void DrawBuildZoneCaptions(BattleSimulation sim, Font font)
    {
        foreach (var (pillRect, _, title, textColor, accent) in CollectZoneCaptions(sim, font))
        {
            DrawRect(pillRect, new Color(0.04f, 0.09f, 0.13f, 0.80f));
            DrawRect(pillRect, accent, false, 1.2f);
            DrawRect(new Rect2(pillRect.Position.X, pillRect.Position.Y, 3f, pillRect.Size.Y), accent);
            var captionFontSize = CardHudLayout.FitFontSize(font, title, 12, 12, pillRect.Size.X - 14f);
            DrawString(font, new Vector2(pillRect.Position.X + 5f, pillRect.Position.Y + 15.5f), title, HorizontalAlignment.Center, pillRect.Size.X - 7f, captionFontSize, textColor);
        }
    }

    private List<(Rect2 Rect, Rect2 ZoneRect, string Title, Color TextColor, Color Accent)> CollectZoneCaptions(BattleSimulation sim, Font font)
    {
        var list = new List<(Rect2, Rect2, string, Color, Color)>();
        var zoneList = new List<(FactionId Owner, PlacementPlot Plot, Rect2 ScreenRect)>();
        foreach (var owner in new[] { FactionId.Player, FactionId.Enemy })
        {
            foreach (var plot in new[] { PlacementPlot.Upper, PlacementPlot.Lower })
            {
                var zone = sim.GetPlacementZone(owner, plot);
                zoneList.Add((owner, plot, UiLayout.WorldRect(zone.X, zone.Y, zone.Width, zone.Height)));
            }
        }

        var allBoxes = zoneList
            .Select(z => new BuildingLabelLayout.Box(z.ScreenRect.Position.X, z.ScreenRect.Position.Y, z.ScreenRect.Size.X, z.ScreenRect.Size.Y))
            .ToList();
        var fieldTop = Math.Max(UiLayout.TopHudHeight, 4f);
        var fieldBottom = Math.Max(fieldTop, EffectiveBottomPanelTop);
        var fieldBand = new BuildingLabelLayout.Box(4f, fieldTop, UiLayout.Width - 8f, Math.Max(1f, fieldBottom - fieldTop));
        var occupied = new List<BuildingLabelLayout.Box>();
        foreach (var b in _buildingBadges.Where(b => !b.IsUpgradeTag))
        {
            occupied.Add(new BuildingLabelLayout.Box(b.Rect.Position.X, b.Rect.Position.Y, b.Rect.Size.X, b.Rect.Size.Y));
        }

        for (var zi = 0; zi < zoneList.Count; zi++)
        {
            var (owner, plot, rect) = zoneList[zi];
            var isPlayer = owner == FactionId.Player;
            var placingPlayerBuilding = isPlayer && PendingPlacementName is not null;
            var slots = sim.GetFaction(owner).Slots;
            var built = slots.Count(s => s is not null);
            var slotsCount = slots.Count;
            const int fontSize = 12;
            string title;
            Color textColor;
            if (isPlayer)
            {
                var fullTitle = $"{UiLayout.PlotName(plot)}建造区 {built}/{slotsCount}";
                var shortTitle = $"{UiLayout.PlotName(plot)} {built}/{slotsCount}";
                var gutterW = Math.Max(0f, rect.Position.X - 10f);
                title = FitsCaption(font, fullTitle, fontSize, gutterW - 16f) ? fullTitle : shortTitle;
                textColor = placingPlayerBuilding ? GuidanceBadge : new Color(0.95f, 0.99f, 1f);
            }
            else
            {
                title = AiCompactCaption(sim, plot, built, slotsCount, 260f, font, out var aiColor);
                textColor = aiColor == UiPalette.SoftText ? new Color(0.98f, 0.96f, 0.94f) : aiColor;
            }

            var textW = font.GetStringSize(title, HorizontalAlignment.Left, -1f, fontSize).X;
            var pillW = Math.Max(48f, textW + 16f);
            if (!BuildingLabelLayout.TryPlaceZoneCaption(
                    allBoxes[zi], fieldBand, isPlayer, pillW, allBoxes, zi, occupied, out var box))
            {
                continue;
            }

            var pill = new Rect2(box.X, box.Y, box.Width, box.Height);
            occupied.Add(box);
            var accent = isPlayer
                ? (placingPlayerBuilding ? GuidanceBadge : new Color(0.46f, 0.80f, 1f, 0.92f))
                : new Color(0.95f, 0.55f, 0.48f, 0.88f);
            list.Add((pill, rect, title, textColor, accent));
        }

        return list;
    }

    private void DrawPendingPlacementGuides(BattleSimulation sim, Font font)
    {
        if (PendingPlacementName is null)
        {
            return;
        }

        var label = $"拖到此处松手 / 左键点这里 · 放置“{PendingPlacementName}”";
        const float pillHeight = 38f;
        var pillWidth = Math.Max(460f, label.Length * 21f + 42f);
        var activePlot = Preview is not null
            ? UiLayout.PlotForPoint(sim, FactionId.Player, Preview.CenterX, Preview.CenterY)
            : (PlacementPlot?)null;
        foreach (var plot in new[] { PlacementPlot.Upper, PlacementPlot.Lower })
        {
            if (activePlot == plot)
            {
                continue;
            }

            var zone = sim.GetPlacementZone(FactionId.Player, plot);
            var zoneRect = UiLayout.WorldRect(zone.X, zone.Y, zone.Width, zone.Height);
            var occupied = sim.Player.Slots
                .Where(building => building is not null && PlotContains(zone, building.CenterX, building.CenterY))
                .Select(building => BuildingRect(sim, building!))
                .ToList();

            // Prefer the free band under existing cards; if a card was dragged
            // low, use the band above it; only fall back to an overlay when the
            // player has completely covered the lane with four buildings.
            var pillY = zoneRect.Position.Y + zoneRect.Size.Y * 0.5f - pillHeight * 0.5f;
            if (occupied.Count > 0)
            {
                var lowestBottom = occupied.Max(rect => rect.Position.Y + rect.Size.Y);
                var highestTop = occupied.Min(rect => rect.Position.Y);
                if (lowestBottom + 10f + pillHeight <= zoneRect.Position.Y + zoneRect.Size.Y)
                {
                    pillY = lowestBottom + 10f;
                }
                else if (highestTop - 10f - pillHeight >= zoneRect.Position.Y)
                {
                    pillY = highestTop - 10f - pillHeight;
                }
            }

            var pillX = zoneRect.Position.X + (zoneRect.Size.X - pillWidth) * 0.5f;
            DrawRect(
                new Rect2(pillX, pillY, pillWidth, pillHeight),
                new Color(GuidanceFill.R, GuidanceFill.G, GuidanceFill.B, 0.96f));
            DrawRect(new Rect2(pillX, pillY, pillWidth, pillHeight), GuidanceBadge, false, 2f);
            DrawString(
                font,
                new Vector2(pillX, pillY + 26f),
                label,
                HorizontalAlignment.Center,
                pillWidth,
                21,
                GuidanceBadge);
        }
    }

    private void DrawBuilding(BattleSimulation sim, FactionId owner, int index, Font font)
    {
        var building = sim.GetFaction(owner).Slots[index];
        if (building is null)
        {
            return;
        }

        var rect = BuildingRect(sim, building);
        if (PixelArtLibrary.GetBuildingTexture(building.Definition.Id) is { } buildingTex)
        {
            DrawPixelBuilding(sim, building, rect, buildingTex, font);
            return;
        }

        var isPlayer = owner == FactionId.Player;
        var accent = isPlayer ? UiPalette.PlayerBlue : UiPalette.EnemyRed;
        var definition = building.Definition;
        var isSelected = isPlayer && SelectedSlot == index;
        var isUpgradeSource = isPlayer &&
            UpgradeSourceBuildingId is not null &&
            !building.IsUnderConstruction &&
            building.Definition.Id == sim.Data.GetBuilding(UpgradeSourceBuildingId).PreviousBuildingId;

        DrawRect(rect, isPlayer ? PlayerCardFill : EnemyCardFill);
        DrawRect(rect, accent, false, 1.6f);
        DrawRect(new Rect2(rect.Position.X, rect.Position.Y, rect.Size.X, 3f), accent);
        if (isSelected || isUpgradeSource)
        {
            DrawRect(rect.Grow(3f), InvulnerableText, false, 2.5f);
        }

        if (isUpgradeSource)
        {
            var tagRect = new Rect2(rect.Position.X + rect.Size.X - 138f, rect.Position.Y - 25f, 138f, 22f);
            DrawRect(tagRect, InvulnerableText);
            DrawString(
                font,
                new Vector2(tagRect.Position.X, tagRect.Position.Y + 17f),
                UpgradeDragActive ? "松手升级到这里" : "点这里升级",
                HorizontalAlignment.Center,
                tagRect.Size.X,
                15,
                GuidanceBadgeInk);
        }

        DrawString(
            font,
            new Vector2(rect.Position.X, rect.Position.Y + 23f),
            ZhHans.Simplify(definition.Name),
            HorizontalAlignment.Center,
            rect.Size.X,
            15,
            UiPalette.BrightText);

        if (building.IsUnderConstruction)
        {
            var phase = definition.PreviousBuildingId is null ? "建造中" : "升级中";
            var seconds = building.ConstructionRemainingTicks * SimConstants.SecondsPerTick;
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 45f),
                $"{phase} · 还需 {seconds:0.0}s",
                HorizontalAlignment.Center,
                rect.Size.X,
                12,
                accent);
            DrawProgressBar(
                rect.Position.X + 12f,
                rect.Position.Y + rect.Size.Y - 17f,
                rect.Size.X - 24f,
                8f,
                building.ConstructionFraction,
                accent);
            return;
        }

        if (sim.IsProduction && definition.SpawnUnitId is null)
        {
            var role = definition.Id switch
            {
                "h008" => "守护塔 · 3目标",
                "h010" => $"号角 · {building.Mana:0.0}/10 蓝",
                "h001" => "火炮 · 区域炮击",
                "h05G" => "神殿 · 15%复制",
                "h012" => "财宝箱 · 收入倍率",
                "h06K" => "核弹 · 每5秒发射",
                "h09T" => "发电站 · 光环",
                "h069" => "核电厂 · 强化",
                "h06J" => "蓝盾 · +2甲",
                "h05R" => "红盾 · +4甲",
                "h047" => "冷冻蘑菇 · 冻结对空",
                "h048" => "冰霜发射器 · 冻结建筑",
                "h03L" => "强效冰霜 · 范围冻结",
                "h03O" => "零度冻结 · 冰球",
                "h059" => "神殿 · 15%复活",
                "h00Z" => "魔法城 · 变羊",
                "h005" => "光塔 · 光束",
                _ => "功能建筑 · 不产兵",
            };
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 43f),
                role,
                HorizontalAlignment.Center,
                rect.Size.X,
                12,
                UiPalette.BrightText);
            DrawString(
                font,
                new Vector2(rect.Position.X, rect.Position.Y + 60f),
                $"生命 {building.Hp:0}/{building.MaxHp:0}",
                HorizontalAlignment.Center,
                rect.Size.X,
                12,
                UiPalette.SoftText);
            DrawProgressBar(
                rect.Position.X + 12f,
                rect.Position.Y + rect.Size.Y - 17f,
                rect.Size.X - 24f,
                8f,
                building.HealthFraction,
                UiPalette.Ok);
            return;
        }

        var unit = sim.Data.GetUnit(definition.SpawnUnitId!);
        DrawString(
            font,
            new Vector2(rect.Position.X, rect.Position.Y + 43f),
            ZhHans.Simplify($"→ {unit.Name}"),
            HorizontalAlignment.Center,
            rect.Size.X,
            13,
            UiPalette.BrightText);
        var remaining = Math.Ceiling(building.SpawnRemainingTicks * 10.0 / SimConstants.TicksPerSecond) / 10;
        var spawnLabel = building.IsAutoSpawnEnabled ? "下次出兵" : "已暂停";
        var spawnShort = building.IsAutoSpawnEnabled ? "出兵" : "暂停";
        var populationBlocked = sim.IsProduction &&
            building.IsAutoSpawnEnabled &&
            sim.IsUnitPopulationFull(owner);
        DrawString(
            font,
            new Vector2(rect.Position.X, rect.Position.Y + 60f),
            sim.IsProduction
                ? populationBlocked
                    ? $"血 {building.Hp:0}/{building.MaxHp:0} · 满员暂停"
                    : $"血 {building.Hp:0}/{building.MaxHp:0} · {spawnShort} {remaining:0.0}s"
                : $"{spawnLabel} {remaining:0.0}s",
            HorizontalAlignment.Center,
            rect.Size.X,
            sim.IsProduction ? 12 : 13,
            populationBlocked ? InvulnerableText : UiPalette.SoftText);
        DrawProgressBar(
            rect.Position.X + 12f,
            rect.Position.Y + rect.Size.Y - 17f,
            rect.Size.X - 24f,
            8f,
            building.SpawnFraction,
            accent);
    }

    private void DrawPlacementPreview(BattleSimulation sim, PlacementPreview preview, Font font)
    {
        var placement = sim.Data.Slice.BuildingPlacement;
        var rect = UiLayout.WorldRect(
            preview.CenterX - placement.Width * 0.5,
            preview.CenterY - placement.Height * 0.5,
            placement.Width,
            placement.Height);
        var color = preview.Valid ? new Color(0.45f, 0.88f, 1f) : UiPalette.ErrorText;
        DrawRect(rect, new Color(color.R, color.G, color.B, preview.Valid ? 0.20f : 0.24f));
        DrawRect(rect, color, false, 2.5f);

        // Draw the building's pixel sprite ghost inside the footprint so the
        // player sees exactly what lands where while dragging or hovering.
        var ghostTex = PixelArtLibrary.GetBuildingTexture(preview.BuildingId);
        if (ghostTex is not null)
        {
            var drawSize = 120f * UiLayout.WorldScaleY;
            var cx = rect.Position.X + rect.Size.X * 0.5f;
            var footY = rect.End.Y + 4f;
            var topY = footY - drawSize * PixelArtLibrary.BuildingFootAnchorRatio;
            var tint = preview.Valid
                ? new Color(1f, 1f, 1f, 0.85f)
                : new Color(1f, 0.45f, 0.42f, 0.62f);
            DrawEllipseDisc(new Vector2(cx, footY - 2f), drawSize * 0.34f, 8f * UiLayout.WorldScaleY, new Color(0f, 0f, 0f, 0.28f));
            DrawTextureRect(ghostTex, new Rect2(cx - drawSize * 0.5f, topY, drawSize, drawSize), false, tint);
        }

        var definition = sim.Data.GetBuilding(preview.BuildingId);
        DrawString(
            font,
            new Vector2(rect.Position.X, rect.Position.Y - 4f),
            ZhHans.Simplify(definition.Name),
            HorizontalAlignment.Center,
            rect.Size.X,
            14,
            preview.Valid ? UiPalette.BrightText : UiPalette.ErrorText);
        string label;
        if (preview.Valid)
        {
            label = preview.IsRelocation
                ? "移动到此处 · 松手确认"
                : preview.IsSnapped
                    ? (PlacementDragActive ? "松手直接建造 · 自动吸附最近空位" : $"已自动吸附空位 · 左键购买建造（{UiLayout.PlotName(preview.Plot)}）")
                    : PlacementDragActive
                        ? "松手直接购买建造"
                        : $"放到{UiLayout.PlotName(preview.Plot)} · 左键购买并建造";
        }
        else
        {
            label = $"不可放置 · {preview.Reason}";
        }

        var labelW = Math.Max(rect.Size.X + 40f, font.GetStringSize(label, HorizontalAlignment.Left, -1f, 13).X + 20f);
        var labelRect = new Rect2(rect.Position.X + (rect.Size.X - labelW) * 0.5f, rect.End.Y + 8f, labelW, 24f);
        DrawRect(labelRect, new Color(0.07f, 0.12f, 0.16f, 0.88f));
        DrawString(
            font,
            new Vector2(labelRect.Position.X, labelRect.Position.Y + 17f),
            label,
            HorizontalAlignment.Center,
            labelW,
            13,
            preview.Valid ? color : UiPalette.ErrorText);
    }

    private void DrawScrollPreview(ScrollTargetPreview preview, Font font)
    {
        var center = UiLayout.WorldPoint(preview.CenterX, preview.CenterY);
        var radius = (float)(preview.ItemId switch
        {
            "I005" => BattleSimulation.HealingScrollRadius,
            "I009" => BattleSimulation.RepairRadius,
            _ => BattleSimulation.ExplosiveAttackRadius,
        });
        var radiusX = radius * UiLayout.WorldScaleX;
        var color = preview.Valid ? Color.FromHtml("#72d48a") : UiPalette.ErrorText;
        DrawEllipseDisc(center, radiusX, radius * UiLayout.WorldScaleY, new Color(color.R, color.G, color.B, 0.10f));
        DrawEllipseArc(center, radiusX, radius * UiLayout.WorldScaleY, color, 3f, 96);
        DrawEllipseArc(
            center,
            radiusX - 7f * UiLayout.WorldScaleX,
            (radius - 7f) * UiLayout.WorldScaleY,
            new Color(color.R, color.G, color.B, 0.40f),
            1.5f,
            96);
        DrawLine(center + new Vector2(-18f, 0f), center + new Vector2(18f, 0f), color, 2.5f);
        DrawLine(center + new Vector2(0f, -18f), center + new Vector2(0f, 18f), color, 2.5f);

        var title = preview.ItemId switch
        {
            "I009" => "修理之歌 · 700 范围建筑回复",
            "I005" => "治疗卷轴 · 半径 1000",
            _ => "爆破法杖 · 射程 750 · 护甲半径 500",
        };
        if (preview.ItemId is "I001" or "I002")
        {
            DrawEllipseArc(
                center,
                (float)BattleSimulation.ExplosiveArmorRadius * UiLayout.WorldScaleX,
                (float)BattleSimulation.ExplosiveArmorRadius * UiLayout.WorldScaleY,
                UiPalette.Accent,
                2f,
                96);
        }

        var detail = preview.Hint ?? (preview.Valid
            ? $"友军 {preview.AffectedUnits} 个 · 左键确认（扣治疗卷轴150金）/ 右键取消"
            : preview.AffectedUnits <= 0
                ? "半径1000内无友方存活单位 · 左键不扣费"
                : "金币不足150 · 左键不扣费");
        const float labelWidth = 470f;
        const float labelHeight = 58f;
        var labelX = Math.Clamp(center.X + 26f, 12f, UiLayout.Width - labelWidth - 12f);
        var labelY = Math.Clamp(
            center.Y - 96f,
            UiLayout.TopHudHeight + 10f,
            EffectiveBottomPanelTop - labelHeight - 8f);
        var labelRect = new Rect2(labelX, labelY, labelWidth, labelHeight);
        DrawRect(labelRect, new Color(0.04f, 0.08f, 0.12f, 0.88f));
        DrawRect(labelRect, color, false, 2f);
        DrawString(
            font,
            new Vector2(labelX + 12f, labelY + 23f),
            title,
            HorizontalAlignment.Left,
            labelWidth - 24f,
            15,
            UiPalette.BrightText);
        DrawString(
            font,
            new Vector2(labelX + 12f, labelY + 46f),
            detail,
            HorizontalAlignment.Left,
            labelWidth - 24f,
            14,
            color);
    }

    private readonly record struct BuildingBadgeDraw(Rect2 Rect, Rect2 FootRect, float FootY, string Text, int FontSize, Color Accent, bool IsUpgradeTag);

    private readonly List<BuildingBadgeDraw> _buildingBadges = new();
    private readonly List<BuildingBadgeDraw> _lastDrawnBadges = new();

    public int LastDrawnBadgeCount => _lastDrawnBadges.Count;

    private void DrawBuildingBadges(Font font)
    {
        _lastDrawnBadges.Clear();
        _lastDrawnBadges.AddRange(_buildingBadges);
        foreach (var item in _buildingBadges.Where(item => !item.IsUpgradeTag).Concat(_buildingBadges.Where(item => item.IsUpgradeTag)))
        {
            var rect = item.Rect;
            if (item.IsUpgradeTag)
            {
                DrawRect(rect, new Color(0.98f, 0.82f, 0.36f, 0.97f));
                DrawString(font, new Vector2(rect.Position.X, rect.Position.Y + 15f), item.Text, HorizontalAlignment.Center, rect.Size.X, item.FontSize, Color.FromHtml("#1b2430"));
                continue;
            }

            DrawRect(rect, new Color(0.07f, 0.12f, 0.16f, 0.88f));
            DrawRect(rect, new Color(1f, 1f, 1f, 0.12f), false, 1f);
            DrawRect(new Rect2(rect.Position.X, rect.Position.Y, 3f, rect.Size.Y), item.Accent);
            DrawString(font, new Vector2(rect.Position.X + 3f, rect.Position.Y + rect.Size.Y * 0.5f + item.FontSize * 0.36f), item.Text, HorizontalAlignment.Center, rect.Size.X - 3f, item.FontSize, UiPalette.BrightText);
        }
    }

    /// <summary>
    /// Probe-only check of the last drawn building badges: every badge stays inside
    /// its own footprint, above its HP bar, clear of zone captions, pairwise
    /// non-overlapping, and not straddling the top HUD or bottom panel edge.
    /// </summary>
    public string? VerifyBuildingLabelsForProbe(BattleSimulation sim)
    {
        var font = UiFont ?? GetThemeDefaultFont();
        var captions = CollectZoneCaptions(sim, font);
        var expectedPixelBadges = 0;
        foreach (var owner in new[] { FactionId.Player, FactionId.Enemy })
        {
            var slots = sim.GetFaction(owner).Slots;
            for (var i = 0; i < slots.Count; i++)
            {
                if (owner == FactionId.Player && DraggingSlot == i)
                {
                    continue;
                }

                if (slots[i] is { } building && PixelArtLibrary.GetBuildingTexture(building.Definition.Id) is not null)
                {
                    expectedPixelBadges++;
                }
            }
        }

        var badges = _lastDrawnBadges.Where(item => !item.IsUpgradeTag).ToList();
        if (badges.Count != expectedPixelBadges)
        {
            return $"badge count {badges.Count} != expected pixel building count {expectedPixelBadges}";
        }

        for (var i = 0; i < _lastDrawnBadges.Count; i++)
        {
            var item = _lastDrawnBadges[i];
            var badge = item.Rect;
            if (badge.Position.X < item.FootRect.Position.X - 0.5f || badge.End.X > item.FootRect.End.X + 0.5f ||
                badge.Position.Y < item.FootRect.Position.Y - 0.5f || badge.End.Y > item.FootRect.End.Y + 0.5f)
            {
                return $"badge '{item.Text}' leaves its footprint: badge={badge} foot={item.FootRect}";
            }

            if (badge.End.Y > item.FootY - 4f + 0.01f)
            {
                return $"badge '{item.Text}' overlaps HP bar zone: badgeEnd={badge.End.Y:0.#} footY={item.FootY:0.#}";
            }

            foreach (var caption in captions)
            {
                if (badge.Intersects(caption.Rect))
                {
                    return $"badge '{item.Text}' intersects zone caption '{caption.Title}': {badge} vs {caption.Rect}";
                }
            }

            if (item.FootRect.Position.Y >= UiLayout.TopHudHeight - 0.5f && badge.Position.Y < UiLayout.TopHudHeight)
            {
                return $"badge '{item.Text}' enters top HUD: {badge}";
            }

            if (item.FootRect.End.Y <= EffectiveBottomPanelTop + 0.5f && badge.End.Y > EffectiveBottomPanelTop)
            {
                return $"badge '{item.Text}' crosses bottom panel top {EffectiveBottomPanelTop}: {badge}";
            }
        }

        for (var i = 0; i < badges.Count; i++)
        {
            for (var j = i + 1; j < badges.Count; j++)
            {
                if (badges[i].Rect.Intersects(badges[j].Rect))
                {
                    return $"badges overlap: '{badges[i].Text}' {badges[i].Rect} and '{badges[j].Text}' {badges[j].Rect}";
                }
            }
        }

        foreach (var caption in captions)
        {
            if (caption.Rect.Intersects(caption.ZoneRect))
            {
                return $"zone caption '{caption.Title}' intrudes into build zone: {caption.Rect} vs zone {caption.ZoneRect}";
            }

            if (caption.Rect.Position.Y < UiLayout.TopHudHeight || caption.Rect.End.Y > EffectiveBottomPanelTop)
            {
                return $"zone caption '{caption.Title}' crosses HUD or bottom panel boundary: {caption.Rect}";
            }

            if (caption.Rect.Position.X < 4f || caption.Rect.End.X > UiLayout.Width - 4f)
            {
                return $"zone caption '{caption.Title}' leaves screen bounds: {caption.Rect}";
            }

            var capFontSize = CardHudLayout.FitFontSize(font, caption.Title, 12, 12, caption.Rect.Size.X - 14f);
            if (font.GetStringSize(caption.Title, HorizontalAlignment.Left, -1f, capFontSize).X > caption.Rect.Size.X - 8f)
            {
                return $"zone caption '{caption.Title}' text overflows pill {caption.Rect}";
            }
        }

        return null;
    }

    private void DrawPixelBuilding(BattleSimulation sim, BuildingState building, Rect2 rect, Texture2D tex, Font font)
    {
        var owner = building.Owner;
        var isPlayer = owner == FactionId.Player;
        var accent = isPlayer ? UiPalette.PlayerBlue : UiPalette.EnemyRed;
        var cx = rect.Position.X + rect.Size.X * 0.5f;
        var drawSize = 128f * UiLayout.WorldScaleY;
        var footY = rect.End.Y + 8f;
        var pulseScale = 1f;
        if (!building.IsUnderConstruction && !building.IsDestroyed &&
            _buildingPulseStartTick.TryGetValue(building, out var pulseStart))
        {
            var pulseElapsed = sim.Tick - pulseStart;
            if (pulseElapsed >= 0 && pulseElapsed < 8)
            {
                var p = pulseElapsed / 8f;
                pulseScale = 1f + 0.06f * MathF.Sin(p * MathF.PI);
            }
        }

        var drawW = drawSize * pulseScale;
        var drawH = drawSize * pulseScale;
        var topY = footY - drawH * PixelArtLibrary.BuildingFootAnchorRatio;
        var modulate = building.IsDestroyed
            ? new Color(0.45f, 0.45f, 0.45f, 0.6f)
            : building.IsUnderConstruction
                ? new Color(1f, 1f, 1f, 0.6f)
                : building.IsNorthFrozen
                    ? new Color(0.72f, 0.90f, 1.0f, 1f)
                    : Colors.White;

        var spriteShiftX = 0f;
        if (!building.IsDestroyed && _buildingHitStartVisualTick.TryGetValue(building, out var hitStartTick))
        {
            var hitAge = ContinuousSimTick(sim) - hitStartTick;
            if (hitAge >= 0f && hitAge < 3.5f)
            {
                var strength = 1f - hitAge / 3.5f;
                spriteShiftX = MathF.Sin(hitAge * 5.2f + building.SlotIndex) * 2f * strength * UiLayout.WorldScaleY;
                var warm = strength * 0.55f;
                modulate = new Color(
                    MathF.Min(1.6f, modulate.R + warm * 0.7f),
                    MathF.Min(1.4f, modulate.G + warm * 0.45f),
                    MathF.Min(1.2f, modulate.B + warm * 0.15f),
                    modulate.A);
            }
        }

        DrawSoftEllipseShadow(new Vector2(cx, footY - 2f), drawSize * 0.40f, 11f * UiLayout.WorldScaleY, maxAlpha: 0.38f);
        DrawTextureRect(tex, new Rect2(cx + spriteShiftX - drawW * 0.5f, topY, drawW, drawH), false, modulate);
        if (building.IsNorthFrozen && !building.IsDestroyed)
        {
            var iceRect = new Rect2(cx - drawW * 0.42f, topY + 6f, drawW * 0.84f, drawH - 12f);
            DrawRect(iceRect, new Color(0.42f, 0.80f, 1.0f, 0.22f));
            DrawRect(iceRect, new Color(0.75f, 0.95f, 1.0f, 0.72f), false, 2f);
        }

        var isUpgradeSource = isPlayer &&
            UpgradeSourceBuildingId is not null &&
            !building.IsUnderConstruction &&
            building.Definition.Id == sim.Data.GetBuilding(UpgradeSourceBuildingId).PreviousBuildingId;
        if (isUpgradeSource)
        {
            var glowRect = new Rect2(cx - drawSize * 0.43f, topY + 2f, drawSize * 0.86f, drawSize - 4f);
            DrawRect(glowRect.Grow(2f), new Color(1f, 0.84f, 0.32f, 0.28f), false, 5f);
            DrawRect(glowRect, new Color(1f, 0.85f, 0.38f), false, 2.5f);
        }

        if (SelectedSlot == building.SlotIndex && isPlayer || DraggingSlot == building.SlotIndex)
        {
            DrawRect(new Rect2(cx - drawSize * 0.42f, topY + 4f, drawSize * 0.84f, drawSize - 6f), new Color(0.96f, 0.81f, 0.42f), false, 2.5f);
        }

        // Name badge lives inside the building layer (bottom facade band above HP bars)
        // and is painted in one pass after all building sprites so neighbours, the top
        // HUD and zone captions never cut it. Only queue geometry here.
        var label = ZhHans.Simplify(building.Definition.Name);
        var textW = font.GetStringSize(label, HorizontalAlignment.Left, -1f, 14).X;
        var badgeBox = BuildingLabelLayout.ComputeNameBadge(rect.Position.X, rect.Position.Y, rect.Size.X, rect.Size.Y, textW);
        var pillRect = new Rect2(badgeBox.X, badgeBox.Y, badgeBox.Width, badgeBox.Height);
        var badgeFontSize = CardHudLayout.FitFontSize(font, label, 14, 12, pillRect.Size.X - 12f);
        _buildingBadges.Add(new BuildingBadgeDraw(pillRect, rect, footY, label, badgeFontSize, accent, IsUpgradeTag: false));

        if (isUpgradeSource)
        {
            var tagText = UpgradeDragActive ? "松手升级到这里" : "点这里升级";
            var tagTextW = font.GetStringSize(tagText, HorizontalAlignment.Left, -1f, 14).X;
            var tagBox = BuildingLabelLayout.ComputeUpgradeTag(rect.Position.X, rect.Position.Y, rect.Size.X, rect.Size.Y, tagTextW);
            _buildingBadges.Add(new BuildingBadgeDraw(new Rect2(tagBox.X, tagBox.Y, tagBox.Width, tagBox.Height), rect, footY, tagText, 14, GuidanceBadge, IsUpgradeTag: true));
        }

        var barW = drawSize * 0.78f;
        var barX = cx - barW * 0.5f;
        if (building.IsUnderConstruction)
        {
            DrawProgressBar(barX, footY + 4f, barW, 7f, building.ConstructionFraction, accent);
            return;
        }

        if (building.IsDestroyed)
        {
            return;
        }

        DrawProgressBar(barX, footY + 4f, barW, 6f, building.HealthFraction, UiPalette.Ok);
        if (sim.IsProduction && building.Definition.SpawnUnitId is not null && building.IsAutoSpawnEnabled)
        {
            DrawProgressBar(barX, footY + 12f, barW, 4f, building.SpawnFraction, accent);
        }
    }

    private sealed record UnitGhostSnap(
        long InstanceId,
        string UnitId,
        FactionId Owner,
        double X,
        double Y,
        bool IsFlying,
        bool IsMechanical,
        float Radius,
        bool IsStealthed,
        float SlideDir,
        float Scale,
        float StartAltitudePx,
        long StartTick);

    private sealed record DeathBurstSnap(
        long InstanceId,
        double X,
        double Y,
        bool IsMechanical,
        bool IsFlying,
        float Radius,
        float StartAltitudePx,
        long StartTick);

    private struct FootDustPuff
    {
        public double X;
        public double Y;
        public float OffsetY;
        public float Age;
        public float Lifetime;
        public float Radius;
        public float DriftX;
    }

    private const int DeathBurstLifetimeTicks = 16;
    private const int BuildingCompletionLifetimeTicks = 18;
    private const int GroundScorchLifetimeTicks = 210;
    private const int MaxGroundScorches = 24;
    private const int MaxFootDustPuffs = 72;

    private sealed record GroundScorchSnap(
        double X,
        double Y,
        float RadiusPx,
        long StartTick,
        bool IsSevere);

    private sealed record BuildingCompletionBurst(
        double X,
        double Y,
        long StartTick);

    private BattleSimulation? _animStateSim;
    private long _animClockTick = -1;
    private long _lastDeathScanTick = -1;
    private long _lastScorchAttackFxId;
    private readonly List<(string Text, double StartSeconds)> _alertBanners = new();

    // 87.6 M5: per-resource number tweens (key = owner + resource name).
    private readonly Dictionary<string, (double From, double To, double StartSeconds)> _resourceMotion = new();

    // 87.6 M6: castle health lag bar state per faction.
    private readonly Dictionary<FactionId, (float StartFraction, float LastFraction, double DropSeconds)> _castleLag = new();
    private bool _prevEndgameActive;
    private bool _prevGateWaveActive;
    private int _prevNuclearStock = -1;
    private double _animVisualSeconds;
    private bool _visualClockExternallyDriven;
    private readonly Dictionary<long, (double X, double Y)> _unitLastPos = new();
    private readonly Dictionary<long, (double X, double Y)> _unitPrevTickPos = new();
    private readonly Dictionary<long, (double X, double Y)> _unitCurrTickPos = new();
    private readonly UnitCrowdSolver _crowdSolver = new();
    private readonly Dictionary<long, float> _unitPrevWalkDist = new();
    private readonly Dictionary<long, float> _unitWalkDist = new();
    private readonly Dictionary<long, int> _walkAccum = new();
    private readonly Dictionary<long, bool> _unitFacingLeft = new();
    private readonly Dictionary<long, float> _unitFacingEmaDx = new();
    private readonly Dictionary<long, int> _unitFacingOppositeTicks = new();
    private readonly Dictionary<long, long> _unitFacingLastFlipTick = new();
    private readonly Dictionary<long, bool> _unitMoveLatched = new();
    private readonly Dictionary<long, long> _unitMoveLatchStartTick = new();
    private readonly Dictionary<long, bool> _unitRunClipLatched = new();
    // I82-B2-PART1: real UnitHitFxEvent-driven reaction state (local visual clock pauses during local hitstop).
    private readonly Dictionary<long, float> _unitLocalClockTicks = new();
    private readonly Dictionary<long, float> _unitHitstopRemainingTicks = new();
    private readonly Dictionary<long, float> _unitLastHitLocalStart = new();
    private readonly Dictionary<long, float> _unitLastHitDamageFraction = new();
    private readonly Dictionary<long, HitReactionTier> _unitLastHitTier = new();
    private readonly Dictionary<long, float> _unitLastHitDirSign = new();
    private readonly Dictionary<long, HitElementKind> _unitLastHitElement = new();
    private readonly Dictionary<long, float> _unitLastDotLocalStart = new();
    private readonly Dictionary<long, HitElementKind> _unitLastDotElement = new();
    private readonly Dictionary<long, float> _unitShieldRippleLocalStart = new();
    private readonly Dictionary<long, float> _unitTrailHpFraction = new();
    private readonly Dictionary<long, long> _firstSeenTick = new();
    private readonly Dictionary<long, long> _lastAttackFxTick = new();
    private readonly Dictionary<long, (double ToX, long Tick)> _lastAttackDirById = new();
    private readonly Dictionary<long, long> _lastCastFxTick = new();
    private readonly HashSet<long> _paladinChargePredictingIds = new();
    private readonly Dictionary<long, float> _paladinInterruptLocalStart = new();

    public sealed record ActionSampleTelemetry(
        string? ClipKey,
        int FrameIndex,
        string ActionKindLabel,
        float ScaleX,
        float ScaleY,
        bool UsedActionTexture,
        bool HasRotorOverlay,
        int RotorFrame);

    public bool ActionTelemetryEnabled { get; set; }
    public readonly Dictionary<long, ActionSampleTelemetry> ActionTelemetryByInstance = new();
    public readonly Dictionary<string, int> ActionGhostClipDrawCounts = new(StringComparer.Ordinal);
    public readonly Dictionary<string, HashSet<int>> ActionGhostClipFramesSeen = new(StringComparer.Ordinal);
    public readonly Dictionary<long, (string ClipKey, int FrameIndex, double WorldX, double WorldY, float OffsetX, float OffsetY)> ActionGhostLastPoseByInstance = new();

    private void RecordGhostClipTelemetry(long instanceId, string unitId, string clipKey, int frameIndex, Vector2 ignoredScreenPos)
    {
        if (!ActionTelemetryEnabled)
        {
            return;
        }


        var key = $"{unitId}.{clipKey}";
        ActionGhostClipDrawCounts[key] = ActionGhostClipDrawCounts.GetValueOrDefault(key) + 1;
        if (!ActionGhostClipFramesSeen.TryGetValue(key, out var set))
        {
            set = new HashSet<int>();
            ActionGhostClipFramesSeen[key] = set;
        }
        set.Add(frameIndex);
    }

    private void RecordGhostDrawCenter(long instanceId, string unitId, string clipKey, int frameIndex, Vector2 drawCenterScreen)
    {
        if (!ActionTelemetryEnabled) return;
        var basePos = UiLayout.WorldPoint(LastGhostDrawWorldX, LastGhostDrawWorldY);
        ActionGhostLastPoseByInstance[instanceId] = (clipKey, frameIndex, LastGhostDrawWorldX, LastGhostDrawWorldY, drawCenterScreen.X - basePos.X, drawCenterScreen.Y - basePos.Y);
    }

    private double LastGhostDrawWorldX;
    private double LastGhostDrawWorldY;
    public readonly Dictionary<HitMaterialKind, int> MaterialShardDrawCounts = new();
    public Vector2? LastMaterialShardPosition { get; private set; }
    public readonly Dictionary<HitMaterialKind, Vector2> MaterialShardPositionsThisFrame = new();
    public HitMaterialKind LastMaterialShardMaterial { get; private set; }

    public void ClearMaterialShardStats() => MaterialShardDrawCounts.Clear();
    private readonly Dictionary<long, long> _paladinLastSeenCastTick = new();
    private readonly Dictionary<long, UnitAnimationTiming.AttackMotionStyle> _lastAttackFxStyle = new();
    private readonly Dictionary<long, double> _lastAttackCooldownSec = new();
    private readonly Dictionary<long, AttackFxEvent> _lastAttackEventByUnit = new();
    private readonly Dictionary<long, UnitHitFxEvent> _attackPrimaryHitByFxId = new();
    private readonly Dictionary<long, HitMaterialKind> _attackPrimaryMaterialByFxId = new();
    private readonly Dictionary<long, float> _attackFreezeTicksByAttackFxId = new();
    private readonly Dictionary<long, (Vector2 FromScreen, long Tick)> _attackLaunchScreenByEventId = new();
    private readonly Dictionary<long, Vector2> _liveVisualCenterById = new();
    private readonly Dictionary<long, (Vector2 Center, long DeathTick)> _unitDeathVisualCenter = new();
    private readonly List<UnitHitFxEvent> _pendingUnitHitFx = new();
    private readonly List<BuildingHitFxEvent> _pendingBuildingHitFx = new();
    private readonly List<UnitHitFxEvent> _dueUnitHitBuffer = new();
    private readonly List<BuildingHitFxEvent> _dueBuildingHitBuffer = new();
    private long _lastSeenUnitHitEventId;
    private long _lastSeenBuildingHitEventId;
    private double _prevLocalClockVisualSeconds = -1.0;
    private readonly List<long> _animKeyBuffer = new();
    private readonly List<long> _staleKeyBuffer = new();
    private readonly Dictionary<int, Vector2[]> _ellipsePointBuffers = new();
    private ProjectileSnapshot[] _projectileSnapshots = Array.Empty<ProjectileSnapshot>();
    private readonly Dictionary<long, (double X, double Y)> _projectilePrevPos = new();
    private readonly Dictionary<long, (double X, double Y)> _projectileCurrPos = new();
    private readonly Dictionary<long, float> _unitPrevMoveBlend = new();
    private readonly Dictionary<long, float> _unitMoveBlend = new();
    private readonly Dictionary<long, float> _unitPrevGroundedBlend = new();
    private readonly Dictionary<long, float> _unitGroundedBlend = new();
    private readonly Dictionary<BuildingState, float> _buildingHitStartVisualTick = new();
    private readonly List<BuildingCollapseBurst> _buildingCollapses = new();
    private sealed record BuildingCollapseBurst(double WorldX, double WorldY, float Radius, long StartTick);
    private readonly Dictionary<long, float> _unitVisualAltitudeById = new();
    private readonly Dictionary<long, Vector2> _unitVisualFlightOffsetById = new();
    private readonly Dictionary<long, float> _unitVisualScaleById = new();
    private readonly Dictionary<long, float> _unitInertiaX = new();
    private readonly Dictionary<long, float> _unitTurnFlipScale = new();
    private readonly List<FootDustPuff> _footDustPuffs = new();
    private readonly Dictionary<long, UnitGhostSnap> _aliveSnapshot = new();
    private readonly List<UnitGhostSnap> _deathGhosts = new();
    private readonly List<DeathBurstSnap> _deathBursts = new();
    private readonly List<GroundScorchSnap> _groundScorches = new();
    private readonly List<BuildingCompletionBurst> _buildingCompletionBursts = new();
    private readonly Dictionary<BuildingState, bool> _buildingWasConstructing = new();
    private readonly HashSet<long> _scorchTacticalIds = new();
    private readonly HashSet<long> _scorchNuclearIds = new();
    private readonly float[] _castleLastHitVisualTick = { -100f, -100f };
    private Vector2 _fieldShakeOffset = Vector2.Zero;

    /// <summary>Master switch for trauma camera shake; forced false by Main in capture/smoke/probe modes.</summary>
    public bool CameraShakeEnabled { get; set; } = true;

    private float _cameraTrauma;
    private float _pendingFrameTrauma;
    public Vector2 CurrentCameraShakeOffset { get; private set; }
    private readonly Dictionary<BuildingState, double> _buildingLastSpawnFrac = new();
    private readonly Dictionary<BuildingState, long> _buildingPulseStartTick = new();

    private void ResetUnitAnimationState(BattleSimulation sim)
    {
        _animStateSim = sim;
        _animClockTick = -1;
        _lastDeathScanTick = -1;
        _lastScorchAttackFxId = 0;
        _animVisualSeconds = 0.0;
        _unitLastPos.Clear();
        _unitPrevTickPos.Clear();
        _unitCurrTickPos.Clear();
        _crowdSolver.Reset();
        _unitPrevWalkDist.Clear();
        _unitWalkDist.Clear();
        _walkAccum.Clear();
        _unitFacingLeft.Clear();
        _unitFacingEmaDx.Clear();
        _unitFacingOppositeTicks.Clear();
        _unitFacingLastFlipTick.Clear();
        _unitMoveLatched.Clear();
        _unitMoveLatchStartTick.Clear();
        _unitRunClipLatched.Clear();
        _unitLocalClockTicks.Clear();
        _unitHitstopRemainingTicks.Clear();
        _unitLastHitLocalStart.Clear();
        _unitLastHitDamageFraction.Clear();
        _unitLastHitTier.Clear();
        _unitLastHitDirSign.Clear();
        _unitLastHitElement.Clear();
        _unitLastDotLocalStart.Clear();
        _unitLastDotElement.Clear();
        _unitShieldRippleLocalStart.Clear();
        _unitTrailHpFraction.Clear();
        _firstSeenTick.Clear();
        _lastAttackFxTick.Clear();
        _lastAttackDirById.Clear();
        _lastCastFxTick.Clear();
        _paladinChargePredictingIds.Clear();
        _paladinInterruptLocalStart.Clear();
        _paladinLastSeenCastTick.Clear();
        _lastAttackFxStyle.Clear();
        _lastAttackCooldownSec.Clear();
        _lastAttackEventByUnit.Clear();
        _attackPrimaryHitByFxId.Clear();
        _attackPrimaryMaterialByFxId.Clear();
        _attackFreezeTicksByAttackFxId.Clear();
        _attackLaunchScreenByEventId.Clear();
        _liveVisualCenterById.Clear();
        _unitDeathVisualCenter.Clear();
        _pendingUnitHitFx.Clear();
        _pendingBuildingHitFx.Clear();
        _dueUnitHitBuffer.Clear();
        _dueBuildingHitBuffer.Clear();
        _buildingHitStartVisualTick.Clear();
        _buildingCollapses.Clear();
        _projectileSnapshots = Array.Empty<ProjectileSnapshot>();
        _projectilePrevPos.Clear();
        _projectileCurrPos.Clear();
        _cameraTrauma = 0f;
        _pendingFrameTrauma = 0f;
        CurrentCameraShakeOffset = Vector2.Zero;
        _fieldShakeOffset = Vector2.Zero;
        _prevLocalClockVisualSeconds = _animVisualSeconds;
        SeedHitEventCursors(sim);
        _unitPrevMoveBlend.Clear();
        _unitMoveBlend.Clear();
        _unitPrevGroundedBlend.Clear();
        _unitGroundedBlend.Clear();
        _unitVisualAltitudeById.Clear();
        _unitVisualFlightOffsetById.Clear();
        _unitVisualScaleById.Clear();
        _unitInertiaX.Clear();
        _unitTurnFlipScale.Clear();
        _footDustPuffs.Clear();
        _aliveSnapshot.Clear();
        _deathGhosts.Clear();
        ActionGhostClipDrawCounts.Clear();
        ActionGhostClipFramesSeen.Clear();
        ActionGhostLastPoseByInstance.Clear();
        _deathBursts.Clear();
        _groundScorches.Clear();
        _buildingCompletionBursts.Clear();
        _buildingWasConstructing.Clear();
        _scorchTacticalIds.Clear();
        _scorchNuclearIds.Clear();
        _castleLastHitVisualTick[0] = -100f;
        _castleLastHitVisualTick[1] = -100f;
        _buildingLastSpawnFrac.Clear();
        _buildingPulseStartTick.Clear();
    }

    private void UpdateGroundScorches(BattleSimulation sim)
    {
        foreach (var attack in sim.RecentAttackFx)
        {
            if (attack.EventId <= _lastScorchAttackFxId)
            {
                continue;
            }

            _lastScorchAttackFxId = attack.EventId;
            if (attack.Profile.Kind is AttackFxKind.MortarShell or AttackFxKind.Rocket or AttackFxKind.Fireball)
            {
                var radius = attack.Profile.Kind == AttackFxKind.MortarShell ? 24f : 18f;
                AddGroundScorch(attack.ToX, attack.ToY, radius, sim.Tick, isSevere: false);
            }
        }

        foreach (var strike in sim.TacticalStrikes)
        {
            if (strike.TicksUntilImpact <= 1 && _scorchTacticalIds.Add(strike.StrikeId))
            {
                AddGroundScorch(strike.TargetX, strike.TargetY, 56f, sim.Tick, isSevere: true);
            }
        }

        foreach (var nuke in sim.NuclearStrikes)
        {
            if (nuke.TicksUntilImpact <= 1 && _scorchNuclearIds.Add(nuke.StrikeId))
            {
                AddGroundScorch(nuke.TargetX, nuke.TargetY, 88f, sim.Tick, isSevere: true);
            }
        }

        _groundScorches.RemoveAll(s => sim.Tick - s.StartTick >= GroundScorchLifetimeTicks || sim.Tick - s.StartTick < 0);
        UpdateBuildingCompletionBursts(sim);
    }

    private void UpdateBuildingCompletionBursts(BattleSimulation sim)
    {
        var seen = new HashSet<BuildingState>();
        foreach (var building in sim.Player.Slots)
        {
            if (building is null || building.IsDestroyed)
            {
                continue;
            }

            seen.Add(building);
            var isConstructing = building.IsUnderConstruction;
            if (_buildingWasConstructing.TryGetValue(building, out var wasConstructing) &&
                wasConstructing && !isConstructing)
            {
                _buildingCompletionBursts.Add(new BuildingCompletionBurst(building.CenterX, building.CenterY, sim.Tick));
            }

            _buildingWasConstructing[building] = isConstructing;
        }

        if (_buildingWasConstructing.Count > seen.Count)
        {
            foreach (var key in _buildingWasConstructing.Keys.Where(k => !seen.Contains(k)).ToArray())
            {
                _buildingWasConstructing.Remove(key);
            }
        }

        _buildingCompletionBursts.RemoveAll(b => sim.Tick - b.StartTick >= BuildingCompletionLifetimeTicks || sim.Tick - b.StartTick < 0);
    }

    private void AddGroundScorch(double x, double y, float radiusPx, long tick, bool isSevere)
    {
        if (_groundScorches.Count >= MaxGroundScorches)
        {
            _groundScorches.RemoveAt(0);
        }

        _groundScorches.Add(new GroundScorchSnap(x, y, radiusPx, tick, isSevere));
    }

    /// <summary>Master switch for secondary-motion curves (--secondary-motion=off).</summary>
    public bool SecondaryMotionEnabled { get; set; } = true;

    /// <summary>Advances the visual clock using real frame delta scaled by game speed.</summary>
    public void AdvanceVisualClock(double deltaSeconds)
    {
        _visualClockExternallyDriven = true;
        if (Paused || Simulation is null || Simulation.Outcome != BattleOutcome.Ongoing)
        {
            return;
        }

        var dt = Math.Clamp(deltaSeconds, 0.0, 0.10) * Math.Clamp(GameSpeedMultiplier, 0.25f, 4.0f);
        _animVisualSeconds += dt;
        AdvanceTraumaAndShake(dt);

        var fdt = (float)dt;
        // Relax smooth turn-flip compression and start/stop inertia at 60/144 FPS (reused key buffer, no per-frame alloc).
        if (_unitTurnFlipScale.Count > 0)
        {
            _animKeyBuffer.Clear();
            _animKeyBuffer.AddRange(_unitTurnFlipScale.Keys);
            foreach (var k in _animKeyBuffer)
            {
                var s = _unitTurnFlipScale[k];
                if (s < 0.999f)
                {
                    s = MathF.Min(1f, s + fdt * UnitAnimationTiming.TurnFlipRecoveryPerSecond);
                    _unitTurnFlipScale[k] = s;
                }
            }
        }

        if (_unitInertiaX.Count > 0)
        {
            var decay = MathF.Exp(-fdt * 11f);
            _animKeyBuffer.Clear();
            _animKeyBuffer.AddRange(_unitInertiaX.Keys);
            foreach (var k in _animKeyBuffer)
            {
                var v = _unitInertiaX[k] * decay;
                _unitInertiaX[k] = MathF.Abs(v) < 0.08f ? 0f : v;
            }
        }

        for (var i = _footDustPuffs.Count - 1; i >= 0; i--)
        {
            var puff = _footDustPuffs[i];
            puff.Age += fdt;
            if (puff.Age >= puff.Lifetime)
            {
                _footDustPuffs.RemoveAt(i);
            }
            else
            {
                _footDustPuffs[i] = puff;
            }
        }
    }

    private float ContinuousSimTick(BattleSimulation sim) =>
        FreezePresentationClock ? (float)_frozenPresentationTick : (float)ImpactMaterialLogic.ContinuousTick(sim.Tick, RenderAlpha, Paused);

    public bool FreezePresentationClock { get; private set; }
    private double _frozenPresentationTick;

    public void SetPresentationClockFrozen(bool frozen)
    {
        if (frozen && !FreezePresentationClock && Simulation is { } sim)
        {
            _frozenPresentationTick = ImpactMaterialLogic.ContinuousTick(sim.Tick, RenderAlpha, Paused);
        }

        FreezePresentationClock = frozen;
    }

    /// <summary>Shared continuous presentation clock used by both BattleView and Main impact audio.</summary>
    public double ContinuousPresentationTick =>
        Simulation is { } s
            ? (FreezePresentationClock ? _frozenPresentationTick : ImpactMaterialLogic.ContinuousTick(s.Tick, RenderAlpha, Paused))
            : 0.0;

    private float VisualAltitudeFor(long? instanceId) =>
        instanceId is long id && id > 0 && _unitVisualAltitudeById.TryGetValue(id, out var alt) ? alt : 0f;

    private Vector2 VisualFlightOffsetFor(long? instanceId) =>
        instanceId is long id && id > 0 && _unitVisualFlightOffsetById.TryGetValue(id, out var off) ? off : Vector2.Zero;

    private static float VisualScaleFor(UnitDefinition def)
    {
        var primaryRange = def.Attacks.Count > 0 ? def.Attacks[0].Range : 0.0;
        var visH = PixelArtLibrary.GetUnitContentHeightRatio(def.Id);
        var visW = PixelArtLibrary.GetUnitContentWidthRatio(def.Id);
        return UnitAnimationTiming.ComputeVisualScale(
            def.Id,
            def.IsFlying,
            def.IsMechanical,
            def.IsLegendary,
            def.MaxHp,
            primaryRange,
            visH,
            visW);
    }

    private static UnitAnimationTiming.UnitMotionArchetype MotionArchetypeFor(UnitDefinition def)
    {
        var primaryRange = def.Attacks.Count > 0 ? def.Attacks[0].Range : 0.0;
        return UnitAnimationTiming.ResolveMotionArchetype(
            def.Id,
            def.IsFlying,
            def.IsMechanical,
            def.IsLegendary,
            def.MaxHp,
            def.MoveSpeed,
            primaryRange);
    }

    /// <summary>Returns the interpolated on-screen center for a unit (used by world hover intel).</summary>
    public Vector2 GetRenderedUnitScreenCenter(BattleSimulation sim, UnitState unit)
    {
        var pos = InterpolatedUnitWorldPos(unit);
        var center = UiLayout.WorldPoint(pos.X, pos.Y);
        if (unit.Definition.IsFlying)
        {
            var alt = _unitVisualAltitudeById.TryGetValue(unit.InstanceId, out var cachedAlt)
                ? cachedAlt
                : (sim.IsGrounded(unit) ? 0f : 120f * UiLayout.WorldScaleY);
            center += VisualFlightOffsetFor(unit.InstanceId);
            center.Y -= alt;
        }

        return center;
    }

    private (double X, double Y) InterpolatedUnitWorldPos(UnitState unit)
    {
        var alpha = Paused ? 1.0 : Math.Clamp(RenderAlpha, 0f, 1f);
        if (alpha >= 0.999 ||
            !_unitPrevTickPos.TryGetValue(unit.InstanceId, out var prev) ||
            !_unitCurrTickPos.TryGetValue(unit.InstanceId, out var curr))
        {
            return _crowdSolver.GetVisualWorldPos(unit);
        }

        var dx = curr.X - prev.X;
        var dy = curr.Y - prev.Y;
        if (Math.Abs(dx) + Math.Abs(dy) > 250.0)
        {
            return (unit.X, unit.Y);
        }

        return (prev.X + dx * alpha, prev.Y + dy * alpha);
    }

    private void UpdateUnitAnimationState(BattleSimulation sim)
    {
        if (!ReferenceEquals(sim, _animStateSim) ||
            (_animClockTick >= 0 && (sim.Tick < _animClockTick || sim.Tick < _lastDeathScanTick)))
        {
            ResetUnitAnimationState(sim);
        }

        if (!_visualClockExternallyDriven && !Paused && sim.Outcome == BattleOutcome.Ongoing)
        {
            _animVisualSeconds += 1.0 / 60.0;
            AdvanceTraumaAndShake(1.0 / 60.0);
        }

        UpdateLocalPresentationState(sim);

        if (sim.Tick == _animClockTick)
        {
            return;
        }

        _animClockTick = sim.Tick;

        // Track building spawns for brief elastic pulse.
        foreach (var owner in new[] { FactionId.Player, FactionId.Enemy })
        {
            foreach (var building in sim.GetFaction(owner).Slots)
            {
                if (building is null || building.IsUnderConstruction || building.IsDestroyed ||
                    building.Definition.SpawnUnitId is null || !building.IsAutoSpawnEnabled)
                {
                    continue;
                }

                var frac = building.SpawnFraction;
                if (_buildingLastSpawnFrac.TryGetValue(building, out var prevFrac) &&
                    prevFrac > 0.65 && frac < 0.25)
                {
                    _buildingPulseStartTick[building] = sim.Tick;
                }

                _buildingLastSpawnFrac[building] = frac;
            }
        }

        _lastAttackFxTick.Clear();
        _lastAttackDirById.Clear();
        _lastAttackFxStyle.Clear();
        _lastAttackCooldownSec.Clear();
        _lastAttackEventByUnit.Clear();
        foreach (var fx in sim.RecentAttackFx)
        {
            // Latest launch by event id wins even within the same tick (multishot secondary targets follow primary).
            if (!_lastAttackEventByUnit.TryGetValue(fx.AttackerInstanceId, out var prevEvent) || fx.EventId >= prevEvent.EventId)
            {
                _lastAttackEventByUnit[fx.AttackerInstanceId] = fx;
                _lastAttackFxTick[fx.AttackerInstanceId] = fx.Tick;
                _lastAttackDirById[fx.AttackerInstanceId] = (fx.ToX, fx.Tick);
                _lastAttackFxStyle[fx.AttackerInstanceId] = AttackMotionStyleFor(fx.Profile.Kind);
                _lastAttackCooldownSec[fx.AttackerInstanceId] = fx.EffectiveCooldownSeconds > 0.0
                    ? fx.EffectiveCooldownSeconds
                    : fx.Weapon?.CooldownSeconds ?? 0.0;
            }
        }

        _lastCastFxTick.Clear();
        foreach (var fx in sim.RecentAbilityFx)
        {
            if (!fx.DrivesCastAnimation)
            {
                continue;
            }

            if (!_lastCastFxTick.TryGetValue(fx.SourceInstanceId, out var prev) || fx.Tick > prev)
            {
                _lastCastFxTick[fx.SourceInstanceId] = fx.Tick;
            }
        }

        _crowdSolver.Step(sim.Units);

        var aliveIds = new HashSet<long>();
        foreach (var unit in sim.Units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            var id = unit.InstanceId;
            aliveIds.Add(id);
            if (!_firstSeenTick.ContainsKey(id))
            {
                // Only units appearing under spawn protection get the sky-drop
                // entrance; pre-existing battle units count as already landed.
                _firstSeenTick[id] = unit.IsSpawnProtected ? sim.Tick : -1L;
            }

            var visualPos = _crowdSolver.GetVisualWorldPos(unit);
            var hasPrev = _unitLastPos.TryGetValue(id, out var prevPos);
            if (_unitCurrTickPos.TryGetValue(id, out var prevVisualPos))
            {
                _unitPrevTickPos[id] = prevVisualPos;
            }
            else
            {
                _unitPrevTickPos[id] = visualPos;
            }

            _unitCurrTickPos[id] = visualPos;

            var dx = hasPrev ? unit.X - prevPos.X : 0.0;
            var dy = hasPrev ? unit.Y - prevPos.Y : 0.0;
            var stepDist = Math.Sqrt(dx * dx + dy * dy);
            var moved = hasPrev &&
                stepDist > 1e-2 &&
                !unit.IsSpawnProtected &&
                !unit.IsRooted &&
                unit.StunTicksRemaining <= 0;
            var accum = moved ? _walkAccum.GetValueOrDefault(id) + 1 : 0;
            _walkAccum[id] = accum;
            // Ease the walk blend and grounded blend across ticks and record
            // previous tick values so 60/144 FPS sub-frame interpolation is seamless.
            var prevBlend = _unitMoveBlend.GetValueOrDefault(id);
            _unitPrevMoveBlend[id] = prevBlend;
            _unitMoveBlend[id] = moved ? MathF.Min(1f, prevBlend + 0.30f) : MathF.Max(0f, prevBlend - 0.28f);
            // Subtle start/stop horizontal inertia pulse on state transitions.
            if (SecondaryMotionEnabled && !unit.Definition.IsFlying)
            {
                var moveSign = dx >= 0.0 ? 1f : -1f;
                if (moved && prevBlend < 0.12f)
                {
                    _unitInertiaX[id] = -moveSign * 3.8f; // slight launch drag
                }
                else if (!moved && prevBlend > 0.65f)
                {
                    var facingSign = _unitFacingLeft.GetValueOrDefault(id, unit.Owner != FactionId.Player) ? -1f : 1f;
                    _unitInertiaX[id] = facingSign * 4.5f; // gentle braking forward lean
                }
            }

            var prevGroundBlend = _unitGroundedBlend.GetValueOrDefault(id);
            _unitPrevGroundedBlend[id] = prevGroundBlend;
            var isGrounded = sim.IsGrounded(unit);
            _unitGroundedBlend[id] = isGrounded
                ? MathF.Min(1f, prevGroundBlend + 0.35f)
                : MathF.Max(0f, prevGroundBlend - 0.25f);

            var prevWalkDist = _unitWalkDist.GetValueOrDefault(id);
            _unitPrevWalkDist[id] = prevWalkDist;
            // Keep accumulated stride distance on stop; moveBlend fades the gait out and back to walk_0.
            var walkDist = moved ? prevWalkDist + (float)stepDist : prevWalkDist;
            _unitWalkDist[id] = walkDist;
            // Locomotion hysteresis latches (actionSet only): crowd micro-pauses and small slow debuffs never toggle sprite sets.
            var wasMovingLatched = _unitMoveLatched.GetValueOrDefault(id);
            var latchStartTick = _unitMoveLatchStartTick.TryGetValue(id, out var lsTick) ? lsTick : sim.Tick - 1000L;
            var ticksLatched = (int)Math.Clamp(sim.Tick - latchStartTick, 0L, int.MaxValue);
            var movingLatched = UnitAnimationTiming.ResolveLatchedMoving(wasMovingLatched, ticksLatched, _unitMoveBlend[id]);
            if (!wasMovingLatched && movingLatched)
            {
                _unitMoveLatchStartTick[id] = sim.Tick;
            }
            else if (!movingLatched)
            {
                _unitMoveLatchStartTick.Remove(id);
            }
            _unitMoveLatched[id] = movingLatched;
            _unitRunClipLatched[id] = UnitAnimationTiming.ResolveRunClipLatched(
                _unitRunClipLatched.GetValueOrDefault(id),
                (float)sim.GetCurrentMoveSpeedPerSecond(unit),
                movingLatched);
            var stride = UnitAnimationTiming.ComputeGroundStride((float)unit.Definition.MoveSpeed);

            // Spawn subtle footstep dust puffs on stride landings for cavalry & heavy brutes.
            if (SecondaryMotionEnabled && moved && !unit.Definition.IsFlying && _footDustPuffs.Count < MaxFootDustPuffs)
            {
                var arch = MotionArchetypeFor(unit.Definition);
                if (arch is UnitAnimationTiming.UnitMotionArchetype.CavalryFast or UnitAnimationTiming.UnitMotionArchetype.HeavyBrute)
                {
                    var prevStep = (int)MathF.Floor(prevWalkDist / stride);
                    var currStep = (int)MathF.Floor(walkDist / stride);
                    if (currStep > prevStep)
                    {
                        var dustDir = dx >= 0.0 ? -1f : 1f;
                        _footDustPuffs.Add(new FootDustPuff
                        {
                            X = visualPos.X,
                            Y = visualPos.Y,
                            OffsetY = 12f,
                            Age = 0f,
                            Lifetime = arch == UnitAnimationTiming.UnitMotionArchetype.HeavyBrute ? 0.42f : 0.32f,
                            Radius = arch == UnitAnimationTiming.UnitMotionArchetype.HeavyBrute ? 7.5f : 5.2f,
                            DriftX = dustDir * (arch == UnitAnimationTiming.UnitMotionArchetype.HeavyBrute ? 10f : 15f),
                        });
                    }
                }
            }

            _unitLastPos[id] = (unit.X, unit.Y);

            // Facing with hysteresis: engaged units face their live target (windup commits immediately);
            // disengaged marching units follow EMA-smoothed dx with deadzone + reverse confirmation,
            // never stale attack direction (eliminates post-combat moonwalking and knockback turn jitter).
            var defaultFlip = unit.Owner != FactionId.Player;
            var hadFacing = _unitFacingLeft.TryGetValue(id, out var prevFacingLeft);
            var hasEma = _unitFacingEmaDx.TryGetValue(id, out var prevEmaDx);
            var prevOppTicks = _unitFacingOppositeTicks.GetValueOrDefault(id);
            var lastFlipTick = _unitFacingLastFlipTick.TryGetValue(id, out var lfTick) ? lfTick : sim.Tick - 1000L;
            var ticksSinceFlip = (int)Math.Clamp(sim.Tick - lastFlipTick, 0L, int.MaxValue);
            var nextFacingLeft = UnitAnimationTiming.ResolveUnitFacingLeft(
                defaultFlip,
                hadFacing,
                prevFacingLeft,
                ticksSinceFlip,
                unit.CurrentAttackTargetX.HasValue,
                unit.CurrentAttackTargetX ?? unit.X,
                unit.X,
                unit.AttackCooldownTicksRemaining,
                moved,
                dx,
                prevEmaDx,
                hasEma,
                prevOppTicks,
                out var nextEmaDx,
                out var nextOppTicks);
            _unitFacingEmaDx[id] = nextEmaDx;
            _unitFacingOppositeTicks[id] = nextOppTicks;
            if (!hadFacing || nextFacingLeft != prevFacingLeft)
            {
                _unitFacingLastFlipTick[id] = sim.Tick;
            }

            if (hadFacing && nextFacingLeft != prevFacingLeft && SecondaryMotionEnabled)
            {
                _unitTurnFlipScale[id] = UnitAnimationTiming.TurnFlipInitialScale;
            }

            _unitFacingLeft[id] = nextFacingLeft;

            // White trailing HP bar tracks core HP; hit flashes/knockback/hitstop come only from UnitHitFxEvent.
            var hpFrac = (float)unit.HealthFraction;
            var trail = _unitTrailHpFraction.TryGetValue(id, out var prevTrail) ? prevTrail : hpFrac;
            if (hpFrac >= trail)
            {
                trail = hpFrac;
            }
            else
            {
                trail = Math.Max(hpFrac, trail - 0.045f);
            }

            _unitTrailHpFraction[id] = trail;
        }

        // Turn vanished living units into short-lived death ghosts (presentation
        // layer only; core removes dead units immediately). Units without
        // deathFrames keep the instant-removal behaviour.
        var departed = new List<UnitGhostSnap>();
        foreach (var kv in _aliveSnapshot)
        {
            if (!aliveIds.Contains(kv.Key))
            {
                departed.Add(kv.Value);
            }
        }

        foreach (var snap in departed)
        {
            if (_liveVisualCenterById.TryGetValue(snap.InstanceId, out var lastCenter))
            {
                _unitDeathVisualCenter[snap.InstanceId] = (lastCenter, sim.Tick);
            }
            else
            {
                _unitDeathVisualCenter[snap.InstanceId] = (UiLayout.WorldPoint(snap.X, snap.Y), sim.Tick);
            }

            if (snap.IsStealthed)
            {
                continue;
            }

            if (PixelArtLibrary.HasUnitDeath(snap.UnitId) ||
                PixelArtLibrary.HasUnitActionDeathOrCrash(snap.UnitId) ||
                (snap.IsFlying && snap.StartAltitudePx > 12f))
            {
                _deathGhosts.Add(snap with { StartTick = sim.Tick });
            }
            else
            {
                _deathBursts.Add(new DeathBurstSnap(
                    snap.InstanceId, snap.X, snap.Y, snap.IsMechanical, snap.IsFlying, snap.Radius, snap.StartAltitudePx, sim.Tick));
            }
        }

        _deathGhosts.RemoveAll(g => sim.Tick - g.StartTick >= UnitAnimationTiming.DeathLifetimeTicks || sim.Tick - g.StartTick < 0);
        _deathBursts.RemoveAll(b => sim.Tick - b.StartTick >= DeathBurstLifetimeTicks || sim.Tick - b.StartTick < 0);
        UpdateGroundScorches(sim);
        _aliveSnapshot.Clear();
        foreach (var unit in sim.Units)
        {
            if (unit.IsAlive)
            {
                var (_, r) = BadgeFor(unit.Definition.Id);
                // Corpses slide away from whatever the unit was facing when it died.
                var slideDir = _unitFacingLeft.TryGetValue(unit.InstanceId, out var facingLeft)
                    ? (facingLeft ? 1f : -1f)
                    : (unit.Owner != FactionId.Player ? 1f : -1f);
                var unitScale = _unitVisualScaleById.TryGetValue(unit.InstanceId, out var sc)
                    ? sc
                    : VisualScaleFor(unit.Definition);
                var unitAlt = _unitVisualAltitudeById.TryGetValue(unit.InstanceId, out var alt)
                    ? alt
                    : (unit.Definition.IsFlying && !sim.IsGrounded(unit) ? 60f : 0f);
                _aliveSnapshot[unit.InstanceId] = new UnitGhostSnap(
                    unit.InstanceId, unit.Definition.Id, unit.Owner, unit.X, unit.Y,
                    unit.Definition.IsFlying, unit.Definition.IsMechanical, r, unit.IsStealthed,
                    slideDir, unitScale, unitAlt, sim.Tick);
            }
        }

        _lastDeathScanTick = sim.Tick;
        UpdateProjectileSnapshots(sim);
        CleanupExpiredPresentationCaches(sim, aliveIds);
        RemoveStaleAnimKeys(_unitLastPos, aliveIds);
        RemoveStaleAnimKeys(_unitPrevTickPos, aliveIds);
        RemoveStaleAnimKeys(_unitCurrTickPos, aliveIds);
        RemoveStaleAnimKeys(_unitPrevWalkDist, aliveIds);
        RemoveStaleAnimKeys(_unitWalkDist, aliveIds);
        RemoveStaleAnimKeys(_walkAccum, aliveIds);
        RemoveStaleAnimKeys(_unitFacingLeft, aliveIds);
        RemoveStaleAnimKeys(_unitTrailHpFraction, aliveIds);
        RemoveStaleAnimKeys(_firstSeenTick, aliveIds);
        RemoveStaleAnimKeys(_lastAttackFxStyle, aliveIds);
        RemoveStaleAnimKeys(_unitPrevMoveBlend, aliveIds);
        RemoveStaleAnimKeys(_unitMoveBlend, aliveIds);
        RemoveStaleAnimKeys(_unitPrevGroundedBlend, aliveIds);
        RemoveStaleAnimKeys(_unitGroundedBlend, aliveIds);
        RemoveStaleAnimKeys(_unitVisualAltitudeById, aliveIds);
        RemoveStaleAnimKeys(_unitVisualFlightOffsetById, aliveIds);
        RemoveStaleAnimKeys(_unitVisualScaleById, aliveIds);
        RemoveStaleAnimKeys(_unitInertiaX, aliveIds);
        RemoveStaleAnimKeys(_unitTurnFlipScale, aliveIds);
        RemoveStaleAnimKeys(_unitFacingEmaDx, aliveIds);
        RemoveStaleAnimKeys(_unitFacingOppositeTicks, aliveIds);
        RemoveStaleAnimKeys(_unitFacingLastFlipTick, aliveIds);
        RemoveStaleAnimKeys(_unitMoveLatched, aliveIds);
        RemoveStaleAnimKeys(_unitMoveLatchStartTick, aliveIds);
        RemoveStaleAnimKeys(_unitRunClipLatched, aliveIds);
    }

    private void RemoveStaleAnimKeys<T>(Dictionary<long, T> map, HashSet<long> aliveIds)
    {
        if (map.Count == 0)
        {
            return;
        }

        _staleKeyBuffer.Clear();
        foreach (var key in map.Keys)
        {
            if (!aliveIds.Contains(key))
            {
                _staleKeyBuffer.Add(key);
            }
        }

        foreach (var key in _staleKeyBuffer)
        {
            map.Remove(key);
        }
    }

    private void AdvanceTraumaAndShake(double dtSeconds)
    {
        if (!CameraShakeEnabled || Paused)
        {
            _cameraTrauma = 0f;
            _pendingFrameTrauma = 0f;
            CurrentCameraShakeOffset = Vector2.Zero;
            return;
        }

        _cameraTrauma = UnitAnimationTiming.StepCameraTrauma(_cameraTrauma, dtSeconds, _pendingFrameTrauma, enabled: true);
        _pendingFrameTrauma = 0f;
        UnitAnimationTiming.ComputeCameraShakeOffset(_animVisualSeconds, _cameraTrauma, out var ox, out var oy);
        CurrentCameraShakeOffset = new Vector2(ox, oy);
    }

    private float HalfVisibleWorldWidth() =>
        (float)(UiLayout.Width / (2.0 * Math.Max(0.05, UiLayout.WorldScaleX)));

    private void AddViewportTrauma(double sourceWorldX, float baseAmount)
    {
        if (!CameraShakeEnabled || Paused)
        {
            return;
        }

        _pendingFrameTrauma += UnitAnimationTiming.ComputeViewportShakeContribution(
            sourceWorldX, UiLayout.CameraCenterWorldX, HalfVisibleWorldWidth(), baseAmount);
    }

    private void SeedHitEventCursors(BattleSimulation sim)
    {
        _lastSeenUnitHitEventId = 0;
        _lastSeenBuildingHitEventId = 0;
        foreach (var ev in sim.RecentUnitHitFx)
        {
            _pendingUnitHitFx.Add(ev);
            if (ev.EventId > _lastSeenUnitHitEventId)
            {
                _lastSeenUnitHitEventId = ev.EventId;
            }
        }

        foreach (var ev in sim.RecentBuildingHitFx)
        {
            _pendingBuildingHitFx.Add(ev);
            if (ev.EventId > _lastSeenBuildingHitEventId)
            {
                _lastSeenBuildingHitEventId = ev.EventId;
            }
        }

        // Seed live visual centers for events emitted before the first drawn frame.
        foreach (var unit in sim.Units)
        {
            if (unit.IsAlive)
            {
                _liveVisualCenterById[unit.InstanceId] = GetRenderedUnitScreenCenter(sim, unit);
            }
        }
    }

    private void UpdateLocalPresentationState(BattleSimulation sim)
    {
        var continuousTick = ContinuousSimTick(sim);
        var deltaSec = _prevLocalClockVisualSeconds < 0
            ? 0.0
            : Math.Clamp(_animVisualSeconds - _prevLocalClockVisualSeconds, 0.0, 0.1);
        _prevLocalClockVisualSeconds = _animVisualSeconds;
        var dtTicks = (float)(Paused ? 0.0 : deltaSec * SimConstants.TicksPerSecond);

        // Refresh O(1) interpolated screen-center cache once per frame for FxTarget / impact resolution.
        _liveVisualCenterById.Clear();
        foreach (var unit in sim.Units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            _liveVisualCenterById[unit.InstanceId] = GetRenderedUnitScreenCenter(sim, unit);
            if (!_unitLocalClockTicks.ContainsKey(unit.InstanceId))
            {
                _unitLocalClockTicks[unit.InstanceId] = continuousTick;
            }
        }

        // Advance per-unit local clocks: units inside local hitstop hold their clock still (true freeze).
        if (dtTicks > 0f)
        {
            _animKeyBuffer.Clear();
            _animKeyBuffer.AddRange(_unitLocalClockTicks.Keys);
            foreach (var id in _animKeyBuffer)
            {
                var rem = _unitHitstopRemainingTicks.GetValueOrDefault(id);
                if (rem > 0f)
                {
                    var nextRem = MathF.Max(0f, rem - dtTicks);
                    _unitHitstopRemainingTicks[id] = nextRem;
                }
                else
                {
                    _unitLocalClockTicks[id] += dtTicks;
                }
            }
        }

        // Collect new hit events by monotonic EventId cursor (never misses multi-step frames at 1.5x/2x).
        foreach (var ev in sim.RecentUnitHitFx)
        {
            if (ev.EventId > _lastSeenUnitHitEventId)
            {
                _pendingUnitHitFx.Add(ev);
                _lastSeenUnitHitEventId = ev.EventId;
            }
        }

        ImpactMaterialLogic.DrainDueEvents(_pendingUnitHitFx, _dueUnitHitBuffer, e => e.ImpactTick, ContinuousSimTick(sim));

        foreach (var ev in _dueUnitHitBuffer)
        {
            ApplyUnitHitEvent(sim, ev, continuousTick);
        }

        foreach (var ev in sim.RecentBuildingHitFx)
        {
            if (ev.EventId > _lastSeenBuildingHitEventId)
            {
                _pendingBuildingHitFx.Add(ev);
                _lastSeenBuildingHitEventId = ev.EventId;
            }
        }

        _dueBuildingHitBuffer.Clear();
        for (var i = 0; i < _pendingBuildingHitFx.Count; i++)
        {
            var ev = _pendingBuildingHitFx[i];
            if (ev.ImpactTick <= continuousTick)
            {
                _dueBuildingHitBuffer.Add(ev);
                _pendingBuildingHitFx.RemoveAt(i);
                i--;
            }
        }

        foreach (var ev in _dueBuildingHitBuffer)
        {
            ApplyBuildingHitEvent(sim, ev, continuousTick);
        }

        // Large ability bursts and nuclear impacts add trauma only when within the visible viewport.
        foreach (var fx in sim.RecentAbilityFx)
        {
            var impactAt = fx.Tick + AbilityImpactDelayTicks(fx.Kind);
            if (MathF.Abs(continuousTick - impactAt) < 0.6f && IsExplosionAbilityKind(fx.Kind))
            {
                AddViewportTrauma(fx.ToX, 0.22f);
            }
        }

        foreach (var blast in sim.RecentNuclearBlasts)
        {
            if (MathF.Abs(continuousTick - blast.Tick) < 0.6f)
            {
                AddViewportTrauma(blast.X, 0.50f);
            }
        }

        _buildingCollapses.RemoveAll(c => continuousTick - c.StartTick > 32f || continuousTick - c.StartTick < -1f);
    }

    private static bool IsExplosionAbilityKind(AbilityFxKind kind) => kind is
        AbilityFxKind.Stomp or AbilityFxKind.FrostNova or AbilityFxKind.SunStrike or AbilityFxKind.FallenImpale or
        AbilityFxKind.FallenIncinerate or AbilityFxKind.NagaPyramid or AbilityFxKind.MechGrenadeBlast or
        AbilityFxKind.PulverizeWave or AbilityFxKind.ChaosRoar;

    private static int AbilityImpactDelayTicks(AbilityFxKind kind) => kind switch
    {
        AbilityFxKind.Stomp or AbilityFxKind.PulverizeWave => 3,
        _ => 0,
    };

    private void ApplyUnitHitEvent(BattleSimulation sim, UnitHitFxEvent ev, float continuousTick)
    {
        var id = ev.TargetInstanceId;
        var tier = UnitAnimationTiming.ClassifyHitReaction(ev);
        var dirSign = (float)Math.Sign(ev.TargetX - ev.SourceX);
        if (dirSign == 0f)
        {
            dirSign = id % 2 == 0 ? 1f : -1f;
        }

        if (!_unitLocalClockTicks.TryGetValue(id, out var localNow))
        {
            localNow = continuousTick;
            _unitLocalClockTicks[id] = localNow;
        }

        if (tier is HitReactionTier.Light or HitReactionTier.Medium or HitReactionTier.Heavy)
        {
            // Light grazes do not interrupt an in-progress heavy recoil pose.
            var prevLocalAge = localNow - _unitLastHitLocalStart.GetValueOrDefault(id, -999f);
            var keepHeavy = tier == HitReactionTier.Light &&
                            _unitLastHitTier.GetValueOrDefault(id) == HitReactionTier.Heavy &&
                            prevLocalAge >= 0f && prevLocalAge < 2.5f;
            if (!keepHeavy)
            {
                _unitLastHitLocalStart[id] = localNow;
                _unitLastHitDamageFraction[id] = (float)ev.DamageFraction;
                _unitLastHitTier[id] = tier;
                _unitLastHitDirSign[id] = dirSign;
                _unitLastHitElement[id] = ev.Element;
            }
        }
        else if (tier == HitReactionTier.Dot)
        {
            // DoT uses its own faint elemental glow channel: never overwrites knockback or flashes flesh white.
            _unitLastDotLocalStart[id] = localNow;
            _unitLastDotElement[id] = ev.Element;
        }
        else if (tier == HitReactionTier.Shielded)
        {
            // Shield ripple is drawn as a blue ring on top without touching flesh hit state.
            _unitShieldRippleLocalStart[id] = localNow;
        }

        if (ev.AttackFxEventId > 0 && !_attackPrimaryHitByFxId.ContainsKey(ev.AttackFxEventId))
        {
            _attackPrimaryHitByFxId[ev.AttackFxEventId] = ev;
            _attackPrimaryMaterialByFxId[ev.AttackFxEventId] = ev.TargetMaterial;
        }

        var isUltimateBurst = ev.Category == UnitHitCategory.Spell && ev.DamageFraction >= 0.12f;
        var freeze = UnitAnimationTiming.ComputeHitstopFreezeTicks(tier, (float)ev.DamageFraction, ev.IsBash, isUltimateBurst);
        if (freeze > 0f)
        {
            // Attacker freezes via its own linked attack event (never a global crit-attacker set).
            if (ev.AttackFxEventId > 0)
            {
                _attackFreezeTicksByAttackFxId[ev.AttackFxEventId] =
                    MathF.Max(_attackFreezeTicksByAttackFxId.GetValueOrDefault(ev.AttackFxEventId), freeze);
            }

            // Victim freezes its local visual clock so hit pose and reaction curves hold still together.
            _unitHitstopRemainingTicks[id] = MathF.Max(_unitHitstopRemainingTicks.GetValueOrDefault(id), freeze);
        }

        if (tier == HitReactionTier.Heavy)
        {
            AddViewportTrauma(ev.TargetX, ev.IsBash ? 0.22f : 0.16f);
        }
        else if (tier == HitReactionTier.Medium && ev.Category == UnitHitCategory.Splash)
        {
            AddViewportTrauma(ev.TargetX, 0.08f);
        }
    }

    private void ApplyBuildingHitEvent(BattleSimulation sim, BuildingHitFxEvent ev, float continuousTick)
    {
        if (ev.IsCastle)
        {
            var idx = ev.Owner == FactionId.Player ? 0 : 1;
            _castleLastHitVisualTick[idx] = continuousTick;
            AddViewportTrauma(ev.TargetX, ev.Amount >= 250.0 ? 0.50f : 0.16f);
            return;
        }

        if (ev.SlotIndex >= 0)
        {
            var slots = sim.GetFaction(ev.Owner).Slots;
            if (ev.SlotIndex < slots.Count && slots[ev.SlotIndex] is { } building)
            {
                _buildingHitStartVisualTick[building] = continuousTick;
            }
        }

        if (ev.IsDestroyed)
        {
            AddViewportTrauma(ev.TargetX, 0.22f);
            if (!_buildingCollapses.Any(c => c.StartTick == sim.Tick && Math.Abs(c.WorldX - ev.TargetX) < 1.0))
            {
                _buildingCollapses.Add(new BuildingCollapseBurst(ev.TargetX, ev.TargetY, (float)ev.Radius, sim.Tick));
            }
        }
    }

    private void UpdateProjectileSnapshots(BattleSimulation sim)
    {
        _projectilePrevPos.Clear();
        foreach (var kv in _projectileCurrPos)
        {
            _projectilePrevPos[kv.Key] = kv.Value;
        }

        _projectileCurrPos.Clear();
        var snaps = sim.Projectiles;
        _projectileSnapshots = snaps is ProjectileSnapshot[] arr ? arr : snaps.ToArray();
        foreach (var p in _projectileSnapshots)
        {
            _projectileCurrPos[p.ProjectileId] = (p.X, p.Y);
        }
    }

    private void CleanupExpiredPresentationCaches(BattleSimulation sim, HashSet<long> aliveIds)
    {
        _staleKeyBuffer.Clear();
        foreach (var kv in _attackLaunchScreenByEventId)
        {
            if (sim.Tick - kv.Value.Tick > AttackFxCatalog.MaxEventAgeTicks || sim.Tick - kv.Value.Tick < -2)
            {
                _staleKeyBuffer.Add(kv.Key);
            }
        }

        foreach (var key in _staleKeyBuffer)
        {
            _attackLaunchScreenByEventId.Remove(key);
        }

        _staleKeyBuffer.Clear();
        foreach (var ev in _attackPrimaryHitByFxId.Values)
        {
            if (sim.Tick - ev.Tick > AttackFxCatalog.MaxEventAgeTicks)
            {
                _staleKeyBuffer.Add(ev.AttackFxEventId);
            }
        }

        foreach (var key in _staleKeyBuffer)
        {
            _attackPrimaryHitByFxId.Remove(key);
            _attackPrimaryMaterialByFxId.Remove(key);
            _attackFreezeTicksByAttackFxId.Remove(key);
        }

        _staleKeyBuffer.Clear();
        foreach (var kv in _unitDeathVisualCenter)
        {
            if (sim.Tick - kv.Value.DeathTick > UnitAnimationTiming.DeathLifetimeTicks + 20)
            {
                _staleKeyBuffer.Add(kv.Key);
            }
        }

        foreach (var key in _staleKeyBuffer)
        {
            _unitDeathVisualCenter.Remove(key);
        }

        _staleKeyBuffer.Clear();
        foreach (var key in _attackFreezeTicksByAttackFxId.Keys)
        {
            if (!_attackPrimaryHitByFxId.ContainsKey(key))
            {
                _staleKeyBuffer.Add(key);
            }
        }

        foreach (var key in _staleKeyBuffer)
        {
            _attackFreezeTicksByAttackFxId.Remove(key);
        }
    }

    private static Color ElementGlowColor(HitElementKind element) => element switch
    {
        HitElementKind.Poison => Color.FromHtml("#7ce87c"),
        HitElementKind.Fire => Color.FromHtml("#ff9d5c"),
        HitElementKind.Frost => Color.FromHtml("#8ee8ff"),
        HitElementKind.Arcane => Color.FromHtml("#c79aff"),
        _ => Color.FromHtml("#ffd28a"),
    };

    private static UnitAnimationTiming.AttackMotionStyle DefaultMotionStyleFor(UnitDefinition def)
    {
        var primary = def.Attacks.Count > 0 ? def.Attacks[0] : null;
        if (primary is null || primary.Range <= 150.0)
        {
            return UnitAnimationTiming.AttackMotionStyle.Melee;
        }

        if (primary.Type == AttackType.Siege)
        {
            return UnitAnimationTiming.AttackMotionStyle.Siege;
        }

        return primary.Type == AttackType.Magic
            ? UnitAnimationTiming.AttackMotionStyle.Magic
            : UnitAnimationTiming.AttackMotionStyle.Ranged;
    }

    private static UnitAnimationTiming.AttackMotionStyle AttackMotionStyleFor(AttackFxKind kind) => kind switch
    {
        AttackFxKind.MeleeSlash => UnitAnimationTiming.AttackMotionStyle.Melee,
        AttackFxKind.MortarShell or AttackFxKind.Rocket => UnitAnimationTiming.AttackMotionStyle.Siege,
        AttackFxKind.Fireball or AttackFxKind.FrostBolt or AttackFxKind.ShadowOrb or AttackFxKind.EnergyBeam =>
            UnitAnimationTiming.AttackMotionStyle.Magic,
        _ => UnitAnimationTiming.AttackMotionStyle.Ranged,
    };

    /// <summary>
    /// Draws a unit sprite anchored at its foot point with continuous sub-pixel
    /// translation, squash/stretch, shear, and pivot rotation so 60/144 FPS
    /// motion never jitters against the 25 Hz simulation clock.
    /// </summary>
    private void DrawUnitSpriteWithMotion(
        Texture2D tex,
        float footX,
        float footY,
        float drawSize,
        float anchorY,
        float scaleX,
        float scaleY,
        float shearX,
        float rotationRad,
        Color tint)
    {
        var isIdentity = MathF.Abs(scaleX - 1f) < 1e-4f &&
                         MathF.Abs(scaleY - 1f) < 1e-4f &&
                         MathF.Abs(shearX) < 1e-4f &&
                         MathF.Abs(rotationRad) < 1e-4f;
        if (isIdentity && !SecondaryMotionEnabled)
        {
            DrawTextureRect(
                tex,
                new Rect2(MathF.Round(footX - drawSize * 0.5f), MathF.Round(footY - anchorY * scaleY), drawSize, drawSize * scaleY),
                false,
                tint);
            return;
        }

        if (isIdentity)
        {
            DrawTextureRect(
                tex,
                new Rect2(footX - drawSize * 0.5f, footY - anchorY, drawSize, drawSize),
                false,
                tint);
            return;
        }

        // Local space: origin at the foot anchor, y up is negative.
        // Apply scale+shear first, then rotate around the foot pivot, then translate.
        var scaleShear = new Transform2D(
            new Vector2(scaleX, 0f),
            new Vector2(shearX, scaleY),
            Vector2.Zero);
        var rot = new Transform2D(rotationRad, Vector2.Zero);
        var xform = new Transform2D(0f, new Vector2(footX, footY) + _fieldShakeOffset) * rot * scaleShear;
        DrawSetTransformMatrix(xform);
        DrawTextureRect(tex, new Rect2(-drawSize * 0.5f, -anchorY, drawSize, drawSize), false, tint);
        DrawSetTransformMatrix(_fieldShakeOffset == Vector2.Zero ? Transform2D.Identity : new Transform2D(0f, _fieldShakeOffset));
    }

    private static ActionOffset? ResolveMuzzleForSpec(UnitActionSetSpec spec, bool targetIsAir)
    {
        if (targetIsAir && spec.TryGetClip(ActionClipKeys.AttackAir, out var airClip) && airClip.Muzzle is not null)
        {
            return airClip.Muzzle;
        }

        if (!targetIsAir && spec.TryGetClip(ActionClipKeys.AttackGround, out var groundClip) && groundClip.Muzzle is not null)
        {
            return groundClip.Muzzle;
        }

        if (spec.TryGetClip(ActionClipKeys.AttackStrike, out var strikeSlot) && strikeSlot.Muzzle is not null)
        {
            return strikeSlot.Muzzle;
        }

        if (spec.TryGetClip(ActionClipKeys.Attack, out var atk) && atk.Muzzle is not null)
        {
            return atk.Muzzle;
        }

        foreach (var kv in spec.Clips)
        {
            if (kv.Value.Muzzle is { } m) return m;
        }

        return null;
    }

    private bool ResolveAttackTargetsAir(AttackFxEvent fx)
    {
        if (fx.TargetInstanceId is long tid && VisualAltitudeFor(tid) > 12f)
        {
            return true;
        }

        if (fx.Weapon?.Targets is { } targets)
        {
            var hasAir = false;
            var hasGround = false;
            foreach (var t in targets)
            {
                if (string.Equals(t, "air", StringComparison.OrdinalIgnoreCase)) hasAir = true;
                else if (string.Equals(t, "ground", StringComparison.OrdinalIgnoreCase)) hasGround = true;
            }

            return hasAir && !hasGround;
        }

        return false;
    }

    private bool ResolveLastAttackTargetIsAir(long instanceId) =>
        _lastAttackEventByUnit.TryGetValue(instanceId, out var fx) && ResolveAttackTargetsAir(fx);

    private ActionSamplePoseDecision EvaluateSamplePoseForUnit(
        UnitState unit,
        BattleSimulation sim,
        float continuousTick,
        float alpha,
        float smoothMoveBlend,
        double walkPhase01,
        bool isAirborne,
        float windupT,
        UnitActionSetSpec? spec,
        float smoothDist = 0f,
        float stride = 34f,
        float windupProgress01 = 0f)
    {
        var hasAttackEvent = _lastAttackFxTick.TryGetValue(unit.InstanceId, out var lastAttackTick);
        var hasCastEvent = _lastCastFxTick.TryGetValue(unit.InstanceId, out var lastCastTick);
        var localNow = _unitLocalClockTicks.GetValueOrDefault(unit.InstanceId, continuousTick);
        var localHitAge = localNow - _unitLastHitLocalStart.GetValueOrDefault(unit.InstanceId, float.MinValue);
        var shouldFlinch = _unitLastHitDamageFraction.TryGetValue(unit.InstanceId, out var hitFrac) &&
            UnitAnimationTiming.ShouldFlinch(hitFrac);

        var interruptActive = false;
        var interruptAge = float.MaxValue;
        if (spec is { Template: "paladin_cast" })
        {
            // Track cooldown-tail glow prediction: if it is cancelled by stun / reset before real cast fires,
            // emit brief interrupt scatter (no release afterglow). Real cast event supersedes prediction.
            if (_paladinLastSeenCastTick.TryGetValue(unit.InstanceId, out var prevCast) &&
                hasCastEvent && lastCastTick != prevCast)
            {
                _paladinChargePredictingIds.Remove(unit.InstanceId);
                _paladinInterruptLocalStart.Remove(unit.InstanceId);
            }
            else if (hasCastEvent)
            {
                _paladinLastSeenCastTick[unit.InstanceId] = lastCastTick;
            }

            var cdLeft = unit.AbilityCooldownTicksRemaining - (Paused ? 0f : alpha);
            var chargingNow = cdLeft > 0f && cdLeft <= 10f && unit.StunTicksRemaining <= 0 && !sim.IsSheeped(unit);
            if (chargingNow)
            {
                _paladinChargePredictingIds.Add(unit.InstanceId);
            }
            else if (_paladinChargePredictingIds.Contains(unit.InstanceId))
            {
                _paladinChargePredictingIds.Remove(unit.InstanceId);
                // Real cast starting this frame is not an interruption.
                var realCastNow = hasCastEvent && continuousTick - lastCastTick >= -0.5f && continuousTick - lastCastTick < 3f;
                if (!realCastNow)
                {
                    _paladinInterruptLocalStart[unit.InstanceId] = localNow;
                }
            }

            if (_paladinInterruptLocalStart.TryGetValue(unit.InstanceId, out var intStart))
            {
                interruptAge = localNow - intStart;
                interruptActive = interruptAge >= 0f && interruptAge < 8f;
                if (interruptAge >= 8f)
                {
                    _paladinInterruptLocalStart.Remove(unit.InstanceId);
                }
            }
        }

        var attackCooldown = _lastAttackCooldownSec.TryGetValue(unit.InstanceId, out var actualCd) && actualCd > 0.0
            ? actualCd
            : unit.Definition.Attacks.Count > 0 ? unit.Definition.Attacks[0].CooldownSeconds : 0.0;
        var attackWindow = UnitAnimationTiming.ComputeAdaptiveAttackWindowTicks(attackCooldown, unit.Definition.IsFlying ? 0.45 : 0.55);
        var rawElapsedAttack = hasAttackEvent ? continuousTick - lastAttackTick : float.MaxValue;
        // 86.8.3 (S3): custom actionSet attack phase runs on hitstop-frozen effective time (same ApplyHitstopFreeze
        // curve as legacy frames & body motion), so contact pose holds still during hitstop and resumes without jumping.
        var poseAtkFreeze = 0f;
        if (SecondaryMotionEnabled && hasAttackEvent && _lastAttackEventByUnit.TryGetValue(unit.InstanceId, out var poseAtkEv))
        {
            poseAtkFreeze = _attackFreezeTicksByAttackFxId.GetValueOrDefault(poseAtkEv.EventId);
        }

        var elapsedAttack = hasAttackEvent
            ? UnitAnimationTiming.ApplyHitstopFreeze(
                rawElapsedAttack,
                poseAtkFreeze,
                (float)Math.Clamp(attackWindow, 8, 22) * UnitAnimationTiming.AttackContactFreezeRatio)
            : float.MaxValue;
        var elapsedCast = hasCastEvent ? continuousTick - lastCastTick : float.MaxValue;

        return UnitActionSetPose.EvaluatePose(new ActionSamplePoseInput(
            spec,
            SecondaryMotionEnabled,
            unit.StunTicksRemaining > 0,
            sim.IsSheeped(unit),
            isAirborne,
            hasAttackEvent,
            elapsedAttack,
            attackWindow,
            MathF.Max(0f, unit.AttackCooldownTicksRemaining - (Paused ? 0f : alpha)),
            windupT,
            ResolveLastAttackTargetIsAir(unit.InstanceId),
            hasCastEvent,
            elapsedCast,
            UnitAnimationTiming.CastWindowTicks,
            unit.AbilityCooldownTicksRemaining - (Paused ? 0f : alpha),
            localHitAge,
            _unitLastHitTier.GetValueOrDefault(unit.InstanceId) == HitReactionTier.Heavy,
            shouldFlinch,
            interruptActive,
            interruptAge,
            _unitMoveLatched.TryGetValue(unit.InstanceId, out var movingLatchedNow) ? movingLatchedNow : smoothMoveBlend > UnitAnimationTiming.MoveBlendActiveThreshold,
            walkPhase01,
            continuousTick,
            MoveSpeed: (float)sim.GetCurrentMoveSpeedPerSecond(unit),
            StrideDistancePhase: smoothDist / MathF.Max(1f, stride),
            SpawnWindowActive: TryGetUnitSpawnProgress(unit.InstanceId, continuousTick, out var spawnProgress),
            SpawnProgress01: spawnProgress,
            MediumHit: _unitLastHitTier.GetValueOrDefault(unit.InstanceId) == HitReactionTier.Medium,
            WindupProgress01: windupProgress01,
            HasLegacyCastFrames: PixelArtLibrary.HasUnitCast(unit.Definition.Id),
            HasLegacyAttackFrames: PixelArtLibrary.HasUnitAttack(unit.Definition.Id),
            RunClipOverride: _unitRunClipLatched.TryGetValue(unit.InstanceId, out var runLatchedNow) ? runLatchedNow : null));
    }

    private bool TryGetUnitSpawnProgress(long instanceId, float continuousTick, out float progress01)
    {
        progress01 = 1f;
        if (!_firstSeenTick.TryGetValue(instanceId, out var firstSeen))
        {
            return false;
        }

        var age = continuousTick - firstSeen;
        if (age < 0f || age >= UnitActionSetPose.SpawnWindowTicks)
        {
            return false;
        }

        progress01 = Math.Clamp(age / UnitActionSetPose.SpawnWindowTicks, 0f, 0.999f);
        return true;
    }

    private Texture2D? SelectUnitSpriteFrame(
        UnitState unit,
        long simTick,
        float continuousTick,
        bool flipX,
        int walkIndex,
        float windupT,
        in ActionSamplePoseDecision poseDecision,
        out bool isActionFrame,
        out UnitActionFrameKind actionKind,
        out int actionWindow,
        out bool usedActionTexture)
    {
        isActionFrame = false;
        usedActionTexture = false;
        actionKind = UnitActionFrameKind.None;
        actionWindow = UnitAnimationTiming.AttackWindowTicks;
        if (!PixelArtLibrary.IsLoaded)
        {
            return null;
        }

        var id = unit.Definition.Id;
        var attackCooldownForPose = _lastAttackCooldownSec.TryGetValue(unit.InstanceId, out var cdTail) && cdTail > 0.0
            ? cdTail
            : unit.Definition.Attacks.Count > 0 ? unit.Definition.Attacks[0].CooldownSeconds : 0.0;
        var tailWindow = UnitAnimationTiming.ComputeAdaptiveAttackWindowTicks(attackCooldownForPose, unit.Definition.IsFlying ? 0.45 : 0.55);
        actionWindow = tailWindow;
        var actionSpec = PixelArtLibrary.GetUnitActionSetSpec(id);
        if (actionSpec is not null)
        {
            if (poseDecision.ClipKey is { } poseKey)
            {
                // 86.8.1 / 86.8.2: when pose state machine maps cast/strike onto legacy arrays (units whose
                // actionSet lacks `cast` or `attack` clips), resolve frames from legacy arrays under the same
                // pose clip key so playback and telemetry report the true cast/attack frame indices.
                var poseTex = PixelArtLibrary.GetUnitActionFrame(id, poseKey, poseDecision.FrameIndex, flipX);
                if (poseTex is null && poseKey == ActionClipKeys.Cast && actionSpec.Template != "paladin_cast")
                {
                    poseTex = PixelArtLibrary.GetUnitCastFrame(id, poseDecision.FrameIndex, flipX);
                }
                else if (poseTex is null && poseKey == ActionClipKeys.Attack)
                {
                    poseTex = PixelArtLibrary.GetUnitAttackFrame(id, poseDecision.FrameIndex, flipX);
                }

                if (poseTex is not null)
                {
                    isActionFrame = true;
                    actionKind = poseDecision.ActionKindLabel switch
                    {
                        "Attack" => UnitActionFrameKind.Attack,
                        "Cast" => UnitActionFrameKind.Cast,
                        _ => UnitActionFrameKind.None,
                    };
                    usedActionTexture = true;
                    actionWindow = poseDecision.ActionKindLabel == "Attack" ? 10 : UnitAnimationTiming.AttackWindowTicks;
                    return poseTex;
                }
            }

            // Prevent legacy attack_2 from replaying inside the tail of an action window
            // after the multi-frame strike/recovery segment has already finished (cast tail no longer suppressed).
            var hasAtk = _lastAttackFxTick.TryGetValue(unit.InstanceId, out var lAtk);
            var hasCst = _lastCastFxTick.TryGetValue(unit.InstanceId, out var lCst);
            if (UnitActionSetPose.ShouldSuppressLegacyActionTail(
                    actionSpec, hasAtk, continuousTick - lAtk, tailWindow, hasCst, continuousTick - lCst, UnitAnimationTiming.CastWindowTicks))
            {
                return PixelArtLibrary.GetUnitFrame(id, walkIndex, flipX);
            }
        }
        var hasAttackEvent = _lastAttackFxTick.TryGetValue(unit.InstanceId, out var lastAttackTick);
        var hasCastEvent = _lastCastFxTick.TryGetValue(unit.InstanceId, out var lastCastTick);
        var attackCooldown = _lastAttackCooldownSec.TryGetValue(unit.InstanceId, out var actualCd) && actualCd > 0.0
            ? actualCd
            : unit.Definition.Attacks.Count > 0 ? unit.Definition.Attacks[0].CooldownSeconds : 0.0;
        var attackWindow = UnitAnimationTiming.ComputeAdaptiveAttackWindowTicks(
            attackCooldown,
            unit.Definition.IsFlying ? 0.45 : 0.55);
        actionWindow = attackWindow;

        // Heavy single hits flash the first death frame as a flinch pose, but never
        // override an active windup or attack strike window (body recoil curves still apply).
        var elapsedSinceAttack = hasAttackEvent ? continuousTick - lastAttackTick : float.MaxValue;
        var inAttackWindow = hasAttackEvent && elapsedSinceAttack >= -0.05f && elapsedSinceAttack < attackWindow * 0.45f;
        var localNowForFlinch = _unitLocalClockTicks.GetValueOrDefault(unit.InstanceId, continuousTick);
        var localHitAge = localNowForFlinch - _unitLastHitLocalStart.GetValueOrDefault(unit.InstanceId, float.MinValue);
        if (SecondaryMotionEnabled &&
            !inAttackWindow &&
            windupT <= 0.01f &&
            _unitLastHitTier.GetValueOrDefault(unit.InstanceId) == HitReactionTier.Heavy &&
            localHitAge >= 0f &&
            localHitAge < UnitAnimationTiming.FlinchTicks &&
            _unitLastHitDamageFraction.TryGetValue(unit.InstanceId, out var hitFraction) &&
            UnitAnimationTiming.ShouldFlinch(hitFraction) &&
            PixelArtLibrary.HasUnitDeath(id))
        {
            var flinch = PixelArtLibrary.GetUnitDeathFrame(id, 0, flipX);
            if (flinch is not null)
            {
                isActionFrame = true;
                return flinch;
            }
        }

        var atkFreeze = 0f;
        if (SecondaryMotionEnabled && _lastAttackEventByUnit.TryGetValue(unit.InstanceId, out var freezeSourceFx))
        {
            atkFreeze = _attackFreezeTicksByAttackFxId.GetValueOrDefault(freezeSourceFx.EventId);
        }
        var kind = SecondaryMotionEnabled
            ? UnitAnimationTiming.SelectActionFrameFluid(
                continuousTick,
                PixelArtLibrary.HasUnitCast(id), hasCastEvent, lastCastTick,
                PixelArtLibrary.HasUnitAttack(id), hasAttackEvent, lastAttackTick,
                attackWindow,
                atkFreeze,
                out var frameIndex)
            : UnitAnimationTiming.SelectActionFrameAdaptive(
                simTick,
                PixelArtLibrary.HasUnitCast(id), hasCastEvent, lastCastTick,
                PixelArtLibrary.HasUnitAttack(id), hasAttackEvent, lastAttackTick,
                attackWindow,
                out frameIndex);

        // Ranged / siege / magic attackers hold attack_2 extension at projectile impact for ImpactPoseHoldTicks.
        if (kind == UnitActionFrameKind.Attack &&
            SecondaryMotionEnabled &&
            _lastAttackEventByUnit.TryGetValue(unit.InstanceId, out var holdFx) &&
            AttackMotionStyleFor(holdFx.Profile.Kind) != UnitAnimationTiming.AttackMotionStyle.Melee)
        {
            var impactAt = (float)holdFx.ImpactDelayTicks;
            if (_attackPrimaryHitByFxId.TryGetValue(holdFx.EventId, out var holdHit))
            {
                impactAt = holdHit.ImpactTick - holdFx.Tick;
            }

            var holdAge = continuousTick - holdFx.Tick - impactAt;
            if (holdAge >= 0f && holdAge < UnitAnimationTiming.ImpactPoseHoldTicks)
            {
                var ext = PixelArtLibrary.GetUnitAttackFrame(id, 2, flipX);
                if (ext is not null)
                {
                    isActionFrame = true;
                    actionKind = UnitActionFrameKind.Attack;
                    return ext;
                }
            }
        }

        if (kind == UnitActionFrameKind.Cast)
        {
            var cast = PixelArtLibrary.GetUnitCastFrame(id, frameIndex, flipX);
            if (cast is not null)
            {
                isActionFrame = true;
                actionKind = UnitActionFrameKind.Cast;
                return cast;
            }
        }
        else if (kind == UnitActionFrameKind.Attack)
        {
            var atk = PixelArtLibrary.GetUnitAttackFrame(id, frameIndex, flipX);
            if (atk is not null)
            {
                isActionFrame = true;
                actionKind = UnitActionFrameKind.Attack;
                return atk;
            }
        }

        // Predictive anticipation: coil into attack_0 right before the next strike fires.
        if (SecondaryMotionEnabled && windupT > 0.06f && PixelArtLibrary.HasUnitAttack(id))
        {
            var windupFrame = PixelArtLibrary.GetUnitAttackFrame(id, 0, flipX);
            if (windupFrame is not null)
            {
                isActionFrame = true;
                return windupFrame;
            }
        }

        return PixelArtLibrary.GetUnitFrame(id, walkIndex, flipX);
    }

    private static Vector2 UnitGhostScreenCenter(UnitGhostSnap snap)
    {
        var center = UiLayout.WorldPoint(snap.X, snap.Y);
        center.Y += ((int)(snap.InstanceId % 7) - 3) * 6f * UiLayout.WorldScaleY;
        return center;
    }

    private void DrawDeathGhost(UnitGhostSnap ghost, BattleSimulation sim)
    {
        var elapsedTicks = MathF.Max(0f, ContinuousSimTick(sim) - ghost.StartTick);
        if (!UnitAnimationTiming.TrySelectDeathFrame(elapsedTicks, out var frame, out var alpha))
        {
            return;
        }

        // Inherit the real pre-death facing (SlideDir points away from facing) instead of faction default.
        var flipX = ghost.SlideDir > 0f;
        var hasDedicatedDeath = PixelArtLibrary.HasUnitDeath(ghost.UnitId);
        var actionSpec = PixelArtLibrary.GetUnitActionSetSpec(ghost.UnitId);
        var hasCrashClip = actionSpec is not null && actionSpec.TryGetClip(ActionClipKeys.Crash, out var crashClipCheck) && crashClipCheck.FrameCount > 0;
        var hasDeathClip = actionSpec is not null && actionSpec.TryGetClip(ActionClipKeys.Death, out var deathClipCheck) && deathClipCheck.FrameCount > 0;
        Texture2D? tex;
        var usedDeathClip = false;
        var crashFollowedByDeath = false;
        string? drawnActionClipKey = null;
        var drawnActionFrameIdx = -1;
        if (hasCrashClip && hasDeathClip)
        {
            // 85.1 full air death: crash tumble frames cover the real plummet window, then corpse rests in death pose.
            actionSpec!.TryGetClip(ActionClipKeys.Crash, out var crashClip);
            actionSpec.TryGetClip(ActionClipKeys.Death, out var deathClip);
            if (elapsedTicks < 16f)
            {
                var cIdx = UnitActionSetLogic.SelectProgressFrame(crashClip, Math.Clamp(elapsedTicks / 12f, 0f, 0.9999f));
                tex = PixelArtLibrary.GetUnitActionFrame(ghost.UnitId, ActionClipKeys.Crash, cIdx, flipX);
                drawnActionClipKey = ActionClipKeys.Crash;
                drawnActionFrameIdx = cIdx;
                alpha = 1f;
                if (tex is null)
                {
                    return;
                }
            }
            else
            {
                var tailCount = Math.Min(3, deathClip.FrameCount);
                var tailStart = deathClip.FrameCount - tailCount;
                var restIdx = elapsedTicks < 22f
                    ? tailStart + (int)(Math.Clamp((elapsedTicks - 16f) / 6f, 0f, 0.999f) * tailCount)
                    : deathClip.FrameCount - 1;

                tex = PixelArtLibrary.GetUnitActionFrame(ghost.UnitId, ActionClipKeys.Death, restIdx, flipX);
                drawnActionClipKey = ActionClipKeys.Death;
                drawnActionFrameIdx = restIdx;
                alpha = elapsedTicks < UnitAnimationTiming.DeathAnimTicks + UnitAnimationTiming.DeathHoldTicks
                    ? 1f
                    : Math.Clamp(1f - (elapsedTicks - (UnitAnimationTiming.DeathAnimTicks + UnitAnimationTiming.DeathHoldTicks)) / UnitAnimationTiming.DeathFadeTicks, 0f, 1f);
                if (tex is null)
                {
                    return;
                }

                usedDeathClip = true;
                crashFollowedByDeath = true;
            }
        }
        else if (hasCrashClip)
        {
            // 86.8.4 (h06Q): play crash frames over 16 ticks, hold the wreck pose until tick 34, fade out by tick 52
            // (aligned with standard corpse lifetime 2.08s instead of vanishing at 24 ticks / 0.96s).
            actionSpec!.TryGetClip(ActionClipKeys.Crash, out var crashClip);
            if (!UnitActionSetLogic.TrySelectDeathClipFrame(
                    crashClip,
                    elapsedTicks,
                    16f,
                    UnitAnimationTiming.DeathAnimTicks + UnitAnimationTiming.DeathHoldTicks,
                    UnitAnimationTiming.DeathLifetimeTicks,
                    out var crashOnlyIdx,
                    out var crashOnlyAlpha) ||
                PixelArtLibrary.GetUnitActionFrame(ghost.UnitId, ActionClipKeys.Crash, crashOnlyIdx, flipX) is not { } crashOnlyTex)
            {
                return;
            }

            tex = crashOnlyTex;
            alpha = crashOnlyAlpha;
            drawnActionClipKey = ActionClipKeys.Crash;
            drawnActionFrameIdx = crashOnlyIdx;
        }
        else if (hasDeathClip)
        {
            // 86.8.4: units with a death clip (including flyers without crash clip) play it from tick 0 —
            // never draw legacy frames for 12 ticks and jump to actionSet mid-death.
            actionSpec!.TryGetClip(ActionClipKeys.Death, out var deathClip);
            // Multi-frame S8 death sequence: play all frames over 16 ticks, hold the fallen pose, fade out cleanly.
            if (!UnitActionSetLogic.TrySelectDeathClipFrame(
                    deathClip,
                    elapsedTicks,
                    16f,
                    UnitAnimationTiming.DeathAnimTicks + UnitAnimationTiming.DeathHoldTicks,
                    UnitAnimationTiming.DeathLifetimeTicks,
                    out var deathClipIdx,
                    out var deathClipAlpha) ||
                PixelArtLibrary.GetUnitActionFrame(ghost.UnitId, ActionClipKeys.Death, deathClipIdx, flipX) is not { } deathTex)
            {
                return;
            }

            tex = deathTex;
            alpha = deathClipAlpha;
            usedDeathClip = true;
            drawnActionClipKey = ActionClipKeys.Death;
            drawnActionFrameIdx = deathClipIdx;
        }
        else
        {
            tex = hasDedicatedDeath
                ? PixelArtLibrary.GetUnitDeathFrame(ghost.UnitId, frame, flipX)
                : PixelArtLibrary.GetUnitFrame(ghost.UnitId, 0, flipX);
            if (tex is null)
            {
                return;
            }

            // Procedural crash-dive for flyers lacking dedicated death frames: fade shortly after impact.
            if (!hasDedicatedDeath)
            {
                if (elapsedTicks > 24f)
                {
                    return;
                }

                alpha = elapsedTicks < 14f ? 1f : Math.Clamp(1f - (elapsedTicks - 14f) / 10f, 0f, 1f);
            }
        }

        if (drawnActionClipKey is { } dkPre)
        {
            RecordGhostClipTelemetry(ghost.InstanceId, ghost.UnitId, dkPre, drawnActionFrameIdx, Vector2.Zero);
        }

        var center = UnitGhostScreenCenter(ghost);
        var groundFootY = center.Y + ghost.Radius * 0.72f * UiLayout.WorldScaleY;
        var scale = ghost.Scale > 0.1f ? ghost.Scale : 1f;
        var drawSize = 96f * scale * UiLayout.WorldScaleY;
        var anchorY = drawSize * PixelArtLibrary.FootAnchorRatio;
        var elapsedFloat = elapsedTicks;
        var wasAirborne = ghost.IsFlying && ghost.StartAltitudePx > 4f;

        if (SecondaryMotionEnabled)
        {
            UnitAnimationTiming.ComputeDeathPhysicsFluid(
                elapsedFloat,
                wasAirborne,
                ghost.StartAltitudePx,
                out var slidePx,
                out var yOffsetPx,
                out var rotRad);
            if (usedDeathClip)
            {
                if (!wasAirborne || crashFollowedByDeath)
                {
                    // Ground corpse pose lives in the drawn frames; no procedural hop/tilt on top of it.
                    slidePx *= 0.2f;
                    yOffsetPx = 0f;
                }
            }

            if (usedDeathClip || (hasCrashClip && hasDeathClip))
            {
                rotRad = 0f;
            }
            var footX = center.X + ghost.SlideDir * slidePx;
            var footY = groundFootY + yOffsetPx;
            // Spiral-tumble spin for procedural airborne crash-dives without death frames (crash clip already has tumble drawn in).
            var extraSpin = !hasCrashClip && !hasDedicatedDeath && wasAirborne ? MathF.Min(elapsedFloat, 12f) * 0.24f : 0f;
            var signedRot = ghost.SlideDir * (rotRad + extraSpin);

            // Trailing smoke puffs during high-altitude plummet.
            if (wasAirborne && elapsedFloat < 12f)
            {
                for (var s = 1; s <= 3; s++)
                {
                    var backT = MathF.Max(0f, elapsedFloat - s * 1.4f);
                    UnitAnimationTiming.ComputeDeathPhysicsFluid(backT, true, ghost.StartAltitudePx, out var sx, out var sy, out _);
                    var puffPos = new Vector2(center.X + ghost.SlideDir * sx, groundFootY + sy - 16f);
                    var puffR = (5f + s * 2.2f) * MathF.Min(scale, 1.3f);
                    DrawCircle(puffPos, puffR, new Color(0.18f, 0.17f, 0.20f, 0.28f * (1f - s * 0.22f)));
                }
            }

            if (wasAirborne && elapsedFloat > 10.5f && elapsedFloat < 22f)
            {
                var ringT = Math.Clamp((elapsedFloat - 10.5f) / 11.5f, 0f, 1f);
                var ringR = (14f + 26f * ringT) * MathF.Min(scale, 1.35f);
                DrawEllipseArc(
                    new Vector2(footX, groundFootY - 1f),
                    ringR,
                    ringR * 0.28f,
                    Fade(Color.FromHtml("#d6c2a3"), 0.55f * (1f - ringT)),
                    2f,
                    28);
            }

            var crashTint = !hasCrashClip && !hasDedicatedDeath && wasAirborne
                ? new Color(0.82f, 0.78f, 0.76f, alpha)
                : new Color(1f, 1f, 1f, alpha);
            DrawUnitSpriteWithMotion(tex, footX, footY, drawSize, anchorY, 1f, 1f, 0f, signedRot, crashTint);
            if (drawnActionClipKey is { } dk1)
            {
                LastGhostDrawWorldX = ghost.X; LastGhostDrawWorldY = ghost.Y;
                RecordGhostDrawCenter(ghost.InstanceId, ghost.UnitId, dk1, drawnActionFrameIdx, new Vector2(footX, footY - drawSize * 0.45f));
            }
        }
        else
        {
            var left = MathF.Round(center.X - drawSize * 0.5f);
            var top = MathF.Round(groundFootY - anchorY);
            DrawTextureRect(tex, new Rect2(left, top, drawSize, drawSize), false, new Color(1f, 1f, 1f, alpha));
            if (drawnActionClipKey is { } dk2)
            {
                LastGhostDrawWorldX = ghost.X; LastGhostDrawWorldY = ghost.Y;
                RecordGhostDrawCenter(ghost.InstanceId, ghost.UnitId, dk2, drawnActionFrameIdx, new Vector2(left + drawSize * 0.5f, top + drawSize * 0.5f));
            }
        }
    }

    private void DrawFootDustPuffs()
    {
        if (!SecondaryMotionEnabled || _footDustPuffs.Count == 0)
        {
            return;
        }

        var dustBase = Color.FromHtml("#d9cbb2");
        foreach (var puff in _footDustPuffs)
        {
            var t = Math.Clamp(puff.Age / MathF.Max(0.05f, puff.Lifetime), 0f, 1f);
            var pos = UiLayout.WorldPoint(puff.X, puff.Y);
            var zk = UiLayout.WorldScaleY;
            pos.X += puff.DriftX * t * zk;
            pos.Y += (puff.OffsetY - 8f * t) * zk;
            var r = puff.Radius * (0.75f + 0.85f * t) * zk;
            var a = 0.34f * (1f - t) * (1f - t);
            DrawEllipseDisc(pos, r * 1.25f, r * 0.65f, Fade(dustBase, a), 16);
        }
    }

    private static Rect2 BuildingRect(BattleSimulation sim, BuildingState building)
    {
        var placement = sim.Data.Slice.BuildingPlacement;
        return UiLayout.WorldRect(
            building.CenterX - placement.Width * 0.5,
            building.CenterY - placement.Height * 0.5,
            placement.Width,
            placement.Height);
    }

    private sealed record VisibleUnitRenderItem(
        UnitState Unit,
        Vector2 WorldCenter,
        Vector2 Center,
        string Glyph,
        float Radius,
        float Scale,
        float AltitudePx,
        float WingScaleY,
        float FlightPitchRad,
        bool IsAirborne);

    private void DrawUnits(BattleSimulation sim, Font font)
    {
        UpdateUnitAnimationState(sim);

        var alpha = Paused ? 0f : Math.Clamp(RenderAlpha, 0f, 1f);
        var continuousTick = ContinuousSimTick(sim);

        // Airborne death ghosts stay in the same (above-troops) pass for their whole lifetime (86.8.4 S10 / 05 P1-C.5):
        // never switch layer at tick 14 so corpses do not pop from in front of infantry to behind them.
        var groundGhosts = new List<UnitGhostSnap>();
        var airGhosts = new List<UnitGhostSnap>();
        foreach (var ghost in _deathGhosts)
        {
            if (ghost.IsFlying && ghost.StartAltitudePx > 4f)
            {
                airGhosts.Add(ghost);
            }
            else
            {
                groundGhosts.Add(ghost);
            }
        }

        if (groundGhosts.Count > 0)
        {
            groundGhosts.Sort((l, r) =>
            {
                var byY = UnitGhostScreenCenter(l).Y.CompareTo(UnitGhostScreenCenter(r).Y);
                return byY != 0 ? byY : l.InstanceId.CompareTo(r.InstanceId);
            });
            foreach (var ghost in groundGhosts)
            {
                DrawDeathGhost(ghost, sim);
            }
        }

        DrawFootDustPuffs();

        var groundUnits = new List<VisibleUnitRenderItem>();
        var airborneUnits = new List<VisibleUnitRenderItem>();
        foreach (var unit in sim.Units)
        {
            if (!unit.IsAlive)
            {
                continue;
            }

            var isPlayer = unit.Owner == FactionId.Player;
            if (unit.IsStealthed && !isPlayer)
            {
                // Enemy wind-walk units are untargetable and hidden from the
                // opposing view; the owner still sees their own unit dimmed.
                continue;
            }

            var (glyph, radius) = BadgeFor(unit.Definition.Id);
            var interpPos = InterpolatedUnitWorldPos(unit);
            var worldCenter = UiLayout.WorldPoint(interpPos.X, interpPos.Y);
            var center = worldCenter;

            var scale = VisualScaleFor(unit.Definition);
            _unitVisualScaleById[unit.InstanceId] = scale;

            var prevMoveBlend = _unitPrevMoveBlend.GetValueOrDefault(unit.InstanceId, _unitMoveBlend.GetValueOrDefault(unit.InstanceId));
            var currMoveBlend = _unitMoveBlend.GetValueOrDefault(unit.InstanceId);
            var smoothMoveBlend = prevMoveBlend + (currMoveBlend - prevMoveBlend) * alpha;

            var altitudePx = 0f;
            var wingScaleY = 1f;
            var flightPitchRad = 0f;
            var flightOffset = Vector2.Zero;
            if (unit.Definition.IsFlying)
            {
                var prevGBlend = _unitPrevGroundedBlend.GetValueOrDefault(unit.InstanceId, sim.IsGrounded(unit) ? 1f : 0f);
                var currGBlend = _unitGroundedBlend.GetValueOrDefault(unit.InstanceId, sim.IsGrounded(unit) ? 1f : 0f);
                var smoothGBlend = prevGBlend + (currGBlend - prevGBlend) * alpha;
                altitudePx = UnitAnimationTiming.ComputeFlyingAltitudePx(
                    scale,
                    _animVisualSeconds,
                    unit.InstanceId,
                    smoothGBlend,
                    smoothMoveBlend,
                    out wingScaleY,
                    out _,
                    out flightPitchRad) * UiLayout.WorldScaleY;
                if (SecondaryMotionEnabled)
                {
                    UnitAnimationTiming.ComputeAirborneFlightOffset(
                        _animVisualSeconds,
                        unit.InstanceId,
                        smoothMoveBlend,
                        smoothGBlend,
                        out var offX,
                        out var offY,
                        out var bankRad);
                    flightOffset = new Vector2(offX * UiLayout.WorldScaleY, offY * UiLayout.WorldScaleY);
                    flightPitchRad += bankRad;
                    center += flightOffset;
                }
            }

            _unitVisualAltitudeById[unit.InstanceId] = altitudePx;
            _unitVisualFlightOffsetById[unit.InstanceId] = flightOffset;
            var isAirborne = unit.Definition.IsFlying && altitudePx > 6f;
            var item = new VisibleUnitRenderItem(
                unit, worldCenter, center, glyph, radius, scale, altitudePx, wingScaleY, flightPitchRad, isAirborne);
            if (isAirborne)
            {
                airborneUnits.Add(item);
            }
            else
            {
                groundUnits.Add(item);
            }
        }

        // Painter order inside each layer: lower Y in front, stable by InstanceId.
        static int CompareRenderItem(VisibleUnitRenderItem left, VisibleUnitRenderItem right)
        {
            var byY = left.Center.Y.CompareTo(right.Center.Y);
            return byY != 0 ? byY : left.Unit.InstanceId.CompareTo(right.Unit.InstanceId);
        }

        groundUnits.Sort(CompareRenderItem);
        airborneUnits.Sort(CompareRenderItem);

        // Pass 1: Soft ground shadows of airborne units (strictly under ground troops).
        foreach (var item in airborneUnits)
        {
            DrawAirborneGroundShadow(item);
        }

        // Pass 2: Ground troops (including webbed/grounded flyers).
        foreach (var item in groundUnits)
        {
            DrawSingleUnit(sim, font, item, alpha, continuousTick);
        }

        // Pass 3: Airborne flying units strictly above all ground troops.
        foreach (var item in airborneUnits)
        {
            DrawSingleUnit(sim, font, item, alpha, continuousTick);
        }

        // Pass 4: Crashing airborne death ghosts still descending from altitude.
        if (airGhosts.Count > 0)
        {
            airGhosts.Sort((l, r) =>
            {
                var byY = UnitGhostScreenCenter(l).Y.CompareTo(UnitGhostScreenCenter(r).Y);
                return byY != 0 ? byY : l.InstanceId.CompareTo(r.InstanceId);
            });
            foreach (var ghost in airGhosts)
            {
                DrawDeathGhost(ghost, sim);
            }
        }
    }

    private void DrawAirborneGroundShadow(VisibleUnitRenderItem item)
    {
        var groundFootY = item.Center.Y + item.Radius * UiLayout.WorldScaleY * 0.72f;
        var altScale = Math.Clamp(1f - item.AltitudePx * 0.0034f, 0.44f, 0.78f);
        var shadowRx = 16.5f * item.Scale * altScale * UiLayout.WorldScaleY;
        var shadowRy = 4.0f * MathF.Min(item.Scale, 1.35f) * altScale * UiLayout.WorldScaleY;
        // Offset shadow slightly down-right along global sunlight direction so the
        // flyer visually detaches from the ground lane instead of feeling pinned.
        var sunShiftX = Math.Clamp(item.AltitudePx * 0.16f, 8f, 26f);
        var sunShiftY = Math.Clamp(item.AltitudePx * 0.04f, 2f, 6f);
        var groundPos = new Vector2(item.Center.X + sunShiftX, groundFootY - 1f + sunShiftY);
        var shadowAlpha = Math.Clamp(0.16f - item.AltitudePx * 0.00035f, 0.085f, 0.14f);
        DrawSoftEllipseShadow(groundPos, shadowRx, shadowRy, maxAlpha: shadowAlpha, layers: 5);
    }

    private void DrawSingleUnit(
        BattleSimulation sim,
        Font font,
        VisibleUnitRenderItem item,
        float alpha,
        float continuousTick)
    {
        var unit = item.Unit;
        var worldCenter = item.WorldCenter;
        var center = item.Center;
        var glyph = item.Glyph;
        var radius = item.Radius * UiLayout.WorldScaleY;
        var scale = item.Scale;
        var isAirborne = item.IsAirborne;

        var isPlayer = unit.Owner == FactionId.Player;
        var fill = isPlayer ? PlayerUnitFill : EnemyUnitFill;
        var rim = isPlayer ? PlayerUnitRim : EnemyUnitRim;
        if (unit.IsStealthed)
        {
            fill = new Color(fill.R, fill.G, fill.B, fill.A * 0.45f);
            rim = new Color(rim.R, rim.G, rim.B, rim.A * 0.55f);
        }

        DrawAuraPlaceholders(unit, worldCenter, radius);
        var flipSprite = _unitFacingLeft.TryGetValue(unit.InstanceId, out var fl) ? fl : !isPlayer;
        var prevMoveBlend = _unitPrevMoveBlend.GetValueOrDefault(unit.InstanceId, _unitMoveBlend.GetValueOrDefault(unit.InstanceId));
        var currMoveBlend = _unitMoveBlend.GetValueOrDefault(unit.InstanceId);
        var smoothMoveBlend = prevMoveBlend + (currMoveBlend - prevMoveBlend) * alpha;
        var stride = UnitAnimationTiming.ComputeGroundStride((float)unit.Definition.MoveSpeed);
        var prevDist = _unitPrevWalkDist.GetValueOrDefault(unit.InstanceId);
        var currDist = _unitWalkDist.GetValueOrDefault(unit.InstanceId);
        var smoothDist = currDist >= prevDist ? prevDist + (currDist - prevDist) * alpha : currDist;
        var walkFrameCount = PixelArtLibrary.GetUnitWalkFrameCount(unit.Definition.Id);

        // Leg frames (ground stride from smoothDist, flying wingbeat from wall-clock visual seconds)
        // are computed live per render frame so 60/144 FPS never quantises to 25 Hz ticks.
        var walkIndex = isAirborne || (unit.Definition.IsFlying && !sim.IsGrounded(unit))
            ? UnitAnimationTiming.ComputeFlyingWingFrameIndex(_animVisualSeconds, unit.InstanceId, smoothMoveBlend, walkFrameCount)
            : UnitAnimationTiming.ComputeGroundWalkFrame(smoothDist, stride, walkFrameCount, smoothMoveBlend);

        // Predictive anticipation windup on current engaged state (no historical attack gate).
        // 86.8.3: windupProgress01 (pure time phase) drives actionSet windup frame index; windupT drives body blend.
        var windupProgress01 = 0f;
        var windupT = SecondaryMotionEnabled
            ? UnitAnimationTiming.ComputeWindupBlend(
                unit.AttackCooldownTicksRemaining,
                alpha,
                unit.StunTicksRemaining,
                sim.IsSheeped(unit),
                unit.IsSpawnProtected,
                smoothMoveBlend,
                unit.CurrentAttackTargetX.HasValue,
                out windupProgress01)
            : 0f;

        var actionSpec = PixelArtLibrary.GetUnitActionSetSpec(unit.Definition.Id);
        var moveCycleFrames = actionSpec is not null && actionSpec.TryGetClip(ActionClipKeys.Move, out var moveClip) && moveClip.FrameCount > 0
            ? (float)moveClip.FrameCount
            : MathF.Max(1f, walkFrameCount);
        var poseDecision = sim.IsSheeped(unit)
            ? new ActionSamplePoseDecision(null, 0, "None", false, false, null)
            : EvaluateSamplePoseForUnit(unit, sim, continuousTick, alpha, smoothMoveBlend, smoothDist / MathF.Max(1f, stride * moveCycleFrames), isAirborne, windupT, actionSpec, smoothDist, stride, windupProgress01);
        var unitTex = SelectUnitSpriteFrame(unit, sim.Tick, continuousTick, flipSprite, walkIndex, windupT, in poseDecision, out var isActionFrame, out var actionKind, out var actionWindow, out var usedActionTexture);
        var isSheepedNow = sim.IsSheeped(unit);
        var spriteMode = unitTex is not null && !isSheepedNow;
        var groundFootY = center.Y + radius * 0.72f;
        var spriteFootY = groundFootY - item.AltitudePx;
        var visualCenter = new Vector2(center.X, center.Y - item.AltitudePx);
        Texture2D? sheepBodyTex = isSheepedNow
            ? PixelArtLibrary.GetUiIconThumb(UiIconSemantics.IconKeyFor("skill_sheep"), SheepBodySizePx)
            : null;

        if (!spriteMode)
        {
            if (sheepBodyTex is not null)
            {
                // 变羊：画 API 生成的羊图标（预缩到 64x64 缓存），站在地面阴影与队伍环上。
                var sheepDrawSize = MathF.Max(28f, SheepBodySizePx * UiLayout.WorldScaleY);
                var sheepUnitScale = sheepDrawSize / SheepBodySizePx;
                DrawEllipseDisc(new Vector2(center.X, groundFootY - 1f), 23f * sheepUnitScale, 7.5f * sheepUnitScale, new Color(0f, 0f, 0f, 0.30f));
                var sheepRingColor = isPlayer ? Fade(UiPalette.PlayerBlue, 0.65f) : Fade(UiPalette.EnemyRed, 0.65f);
                DrawEllipseArc(new Vector2(center.X, groundFootY - 1f), 25f * sheepUnitScale, 8.5f * sheepUnitScale, sheepRingColor, 1.8f, 28);
                var sheepLeft = MathF.Round(center.X - sheepDrawSize * 0.5f);
                var sheepTop = MathF.Round(groundFootY - sheepDrawSize + 4f * sheepUnitScale);
                DrawTextureRect(
                    sheepBodyTex,
                    new Rect2(sheepLeft, sheepTop, sheepDrawSize, sheepDrawSize),
                    false,
                    new Color(1f, 1f, 1f, unit.IsStealthed ? 0.45f : 1f));
                visualCenter = new Vector2(center.X, sheepTop + sheepDrawSize * 0.5f);
            }
            else
            {
                DrawCircle(visualCenter + new Vector2(0, 3f), radius + 1.5f, Shadow);
                DrawCircle(visualCenter, radius + 2f, rim);
                DrawCircle(visualCenter, radius, fill);
            }
        }

        if (unit.IsStealthed)
        {
            DrawArc(visualCenter, radius * scale + 5f, 0f, Mathf.Tau, 40, StealthRing, 1.5f, true);
        }

        if (unit.IsSpawnProtected)
        {
            DrawArc(visualCenter, radius * MathF.Min(scale, 1.25f) + 4f, 0f, Mathf.Tau, 40, SpawnShieldRing, 2f, true);
        }

        if (unit.IsRooted)
        {
            DrawArc(visualCenter, radius * MathF.Min(scale, 1.25f) + 7f, 0f, Mathf.Tau, 40, RootRing, 2f, true);
        }

        var zoomFactor = ZoomFactor();
        var spriteBarY = spriteFootY - 80f * scale * zoomFactor * PixelArtLibrary.FootAnchorRatio - 6f;
        if (spriteMode)
        {
            var drawSize = 96f * scale * zoomFactor;
            var anchorY = drawSize * PixelArtLibrary.FootAnchorRatio;
            var baseAlpha = unit.IsStealthed ? 0.45f : 1f;
            var localNowTicks = _unitLocalClockTicks.GetValueOrDefault(unit.InstanceId, continuousTick);
            var hitFlash = 0f;
            var hitKnockPx = 0f;
            var hitSquashX = 1f;
            var hitSquashY = 1f;
            var hitRecoilRot = 0f;
            if (_unitLastHitTier.TryGetValue(unit.InstanceId, out var lastTier) &&
                _unitLastHitLocalStart.TryGetValue(unit.InstanceId, out var localStart))
            {
                var hitFrac = _unitLastHitDamageFraction.GetValueOrDefault(unit.InstanceId);
                var dirSign = _unitLastHitDirSign.GetValueOrDefault(unit.InstanceId, 1f);
                var pose = UnitAnimationTiming.ComputeHitImpactReaction(
                    MathF.Max(0f, localNowTicks - localStart), hitFrac, lastTier, dirSign);
                hitFlash = pose.FlashStrength;
                if (SecondaryMotionEnabled)
                {
                    // KnockbackPx and RecoilRotRad are already signed in screen space (never multiply flip again).
                    hitKnockPx = pose.KnockbackPx;
                    hitSquashX = pose.SquashScaleX;
                    hitSquashY = pose.SquashScaleY;
                    hitRecoilRot = pose.RecoilRotRad;
                }
            }

            var rAdd = 0.78f * hitFlash;
            var gAdd = 0.72f * hitFlash;
            var bAdd = 0.56f * hitFlash;
            if (_unitLastDotLocalStart.TryGetValue(unit.InstanceId, out var dotStart))
            {
                var dotAge = localNowTicks - dotStart;
                if (dotAge >= 0f && dotAge < 2.2f)
                {
                    var dotGlow = 0.45f * (1f - dotAge / 2.2f);
                    var dotCol = ElementGlowColor(_unitLastDotElement.GetValueOrDefault(unit.InstanceId));
                    rAdd += dotCol.R * dotGlow * 0.55f;
                    gAdd += dotCol.G * dotGlow * 0.75f;
                    bAdd += dotCol.B * dotGlow * 0.55f;
                }
            }

            var tint = (rAdd > 0.001f || gAdd > 0.001f || bAdd > 0.001f)
                ? new Color(1f + rAdd, 1f + gAdd, 1f + bAdd, baseAlpha)
                : new Color(1f, 1f, 1f, baseAlpha);
            var groundRingScale = MathF.Pow(zoomFactor, 0.5f);
            var shadowRx = 23f * scale * groundRingScale;
            var shadowRy = 5.8f * MathF.Min(scale, 1.45f);
            var ringRx = 19.5f * scale * groundRingScale;
            var ringRy = 5.2f * MathF.Min(scale, 1.45f);
            var teamRingColor = isPlayer ? Fade(UiPalette.PlayerBlue, 0.58f) : Fade(UiPalette.EnemyRed, 0.58f);
            var contentTop = PixelArtLibrary.GetUnitContentTopRatio(unit.Definition.Id);

            var firstSeen = _firstSeenTick.TryGetValue(unit.InstanceId, out var fs) ? fs : -1L;
            var spawnAge = firstSeen >= 0 ? continuousTick - firstSeen : float.MaxValue;
            if (spawnAge >= 0f && spawnAge < UnitAnimationTiming.SpawnLandingRingEndTick)
            {
                UnitAnimationTiming.ComputeSpawnDrop(
                    spawnAge, out var yOff, out var scaleY, out var dropAlpha,
                    out var showRing, out var ringRadius, out var ringAlpha);
                if (poseDecision.ClipKey == ActionClipKeys.Spawn)
                {
                    // S1 spawn clip frames carry the entrance pose; never squash or code-drop the body.
                    scaleY = 1f;
                    yOff = isAirborne ? yOff * 0.45f : 0f;
                }
                var rectY = spriteFootY - anchorY * scaleY + yOff;
                spriteBarY = MathF.Max(rectY - 6f, rectY + drawSize * scaleY * contentTop - 8f);
                if (!isAirborne)
                {
                    DrawEllipseDisc(new Vector2(center.X, groundFootY - 1f), shadowRx, shadowRy, new Color(0f, 0f, 0f, 0.24f * dropAlpha));
                    DrawEllipseArc(new Vector2(center.X, groundFootY - 1f), ringRx, ringRy, Fade(teamRingColor, teamRingColor.A * dropAlpha), 1.6f, 24);
                }

                DrawTextureRect(
                    unitTex!,
                    new Rect2(center.X - drawSize * 0.5f, rectY, drawSize, drawSize * scaleY),
                    false,
                    new Color(tint.R, tint.G, tint.B, tint.A * dropAlpha));
                if (showRing)
                {
                    DrawEllipseArc(new Vector2(center.X, groundFootY - 1f), ringRadius * MathF.Min(scale, 1.3f), ringRadius * 0.28f * MathF.Min(scale, 1.3f), Fade(SpawnShieldRing, ringAlpha), 2f, 48);
                }
            }
            else
            {
                var archetype = MotionArchetypeFor(unit.Definition);
                var isIdle = !isActionFrame && _walkAccum.GetValueOrDefault(unit.InstanceId) == 0;
                var motionX = 0f;
                var motionY = 0f;
                var motionScaleX = 1f;
                var motionScaleY = 1f;
                var motionShear = 0f;
                var motionRot = 0f;
                var bobPhase = 0f;

                if (SecondaryMotionEnabled)
                {
                    var facingSign = flipSprite ? -1f : 1f;
                    var smoothBlend = smoothMoveBlend;

                    if (isAirborne)
                    {
                        if (actionSpec?.SeparateRotor != true)
                        {
                            motionScaleY *= item.WingScaleY;
                        }

                        motionRot += facingSign * item.FlightPitchRad * (actionSpec?.SeparateRotor == true ? 0.55f : 1f);
                    }

                    if (actionKind == UnitActionFrameKind.Attack && poseDecision.SuppressStrikeBodyMotion)
                    {
                        // Multi-frame strike frames already draw the lunge/recoil silhouette.
                    }
                    else if (actionKind == UnitActionFrameKind.Attack &&
                        _lastAttackFxTick.TryGetValue(unit.InstanceId, out var atkTick))
                    {
                        var style = _lastAttackFxStyle.GetValueOrDefault(unit.InstanceId, UnitAnimationTiming.AttackMotionStyle.Melee);
                        var atkElapsedFloat = MathF.Max(0f, continuousTick - atkTick);
                        float? preAppliedElapsed = null;
                        var atkFreeze = 0f;
                        if (_lastAttackEventByUnit.TryGetValue(unit.InstanceId, out var atkEv))
                        {
                            atkFreeze = _attackFreezeTicksByAttackFxId.GetValueOrDefault(atkEv.EventId);
                            if (style != UnitAnimationTiming.AttackMotionStyle.Melee)
                            {
                                var impactOffset = (float)atkEv.ImpactDelayTicks;
                                if (_attackPrimaryHitByFxId.TryGetValue(atkEv.EventId, out var atkHit))
                                {
                                    impactOffset = atkHit.ImpactTick - atkEv.Tick;
                                }

                                var holdAge = continuousTick - atkEv.Tick - impactOffset;
                                if (holdAge >= 0f && holdAge < UnitAnimationTiming.ImpactPoseHoldTicks)
                                {
                                    // Hold body extension matching attack_2 while the projectile impact pose holds.
                                    preAppliedElapsed = actionWindow * 0.39f;
                                }
                            }
                        }

                        UnitAnimationTiming.ComputeAttackMotionSnappy(
                            atkElapsedFloat,
                            actionWindow,
                            atkFreeze,
                            style,
                            isAirborne ? UnitAnimationTiming.UnitMotionArchetype.Flying : archetype,
                            out var fwdPx,
                            out var liftPx,
                            out var atkSx,
                            out var atkSy,
                            out var atkRot,
                            preAppliedEffectiveElapsed: preAppliedElapsed);
                        motionX += facingSign * fwdPx;
                        motionY += liftPx;
                        motionScaleX *= atkSx;
                        motionScaleY *= atkSy;
                        motionRot += facingSign * atkRot;
                    }
                    else if (actionKind == UnitActionFrameKind.Cast &&
                        _lastCastFxTick.TryGetValue(unit.InstanceId, out var castTick) &&
                        poseDecision.ClipKey != ActionClipKeys.CastInterrupt)
                    {
                        var castElapsedFloat = MathF.Max(0f, continuousTick - castTick);
                        UnitAnimationTiming.ComputeCastMotionFluid(castElapsedFloat, out var liftPx, out var stretchY, out var stretchX);
                        motionY += actionSpec is not null ? liftPx * 0.55f : liftPx;
                        if (actionSpec is null)
                        {
                            motionScaleY *= stretchY;
                            motionScaleX *= stretchX;
                        }
                    }
                    else if (windupT > 0.01f && poseDecision.ClipKey is null)
                    {
                        var style = _lastAttackFxStyle.GetValueOrDefault(unit.InstanceId, DefaultMotionStyleFor(unit.Definition));
                        UnitAnimationTiming.ComputeAttackWindupMotion(
                            windupT,
                            style,
                            isAirborne ? UnitAnimationTiming.UnitMotionArchetype.Flying : archetype,
                            out var wFwd,
                            out var wLift,
                            out var wSx,
                            out var wSy,
                            out var wRot);
                        motionX += facingSign * wFwd;
                        motionY += wLift;
                        motionScaleX *= wSx;
                        motionScaleY *= wSy;
                        motionRot += facingSign * wRot;
                    }
                    else if (!isAirborne && smoothBlend > 0.005f && !poseDecision.SuppressWalkBob)
                    {
                        bobPhase = UnitAnimationTiming.ComputeWalkBobPhase(smoothDist, stride) * smoothBlend;
                        UnitAnimationTiming.ComputeWalkMotionFluid(
                            smoothDist,
                            stride,
                            smoothBlend,
                            archetype,
                            out var walkBobY,
                            out var walkLean,
                            out var walkRot,
                            out var walkSx,
                            out var walkSy);
                        motionY += walkBobY;
                        motionShear += (flipSprite ? 1f : -1f) * walkLean;
                        motionRot += walkRot;
                        motionScaleX *= walkSx;
                        motionScaleY *= walkSy;
                    }
                    else if (isIdle && !isAirborne && actionSpec?.DisableBodySquash != true)
                    {
                        UnitAnimationTiming.ComputeIdleMotionFluid(
                            _animVisualSeconds,
                            unit.InstanceId,
                            archetype,
                            out var idleSx,
                            out var idleSy,
                            out var idleRot);
                        motionScaleX *= idleSx;
                        motionScaleY *= idleSy;
                        motionRot += idleRot;
                    }

                    if (MathF.Abs(hitKnockPx) > 0.01f)
                    {
                        motionX += hitKnockPx;
                    }

                    if (MathF.Abs(hitRecoilRot) > 0.001f)
                    {
                        motionRot += hitRecoilRot;
                    }

                    if (_unitInertiaX.TryGetValue(unit.InstanceId, out var inertiaX) && MathF.Abs(inertiaX) > 0.05f)
                    {
                        motionX += inertiaX;
                        motionShear += inertiaX * 0.012f;
                    }

                    if (_unitTurnFlipScale.TryGetValue(unit.InstanceId, out var turnScale) && turnScale < 0.995f)
                    {
                        motionScaleX *= turnScale;
                    }

                    if (actionSpec?.DisableBodySquash != true)
                    {
                        motionScaleX *= hitSquashX;
                        motionScaleY *= hitSquashY;
                    }

                    if (poseDecision.SuppressWalkBob)
                    {
                        motionShear = 0f;
                    }

                    if (actionSpec?.DisableBodySquash == true)
                    {
                        motionScaleX = 1f;
                        motionScaleY = 1f;
                    }
                }
                else if (isIdle)
                {
                    motionScaleY = UnitAnimationTiming.ComputeIdleBreathScaleY(_animVisualSeconds, unit.InstanceId);
                }

                var footX = center.X + motionX;
                var footY = spriteFootY + motionY;
                var drawH = drawSize * motionScaleY;
                var top = footY - anchorY * motionScaleY;
                spriteBarY = MathF.Max(top - 6f, top + drawH * contentTop - 8f);

                if (!isAirborne)
                {
                    DrawEllipseDisc(
                        new Vector2(center.X, groundFootY - 1f),
                        shadowRx * (1f - 0.10f * bobPhase),
                        shadowRy * (1f - 0.08f * bobPhase),
                        new Color(0f, 0f, 0f, 0.26f));
                    if (unit.Definition.IsLegendary)
                    {
                        var goldGlow = Color.FromHtml("#ffd966");
                        DrawEllipseArc(
                            new Vector2(center.X, groundFootY - 1f),
                            ringRx + 4.5f,
                            ringRy + 1.4f,
                            Fade(goldGlow, 0.48f),
                            2.1f,
                            32);
                    }

                    DrawEllipseArc(new Vector2(center.X, groundFootY - 1f), ringRx, ringRy, teamRingColor, 1.7f, 28);
                }

                DrawUnitSpriteWithMotion(unitTex!, footX, footY, drawSize, anchorY, motionScaleX, motionScaleY, motionShear, motionRot, tint);

                if (actionSpec is { SeparateRotor: true } &&
                    actionSpec.TryGetClip(ActionClipKeys.Rotor, out var rotorClip))
                {
                    var rotorFrame = UnitActionSetLogic.SelectRotorFrame(rotorClip, continuousTick);
                    var rotorDrawn = false;
                    if (PixelArtLibrary.GetUnitActionFrame(unit.Definition.Id, ActionClipKeys.Rotor, rotorFrame, flipSprite) is { } rotorTex)
                    {
                        DrawUnitSpriteWithMotion(rotorTex, footX, footY, drawSize, anchorY, motionScaleX, motionScaleY, motionShear, motionRot, new Color(1f, 1f, 1f, baseAlpha));
                        rotorDrawn = true;
                    }

                    if (ActionTelemetryEnabled)
                    {
                        ActionTelemetryByInstance[unit.InstanceId] = new ActionSampleTelemetry(
                            usedActionTexture ? poseDecision.ClipKey : null,
                            usedActionTexture ? poseDecision.FrameIndex : -1,
                            actionKind.ToString(),
                            motionScaleX,
                            motionScaleY,
                            usedActionTexture,
                            rotorDrawn,
                            rotorFrame);
                    }
                }
                else if (ActionTelemetryEnabled)
                {
                    ActionTelemetryByInstance[unit.InstanceId] = new ActionSampleTelemetry(
                        usedActionTexture ? poseDecision.ClipKey : null,
                        usedActionTexture ? poseDecision.FrameIndex : -1,
                        actionKind.ToString(),
                        motionScaleX,
                        motionScaleY,
                        usedActionTexture,
                        false,
                        -1);
                }
            }

            if (_unitShieldRippleLocalStart.TryGetValue(unit.InstanceId, out var shieldStart))
            {
                DrawShieldRipple(visualCenter, localNowTicks - shieldStart);
            }
        }
        else if (sheepBodyTex is null)
        {
            var glyphSize = radius > 25f ? 26 : 18;
            DrawString(
                font,
                new Vector2(visualCenter.X - radius, visualCenter.Y + glyphSize * 0.36f),
                glyph,
                HorizontalAlignment.Center,
                radius * 2f,
                glyphSize,
                GlyphText);
        }

        var barWidth = spriteMode
            ? Math.Clamp(34f * scale * UiLayout.WorldScaleY, 22f, 56f)
            : sheepBodyTex is not null ? MathF.Max(24f, 34f * UiLayout.WorldScaleY) : radius * 2.1f + 4f;
        var barHeight = unit.Definition.IsLegendary ? 6.5f : 5f;
        var barX = center.X - barWidth / 2f;
        var barY = spriteMode
            ? spriteBarY
            : sheepBodyTex is not null ? groundFootY - MathF.Max(32f, 66f * UiLayout.WorldScaleY) : visualCenter.Y - radius - 12f;
        var fraction = (float)unit.HealthFraction;
        var trailFrac = _unitTrailHpFraction.TryGetValue(unit.InstanceId, out var tf) ? tf : fraction;
        DrawRect(new Rect2(barX, barY, barWidth, barHeight), BarBackground);
        if (trailFrac > fraction + 0.01f)
        {
            DrawRect(new Rect2(barX, barY, barWidth * trailFrac, barHeight), new Color(1f, 0.96f, 0.9f, 0.85f));
        }

        DrawRect(new Rect2(barX, barY, barWidth * fraction, barHeight), HealthColor(fraction));
        var barOutline = unit.Definition.IsLegendary ? Color.FromHtml("#ffd966") : BarBorder;
        DrawRect(new Rect2(barX, barY, barWidth, barHeight), barOutline, false, unit.Definition.IsLegendary ? 1.5f : 1f);

        // Airborne units get a crisp team-colored wing chevron next to their HP bar
        // so air status & allegiance read at a glance without pinning them to ground.
        if (isAirborne)
        {
            var badgeColor = isPlayer ? Color.FromHtml("#6fd0ff") : Color.FromHtml("#ff7878");
            var cx = barX - 6f;
            var cy = barY + barHeight * 0.5f;
            DrawPolyline(
                new[]
                {
                    new Vector2(cx - 4.2f, cy + 2.0f),
                    new Vector2(cx, cy - 2.6f),
                    new Vector2(cx + 4.2f, cy + 2.0f),
                },
                badgeColor,
                1.9f,
                true);
        }

        if (unit.MaxMana > 0)
        {
            const float manaHeight = 3f;
            var manaY = barY + barHeight + 1.5f;
            var manaWidth = barWidth * (float)Math.Clamp(unit.Mana / unit.MaxMana, 0.0, 1.0);
            DrawRect(new Rect2(barX, manaY, barWidth, manaHeight), BarBackground);
            if (manaWidth > 0.2f)
            {
                DrawRect(new Rect2(barX, manaY, manaWidth, manaHeight), ManaBlue);
            }

            DrawRect(new Rect2(barX, manaY, barWidth, manaHeight), BarBorder, false, 1f);
        }

        if (sim.IsGrounded(unit))
        {
            DrawGroundedNet(visualCenter, radius * MathF.Min(scale, 1.25f) + 2f, Fade(GroundingRing, 0.85f));
        }

        DrawUnitAbilityMarkers(sim, unit, visualCenter, radius * MathF.Min(scale, 1.25f));
        DrawUnitStatuses(sim, unit, visualCenter, barY, radius * MathF.Min(scale, 1.25f), font);
    }

    private void DrawUnitAbilityMarkers(BattleSimulation sim, UnitState unit, Vector2 center, float radius)
    {
        if (sim.HasInnerFireBlessing(unit.InstanceId))
        {
            DrawArc(center, radius + 9f, 0f, Mathf.Tau, 36, InnerFireRing, 2.2f, true);
            DrawArc(center, radius + 12.5f, 0f, Mathf.Tau, 36, Fade(InnerFireRing, 0.32f), 1.4f, true);
        }

        if (sim.IsBerserkActive(unit))
        {
            var pulse = 0.7f + 0.3f * MathF.Sin((float)(sim.ElapsedSeconds * 12.0));
            DrawArc(center, radius + 11f, 0f, Mathf.Tau, 36, Fade(BerserkRing, 0.95f), 2.6f, true);
            DrawArc(center, radius + 14f + pulse * 2.5f, 0f, Mathf.Tau, 36, Fade(BerserkRing, 0.35f), 1.5f, true);
        }

        if (sim.IsVoodooHexed(unit.InstanceId))
        {
            for (var segment = 0; segment < 6; segment++)
            {
                var start = segment * MathF.Tau / 6f;
                DrawArc(center, radius + 8f, start, start + MathF.Tau / 12f, 8, VoodooRing, 2.2f, true);
            }
        }

        if (sim.IsAsleep(unit))
        {
            // Sleeping units hold position until the dream expires or any
            // damage wakes them; the dashed ring marks the remaining time.
            for (var segment = 0; segment < 3; segment++)
            {
                var start = segment * MathF.Tau / 3f;
                DrawArc(center, radius + 6f, start, start + MathF.Tau / 6f, 8, SleepRing, 2f, true);
            }
        }

        if (sim.IsSheeped(unit))
        {
            DrawArc(center, radius + 6f, 0f, Mathf.Tau, 36, SheepRing, 2.2f, true);
        }

        if (sim.HasFaerieFire(unit))
        {
            DrawArc(center, radius + 10f, 0f, Mathf.Tau, 36, FaerieFireRing, 1.8f, true);
        }

        if (sim.HasPhoenixMark(unit))
        {
            DrawArc(center, radius + 13f, 0f, Mathf.Tau, 36, PhoenixMarkRing, 2f, true);
        }

        if (sim.IsPhaseShifted(unit))
        {
            DrawCircle(center, radius + 3f, Fade(PhaseShiftRing, 0.35f));
            DrawArc(center, radius + 4f, 0f, Mathf.Tau, 36, PhaseShiftRing, 2f, true);
        }

        // Mechanical Blue / Red energy shield dome (previously invisible!).
        if (unit.ShieldLevel > 0)
        {
            var shieldPulse = 0.72f + 0.28f * MathF.Sin((float)_animVisualSeconds * 6f + unit.InstanceId);
            var shieldCol = unit.ShieldLevel >= 2
                ? Color.FromHtml("#ff6b7a")
                : Color.FromHtml("#5ecbff");
            DrawCircle(center, radius + 11f, Fade(shieldCol, 0.14f * shieldPulse));
            DrawArc(center, radius + 11f, 0f, Mathf.Tau, 6, Fade(shieldCol, 0.88f), 2.3f, true);
            if (unit.ShieldLevel >= 2)
            {
                DrawArc(center, radius + 14.5f, 0.52f, Mathf.Tau + 0.52f, 6, Fade(Color.FromHtml("#ffd466"), 0.55f * shieldPulse), 1.5f, true);
            }
        }

        // Mechanical Stim Pack haste glow.
        if (unit.StimPackStacks > 0)
        {
            var stimPulse = 0.65f + 0.35f * MathF.Sin((float)_animVisualSeconds * 11f + unit.InstanceId);
            var stimCol = Color.FromHtml("#ff7b3a");
            DrawArc(center, radius + 8f, 0f, Mathf.Tau, 24, Fade(stimCol, 0.65f * stimPulse), 2f, true);
        }

        // Naga continuous Mana Shield water dome (previously only flashed once on cast!).
        if (sim.IsManaShieldActive(unit))
        {
            var waterPulse = 0.70f + 0.30f * MathF.Sin((float)_animVisualSeconds * 5.2f + unit.InstanceId);
            DrawCircle(center, radius + 10f, Fade(NagaManaShieldColor, 0.15f * waterPulse));
            DrawArc(center, radius + 10f, 0f, Mathf.Tau, 28, Fade(NagaManaShieldColor, 0.85f), 2.2f, true);
        }
    }

    private void DrawGroundedNet(Vector2 center, float radius, Color color)
    {
        for (var index = 0; index < 4; index++)
        {
            var angle = MathF.PI * 0.25f + index * MathF.PI * 0.25f;
            var dx = MathF.Cos(angle) * radius;
            var dy = MathF.Sin(angle) * radius;
            DrawLine(
                center - new Vector2(dx, dy),
                center + new Vector2(dx, dy),
                color,
                1.8f);
        }

        DrawArc(center, radius + 3f, 0f, Mathf.Tau, 32, Fade(color, 0.65f), 1.8f, true);
    }

    private void DrawActiveWards(BattleSimulation sim, Font font)
    {
        foreach (var ward in sim.ActiveOrcWards)
        {
            var center = UiLayout.WorldPoint(ward.X, ward.Y);
            var totalTicks = Math.Max(1L, ward.ExpiresAtTick - ward.CreatedAtTick);
            var remaining = Math.Clamp(
                (float)(ward.ExpiresAtTick - sim.Tick) / totalTicks,
                0f,
                1f);
            var color = ward.IsHex ? HexWardColor : HealWardColor;
            var outerX = (float)ward.OuterRadius * UiLayout.WorldScaleX;
            var outerY = (float)ward.OuterRadius * UiLayout.WorldScaleY;
            var wardKey = ward.IsHex ? "ward_hex_loop" : "ward_heal_loop";
            if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx(wardKey, out var wardSet))
            {
                var wFrame = UnitAnimationTiming.ComputeLoopFxFrame(ContinuousSimTick(sim), 5f, wardSet.Frames.Length);
                DrawFxTexture(wardKey, center, outerX * 2f, outerY * 2f, wFrame, alpha: 0.45f + 0.40f * remaining);
                continue;
            }

            DrawEllipseDisc(center, outerX, outerY, Fade(color, 0.055f + 0.035f * remaining));
            DrawEllipseArc(
                center,
                outerX,
                outerY,
                Fade(color, 0.35f + 0.4f * remaining),
                2.4f,
                96);
            if (ward.IsHex && Math.Abs(ward.Radius - ward.OuterRadius) > 1.0)
            {
                DrawEllipseArc(
                    center,
                    (float)ward.Radius * UiLayout.WorldScaleX,
                    (float)ward.Radius * UiLayout.WorldScaleY,
                    Fade(HexWardColor, 0.28f),
                    1.4f,
                    96);
            }

            var label = ward.IsHex ? "妖风结界" : "治疗结界";
            var labelPosition = new Vector2(
                Math.Clamp(center.X, 90f, UiLayout.Width - 90f),
                Math.Clamp(center.Y - 16f * UiLayout.WorldScaleY, UiLayout.WorldY(LaneTop + 8f), UiLayout.WorldY(LaneBottom - 22f)));
            DrawAbilityLabel(
                font,
                label,
                labelPosition,
                Fade(color, 0.55f + 0.35f * remaining));
        }
    }

    private bool TryDrawSpecializedAbilityFx(AbilityFxEvent fx, Vector2 from, Vector2 to, float elapsedTicks)
    {
        switch (fx.Kind)
        {
            case AbilityFxKind.ChainLightning:
            {
                const float lifeTicks = 12f;
                if (elapsedTicks >= lifeTicks) return true;
                var fade = 1f - elapsedTicks / lifeTicks;
                var delta = to - from;
                var len = delta.Length();
                if (len < 2f) return true;
                var perp = new Vector2(-delta.Y / len, delta.X / len);
                const int segs = 6;
                var pts = new Vector2[segs + 1];
                pts[0] = from + new Vector2(0f, -14f);
                pts[segs] = to + new Vector2(0f, -14f);
                for (var i = 1; i < segs; i++)
                {
                    var t = i / (float)segs;
                    var jitter = MathF.Sin((fx.EventId * 3.7f) + i * 2.9f + elapsedTicks * 1.4f) * 14f;
                    pts[i] = pts[0].Lerp(pts[segs], t) + perp * jitter;
                }

                DrawPolyline(pts, Fade(Color.FromHtml("#58c4ff"), 0.42f * fade), 8.5f, true);
                DrawPolyline(pts, Fade(Color.FromHtml("#bff2ff"), 0.92f * fade), 3.4f, true);
                DrawPolyline(pts, Fade(Colors.White, 0.96f * fade), 1.5f, true);
                DrawCircle(pts[segs], 10f * fade, Fade(Color.FromHtml("#9ee8ff"), 0.55f * fade));
                return true;
            }
            case AbilityFxKind.LineSpillBeam:
            {
                const float lifeTicks = 10f;
                if (elapsedTicks >= lifeTicks) return true;
                var fade = 1f - elapsedTicks / lifeTicks;
                var p0 = from + new Vector2(0f, -14f);
                var p1 = to + new Vector2(0f, -14f);
                DrawLine(p0, p1, Fade(Color.FromHtml("#4ef2e0"), 0.35f * fade), 11f, true);
                DrawLine(p0, p1, Fade(Color.FromHtml("#d6fff8"), 0.90f * fade), 4f, true);
                DrawLine(p0, p1, Fade(Colors.White, 0.96f * fade), 1.6f, true);
                return true;
            }
            case AbilityFxKind.GuardTowerBolt:
            case AbilityFxKind.AntiAirRocket:
            case AbilityFxKind.NorthFrostArrow:
            case AbilityFxKind.NorthMushroomZap:
            {
                var travelTicks = fx.Kind is AbilityFxKind.NorthFrostArrow ? 10f : 7f;
                var impactTicks = 9f;
                if (elapsedTicks >= travelTicks + impactTicks) return true;
                var p0 = from + new Vector2(0f, -16f);
                var p1 = to + new Vector2(0f, -14f);
                var (outerCol, coreCol) = fx.Kind switch
                {
                    AbilityFxKind.AntiAirRocket => (Color.FromHtml("#ff6647"), Color.FromHtml("#fff1bd")),
                    AbilityFxKind.NorthFrostArrow or AbilityFxKind.NorthMushroomZap => (Color.FromHtml("#5ecbff"), Color.FromHtml("#ecfbff")),
                    _ => (Color.FromHtml("#ffd466"), Color.FromHtml("#fffbe6")),
                };

                var (projKey, impactKey, projSize, impactSize) = fx.Kind switch
                {
                    AbilityFxKind.AntiAirRocket => ("proj_rocket", "impact_blast", 48f, 72f),
                    AbilityFxKind.NorthFrostArrow => ("proj_arrow", "impact_pierce", 48f, 64f),
                    AbilityFxKind.NorthMushroomZap => ("orb_frost", "impact_magic", 34f, 60f),
                    _ => ("proj_bolt", "impact_pierce", 44f, 54f),
                };
                var zoomFactor = ZoomFactor();

                if (elapsedTicks < travelTicks)
                {
                    var t = Math.Clamp(elapsedTicks / travelTicks, 0f, 1f);
                    var tailT = MathF.Max(0f, t - 0.38f);
                    var head = p0.Lerp(p1, t);
                    var tail = p0.Lerp(p1, tailT);
                    DrawLine(tail, head, Fade(outerCol, 0.50f), 6f, true);
                    DrawLine(tail.Lerp(head, 0.35f), head, Fade(coreCol, 0.90f), 2.4f, true);
                    if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx(projKey, out var projSet))
                    {
                        var frame = UnitAnimationTiming.ComputeLoopFxFrame(elapsedTicks, 1.4f, projSet.Frames.Length);
                        var rot = MathF.Atan2(head.Y - tail.Y, head.X - tail.X);
                        DrawFxTexture(projKey, head, projSize * zoomFactor, projSize * zoomFactor, frame, alpha: 1f, rotation: rot);
                    }
                    else
                    {
                        DrawCircle(head, 5.5f, Fade(outerCol, 0.85f));
                        DrawCircle(head, 2.8f, Colors.White);
                    }
                }
                else
                {
                    var impactElapsed = elapsedTicks - travelTicks;
                    var ip = Math.Clamp(impactElapsed / impactTicks, 0f, 1f);
                    var fade = 1f - ip * ip;
                    var burstR = ((fx.Kind == AbilityFxKind.NorthFrostArrow ? 32f : 18f) + ip * 22f) * zoomFactor;
                    DrawCircle(p1, burstR * 0.45f, Fade(outerCol, 0.22f * fade));
                    DrawArc(p1, burstR, 0f, Mathf.Tau, 24, Fade(outerCol, 0.80f * fade), 2.4f, true);
                    if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx(impactKey, out var impSet))
                    {
                        var iFrame = UnitAnimationTiming.ComputeOneShotFxFrame(impactElapsed, impactTicks, impSet.Frames.Length);
                        DrawFxTexture(impactKey, p1, impactSize * zoomFactor, impactSize * zoomFactor, iFrame, alpha: 1f - ip * 0.25f);
                    }
                }

                return true;
            }
            case AbilityFxKind.BreathCone:
            {
                const float lifeTicks = 14f;
                if (elapsedTicks >= lifeTicks) return true;
                var p = elapsedTicks / lifeTicks;
                var fade = 1f - p * p;
                var origin = from + new Vector2(0f, -14f);
                var delta = (to + new Vector2(0f, -14f)) - origin;
                var angle = delta.LengthSquared() > 1f ? MathF.Atan2(delta.Y, delta.X) : (fx.Owner == FactionId.Player ? 0f : MathF.PI);
                var reach = Math.Clamp(delta.Length(), 48f, 130f) * (0.45f + 0.65f * p);
                const float halfSpread = 0.36f;
                var flameCore = Color.FromHtml("#ffe066");
                // Faint warm glow underlay; pixel orb_fire segments carry the flame shape instead of solid quads.
                DrawArc(origin, reach * 0.9f, angle - halfSpread, angle + halfSpread, 12, Fade(flameCore, 0.35f * fade), 3f, true);
                if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx("orb_fire", out var fireSet))
                {
                    var zoomFactor = ZoomFactor();
                    for (var seg = 0; seg < 4; seg++)
                    {
                        var segT = (seg + 0.6f) / 4.4f;
                        var dist = reach * segT * (0.85f + 0.35f * MathF.Min(1f, p * 2.2f));
                        var spread = halfSpread * (0.25f + segT * 0.75f);
                        var offsets = seg % 2 == 0 ? new[] { -0.7f, 0.7f } : new[] { 0f, -1.0f, 1.0f };
                        foreach (var off in offsets)
                        {
                            var a = angle + spread * off;
                            var pos = origin + new Vector2(MathF.Cos(a), MathF.Sin(a)) * dist;
                            var frame = UnitAnimationTiming.ComputeLoopFxFrame(elapsedTicks + seg * 1.3f + off, 1.2f, fireSet.Frames.Length);
                            var size = (28f + segT * 22f) * (1f - p * 0.45f) * zoomFactor;
                            DrawFxTexture("orb_fire", pos, size, size, frame, alpha: 0.92f * fade, rotation: angle);
                        }
                    }

                    if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx("impact_magic", out var endSet))
                    {
                        var endPos = origin + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (reach * 1.05f);
                        var endFrame = UnitAnimationTiming.ComputeOneShotFxFrame(elapsedTicks, lifeTicks, endSet.Frames.Length);
                        DrawFxTexture("impact_magic", endPos, 64f * zoomFactor, 64f * zoomFactor, endFrame, alpha: 0.85f * fade, rotation: angle);
                    }
                }
                else
                {
                    DrawArc(origin, reach, angle - halfSpread, angle + halfSpread, 12, Fade(flameCore, 0.85f * fade), 3f, true);
                }

                return true;
            }
            case AbilityFxKind.CleaveArc:
            {
                const float lifeTicks = 9f;
                if (elapsedTicks >= lifeTicks) return true;
                var p = elapsedTicks / lifeTicks;
                var fade = 1f - p;
                var origin = from + new Vector2(0f, -14f);
                var delta = to - from;
                var angle = delta.LengthSquared() > 1f ? MathF.Atan2(delta.Y, delta.X) : (fx.Owner == FactionId.Player ? 0f : MathF.PI);
                var r = 34f + p * 22f;
                DrawArc(origin, r, angle - 1.15f, angle + 1.15f, 18, Fade(Color.FromHtml("#ffcf56"), 0.42f * fade), 9f, true);
                DrawArc(origin, r + 2f, angle - 1.05f, angle + 1.05f, 18, Fade(Color.FromHtml("#fff9db"), 0.92f * fade), 3.2f, true);
                return true;
            }
            default:
                return false;
        }
    }

    private void DrawAbilityEffects(BattleSimulation sim, Font font)
    {
        const float lifetime = 1.8f;
        var continuousTick = ContinuousSimTick(sim);
        foreach (var fx in sim.RecentAbilityFx)
        {
            var elapsedTicks = MathF.Max(0f, continuousTick - fx.Tick);
            var age = elapsedTicks * (float)SimConstants.SecondsPerTick;
            if (age > lifetime)
            {
                continue;
            }

            var progress = Math.Clamp(age / lifetime, 0f, 1f);
            var alpha = 1f - progress * progress;
            var from = UiLayout.WorldPoint(fx.FromX, fx.FromY);
            from.Y -= VisualAltitudeFor(fx.SourceInstanceId);
            var to = ResolveVisualImpactPoint(fx.TargetInstanceId, fx.ToX, fx.ToY, chestOffsetY: 0f);

            // Dedicated high-contrast procedural VFX for directional / chain / bolt / cone abilities.
            if (TryDrawSpecializedAbilityFx(fx, from, to, elapsedTicks))
            {
                continue;
            }

            var (fxKey, drawMode, baseSize) = ResolveAbilityFxVisual(fx.Kind);
            if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx(fxKey, out var fxSet))
            {
                var isAoe = drawMode is AbilityFxDrawMode.Aoe or AbilityFxDrawMode.TidalWave;
                UnitAnimationTiming.ComputeSkillFxWindow(fxSet.Frames.Length, isAoe, out var animTicks, out var fadeTicks);
                if (elapsedTicks > animTicks + fadeTicks)
                {
                    continue;
                }

                var frame = UnitAnimationTiming.ComputeOneShotFxFrame(elapsedTicks, animTicks, fxSet.Frames.Length);
                var fxAlpha = elapsedTicks <= animTicks
                    ? 1f
                    : Math.Clamp(1f - (elapsedTicks - animTicks) / fadeTicks, 0f, 1f);
                switch (drawMode)
                {
                    case AbilityFxDrawMode.Aoe:
                    {
                        // Keep the pixel sprite's own square aspect instead of stretching it into rx*2 x ry*2 mush.
                        var rx = MathF.Max(52f, (float)fx.Radius * UiLayout.WorldScaleX * 1.15f);
                        var side = Math.Clamp(MathF.Min(rx * 2f, baseSize * 1.5f), baseSize * 0.85f, baseSize * 1.5f);
                        DrawFxTexture(fxKey, to, side, side, frame, fxAlpha * 0.88f);
                        break;
                    }
                    case AbilityFxDrawMode.TidalWave:
                    {
                        var waveW = MathF.Max(160f, (float)fx.Radius * UiLayout.WorldScaleX * 2.4f);
                        var waveH = Math.Clamp(waveW * 0.6f, 110f, 154f);
                        DrawFxTexture(fxKey, to, waveW, waveH, frame, fxAlpha, flipH: to.X < from.X);
                        break;
                    }
                    case AbilityFxDrawMode.Beam:
                    {
                        var delta = to - from;
                        var len = MathF.Max(48f, delta.Length());
                        var mid = from.Lerp(to, 0.5f);
                        var rot = MathF.Atan2(delta.Y, delta.X);
                        DrawFxTexture(fxKey, mid, len, 56f, frame, fxAlpha, rotation: rot);
                        break;
                    }
                    default:
                        DrawFxTexture(fxKey, to, baseSize, baseSize, frame, fxAlpha);
                        break;
                }

                // Hide DrawAbilityLabel when dedicated FX sprite renders (FX spec).
                continue;
            }

            var (color, label) = fx.Kind switch
            {
                AbilityFxKind.InnerFire => (InnerFireRing, "心灵之火"),
                AbilityFxKind.AutoHeal => (AutoHealColor, "治疗"),
                AbilityFxKind.HealWard => (HealWardColor, "治疗结界"),
                AbilityFxKind.HexWard => (HexWardColor, "妖风结界"),
                AbilityFxKind.VoodooHex => (VoodooRing, "妖术"),
                AbilityFxKind.Berserk => (BerserkRing, "狂暴"),
                AbilityFxKind.Grounding => (GroundingRing, "天罗地网"),
                AbilityFxKind.FrostArmor => (FrostArmorRing, "冰霜装甲"),
                AbilityFxKind.FrostNova => (FrostNovaRing, "寒冰爆裂"),
                AbilityFxKind.Howl => (HowlRing, "怒吼"),
                AbilityFxKind.Stomp => (StompRing, "动地跺"),
                AbilityFxKind.FrostFreeze => (FrostFreezeRing, "冻结"),
                AbilityFxKind.HealingWave => (HealingWaveRing, "治疗波"),
                AbilityFxKind.SunStrike => (SunStrikeRing, "日光突击"),
                AbilityFxKind.FaerieFire => (FaerieFireRing, "精灵之火"),
                AbilityFxKind.Sleep => (SleepRing, "梦境"),
                AbilityFxKind.PhoenixMark => (PhoenixMarkRing, "凤凰之印"),
                AbilityFxKind.PhaseShift => (PhaseShiftRing, "相移"),
                AbilityFxKind.Sheep => (SheepRing, "变羊"),
                AbilityFxKind.Beam => (BeamRing, "光束"),
                AbilityFxKind.GraceRevive => (GraceReviveRing, "恩典复活"),
                AbilityFxKind.NagaPurge => (NagaPurgeColor, "净化"),
                AbilityFxKind.NagaSummon => (NagaSummonColor, "召唤龙虾"),
                AbilityFxKind.NagaManaShield => (NagaManaShieldColor, "法力护盾"),
                AbilityFxKind.NagaCarapaceOrb => (NagaCarapaceOrbColor, "海波石"),
                AbilityFxKind.NagaPyramid => (NagaPyramidColor, "地震"),
                AbilityFxKind.NagaTidalWave => (NagaTidalWaveColor, "海啸"),
                AbilityFxKind.NagaCharm => (NagaCharmColor, "夺取控制权"),
                AbilityFxKind.ChaosSpell => (Color.FromHtml("#d96bff"), "混乱法术"),
                AbilityFxKind.ChaosSummon => (Color.FromHtml("#ff6b4a"), "混乱召唤"),
                AbilityFxKind.ChaosRoar => (Color.FromHtml("#ffb347"), "至尊咆哮"),
                AbilityFxKind.UndeadRaise => (Color.FromHtml("#7ce8a8"), "亡灵复苏"),
                AbilityFxKind.UndeadSpell => (Color.FromHtml("#9b7bff"), "亡灵法术"),
                AbilityFxKind.UndeadRot => (Color.FromHtml("#9fd356"), "腐朽侵蚀"),
                AbilityFxKind.FallenImpale => (Color.FromHtml("#ff5d73"), "尖刺突袭"),
                AbilityFxKind.FallenIncinerate => (Color.FromHtml("#ff8a3d"), "燃灰爆裂"),
                AbilityFxKind.FallenCorruption => (Color.FromHtml("#c65dff"), "腐败诅咒"),
                _ => (UiPalette.BrightText, string.Empty),
            };

            switch (fx.Kind)
            {
                case AbilityFxKind.HealWard:
                case AbilityFxKind.HexWard:
                {
                    // The persistent ward label is painted once by
                    // DrawActiveWards; this burst only marks the cast point
                    // so the two ward names never duplicate on the cast tick.
                    var burst = 26f + progress * 56f;
                    DrawArc(to, burst, 0f, Mathf.Tau, 36, Fade(color, 0.9f * alpha), 3f, true);
                    DrawArc(to, burst * 0.62f, 0f, Mathf.Tau, 28, Fade(color, 0.5f * alpha), 2f, true);
                    break;
                }
                case AbilityFxKind.InnerFire:
                case AbilityFxKind.AutoHeal:
                case AbilityFxKind.Grounding:
                case AbilityFxKind.FrostArmor:
                case AbilityFxKind.FrostFreeze:
                case AbilityFxKind.HealingWave:
                case AbilityFxKind.FaerieFire:
                case AbilityFxKind.Sleep:
                case AbilityFxKind.PhoenixMark:
                case AbilityFxKind.PhaseShift:
                case AbilityFxKind.Beam:
                case AbilityFxKind.GraceRevive:
                case AbilityFxKind.NagaPurge:
                case AbilityFxKind.NagaSummon:
                case AbilityFxKind.NagaManaShield:
                case AbilityFxKind.NagaCarapaceOrb:
                case AbilityFxKind.NagaCharm:
                case AbilityFxKind.ChaosSpell:
                case AbilityFxKind.ChaosSummon:
                case AbilityFxKind.UndeadRaise:
                case AbilityFxKind.UndeadSpell:
                case AbilityFxKind.FallenIncinerate:
                {
                    if ((to - from).Length() > 2f)
                    {
                        DrawLine(from, to, Fade(color, 0.25f * alpha), 9f);
                        DrawLine(from, to, Fade(color, 0.9f * alpha), 2.6f);
                    }

                    var targetRing = 20f + progress * 34f;
                    DrawArc(to, targetRing, 0f, Mathf.Tau, 32, Fade(color, 0.9f * alpha), 3f, true);
                    if (fx.Kind == AbilityFxKind.Grounding)
                    {
                        DrawGroundedNet(to, targetRing * 0.95f, Fade(color, alpha));
                    }

                    DrawAbilityLabel(
                        font,
                        label,
                        to + new Vector2(0f, -58f - progress * 20f),
                        Fade(color, alpha));
                    break;
                }
                case AbilityFxKind.Sheep:
                {
                    // 变羊施法特效：羊图标浮现放大 + 白环，不再用“变羊”文字标签代替图形。
                    var fxK = UiLayout.WorldScaleY;
                    var targetRing = (20f + progress * 34f) * fxK;
                    DrawArc(to, targetRing, 0f, Mathf.Tau, 32, Fade(color, 0.9f * alpha), 3f, true);
                    if (PixelArtLibrary.GetUiIconThumb(UiIconSemantics.IconKeyFor("skill_sheep"), SheepBodySizePx) is { } sheepFxTex)
                    {
                        var lift = progress * 14f * fxK;
                        var fxSize = MathF.Max(28f, SheepBodySizePx * fxK);
                        DrawTextureRect(
                            sheepFxTex,
                            new Rect2(to.X - fxSize * 0.5f, to.Y - fxSize * 0.53f - lift, fxSize, fxSize),
                            false,
                            new Color(1f, 1f, 1f, alpha));
                    }
                    else
                    {
                        DrawAbilityLabel(font, label, to + new Vector2(0f, -58f - progress * 20f), Fade(color, alpha));
                    }
                    break;
                }
                case AbilityFxKind.VoodooHex:
                case AbilityFxKind.FrostNova:
                case AbilityFxKind.Howl:
                case AbilityFxKind.Stomp:
                case AbilityFxKind.SunStrike:
                case AbilityFxKind.NagaPyramid:
                case AbilityFxKind.NagaTidalWave:
                case AbilityFxKind.ChaosRoar:
                case AbilityFxKind.UndeadRot:
                case AbilityFxKind.FallenImpale:
                case AbilityFxKind.FallenCorruption:
                {
                    var expand = 0.55f + 0.45f * progress;
                    var radiusX = MathF.Max(28f, (float)fx.Radius * UiLayout.WorldScaleX * 1.15f) * expand;
                    var radiusY = Math.Clamp(radiusX * 0.48f, 16f * UiLayout.WorldScaleY, 92f * UiLayout.WorldScaleY);
                    DrawEllipseDisc(to, radiusX, radiusY, Fade(color, 0.08f * alpha));
                    DrawEllipseArc(to, radiusX, radiusY, Fade(color, 0.8f * alpha), 2.8f, 64);
                    DrawAbilityLabel(
                        font,
                        label,
                        to + new Vector2(0f, -58f - progress * 18f),
                        Fade(color, alpha));
                    break;
                }
                case AbilityFxKind.Berserk:
                {
                    var burst = 24f + progress * 40f;
                    DrawArc(to, burst, 0f, Mathf.Tau, 32, Fade(color, 0.95f * alpha), 3.4f, true);
                    for (var index = 0; index < 6; index++)
                    {
                        var ray = index * MathF.Tau / 6f + progress * 0.8f;
                        var direction = new Vector2(MathF.Cos(ray), MathF.Sin(ray));
                        DrawLine(
                            to + direction * (burst * 0.55f),
                            to + direction * (burst * 1.15f),
                            Fade(color, 0.8f * alpha),
                            2.2f);
                    }

                    DrawAbilityLabel(
                        font,
                        label,
                        to + new Vector2(0f, -54f - progress * 20f),
                        Fade(color, alpha));
                    break;
                }
            }
        }
    }

    private void DrawAbilityLabel(Font font, string text, Vector2 position, Color color)
    {
        const float width = 150f;
        var origin = new Vector2(position.X - width * 0.5f, position.Y);
        DrawString(
            font,
            origin + new Vector2(0f, 1.5f),
            text,
            HorizontalAlignment.Center,
            width,
            15,
            new Color(0f, 0f, 0f, color.A * 0.78f));
        DrawString(font, origin, text, HorizontalAlignment.Center, width, 15, color);
    }

    private void DrawAuraPlaceholders(UnitState unit, Vector2 center, float radius)
    {
        // Generic, snapshot-driven aura markers: no unit-id rule checks and no
        // state writes. Aoar (A0DX) is visual-only — this ring never heals or
        // changes any core value. A0DW (AHad) is the real core armor aura; the
        // view only paints its radius so players can see the effective area.
        var abilities = unit.Definition.Abilities;
        if (abilities.VisualOnlyAbilityIds.Count > 0)
        {
            if (PixelArtLibrary.IsLoaded && PixelArtLibrary.TryGetFx("aura_soft_ring", out var auraSet))
            {
                var aFrame = UnitAnimationTiming.ComputeLoopFxFrame((float)(_animVisualSeconds * 25.0) + unit.InstanceId, 5f, auraSet.Frames.Length);
                DrawFxTexture("aura_soft_ring", center, (radius + 16f) * 2f, (radius + 16f) * 1.1f, aFrame, alpha: 0.42f);
            }
            else
            {
                DrawArc(center, radius + 9f, 0f, Mathf.Tau, 40, VisualAuraRing, 2f, true);
                DrawArc(center, radius + 15f, 0f, Mathf.Tau, 40, VisualAuraGlow, 1.5f, true);
            }
        }

        if (abilities.ArmorAura is { } aura)
        {
            DrawEllipseArc(
                center,
                (float)aura.Radius * UiLayout.WorldScaleX,
                (float)aura.Radius * UiLayout.WorldScaleY,
                ArmorAuraRing,
                1f,
                96);
        }
    }

    private void DrawTopHud(BattleSimulation sim, Font font)
    {
        UpdateAlertBanners(sim);
        DrawRect(new Rect2(0, 0, UiLayout.Width, UiLayout.TopHudHeight), UiPalette.PanelStrong);
        DrawRect(new Rect2(0, UiLayout.TopHudHeight - 2f, UiLayout.Width, 2f), UiPalette.PanelBorder);

        DrawFactionHud(sim, FactionId.Player, font);
        DrawFactionHud(sim, FactionId.Enemy, font);
        DrawTopCenterZone(sim, font);
        DrawFrontlineMomentumBar(sim, font);
        DrawAlertBanners(font);
    }

    /// <summary>87.2.1 centre zone (x 734-1186): clock + next income on row 1, midfield sentence + Q capsule on row 2.</summary>
    private void DrawTopCenterZone(BattleSimulation sim, Font font)
    {
        const float zoneX = UiLayout.TopZoneCenterX;
        const float zoneEnd = UiLayout.TopZoneCenterEnd;

        // Row 1 right of the three chips (speed / pause / camera): clock 26px + next income 12px.
        var clockX = UiLayout.CameraChipRect.End.X + 10f;
        DrawString(TitleFont ?? font, new Vector2(clockX, 30f), FormatClock(sim.ElapsedSeconds), HorizontalAlignment.Left, 112f, 26, UiPalette.ClockInk);
        var incomeX = clockX + 114f;
        DrawString(font, new Vector2(incomeX, 28f), $"下次收入 {sim.TimeUntilNextIncomeSeconds:0.0}s", HorizontalAlignment.Left, zoneEnd - incomeX, 12, UiPalette.SoftText);

        // Row 2: midfield sentence (12px) left of the Q tactical strike capsule.
        var capsule = UiLayout.StrikeChipRect;
        var sentenceW = capsule.Position.X - zoneX - 8f;
        var accent = _laneSnap.Owner switch
        {
            FactionId.Player => UiPalette.PlayerBlue,
            FactionId.Enemy => UiPalette.EnemyRed,
            _ => Color.FromHtml("#ffd966"),
        };
        if (GuideHighlightBridgeBadge)
        {
            DrawRect(new Rect2(zoneX - 4f, capsule.Position.Y + 1f, sentenceW + 8f, capsule.Size.Y - 2f), Color.FromHtml("#ffe3a1"), false, 2f);
        }

        DrawString(font, new Vector2(zoneX, capsule.Position.Y + 16.5f), _laneSnap.TopBarText, HorizontalAlignment.Left, sentenceW, 12, accent);
    }

    /// <summary>87.2.2 mode name for the faction subtitle (mutator tags moved to the pause panel).</summary>
    private string TopModeName(BattleSimulation sim)
    {
        var mode = !string.IsNullOrWhiteSpace(DailyChallengeBannerText)
            ? "每日挑战"
            : !string.IsNullOrWhiteSpace(ExpeditionBannerText)
                ? "十族远征"
                : "自由对局";
        return sim.IsNuclearModeEnabled ? mode + " · 核战" : mode;
    }

    private void DrawEpicTerrainLandmarks(BattleSimulation sim, Font font)
    {
        var wave = MathF.Sin((float)_animVisualSeconds * 3.4f);
        var paintedTerrain = PixelArtLibrary.BackgroundTexture is not null &&
            BackgroundThemeLogic.PaintsOwnTerrain(PixelArtLibrary.BackgroundKey);

        // Zone 1: Player fortress royal cobblestone outskirts (300 .. 1950).
        var pRoadL = UiLayout.WorldX(300.0);
        var pRoadR = UiLayout.WorldX(1950.0);
        if (pRoadR > -20f && pRoadL < UiLayout.Width + 20f)
        {
            if (!paintedTerrain)
            {
            DrawRect(new Rect2(pRoadL, UiLayout.WorldY(LaneTop) + 6f, pRoadR - pRoadL, UiLayout.WorldY(LaneBottom) - UiLayout.WorldY(LaneTop) - 12f), new Color(0.76f, 0.80f, 0.86f, 0.08f));
            for (var wx = 440.0; wx <= 1840.0; wx += 280.0)
            {
                var sx = UiLayout.WorldX(wx);
                if (sx < -20f || sx > UiLayout.Width + 20f) continue;
                DrawLine(new Vector2(sx, UiLayout.WorldY(LaneTop) + 12f), new Vector2(sx, UiLayout.WorldY(LaneBottom) - 12f), new Color(0.82f, 0.86f, 0.92f, 0.10f), 2f);
            }
            }

            DrawRoadBannerPost(UiLayout.WorldX(1880.0), UiLayout.WorldY(LaneTop) - 4f, UiPalette.PlayerBlue, wave);
            DrawRoadBannerPost(UiLayout.WorldX(1880.0), UiLayout.WorldY(LaneBottom) + 4f, UiPalette.PlayerBlue, wave + 0.9f);
        }

        // Zone 2: Central ancient river gorge & stone bridge (2860 .. 3540, contested zone 2200 .. 4200).
        var riverL = UiLayout.WorldX(2980.0);
        var riverR = UiLayout.WorldX(3420.0);
        if (!paintedTerrain && riverR > -40f && riverL < UiLayout.Width + 40f)
        {
            var riverW = MathF.Max(14f, riverR - riverL);
            // Deep blue-teal river gorge running above and below the stone bridge.
            var bankPad = MathF.Max(4f, riverW * 0.08f);
            DrawRect(new Rect2(riverL - bankPad, UiLayout.TopHudHeight + 24f, riverW + bankPad * 2f, UiLayout.WorldY(LaneTop) - (UiLayout.TopHudHeight + 24f)), new Color(0.24f, 0.26f, 0.22f, 0.34f));
            DrawRect(new Rect2(riverL - bankPad, UiLayout.WorldY(LaneBottom), riverW + bankPad * 2f, EffectiveBottomPanelTop - UiLayout.WorldY(LaneBottom)), new Color(0.24f, 0.26f, 0.22f, 0.34f));
            DrawRect(new Rect2(riverL, UiLayout.TopHudHeight + 24f, riverW, UiLayout.WorldY(LaneTop) - (UiLayout.TopHudHeight + 24f)), new Color(0.10f, 0.30f, 0.42f, 0.44f));
            DrawRect(new Rect2(riverL, UiLayout.WorldY(LaneBottom), riverW, EffectiveBottomPanelTop - UiLayout.WorldY(LaneBottom)), new Color(0.10f, 0.30f, 0.42f, 0.44f));
            var rippleShift = MathF.Sin(wave * 0.7f) * 3f;
            DrawLine(new Vector2(riverL + riverW * 0.32f + rippleShift, UiLayout.TopHudHeight + 30f), new Vector2(riverL + riverW * 0.32f + rippleShift, UiLayout.WorldY(LaneTop) - 6f), new Color(0.58f, 0.88f, 0.98f, 0.26f), 2f);
            DrawLine(new Vector2(riverL + riverW * 0.68f - rippleShift, UiLayout.TopHudHeight + 44f), new Vector2(riverL + riverW * 0.68f - rippleShift, UiLayout.WorldY(LaneTop) - 10f), new Color(0.58f, 0.88f, 0.98f, 0.20f), 1.6f);
            DrawLine(new Vector2(riverL + riverW * 0.36f - rippleShift, UiLayout.WorldY(LaneBottom) + 8f), new Vector2(riverL + riverW * 0.36f - rippleShift, EffectiveBottomPanelTop - 8f), new Color(0.58f, 0.88f, 0.98f, 0.20f), 1.6f);
            DrawLine(new Vector2(riverL + riverW * 0.66f + rippleShift, UiLayout.WorldY(LaneBottom) + 6f), new Vector2(riverL + riverW * 0.66f + rippleShift, EffectiveBottomPanelTop - 10f), new Color(0.58f, 0.88f, 0.98f, 0.26f), 2f);
        }

        var bridgeL = UiLayout.WorldX(2860.0);
        var bridgeR = UiLayout.WorldX(3540.0);
        if (bridgeR > -40f && bridgeL < UiLayout.Width + 40f)
        {
            if (!paintedTerrain)
            {
            var bridgeW = MathF.Max(18f, bridgeR - bridgeL);
            // Ancient stone bridge deck + carved stone slab seams + upper/lower parapet walls.
            DrawRect(new Rect2(bridgeL, UiLayout.WorldY(LaneTop) - 6f, bridgeW, UiLayout.WorldY(LaneBottom) - UiLayout.WorldY(LaneTop) + 12f), new Color(0.46f, 0.43f, 0.38f, 0.34f));
            for (var sx = 2940.0; sx <= 3460.0; sx += 130.0)
            {
                var seamX = UiLayout.WorldX(sx);
                if (seamX < -10f || seamX > UiLayout.Width + 10f) continue;
                DrawLine(new Vector2(seamX, UiLayout.WorldY(LaneTop) - 2f), new Vector2(seamX, UiLayout.WorldY(LaneBottom) + 2f), new Color(0.24f, 0.22f, 0.20f, 0.22f), 1.5f);
            }
            DrawRect(new Rect2(bridgeL, UiLayout.WorldY(LaneTop) - 10f, bridgeW, 9f), new Color(0.32f, 0.30f, 0.26f, 0.82f));
            DrawRect(new Rect2(bridgeL, UiLayout.WorldY(LaneBottom) + 1f, bridgeW, 9f), new Color(0.32f, 0.30f, 0.26f, 0.82f));
            DrawRect(new Rect2(bridgeL, UiLayout.WorldY(LaneTop) - 10f, bridgeW, 9f), new Color(0.76f, 0.72f, 0.62f, 0.62f), false, 1.3f);
            DrawRect(new Rect2(bridgeL, UiLayout.WorldY(LaneBottom) + 1f, bridgeW, 9f), new Color(0.76f, 0.72f, 0.62f, 0.62f), false, 1.3f);
            }

            // Dynamic midline ownership shimmer & dedicated ownership flags (triangle / swallowtail / empty seat).
            var laneSnap = _laneSnap;
            var midColor = laneSnap.Owner switch
            {
                FactionId.Player => UiPalette.PlayerBlue,
                FactionId.Enemy => UiPalette.EnemyRed,
                _ => Color.FromHtml("#ffd966"),
            };
            var midScreenX = UiLayout.WorldX(sim.LaneClaimCenter);
            DrawLine(new Vector2(midScreenX, UiLayout.WorldY(LaneTop) - 6f), new Vector2(midScreenX, UiLayout.WorldY(LaneBottom) + 6f), Fade(midColor, 0.30f), 2f);
            DrawLaneOwnershipFlag(midScreenX, UiLayout.WorldY(LaneTop) - 10f, laneSnap, wave + 1.8f);
            DrawLaneOwnershipFlag(midScreenX, UiLayout.WorldY(LaneBottom) + 10f, laneSnap, wave + 2.5f);

            // Fresh ownership flip converge streaks (0.6s), static band outline when low motion.
            if (laneSnap.IsFreshFlip && laneSnap.LastFlipNewOwner.HasValue)
            {
                var progress = (float)(sim.Tick - laneSnap.LastFlipTick) / LanePresentationSnapshot.FreshFlipTicks;
                var alpha = Math.Clamp(1f - progress, 0f, 1f);
                if (SecondaryMotionEnabled)
                {
                    var leftEdge = UiLayout.WorldX(sim.LaneClaimLeft);
                    var rightEdge = UiLayout.WorldX(sim.LaneClaimRight);
                    var lx = Mathf.Lerp(leftEdge, midScreenX, progress);
                    var rx = Mathf.Lerp(rightEdge, midScreenX, progress);
                    DrawLine(new Vector2(lx - 20f, UiLayout.WorldY(LaneTop) + 7f), new Vector2(lx + 20f, UiLayout.WorldY(LaneTop) + 7f), Fade(midColor, 0.85f * alpha), 3f);
                    DrawLine(new Vector2(rx - 20f, UiLayout.WorldY(LaneTop) + 7f), new Vector2(rx + 20f, UiLayout.WorldY(LaneTop) + 7f), Fade(midColor, 0.85f * alpha), 3f);
                }
                else
                {
                    DrawRect(
                        new Rect2(UiLayout.WorldX(sim.LaneClaimLeft), UiLayout.WorldY(LaneTop) + 2f, UiLayout.WorldX(sim.LaneClaimRight) - UiLayout.WorldX(sim.LaneClaimLeft), UiLayout.WorldY(LaneBottom) - UiLayout.WorldY(LaneTop) - 4f),
                        Fade(midColor, 0.55f),
                        false,
                        2f);
                }
            }

            if (laneSnap.ShowClashSymbol)
            {
                var clashCenter = new Vector2(midScreenX, UiLayout.WorldY(LaneTop) - 52f);
                DrawMinimapBridgeBadge(clashCenter, laneSnap, 5.5f);
            }

            if (!UiLayout.IsOverviewCamera)
            {
                DrawLaneLabelPill(font, laneSnap.BridgeLabelText, new Vector2(midScreenX, UiLayout.WorldY(LaneTop) - 76f), midColor);
            }
        }

        // Inner light stone strip & boundary stone steles at configured claim bounds (not hardcoded 2200/4200).
        var leftWorld = sim.LaneClaimLeft;
        var rightWorld = sim.LaneClaimRight;
        var leftScreen = UiLayout.WorldX(leftWorld);
        var rightScreen = UiLayout.WorldX(rightWorld);
        if (rightScreen > -20f && leftScreen < UiLayout.Width + 20f)
        {
            var innerCol = new Color(0.95f, 0.92f, 0.82f, 0.18f);
            DrawRect(new Rect2(leftScreen, UiLayout.WorldY(LaneTop) + 3f, rightScreen - leftScreen, 4f), innerCol);
            DrawRect(new Rect2(leftScreen, UiLayout.WorldY(LaneBottom) - 7f, rightScreen - leftScreen, 4f), innerCol);
        }

        var steleColor = sim.GetLaneOwner() switch
        {
            FactionId.Player => UiPalette.PlayerBlue,
            FactionId.Enemy => UiPalette.EnemyRed,
            _ => new Color(0.78f, 0.62f, 0.28f, 1f),
        };
        foreach (var boundX in new[] { leftWorld, rightWorld })
        {
            var sx = UiLayout.WorldX(boundX);
            if (sx < -20f || sx > UiLayout.Width + 20f) continue;
            DrawLine(new Vector2(sx, UiLayout.WorldY(LaneTop) - 18f), new Vector2(sx, UiLayout.WorldY(LaneBottom) + 18f), Fade(steleColor, 0.28f), 1.6f);
            DrawRect(new Rect2(sx - 6f, UiLayout.WorldY(LaneTop) - 22f, 12f, 24f), new Color(0.42f, 0.40f, 0.36f, 0.92f));
            DrawRect(new Rect2(sx - 8f, UiLayout.WorldY(LaneTop) - 26f, 16f, 5f), new Color(0.58f, 0.55f, 0.48f, 0.95f));
            DrawArc(new Vector2(sx, UiLayout.WorldY(LaneTop) - 31f), 5f, 0f, MathF.PI * 2f, 18, steleColor, 2f);
            DrawRect(new Rect2(sx - 6f, UiLayout.WorldY(LaneBottom) + 2f, 12f, 24f), new Color(0.42f, 0.40f, 0.36f, 0.92f));
            DrawRect(new Rect2(sx - 8f, UiLayout.WorldY(LaneBottom) + 25f, 16f, 5f), new Color(0.58f, 0.55f, 0.48f, 0.95f));
            DrawArc(new Vector2(sx, UiLayout.WorldY(LaneBottom) + 34f), 5f, 0f, MathF.PI * 2f, 18, steleColor, 2f);
        }

        // Zone 3: Enemy fortress scorched siege approach (4450 .. 6100).
        var eRoadL = UiLayout.WorldX(4450.0);
        var eRoadR = UiLayout.WorldX(6100.0);
        if (eRoadR > -20f && eRoadL < UiLayout.Width + 20f)
        {
            if (!paintedTerrain)
            {
                DrawRect(new Rect2(eRoadL, UiLayout.WorldY(LaneTop) + 6f, eRoadR - eRoadL, UiLayout.WorldY(LaneBottom) - UiLayout.WorldY(LaneTop) - 12f), new Color(0.26f, 0.11f, 0.09f, 0.12f));
            }
            DrawRoadBannerPost(UiLayout.WorldX(4520.0), UiLayout.WorldY(LaneTop) - 4f, UiPalette.EnemyRed, wave + 3.1f);
            DrawRoadBannerPost(UiLayout.WorldX(4520.0), UiLayout.WorldY(LaneBottom) + 4f, UiPalette.EnemyRed, wave + 3.8f);
        }
    }

    private static int FitFontSizeForWidth(Font font, string text, int preferred, int floorSize, float maxWidth)
    {
        for (var size = preferred; size >= floorSize; size--)
        {
            if (font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X <= maxWidth)
            {
                return size;
            }
        }
        return floorSize;
    }

    private void DrawLaneOwnershipFlag(float x, float y, LanePresentationSnapshot snap, float wavePhase)
    {
        DrawRect(new Rect2(x - 7f, y - 3f, 14f, 6f), new Color(0.36f, 0.34f, 0.30f, 0.92f));
        DrawLine(new Vector2(x, y), new Vector2(x, y - 32f), new Color(0.80f, 0.75f, 0.62f, 0.95f), 2.4f);
        DrawCircle(new Vector2(x, y - 32f), 2.6f, Color.FromHtml("#ffd966"));

        var flutter = SecondaryMotionEnabled ? MathF.Sin(wavePhase) * 2.2f : 0f;
        var flagColor = snap.Owner switch
        {
            FactionId.Player => UiPalette.PlayerBlue,
            FactionId.Enemy => UiPalette.EnemyRed,
            _ => Color.FromHtml("#ffd966"),
        };
        switch (snap.FlagKind)
        {
            case LaneFlagKind.PlayerTriangle:
                DrawColoredPolygon(new[]
                {
                    new Vector2(x, y - 31f),
                    new Vector2(x + 22f, y - 26f + flutter),
                    new Vector2(x, y - 20f),
                }, Fade(flagColor, 0.94f));
                break;
            case LaneFlagKind.EnemySwallowtail:
                DrawColoredPolygon(new[]
                {
                    new Vector2(x, y - 31f),
                    new Vector2(x + 23f, y - 30f + flutter),
                    new Vector2(x + 15f, y - 25.5f + flutter * 0.5f),
                    new Vector2(x + 23f, y - 21f + flutter),
                    new Vector2(x, y - 20f),
                }, Fade(flagColor, 0.94f));
                break;
            default:
                DrawArc(new Vector2(x + 8f, y - 26f), 6f, 0f, MathF.PI * 2f, 20, Fade(flagColor, 0.85f), 1.8f);
                break;
        }
    }

    private void DrawMinimapBridgeBadge(Vector2 center, LanePresentationSnapshot snap, float radius)
    {
        var gold = Color.FromHtml("#ffd966");
        if (snap.ShowEmptySocket)
        {
            DrawCircle(center, radius + 1.2f, new Color(0.06f, 0.09f, 0.14f, 0.92f));
            DrawArc(center, radius, 0f, MathF.PI * 2f, 20, gold, 1.6f);
        }
        else
        {
            var fill = snap.FlagKind == LaneFlagKind.PlayerTriangle ? UiPalette.PlayerBlue : UiPalette.EnemyRed;
            DrawCircle(center, radius + 1.5f, new Color(0.04f, 0.07f, 0.11f, 0.95f));
            DrawCircle(center, radius, fill);
            var poleX = center.X - radius * 0.35f;
            DrawLine(new Vector2(poleX, center.Y + radius * 0.55f), new Vector2(poleX, center.Y - radius * 0.6f), Colors.White, 1.2f);
            DrawColoredPolygon(new[]
            {
                new Vector2(poleX, center.Y - radius * 0.6f),
                new Vector2(center.X + radius * 0.55f, center.Y - radius * 0.3f),
                new Vector2(poleX, center.Y + radius * 0.05f),
            }, Fade(Colors.White, 0.92f));
        }

        if (snap.ShowClashSymbol)
        {
            var d = radius + 4.5f;
            var clashColor = new Color(1f, 0.9f, 0.45f, 0.95f);
            DrawLine(new Vector2(center.X - d - 2f, center.Y - 3.5f), new Vector2(center.X - d + 1.5f, center.Y), clashColor, 1.6f);
            DrawLine(new Vector2(center.X - d + 1.5f, center.Y), new Vector2(center.X - d - 2f, center.Y + 3.5f), clashColor, 1.6f);
            DrawLine(new Vector2(center.X + d + 2f, center.Y - 3.5f), new Vector2(center.X + d - 1.5f, center.Y), clashColor, 1.6f);
            DrawLine(new Vector2(center.X + d - 1.5f, center.Y), new Vector2(center.X + d + 2f, center.Y + 3.5f), clashColor, 1.6f);
        }
    }

    private void DrawLaneLabelPill(Font font, string text, Vector2 centerBottom, Color color)
    {
        var w = font.GetStringSize(text, HorizontalAlignment.Left, -1, 14).X + 22f;
        if (centerBottom.X < -w * 0.5f || centerBottom.X > UiLayout.Width + w * 0.5f)
        {
            return;
        }
        var x = Math.Clamp(centerBottom.X - w * 0.5f, 4f, Math.Max(4f, UiLayout.Width - w - 4f));
        var y = Math.Max(centerBottom.Y - 19f, UiLayout.TopHudHeight + 4f);
        var rect = new Rect2(x, y, w, 24f);
        DrawRect(rect, new Color(0.05f, 0.09f, 0.14f, 0.86f));
        DrawRect(rect, Fade(color, 0.75f), false, 1.2f);
        DrawString(font, new Vector2(rect.Position.X + 11f, rect.Position.Y + 17f), text, HorizontalAlignment.Left, w - 22f, 14, Fade(color, 0.96f));
    }

    private void DrawRoadBannerPost(float x, float y, Color flagColor, float wavePhase, bool tall = false)
    {
        if (x < -24f || x > UiLayout.Width + 24f)
        {
            return;
        }

        var h = tall ? 28f : 20f;
        var flutter = MathF.Sin(wavePhase) * 2.5f;
        DrawCircle(new Vector2(x, y), tall ? 4.5f : 3.5f, new Color(0.28f, 0.25f, 0.22f, 0.85f));
        DrawLine(new Vector2(x, y), new Vector2(x, y - h), new Color(0.75f, 0.70f, 0.58f, 0.92f), 2.2f);
        var pennant = new[]
        {
            new Vector2(x, y - h),
            new Vector2(x + 15f, y - h + 4f + flutter),
            new Vector2(x, y - h + 10f),
        };
        DrawColoredPolygon(pennant, Fade(flagColor, 0.88f));
    }

    private void DrawFrontlineMomentumBar(BattleSimulation sim, Font font)
    {
        var rect = UiLayout.MinimapRect;
        var barX = rect.Position.X;
        var barY = rect.Position.Y;
        var barW = rect.Size.X;
        var barH = rect.Size.Y;
        var arenaW = Math.Max(1.0, BattleGeometry.ArenaWidth);

        // Tactical minimap frame + subtle 3-zone terrain shading.
        DrawRect(rect, new Color(0.05f, 0.09f, 0.14f, 0.90f));
        var bridgeLeftX = barX + (float)(sim.LaneClaimLeft / arenaW) * barW;
        var bridgeRightX = barX + (float)(sim.LaneClaimRight / arenaW) * barW;
        DrawRect(new Rect2(barX, barY, bridgeLeftX - barX, barH), Fade(UiPalette.PlayerBlue, 0.14f));
        DrawRect(new Rect2(bridgeLeftX, barY, bridgeRightX - bridgeLeftX, barH), new Color(0.85f, 0.72f, 0.38f, 0.12f));
        DrawRect(new Rect2(bridgeRightX, barY, barX + barW - bridgeRightX, barH), Fade(UiPalette.EnemyRed, 0.14f));
        DrawLine(new Vector2(bridgeLeftX, barY), new Vector2(bridgeLeftX, barY + barH), new Color(0.95f, 0.85f, 0.55f, 0.75f), 1.4f);
        DrawLine(new Vector2(bridgeRightX, barY), new Vector2(bridgeRightX, barY + barH), new Color(0.95f, 0.85f, 0.55f, 0.75f), 1.4f);

        // Central road band & midline tick.
        DrawRect(new Rect2(barX + 12f, barY + barH * 0.36f, barW - 24f, barH * 0.28f), new Color(0.58f, 0.48f, 0.34f, 0.28f));
        DrawLine(new Vector2(barX + barW * 0.5f, barY + 1f), new Vector2(barX + barW * 0.5f, barY + barH - 1f), Fade(Colors.White, 0.45f), 1.5f);

        // Player & Enemy Castles on minimap ends.
        var pCasX = barX + (float)(BattleGeometry.PlayerCastleFrontX / arenaW) * barW;
        var eCasX = barX + (float)(BattleGeometry.EnemyCastleFrontX / arenaW) * barW;
        DrawRect(new Rect2(pCasX - 5f, barY + 3f, 10f, barH - 6f), UiPalette.PlayerBlue);
        DrawRect(new Rect2(eCasX - 5f, barY + 3f, 10f, barH - 6f), UiPalette.EnemyRed);

        // Building blips (upper & lower rows).
        foreach (var owner in new[] { FactionId.Player, FactionId.Enemy })
        {
            var bColor = owner == FactionId.Player ? Fade(UiPalette.PlayerBlue, 0.80f) : Fade(UiPalette.EnemyRed, 0.80f);
            foreach (var b in sim.GetFaction(owner).Slots)
            {
                if (b is null || b.IsDestroyed) continue;
                var bx = barX + (float)Math.Clamp(b.CenterX / arenaW, 0.0, 1.0) * barW;
                var by = b.CenterY < BattleGeometry.SingleLaneCenterY ? barY + 3f : barY + barH - 7f;
                DrawRect(new Rect2(bx - 2f, by, 4f, 4f), bColor);
            }
        }

        // Unit blips (airborne slightly higher and brighter).
        foreach (var unit in sim.Units)
        {
            if (!sim.IsUnitVisibleToFaction(FactionId.Player, unit))
            {
                continue;
            }

            var ux = barX + (float)Math.Clamp(unit.X / arenaW, 0.0, 1.0) * barW;
            var uy = unit.Definition.IsFlying ? barY + barH * 0.24f : barY + barH * 0.46f;
            var uColor = unit.Owner == FactionId.Player
                ? (unit.Definition.IsFlying ? Color.FromHtml("#9ce6ff") : Color.FromHtml("#55b8ff"))
                : (unit.Definition.IsFlying ? Color.FromHtml("#ffb3a6") : Color.FromHtml("#ff6b6b"));
            var sz = unit.Definition.IsLegendary ? 5f : 3.5f;
            DrawRect(new Rect2(MathF.Round(ux - sz * 0.5f), uy, sz, sz), uColor);
        }

        // Tactical strikes on minimap.
        foreach (var strike in sim.TacticalStrikes)
        {
            var sx = barX + (float)Math.Clamp(strike.TargetX / arenaW, 0.0, 1.0) * barW;
            DrawRect(new Rect2(sx - 2f, barY + 1f, 4f, barH - 2f), Color.FromHtml("#ffd95c"));
        }

        // Ownership bridge badge on minimap (hollow = unowned, solid = owner, chevrons = visible clash).
        DrawMinimapBridgeBadge(
            new Vector2(barX + (float)(sim.LaneClaimCenter / arenaW) * barW, barY + barH * 0.5f),
            _laneSnap,
            5.2f);

        // Camera viewport rectangle (shows exact visible slice of the 6400 battlefield).
        var visLeftWorld = Math.Clamp(UiLayout.CameraCenterWorldX - UiLayout.Width / (2.0 * UiLayout.WorldScaleX), 0.0, arenaW);
        var visRightWorld = Math.Clamp(UiLayout.CameraCenterWorldX + UiLayout.Width / (2.0 * UiLayout.WorldScaleX), 0.0, arenaW);
        var vpL = barX + (float)(visLeftWorld / arenaW) * barW;
        var vpR = barX + (float)(visRightWorld / arenaW) * barW;
        var vpRect = new Rect2(vpL, barY + 1f, MathF.Max(14f, vpR - vpL), barH - 2f);
        DrawRect(vpRect, new Color(1f, 0.96f, 0.80f, 0.12f));
        DrawRect(vpRect, new Color(1f, 0.94f, 0.72f, 0.92f), false, 1.8f);

        // 87.2.2: brass-rimmed minimap frame; the常驻 camera hint pill is replaced by the top-bar camera chip.
        DrawRect(rect, UiPalette.Ink, false, 1f);
        DrawRect(rect, UiPalette.BrassLo, false, 1f);
    }

    private void DrawFactionHud(BattleSimulation sim, FactionId owner, Font font)
    {
        var isPlayer = owner == FactionId.Player;
        var faction = sim.GetFaction(owner);
        var accent = isPlayer ? UiPalette.PlayerBlue : UiPalette.EnemyRed;
        var zoneX = isPlayer ? UiLayout.TopZoneLeftX : UiLayout.TopZoneRightX;
        var zoneEnd = isPlayer ? UiLayout.TopZoneLeftEnd : UiLayout.TopZoneRightEnd;
        const float badgeGap = 12f;
        const float textWidth = UiLayout.TopBarWidth;

        // 87.2.1 种族徽 58x58.
        var badge = new Rect2(
            isPlayer ? zoneX : zoneEnd - UiLayout.TopBadgeSize,
            UiLayout.TopBadgeY,
            UiLayout.TopBadgeSize,
            UiLayout.TopBadgeSize);
        DrawRect(badge, UiPalette.SlateDeep);
        DrawRect(badge, accent, false, 2f);
        var raceName = isPlayer ? sim.PlayerSlice.PlayerRace : sim.EnemySlice.PlayerRace;
        var raceIcon = PixelArtLibrary.GetUiIconThumb(MenuPanel.RaceIconKey(raceName), 48);
        if (raceIcon is not null)
        {
            DrawTextureRect(raceIcon, new Rect2(badge.Position.X + 5f, badge.Position.Y + 5f, 48f, 48f), false, Colors.White);
        }
        else
        {
            DrawString(TitleFont ?? font, new Vector2(badge.Position.X, badge.Position.Y + 40f), isPlayer ? "你" : "AI", HorizontalAlignment.Center, badge.Size.X, 26, accent);
        }

        // 名称行: 19px 文楷 + 12px 副标题「我方主堡 · 模式名」.
        var textX = isPlayer ? badge.End.X + badgeGap : badge.Position.X - badgeGap;
        var nameText = ZhHans.Simplify(raceName);
        var subtitle = (isPlayer ? "我方主堡 · " : "敌方主堡 · ") + TopModeName(sim);
        var nameX = isPlayer ? textX : textX - textWidth;
        DrawString(TitleFont ?? font, new Vector2(nameX, 30f), nameText, isPlayer ? HorizontalAlignment.Left : HorizontalAlignment.Right, textWidth, 18, UiPalette.BrightText);
        DrawString(font, new Vector2(nameX, 46f), subtitle, isPlayer ? HorizontalAlignment.Left : HorizontalAlignment.Right, textWidth, 12, UiPalette.SoftText);

        // 血条 286x22, 数字居中 13px.
        var bar = new Rect2(nameX, UiLayout.TopBarY, UiLayout.TopBarWidth, UiLayout.TopBarHeight);
        DrawRect(bar, BarBackground);
        var fraction = (float)Math.Clamp(faction.CastleHp / faction.CastleMaxHp, 0.0, 1.0);
        // 87.6 M6: white lag bar sits under the real health, so only the lost chunk shows.
        var lagFraction = UpdateCastleLag(owner, fraction, Time.GetTicksMsec() * 0.001);
        if (lagFraction > fraction + 0.0005f)
        {
            DrawRect(new Rect2(bar.Position.X, bar.Position.Y, bar.Size.X * lagFraction, bar.Size.Y), new Color(1f, 1f, 1f, 0.82f));
        }

        DrawRect(new Rect2(bar.Position.X, bar.Position.Y, bar.Size.X * fraction, bar.Size.Y), isPlayer ? PlayerBar : EnemyBar);
        DrawRect(bar, accent, false, 1.5f);

        var hpText = $"{Math.Ceiling(faction.CastleHp):0} / {faction.CastleMaxHp}";
        if (sim.IsCastleInvulnerable(owner))
        {
            var remaining = Math.Max(0.0, sim.Data.Slice.Castle.InvulnerableSeconds - sim.ElapsedSeconds);
            hpText += $" · 无敌 {remaining:0.0}s";
        }

        DrawString(font, new Vector2(bar.Position.X, bar.Position.Y + 16f), hpText, HorizontalAlignment.Center, bar.Size.X, 13, UiPalette.BrightText);

        // 血条下收入行 12px（并入财宝箱与人口已满提示）.
        var income = sim.GetNextIncomeGold(faction);
        var incomeIntervalSeconds = sim.Data.Slice.IncomeIntervalSeconds;
        var incomeText = $"收入 +{income}/{incomeIntervalSeconds:0.#}秒";
        var vaults = sim.GetTreasuryVaultCount(owner);
        if (vaults > 0)
        {
            incomeText += $" · 财宝箱 ×{sim.GetTreasuryVaultIncomeMultiplier(owner):0.##}";
        }

        var aliveUnits = sim.GetAliveUnitCount(owner);
        var maxAliveUnits = sim.GetMaxAliveUnits(owner);
        var populationFull = sim.IsUnitPopulationFull(owner);
        if (populationFull)
        {
            incomeText += " · 人口已满，出兵计时暂停";
        }

        if (isPlayer)
        {
            incomeText += _laneSnap.SettledDeltaSuffix;
            if (_laneSnap.HasPlayerSettlement &&
                sim.Tick - _laneSnap.LastPlayerPayoutTick is >= 0 and < LanePresentationSnapshot.FreshFlipTicks)
            {
                var age = (float)(sim.Tick - _laneSnap.LastPlayerPayoutTick) / LanePresentationSnapshot.FreshFlipTicks;
                var alpha = SecondaryMotionEnabled ? Math.Clamp(1f - age, 0.25f, 1f) : 0.85f;
                DrawRect(new Rect2(bar.Position.X - 5f, bar.Position.Y - 3f, 124f, bar.Size.Y + 6f), new Color(1f, 0.86f, 0.35f, alpha), false, 2f);
            }
        }

        var incomeColor = populationFull ? InvulnerableText : UiPalette.DimText;
        var incomeX = isPlayer ? textX : zoneX;
        var incomeWidth = isPlayer ? zoneEnd - textX : textX - zoneX;
        DrawString(font, new Vector2(incomeX, 86f), incomeText, isPlayer ? HorizontalAlignment.Left : HorizontalAlignment.Right, incomeWidth, 12, incomeColor);
        if (!isPlayer)
        {
            DrawEnemyShopNoticeBanner(sim, font);
        }

        // 资源芯片 4 枚（金 / 木 / 击杀 / 兵口）; 科技等级只在「科技研究」工具格显示（87.2.2）.
        var resourceItems = new List<(string IconKey, string Key, double Value, string Suffix, Color Color)>
        {
            (UiIconSemantics.IconKeyFor("gold"), "gold", faction.Gold, string.Empty, Color.FromHtml("#ffd95c")),
            (UiIconSemantics.IconKeyFor("lumber"), "lumber", faction.Lumber, string.Empty, Color.FromHtml("#7ef7b8")),
            (UiIconSemantics.IconKeyFor("kills"), "kills", faction.Kills, string.Empty, Color.FromHtml("#ff9e8a")),
        };
        if (maxAliveUnits > 0)
        {
            var popSuffix = $"/{maxAliveUnits}" + (populationFull ? "（满）" : string.Empty);
            resourceItems.Add((UiIconSemantics.IconKeyFor("population"), "population", aliveUnits, popSuffix, populationFull ? InvulnerableText : Color.FromHtml("#8fd4ff")));
        }

        var chipsX = isPlayer ? textX + UiLayout.TopBarWidth + 16f : zoneX;
        DrawTopResourceStrip(font, chipsX, UiLayout.TopChipsWidth, UiLayout.TopChipsY, isPlayer, owner, resourceItems);
    }

    private void DrawTopResourceStrip(
        Font font,
        float columnX,
        float columnWidth,
        float topY,
        bool alignLeft,
        FactionId owner,
        List<(string IconKey, string Key, double Value, string Suffix, Color Color)> items)
    {
        const float iconSize = 16f;
        const float iconTextGap = 4f;
        const float itemGap = 15f;
        const int fontSize = 15;
        var baselineY = topY + 13.5f;
        var now = Time.GetTicksMsec() * 0.001;

        var widths = new float[items.Count];
        var totalWidth = 0f;
        for (var i = 0; i < items.Count; i++)
        {
            // Width comes from the final text so a chip never jitters mid-tween.
            var finalText = $"{items[i].Value:0}{items[i].Suffix}";
            var textW = font.GetStringSize(finalText, HorizontalAlignment.Left, -1, fontSize).X;
            widths[i] = iconSize + iconTextGap + textW;
            totalWidth += widths[i];
            if (i > 0) totalWidth += itemGap;
        }

        var cursorX = alignLeft ? columnX : columnX + columnWidth - totalWidth;
        for (var i = 0; i < items.Count; i++)
        {
            var (iconKey, key, value, suffix, color) = items[i];
            var tex = PixelArtLibrary.GetUiIconThumb(iconKey, (int)iconSize);
            if (tex is not null)
            {
                DrawTextureRect(tex, new Rect2(cursorX, topY, iconSize, iconSize), false, Colors.White);
            }
            else
            {
                DrawCircle(new Vector2(cursorX + iconSize * 0.5f, topY + iconSize * 0.5f), 5f, color);
            }

            var motion = ResourceMotion(owner + ":" + key, value, now);
            var textX = cursorX + iconSize + iconTextGap;
            var textW = widths[i] - iconSize - iconTextGap + 4f;

            // 87.6 M5: the old number floats up 4px and fades out while the new one tweens in.
            if (motion.GhostAlpha > 0.01f && motion.GhostValue != motion.Shown)
            {
                DrawString(
                    font,
                    new Vector2(textX, baselineY - (float)motion.GhostOffset),
                    $"{motion.GhostValue:0}{suffix}",
                    HorizontalAlignment.Left,
                    textW,
                    fontSize,
                    new Color(color, (float)motion.GhostAlpha));
            }

            DrawString(font, new Vector2(textX, baselineY), $"{motion.Shown:0}{suffix}", HorizontalAlignment.Left, textW, fontSize, color);
            cursorX += widths[i] + itemGap;
        }
    }

    /// <summary>87.6 M5: 300ms number tween plus the old value float / fade for one resource chip.</summary>
    private (double Shown, double GhostValue, double GhostAlpha, double GhostOffset) ResourceMotion(string key, double value, double nowSeconds)
    {
        if (!_resourceMotion.TryGetValue(key, out var state))
        {
            state = (value, value, nowSeconds);
        }
        else if (Math.Abs(state.To - value) > 0.0001)
        {
            var shown = UiMotionLogic.ResourceTweenValue(state.From, state.To, nowSeconds - state.StartSeconds);
            state = (shown, value, nowSeconds);
        }

        _resourceMotion[key] = state;
        if (UiMotion.Instant || Math.Abs(state.From - state.To) < 0.0001)
        {
            return (state.To, state.From, 0.0, 0.0);
        }

        var age = nowSeconds - state.StartSeconds;
        return (
            UiMotionLogic.ResourceTweenValue(state.From, state.To, age),
            state.From,
            UiMotionLogic.ResourceGhostAlpha(age),
            UiMotionLogic.ResourceFloatOffset(age));
    }

    /// <summary>87.6 M6: white lag bar that holds 400ms after damage, then shrinks over 600ms.</summary>
    private float UpdateCastleLag(FactionId owner, float currentFraction, double nowSeconds)
    {
        if (!_castleLag.TryGetValue(owner, out var state))
        {
            state = (currentFraction, currentFraction, nowSeconds);
        }

        var lag = (float)UiMotionLogic.CastleLagFraction(state.StartFraction, currentFraction, nowSeconds - state.DropSeconds);
        if (currentFraction < state.LastFraction - 0.0005f)
        {
            state = (Math.Max(lag, currentFraction), currentFraction, nowSeconds);
        }
        else if (currentFraction > state.LastFraction + 0.0005f)
        {
            state = (currentFraction, currentFraction, nowSeconds);
        }
        else
        {
            state.LastFraction = currentFraction;
        }

        _castleLag[owner] = state;
        return UiMotion.Instant ? currentFraction : lag;
    }

    private void DrawEnemyShopNoticeBanner(BattleSimulation sim, Font font)
    {
        if (string.IsNullOrWhiteSpace(sim.EnemyLastShopNotice) || sim.EnemyLastShopNoticeTick == long.MinValue)
        {
            return;
        }

        var ageTicks = sim.Tick - sim.EnemyLastShopNoticeTick;
        var maxAgeTicks = (long)(UiMotionLogic.ToastTotalSeconds * SimConstants.TicksPerSecond);
        if (ageTicks < 0 || ageTicks > maxAgeTicks)
        {
            return;
        }

        // 87.6 M8: hold, then float up 12px while fading out over 1.6s.
        var ageSeconds = ageTicks / (double)SimConstants.TicksPerSecond;
        var alpha = UiMotion.Instant ? 1f : (float)UiMotionLogic.ToastAlpha(ageSeconds);
        var floatPx = UiMotion.Instant ? 0f : (float)UiMotionLogic.ToastOffsetY(ageSeconds);
        if (alpha <= 0f)
        {
            return;
        }

        // 87.2.2 §5.8: docked under the AI castle bar (y 118, 360x28).
        const float pillW = 360f;
        const float pillH = 28f;
        var aiBarX = UiLayout.TopZoneRightEnd - UiLayout.TopBadgeSize - 12f - UiLayout.TopBarWidth;
        var pillX = aiBarX + (UiLayout.TopBarWidth - pillW) * 0.5f;
        const float pillY = 118f;
        var rect = new Rect2(pillX, pillY - floatPx, pillW, pillH);
        DrawRect(rect, new Color(0.18f, 0.07f, 0.10f, 0.88f * alpha));
        DrawRect(rect, new Color(1.0f, 0.52f, 0.44f, 0.90f * alpha), false, 1.5f);
        var gem = PixelArtLibrary.GetUiIconThumb(UiIconSemantics.IconKeyFor("shop_item_fallback"), 16);
        if (gem is not null)
        {
            DrawTextureRect(gem, new Rect2(pillX + 8f, pillY - floatPx + 6f, 16f, 16f), false, new Color(1f, 1f, 1f, alpha));
        }

        var textSize = FitFontSizeForWidth(font, sim.EnemyLastShopNotice, 14, 12, pillW - 36f);
        DrawString(
            font,
            new Vector2(pillX + 28f, pillY - floatPx + 19f),
            sim.EnemyLastShopNotice,
            HorizontalAlignment.Left,
            pillW - 34f,
            textSize,
            new Color(1.0f, 0.88f, 0.72f, alpha));
    }

    /// <summary>87.3.1: 36px status strip above the production dock (slate base, brass rim, 指挥台 badge).</summary>
    private void DrawStatusBar(BattleSimulation sim, Font font, string statusText)
    {
        var rect = UiLayout.StatusBarRect;
        DrawRect(rect, UiPalette.SlateDeep);
        DrawRect(rect, UiPalette.Brass, false, 1.5f);
        const float badgeWidth = 76f;
        var badge = new Rect2(rect.Position.X + 6f, rect.Position.Y + 6f, badgeWidth, rect.Size.Y - 12f);
        DrawRect(badge, GuidanceBadge);
        DrawString(
            font,
            new Vector2(badge.Position.X, badge.Position.Y + 17f),
            "指挥台",
            HorizontalAlignment.Center,
            badge.Size.X,
            13,
            GuidanceBadgeInk);

        // 87.2.3 右侧状态芯片（按需出现）：终盘加速 / 核弹库存 / 守门波集结.
        var chips = new List<(string Text, Color Color)>();
        if (sim.IsEndgameAccelerationActive)
        {
            chips.Add(("终盘加速", UiPalette.Warn));
        }

        if (sim.IsNuclearModeEnabled)
        {
            chips.Add(($"核弹 {sim.Player.NuclearLauncherStock}/{BattleSimulation.NuclearLauncherMaxStock}", UiPalette.StatTech));
        }

        if (sim.IsGateWaveActive(FactionId.Player))
        {
            chips.Add(("守门波", InvulnerableText));
        }

        const float chipPadding = 16f;
        const float chipGap = 6f;
        var chipsWidth = 0f;
        foreach (var chip in chips)
        {
            chipsWidth += font.GetStringSize(chip.Text, HorizontalAlignment.Left, -1, 12).X + chipPadding + chipGap;
        }

        var chipsStartX = rect.End.X - 8f - chipsWidth;
        var cursorX = chipsStartX;
        foreach (var chip in chips)
        {
            var w = font.GetStringSize(chip.Text, HorizontalAlignment.Left, -1, 12).X + chipPadding;
            var chipRect = new Rect2(cursorX, rect.Position.Y + 7f, w, rect.Size.Y - 14f);
            DrawRect(chipRect, Fade(chip.Color, 0.18f));
            DrawRect(chipRect, Fade(chip.Color, 0.85f), false, 1f);
            DrawString(font, new Vector2(chipRect.Position.X, chipRect.Position.Y + 15f), chip.Text, HorizontalAlignment.Center, w, 12, chip.Color);
            cursorX += w + chipGap;
        }

        var textLeft = badge.End.X + 10f;
        var textRight = chips.Count > 0 ? chipsStartX - 8f : rect.End.X - 10f;
        DrawString(
            font,
            new Vector2(textLeft, rect.Position.Y + 24f),
            statusText,
            HorizontalAlignment.Left,
            textRight - textLeft,
            14,
            StatusIsError ? UiPalette.ErrorText : UiPalette.BrightText);
    }

    /// <summary>87.2.3: push a transient alert banner (same text inside 3 seconds refreshes instead of stacking).</summary>
    public void PushAlertBanner(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        var now = _animVisualSeconds;
        for (var i = 0; i < _alertBanners.Count; i++)
        {
            if (_alertBanners[i].Text == text && now - _alertBanners[i].StartSeconds < 3.0)
            {
                _alertBanners[i] = (text, now);
                return;
            }
        }

        _alertBanners.Add((text, now));
        if (_alertBanners.Count > 2)
        {
            _alertBanners.RemoveAt(0);
        }
    }

    private void UpdateAlertBanners(BattleSimulation sim)
    {
        if (sim.IsEndgameAccelerationActive && !_prevEndgameActive)
        {
            PushAlertBanner("终盘加速启动");
        }

        var gateWave = sim.IsGateWaveActive(FactionId.Player);
        if (gateWave && !_prevGateWaveActive)
        {
            PushAlertBanner("守门波集结");
        }

        var stock = sim.Player.NuclearLauncherStock;
        if (_prevNuclearStock >= 0 && stock > _prevNuclearStock)
        {
            PushAlertBanner($"核弹装填完成 {stock}/{BattleSimulation.NuclearLauncherMaxStock}");
        }

        _prevEndgameActive = sim.IsEndgameAccelerationActive;
        _prevGateWaveActive = gateWave;
        _prevNuclearStock = stock;
        _alertBanners.RemoveAll(item => _animVisualSeconds - item.StartSeconds > UiMotionLogic.BannerTotalSeconds);
    }

    /// <summary>87.2.3 alert banner: battlefield top-centre (y 126), red base + brass rim.</summary>
    private void DrawAlertBanners(Font font)
    {
        if (_alertBanners.Count == 0)
        {
            return;
        }

        var item = _alertBanners[_alertBanners.Count - 1];
        var age = _animVisualSeconds - item.StartSeconds;
        // 87.6 M7: 200ms slide in, 2.5s hold, 200ms slide out, 12px travel.
        var alpha = UiMotion.Instant ? 1f : (float)UiMotionLogic.BannerAlpha(age);
        var slide = UiMotion.Instant ? 0f : (float)UiMotionLogic.BannerOffsetY(age);
        if (alpha <= 0f)
        {
            return;
        }

        var textW = font.GetStringSize(item.Text, HorizontalAlignment.Left, -1, 14).X;
        var w = textW + 36f;
        var rect = new Rect2((UiLayout.Width - w) * 0.5f, 126f - slide, w, 28f);
        DrawRect(rect, new Color(0.32f, 0.08f, 0.08f, 0.92f * alpha));
        DrawRect(rect, Fade(UiPalette.Brass, alpha), false, 1.5f);
        DrawString(font, new Vector2(rect.Position.X, rect.Position.Y + 19.5f), item.Text, HorizontalAlignment.Center, w, 14, new Color(1f, 0.93f, 0.80f, alpha));
    }

    private void DrawBottomText(BattleSimulation sim, Font font)
    {
        DrawRect(new Rect2(0, EffectiveBottomPanelTop, UiLayout.Width, UiLayout.Height - EffectiveBottomPanelTop), UiPalette.PanelStrong);
        DrawRect(new Rect2(0, EffectiveBottomPanelTop, UiLayout.Width, 2f), UiPalette.PanelBorder);
        var statusText = StatusText;
        var enemyAttackers = sim.GetProductionCastleAttackers(FactionId.Enemy);
        if (enemyAttackers > 0)
        {
            // Keep player action feedback first and append only a compact siege note
            // (never overwrite/prepend a long banner on every frame). Enemy attackers are
            // enemy-owned units bombarding a castle (our base), not our own attackers.
            statusText = string.IsNullOrWhiteSpace(statusText)
                ? $"主堡受攻 {enemyAttackers} 敌单位"
                : $"{statusText}  ·  主堡受攻 {enemyAttackers}";
        }

        if (sim.IsProduction)
        {
            // 87.3.1: production battles read status from a 36px strip above the
            // dock instead of a bare text line on the panel edge.
            DrawStatusBar(sim, font, statusText);
            DrawProductionBarDecor(sim, font);
            return;
        }

        DrawString(
            font,
            new Vector2(40, 878),
            statusText,
            HorizontalAlignment.Left,
            UiLayout.ProductionToolX - 56f,
            15,
            StatusIsError ? UiPalette.ErrorText : UiPalette.BrightText);
        DrawGuidance(sim, font);
        DrawLineageHints(font);
        DrawString(
            font,
            new Vector2(0, 1070),
            $"操作：按 1–9 或点下方按钮选择 · 左键落点／点金框来源确认升级 · 拖动已建建筑换位 · 右键取消 · 空格暂停 · R 重开　｜　金框 = 当前推荐 · 蓝框 = 可选其他路线　｜　普攻弹道为表现，伤害仍在出手时结算",
            HorizontalAlignment.Center,
            UiLayout.Width,
            13,
            UiPalette.DimText);
    }

    private void DrawProductionBarDecor(BattleSimulation sim, Font font)
    {
        var layout = ProductionLayout;
        if (layout is null)
        {
            return;
        }

        if (CardHudStyle is { } cardStyle)
        {
            DrawCardHudBarDecor(layout, cardStyle, font);
            return;
        }

        foreach (var family in layout.Families)
        {
            if (family.Row >= 2)
            {
                continue;
            }

            var accent = UiKit.ActionFamilyAccent(family.Family);
            var band = family.Bounds.Grow(3f);
            DrawRect(band, new Color(accent.R, accent.G, accent.B, 0.12f));
            DrawRect(band, new Color(accent.R, accent.G, accent.B, 0.62f), false, 1.5f);
        }

        foreach (var connector in layout.Connectors)
        {
            var accent = UiKit.ActionFamilyAccent(connector.Family);
            var gapX = (connector.From.End.X + connector.To.Position.X) * 0.5f;
            var centerY = connector.From.Position.Y + connector.From.Size.Y * 0.5f;
            var fontSize = connector.Label == "或" ? 12 : 15;
            DrawString(
                font,
                new Vector2(gapX - 8f, centerY + fontSize * 0.36f),
                connector.Label,
                HorizontalAlignment.Center,
                16f,
                fontSize,
                accent);
        }

        var legend = layout.LegendRect;
        if (legend.Size.X >= 180f)
        {
            DrawRect(legend, Color.FromHtml("#0b1622"));
            DrawRect(legend, UiPalette.PanelBorder, false, 1f);
            DrawString(
                font,
                new Vector2(legend.Position.X + 10f, legend.Position.Y + 17f),
                "同色框 + 箭头 = 同一条升级线（★ → ★★ → ★★★）",
                HorizontalAlignment.Left,
                legend.Size.X - 20f,
                12,
                UiPalette.SoftText);
            DrawString(
                font,
                new Vector2(legend.Position.X + 10f, legend.Position.Y + 34f),
                "★★A / ★★B = 同一前置的二选一分支",
                HorizontalAlignment.Left,
                legend.Size.X - 20f,
                12,
                UiPalette.DimText);
            DrawString(
                font,
                new Vector2(legend.Position.X + 10f, legend.Position.Y + 49f),
                "独 = 最下排独立建筑（不可升级） · 灰显 = 资源不足或前置未满足",
                HorizontalAlignment.Left,
                legend.Size.X - 20f,
                12,
                UiPalette.DimText);
        }
    }

    private void DrawCardHudBarDecor(ProductionBarLayout layout, string style, Font font)
    {
        foreach (var family in layout.Families)
        {
            if (family.Row >= 2)
            {
                continue;
            }

            Rect2? bounds = null;
            foreach (var cell in layout.Cells.Where(c => c.FamilyIndex == family.FamilyIndex))
            {
                var cardRect = CardHudLayout.CardRectFor(layout, cell.ActionIndex, style);
                bounds = bounds is { } current ? current.Merge(cardRect) : cardRect;
            }

            if (bounds is not { } familyBounds)
            {
                continue;
            }

            var accent = UiKit.ActionFamilyAccent(family.Family);
            var band = familyBounds.Grow(2.5f);
            DrawRect(band, new Color(accent.R, accent.G, accent.B, 0.10f));
            DrawRect(band, new Color(accent.R, accent.G, accent.B, 0.55f), false, 1.2f);
        }

        foreach (var connector in layout.Connectors)
        {
            var fromCell = layout.Cells.FirstOrDefault(c => c.Rect.Equals(connector.From));
            var toCell = layout.Cells.FirstOrDefault(c => c.Rect.Equals(connector.To));
            if (fromCell is null || toCell is null)
            {
                continue;
            }

            var fromCard = CardHudLayout.CardRectFor(layout, fromCell.ActionIndex, style);
            var toCard = CardHudLayout.CardRectFor(layout, toCell.ActionIndex, style);
            var gapX = (fromCard.End.X + toCard.Position.X) * 0.5f;
            var centerY = (fromCard.Position.Y + fromCard.End.Y) * 0.5f;
            var accent = UiKit.ActionFamilyAccent(connector.Family).Lightened(0.15f);
            if (connector.Label == "或")
            {
                const int forkFontSize = 12;
                DrawString(
                    font,
                    new Vector2(gapX - 8f, centerY + forkFontSize * 0.36f),
                    connector.Label,
                    HorizontalAlignment.Center,
                    16f,
                    forkFontSize,
                    accent);
                continue;
            }

            // 87.3.2: upgrade arrows are an 8px vector glyph instead of a font
            // glyph, so the chain gap can stay short without the arrow crowding
            // the neighbouring cards.
            DrawLine(new Vector2(gapX - 4f, centerY), new Vector2(gapX + 3f, centerY), accent, 2f, true);
            DrawLine(new Vector2(gapX + 3f, centerY), new Vector2(gapX - 1f, centerY - 4f), accent, 2f, true);
            DrawLine(new Vector2(gapX + 3f, centerY), new Vector2(gapX - 1f, centerY + 4f), accent, 2f, true);
        }

        if (ActionPanelVisible)
        {
            // Main's selected-building actions own this rect while a building is selected.
            return;
        }

        var legend = CardHudLayout.LegendRectFor(layout, style);
        if (legend.Size.X < 180f)
        {
            return;
        }

        DrawRect(legend, Color.FromHtml("#0b1622"));
        DrawRect(legend, UiPalette.PanelBorder, false, 1f);
        if (CardHudLayout.IsTall(style))
        {
            // 87.3.3: upgrade-line legend, three 12px lines inside the 64px rect.
            DrawString(font, new Vector2(legend.Position.X + 14f, legend.Position.Y + 18f),
                "同色框 + → ＝ 同一条升级线（★ → ★★ → ★★★）", HorizontalAlignment.Left, legend.Size.X - 28f, 12, UiPalette.BrightText);
            DrawString(font, new Vector2(legend.Position.X + 14f, legend.Position.Y + 37f),
                "★★A / ★★B ＝ 同一前置的二选一分支 · 独 ＝ 不可升级", HorizontalAlignment.Left, legend.Size.X - 28f, 12, UiPalette.SoftText);
            DrawString(font, new Vector2(legend.Position.X + 14f, legend.Position.Y + 56f),
                "灰显 ＝ 资源不足或前置未满足 · 左侧＝兵种立绘", HorizontalAlignment.Left, legend.Size.X - 28f, 12, UiPalette.DimText);
        }
        else
        {
            DrawString(font, new Vector2(legend.Position.X + 12f, legend.Position.Y + 21f),
                "左：兵种缩略图 · 右：建筑缩略图 · 左上金标＝热键", HorizontalAlignment.Left, legend.Size.X - 24f, 12, UiPalette.SoftText);
            DrawString(font, new Vector2(legend.Position.X + 12f, legend.Position.Y + 42f),
                "右上星徽＝升级星级（★★A/B＝分支，独＝独立） · 箭头→表升级", HorizontalAlignment.Left, legend.Size.X - 24f, 12, UiPalette.DimText);
        }
    }

    private void DrawGuidance(BattleSimulation sim, Font font)
    {
        var x = UiLayout.GuidancePanelX;
        var y = UiLayout.GuidancePanelY;
        var width = UiLayout.GuidancePanelWidth;
        var height = UiLayout.GuidancePanelHeight;
        DrawRect(new Rect2(x, y, width, height), GuidanceFill);
        DrawRect(new Rect2(x, y, width, height), InvulnerableText, false, 1.6f);
        DrawRect(new Rect2(x, y, 5f, height), InvulnerableText);

        const float badgeX = 54f;
        var badgeWidth = 86f;
        DrawRect(new Rect2(badgeX, y + 9f, badgeWidth, height - 18f), GuidanceBadge);
        DrawString(
            font,
            new Vector2(badgeX, y + 30f),
            "指挥台",
            HorizontalAlignment.Center,
            badgeWidth,
            18,
            GuidanceBadgeInk);

        var contentX = x + 116f;
        var rightWidth = 440f;
        var titleWidth = width - 116f - rightWidth - 24f;
        string title;
        string reason;
        var state = string.Empty;
        var detail = string.Empty;
        var stateColor = InvulnerableText;

        if (sim.Outcome != BattleOutcome.Ongoing)
        {
            title = "本局已结束";
            reason = "点击结算面板的“再来一局”或“返回主菜单”。";
            state = string.Empty;
        }
        else if (Paused)
        {
            title = "对局已暂停";
            reason = "继续对局后，按指挥台建议操作；也可从暂停面板重开或返回主菜单。";
            state = "已暂停";
            detail = "继续后恢复指引";
            stateColor = UiPalette.SoftText;
        }
        else if (PendingPlacementName is not null)
        {
            title = $"现在：把“{PendingPlacementName}”放到建造区";
            reason = "移到己方上部或下部发光的蓝色建造区，左键落点；Esc 或右键取消。";
            state = "等待落点";
            detail = "左键确认 · 右键取消";
            stateColor = UiPalette.PlayerBlue;
        }
        else if (PendingUpgradeName is not null)
        {
            title = $"现在：选择要升级成“{PendingUpgradeName}”的建筑";
            reason = "场上有金色描边的合格来源建筑；左键点它确认升级，Esc 或右键取消。";
            state = "等待来源";
            detail = "点场上金框建筑";
            stateColor = UiPalette.PlayerBlue;
        }
        else if (PendingScrollName is not null)
        {
            title = $"现在：选择“{PendingScrollName}”落点";
            reason = PendingScrollName == "治疗卷轴" ? "选择友军附近的位置。" : "选择己方半场内的固定位置。";
            state = "等待落点";
            detail = "左键确认 · 右键取消";
            stateColor = UiPalette.PlayerBlue;
        }
        else if (Advice is null)
        {
            title = "对局进行中";
            reason = "选择亮色按钮开始布防。";
            state = string.Empty;
        }
        else if (Advice.IsComplete)
        {
            title = Advice.Title;
            reason = Advice.Reason;
            state = "路线完成";
            detail = "可按 R 重开尝试其他开局";
            stateColor = UiPalette.SoftText;
        }
        else
        {
            var hotkey = AdviceHotkey > 0 ? $"[{AdviceHotkey}] " : string.Empty;
            title = $"{(Advice.IsReady ? "现在推荐" : "推荐目标")} {hotkey}{Advice.Title}";
            reason = Advice.Reason;
            switch (Advice.Availability)
            {
                case PlayerAdviceAvailability.Ready:
                    state = "现在可执行";
                    detail = $"按 {Math.Max(1, AdviceHotkey)} 或点金框按钮";
                    stateColor = UiPalette.Ok;
                    break;
                case PlayerAdviceAvailability.NeedGold:
                    state = $"还差 {Advice.GoldShortfall} 金";
                    stateColor = InvulnerableText;
                    var nextIncome = Math.Max(1, sim.GetNextIncomeGold(sim.Player));
                    var paymentCount = (int)Math.Ceiling(Advice.GoldShortfall / (double)nextIncome);
                    var intervalTicks = Math.Max(
                        1,
                        (int)Math.Round(sim.Data.Slice.IncomeIntervalSeconds / SimConstants.SecondsPerTick));
                    var etaTicks = sim.TicksUntilNextIncome + Math.Max(0, paymentCount - 1) * intervalTicks;
                    detail = $"下次收入 +{nextIncome} 金 · 约 {etaTicks * SimConstants.SecondsPerTick:0.0} 秒";
                    if (Advice.LumberShortfall > 0)
                    {
                        detail += $" · 另缺 {Advice.LumberShortfall} 木";
                    }

                    break;
                case PlayerAdviceAvailability.NeedLumber:
                    state = $"还差 {Advice.LumberShortfall} 木";
                    stateColor = InvulnerableText;
                    detail = "完工返木或击杀赏金可补足";
                    break;
                case PlayerAdviceAvailability.WaitingForConstruction:
                    state = "等待建成";
                    stateColor = UiPalette.PlayerBlue;
                    detail = $"还需 {Advice.WaitTicks * SimConstants.SecondsPerTick:0.0} 秒 · 完成后再点";
                    break;
                case PlayerAdviceAvailability.NoFreeSlot:
                    state = "建筑位已满";
                    stateColor = InvulnerableText;
                    detail = "先升级现有建筑";
                    break;
                default:
                    state = "前置未满足";
                    stateColor = UiPalette.SoftText;
                    detail = "先完成前置建筑";
                    break;
            }
        }

        DrawString(font, new Vector2(contentX, y + 23f), ZhHans.Simplify(title), HorizontalAlignment.Left, titleWidth, 21, InvulnerableText);
        DrawString(font, new Vector2(contentX, y + 42f), ZhHans.Simplify(reason), HorizontalAlignment.Left, titleWidth, 14, UiPalette.SoftText);
        if (state.Length > 0)
        {
            DrawString(
                font,
                new Vector2(x + width - rightWidth - 8f, y + 23f),
                state,
                HorizontalAlignment.Right,
                rightWidth,
                18,
                stateColor);
        }

        if (detail.Length > 0)
        {
            DrawString(
                font,
                new Vector2(x + width - rightWidth - 8f, y + 42f),
                detail,
                HorizontalAlignment.Right,
                rightWidth,
                13,
                stateColor == UiPalette.Ok ? UiPalette.BrightText : UiPalette.SoftText);
        }
    }

    private void DrawLineageHints(Font font)
    {
        var arrowY = UiLayout.ActionButtonY + 33f;
        var firstGapX = UiLayout.ActionButtonX + UiLayout.LineageButtonWidth;
        var secondGapX = firstGapX + UiLayout.LineageButtonWidth + UiLayout.LineageButtonGap;
        var rifleGapX = UiLayout.ActionButtonPosition(1).X + UiLayout.LineageButtonWidth;
        var branchGapX = rifleGapX + UiLayout.LineageButtonWidth + UiLayout.LineageButtonGap;

        foreach (var gapX in new[] { firstGapX, secondGapX, rifleGapX })
        {
            DrawString(
                font,
                new Vector2(gapX, arrowY),
                "→",
                HorizontalAlignment.Center,
                UiLayout.LineageButtonGap,
                18,
                LineageAccent);
        }

        DrawString(
            font,
            new Vector2(branchGapX, arrowY - 1f),
            "或",
            HorizontalAlignment.Center,
            UiLayout.LineageButtonGap,
            14,
            UiPalette.SoftText);

        var familyDividerX = UiLayout.ActionButtonPosition(0).X +
                             3f * UiLayout.LineageButtonWidth + 2f * UiLayout.LineageButtonGap +
                             UiLayout.LineageFamilyGap * 0.5f;
        DrawLine(
            new Vector2(familyDividerX, UiLayout.ActionButtonY + 8f),
            new Vector2(familyDividerX, UiLayout.ActionButtonY + UiLayout.ActionButtonHeight - 8f),
            UiPalette.PanelBorder,
            1.5f);

        var otherDividerX = UiLayout.ActionButtonX + 3f * UiLayout.OtherButtonWidth +
                            2f * UiLayout.OtherButtonGap + 18f;
        var otherRowY = UiLayout.ActionButtonY + UiLayout.ActionButtonHeight + UiLayout.ActionButtonRowGap;
        DrawLine(
            new Vector2(otherDividerX, otherRowY + 5f),
            new Vector2(otherDividerX, otherRowY + UiLayout.ActionButtonHeight - 5f),
            UiPalette.PanelBorder,
            1.5f);
        DrawString(
            font,
            new Vector2(otherDividerX + 20f, otherRowY + 23f),
            "其他建筑 · 独立产兵，不接在上方升级线里",
            HorizontalAlignment.Left,
            560f,
            15,
            UiPalette.SoftText);
        DrawString(
            font,
            new Vector2(otherDividerX + 20f, otherRowY + 44f),
            "蓝色按钮都可自由选择；金框只代表指挥台的当前建议。",
            HorizontalAlignment.Left,
            560f,
            13,
            UiPalette.DimText);
    }

    private void DrawPauseOverlay()
    {
        // Shade only: PausePanel owns the real Controls and buttons above the view.
        DrawRect(
            new Rect2(0, UiLayout.TopHudHeight, UiLayout.Width, EffectiveBottomPanelTop - UiLayout.TopHudHeight),
            PauseShade);
    }

    private void DrawOutcomeOverlay()
    {
        // Shade only: ResultPanel owns the real Controls and buttons above the view.
        DrawRect(new Rect2(0, 0, UiLayout.Width, UiLayout.Height), OutcomeShade);
    }

    private void DrawProgressBar(float x, float y, float width, float height, double fraction, Color fill)
    {
        DrawRect(new Rect2(x, y, width, height), BarBackground);
        var fillWidth = width * (float)Math.Clamp(fraction, 0.0, 1.0);
        if (fillWidth > 0.5f)
        {
            DrawRect(new Rect2(x, y, fillWidth, height), fill);
        }

        DrawRect(new Rect2(x, y, width, height), BarBorder, false, 1f);
    }

    private static (string Glyph, float Radius) BadgeFor(string unitId) =>
        unitId switch
        {
            "hfoo" => ("步", 18f),
            "hrif" => ("枪", 18f),
            "h03A" => ("守", 23f),
            "h027" => ("永", 30f),
            "h013" => ("火", 20f),
            "h016" => ("鹫", 20f),
            "hmtm" => ("迫", 18f),
            "h0A2" => ("重", 19f),
            "h05C" => ("神", 19f),
            "h03B" => ("十", 21f),
            "h03C" => ("圣", 23f),
            "n005" => ("术", 19f),
            "h00Y" => ("雷", 26f),
            // Night Elf roster badges.
            "e001" => ("猎", 18f),
            "e003" => ("侠", 19f),
            "e004" => ("亚", 24f),
            "e007" => ("德", 20f),
            "e00J" => ("长", 26f),
            "n01Z" => ("刺", 18f),
            "n020" => ("杀", 20f),
            "n02G" => ("阿", 28f),
            "e00B" => ("石", 21f),
            "e00A" => ("山", 24f),
            "e000" => ("龙", 18f),
            "e00I" => ("林", 18f),
            "e002" => ("刃", 19f),
            // Mechanical roster badges.
            "z002" => ("枪", 19f),
            "z003" => ("榴", 21f),
            "n01T" => ("钢", 24f),
            "n01V" => ("爆", 18f),
            "h06Q" => ("鹰", 18f),
            "h06R" => ("帕", 21f),
            "n01X" => ("铁", 21f),
            "n024" => ("刚", 26f),
            "h06T" => ("轻", 19f),
            "h099" => ("突", 21f),
            "h06S" => ("重", 22f),
            "h002" => ("战", 26f),
            "h01H" => ("磁", 21f),
            // Orc roster badges.
            "o002" => ("战", 18f),
            "o004" => ("进", 19f),
            "o005" => ("斧", 24f),
            "o003" => ("萨", 19f),
            "h06U" => ("古", 28f),
            "o007" => ("科", 20f),
            "o00B" => ("破", 20f),
            "o008" => ("攻", 20f),
            "n00V" => ("猎", 19f),
            "n01O" => ("森", 26f),
            "o009" => ("鹰", 20f),
            "o001" => ("车", 21f),
            "o00E" => ("魂", 21f),
            // North roster badges.
            "n017" => ("狼", 18f),
            "n018" => ("熊", 20f),
            "n016" => ("骑", 22f),
            "n012" => ("雪", 21f),
            "n013" => ("古", 24f),
            "n014" => ("寒", 21f),
            "n015" => ("学", 18f),
            "o00A" => ("法", 20f),
            "o00D" => ("女", 27f),
            "n02J" => ("巨", 18f),
            "o00C" => ("弑", 19f),
            "n02L" => ("怒", 22f),
            "n010" => ("蓝", 21f),
            "n02M" => ("咒", 27f),
            "n02B" => ("象", 24f),
            // Elf roster badges.
            "h07B" => ("巫", 18f),
            "h02M" => ("梦", 19f),
            "h00W" => ("师", 21f),
            "n022" => ("射", 18f),
            "n023" => ("神", 21f),
            "n02H" => ("凤", 22f),
            "n006" => ("战", 18f),
            "n00Y" => ("老", 21f),
            "n02A" => ("幻", 19f),
            "n02U" => ("极", 22f),
            "h00U" => ("血", 20f),
            "e005" => ("弩", 21f),
            "n01Y" => ("鹰", 20f),
            "n028" => ("凰", 20f),
            // Naga roster badges (including queen summon and hydra split chain).
            "n003" => ("鱼", 18f),
            "n00I" => ("武", 19f),
            "n00K" => ("泰", 23f),
            "n004" => ("蜥", 18f),
            "n02Y" => ("赤", 19f),
            "n01P" => ("蛇", 26f),
            "n007" => ("龟", 20f),
            "n02X" => ("深", 22f),
            "n002" => ("守", 19f),
            "n00X" => ("卫", 21f),
            "n00S" => ("后", 22f),
            "n00H" => ("翼", 18f),
            "n00W" => ("虾", 18f),
            "n01Q" => ("九", 21f),
            "n01R" => ("幼", 18f),
            // Chaos roster badges (plus 666 variants and hidden summons).
            "n00A" => ("魔", 18f),
            "z000" => ("猎", 19f),
            "z001" => ("异", 19f),
            "n009" => ("战", 18f),
            "n00Z" => ("冠", 20f),
            "n011" => ("尊", 25f),
            "n008" => ("魅", 18f),
            "n02D" => ("帝", 25f),
            "n029" => ("犬", 18f),
            "n02W" => ("狂", 20f),
            "n001" => ("红", 22f),
            "n02F" => ("六", 20f),
            "n000" => ("炎", 26f),
            "n00M" => ("魔", 20f),
            "n00R" => ("魔", 20f),
            "n00Q" => ("魔", 20f),
            "n00N" => ("魔", 20f),
            "n00O" => ("魔", 20f),
            "n00P" => ("魔", 20f),
            "n02V" => ("变", 18f),
            "n01S" => ("梦", 18f),
            // Undead roster badges (plus skeleton summons).
            "u005" => ("巫", 18f),
            "u009" => ("术", 19f),
            "u00D" => ("妖", 26f),
            "h01U" => ("吸", 18f),
            "h05H" => ("血", 20f),
            "h02A" => ("德", 26f),
            "n00B" => ("尸", 18f),
            "n01K" => ("窒", 19f),
            "u007" => ("疫", 20f),
            "n00E" => ("傀", 22f),
            "u001" => ("女", 19f),
            "u000" => ("冰", 22f),
            "u00H" => ("射", 19f),
            "u002" => ("骷", 18f),
            "n00D" => ("骨", 18f),
            "u00A" => ("法", 18f),
            "n00C" => ("勇", 19f),
            "u00B" => ("猛", 20f),
            "n01L" => ("弓", 19f),
            "u003" => ("贤", 20f),
            "n01M" => ("将", 23f),
            "h01V" => ("幼", 17f),
            // Fallen roster badges (plus tentacle summon).
            "n01I" => ("树", 18f),
            "n01H" => ("林", 20f),
            "n027" => ("灭", 25f),
            "n01F" => ("车", 19f),
            "n01E" => ("坦", 20f),
            "n02E" => ("紫", 25f),
            "n01D" => ("影", 19f),
            "n01B" => ("龙", 21f),
            "n019" => ("虚", 18f),
            "n01A" => ("护", 20f),
            "n01G" => ("犬", 19f),
            "h04I" => ("暗", 22f),
            "n02C" => ("法", 20f),
            "n01C" => ("触", 18f),
            _ => ("?", 18f),
        };

    private static string ProductionTitle(BattleSimulation sim)
    {
        var playerRace = ZhHans.Simplify(sim.PlayerSlice.PlayerRace);
        var enemyRace = ZhHans.Simplify(sim.EnemySlice.PlayerRace);
        var unitCount = sim.PlayerSlice.Buildings
            .Select(id => sim.Data.GetBuilding(id).SpawnUnitId)
            .Where(id => id is not null)
            .Distinct(StringComparer.Ordinal)
            .Count();
        return $"堡垒对决 · 正式生产 · {playerRace} vs {enemyRace} · {sim.PlayerSlice.Buildings.Count} 项 / {unitCount} 兵种";
    }

    private static Color HealthColor(float fraction) =>
        fraction > 0.6f ? UiPalette.Ok : fraction > 0.3f ? HealthYellow : HealthRed;

    private static string FormatClock(double seconds)
    {
        var whole = Math.Max(0, (int)Math.Floor(seconds));
        return $"{whole / 60:00}:{whole % 60:00}";
    }
}
