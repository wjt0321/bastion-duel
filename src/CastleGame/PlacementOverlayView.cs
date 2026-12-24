using Godot;

namespace BastionDuel.Game;

/// <summary>
/// Top-most layer inside the battle view (above the bottom card buttons) that
/// paints two pieces of immediate purchase feedback:
///  1. A translucent building sprite ghost that rides the mouse pointer whenever
///     a new building is picked up (both click-to-place and card drag-to-buy),
///     including over the bottom HUD where the field footprint preview is hidden.
///  2. Expanding golden rings + a floating confirmation label when a building
///     purchase/upgrade/move actually succeeds, so the player unmistakably sees
///     "bought &amp; placed" versus merely holding a building.
/// Purely presentational; never touches simulation state or rules.
/// </summary>
public partial class PlacementOverlayView : Control
{
    private sealed record ConfirmBurst(
        double WorldX,
        double WorldY,
        string Label,
        ulong StartMs,
        double DurationSec);

    private readonly List<ConfirmBurst> _bursts = new();
    private string? _carryBuildingId;
    private Vector2 _carryScreenPos;
    private Vector2 _footprintScreenSize = new(138f, 84f);
    private bool _carryShowLargeGhost;
    private string _carryHint = string.Empty;

    public Font? UiFont { get; set; }

    public string? CarryBuildingId => _carryBuildingId;

    public int ActiveBurstCount
    {
        get
        {
            PruneExpired(Time.GetTicksMsec());
            return _bursts.Count;
        }
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public void SetCarry(
        string? buildingId,
        Vector2 screenPos,
        Vector2 footprintScreenSize,
        bool showLargeGhost,
        string hint)
    {
        _carryBuildingId = buildingId;
        _carryScreenPos = screenPos;
        _footprintScreenSize = footprintScreenSize;
        _carryShowLargeGhost = showLargeGhost;
        _carryHint = hint;
        QueueRedraw();
    }

    public void SpawnConfirm(double worldX, double worldY, string label, double durationSec = 1.35)
    {
        PruneExpired(Time.GetTicksMsec());
        _bursts.Add(new ConfirmBurst(worldX, worldY, label, Time.GetTicksMsec(), durationSec));
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (_bursts.Count > 0)
        {
            PruneExpired(Time.GetTicksMsec());
        }

        if (_bursts.Count > 0 || _carryBuildingId is not null)
        {
            QueueRedraw();
        }
    }

    private void PruneExpired(ulong nowMs)
    {
        _bursts.RemoveAll(b => b.StartMs > nowMs || (nowMs - b.StartMs) / 1000.0 >= b.DurationSec);
    }

    public override void _Draw()
    {
        var font = UiFont ?? GetThemeDefaultFont();
        if (_carryBuildingId is { } carryId)
        {
            DrawCarryGhost(font, carryId);
        }

        DrawConfirmBursts(font);
    }

    private void DrawCarryGhost(Font font, string buildingId)
    {
        var tex = PixelArtLibrary.GetBuildingTexture(buildingId);
        var pos = _carryScreenPos;
        if (_carryShowLargeGhost)
        {
            // Over HUD / outside the field: show the full-size translucent
            // footprint frame and sprite centred on the cursor so the held
            // building is impossible to miss before entering a build zone.
            var rect = new Rect2(pos.X - _footprintScreenSize.X * 0.5f, pos.Y - _footprintScreenSize.Y * 0.5f, _footprintScreenSize.X, _footprintScreenSize.Y);
            DrawRect(rect, new Color(0.28f, 0.78f, 1f, 0.13f));
            DrawRect(rect, new Color(0.62f, 0.92f, 1f, 0.85f), false, 2f);
            if (tex is not null)
            {
                const float drawSize = 118f;
                var footY = rect.End.Y + 4f;
                var topY = footY - drawSize * PixelArtLibrary.BuildingFootAnchorRatio;
                DrawTextureRect(tex, new Rect2(pos.X - drawSize * 0.5f, topY, drawSize, drawSize), false, new Color(1f, 1f, 1f, 0.66f));
            }

            if (_carryHint.Length > 0)
            {
                var hintW = MathF.Max(rect.Size.X + 30f, font.GetStringSize(_carryHint, HorizontalAlignment.Left, -1f, 14).X + 24f);
                hintW = MathF.Min(hintW, UiLayout.Width - 16f);
                var hintX = Math.Clamp(pos.X - hintW * 0.5f, 8f, UiLayout.Width - hintW - 8f);
                var hintY = Math.Min(rect.End.Y + 12f, UiLayout.Height - 42f);
                DrawPill(font, new Rect2(hintX, hintY, hintW, 28f), _carryHint, 14, new Color(0.90f, 0.97f, 1f), new Color(0.56f, 0.90f, 1f, 0.85f), alpha: 0.94f);
            }

            return;
        }

        // Inside the field: BattleView draws the full footprint ghost at the
        // (possibly snapped) landing spot; also keep a compact building icon
        // riding just beside the cursor so the mouse itself carries a visible
        // translucent building layer everywhere.
        var badgePos = new Vector2(pos.X + 16f, pos.Y - 66f);
        if (tex is not null)
        {
            DrawCircle(badgePos + new Vector2(26f, 26f), 29f, new Color(0.04f, 0.09f, 0.14f, 0.62f));
            DrawArc(badgePos + new Vector2(26f, 26f), 29f, 0f, MathF.Tau, 32, new Color(0.58f, 0.90f, 1f, 0.72f), 1.5f, true);
            DrawTextureRect(tex, new Rect2(badgePos.X, badgePos.Y, 52f, 52f), false, new Color(1f, 1f, 1f, 0.78f));
        }
    }

    private void DrawConfirmBursts(Font font)
    {
        var now = Time.GetTicksMsec();
        foreach (var burst in _bursts)
        {
            var elapsed = (now - burst.StartMs) / 1000.0;
            var t = (float)Math.Clamp(elapsed / burst.DurationSec, 0f, 1f);
            var fade = Mathf.Clamp((1f - t) * 2.8f, 0f, 1f);
            var center = UiLayout.WorldPoint(burst.WorldX, burst.WorldY);

            // Ground flash + two expanding rings on the placed footprint.
            var flashAlpha = (float)Math.Max(0.0, 1.0 - t / 0.32f) * 0.26f;
            if (flashAlpha > 0.01f)
            {
                FillEllipse(new Vector2(center.X, center.Y + 24f), 72f, 34f, new Color(1f, 0.88f, 0.42f, flashAlpha));
            }

            var ease = 1f - MathF.Pow(1f - t, 3f);
            DrawEllipseOutline(center, Mathf.Lerp(28f, 118f, ease), Mathf.Lerp(14f, 48f, ease), new Color(1f, 0.86f, 0.36f, 0.95f * fade), 3.5f);
            if (t > 0.08f)
            {
                var innerT = Mathf.Clamp((t - 0.08f) / 0.92f, 0f, 1f);
                var innerEase = 1f - MathF.Pow(1f - innerT, 2f);
                DrawEllipseOutline(center, Mathf.Lerp(20f, 88f, innerEase), Mathf.Lerp(10f, 34f, innerEase), new Color(0.62f, 0.95f, 1f, 0.80f * fade), 2f);
            }

            // Floating confirmation pill above the building sprite.
            var labelY = Math.Max(UiLayout.TopHudHeight + 6f, center.Y - 124f - t * 42f);
            var textW = font.GetStringSize(burst.Label, HorizontalAlignment.Left, -1f, 16).X;
            var pillW = Math.Min(textW + 28f, UiLayout.Width - 16f);
            var pillX = Math.Clamp(center.X - pillW * 0.5f, 8f, UiLayout.Width - pillW - 8f);
            DrawPill(
                font,
                new Rect2(pillX, labelY, pillW, 32f),
                burst.Label,
                16,
                new Color(1f, 0.90f, 0.52f, fade),
                new Color(1f, 0.84f, 0.34f, 0.95f * fade),
                alpha: 0.95f * Mathf.Max(0.35f, fade));
        }
    }

    private void DrawPill(Font font, Rect2 rect, string text, int fontSize, Color textColor, Color borderColor, float alpha)
    {
        var box = new StyleBoxFlat
        {
            BgColor = new Color(0.06f, 0.11f, 0.16f, alpha),
            BorderColor = borderColor,
            BorderWidthBottom = 2,
            BorderWidthTop = 2,
            BorderWidthLeft = 2,
            BorderWidthRight = 2,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
        };
        DrawStyleBox(box, rect);
        DrawString(font, new Vector2(rect.Position.X, rect.Position.Y + rect.Size.Y * 0.5f + fontSize * 0.36f), text, HorizontalAlignment.Center, rect.Size.X, fontSize, textColor);
    }

    private void FillEllipse(Vector2 center, float radiusX, float radiusY, Color color, int segments = 40)
    {
        var points = new Vector2[segments];
        for (var i = 0; i < segments; i++)
        {
            var angle = MathF.Tau * i / segments;
            points[i] = center + new Vector2(MathF.Cos(angle) * radiusX, MathF.Sin(angle) * radiusY);
        }

        DrawColoredPolygon(points, color);
    }

    private void DrawEllipseOutline(Vector2 center, float radiusX, float radiusY, Color color, float width)
    {
        const int segments = 64;
        var points = new Vector2[segments + 1];
        for (var i = 0; i <= segments; i++)
        {
            var angle = MathF.Tau * i / segments;
            points[i] = center + new Vector2(MathF.Cos(angle) * radiusX, MathF.Sin(angle) * radiusY);
        }

        DrawPolyline(points, color, width, true);
    }
}
